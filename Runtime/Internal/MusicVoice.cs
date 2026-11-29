using UnityEngine;

namespace GDF.Audio.Internal
{
    /// <summary>
    /// One sounding music track: its source, its cue and a fade envelope in <c>[0, 1]</c>. The audible volume is
    /// recomputed every frame as envelope × cue volume × current bus volume, so mute and volume changes apply mid-fade.
    /// </summary>
    internal sealed class MusicVoice
    {
        /// <summary>Creates a voice on a configured source.</summary>
        /// <param name="source">Source that plays the cue.</param>
        /// <param name="cue">Cue being played.</param>
        public MusicVoice(AudioSource source, MusicCue cue)
        {
            Source = source;
            Cue = cue;
        }

        /// <summary>Source that plays the cue.</summary>
        public AudioSource Source { get; }

        /// <summary>Cue being played.</summary>
        public MusicCue Cue { get; }

        /// <summary>Current fade level.</summary>
        public float Envelope { get; set; }

        /// <summary>Fade level the voice moves toward.</summary>
        public float Target { get; set; }

        /// <summary>Envelope change per second; infinity jumps at once.</summary>
        public float Rate { get; set; }

        /// <summary>The voice is on its way out and is released once silent.</summary>
        public bool Leaving { get; set; }

        /// <summary>The source was seen playing, so a stop can be told apart from a start that has not begun.</summary>
        public bool HasStarted { get; set; }

        /// <summary>Starts a fade toward <paramref name="target"/> over <paramref name="seconds"/>.</summary>
        /// <param name="target">Envelope to reach.</param>
        /// <param name="seconds">Duration; zero or less jumps at once.</param>
        public void FadeTo(float target, float seconds)
        {
            Target = target;
            Rate = seconds > 0f ? 1f / seconds : float.PositiveInfinity;
        }
    }
}
