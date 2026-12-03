using System;

namespace GDF.Audio
{
    /// <summary>
    /// Where <see cref="IAudioSettingsService"/> keeps the bus volumes and mute flags. The package stores them in
    /// <c>ILocalDataStorage</c>; a game or another package (device settings) that keeps them elsewhere implements this.
    /// </summary>
    public interface IAudioSettingsStore
    {
        /// <summary>Raised when the stored settings were deleted; the service goes back to the defaults.</summary>
        public event Action Cleared;

        /// <summary>Reads the stored settings.</summary>
        /// <param name="data">The settings when stored; otherwise <see langword="null"/>.</param>
        /// <returns><see langword="true"/> when settings are stored.</returns>
        public bool TryLoad(out AudioSettingsData data);

        /// <summary>Stores the settings. The service calls it once a change has settled; a throw is logged and retried later.</summary>
        /// <param name="data">The settings to keep.</param>
        public void Save(AudioSettingsData data);
    }
}
