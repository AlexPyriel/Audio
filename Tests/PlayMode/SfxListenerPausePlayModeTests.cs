using System.Collections;
using System.Linq;
using GDF.Audio.Internal;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GDF.Audio.Tests.PlayMode
{
    /// <summary>Audit suspicion: a sound played in the frame the listener unpauses recycles gameplay sounds still frozen.</summary>
    public sealed class SfxListenerPausePlayModeTests
    {
        private const string ROOT_NAME = "[GDF.Audio] SfxRoot";

        [UnityTest]
        public IEnumerator PlayOnUnpauseFrame_KeepsFrozenGameplaySound()
        {
            AudioClip clip = AudioClip.Create("gdf-test-sfx", 44100 * 3, 1, 44100, false);
            GameObject listener = new("gdf-test-listener", typeof(AudioListener));
            SfxService sfx = new(new AudioSettingsService(new LocalDataAudioSettingsStore(new PlayModeLocalDataStorage())));
            try
            {
                sfx.Play(new SfxCue { Clips = new[] { clip }, IgnoreListenerPause = false });
                yield return null;

                AudioListener.pause = true;
                yield return null;
                AudioListener.pause = false;
                sfx.Play(new SfxCue { Clips = new[] { clip }, IgnoreListenerPause = true });
                yield return null;

                Assert.AreEqual(2, GameObject.Find(ROOT_NAME).GetComponentsInChildren<AudioSource>().Count(source => source.clip == clip && source.isPlaying));
            }
            finally
            {
                AudioListener.pause = false;
                sfx.Dispose();
                Object.Destroy(clip);
                Object.Destroy(listener);
            }
        }
    }
}
