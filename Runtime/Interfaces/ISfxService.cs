using System;
using UnityEngine;

namespace GDF.Audio
{
    /// <summary>
    /// Plays resolved sound effect cues on a fixed pool of voices. Catalog ownership and clip resolution stay in the host
    /// project; build a cue once and pass it to the service. When every voice sounds, a new sound takes the voice of a
    /// fading sound, then of the least important one (a larger <see cref="SfxCue.Priority"/>), the oldest among equals;
    /// when every voice matters more, the new sound does not play. Playing, stopping and moving allocate nothing.
    /// </summary>
    public interface ISfxService : IDisposable
    {
        /// <summary>Plays the cue in 2D.</summary>
        /// <param name="cue">Resolved cue value to play.</param>
        /// <returns>The sound's handle; the default handle when the sound did not play.</returns>
        public SfxHandle Play(SfxCue cue);

        /// <summary>Plays the cue at a world position, for cues with a <see cref="SfxCue.SpatialBlend"/> above zero.</summary>
        /// <param name="cue">Resolved cue value to play.</param>
        /// <param name="worldPosition">World-space position of the sound.</param>
        /// <returns>The sound's handle; the default handle when the sound did not play.</returns>
        public SfxHandle Play(SfxCue cue, Vector3 worldPosition);

        /// <summary>Plays the cue with per-playback position, gain, rise and loop.</summary>
        /// <param name="cue">Resolved cue value to play.</param>
        /// <param name="args">How this playback differs from the cue.</param>
        /// <returns>The sound's handle; the default handle when the sound did not play.</returns>
        public SfxHandle Play(SfxCue cue, SfxPlayArgs args);

        /// <summary>Stops one sound, fading it out; a stale handle does nothing.</summary>
        /// <param name="handle">The sound.</param>
        /// <param name="fadeSeconds">Fade-out time in seconds; 0 stops at once.</param>
        public void Stop(SfxHandle handle, float fadeSeconds = 0f);

        /// <summary>Moves one sound to a new world position, such as a loop that follows an object; a stale handle does nothing.</summary>
        /// <param name="handle">The sound.</param>
        /// <param name="worldPosition">Its new world position.</param>
        public void Move(SfxHandle handle, Vector3 worldPosition);

        /// <summary>Whether a sound still plays, fading out included.</summary>
        /// <param name="handle">The sound.</param>
        /// <returns><see langword="true"/> while the sound plays; <see langword="false"/> for a stale or default handle.</returns>
        public bool IsPlaying(SfxHandle handle);

        /// <summary>Stops every sound of the cue, such as engine hums or ambient layers.</summary>
        /// <param name="cue">Cue whose sounds stop.</param>
        /// <param name="fadeSeconds">Fade-out time in seconds; 0 stops at once.</param>
        public void Stop(SfxCue cue, float fadeSeconds = 0f);

        /// <summary>Stops every sound at once, regardless of cue.</summary>
        public void StopAll();

        /// <summary>
        /// Muffles every sound of a cue marked <see cref="SfxCue.Muffled"/>, the ones that already play and the ones that
        /// start later: a low-pass filter cuts the highs and the volume drops, as behind a wall or under a roof. To
        /// smooth a transition, call it every frame with changing values.
        /// </summary>
        /// <param name="cutoffHz">Low-pass cutoff in Hz; clamped to 10–22 000.</param>
        /// <param name="volume">Share of the volume the muffled sounds keep; clamped to 0–1.</param>
        public void SetMuffle(float cutoffHz, float volume);

        /// <summary>Lifts the muffle: the marked sounds play as their cues say again.</summary>
        public void ClearMuffle();
    }
}
