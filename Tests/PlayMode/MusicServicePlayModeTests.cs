using System.Collections;
using System.Linq;
using GDF.Audio.Internal;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GDF.Audio.Tests.PlayMode
{
    /// <summary>Music behaviour on real audio sources and real frames.</summary>
    public sealed class MusicServicePlayModeTests
    {
        private const string ROOT_NAME = "[GDF.Audio] MusicRoot";
        private const float FADE = 0.6f;
        private const int SAMPLE_RATE = 44100;

        private AudioSettingsService _settings;
        private MusicService _music;
        private AudioClip _longClip;
        private AudioClip _shortClip;
        private GameObject _listener;

        [SetUp]
        public void SetUp()
        {
            // A scene without a listener logs a warning every frame; a real game always has one.
            _listener = new GameObject("gdf-test-listener", typeof(AudioListener));
            _longClip = AudioClip.Create("gdf-test-long", SAMPLE_RATE * 5, 1, SAMPLE_RATE, false);
            _shortClip = AudioClip.Create("gdf-test-short", SAMPLE_RATE / 5, 1, SAMPLE_RATE, false);
            _settings = new AudioSettingsService(new LocalDataAudioSettingsStore(new PlayModeLocalDataStorage()));
            _music = new MusicService(_settings);
        }

        [TearDown]
        public void TearDown()
        {
            _music.Dispose();
            Object.Destroy(_listener);
            Object.Destroy(_longClip);
            Object.Destroy(_shortClip);
        }

        [UnityTest]
        public IEnumerator Stop_DuringFadeIn_SilencesEverything()
        {
            _music.Play(Cue(_longClip, fadeIn: FADE));
            yield return new WaitForSecondsRealtime(FADE / 3f);

            _music.Stop(0f);
            yield return null;
            yield return null;

            Assert.IsFalse(Sources().Any(source => source.isPlaying), "A source still plays after Stop(0).");
            Assert.IsFalse(_music.IsPlaying);
        }

        [UnityTest]
        public IEnumerator MuteDuringFade_EndsSilent()
        {
            _music.Play(Cue(_longClip, fadeIn: FADE));
            yield return new WaitForSecondsRealtime(FADE / 3f);

            _settings.SetMuted(EAudioBus.Music, true);
            yield return new WaitForSecondsRealtime(FADE);

            Assert.IsTrue(Sources().Where(source => source.isPlaying).All(source => source.volume == 0f), "Muted music is audible.");
        }

        [UnityTest]
        public IEnumerator PlayDuringCrossfade_DoesNotCutAudibleTrack()
        {
            AudioClip clipB = AudioClip.Create("gdf-test-b", SAMPLE_RATE * 5, 1, SAMPLE_RATE, false);
            AudioClip clipC = AudioClip.Create("gdf-test-c", SAMPLE_RATE * 5, 1, SAMPLE_RATE, false);
            try
            {
                _music.Play(Cue(_longClip, fadeOut: FADE));
                yield return new WaitForSecondsRealtime(0.1f);
                _music.Play(Cue(clipB, fadeIn: FADE, fadeOut: FADE));
                yield return new WaitForSecondsRealtime(FADE / 2f);
                float before = VolumeOf(clipB);
                Assert.Greater(before, 0.1f, "Track B never became audible.");

                _music.Play(Cue(clipC, fadeIn: FADE));
                yield return null;
                yield return null;

                Assert.Greater(VolumeOf(clipB), before * 0.5f, "Track B was cut instead of fading out.");
            }
            finally
            {
                Object.Destroy(clipB);
                Object.Destroy(clipC);
            }
        }

        [UnityTest]
        public IEnumerator PlayDuringFadeOut_KeepsOutgoingTrackAudible()
        {
            _music.Play(Cue(_longClip, fadeOut: FADE * 2f));
            yield return new WaitForSecondsRealtime(0.1f);
            _music.Stop();
            yield return new WaitForSecondsRealtime(FADE / 2f);

            _music.Play(Cue(_longClip, fadeIn: FADE));
            yield return null;
            yield return null;

            Assert.Greater(Sources().Sum(source => source.isPlaying ? source.volume : 0f), 0.2f, "The fading track was cut.");
        }

        [UnityTest]
        public IEnumerator IsPlaying_DuringFadeOut_True()
        {
            _music.Play(Cue(_longClip, fadeOut: FADE));
            yield return new WaitForSecondsRealtime(0.1f);

            _music.Stop();
            yield return null;

            Assert.IsTrue(_music.IsPlaying);
        }

        [UnityTest]
        public IEnumerator OneShot_AfterNaturalEnd_CanPlayAgain()
        {
            MusicCue stinger = Cue(_shortClip, loop: false);
            _music.Play(stinger);
            yield return new WaitForSecondsRealtime(0.6f);

            Assert.IsFalse(_music.IsPlaying, "A finished one-shot still reports playing.");
            Assert.IsNull(_music.Current);

            _music.Play(stinger);
            yield return null;
            Assert.IsTrue(Sources().Any(source => source.isPlaying), "Replaying the finished one-shot is silent.");
        }

        [UnityTest]
        public IEnumerator Pause_FreezesFade()
        {
            _music.Play(Cue(_longClip, fadeIn: FADE));
            yield return new WaitForSecondsRealtime(FADE / 3f);

            _music.Pause();
            float paused = Sources().Max(source => source.volume);
            yield return new WaitForSecondsRealtime(FADE);

            Assert.AreEqual(paused, Sources().Max(source => source.volume), 0.01f, "The fade went on while paused.");
        }

        [UnityTest]
        public IEnumerator PlayWhilePaused_LeavesNoSourceStuckPaused()
        {
            _music.Play(Cue(_longClip));
            yield return new WaitForSecondsRealtime(0.1f);
            _music.Pause();

            _music.Play(Cue(_longClip, fadeIn: 0.2f, fadeOut: 0.2f));
            yield return new WaitForSecondsRealtime(0.5f);

            Assert.AreEqual(1, Sources().Count(source => source.clip != null), "An old track was left parked on a source.");
            Assert.IsTrue(Sources().Single(source => source.clip != null).isPlaying);
        }

        [UnityTest]
        public IEnumerator DestroyedRoot_CallsDoNotThrow()
        {
            _music.Play(Cue(_longClip, fadeIn: FADE));
            yield return null;
            Object.Destroy(GameObject.Find(ROOT_NAME));
            yield return null;

            Assert.DoesNotThrow(() =>
            {
                _music.Stop();
                _music.Play(Cue(_longClip));
                _music.Pause();
                _music.Resume();
            });
            yield return new WaitForSecondsRealtime(FADE);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TrackFinished_RaisedWhenATrackEndsByItself()
        {
            MusicCue track = Cue(_shortClip, loop: false);
            MusicCue finished = null;
            _music.TrackFinished += cue => finished = cue;

            _music.Play(track);
            yield return new WaitForSecondsRealtime(_shortClip.length + 0.4f);

            Assert.AreSame(track, finished);
            Assert.IsNull(_music.Current);
        }

        [UnityTest]
        public IEnumerator TrackFinished_NotRaisedForStopOrReplacement()
        {
            int finished = 0;
            _music.TrackFinished += _ => finished++;

            _music.Play(Cue(_longClip, loop: false));
            yield return null;
            _music.Play(Cue(_shortClip, loop: false));
            yield return null;
            _music.Stop(0f);
            yield return new WaitForSecondsRealtime(_shortClip.length + 0.4f);

            Assert.AreEqual(0, finished);
        }

        private static MusicCue Cue(AudioClip clip, float fadeIn = 0f, float fadeOut = 0f, bool loop = true) =>
            new() { Clip = clip, FadeInSeconds = fadeIn, FadeOutSeconds = fadeOut, Loop = loop, Volume = 1f };

        private static float VolumeOf(AudioClip clip) =>
            Sources().Where(source => source.clip == clip && source.isPlaying).Sum(source => source.volume);

        private static AudioSource[] Sources()
        {
            GameObject root = GameObject.Find(ROOT_NAME);
            return root == null ? new AudioSource[0] : root.GetComponentsInChildren<AudioSource>(true);
        }
    }
}
