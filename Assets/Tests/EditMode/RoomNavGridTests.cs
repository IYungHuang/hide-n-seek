using System;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class RoomNavGridTests
    {
        private const float OniRadius = 0.45f;
        private const float OniStand = 2.2f;
        private const float OniCrouch = 1.1f;

        private static RoomNavGrid Grid(IReadOnlyList<PropBox> props, float radius = OniRadius, float crouch = OniCrouch) =>
            new RoomNavGrid(0f, 0f, 8.5f, props, radius, OniStand, crouch);

        private static List<PropBox> Props(PropKind kind, float x, float z, bool alongX = false) =>
            new List<PropBox>(PropShapes.Boxes(kind, x, z, alongX));

        /// <summary>A round body of radius <paramref name="inflate"/> at (x, z) touches the box.</summary>
        private static bool Inside(float x, float z, PropBox box, float inflate)
        {
            float dx = Math.Max(0f, Math.Abs(x - box.CenterX) - box.HalfX);
            float dz = Math.Max(0f, Math.Abs(z - box.CenterZ) - box.HalfZ);
            return dx * dx + dz * dz < inflate * inflate;
        }

        [Test]
        public void StandingOnlyRouteGoesAroundThePassage()
        {
            List<PropBox> props = Props(PropKind.LowPassage, 0f, 0f, true);
            RoomNavGrid grid = Grid(props);

            Assert.IsFalse(grid.StraightClear(-4f, 0f, 4f, 0f, false), "a standing body cannot crawl through");
            Assert.IsTrue(grid.NextWaypoint(-4f, 0f, 4f, 0f, false, out float wx, out float wz));
            Assert.Greater(Math.Abs(wz), 0.9f, "the standing route steps around the passage");

            Assert.IsTrue(grid.StraightClear(-4f, 0f, 4f, 0f), "crawling is allowed by default");
        }

        [Test]
        public void EmptyRoomGoesStraight()
        {
            RoomNavGrid grid = Grid(new List<PropBox>());
            Assert.IsTrue(grid.NextWaypoint(-3f, -2f, 4f, 5f, out float wx, out float wz));
            Assert.AreEqual(4f, wx, 1e-4f);
            Assert.AreEqual(5f, wz, 1e-4f);
        }

        [Test]
        public void RoutesAroundCrate()
        {
            List<PropBox> crate = Props(PropKind.Crate, 0f, 0f);
            RoomNavGrid grid = Grid(crate);
            Assert.IsFalse(grid.StraightClear(-4f, 0f, 4f, 0f));
            Assert.IsTrue(grid.NextWaypoint(-4f, 0f, 4f, 0f, out float wx, out float wz));

            Assert.IsFalse(wx == 4f && wz == 0f, "the crate is in the way, so the first waypoint is not the target");
            Assert.IsTrue(grid.StraightClear(-4f, 0f, wx, wz), "the first leg is clear");
            Assert.IsFalse(Inside(wx, wz, crate[0], OniRadius), "the waypoint keeps the body off the crate");
        }

        [Test]
        public void FollowingWaypointsReachesTheTarget()
        {
            List<PropBox> crate = Props(PropKind.Crate, 0f, 0f);
            RoomNavGrid grid = Grid(crate);
            float x = -4f;
            float z = 0.2f;
            for (int i = 0; i < 400 && (Math.Abs(x - 4f) > 0.05f || Math.Abs(z) > 0.05f); i++)
            {
                Assert.IsTrue(grid.NextWaypoint(x, z, 4f, 0f, out float wx, out float wz));
                float dx = wx - x;
                float dz = wz - z;
                float length = (float)Math.Sqrt(dx * dx + dz * dz);
                float step = Math.Min(0.1f, length);
                x += dx / length * step;
                z += dz / length * step;
                Assert.IsFalse(Inside(x, z, crate[0], OniRadius - 0.05f), $"walked into the crate at ({x},{z})");
            }

            Assert.AreEqual(4f, x, 0.06f);
            Assert.AreEqual(0f, z, 0.06f);
        }

        [Test]
        public void PassageNeedsCrouchAndTheOniFits()
        {
            // A passage along Z, walled in by two long blocks (to past the grid edge) so the only way north is through it.
            List<PropBox> props = Props(PropKind.LowPassage, 0f, 0f);
            props.Add(new PropBox(-5.5f, 0f, 4.5f, 1.2f, 0f, 1.5f));
            props.Add(new PropBox(5.5f, 0f, 4.5f, 1.2f, 0f, 1.5f));
            RoomNavGrid grid = Grid(props);

            Assert.IsTrue(grid.NeedsCrouch(0f, 0f, 0.1f), "under the roof");
            Assert.IsFalse(grid.NeedsCrouch(0f, -4f, 0.5f), "well outside");
            Assert.IsTrue(grid.StraightClear(0f, -4f, 0f, 4f), "crouch cells do not block a body that fits");
            Assert.IsTrue(grid.NextWaypoint(0f, -4f, 0f, 4f, out float wx, out float wz));
            Assert.AreEqual(0f, wx, 0.3f, "heads for the passage, the only way through");
            Assert.Greater(wz, -4f);

            Assert.IsTrue(grid.NextWaypoint(-2f, -4f, 0f, 4f, out wx, out wz));
            Assert.AreEqual(0f, wx, 0.3f, "from off to the side it still lines up with the passage");
        }

        [Test]
        public void TooBigBodyRoutesAround()
        {
            List<PropBox> props = Props(PropKind.LowPassage, 0f, 0f);
            RoomNavGrid grid = Grid(props, radius: 0.7f);
            Assert.IsTrue(grid.NextWaypoint(0f, -4f, 0f, 4f, out float wx, out float wz));
            Assert.IsFalse(grid.StraightClear(0f, -4f, 0f, 4f), "the passage is blocked for this body");
            Assert.Greater(Math.Abs(wx), 0.9f, "goes around the passage, not into it");
        }

        [Test]
        public void TooBigBodyStopsOutsideWhenTheTargetIsInside()
        {
            List<PropBox> props = Props(PropKind.LowPassage, 0f, 0f);
            RoomNavGrid grid = Grid(props, radius: 0.7f);
            float x = 0f;
            float z = -4f;
            for (int i = 0; i < 300; i++)
            {
                Assert.IsTrue(grid.NextWaypoint(x, z, 0f, 0f, out float wx, out float wz));
                float dx = wx - x;
                float dz = wz - z;
                float length = (float)Math.Sqrt(dx * dx + dz * dz);
                if (length < 0.01f)
                {
                    break;
                }

                float step = Math.Min(0.1f, length);
                x += dx / length * step;
                z += dz / length * step;
            }

            float distance = (float)Math.Sqrt(x * x + z * z);
            Assert.Greater(distance, 1.2f, "waits outside the passage");
            Assert.Less(distance, 2.5f, "but as close as it fits");
            foreach (PropBox box in props)
            {
                Assert.IsFalse(Inside(x, z, box, 0.6f), "never squeezed into the passage");
            }
        }

        [Test]
        public void TooTallCrouchCannotEnter()
        {
            List<PropBox> props = Props(PropKind.LowPassage, 0f, 0f);
            RoomNavGrid grid = Grid(props, crouch: 1.3f);
            Assert.IsFalse(grid.StraightClear(0f, -4f, 0f, 4f));
            Assert.AreEqual(1.2f, grid.ClearanceAt(0f, 0f), 1e-4f);
        }

        [Test]
        public void TargetOutsideGridIsFree()
        {
            RoomNavGrid grid = Grid(Props(PropKind.Crate, 3f, 3f));
            Assert.IsTrue(grid.NextWaypoint(0f, 0f, 20f, 0f, out float wx, out float wz));
            Assert.AreEqual(20f, wx, 1e-4f);
            Assert.AreEqual(0f, wz, 1e-4f);
        }

        [Test]
        public void StraightClearAvoidsSpecifiedPoint()
        {
            RoomNavGrid grid = Grid(new List<PropBox>());
            // Point is directly between start and end
            Assert.IsFalse(grid.StraightClear(-4f, 0f, 4f, 0f, true, 0f, 0f, 1f), "straight path crosses avoid circle");
            // Point is far away from path
            Assert.IsTrue(grid.StraightClear(-4f, 0f, 4f, 0f, true, 0f, 3f, 1f), "straight path does not cross avoid circle");
            // Point is behind start
            Assert.IsTrue(grid.StraightClear(0f, 0f, 4f, 0f, true, -2f, 0f, 1f), "point behind start does not block forward path");
        }

        [Test]
        public void NextWaypointRoutesAroundAvoidancePoint()
        {
            RoomNavGrid grid = Grid(new List<PropBox>());
            // Without avoidance, heads straight to (4, 0)
            Assert.IsTrue(grid.NextWaypoint(-4f, 0f, 4f, 0f, out float wx1, out float wz1));
            Assert.AreEqual(4f, wx1, 1e-4f);
            Assert.AreEqual(0f, wz1, 1e-4f);

            // With an obstacle / ally at (0, 0), NextWaypoint diverts sideways around (0, 0)
            Assert.IsTrue(grid.NextWaypoint(-4f, 0f, 4f, 0f, true, out float wx2, out float wz2, 0f, 0f, 1.2f));
            Assert.Greater(Math.Abs(wz2), 0.1f, "diverts laterally away from Z=0 to route around avoid point");
        }

        // ---- props the body can push (plan 3) ----

        private static PropBox Crate(float x, float z, float halfX, float halfZ) =>
            new PropBox(x, z, halfX, halfZ, 0f, 0.4f) { Mass = 15f, Friction = 0.5f };

        /// <summary>The oni's patrol speed (m/s): how the grid turns seconds of shoving into metres of walking.</summary>
        private const float OniWalk = 2.52f;

        private static BodySpec OniDriving(float drive)
        {
            BodySpec body = BodySpec.Oni();
            body.DriveForce = drive;
            return body;
        }

        private static RoomNavGrid GridDriving(IReadOnlyList<PropBox> props, float drive) =>
            new RoomNavGrid(0f, 0f, 4f, props, OniRadius, OniStand, OniCrouch, 0.25f, OniDriving(drive), OniWalk);

        [Test]
        public void ShoveTimeOfTheCrateForTheStandardOni()
        {
            BodySpec oni = OniDriving(525f);
            PhysicalPropSpec crate = PropCatalog.For(PropKind.SmallCrate);
            // The soles grip 0.8 * m * g, more than the 525 N drive, so the drive is the push.
            float push = Math.Min(525f, 0.8f * oni.Mass * TipRules.Gravity);
            float friction = crate.Friction * crate.Mass * TipRules.Gravity;
            float acceleration = (push - friction) / (oni.Mass + crate.Mass);
            float expected = (float)Math.Sqrt(2f * 0.6f / acceleration);
            Assert.AreEqual(expected, PushRules.ShoveSeconds(oni, crate, 0.6f), 1e-4f);
            Assert.Less(PushRules.ShoveSeconds(oni, crate, 0.6f), 1f, "a crate goes quickly");
        }

        [Test]
        public void AnUnshiftablePropIsAWall()
        {
            // The array's static friction is 883 N: more than the oni's 525 N push.
            Assert.IsTrue(float.IsPositiveInfinity(PushRules.ShoveSeconds(OniDriving(525f), PropCatalog.For(PropKind.GasCylinder), 1f)));
            Assert.IsTrue(float.IsPositiveInfinity(PushRules.ShoveSeconds(OniDriving(525f), PropCatalog.For(PropKind.Crate), 1f)), "bolted down");
            PropBox array = new PropBox(0f, 0f, 0.5f, 0.5f, 0f, 1.9f) { Mass = 200f, Friction = 0.45f };
            RoomNavGrid grid = GridDriving(new List<PropBox> { array }, 525f);
            Assert.IsFalse(grid.IsCostly(0f, 0f));
            Assert.Less(grid.ClearanceAt(0f, 0f), 0.01f, "a wall");
        }

        [Test]
        public void ACheapDetourBeatsShovingTheCylinder()
        {
            PropBox cylinder = new PropBox(0f, 0f, 0.115f, 0.115f, 0f, 1.45f) { Mass = 70f, Friction = 0.45f };
            RoomNavGrid grid = GridDriving(new List<PropBox> { cylinder }, 525f);
            Assert.IsTrue(grid.IsCostly(0f, 0f));
            // Straight across costs the shove (0.23 m of width, a = (525 - 309) / 200 m/s2: 0.65 s, 1.6 m of walking at 2.52 m/s);
            // round it adds about half a metre.
            Assert.IsTrue(grid.NextWaypoint(-2f, 0f, 2f, 0f, true, out _, out float wz));
            Assert.Greater(Math.Abs(wz), 0.1f, "the way round is used");
        }

        /// <summary>Walks waypoint to waypoint toward the goal; the furthest z it gets to.</summary>
        private static float WalkNorth(RoomNavGrid grid, float fromZ, float toZ)
        {
            float x = 0f;
            float z = fromZ;
            for (int i = 0; i < 40; i++)
            {
                if (!grid.NextWaypoint(x, z, 0f, toZ, true, out float wx, out float wz))
                {
                    break;
                }

                x = wx;
                z = wz;
            }

            return z;
        }

        [Test]
        public void APushableBoxIsCostlyNotSolid()
        {
            List<PropBox> crate = new List<PropBox> { Crate(0f, 0f, 0.3f, 0.2f) };
            RoomNavGrid strong = GridDriving(crate, 525f);
            Assert.IsTrue(strong.IsCostly(0f, 0f));
            Assert.AreEqual(float.MaxValue, strong.ClearanceAt(0f, 0f), "it does not wall the cell off");

            // A free way round of nearly the same length: the body takes it.
            Assert.IsTrue(strong.NextWaypoint(-2f, 0f, 2f, 0f, true, out _, out float wz));
            Assert.Greater(Math.Abs(wz), 0.2f, "the way round is used");

            // A body that cannot shift it sees a wall.
            RoomNavGrid weak = GridDriving(crate, 50f);
            Assert.IsFalse(weak.IsCostly(0f, 0f));
            Assert.Less(weak.ClearanceAt(0f, 0f), 0.01f);
        }

        [Test]
        public void TheOnlyWayThroughAPushableBoxIsTaken()
        {
            // A box right across the room, wall to wall.
            List<PropBox> across = new List<PropBox> { Crate(0f, 0f, 5f, 0.2f) };
            Assert.Greater(WalkNorth(GridDriving(across, 525f), -3f, 3f), 2.5f, "walks through it");
            Assert.Less(WalkNorth(GridDriving(across, 50f), -3f, 3f), -0.5f, "stops short of a wall");
        }

        // A wall along z = 1 with a 1.2 m gap at x = 0 (two 3 m segments, 0.2 m thick); a pillar beside the gap keeps a grid.
        private static List<WallBlock> WallWithGap() => new List<WallBlock>
        {
            new WallBlock(-2.1f, 1f, 1f, 0f, 1.5f, 0.1f),
            new WallBlock(2.1f, 1f, 1f, 0f, 1.5f, 0.1f),
        };

        [Test]
        public void AWallKeepsTheBodyItsHalfWidthAwayAndAGapNarrowerThanTheBodyIsClosed()
        {
            var props = Props(PropKind.Pillar, 5f, -5f);
            var grid = new RoomNavGrid(0f, 0f, 8.5f, props, WallWithGap(), null, 0.45f, OniStand, OniCrouch);
            Assert.IsTrue(grid.IsBlocked(-2f, 1.3f, true), "within the radius of the wall");
            Assert.IsFalse(grid.IsBlocked(-2f, 2.2f, true), "further than the radius plus half the wall");
            var wide = new RoomNavGrid(0f, 0f, 8.5f, props, WallWithGap(), null, 0.7f, OniStand, OniCrouch);
            Assert.IsTrue(wide.IsBlocked(0f, 1f, true), "a 1.2 m gap is closed to a body 1.4 m wide");
            Assert.IsFalse(wide.NextWaypoint(0f, -3f, 0f, 4f, true, out _, out _) && wide.StraightClear(0f, -3f, 0f, 4f),
                "no way straight through the closed gap");
        }

        [Test]
        public void ADoorLaneKeepsTheWayThroughOpenForABodyThatFitsOnlyCentred()
        {
            var props = Props(PropKind.Pillar, 5f, -5f);
            var lane = new List<WallBlock> { new WallBlock(0f, 1f, 0f, 1f, 3f, 0.15f) };
            var grid = new RoomNavGrid(0f, 0f, 8.5f, props, WallWithGap(), lane, 0.55f, OniStand, OniCrouch);
            Assert.IsFalse(grid.IsBlocked(0.1f, 1f, true), "on the axis of the gap");
            Assert.IsTrue(grid.IsBlocked(0.45f, 1f, true), "off the lane the wall still counts");
            Assert.IsTrue(grid.StraightClear(0f, -1.5f, 0f, 3.5f), "the way through along the axis is clear");
        }

        [Test]
        public void ADoorLaneDoesNotOpenAWayThroughACoolingTower()
        {
            // The diag of 2026-11-22: a tower filed as a block 2.5 m in front of a door, on its axis; the lane opened a free strip straight into it.
            var props = Props(PropKind.Pillar, 5f, -5f);
            var lane = new List<WallBlock> { new WallBlock(0f, 1f, 0f, 1f, 4f, 0.15f) };
            var walls = WallWithGap();
            walls.Add(new WallBlock(0f, 4.5f, 1f, 0f, 1.8f, 1.8f) { KeptInLanes = true });
            var grid = new RoomNavGrid(0f, 0f, 8.5f, props, walls, lane, 0.55f, OniStand, OniCrouch);
            Assert.IsFalse(grid.IsBlocked(0.1f, 1f, true), "the doorway's own lane stays open");
            Assert.IsTrue(grid.IsBlocked(0.1f, 2.4f, true), "within the body's half width of the tower, on the axis");
        }

        [Test]
        public void ABodyInAPocketTheGridShowsClosedIsToldThereIsNoWay()
        {
            // A ring of walls around the body with no gap.
            var ring = new List<WallBlock>
            {
                new WallBlock(0f, 1.2f, 1f, 0f, 1.4f, 0.1f),
                new WallBlock(0f, -1.2f, 1f, 0f, 1.4f, 0.1f),
                new WallBlock(1.2f, 0f, 0f, 1f, 1.4f, 0.1f),
                new WallBlock(-1.2f, 0f, 0f, 1f, 1.4f, 0.1f),
            };
            var grid = new RoomNavGrid(0f, 0f, 8.5f, Props(PropKind.Pillar, 5f, -5f), ring, null, 0.45f, OniStand, OniCrouch);
            // It first walks to the corner of the pocket nearest the target, then is told there is no way.
            float x = 0f, z = 0f;
            bool routed = true;
            for (int i = 0; i < 300 && routed; i++)
            {
                routed = grid.NextWaypoint(x, z, 5f, 5f, true, out float wx, out float wz);
                float dx = wx - x, dz = wz - z, length = (float)Math.Sqrt(dx * dx + dz * dz);
                if (length < 0.01f)
                {
                    break;
                }

                float step = Math.Min(0.1f, length);
                x += dx / length * step;
                z += dz / length * step;
            }

            Assert.IsFalse(routed, "no way out: the caller is told, not left standing");
            Assert.Less(Math.Abs(x), 1.2f, "and it was still in the pocket");
        }

        [Test]
        public void ALowBlockKeepsTheBodyOnlyAsFarAsTheCollidersThatReachIt()
        {
            // The Breaker: a 0.3 m block on the floor is under its lower-body block (from 0.35 m), so only its capsule (0.48) meets it;
            // a wall meets the widest block (0.79). Cells are 0.25 m, so the two clearances are told apart a cell centre 0.575 m
            // from the block's face (grid origin -8.5, centres at -8.375 + 0.25 k).
            BodySpec breaker = BodySpec.ForArchetype(OniArchetype.Breaker);
            float low3 = breaker.ClearanceRadius(0f, 0.3f);
            float all = breaker.ClearanceRadius(0f, float.MaxValue);
            Assert.Less(low3, 0.575f, "setup: the capsule alone is narrower than the gap");
            Assert.Greater(all, 0.575f, "setup: the widest block is wider");
            var low = new List<WallBlock> { new WallBlock(0f, 2f, 1f, 0f, 0.3f, 0.3f, 0f, 0.3f) };
            var tall = new List<WallBlock> { new WallBlock(0f, 2f, 1f, 0f, 0.3f, 0.3f) };
            var props = Props(PropKind.Pillar, 5f, -5f);
            var lowGrid = new RoomNavGrid(0f, 0f, 8.5f, props, low, null, breaker.Radius, breaker.Height, breaker.CrouchHeight, 0.25f, breaker, 1f);
            var tallGrid = new RoomNavGrid(0f, 0f, 8.5f, props, tall, null, breaker.Radius, breaker.Height, breaker.CrouchHeight, 0.25f, breaker, 1f);
            float between = 1.125f;
            Assert.IsFalse(lowGrid.IsBlocked(0f, between, true), "the low block keeps only the legs' width");
            Assert.IsTrue(tallGrid.IsBlocked(0f, between, true), "a wall keeps the widest");
        }
    }
}