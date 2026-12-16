using System;
using UnityEngine;
using UnityEngine.Audio;

namespace GDF.Audio
{
    /// <summary>
    /// Resolved sound effect cue passed to <c>ISfxService</c> for playback.
    /// </summary>
    /// <remarks>
    /// Catalog ownership and clip resolution stay in the host project. Build a cue once and
    /// pass it to the service; the package keeps no opinion on how cues are stored.
    /// A cue that Unity creates with every field zeroed, which is what adding a list element in the inspector does,
    /// gets the defaults below on load. A pitch range of zero is never a real setting, so it marks such a cue.
    /// </remarks>
    [Serializable]
    public class SfxCue : ISerializationCallbackReceiver
    {
        /// <summary>
        /// Candidate clips for the cue. The player picks one at random for each playback.
        /// </summary>
        public AudioClip[] Clips;

        /// <summary>
        /// Linear playback volume scalar in the <c>[0, 1]</c> range, applied on top of the SFX bus volume.
        /// </summary>
        [Range(0f, 1f)]
        public float Volume = 1f;

        /// <summary>
        /// Inclusive minimum (<c>x</c>) and maximum (<c>y</c>) pitch multipliers sampled randomly on each playback.
        /// </summary>
        public Vector2 PitchRange = new Vector2(1f, 1f);

        /// <summary>
        /// Optional mixer group the cue is routed to. When <see langword="null"/>, the cue plays
        /// directly through <c>AudioSource.volume</c> without mixer routing.
        /// </summary>
        public AudioMixerGroup MixerGroup;

        /// <summary>
        /// Minimum interval in seconds between two consecutive playbacks of the cue.
        /// <c>0</c> disables cooldown.
        /// </summary>
        public float CooldownSeconds;

        /// <summary>
        /// Maximum simultaneous voices for the cue. <c>0</c> means limited only by the pool.
        /// </summary>
        public int MaxVoices;

        /// <summary>
        /// Importance of the cue, on Unity's scale: a lower value matters more. When every voice of the pool sounds, a new
        /// sound takes the voice of a less important one; the engine uses the same value when the platform runs out of voices.
        /// </summary>
        [Range(0, 255)]
        public int Priority = 128;

        /// <summary>
        /// Blend between 2D (<c>0</c>) and 3D positional (<c>1</c>) playback. Positional playback uses the
        /// world position passed to <c>ISfxService.Play</c>.
        /// </summary>
        [Range(0f, 1f)]
        public float SpatialBlend;

        /// <summary>
        /// How a positional cue gets quieter with distance. The default, <see cref="ESfxRolloff.Logarithmic"/>, is
        /// Unity's; <see cref="ESfxRolloff.Linear"/> falls evenly from <see cref="MinDistance"/> to silence at
        /// <see cref="MaxDistance"/>. Applies only when <see cref="SpatialBlend"/> is above <c>0</c>.
        /// </summary>
        public ESfxRolloff Rolloff = ESfxRolloff.Logarithmic;

        /// <summary>
        /// Distance in metres within which a positional cue plays at full volume. Unity's default is <c>1</c>.
        /// </summary>
        [Min(0f)]
        public float MinDistance = 1f;

        /// <summary>
        /// Distance in metres where the fall of a positional cue ends: with <see cref="ESfxRolloff.Linear"/> the cue
        /// is silent beyond it, with <see cref="ESfxRolloff.Logarithmic"/> it stops getting quieter. Unity's default is
        /// <c>500</c>; a value below <see cref="MinDistance"/> plays as <see cref="MinDistance"/>.
        /// </summary>
        [Min(0f)]
        public float MaxDistance = 500f;

        /// <summary>
        /// Pitch shift of a positional cue that moves relative to the listener (the Doppler effect), from <c>0</c>
        /// (none) to <c>5</c>. Unity's default is <c>1</c>; turn it to <c>0</c> for a top-down camera, where a moving
        /// listener would bend every sound.
        /// </summary>
        [Range(0f, 5f)]
        public float DopplerLevel = 1f;

        /// <summary>
        /// Whether the cue loops until explicitly stopped through the returned <see cref="SfxHandle"/>.
        /// </summary>
        public bool Loop;

        /// <summary>
        /// Whether a looping play starts at a random point of the clip instead of its beginning, so several copies of
        /// one loop started together do not sound in phase. Has no effect on a sound that does not loop.
        /// </summary>
        public bool RandomLoopStart;

        /// <summary>
        /// Whether the cue keeps playing while <c>AudioListener.pause</c> is set. Leave it off for gameplay
        /// sounds so they freeze with the game; turn it on for UI sounds that must stay audible in a pause menu.
        /// </summary>
        public bool IgnoreListenerPause;

        /// <summary>
        /// Whether the cue is muffled while the game muffles sounds through <c>ISfxService.SetMuffle</c>, for example
        /// outdoor sounds heard from a shelter. Leave it off for sounds that stay clear, such as the interface.
        /// </summary>
        public bool Muffled;

        /// <inheritdoc />
        void ISerializationCallbackReceiver.OnBeforeSerialize()
        {
        }

        /// <inheritdoc />
        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            if (PitchRange != Vector2.zero)
                return;

            Volume = 1f;
            PitchRange = new Vector2(1f, 1f);
            Priority = 128;
            MinDistance = 1f;
            MaxDistance = 500f;
            DopplerLevel = 1f;
        }
    }
}
