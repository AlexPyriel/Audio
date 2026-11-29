using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GDF.LocalDataStorage;
using UnityEngine;
using UnityEngine.Scripting;

namespace GDF.Audio.Internal
{
    /// <summary>
    /// Default <see cref="IAudioSettingsService"/> implementation backed by <see cref="ILocalDataStorage"/>.
    /// Stored volumes are linear in the <c>[0, 1]</c> range; <see cref="GetEffectiveVolume"/> applies a
    /// perceptual <c>linear^2</c> curve and the master bus cascade.
    /// </summary>
    /// <remarks>
    /// A change applies at once and is written once it has settled, so dragging a slider costs one write. A pending
    /// write is flushed when the application loses focus, quits, or the service is disposed. A failed write keeps the
    /// change for the session and is logged. A storage reset brings the defaults back.
    /// </remarks>
    public sealed class AudioSettingsService : IAudioSettingsService, IDisposable
    {
        private const int SAVE_DELAY_MILLISECONDS = 500;

        private readonly ILocalDataStorage _storage;
        private AudioSettingsData _data;
        private CancellationTokenSource _pendingSave;
        private bool _disposed;

        /// <inheritdoc />
        public event Action<EAudioBus> VolumeChanged;

        /// <inheritdoc />
        public event Action<EAudioBus> MutedChanged;

        /// <summary>Creates the settings service; volumes and mute flags persist through <paramref name="storage"/>.</summary>
        /// <param name="storage">Storage that holds <see cref="AudioSettingsData"/>.</param>
        [Preserve]
        public AudioSettingsService(ILocalDataStorage storage)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _data = _storage.TryLoad(out AudioSettingsData loaded) && loaded != null ? loaded : new AudioSettingsData();

            _storage.AllDeleted += OnStorageReset;
            _storage.DataDeleted += OnDataDeleted;
            Application.focusChanged += OnFocusChanged;
            Application.quitting += Flush;
        }

        /// <inheritdoc />
        public float GetVolume(EAudioBus bus)
        {
            switch (bus)
            {
                case EAudioBus.Master: return _data.MasterVolume;
                case EAudioBus.Music: return _data.MusicVolume;
                case EAudioBus.Sfx: return _data.SfxVolume;
                default: throw new ArgumentOutOfRangeException(nameof(bus), bus, null);
            }
        }

        /// <inheritdoc />
        public void SetVolume(EAudioBus bus, float volume)
        {
            float clamped = Mathf.Clamp01(volume);
            bool changed;
            switch (bus)
            {
                case EAudioBus.Master:
                    changed = !Mathf.Approximately(_data.MasterVolume, clamped);
                    _data.MasterVolume = clamped;
                    break;
                case EAudioBus.Music:
                    changed = !Mathf.Approximately(_data.MusicVolume, clamped);
                    _data.MusicVolume = clamped;
                    break;
                case EAudioBus.Sfx:
                    changed = !Mathf.Approximately(_data.SfxVolume, clamped);
                    _data.SfxVolume = clamped;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(bus), bus, null);
            }

            if (!changed) return;
            ScheduleSave();
            VolumeChanged?.Invoke(bus);
        }

        /// <inheritdoc />
        public bool IsMuted(EAudioBus bus)
        {
            switch (bus)
            {
                case EAudioBus.Master: return _data.MasterMuted;
                case EAudioBus.Music: return _data.MusicMuted;
                case EAudioBus.Sfx: return _data.SfxMuted;
                default: throw new ArgumentOutOfRangeException(nameof(bus), bus, null);
            }
        }

        /// <inheritdoc />
        public void SetMuted(EAudioBus bus, bool muted)
        {
            bool changed;
            switch (bus)
            {
                case EAudioBus.Master:
                    changed = _data.MasterMuted != muted;
                    _data.MasterMuted = muted;
                    break;
                case EAudioBus.Music:
                    changed = _data.MusicMuted != muted;
                    _data.MusicMuted = muted;
                    break;
                case EAudioBus.Sfx:
                    changed = _data.SfxMuted != muted;
                    _data.SfxMuted = muted;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(bus), bus, null);
            }

            if (!changed) return;
            ScheduleSave();
            MutedChanged?.Invoke(bus);
        }

        /// <inheritdoc />
        public float GetEffectiveVolume(EAudioBus bus)
        {
            float master = _data.MasterMuted ? 0f : ApplyCurve(_data.MasterVolume);
            if (bus == EAudioBus.Master) return master;

            float busLinear;
            bool busMuted;
            switch (bus)
            {
                case EAudioBus.Music:
                    busLinear = _data.MusicVolume;
                    busMuted = _data.MusicMuted;
                    break;
                case EAudioBus.Sfx:
                    busLinear = _data.SfxVolume;
                    busMuted = _data.SfxMuted;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(bus), bus, null);
            }

            if (busMuted) return 0f;
            return master * ApplyCurve(busLinear);
        }

        /// <inheritdoc />
        public void ResetToDefaults()
        {
            Replace(new AudioSettingsData());
            ScheduleSave();
        }

        /// <summary>Writes a pending change and stops listening to the storage and the application.</summary>
        public void Dispose()
        {
            if (_disposed) return;

            Flush();
            _disposed = true;
            _storage.AllDeleted -= OnStorageReset;
            _storage.DataDeleted -= OnDataDeleted;
            Application.focusChanged -= OnFocusChanged;
            Application.quitting -= Flush;
        }

        private void Replace(AudioSettingsData next)
        {
            AudioSettingsData previous = _data;
            _data = next;

            if (!Mathf.Approximately(previous.MasterVolume, next.MasterVolume)) VolumeChanged?.Invoke(EAudioBus.Master);
            if (!Mathf.Approximately(previous.MusicVolume, next.MusicVolume)) VolumeChanged?.Invoke(EAudioBus.Music);
            if (!Mathf.Approximately(previous.SfxVolume, next.SfxVolume)) VolumeChanged?.Invoke(EAudioBus.Sfx);
            if (previous.MasterMuted != next.MasterMuted) MutedChanged?.Invoke(EAudioBus.Master);
            if (previous.MusicMuted != next.MusicMuted) MutedChanged?.Invoke(EAudioBus.Music);
            if (previous.SfxMuted != next.SfxMuted) MutedChanged?.Invoke(EAudioBus.Sfx);
        }

        private void ScheduleSave()
        {
            if (_disposed) return;

            CancelPendingSave();
            _pendingSave = new CancellationTokenSource();
            SaveLaterAsync(_pendingSave.Token).Forget();
        }

        private async UniTaskVoid SaveLaterAsync(CancellationToken token)
        {
            bool cancelled = await UniTask.Delay(SAVE_DELAY_MILLISECONDS, DelayType.Realtime, PlayerLoopTiming.Update, token)
                .SuppressCancellationThrow();
            if (!cancelled)
                Flush();
        }

        private void Flush()
        {
            if (_disposed || _pendingSave == null) return;

            CancelPendingSave();
            try
            {
                _storage.Save(_data);
            }
            catch (Exception exception)
            {
                // The setting still applies for this session; the next change or flush tries again.
                Debug.LogError($"[GDF.Audio] Could not save audio settings: {exception.Message}");
            }
        }

        private void CancelPendingSave()
        {
            if (_pendingSave == null) return;

            _pendingSave.Cancel();
            _pendingSave.Dispose();
            _pendingSave = null;
        }

        private void OnFocusChanged(bool focused)
        {
            if (!focused)
                Flush();
        }

        private void OnStorageReset()
        {
            CancelPendingSave();
            Replace(new AudioSettingsData());
        }

        private void OnDataDeleted(Type type)
        {
            if (type == typeof(AudioSettingsData))
                OnStorageReset();
        }

        private static float ApplyCurve(float linear) => linear * linear;
    }
}
