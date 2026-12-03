using System.Collections;
using GDF.Audio.Internal;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace GDF.Audio.Tests.EditMode
{
    /// <summary>Settings survive storage failures, do not write on every slider step, and honour a storage reset.</summary>
    public sealed class AudioSettingsResilienceTests
    {
        private const int SLIDER_STEPS = 30;
        private const int SETTLE_MILLISECONDS = 1500;

        [Test]
        public void Constructor_StorageCannotWrite_StartsWithDefaults()
        {
            InMemoryLocalDataStorage storage = new() { FailSaves = true };
            LogAssert.ignoreFailingMessages = true;

            AudioSettingsService service = null;
            Assert.DoesNotThrow(() => service = new AudioSettingsService(new LocalDataAudioSettingsStore(storage)));
            Assert.AreEqual(1f, service.GetVolume(EAudioBus.Music));
            service.Dispose();
        }

        [Test]
        public void SetVolume_StorageCannotWrite_KeepsVolumeForSession()
        {
            InMemoryLocalDataStorage storage = new();
            AudioSettingsService service = new(new LocalDataAudioSettingsStore(storage));
            storage.FailSaves = true;
            LogAssert.ignoreFailingMessages = true;

            Assert.DoesNotThrow(() => service.SetVolume(EAudioBus.Music, 0.3f));
            Assert.AreEqual(0.3f, service.GetVolume(EAudioBus.Music), 0.0001f);

            // Disposing flushes the pending write here, inside the test that expects the failure.
            Assert.DoesNotThrow(service.Dispose);
        }

        [UnityTest]
        public IEnumerator SliderDrag_WritesOnceAfterSettling() => UniTask.ToCoroutine(async () =>
        {
            InMemoryLocalDataStorage storage = new();
            AudioSettingsService service = new(new LocalDataAudioSettingsStore(storage));
            int before = storage.SaveCount;

            for (int i = 1; i <= SLIDER_STEPS; i++)
                service.SetVolume(EAudioBus.Music, i / (float)SLIDER_STEPS);

            await UniTask.Delay(SETTLE_MILLISECONDS, DelayType.Realtime);

            Assert.AreEqual(before + 1, storage.SaveCount);
            Assert.AreEqual(1f, ((AudioSettingsData)storage.LastSaved).MusicVolume);
            service.Dispose();
        });

        [Test]
        public void StorageReset_DropsOldSettings()
        {
            InMemoryLocalDataStorage storage = new();
            AudioSettingsService service = new(new LocalDataAudioSettingsStore(storage));
            service.SetVolume(EAudioBus.Master, 0.2f);
            bool masterChanged = false;
            service.VolumeChanged += bus => masterChanged |= bus == EAudioBus.Master;

            storage.DeleteAll();

            Assert.AreEqual(1f, service.GetVolume(EAudioBus.Master), "Reset must bring defaults back.");
            Assert.IsTrue(masterChanged, "Listeners must hear about the reset.");
            service.Dispose();
        }
    }
}
