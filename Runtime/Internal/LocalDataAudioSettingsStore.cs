using System;
using GDF.LocalDataStorage;
using UnityEngine.Scripting;

namespace GDF.Audio.Internal
{
    /// <summary>Default <see cref="IAudioSettingsStore"/>: keeps <see cref="AudioSettingsData"/> in <see cref="ILocalDataStorage"/>.</summary>
    public sealed class LocalDataAudioSettingsStore : IAudioSettingsStore, IDisposable
    {
        private readonly ILocalDataStorage _storage;

        /// <inheritdoc />
        public event Action Cleared;

        /// <summary>Creates the store.</summary>
        /// <param name="storage">Storage that holds <see cref="AudioSettingsData"/>.</param>
        [Preserve]
        public LocalDataAudioSettingsStore(ILocalDataStorage storage)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _storage.AllDeleted += OnAllDeleted;
            _storage.DataDeleted += OnDataDeleted;
        }

        /// <inheritdoc />
        public bool TryLoad(out AudioSettingsData data) => _storage.TryLoad(out data) && data != null;

        /// <inheritdoc />
        public void Save(AudioSettingsData data) => _storage.Save(data);

        /// <summary>Stops listening to the storage.</summary>
        public void Dispose()
        {
            _storage.AllDeleted -= OnAllDeleted;
            _storage.DataDeleted -= OnDataDeleted;
        }

        private void OnAllDeleted() => Cleared?.Invoke();

        private void OnDataDeleted(Type type)
        {
            if (type == typeof(AudioSettingsData))
                Cleared?.Invoke();
        }
    }
}
