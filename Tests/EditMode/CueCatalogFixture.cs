using System.Collections.Generic;
using UnityEngine;

namespace GDF.Audio.Tests.EditMode
{
    /// <summary>Stands in for a game's cue catalog, the place where designers add cues in the inspector.</summary>
    internal sealed class CueCatalogFixture : ScriptableObject
    {
        [SerializeField]
        internal List<SfxCue> Sfx = new();

        [SerializeField]
        internal List<MusicCue> Music = new();
    }
}
