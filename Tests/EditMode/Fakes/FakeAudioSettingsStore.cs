using System;

namespace GDF.Audio.Tests.EditMode
{
    /// <summary>A store of the game's own: holds the settings in memory and counts the saves.</summary>
    internal sealed class FakeAudioSettingsStore : IAudioSettingsStore
    {
        public event Action Cleared;

        public AudioSettingsData Stored { get; set; }

        public int Saves { get; private set; }

        public bool TryLoad(out AudioSettingsData data)
        {
            data = Stored;
            return data != null;
        }

        public void Save(AudioSettingsData data)
        {
            Stored = data;
            Saves++;
        }

        public void Clear()
        {
            Stored = null;
            Cleared?.Invoke();
        }
    }
}
