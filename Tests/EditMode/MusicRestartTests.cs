using System.Linq;
using GDF.Audio.Internal;
using NUnit.Framework;
using UnityEngine;

namespace GDF.Audio.Tests.EditMode
{
    /// <summary>Playing the current track again is ignored, unless the caller asks to restart it.</summary>
    public sealed class MusicRestartTests
    {
        private const string ROOT_NAME = "[GDF.Audio] MusicRoot";
        private const int SAMPLE_RATE = 44100;

        [Test]
        public void Restart_StartsTheCurrentTrackAgain_WithACrossfade()
        {
            AudioClip clip = AudioClip.Create("gdf-test-music", SAMPLE_RATE * 5, 1, SAMPLE_RATE, false);
            AudioSettingsService settings = new(new LocalDataAudioSettingsStore(new InMemoryLocalDataStorage()));
            MusicService music = new(settings);
            try
            {
                MusicCue cue = new() { Clip = clip, Loop = true, Volume = 1f, FadeOutSeconds = 1f };
                int changes = 0;
                music.CurrentChanged += () => changes++;

                music.Play(cue);
                music.Play(cue);
                Assert.That(changes, Is.EqualTo(1), "Playing the current track again changes nothing.");

                music.Play(cue, restart: true);
                Assert.That(changes, Is.EqualTo(2));
                Assert.That(music.Current, Is.SameAs(cue));
                Assert.That(GameObject.Find(ROOT_NAME).GetComponentsInChildren<AudioSource>().Count(source => source.clip == clip), Is.EqualTo(2),
                    "The running copy fades out while the new one starts.");
            }
            finally
            {
                music.Dispose();
                settings.Dispose();
                Object.DestroyImmediate(clip);
            }
        }
    }
}
