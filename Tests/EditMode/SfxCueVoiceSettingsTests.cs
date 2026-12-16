using GDF.Audio.Internal;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GDF.Audio.Tests.EditMode
{
    /// <summary>
    /// The fall-off, Doppler and loop start of a cue reach the voice that plays it: a default cue keeps Unity's
    /// <c>AudioSource</c> values, a configured cue sets its own, and a reused voice keeps nothing of the cue before.
    /// </summary>
    public sealed class SfxCueVoiceSettingsTests
    {
        private const int SAMPLE_RATE = 44100;
        private const int RANDOM_SEED = 7;
        private const float CONFIGURED_MIN = 3f;
        private const float CONFIGURED_MAX = 31f;

        private AudioClip _clip;
        private AudioSettingsService _settings;
        private SfxService _sfx;

        [SetUp]
        public void SetUp()
        {
            _clip = AudioClip.Create("gdf-test-sfx-falloff", SAMPLE_RATE, 1, SAMPLE_RATE, false);
            _settings = new AudioSettingsService(new LocalDataAudioSettingsStore(new InMemoryLocalDataStorage()));
            _sfx = new SfxService(_settings, new SfxServiceConfig(1));
        }

        [TearDown]
        public void TearDown()
        {
            _sfx.Dispose();
            _settings.Dispose();
            Object.DestroyImmediate(_clip);
        }

        [Test]
        public void Play_DefaultCue_VoiceKeepsUnityFalloff()
        {
            AudioSource source = _sfx.SourceOf(_sfx.Play(Cue(), Vector3.zero));

            Assert.That(source.rolloffMode, Is.EqualTo(AudioRolloffMode.Logarithmic));
            Assert.That(source.minDistance, Is.EqualTo(1f));
            Assert.That(source.maxDistance, Is.EqualTo(500f));
            Assert.That(source.dopplerLevel, Is.EqualTo(1f));
        }

        [Test]
        public void Play_ConfiguredCue_VoiceTakesItsFalloff()
        {
            AudioSource source = _sfx.SourceOf(_sfx.Play(Configured(), Vector3.zero));

            Assert.That(source.rolloffMode, Is.EqualTo(AudioRolloffMode.Linear));
            Assert.That(source.minDistance, Is.EqualTo(CONFIGURED_MIN));
            Assert.That(source.maxDistance, Is.EqualTo(CONFIGURED_MAX));
            Assert.That(source.dopplerLevel, Is.EqualTo(0f));
        }

        [Test]
        public void Play_ReusedVoice_TakesTheNewCueFalloff()
        {
            _sfx.Stop(_sfx.Play(Configured(), Vector3.zero));

            AudioSource source = _sfx.SourceOf(_sfx.Play(Cue(), Vector3.zero));

            Assert.That(source.rolloffMode, Is.EqualTo(AudioRolloffMode.Logarithmic));
            Assert.That(source.minDistance, Is.EqualTo(1f));
            Assert.That(source.maxDistance, Is.EqualTo(500f));
            Assert.That(source.dopplerLevel, Is.EqualTo(1f));
        }

        [Test]
        public void Play_MaxBelowMin_PlaysAsMin()
        {
            SfxCue cue = Cue();
            cue.MinDistance = 10f;
            cue.MaxDistance = 2f;

            AudioSource source = _sfx.SourceOf(_sfx.Play(cue, Vector3.zero));

            Assert.That(source.minDistance, Is.EqualTo(10f));
            Assert.That(source.maxDistance, Is.EqualTo(10f));
        }

        [Test]
        public void Loop_RandomLoopStart_StartsInsideTheClip()
        {
            SfxCue cue = Cue();
            cue.Loop = true;
            cue.RandomLoopStart = true;
            Random.InitState(RANDOM_SEED);

            AudioSource source = _sfx.SourceOf(_sfx.Play(cue));

            Assert.That(source.timeSamples, Is.GreaterThan(0).And.LessThan(_clip.samples));
        }

        [Test]
        public void Loop_WithoutRandomLoopStart_StartsAtTheBeginning()
        {
            SfxCue cue = Cue();
            cue.Loop = true;
            Random.InitState(RANDOM_SEED);

            AudioSource source = _sfx.SourceOf(_sfx.Play(cue));

            Assert.That(source.timeSamples, Is.EqualTo(0));
        }

        [Test]
        public void OneShot_RandomLoopStart_StartsAtTheBeginning()
        {
            SfxCue cue = Cue();
            cue.RandomLoopStart = true;
            Random.InitState(RANDOM_SEED);

            AudioSource source = _sfx.SourceOf(_sfx.Play(cue));

            Assert.That(source.timeSamples, Is.EqualTo(0));
        }

        [Test]
        public void Load_CueSavedBeforeTheFalloffFields_GetsUnityDefaults()
        {
            CueCatalogFixture catalog = ScriptableObject.CreateInstance<CueCatalogFixture>();
            try
            {
                // A cue as 5.0 saved it: no fall-off, Doppler or loop-start fields.
                JsonUtility.FromJsonOverwrite(
                    "{\"Sfx\":[{\"Volume\":0.5,\"PitchRange\":{\"x\":1,\"y\":1},\"Priority\":128,\"SpatialBlend\":1}],\"Music\":[]}",
                    catalog);

                SfxCue cue = catalog.Sfx[0];
                Assert.That(cue.Volume, Is.EqualTo(0.5f));
                Assert.That(cue.Rolloff, Is.EqualTo(ESfxRolloff.Logarithmic));
                Assert.That(cue.MinDistance, Is.EqualTo(1f));
                Assert.That(cue.MaxDistance, Is.EqualTo(500f));
                Assert.That(cue.DopplerLevel, Is.EqualTo(1f));
                Assert.That(cue.RandomLoopStart, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        private SfxCue Cue() =>
            new() { Clips = new[] { _clip }, Volume = 1f, PitchRange = Vector2.one, SpatialBlend = 1f };

        private SfxCue Configured()
        {
            SfxCue cue = Cue();
            cue.Rolloff = ESfxRolloff.Linear;
            cue.MinDistance = CONFIGURED_MIN;
            cue.MaxDistance = CONFIGURED_MAX;
            cue.DopplerLevel = 0f;
            return cue;
        }
    }
}
