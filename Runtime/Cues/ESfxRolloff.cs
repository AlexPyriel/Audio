namespace GDF.Audio
{
    /// <summary>
    /// How a positional sound effect gets quieter with the distance from the listener, between the cue's
    /// <see cref="SfxCue.MinDistance"/> and <see cref="SfxCue.MaxDistance"/>.
    /// </summary>
    public enum ESfxRolloff
    {
        /// <summary>
        /// Loud close up and a long quiet tail, as in the real world; Unity's default for an <c>AudioSource</c>.
        /// </summary>
        Logarithmic = 0,

        /// <summary>
        /// Full volume up to the minimum distance, then an even fall to silence at the maximum distance.
        /// </summary>
        Linear = 1,
    }
}
