using System;
using GDF.Audio.Internal;
using VContainer;
using VContainer.Unity;

namespace GDF.Audio.Installers.VContainer
{
    /// <summary>
    /// Registers GDF Audio package services in a VContainer container. Fluent configuration:
    /// <c>new AudioVContainerInstaller().WithSfxVoices(24).Install(builder)</c>.
    /// </summary>
    public sealed class AudioVContainerInstaller : IInstaller
    {
        private SfxServiceConfig _sfxConfig = SfxServiceConfig.Default();
        private Action<IContainerBuilder> _registerSettingsStore = RegisterLocalDataStore;

        /// <summary>Sets how many sounds can play at once.</summary>
        /// <param name="voices">Size of the SFX voice pool; at least 1.</param>
        /// <returns>This installer, for chaining.</returns>
        public AudioVContainerInstaller WithSfxVoices(int voices)
        {
            _sfxConfig = new SfxServiceConfig(voices);
            return this;
        }

        /// <summary>
        /// Keeps the bus volumes and mute flags in the game's store instead of <c>ILocalDataStorage</c>. The container
        /// creates <typeparamref name="TStore"/>, so it can take services of the game, such as its device settings.
        /// </summary>
        /// <typeparam name="TStore">The game's store.</typeparam>
        /// <returns>This installer, for chaining.</returns>
        public AudioVContainerInstaller WithSettingsStore<TStore>()
            where TStore : class, IAudioSettingsStore
        {
            _registerSettingsStore = builder => builder.Register<TStore>(Lifetime.Singleton).As<IAudioSettingsStore>();
            return this;
        }

        /// <summary>
        /// Adds the package runtime services to the provided container builder: the settings store (the local data
        /// storage unless <see cref="WithSettingsStore{TStore}"/> chose another), the settings, SFX and music services.
        /// </summary>
        /// <param name="builder">Container builder used for service registrations.</param>
        public void Install(IContainerBuilder builder)
        {
            _registerSettingsStore(builder);
            builder.RegisterInstance(_sfxConfig);

            builder
                .Register<AudioSettingsService>(Lifetime.Singleton)
                .As<IAudioSettingsService>();

            builder
                .Register<SfxService>(Lifetime.Singleton)
                .As<ISfxService>();

            builder
                .Register<MusicService>(Lifetime.Singleton)
                .As<IMusicService>();
        }

        private static void RegisterLocalDataStore(IContainerBuilder builder) =>
            builder.Register<LocalDataAudioSettingsStore>(Lifetime.Singleton).As<IAudioSettingsStore>();
    }
}
