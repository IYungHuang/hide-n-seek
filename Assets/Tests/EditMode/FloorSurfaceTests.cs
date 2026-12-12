using System;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    public class FloorSurfaceTests
    {
        [Test]
        public void AcousticProfilesCrossExpectedNoiseThresholds()
        {
            float noiseThreshold = new OniTuning().NoiseThreshold;
            SurfaceProfile concrete = SurfaceCatalog.For(SurfaceKind.Concrete);
            SurfaceProfile water = SurfaceCatalog.For(SurfaceKind.Water);
            SurfaceProfile gravel = SurfaceCatalog.For(SurfaceKind.Gravel);
            SurfaceProfile oil = SurfaceCatalog.For(SurfaceKind.OilSlick);
            SurfaceProfile metal = SurfaceCatalog.For(SurfaceKind.MetalGrating);

            // Concrete baseline
            Assert.LessOrEqual(concrete.NoiseFor(Gait.Walk, true), noiseThreshold);
            Assert.Greater(concrete.NoiseFor(Gait.Run, true), noiseThreshold);

            // Water: crouch stays quiet, walk becomes noisy
            Assert.LessOrEqual(water.NoiseFor(Gait.Crouch, true), noiseThreshold);
            Assert.Greater(water.NoiseFor(Gait.Walk, true), noiseThreshold);
            Assert.Less(water.NoiseFor(Gait.Run, true), 0.90f);

            // Gravel: walk stays quiet, run jumps into loud tier
            Assert.LessOrEqual(gravel.NoiseFor(Gait.Walk, true), noiseThreshold);
            Assert.GreaterOrEqual(gravel.NoiseFor(Gait.Run, true), 0.90f);

            // OilSlick: walk stays quiet
            Assert.LessOrEqual(oil.NoiseFor(Gait.Walk, true), noiseThreshold);

            // MetalGrating: crouch quiet, walk noisy
            Assert.LessOrEqual(metal.NoiseFor(Gait.Crouch, true), noiseThreshold);
            Assert.Greater(metal.NoiseFor(Gait.Walk, true), noiseThreshold);
        }

        [Test]
        public void OilSlickReducesTractionAndExtendsSlideRules()
        {
            BodySpec breaker = OniArchetypeCatalog.For(OniArchetype.Breaker).Body();
            float dryLimit = BodyMotion.TractionLimit(breaker, 1.0f);
            float oilLimit = BodyMotion.TractionLimit(breaker, SurfaceCatalog.OilSlick.TractionFactor);
            Assert.Less(oilLimit, dryLimit * 0.35f);

            Planar brakingForceDry = BodyMotion.LegForce(new Planar(4f, 0f), new Planar(0f, 0f), breaker, 1f, 0.02f, 1.0f);
            Planar brakingForceOil = BodyMotion.LegForce(new Planar(4f, 0f), new Planar(0f, 0f), breaker, 1f, 0.02f, SurfaceCatalog.OilSlick.TractionFactor);
            Assert.Less(Math.Abs(brakingForceOil.X), Math.Abs(brakingForceDry.X) * 0.70f);

            var tuning = new SlideTuning();
            Planar dryVel = new Planar(6f, 0f);
            Planar oilVel = new Planar(6f, 0f);
            for (int i = 0; i < 10; i++)
            {
                dryVel = SlideRules.Step(dryVel, 0.05f, tuning, 1.0f);
                oilVel = SlideRules.Step(oilVel, 0.05f, tuning, SurfaceCatalog.OilSlick.SlideFrictionFactor);
            }
            Assert.Greater(oilVel.Length, dryVel.Length + 1.0f, "OilSlick slide must retain significantly more speed.");
        }

        [Test]
        public void FloorSurfaceMapRespectsShapesPriorityAndHeightBands()
        {
            var map = new FloorSurfaceMap();
            map.Add(FloorSurfaceZone.Circle(SurfaceKind.Water, 0f, 0f, 2.0f, minHeight: -0.1f, maxHeight: 0.35f));
            map.Add(FloorSurfaceZone.OrientedBox(SurfaceKind.OilSlick, 0f, 0f, 45f, 1.5f, 0.5f, minHeight: -0.1f, maxHeight: 0.35f));
            map.Add(FloorSurfaceZone.OrientedBox(SurfaceKind.MetalGrating, 0f, 0f, 0f, 1.2f, 1.0f, minHeight: 0.55f, maxHeight: 1.20f));

            // Overlapping Water + OilSlick on floor -> OilSlick has higher priority
            Assert.AreEqual(SurfaceKind.OilSlick, map.Sample(0f, 0f, 0f));
            // Inside Water circle outside rotated OilSlick box
            Assert.AreEqual(SurfaceKind.Water, map.Sample(-1.2f, 1.2f, 0f));
            // Elevated platform height -> MetalGrating
            Assert.AreEqual(SurfaceKind.MetalGrating, map.Sample(0f, 0f, 0.75f));
            // Outside all zones -> Concrete
            Assert.AreEqual(SurfaceKind.Concrete, map.Sample(4.0f, 4.0f, 0f));
        }

        [Test]
        public void FloorSurfacePlannerIsDeterministicAndSkipsKeepEmpty()
        {
            MazeTopology topology = new ProceduralHoneycombGenerator().Generate(MazeGenParams.Default(4, 4, 42UL));
            var keepEmpty = new HashSet<RoomId> { topology.SpawnCoord, topology.ExitCoord };

            List<PlannedFloorSurface> a = FloorSurfacePlanner.Plan(topology, keepEmpty, new SeededRandom(777UL));
            List<PlannedFloorSurface> b = FloorSurfacePlanner.Plan(topology, keepEmpty, new SeededRandom(777UL));

            Assert.Greater(a.Count, 0);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Room, b[i].Room);
                Assert.AreEqual(a[i].Preset.Id, b[i].Preset.Id);
                Assert.AreEqual(a[i].RotationStep, b[i].RotationStep);
                Assert.IsFalse(keepEmpty.Contains(a[i].Room));
            }
        }
    }
}
