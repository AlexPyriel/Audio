using System;

namespace GDF.Audio
{
    /// <summary>
    /// Size of the SFX voice pool. The voices are created once; when all of them sound, a new sound takes the voice of
    /// a fading or less important one, or does not play.
    /// </summary>
    public sealed class SfxServiceConfig
    {
        /// <summary>Voices of a pool built without a config.</summary>
        public const int DEFAULT_VOICES = 32;

        /// <summary>Creates the config.</summary>
        /// <param name="voices">How many sounds can play at once; at least 1.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="voices"/> is less than 1.</exception>
        public SfxServiceConfig(int voices)
        {
            if (voices < 1)
                throw new ArgumentOutOfRangeException(nameof(voices), voices, "The SFX pool needs at least one voice.");

            Voices = voices;
        }

        /// <summary>How many sounds can play at once.</summary>
        public int Voices { get; }

        /// <summary>A pool of <see cref="DEFAULT_VOICES"/> voices.</summary>
        /// <returns>The config.</returns>
        public static SfxServiceConfig Default() => new(DEFAULT_VOICES);
    }
}
