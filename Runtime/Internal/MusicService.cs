using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Scripting;

namespace GDF.Audio.Internal
{
    /// <summary>
    /// Default <see cref="IMusicService"/> implementation. Each track plays on its own pooled
    /// <see cref="AudioSource"/> under a <c>DontDestroyOnLoad</c> root, so a new track never cuts one that is still
    /// fading out. One loop per frame advances the fades on real time and applies the current bus volume.
    /// </summary>
    public sealed class MusicService : IMusicService
    {
        private const string ROOT_GO_NAME = "[GDF.Audio] MusicRoot";
        private const string SOURCE_GO_NAME = "MusicSource";
        private const string LOG_NULL_CUE = "[GDF.Audio.MusicService] Play called with null cue.";
        private const string LOG_NO_CLIP = "[GDF.Audio.MusicService] Cue has no clip.";

        private readonly IAudioSettingsService _settings;
        private readonly GameObject _root;
        private readonly List<MusicVoice> _voices = new();
        private readonly List<AudioSource> _freeSources = new();
        private readonly CancellationTokenSource _loopCts = new();

        private MusicVoice _current;
        private double _lastTickTime;
        private bool _isPaused;
        private bool _disposed;

        /// <inheritdoc />
        public MusicCue Current => _current?.Cue;

        /// <inheritdoc />
        public bool IsPlaying => _voices.Count > 0;

        /// <inheritdoc />
        public event Action CurrentChanged;

        /// <inheritdoc />
        public event Action<MusicCue> TrackFinished;

        /// <summary>Creates the music player; its volume follows <paramref name="settings"/> live.</summary>
        /// <param name="settings">Bus volumes and mute flags.</param>
        [Preserve]
        public MusicService(IAudioSettingsService settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));

            _root = new GameObject(ROOT_GO_NAME);
            if (Application.isPlaying)
                UnityEngine.Object.DontDestroyOnLoad(_root);

            _lastTickTime = Now();
            RunLoopAsync(_loopCts.Token).Forget();
        }

        /// <inheritdoc />
        public void Play(MusicCue cue, bool restart = false)
        {
            if (!IsAlive()) return;
            if (cue == null)
            {
                Debug.LogWarning(LOG_NULL_CUE);
                return;
            }
            if (cue.Clip == null)
            {
                Debug.LogWarning(LOG_NO_CLIP);
                return;
            }

            // Playing is resuming: a track left paused under a new one would never finish its fade.
            Resume();

            if (!restart && _current != null && ReferenceEquals(_current.Cue, cue)) return;

            if (_current != null)
                Leave(_current, _current.Cue.FadeOutSeconds);

            MusicVoice voice = new(AcquireSource(), cue)
            {
                Envelope = cue.FadeInSeconds > 0f ? 0f : 1f,
            };
            voice.FadeTo(1f, cue.FadeInSeconds);

            AudioSource source = voice.Source;
            source.clip = cue.Clip;
            source.outputAudioMixerGroup = cue.MixerGroup;
            source.loop = cue.Loop;
            source.ignoreListenerPause = cue.IgnoreListenerPause;
            source.volume = VolumeOf(voice);
            source.Play();

            _voices.Add(voice);
            _current = voice;
            CurrentChanged?.Invoke();
        }

        /// <inheritdoc />
        public void Stop(float? fadeOverrideSeconds = null)
        {
            if (!IsAlive() || _current == null) return;

            MusicVoice stopping = _current;
            _current = null;
            Leave(stopping, fadeOverrideSeconds ?? stopping.Cue.FadeOutSeconds);
            Advance(0f);
            CurrentChanged?.Invoke();
        }

        /// <inheritdoc />
        public void Pause()
        {
            if (!IsAlive() || _isPaused || _voices.Count == 0) return;

            _isPaused = true;
            foreach (MusicVoice voice in _voices)
                voice.Source.Pause();
        }

        /// <inheritdoc />
        public void Resume()
        {
            if (!IsAlive() || !_isPaused) return;

            _isPaused = false;
            _lastTickTime = Now();
            foreach (MusicVoice voice in _voices)
                voice.Source.UnPause();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _loopCts.Cancel();
            _loopCts.Dispose();
            _voices.Clear();
            _freeSources.Clear();
            _current = null;

            if (_root != null) DestroyRoot(_root);
        }

        private async UniTaskVoid RunLoopAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    // A plain Yield takes its promise from UniTask's pool; SuppressCancellationThrow would wrap every
                    // pending frame in a new object, garbage on every frame of the game.
                    await UniTask.Yield(PlayerLoopTiming.Update, token);

                    double now = Now();
                    float deltaSeconds = (float)(now - _lastTickTime);
                    _lastTickTime = now;

                    if (IsAlive())
                        Advance(_isPaused ? 0f : deltaSeconds);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // Dispose stopped the loop.
            }
        }

        private void Advance(float deltaSeconds)
        {
            bool currentEnded = false;
            MusicCue finishedCue = null;

            for (int i = _voices.Count - 1; i >= 0; i--)
            {
                MusicVoice voice = _voices[i];
                AudioSource source = voice.Source;
                if (source == null)
                {
                    _voices.RemoveAt(i);
                    currentEnded |= voice == _current;
                    continue;
                }

                // An instant fade jumps; multiplying infinity by a zero delta would give NaN.
                voice.Envelope = float.IsPositiveInfinity(voice.Rate)
                    ? voice.Target
                    : Mathf.MoveTowards(voice.Envelope, voice.Target, voice.Rate * deltaSeconds);
                source.volume = VolumeOf(voice);

                if (source.isPlaying)
                    voice.HasStarted = true;

                bool faded = voice.Leaving && voice.Envelope <= 0f;
                bool finished = !voice.Cue.Loop && voice.HasStarted && !source.isPlaying && !_isPaused && !IsHeldByListenerPause(source);
                if (!faded && !finished) continue;

                Release(voice);
                _voices.RemoveAt(i);
                if (voice != _current) continue;

                currentEnded = true;
                if (finished && !voice.Leaving)
                    finishedCue = voice.Cue;
            }

            if (!currentEnded) return;

            _current = null;
            CurrentChanged?.Invoke();
            if (finishedCue != null)
                TrackFinished?.Invoke(finishedCue);
        }

        private void Leave(MusicVoice voice, float fadeSeconds)
        {
            voice.Leaving = true;
            voice.FadeTo(0f, Mathf.Max(0f, fadeSeconds));
        }

        private float VolumeOf(MusicVoice voice) =>
            voice.Envelope * Mathf.Clamp01(voice.Cue.Volume) * _settings.GetEffectiveVolume(EAudioBus.Music);

        private static bool IsHeldByListenerPause(AudioSource source) => AudioListener.pause && !source.ignoreListenerPause;

        private AudioSource AcquireSource()
        {
            for (int i = _freeSources.Count - 1; i >= 0; i--)
            {
                AudioSource pooled = _freeSources[i];
                _freeSources.RemoveAt(i);
                if (pooled != null) return pooled;
            }

            GameObject go = new(SOURCE_GO_NAME);
            go.transform.SetParent(_root.transform);
            AudioSource created = go.AddComponent<AudioSource>();
            created.playOnAwake = false;
            return created;
        }

        private void Release(MusicVoice voice)
        {
            AudioSource source = voice.Source;
            source.Stop();
            source.clip = null;
            source.volume = 0f;
            _freeSources.Add(source);
        }

        private bool IsAlive()
        {
            if (_disposed) return false;
            if (_root != null) return true;

            // The root died with the application or a forced cleanup: forget sources that no longer exist.
            _voices.Clear();
            _freeSources.Clear();
            _current = null;
            return false;
        }

        // Real time, not Time.unscaledTime: it also advances in the Editor outside Play Mode.
        private static double Now() => Time.realtimeSinceStartupAsDouble;

        private static void DestroyRoot(GameObject root)
        {
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(root);
            else
                UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
