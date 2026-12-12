using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    public class RoomLightingTests
    {
        [Test]
        public void VisibilityRulesScaleByArchetypeAndFlashlightExposure()
        {
            float stdBase = OniArchetypeCatalog.For(OniArchetype.Standard).Tuning().VisionRange; // 32m
            float brkBase = OniArchetypeCatalog.For(OniArchetype.Breaker).Tuning().VisionRange;  // 28m
            float stkBase = OniArchetypeCatalog.For(OniArchetype.Stalker).Tuning().VisionRange;  // 34m

            Assert.AreEqual(stdBase, LightVisibilityRules.EffectiveVisionRange(OniArchetype.Standard, stdBase, 0.85f, false, 0f), 1e-3f);

            float stdDark = LightVisibilityRules.EffectiveVisionRange(OniArchetype.Standard, stdBase, 0.05f, false, 0f);
            float brkDark = LightVisibilityRules.EffectiveVisionRange(OniArchetype.Breaker, brkBase, 0.05f, false, 0f);
            float stkDark = LightVisibilityRules.EffectiveVisionRange(OniArchetype.Stalker, stkBase, 0.05f, false, 0f);

            Assert.AreEqual(stdBase * 0.22f, stdDark, 0.05f); // ~7.04m
            Assert.AreEqual(brkBase * 0.20f, brkDark, 0.05f); // ~5.60m
            Assert.AreEqual(stkBase * 0.35f, stkDark, 0.05f); // ~11.90m

            // Turning on flashlight in a Blackout room exposes the player back to >= 0.75 light (1.0x vision).
            float stdTorch = LightVisibilityRules.EffectiveVisionRange(OniArchetype.Standard, stdBase, 0.05f, true, 0f);
            Assert.AreEqual(stdBase, stdTorch, 1e-3f);

            // Steam haze truncates vision smoothly and never drops below CloseSenseRange.
            float hazy = LightVisibilityRules.EffectiveVisionRange(OniArchetype.Standard, stdBase, 0.65f, false, 2.2f, 1.5f);
            Assert.Less(hazy, stdBase * 0.5f);
            float extremeHaze = LightVisibilityRules.EffectiveVisionRange(OniArchetype.Standard, stdBase, 0.65f, false, 50f, 1.5f);
            Assert.AreEqual(1.5f, extremeHaze, 1e-3f);

            Assert.AreEqual(1.20f, LightVisibilityRules.DarkStrobeBonusMultiplier(0.05f), 1e-4f);
            Assert.AreEqual(1.00f, LightVisibilityRules.DarkStrobeBonusMultiplier(0.85f), 1e-4f);
        }

        [Test]
        public void FlickerPatternIsDeterministicAndCoversBrightAndDarkPhases()
        {
            bool sawBright = false;
            bool sawDark = false;
            for (float t = 0f; t < 8f; t += 0.1f)
            {
                float a = LightFlickerPattern.Sample(12345UL, t);
                float b = LightFlickerPattern.Sample(12345UL, t);
                Assert.AreEqual(a, b, 1e-5f);
                if (a >= 0.80f) sawBright = true;
                if (a <= 0.15f) sawDark = true;
            }

            Assert.IsTrue(sawBright, "Flicker waveform must include bright phases.");
            Assert.IsTrue(sawDark, "Flicker waveform must include dark phases.");
        }

        [Test]
        public void BreakerSwitchTogglesAndEnforcesCooldown()
        {
            var state = new RoomLightingState(RoomLightMode.Normal, 1UL);
            Assert.IsTrue(state.HasBreakerSwitch);

            Assert.IsTrue(state.TryToggleBreaker(10f, out float noise));
            Assert.AreEqual(RoomLightingState.BreakerNoiseLevel, noise, 1e-4f);
            Assert.AreEqual(RoomLightMode.Blackout, state.Mode);

            // Inside 4.0s cooldown -> rejected
            Assert.IsFalse(state.TryToggleBreaker(12f, out _));
            Assert.AreEqual(RoomLightMode.Blackout, state.Mode);

            // After 4.0s cooldown -> toggles back to Normal
            Assert.IsTrue(state.TryToggleBreaker(14.5f, out float noise2));
            Assert.AreEqual(RoomLightingState.BreakerNoiseLevel, noise2, 1e-4f);
            Assert.AreEqual(RoomLightMode.Normal, state.Mode);

            // Flicker rooms are shorted-out and reject breaker toggle
            var flickerState = new RoomLightingState(RoomLightMode.Flicker, 2UL);
            Assert.IsFalse(flickerState.HasBreakerSwitch);
            Assert.IsFalse(flickerState.TryToggleBreaker(10f, out _));
        }

        [Test]
        public void RoomLightingPlannerIsDeterministicAndPreservesNormalRooms()
        {
            MazeTopology topology = new ProceduralHoneycombGenerator().Generate(MazeGenParams.Default(4, 4, 42UL));
            var keepNormal = new HashSet<RoomId> { topology.SpawnCoord, topology.ExitCoord };

            List<PlannedRoomLighting> a = RoomLightingPlanner.Plan(topology, keepNormal, new SeededRandom(9001UL));
            List<PlannedRoomLighting> b = RoomLightingPlanner.Plan(topology, keepNormal, new SeededRandom(9001UL));

            Assert.AreEqual(topology.Rooms.Count, a.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Room, b[i].Room);
                Assert.AreEqual(a[i].Mode, b[i].Mode);
                if (keepNormal.Contains(a[i].Room))
                {
                    Assert.AreEqual(RoomLightMode.Normal, a[i].Mode);
                }
            }
        }
    }
}
