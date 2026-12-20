using System;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class PropGroundingAndClearanceTests
    {
        [Test]
        public void PlannedProps_NeverOverlapInteriorStructuresOrDoorways_AcrossMultipleSeeds()
        {
            ulong[] seeds = { 101UL, 20261215UL, 424242UL, 777777UL, 999999UL };
            for (int s = 0; s < seeds.Length; s++)
            {
                ulong seed = seeds[s];
                MazeTopology topology = new ProceduralHoneycombGenerator().Generate(MazeGenParams.Default(4, 4, seed));
                var keepEmpty = new HashSet<RoomId>
                {
                    topology.SpawnCoord,
                    topology.ExitCoord
                };

                List<PlannedInteriorStructure> structures = InteriorStructurePlanner.Plan(
                    topology,
                    keepEmpty,
                    new SeededRandom(seed ^ 0xA301UL));

                List<PlannedProp> props = PropPlanner.Plan(
                    topology,
                    keepEmpty,
                    new SeededRandom(seed ^ 77UL),
                    PropPlanner.DefaultSpotRadius,
                    InteriorStructurePlanner.TakenCorners(structures),
                    structures);

                Assert.Greater(props.Count, 0, $"Seed {seed} should plan at least one prop.");

                InteriorValidationResult res = InteriorPlacementValidator.ValidatePlannedProps(props, structures);
                Assert.IsTrue(res.IsValid, $"Seed {seed} failed prop-structure/doorway validation: {res.FailureReason}");
            }
        }

        [Test]
        public void CustomCornerPillarPreset_AutomaticallyBlocksOccupiedCorner_AndPreventsPropOverlap()
        {
            double rad0 = 30.0 * (Math.PI / 180.0);
            float corner0X = (float)(Math.Cos(rad0) * PropPlanner.DefaultSpotRadius);
            float corner0Z = (float)(Math.Sin(rad0) * PropPlanner.DefaultSpotRadius);

            // A structural pillar placed right at corner 0 must automatically mark corner 0 occupied.
            var customPreset = new RoomStructurePreset(
                "CornerPillarTest",
                new[] { InteriorBlockSpec.Pillar(corner0X, corner0Z, 0.55f) });

            CollectionAssert.Contains(customPreset.OccupiedCorners, 0,
                "RoomStructurePreset must automatically detect occupied outer corners near pillars.");

            MazeTopology topology = new ProceduralHoneycombGenerator().Generate(MazeGenParams.Default(3, 3, 19UL));
            RoomId targetRoom = default;
            foreach (RoomId r in topology.Rooms)
            {
                if (!PropPlanner.IsDeadEnd(topology, r))
                {
                    targetRoom = r;
                    break;
                }
            }

            var plannedStructures = new[]
            {
                new PlannedInteriorStructure(targetRoom, customPreset, rotationStep: 0, customPreset.OccupiedCorners)
            };

            var keepEmpty = new List<RoomId>();
            foreach (RoomId r in topology.Rooms)
            {
                if (!r.Equals(targetRoom))
                {
                    keepEmpty.Add(r);
                }
            }

            List<PlannedProp> props = PropPlanner.Plan(
                topology,
                keepEmpty,
                new SeededRandom(55UL),
                PropPlanner.DefaultSpotRadius,
                null,
                plannedStructures);

            InteriorValidationResult res = InteriorPlacementValidator.ValidatePlannedProps(props, plannedStructures);
            Assert.IsTrue(res.IsValid, $"Prop overlapped custom corner pillar: {res.FailureReason}");
        }

        [Test]
        public void WallBlock_IntersectsPropBox_DetectsOverlapAndClearanceAccurately()
        {
            // Structural pillar centered at (2, 0) with half extents 0.65 x 0.65, height 0..4m.
            WallBlock pillar = InteriorBlockSpec.Pillar(2.0f, 0f, 0.65f).ToWorldWallBlock(0f, 0f, 0f);

            // Table overlapping the pillar at (2.8, 0) with half extents 0.8 x 1.0, height 0..0.83m.
            var overlappingTable = new PropBox(2.8f, 0f, 0.80f, 1.00f, 0f, 0.83f);
            Assert.IsTrue(pillar.IntersectsPropBox(overlappingTable), "Overlapping table must intersect pillar.");

            // Table cleanly clear at (3.8, 0) -> gap = (3.8 - 0.8) - (2.0 + 0.65) = 0.35m.
            var clearTable = new PropBox(3.8f, 0f, 0.80f, 1.00f, 0f, 0.83f);
            Assert.IsFalse(pillar.IntersectsPropBox(clearTable, margin: 0.05f), "Table with 0.35m gap must not intersect pillar.");

            // Vertically disjoint overhead block (y = 2.0..4.0) vs low table (y = 0..0.83).
            var overhead = new WallBlock(2.0f, 0f, 1f, 0f, 0.65f, 0.65f, 2.0f, 4.0f);
            Assert.IsFalse(overhead.IntersectsPropBox(overlappingTable), "Overhead block above table must not intersect.");
        }

        [Test]
        public void AllInteriorPresets_ClearAllStandardCornerProps_AcrossSixRotations()
        {
            PropKind[] kinds = { PropKind.Crate, PropKind.GasCylinder, PropKind.RoboticArm, PropKind.SmallCrate };
            foreach (RoomStructurePreset preset in RoomStructurePreset.AllPresets)
            {
                for (int step = 0; step < 6; step++)
                {
                    float yaw = step * 60f;
                    for (int corner = 0; corner < 6; corner++)
                    {
                        double rad = (30.0 + 60.0 * corner) * (Math.PI / 180.0);
                        float x = (float)(Math.Cos(rad) * PropPlanner.DefaultSpotRadius);
                        float z = (float)(Math.Sin(rad) * PropPlanner.DefaultSpotRadius);

                        for (int k = 0; k < kinds.Length; k++)
                        {
                            IReadOnlyList<PropBox> boxes = PropShapes.Boxes(kinds[k], x, z, alongX: false);
                            for (int b = 0; b < boxes.Count; b++)
                            {
                                InteriorValidationResult structRes = InteriorPlacementValidator.ValidatePropAgainstStructures(
                                    boxes[b], preset.Blocks, yaw, clearanceMargin: 0.05f);
                                Assert.IsTrue(structRes.IsValid,
                                    $"Preset '{preset.Id}' rot {yaw}deg clipped corner {corner} {kinds[k]}: {structRes.FailureReason}");

                                InteriorValidationResult doorRes = InteriorPlacementValidator.ValidatePropAgainstDoorways(
                                    boxes[b], HexGeometry.Radius, clearanceMargin: 0.05f);
                                Assert.IsTrue(doorRes.IsValid,
                                    $"Corner {corner} {kinds[k]} intruded on doorway: {doorRes.FailureReason}");
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void RoomArchitecturalTrim_AlwaysHasZeroColliders_AcrossAllStyles()
        {
            RoomTrimStyle[] styles = { RoomTrimStyle.Industrial, RoomTrimStyle.Clinical, RoomTrimStyle.Chapel };
            foreach (RoomTrimStyle style in styles)
            {
                var roomGo = new GameObject($"TrimTest_{style}");
                try
                {
                    Room room = roomGo.AddComponent<Room>();
                    room.Size = 7.5f;
                    RoomTrimSpec spec = RoomTrimSpec.DefaultFor(room, style, seed: 123, ceilingHeight: 5.4f);
                    RoomArchitecturalTrim trim = RoomArchitecturalTrim.BuildFor(room, spec);
                    Collider[] cols = trim.TrimRoot.GetComponentsInChildren<Collider>(true);
                    Assert.AreEqual(0, cols.Length, $"RoomArchitecturalTrim ({style}) must have strictly 0 colliders.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(roomGo);
                }
            }
        }
    }
}
