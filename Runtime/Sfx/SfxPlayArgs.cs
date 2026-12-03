using UnityEngine;

namespace GDF.Audio
{
    /// <summary>
    /// How one playback differs from its cue: where it sounds, how loud, whether it rises from silence and whether it
    /// loops. Built in a chain without allocating: <c>SfxPlayArgs.At(position).WithGain(0.5f).WithFadeIn(1f).Looped()</c>.
    /// The default value plays the cue as it is, in 2D.
    /// </summary>
    public readonly struct SfxPlayArgs
    {
        private readonly float _attenuation;

        private SfxPlayArgs(bool positioned, Vector3 position, float attenuation, float fadeInSeconds, bool loop)
        {
            Positioned = positioned;
            Position = position;
            _attenuation = attenuation;
            FadeInSeconds = fadeInSeconds;
            Loop = loop;
        }

        /// <summary>Whether the sound plays at <see cref="Position"/>; otherwise it plays in 2D.</summary>
        public bool Positioned { get; }

        /// <summary>World position of the sound when <see cref="Positioned"/> is set.</summary>
        public Vector3 Position { get; }

        /// <summary>Share of the cue's volume, 0–1; 1 unless <see cref="WithGain"/> set it.</summary>
        public float Gain => 1f - _attenuation;

        /// <summary>Time the sound rises from silence, in seconds; 0 starts at full volume.</summary>
        public float FadeInSeconds { get; }

        /// <summary>Whether the sound loops even when its cue does not.</summary>
        public bool Loop { get; }

        /// <summary>Plays at a world position.</summary>
        /// <param name="position">World position of the sound.</param>
        /// <returns>The arguments.</returns>
        public static SfxPlayArgs At(Vector3 position) => default(SfxPlayArgs).WithPosition(position);

        /// <summary>Returns a copy that plays at a world position.</summary>
        /// <param name="position">World position of the sound.</param>
        /// <returns>The copy.</returns>
        public SfxPlayArgs WithPosition(Vector3 position) => new(true, position, _attenuation, FadeInSeconds, Loop);

        /// <summary>Returns a copy that plays at a share of the cue's volume.</summary>
        /// <param name="gain">Share of the cue's volume; clamped to 0–1.</param>
        /// <returns>The copy.</returns>
        public SfxPlayArgs WithGain(float gain) => new(Positioned, Position, 1f - Mathf.Clamp01(gain), FadeInSeconds, Loop);

        /// <summary>Returns a copy that rises from silence.</summary>
        /// <param name="seconds">Rise time in seconds; 0 or less starts at full volume.</param>
        /// <returns>The copy.</returns>
        public SfxPlayArgs WithFadeIn(float seconds) => new(Positioned, Position, _attenuation, Mathf.Max(0f, seconds), Loop);

        /// <summary>Returns a copy that loops until it is stopped, even when the cue does not loop.</summary>
        /// <returns>The copy.</returns>
        public SfxPlayArgs Looped() => new(Positioned, Position, _attenuation, FadeInSeconds, true);
    }
}
