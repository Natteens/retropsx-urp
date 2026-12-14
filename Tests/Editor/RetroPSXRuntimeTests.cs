using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace RetroPSX.Tests
{
    public sealed class RetroPSXRuntimeTests
    {
        private RetroPSXPipelineProfile pipeline;
        private RetroColorProfile color;
        private RetroDisplayProfile display;
        private RetroFogProfile fog;
        private RetroPaletteProfile palette;

        [SetUp]
        public void SetUp()
        {
            pipeline = ScriptableObject.CreateInstance<RetroPSXPipelineProfile>();
            color = ScriptableObject.CreateInstance<RetroColorProfile>();
            display = ScriptableObject.CreateInstance<RetroDisplayProfile>();
            fog = ScriptableObject.CreateInstance<RetroFogProfile>();
            palette = ScriptableObject.CreateInstance<RetroPaletteProfile>();
            var serialized = new SerializedObject(pipeline);
            serialized.FindProperty("color").objectReferenceValue = color;
            serialized.FindProperty("display").objectReferenceValue = display;
            serialized.FindProperty("fog").objectReferenceValue = fog;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            RetroPSXRuntime.Use(pipeline);
        }

        [TearDown]
        public void TearDown()
        {
            RetroPSXRuntime.Reset();
            RetroPSXRuntime.Use(null);
            Object.DestroyImmediate(palette);
            Object.DestroyImmediate(fog);
            Object.DestroyImmediate(display);
            Object.DestroyImmediate(color);
            Object.DestroyImmediate(pipeline);
        }

        [Test]
        public void EverythingIsAllowedByDefault()
        {
            Assert.That(RetroPSXRuntime.CRT, Is.True);
            Assert.That(RetroPSXRuntime.Scanlines, Is.True);
            Assert.That(RetroPSXRuntime.PhosphorMask, Is.True);
            Assert.That(RetroPSXRuntime.Curvature, Is.True);
            Assert.That(RetroPSXRuntime.Vignette, Is.True);
            Assert.That(RetroPSXRuntime.Dither, Is.True);
            Assert.That(RetroPSXRuntime.Quantize, Is.True);
            Assert.That(RetroPSXRuntime.IsOverriding, Is.False);
        }

        [Test]
        public void DisablingDitherTurnsEveryDitherOff()
        {
            Assert.That(color.EffectiveDither(RetroDitherMode.PSX), Is.EqualTo(RetroDitherMode.PSX));
            RetroPSXRuntime.Dither = false;
            Assert.That(color.EffectiveDither(RetroDitherMode.PSX), Is.EqualTo(RetroDitherMode.Off));
        }

        [Test]
        public void ResolveUsesTheAssetUntilSomethingIsOverridden()
        {
            Assert.That(RetroPSXRuntime.Resolve(pipeline), Is.SameAs(pipeline));
            RetroPSXPipelineProfile runtime = RetroPSXRuntime.Profile;
            Assert.That(RetroPSXRuntime.Resolve(pipeline), Is.SameAs(runtime));
            Assert.That(runtime, Is.Not.SameAs(pipeline));
            Assert.That(runtime.Color, Is.Not.SameAs(color));
            Assert.That(runtime.Display, Is.Not.SameAs(display));
            Assert.That(runtime.Color.hideFlags, Is.EqualTo(HideFlags.HideAndDontSave));
        }

        [Test]
        public void OverridesNeverTouchTheSavedProfiles()
        {
            RetroPSXPipelineProfile runtime = RetroPSXRuntime.Profile;
            runtime.Color.Palette = palette;
            runtime.Color.PaletteEnabled = true;
            runtime.Color.MaterialDither = RetroDitherMode.Bayer4x4;
            runtime.Color.QuantizeFinalImage = true;
            runtime.Color.Mode = RetroColorMode.Custom;
            runtime.Color.CustomBits = new Vector3Int(3, 3, 2);
            runtime.Display.Enabled = true;
            runtime.Display.Scanlines = 0.9f;
            runtime.Fog.Density = 0.2f;

            Assert.That(runtime.Color.PaletteActive, Is.True);
            Assert.That(runtime.Color.Bits, Is.EqualTo(new Vector3Int(3, 3, 2)));
            Assert.That(runtime.Display.Scanlines, Is.EqualTo(0.9f));
            Assert.That(color.Palette, Is.Null);
            Assert.That(color.PaletteEnabled, Is.False);
            Assert.That(color.MaterialDither, Is.EqualTo(RetroDitherMode.PSX));
            Assert.That(color.QuantizeFinalImage, Is.False);
            Assert.That(display.Enabled, Is.False);
            Assert.That(display.Scanlines, Is.EqualTo(RetroDisplayProfile.DefaultScanlines));
            Assert.That(fog.Density, Is.Not.EqualTo(0.2f));
        }

        [Test]
        public void SettersKeepValuesInRange()
        {
            RetroPSXPipelineProfile runtime = RetroPSXRuntime.Profile;
            runtime.Color.PaletteStrength = 5f;
            runtime.Color.CustomBits = new Vector3Int(0, 12, 4);
            runtime.Fog.FarDistance = -1f;
            Assert.That(runtime.Color.PaletteStrength, Is.EqualTo(1f));
            Assert.That(runtime.Color.CustomBits, Is.EqualTo(new Vector3Int(1, 8, 4)));
            Assert.That(runtime.Fog.FarDistance, Is.GreaterThan(runtime.Fog.NearDistance));
        }

        [Test]
        public void RestoreProfileGoesBackToTheAsset()
        {
            RetroPSXPipelineProfile runtime = RetroPSXRuntime.Profile;
            RetroColorProfile runtimeColor = runtime.Color;
            runtime.Color.PaletteEnabled = true;
            RetroPSXRuntime.RestoreProfile();
            Assert.That(RetroPSXRuntime.IsOverriding, Is.False);
            Assert.That(RetroPSXRuntime.Resolve(pipeline), Is.SameAs(pipeline));
            Assert.That(runtime == null, Is.True);
            Assert.That(runtimeColor == null, Is.True);
            Assert.That(RetroPSXRuntime.Profile.Color.PaletteEnabled, Is.False);
        }

        [Test]
        public void ResetRestoresEverySwitchAndTheProfile()
        {
            RetroPSXRuntime.CRT = false;
            RetroPSXRuntime.Scanlines = false;
            RetroPSXRuntime.Quantize = false;
            RetroPSXRuntime.Profile.Display.Enabled = true;
            RetroPSXRuntime.Reset();
            Assert.That(RetroPSXRuntime.CRT && RetroPSXRuntime.Scanlines && RetroPSXRuntime.Quantize, Is.True);
            Assert.That(RetroPSXRuntime.IsOverriding, Is.False);
        }

        [Test]
        public void UsingAnotherProfileDropsTheOldOverride()
        {
            RetroPSXPipelineProfile runtime = RetroPSXRuntime.Profile;
            RetroPSXPipelineProfile other = ScriptableObject.CreateInstance<RetroPSXPipelineProfile>();
            try
            {
                RetroPSXRuntime.Use(other);
                Assert.That(runtime == null, Is.True);
                Assert.That(RetroPSXRuntime.Source, Is.SameAs(other));
                Assert.That(RetroPSXRuntime.Resolve(pipeline), Is.SameAs(pipeline));
            }
            finally
            {
                RetroPSXRuntime.Use(null);
                Object.DestroyImmediate(other);
            }
        }
    }
}
