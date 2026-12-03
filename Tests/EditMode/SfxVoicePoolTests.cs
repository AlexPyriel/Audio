using System;
using GDF.Audio.Internal;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace GDF.Audio.Tests.EditMode
{
    /// <summary>
    /// The SFX pool: handles, the end of one-shots, fades, voice stealing, the per-cue limits, the muffle and the
    /// listener pause. Time is driven through <c>Advance</c>, so every case is deterministic.
    /// </summary>
    public sealed class SfxVoicePoolTests
    {
        private const int SAMPLE_RATE = 44100;
        private const float CLIP_SECONDS = 1f;

        private AudioClip _clip;
        private AudioSettingsService _settings;
        private SfxService _sfx;

        [SetUp]
        public void SetUp()
        {
            _clip = AudioClip.Create("gdf-test-sfx", (int)(SAMPLE_RATE * CLIP_SECONDS), 1, SAMPLE_RATE, false);
            _settings = new AudioSettingsService(new LocalDataAudioSettingsStore(new InMemoryLocalDataStorage()));
            _sfx = new SfxService(_settings, new SfxServiceConfig(2));
        }

        [TearDown]
        public void TearDown()
        {
            AudioListener.pause = false;
            _sfx.Dispose();
            _settings.Dispose();
            Object.DestroyImmediate(_clip);
        }

        [Test]
        public void Config_NeedsAVoice()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SfxServiceConfig(0));
        }

        [Test]
        public void Stop_MakesTheHandleStale()
        {
            SfxHandle handle = _sfx.Play(Cue());

            Assert.That(handle.Started, Is.True);
            Assert.That(_sfx.IsPlaying(handle), Is.True);

            _sfx.Stop(handle);

            Assert.That(_sfx.IsPlaying(handle), Is.False);
            Assert.That(() => _sfx.Stop(handle), Throws.Nothing);
            Assert.That(_sfx.IsPlaying(default), Is.False);
        }

        [Test]
        public void OneShot_EndsAfterItsLength()
        {
            SfxHandle handle = _sfx.Play(Cue());

            _sfx.Advance(CLIP_SECONDS * 0.5f);
            Assert.That(_sfx.IsPlaying(handle), Is.True);

            _sfx.Advance(CLIP_SECONDS * 0.6f);
            Assert.That(_sfx.IsPlaying(handle), Is.False);
        }

        [Test]
        public void Loop_PlaysUntilStopped_ThenFadesOut()
        {
            SfxHandle handle = _sfx.Play(Cue(), default(SfxPlayArgs).Looped());
            _sfx.Advance(CLIP_SECONDS * 10f);
            Assert.That(_sfx.IsPlaying(handle), Is.True);

            _sfx.Stop(handle, 1f);
            _sfx.Advance(0.5f);
            Assert.That(_sfx.IsPlaying(handle), Is.True);
            Assert.That(_sfx.SourceOf(handle).volume, Is.EqualTo(0.5f).Within(0.01f));

            _sfx.Advance(0.6f);
            Assert.That(_sfx.IsPlaying(handle), Is.False);
        }

        [Test]
        public void Args_SetPositionGainAndRise()
        {
            Vector3 position = new(1f, 2f, 3f);
            SfxHandle handle = _sfx.Play(Cue(spatialBlend: 1f), SfxPlayArgs.At(position).WithGain(0.5f).WithFadeIn(1f));
            AudioSource source = _sfx.SourceOf(handle);

            Assert.That(source.transform.position, Is.EqualTo(position));
            Assert.That(source.spatialBlend, Is.EqualTo(1f));
            Assert.That(source.volume, Is.EqualTo(0f));

            _sfx.Advance(0.5f);
            Assert.That(source.volume, Is.EqualTo(0.25f).Within(0.01f));

            _sfx.Move(handle, Vector3.zero);
            Assert.That(source.transform.position, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void PlayWithoutPosition_IsTwoD()
        {
            SfxHandle handle = _sfx.Play(Cue(spatialBlend: 1f));

            Assert.That(_sfx.SourceOf(handle).spatialBlend, Is.EqualTo(0f));
        }

        [Test]
        public void FullPool_TakesTheLeastImportantOldestVoice()
        {
            SfxCue low = Cue(priority: 200);
            SfxCue high = Cue(priority: 10);
            SfxHandle lowA = _sfx.Play(low);
            SfxHandle lowB = _sfx.Play(low);

            SfxHandle highA = _sfx.Play(high);
            Assert.That(_sfx.IsPlaying(lowA), Is.False);
            Assert.That(_sfx.IsPlaying(lowB), Is.True);
            Assert.That(_sfx.IsPlaying(highA), Is.True);

            SfxHandle highB = _sfx.Play(high);
            Assert.That(_sfx.IsPlaying(lowB), Is.False);

            Assert.That(_sfx.Play(low).Started, Is.False, "A less important sound takes no voice.");

            SfxHandle highC = _sfx.Play(high);
            Assert.That(_sfx.IsPlaying(highA), Is.False, "Among equals the oldest gives way.");
            Assert.That(_sfx.IsPlaying(highB), Is.True);
            Assert.That(_sfx.IsPlaying(highC), Is.True);
        }

        [Test]
        public void FullPool_TakesAFadingVoiceFirst()
        {
            SfxCue high = Cue(priority: 10);
            SfxHandle fading = _sfx.Play(high);
            SfxHandle kept = _sfx.Play(high);
            _sfx.Stop(fading, 1f);

            SfxHandle low = _sfx.Play(Cue(priority: 200));

            Assert.That(_sfx.IsPlaying(low), Is.True);
            Assert.That(_sfx.IsPlaying(fading), Is.False);
            Assert.That(_sfx.IsPlaying(kept), Is.True);
        }

        [Test]
        public void MaxVoices_LimitsOneCue()
        {
            SfxCue cue = Cue();
            cue.MaxVoices = 1;

            Assert.That(_sfx.Play(cue).Started, Is.True);
            Assert.That(_sfx.Play(cue).Started, Is.False);
        }

        [Test]
        public void Cooldown_SkipsTooEarlyPlays()
        {
            SfxCue cue = Cue();
            cue.CooldownSeconds = 0.5f;

            Assert.That(_sfx.Play(cue).Started, Is.True);
            Assert.That(_sfx.Play(cue).Started, Is.False);

            _sfx.Advance(0.6f);
            Assert.That(_sfx.Play(cue).Started, Is.True);
        }

        [Test]
        public void Muffle_ReachesPlayingAndLaterMarkedSounds_Only()
        {
            SfxCue outdoor = Cue();
            outdoor.Muffled = true;
            SfxHandle before = _sfx.Play(outdoor);
            SfxHandle clear = _sfx.Play(Cue());

            _sfx.SetMuffle(500f, 0.5f);

            Assert.That(_sfx.FilterOf(before).enabled, Is.True);
            Assert.That(_sfx.FilterOf(before).cutoffFrequency, Is.EqualTo(500f));
            Assert.That(_sfx.SourceOf(before).volume, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(_sfx.FilterOf(clear).enabled, Is.False);
            Assert.That(_sfx.SourceOf(clear).volume, Is.EqualTo(1f).Within(0.001f));

            _sfx.StopAll();
            SfxHandle after = _sfx.Play(outdoor);
            Assert.That(_sfx.FilterOf(after).enabled, Is.True);
            Assert.That(_sfx.SourceOf(after).volume, Is.EqualTo(0.5f).Within(0.001f));

            _sfx.ClearMuffle();
            Assert.That(_sfx.FilterOf(after).enabled, Is.False);
            Assert.That(_sfx.SourceOf(after).volume, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void ListenerPause_HoldsGameplaySounds_NotInterfaceOnes()
        {
            SfxHandle gameplay = _sfx.Play(Cue());
            SfxCue interfaceCue = Cue();
            interfaceCue.IgnoreListenerPause = true;
            SfxHandle ui = _sfx.Play(interfaceCue);

            AudioListener.pause = true;
            _sfx.Advance(CLIP_SECONDS * 2f);

            Assert.That(_sfx.IsPlaying(gameplay), Is.True);
            Assert.That(_sfx.IsPlaying(ui), Is.False);

            AudioListener.pause = false;
            _sfx.Advance(CLIP_SECONDS * 1.1f);
            Assert.That(_sfx.IsPlaying(gameplay), Is.False);
        }

        [Test]
        public void BusVolume_ReachesPlayingSounds()
        {
            SfxHandle handle = _sfx.Play(Cue(), default(SfxPlayArgs).Looped());

            _settings.SetVolume(EAudioBus.Sfx, 0.5f);

            Assert.That(_sfx.SourceOf(handle).volume, Is.EqualTo(0.25f).Within(0.001f));
        }

        [Test]
        public void PlayMoveStop_DoNotAllocate()
        {
            SfxCue cue = Cue();
            SfxPlayArgs args = SfxPlayArgs.At(Vector3.one).WithGain(0.5f);
            Vector3 elsewhere = Vector3.up;
            bool playing = false;
            TestDelegate cycle = () =>
            {
                SfxHandle handle = _sfx.Play(cue, args);
                _sfx.Move(handle, elsewhere);
                playing = _sfx.IsPlaying(handle);
                _sfx.Stop(handle);
            };
            cycle();

            Assert.That(cycle, Is.Not.AllocatingGCMemory());
            Assert.That(playing, NUnit.Framework.Is.True);
        }

        private SfxCue Cue(int priority = 128, float spatialBlend = 0f) =>
            new() { Clips = new[] { _clip }, Volume = 1f, PitchRange = Vector2.one, Priority = priority, SpatialBlend = spatialBlend };
    }
}
