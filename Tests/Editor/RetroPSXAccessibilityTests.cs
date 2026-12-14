using NUnit.Framework;
using UnityEngine;

namespace RetroPSX.Tests
{
    public sealed class RetroPSXAccessibilityTests
    {
        private RetroColorProfile color;

        [SetUp]
        public void SetUp() => color = ScriptableObject.CreateInstance<RetroColorProfile>();

        [TearDown]
        public void TearDown()
        {
            RetroPSXAccessibility.Reset();
            Object.DestroyImmediate(color);
        }

        [Test]
        public void EverythingIsAllowedByDefault()
        {
            Assert.That(RetroPSXAccessibility.CRT, Is.True);
            Assert.That(RetroPSXAccessibility.Scanlines, Is.True);
            Assert.That(RetroPSXAccessibility.PhosphorMask, Is.True);
            Assert.That(RetroPSXAccessibility.Curvature, Is.True);
            Assert.That(RetroPSXAccessibility.Vignette, Is.True);
            Assert.That(RetroPSXAccessibility.Dither, Is.True);
            Assert.That(RetroPSXAccessibility.Quantize, Is.True);
        }

        [Test]
        public void DisablingDitherTurnsEveryDitherOff()
        {
            Assert.That(color.EffectiveDither(RetroDitherMode.PSX), Is.EqualTo(RetroDitherMode.PSX));
            RetroPSXAccessibility.Dither = false;
            Assert.That(color.EffectiveDither(RetroDitherMode.PSX), Is.EqualTo(RetroDitherMode.Off));
        }

        [Test]
        public void ResetRestoresEveryEffect()
        {
            RetroPSXAccessibility.CRT = false;
            RetroPSXAccessibility.Scanlines = false;
            RetroPSXAccessibility.Quantize = false;
            RetroPSXAccessibility.Reset();
            Assert.That(RetroPSXAccessibility.CRT && RetroPSXAccessibility.Scanlines && RetroPSXAccessibility.Quantize, Is.True);
        }
    }
}
