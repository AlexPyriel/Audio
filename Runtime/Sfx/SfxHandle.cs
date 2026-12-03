namespace GDF.Audio
{
    /// <summary>
    /// One playback started by <see cref="ISfxService.Play(SfxCue)"/>: stops, moves or checks that sound among others of
    /// the same cue, without allocating. A handle whose sound ended, was stopped or lost its voice to a more important
    /// sound goes stale, and every call with it does nothing. The default handle is a sound that never played.
    /// </summary>
    public readonly struct SfxHandle
    {
        /// <summary>Creates a handle, for the SFX service.</summary>
        /// <param name="voice">Index of the voice that plays the sound.</param>
        /// <param name="generation">Generation of that voice when the sound started.</param>
        internal SfxHandle(int voice, int generation)
        {
            Voice = voice;
            Generation = generation;
        }

        /// <summary>Index of the voice that plays the sound.</summary>
        internal int Voice { get; }

        /// <summary>Generation of the voice when the sound started; 0 for a sound that never played.</summary>
        internal int Generation { get; }

        /// <summary>Whether a voice was given to the sound; it may have ended since, see <see cref="ISfxService.IsPlaying"/>.</summary>
        public bool Started => Generation > 0;
    }
}
