using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Scripting;

namespace GDF.Audio.Internal
{
    /// <summary>
    /// Default <see cref="ISfxService"/> implementation: a fixed pool of voices, each an <see cref="AudioSource"/> with a
    /// disabled <see cref="AudioLowPassFilter"/>, created once under a <c>DontDestroyOnLoad</c> root. Cooldown and the
    /// per-cue voice limit are tracked by cue reference; reuse cue values across calls. Fades and the end of one-shots
    /// advance on real time every frame; a voice frozen by <c>AudioListener.pause</c> waits.
    /// </summary>
    public sealed class SfxService : ISfxService
    {
        private const string ROOT_GO_NAME = "[GDF.Audio] SfxRoot";
        private const string VOICE_GO_NAME = "SfxVoice";
        private const string LOG_NULL_CUE = "[GDF.Audio.SfxService] Play called with null cue.";
        private const string LOG_NO_CLIPS = "[GDF.Audio.SfxService] Cue has no clips.";
        private const string LOG_NULL_CLIP = "[GDF.Audio.SfxService] Selected clip is null.";
        private const float OPEN_CUTOFF_HZ = 22000f;
        private const float MIN_CUTOFF_HZ = 10f;
        private const float MIN_PITCH = 0.01f;
        private const float MAX_DOPPLER = 5f;

        private readonly IAudioSettingsService _settings;
        private readonly GameObject _root;
        private readonly Voice[] _voices;
        private readonly Dictionary<SfxCue, float> _lastPlayTime = new();
        private readonly CancellationTokenSource _loopCts = new();

        private double _lastTickTime;
        private float _time;
        private float _bus;
        private bool _muffled;
        private float _muffleCutoffHz = OPEN_CUTOFF_HZ;
        private float _muffleVolume = 1f;
        private int _order;
        private bool _disposed;

        /// <summary>Creates the voices; their volumes follow <paramref name="settings"/> live.</summary>
        /// <param name="settings">Bus volumes and mute flags.</param>
        /// <param name="config">Size of the pool; <see langword="null"/> uses <see cref="SfxServiceConfig.Default"/>.</param>
        [Preserve]
        public SfxService(IAudioSettingsService settings, SfxServiceConfig config = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            config ??= SfxServiceConfig.Default();

            _root = new GameObject(ROOT_GO_NAME);
            if (Application.isPlaying)
                UnityEngine.Object.DontDestroyOnLoad(_root);

            _voices = new Voice[config.Voices];
            for (int i = 0; i < _voices.Length; i++)
                _voices[i] = CreateVoice(i);

            _bus = _settings.GetEffectiveVolume(EAudioBus.Sfx);
            _settings.VolumeChanged += OnSettingsChanged;
            _settings.MutedChanged += OnSettingsChanged;

            _lastTickTime = Now();
            RunLoopAsync(_loopCts.Token).Forget();
        }

        /// <inheritdoc />
        public SfxHandle Play(SfxCue cue) => PlayInternal(cue, default);

        /// <inheritdoc />
        public SfxHandle Play(SfxCue cue, Vector3 worldPosition) => PlayInternal(cue, SfxPlayArgs.At(worldPosition));

        /// <inheritdoc />
        public SfxHandle Play(SfxCue cue, SfxPlayArgs args) => PlayInternal(cue, args);

        /// <inheritdoc />
        public void Stop(SfxHandle handle, float fadeSeconds = 0f)
        {
            if (TryGet(handle, out Voice voice))
                FadeOut(voice, fadeSeconds);
        }

        /// <inheritdoc />
        public void Move(SfxHandle handle, Vector3 worldPosition)
        {
            if (TryGet(handle, out Voice voice))
                voice.Source.transform.position = worldPosition;
        }

        /// <inheritdoc />
        public bool IsPlaying(SfxHandle handle) => TryGet(handle, out Voice _);

        /// <inheritdoc />
        public void Stop(SfxCue cue, float fadeSeconds = 0f)
        {
            if (cue == null || !IsAlive())
                return;

            for (int i = 0; i < _voices.Length; i++)
            {
                Voice voice = _voices[i];
                if (voice.Active && ReferenceEquals(voice.Cue, cue))
                    FadeOut(voice, fadeSeconds);
            }
        }

        /// <inheritdoc />
        public void StopAll()
        {
            if (!IsAlive())
                return;

            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i].Active)
                    Release(_voices[i]);
            }
        }

        /// <inheritdoc />
        public void SetMuffle(float cutoffHz, float volume)
        {
            if (!IsAlive())
                return;

            _muffled = true;
            _muffleCutoffHz = Mathf.Clamp(cutoffHz, MIN_CUTOFF_HZ, OPEN_CUTOFF_HZ);
            _muffleVolume = Mathf.Clamp01(volume);
            ApplyToMuffled();
        }

        /// <inheritdoc />
        public void ClearMuffle()
        {
            if (!IsAlive() || !_muffled)
                return;

            _muffled = false;
            _muffleCutoffHz = OPEN_CUTOFF_HZ;
            _muffleVolume = 1f;
            ApplyToMuffled();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _loopCts.Cancel();
            _loopCts.Dispose();
            _settings.VolumeChanged -= OnSettingsChanged;
            _settings.MutedChanged -= OnSettingsChanged;

            for (int i = 0; i < _voices.Length; i++)
            {
                AudioSource source = _voices[i].Source;
                if (source != null)
                    source.Stop();

                _voices[i].Active = false;
            }

            _lastPlayTime.Clear();
            if (_root != null)
                DestroyRoot(_root);
        }

        /// <summary>Advances fades, cooldowns and the end of one-shots; the frame loop calls it, tests call it directly.</summary>
        /// <param name="deltaSeconds">Real time since the last call, in seconds.</param>
        internal void Advance(float deltaSeconds)
        {
            if (!IsAlive())
                return;

            _time += deltaSeconds;
            bool listenerPaused = AudioListener.pause;
            for (int i = 0; i < _voices.Length; i++)
            {
                Voice voice = _voices[i];
                if (!voice.Active || (listenerPaused && !voice.Cue.IgnoreListenerPause))
                    continue;

                if (voice.FadeRate > 0f)
                {
                    voice.Fade -= voice.FadeRate * deltaSeconds;
                    if (voice.Fade <= 0f)
                    {
                        Release(voice);
                        continue;
                    }

                    Apply(voice);
                }
                else if (voice.RiseRate > 0f)
                {
                    voice.Fade = Mathf.Min(1f, voice.Fade + voice.RiseRate * deltaSeconds);
                    if (voice.Fade >= 1f)
                        voice.RiseRate = 0f;

                    Apply(voice);
                }

                if (voice.Loop)
                    continue;

                voice.Remaining -= deltaSeconds;
                if (voice.Remaining <= 0f)
                    Release(voice);
            }
        }

        /// <summary>The source a handle plays on, for tests of position, volume and filter; <see langword="null"/> when stale.</summary>
        internal AudioSource SourceOf(SfxHandle handle) => TryGet(handle, out Voice voice) ? voice.Source : null;

        /// <summary>The filter of a handle's voice, for tests; <see langword="null"/> when stale.</summary>
        internal AudioLowPassFilter FilterOf(SfxHandle handle) => TryGet(handle, out Voice voice) ? voice.Filter : null;

        private SfxHandle PlayInternal(SfxCue cue, SfxPlayArgs args)
        {
            if (!IsAlive())
                return default;

            if (cue == null)
            {
                Debug.LogWarning(LOG_NULL_CUE);
                return default;
            }

            if (cue.Clips == null || cue.Clips.Length == 0)
            {
                Debug.LogWarning(LOG_NO_CLIPS);
                return default;
            }

            if (cue.CooldownSeconds > 0f && _lastPlayTime.TryGetValue(cue, out float lastPlay) && _time - lastPlay < cue.CooldownSeconds)
                return default;

            if (cue.MaxVoices > 0 && CountPlaying(cue) >= cue.MaxVoices)
                return default;

            AudioClip clip = cue.Clips[UnityEngine.Random.Range(0, cue.Clips.Length)];
            if (clip == null)
            {
                Debug.LogWarning(LOG_NULL_CLIP);
                return default;
            }

            int priority = Mathf.Clamp(cue.Priority, 0, 255);
            int slot = FreeSlot();
            if (slot < 0)
            {
                slot = Victim(priority);
                if (slot < 0)
                    return default;

                Release(_voices[slot]);
            }

            Voice voice = _voices[slot];
            Start(voice, cue, clip, priority, args);
            _lastPlayTime[cue] = _time;
            return new SfxHandle(slot, voice.Generation);
        }

        private void Start(Voice voice, SfxCue cue, AudioClip clip, int priority, SfxPlayArgs args)
        {
            AudioSource source = voice.Source;
            float pitch = UnityEngine.Random.Range(cue.PitchRange.x, cue.PitchRange.y);
            bool loop = args.Loop || cue.Loop;

            source.clip = clip;
            source.pitch = pitch;
            source.priority = priority;
            source.loop = loop;
            source.outputAudioMixerGroup = cue.MixerGroup;
            source.ignoreListenerPause = cue.IgnoreListenerPause;
            source.spatialBlend = args.Positioned ? Mathf.Clamp01(cue.SpatialBlend) : 0f;
            // Every play sets the whole fall-off, so a reused voice keeps nothing of the cue it played before.
            float minDistance = Mathf.Max(0f, cue.MinDistance);
            source.rolloffMode = cue.Rolloff == ESfxRolloff.Linear ? AudioRolloffMode.Linear : AudioRolloffMode.Logarithmic;
            source.minDistance = minDistance;
            source.maxDistance = Mathf.Max(minDistance, cue.MaxDistance);
            source.dopplerLevel = Mathf.Clamp(cue.DopplerLevel, 0f, MAX_DOPPLER);
            if (args.Positioned)
                source.transform.position = args.Position;
            else
                source.transform.localPosition = Vector3.zero;

            voice.Active = true;
            voice.Cue = cue;
            voice.Loop = loop;
            voice.Remaining = clip.length / Mathf.Max(Mathf.Abs(pitch), MIN_PITCH);
            voice.Volume = Mathf.Clamp01(cue.Volume) * args.Gain;
            voice.RiseRate = args.FadeInSeconds > 0f ? 1f / args.FadeInSeconds : 0f;
            voice.Fade = args.FadeInSeconds > 0f ? 0f : 1f;
            voice.FadeRate = 0f;
            voice.Priority = priority;
            voice.Order = ++_order;
            Apply(voice);
            source.Play();
            // Copies of one loop started together would sound in phase: each starts at its own point of the clip.
            if (loop && cue.RandomLoopStart && clip.samples > 1)
                source.timeSamples = UnityEngine.Random.Range(0, clip.samples);
        }

        private void FadeOut(Voice voice, float fadeSeconds)
        {
            if (fadeSeconds <= 0f)
            {
                Release(voice);
                return;
            }

            voice.FadeRate = Mathf.Max(voice.FadeRate, 1f / fadeSeconds);
            voice.RiseRate = 0f;
        }

        private void Release(Voice voice)
        {
            voice.Active = false;
            voice.Cue = null;
            voice.Generation++;
            if (voice.Source == null)
                return;

            voice.Source.Stop();
            voice.Source.clip = null;
            voice.Source.outputAudioMixerGroup = null;
            if (voice.Filter != null)
                voice.Filter.enabled = false;
        }

        private void Apply(Voice voice)
        {
            if (voice.Source == null)
                return;

            bool muffled = _muffled && voice.Cue.Muffled;
            voice.Source.volume = _bus * voice.Volume * voice.Fade * (muffled ? _muffleVolume : 1f);
            if (voice.Filter == null)
                return;

            voice.Filter.enabled = muffled;
            if (muffled)
                voice.Filter.cutoffFrequency = _muffleCutoffHz;
        }

        private void ApplyToMuffled()
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                Voice voice = _voices[i];
                if (voice.Active && voice.Cue.Muffled)
                    Apply(voice);
            }
        }

        private int CountPlaying(SfxCue cue)
        {
            int count = 0;
            for (int i = 0; i < _voices.Length; i++)
            {
                Voice voice = _voices[i];
                if (voice.Active && voice.FadeRate <= 0f && ReferenceEquals(voice.Cue, cue))
                    count++;
            }

            return count;
        }

        private int FreeSlot()
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                if (!_voices[i].Active)
                    return i;
            }

            return -1;
        }

        // The voice a sound of this priority takes: a fading voice first, then the least important one (a larger number
        // on Unity's scale), the oldest among equals. None when every voice matters more than the new sound.
        private int Victim(int priority)
        {
            int victim = 0;
            for (int i = 1; i < _voices.Length; i++)
            {
                if (Worse(_voices[i], _voices[victim]))
                    victim = i;
            }

            Voice chosen = _voices[victim];
            return chosen.FadeRate > 0f || chosen.Priority >= priority ? victim : -1;
        }

        private static bool Worse(Voice candidate, Voice current)
        {
            bool candidateFading = candidate.FadeRate > 0f;
            bool currentFading = current.FadeRate > 0f;
            if (candidateFading != currentFading)
                return candidateFading;

            if (candidate.Priority != current.Priority)
                return candidate.Priority > current.Priority;

            return candidate.Order < current.Order;
        }

        private bool TryGet(SfxHandle handle, out Voice voice)
        {
            voice = null;
            if (!handle.Started || handle.Voice < 0 || handle.Voice >= _voices.Length || !IsAlive())
                return false;

            Voice candidate = _voices[handle.Voice];
            if (!candidate.Active || candidate.Generation != handle.Generation || candidate.Source == null)
                return false;

            voice = candidate;
            return true;
        }

        private bool IsAlive()
        {
            if (_disposed)
                return false;

            if (_root != null)
                return true;

            // The root died with the application or a forced cleanup: every call is silent from now on.
            for (int i = 0; i < _voices.Length; i++)
                _voices[i].Active = false;

            return false;
        }

        private void OnSettingsChanged(EAudioBus bus)
        {
            if (bus != EAudioBus.Sfx && bus != EAudioBus.Master)
                return;

            _bus = _settings.GetEffectiveVolume(EAudioBus.Sfx);
            if (!IsAlive())
                return;

            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i].Active)
                    Apply(_voices[i]);
            }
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
                    Advance(deltaSeconds);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // Dispose stopped the loop.
            }
        }

        private Voice CreateVoice(int index)
        {
            GameObject go = new(VOICE_GO_NAME + index);
            go.transform.SetParent(_root.transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            AudioLowPassFilter filter = go.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = OPEN_CUTOFF_HZ;
            filter.enabled = false;
            return new Voice(source, filter);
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

        // One voice of the pool and what it plays now.
        private sealed class Voice
        {
            public readonly AudioSource Source;
            public readonly AudioLowPassFilter Filter;
            public bool Active;
            public int Generation = 1;
            public SfxCue Cue;
            public bool Loop;
            public float Remaining;
            public float Volume;
            public float Fade;
            public float FadeRate;
            public float RiseRate;
            public int Priority;
            public int Order;

            public Voice(AudioSource source, AudioLowPassFilter filter)
            {
                Source = source;
                Filter = filter;
            }
        }
    }
}
