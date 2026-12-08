using System;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class SoftWindAndAudioTests
    {
        [Test]
        public void WindFieldEvaluatesGlobalGustAndLocalRadiusFalloff()
        {
            var globalCfg = new SoftWindConfig(
                new SpringVec3(1f, 0f, 0f),
                baseStrength: 5f,
                gustStrength: 4f,
                gustFrequency: 0.5f,
                turbulenceStrength: 0f,
                radius: 0f);

            SpringVec3 w0 = SoftWindField.Evaluate(in globalCfg, new SpringVec3(0f, 0f, 0f), new SpringVec3(100f, 0f, 0f), 0f);
            SpringVec3 wPeak = SoftWindField.Evaluate(in globalCfg, new SpringVec3(0f, 0f, 0f), new SpringVec3(100f, 0f, 0f), 0.5f);
            Assert.That(w0.X, Is.EqualTo(7f).Within(1e-3f)); // 5 + 0.5*4
            Assert.That(wPeak.X, Is.EqualTo(9f).Within(1e-3f)); // 5 + 1.0*4 at sin(pi/2)=1

            var localCfg = new SoftWindConfig(
                new SpringVec3(0f, 0f, -1f),
                baseStrength: 8f,
                gustStrength: 0f,
                gustFrequency: 0f,
                turbulenceStrength: 0f,
                radius: 5f);

            SpringVec3 inside = SoftWindField.Evaluate(in localCfg, new SpringVec3(0f, 0f, 0f), new SpringVec3(2.5f, 0f, 0f), 0f);
            SpringVec3 outside = SoftWindField.Evaluate(in localCfg, new SpringVec3(0f, 0f, 0f), new SpringVec3(5.5f, 0f, 0f), 0f);
            Assert.That(inside.Z, Is.LessThan(-3f));
            Assert.That(outside.Length, Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void AcousticDetectorTriggersBySpeedAndFloorImpactWithCooldown()
        {
            SoftAcousticSpec chainSpec = SoftAcousticCatalog.For(SoftMaterialKind.MetalChain);
            SoftAcousticSpec thinSpec = SoftAcousticCatalog.For(SoftMaterialKind.ThinCloth);
            Assert.That(chainSpec.AudibleRangeMeters, Is.GreaterThan(thinSpec.AudibleRangeMeters));

            var detector = new SoftAcousticDetector();

            // Below threshold -> no trigger
            SoftAcousticTrigger t0 = detector.Evaluate(in chainSpec, 0.4f, false, 1f / 60f);
            Assert.That(t0.Triggered, Is.False);

            // Floor impact edge at 1.2 m/s (>= 0.6 impact threshold) -> triggers impact MetalClank
            SoftAcousticTrigger t1 = detector.Evaluate(in chainSpec, 1.2f, true, 1f / 60f);
            Assert.That(t1.Triggered, Is.True);
            Assert.That(t1.IsImpact, Is.True);
            Assert.That(t1.Kind, Is.EqualTo(SoftAcousticKind.MetalClank));

            // Immediately next frame during cooldown -> suppressed
            SoftAcousticTrigger t2 = detector.Evaluate(in chainSpec, 5.0f, false, 1f / 60f);
            Assert.That(t2.Triggered, Is.False);

            // After cooldown expires, high speed triggers
            SoftAcousticTrigger t3 = detector.Evaluate(in chainSpec, 4.0f, false, 0.25f);
            Assert.That(t3.Triggered, Is.True);
            Assert.That(t3.IsImpact, Is.False);
        }

        [Test]
        public void DefaultPhysicsMaterialAssetsMatchAcousticCatalog()
        {
            foreach (SoftMaterialKind kind in Enum.GetValues(typeof(SoftMaterialKind)))
            {
                SoftPhysicsMaterial asset = SoftPhysicsMaterial.LoadDefault(kind);
                Assert.That(asset, Is.Not.Null, $"Missing Phys_{kind}.asset");

                SoftAcousticSpec expected = SoftAcousticCatalog.For(kind);
                SoftAcousticSpec actual = asset.ToAcousticSpec();
                Assert.That(actual.Kind, Is.EqualTo(expected.Kind));
                Assert.That(actual.SpeedThreshold, Is.EqualTo(expected.SpeedThreshold).Within(1e-4f));
                Assert.That(actual.ImpactThreshold, Is.EqualTo(expected.ImpactThreshold).Within(1e-4f));
                Assert.That(actual.AudibleRangeMeters, Is.EqualTo(expected.AudibleRangeMeters).Within(1e-4f));
            }
        }
    }
}
