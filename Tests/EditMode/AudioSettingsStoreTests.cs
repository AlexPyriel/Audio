using GDF.Audio.Internal;
using NUnit.Framework;

namespace GDF.Audio.Tests.EditMode
{
    /// <summary>The settings service reads, writes and resets through whatever store the game gives it.</summary>
    public sealed class AudioSettingsStoreTests
    {
        [Test]
        public void Service_LoadsFromTheStore()
        {
            FakeAudioSettingsStore store = new() { Stored = new AudioSettingsData { MusicVolume = 0.3f } };
            AudioSettingsService service = new(store);

            Assert.That(service.GetVolume(EAudioBus.Music), Is.EqualTo(0.3f));
            service.Dispose();
        }

        [Test]
        public void Service_WritesAPendingChangeToTheStore()
        {
            FakeAudioSettingsStore store = new();
            AudioSettingsService service = new(store);

            service.SetVolume(EAudioBus.Sfx, 0.4f);
            service.Dispose();

            Assert.That(store.Saves, Is.EqualTo(1));
            Assert.That(store.Stored.SfxVolume, Is.EqualTo(0.4f));
        }

        [Test]
        public void ClearingTheStore_BringsTheDefaultsBack()
        {
            FakeAudioSettingsStore store = new() { Stored = new AudioSettingsData { MasterVolume = 0.2f } };
            AudioSettingsService service = new(store);
            EAudioBus? changed = null;
            service.VolumeChanged += bus => changed = bus;

            store.Clear();

            Assert.That(service.GetVolume(EAudioBus.Master), Is.EqualTo(1f));
            Assert.That(changed, Is.EqualTo(EAudioBus.Master));
            service.Dispose();
        }

        [Test]
        public void Constructor_NullStore_Throws()
        {
            Assert.That(() => new AudioSettingsService(null), Throws.ArgumentNullException);
        }
    }
}
