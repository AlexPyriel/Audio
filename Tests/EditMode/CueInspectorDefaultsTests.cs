using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GDF.Audio.Tests.EditMode
{
    /// <summary>A cue added to a list in the inspector must be audible, and a configured cue must keep its values.</summary>
    public sealed class CueInspectorDefaultsTests
    {
        [Test]
        public void CueAddedInInspector_KeepsAudibleDefaults()
        {
            CueCatalogFixture catalog = ScriptableObject.CreateInstance<CueCatalogFixture>();
            try
            {
                SerializedObject serialized = new(catalog);
                serialized.FindProperty("Sfx").arraySize = 1;
                serialized.FindProperty("Music").arraySize = 1;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.AreEqual(1f, catalog.Sfx[0].Volume, "SfxCue.Volume");
                Assert.AreEqual(new Vector2(1f, 1f), catalog.Sfx[0].PitchRange, "SfxCue.PitchRange");
                Assert.AreEqual(ESfxRolloff.Logarithmic, catalog.Sfx[0].Rolloff, "SfxCue.Rolloff");
                Assert.AreEqual(1f, catalog.Sfx[0].MinDistance, "SfxCue.MinDistance");
                Assert.AreEqual(500f, catalog.Sfx[0].MaxDistance, "SfxCue.MaxDistance");
                Assert.AreEqual(1f, catalog.Sfx[0].DopplerLevel, "SfxCue.DopplerLevel");
                Assert.AreEqual(1f, catalog.Music[0].Volume, "MusicCue.Volume");
                Assert.IsTrue(catalog.Music[0].Loop, "MusicCue.Loop");
                Assert.IsTrue(catalog.Music[0].IgnoreListenerPause, "MusicCue.IgnoreListenerPause");
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void ConfiguredCue_KeepsItsValues()
        {
            CueCatalogFixture catalog = ScriptableObject.CreateInstance<CueCatalogFixture>();
            try
            {
                catalog.Sfx.Add(new SfxCue { Volume = 0.3f, PitchRange = new Vector2(0.9f, 1.1f), Priority = 10 });
                catalog.Music.Add(new MusicCue { Volume = 0.4f, Loop = false, IgnoreListenerPause = false });

                SerializedObject serialized = new(catalog);
                serialized.FindProperty("Sfx").arraySize = 2;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.AreEqual(0.3f, catalog.Sfx[0].Volume, 0.0001f);
                Assert.AreEqual(10, catalog.Sfx[0].Priority);
                Assert.AreEqual(0.4f, catalog.Music[0].Volume, 0.0001f);
                Assert.IsFalse(catalog.Music[0].Loop);
                Assert.IsFalse(catalog.Music[0].IgnoreListenerPause);
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }
    }
}
