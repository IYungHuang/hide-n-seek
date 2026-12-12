using System;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    public class InteriorPlacementValidatorTests
    {
        [Test]
        public void AllPhaseA1PresetsPassAllSixRotations()
        {
            foreach (RoomStructurePreset preset in RoomStructurePreset.PhaseA1Presets)
            {
                InteriorValidationResult res = InteriorPlacementValidator.ValidateAllRotations(preset.Blocks);
                Assert.IsTrue(res.IsValid, $"Preset '{preset.Id}' failed validation: {res.FailureReason}");
            }
        }

        [Test]
        public void BlockBlockingDoorwayAxisIsRejected()
        {
            // Edge 0 outward normal is at 60 deg (cos 60 = 0.5, sin 60 = 0.866), apothem ~6.495m.
            // Place a tall partition right in front of edge 0's doorway approach.
            float angle = 60f * (float)(Math.PI / 180.0);
            float x = (float)Math.Cos(angle) * 5.0f;
            float z = (float)Math.Sin(angle) * 5.0f;

            var blocks = new[] { InteriorBlockSpec.TallPartition(x, z, 30f, 2.4f) };
            InteriorValidationResult res = InteriorPlacementValidator.ValidateRoom(blocks);

            Assert.IsFalse(res.IsValid);
            StringAssert.Contains("edge 0", res.FailureReason);
        }

        [Test]
        public void BlockOutsideHexMarginIsRejected()
        {
            var blocks = new[] { InteriorBlockSpec.Pillar(6.2f, 0f, 0.70f) };
            InteriorValidationResult res = InteriorPlacementValidator.ValidateRoom(blocks);

            Assert.IsFalse(res.IsValid);
            StringAssert.Contains("outside hex", res.FailureReason);
        }

        [Test]
        public void LongWallBisectingRoomBreaksConnectivityForBreaker()
        {
            // A 11.6m wall across the room centre splits the room into two disconnected halves for Breaker.
            var blocks = new[] { InteriorBlockSpec.TallPartition(0f, 0f, 0f, 11.6f) };
            InteriorValidationResult res = InteriorPlacementValidator.ValidateRoom(blocks);

            Assert.IsFalse(res.IsValid);
        }

        [Test]
        public void WireMeshSplitsIntoSolidKickplateAndSeeThroughUpperMesh()
        {
            InteriorBlockSpec[] parts = InteriorBlockSpec.WireMesh(1.0f, -0.5f, 30f, 3.0f);
            Assert.AreEqual(2, parts.Length);

            InteriorBlockSpec kickplate = parts[0];
            Assert.AreEqual(0f, kickplate.Bottom, 1e-4f);
            Assert.AreEqual(InteriorBlockSpec.WireMeshKickplateHeight, kickplate.Top, 1e-4f);
            Assert.IsTrue(kickplate.BlocksMovement);
            Assert.IsTrue(kickplate.BlocksSight);
            Assert.IsTrue(kickplate.BlocksGrab);

            InteriorBlockSpec mesh = parts[1];
            Assert.AreEqual(InteriorBlockSpec.WireMeshKickplateHeight, mesh.Bottom, 1e-4f);
            Assert.AreEqual(InteriorBlockSpec.WireMeshHeight, mesh.Top, 1e-4f);
            Assert.IsTrue(mesh.BlocksMovement);
            Assert.IsFalse(mesh.BlocksSight, "Upper wire mesh must allow sight and flashlight rays.");
            Assert.IsTrue(mesh.BlocksGrab, "Upper wire mesh must still block grabs (IsWalledOff).");
        }

        [Test]
        public void HalfPartitionIsClimbableAndBelowMaxLedge()
        {
            InteriorBlockSpec wall = InteriorBlockSpec.HalfPartition(0f, 0f, 0f, 2.4f);
            Assert.IsTrue(wall.ClimbableTop);
            Assert.LessOrEqual(wall.Top, ClimbRules.MaxLedge);
            Assert.AreEqual(InteriorBlockSpec.HalfPartitionThickness * 0.5f, wall.HalfWidth, 1e-4f);
        }

        [Test]
        public void ToWorldWallBlockRotatesAndTranslatesConsistently()
        {
            InteriorBlockSpec spec = InteriorBlockSpec.TallPartition(2.0f, 0f, 0f, 2.0f);
            WallBlock world = spec.ToWorldWallBlock(10f, 20f, 90f);

            // Unity +90deg Y rotation sends local (2, 0) -> (0, -2) and local +X (1, 0) -> (0, -1)
            Assert.AreEqual(10f, world.CenterX, 1e-4f);
            Assert.AreEqual(18f, world.CenterZ, 1e-4f);
            Assert.AreEqual(0f, world.AxisX, 1e-4f);
            Assert.AreEqual(-1f, world.AxisZ, 1e-4f);
            Assert.IsTrue(world.KeptInLanes);
        }

        [Test]
        public void WallBlockWithOverheadBottomAllowsCrouchForPlayerAndBlocksBreaker()
        {
            // Verify RoomNavGrid.PlaceWalls supports overhead shutters (Bottom = 1.20m) for Phase A2 readiness.
            var overheadWall = new WallBlock(0f, 0f, 1f, 0f, 2.0f, 0.2f, 1.20f, 3.0f);
            overheadWall.KeptInLanes = true;

            BodySpec survivor = BodySpec.Player();
            var survivorGrid = new RoomNavGrid(
                0f, 0f, 4f, Array.Empty<PropBox>(), new[] { overheadWall }, null,
                survivor.Radius, survivor.Height, survivor.CrouchHeight, 0.25f, survivor, 1.4f);

            Assert.IsTrue(survivorGrid.IsBlocked(0f, 0f, allowCrouch: false), "Standing survivor should be blocked under 1.20m shutter.");
            Assert.IsFalse(survivorGrid.IsBlocked(0f, 0f, allowCrouch: true), "Crouching survivor (1.10m) should pass under 1.20m shutter.");

            BodySpec breaker = OniArchetypeCatalog.For(OniArchetype.Breaker).Body();
            var breakerGrid = new RoomNavGrid(
                0f, 0f, 4f, Array.Empty<PropBox>(), new[] { overheadWall }, null,
                breaker.Radius, breaker.Height, breaker.CrouchHeight, 0.25f, breaker, 1.6f);

            Assert.IsTrue(breakerGrid.IsBlocked(0f, 0f, allowCrouch: true), "Breaker (crouch 1.60m) must remain blocked under 1.20m shutter.");
        }

        [Test]
        public void AllPhaseA2PresetsPassAllSixRotations()
        {
            foreach (RoomStructurePreset preset in RoomStructurePreset.PhaseA2Presets)
            {
                InteriorValidationResult res = InteriorPlacementValidator.ValidateAllRotations(preset.Blocks);
                Assert.IsTrue(res.IsValid, $"Preset '{preset.Id}' failed validation: {res.FailureReason}");
            }
        }

        [Test]
        public void HalfShutterWallAllowsPlayerStandardStalkerCrouchButBlocksBreaker()
        {
            InteriorBlockSpec[] specs = InteriorBlockSpec.HalfShutterWall(0f, 0f, 0f, 3.2f, 1.8f);
            var walls = new System.Collections.Generic.List<WallBlock>(specs.Length);
            for (int i = 0; i < specs.Length; i++)
            {
                if (specs[i].BlocksMovement)
                {
                    walls.Add(specs[i].ToWorldWallBlock(0f, 0f, 0f));
                }
            }

            BodySpec[] crouchAllowed =
            {
                BodySpec.Player(),
                OniArchetypeCatalog.For(OniArchetype.Standard).Body(),
                OniArchetypeCatalog.For(OniArchetype.Stalker).Body()
            };

            foreach (BodySpec body in crouchAllowed)
            {
                var grid = new RoomNavGrid(
                    0f, 0f, 4f, Array.Empty<PropBox>(), walls, null,
                    body.Radius, body.Height, body.CrouchHeight, 0.25f, body, 1.4f);
                Assert.IsTrue(grid.IsBlocked(0f, 0f, allowCrouch: false), $"{body} standing must be blocked under 1.20m shutter.");
                Assert.IsFalse(grid.IsBlocked(0f, 0f, allowCrouch: true), $"{body} crouching must fit under 1.20m shutter.");
            }

            BodySpec breaker = OniArchetypeCatalog.For(OniArchetype.Breaker).Body();
            var breakerGrid = new RoomNavGrid(
                0f, 0f, 4f, Array.Empty<PropBox>(), walls, null,
                breaker.Radius, breaker.Height, breaker.CrouchHeight, 0.25f, breaker, 1.6f);
            Assert.IsTrue(breakerGrid.IsBlocked(0f, 0f, allowCrouch: true), "Breaker must be blocked under 1.20m shutter.");
        }

        [Test]
        public void InspectionPlatformBlocksDropOffEdgesButKeepsRampApproachOpen()
        {
            InteriorBlockSpec[] specs = InteriorBlockSpec.InspectionPlatform(0f, 0f, 0f, 2.4f, 1.9f, 2.0f, 1.7f);
            var walls = new System.Collections.Generic.List<WallBlock>();
            for (int i = 0; i < specs.Length; i++)
            {
                if (specs[i].BlocksMovement && !specs[i].WalkableRamp)
                {
                    walls.Add(specs[i].ToWorldWallBlock(0f, 0f, 0f));
                }
            }

            BodySpec standard = OniArchetypeCatalog.For(OniArchetype.Standard).Body();
            var grid = new RoomNavGrid(
                0f, 0f, 4.5f, Array.Empty<PropBox>(), walls, null,
                standard.Radius, standard.Height, standard.CrouchHeight, 0.25f, standard, 1.6f);

            Assert.IsFalse(grid.IsBlocked(0f, 0f, allowCrouch: false), "Deck centre must be walkable.");
            Assert.IsFalse(grid.IsBlocked(-2.0f, 0f, allowCrouch: false), "Ramp approach (-X) must be open.");
            Assert.IsFalse(grid.StraightClear(0f, 0f, 2.0f, 0f, allowCrouch: true), "+X vertical drop-off edge must block direct nav.");
            Assert.IsFalse(grid.StraightClear(0f, 0f, 0f, 2.0f, allowCrouch: true), "+Z vertical drop-off edge must block direct nav.");
            Assert.IsTrue(grid.StraightClear(-2.2f, 0f, 0f, 0f, allowCrouch: true), "Path up the -X ramp to deck centre must be clear.");
        }
    }
}
