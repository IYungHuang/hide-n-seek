using System;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class PropPlannerTests
    {
        private readonly HoneycombLayout layout = new HoneycombLayout(4, 4);

        private List<PlannedProp> Plan(ulong seed, params RoomId[] keepEmpty) =>
            PropPlanner.Plan(layout, keepEmpty, new SeededRandom(seed), PropPlanner.DefaultSpotRadius);

        [Test]
        public void SameSeedSamePlan()
        {
            List<PlannedProp> a = Plan(7);
            List<PlannedProp> b = Plan(7);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Room, b[i].Room);
                Assert.AreEqual(a[i].Kind, b[i].Kind);
                Assert.AreEqual(a[i].OffsetX, b[i].OffsetX);
                Assert.AreEqual(a[i].OffsetZ, b[i].OffsetZ);
                Assert.AreEqual(a[i].AlongX, b[i].AlongX);
            }
        }

        [Test]
        public void KeepEmptyRoomsGetNoProps()
        {
            RoomId spawn = new RoomId(0, 0);
            RoomId exit = new RoomId(3, 3);
            for (ulong seed = 1; seed <= 20; seed++)
            {
                foreach (PlannedProp prop in Plan(seed, spawn, exit))
                {
                    Assert.AreNotEqual(spawn, prop.Room);
                    Assert.AreNotEqual(exit, prop.Room);
                }
            }
        }

        [Test]
        public void TakenCornersGetNoProps()
        {
            RoomId spawn = new RoomId(0, 0);
            (RoomId, int)[] taken = { (spawn, 1) };
            float cornerX = 0f;
            float cornerZ = PropPlanner.DefaultSpotRadius;
            bool spawnGotProps = false;
            for (ulong seed = 1; seed <= 40; seed++)
            {
                foreach (PlannedProp prop in PropPlanner.Plan(layout, new RoomId[0], new SeededRandom(seed),
                             PropPlanner.DefaultSpotRadius, taken))
                {
                    if (!prop.Room.Equals(spawn))
                    {
                        continue;
                    }

                    spawnGotProps = true;
                    // Corner 1 sits straight along +Z; a passage there would be at a slightly wider radius.
                    Assert.IsFalse(Math.Abs(prop.OffsetX - cornerX) < 0.01f && prop.OffsetZ > cornerZ - 0.01f, "seed " + seed);
                }
            }

            Assert.IsTrue(spawnGotProps, "the room still takes props in its other corners");
        }

        [Test]
        public void PlanHasAPassageAndACrate()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                List<PlannedProp> plan = Plan(seed, new RoomId(0, 0));
                Assert.IsTrue(plan.Exists(p => p.Kind == PropKind.LowPassage), "seed " + seed);
                Assert.IsTrue(plan.Exists(p => p.Kind == PropKind.Crate), "seed " + seed);
                Assert.IsTrue(plan.Exists(p => p.Kind == PropKind.GasCylinder), "seed " + seed);
                Assert.IsTrue(plan.Exists(p => p.Kind == PropKind.RoboticArm), "seed " + seed);
            }
        }

        [Test]
        public void TwoPropsNeverShareARoomSpot()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                HashSet<string> spots = new HashSet<string>();
                foreach (PlannedProp prop in Plan(seed))
                {
                    Assert.IsTrue(spots.Add(prop.Room + ":" + prop.OffsetX.ToString("F2") + "," + prop.OffsetZ.ToString("F2")));
                }
            }
        }

        [Test]
        public void PropsStayOffCentreToDoorLines()
        {
            const float inflate = 0.45f;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                foreach (PlannedProp prop in Plan(seed))
                {
                    foreach (PropBox box in PropShapes.Boxes(prop.Kind, prop.OffsetX, prop.OffsetZ, prop.AlongX))
                    {
                        for (int edge = 0; edge < 6; edge++)
                        {
                            // Doors sit at edge midpoints, at 60 degrees times (edge + 1) in room space (x = cos, z = sin).
                            double angle = Math.PI / 180.0 * (60.0 * (edge + 1));
                            float dx = (float)Math.Cos(angle);
                            float dz = (float)Math.Sin(angle);
                            Assert.IsFalse(
                                SegmentHitsBox(0f, 0f, dx * 6.5f, dz * 6.5f, box, inflate),
                                $"seed {seed} {prop.Kind} at ({prop.OffsetX},{prop.OffsetZ}) blocks the door at edge {edge}");
                        }
                    }
                }
            }
        }

        [Test]
        public void PassagesLieAlongX()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                foreach (PlannedProp prop in Plan(seed))
                {
                    if (prop.Kind != PropKind.LowPassage)
                    {
                        continue;
                    }

                    Assert.IsTrue(prop.AlongX, "seed " + seed + ": a passage lies along X");
                    Assert.AreEqual(4.4f, Math.Abs(prop.OffsetZ), 1e-3f, "seed " + seed + ": in a north or south corner");
                }
            }
        }

        [Test]
        public void PassageMouthsStayInsideTheRoom()
        {
            const float inflate = 0.45f;
            const float radius = 7.5f - 0.25f;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                foreach (PlannedProp prop in Plan(seed))
                {
                    if (prop.Kind != PropKind.LowPassage)
                    {
                        continue;
                    }

                    PassageInfo passage = new PassageInfo(prop.OffsetX, prop.OffsetZ, prop.AlongX);
                    for (int end = 0; end < 2; end++)
                    {
                        passage.Mouth(end, 1f, out float x, out float z);
                        foreach (float dx in new[] { -inflate, inflate })
                        {
                            foreach (float dz in new[] { -inflate, inflate })
                            {
                                Assert.IsTrue(
                                    IsInsideHex(x + dx, z + dz, radius),
                                    $"seed {seed}: mouth {end} at ({x},{z}) leaves the room");
                            }
                        }
                    }
                }
            }
        }

        private static MazeTopology Maze(ulong seed) =>
            new ProceduralHoneycombGenerator().Generate(MazeGenParams.Default(4, 4, seed));

        [Test]
        public void NoMovablePropInADeadEndRoom()
        {
            int deadEnds = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                MazeTopology maze = Maze(seed);
                foreach (RoomId room in maze.Rooms)
                {
                    if (PropPlanner.IsDeadEnd(maze, room))
                    {
                        deadEnds++;
                    }
                }

                foreach (PlannedProp prop in PropPlanner.Plan(maze, new[] { maze.ExitCoord }, new SeededRandom(seed), PropPlanner.DefaultSpotRadius))
                {
                    if (PropPlanner.IsDeadEnd(maze, prop.Room))
                    {
                        Assert.IsFalse(PropCatalog.For(prop.Kind).Movable, $"seed {seed}: {prop.Kind} in dead end {prop.Room}");
                    }
                }
            }

            Assert.Greater(deadEnds, 0, "the seeds must produce dead ends or this test checks nothing");
        }

        [Test]
        public void MovablePropsStillAppear()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                MazeTopology maze = Maze(seed);
                List<PlannedProp> plan = PropPlanner.Plan(maze, new[] { maze.ExitCoord }, new SeededRandom(seed), PropPlanner.DefaultSpotRadius);
                bool freeRoom = false;
                foreach (RoomId room in maze.Rooms)
                {
                    freeRoom |= !room.Equals(maze.ExitCoord) && !PropPlanner.IsDeadEnd(maze, room);
                }

                if (freeRoom)
                {
                    Assert.IsTrue(plan.Exists(p => p.Kind == PropKind.GasCylinder), "seed " + seed);
                }
            }
        }

        [Test]
        public void PropsKeepTheirCornerRadius()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                MazeTopology maze = Maze(seed);
                foreach (PlannedProp prop in PropPlanner.Plan(maze, new RoomId[0], new SeededRandom(seed), PropPlanner.DefaultSpotRadius))
                {
                    float expected = prop.Kind == PropKind.LowPassage ? PropPlanner.PassageSpotRadius : PropPlanner.DefaultSpotRadius;
                    Assert.AreEqual(expected, (float)Math.Sqrt(prop.OffsetX * prop.OffsetX + prop.OffsetZ * prop.OffsetZ), 1e-3f, $"seed {seed} {prop.Kind}");
                }
            }
        }

        private static bool IsInsideHex(float x, float z, float radius)
        {
            double apothem = radius * Math.Sqrt(3.0) * 0.5;
            if (Math.Abs(x) > apothem)
            {
                return false;
            }

            return Math.Abs(z) <= radius - Math.Abs(x) / Math.Sqrt(3.0);
        }

        [Test]
        public void LowPassageShape()
        {
            IReadOnlyList<PropBox> boxes = PropShapes.Boxes(PropKind.LowPassage, 0f, 0f, false);
            Assert.AreEqual(3, boxes.Count);

            float roofBottom = float.MaxValue;
            float innerLeft = float.MinValue;
            float innerRight = float.MaxValue;
            foreach (PropBox box in boxes)
            {
                if (box.Bottom > 0.3f)
                {
                    roofBottom = box.Bottom;
                    Assert.AreEqual(1.5f, box.Top, 1e-4f);
                    continue;
                }

                Assert.AreEqual(2.4f, box.HalfZ * 2f, 1e-4f, "along Z");
                if (box.CenterX < 0f)
                {
                    innerLeft = box.CenterX + box.HalfX;
                }
                else
                {
                    innerRight = box.CenterX - box.HalfX;
                }
            }

            Assert.AreEqual(1.2f, roofBottom, 1e-4f);
            Assert.AreEqual(1.2f, innerRight - innerLeft, 1e-4f);
        }

        [Test]
        public void CrateIsWaistHigh()
        {
            IReadOnlyList<PropBox> boxes = PropShapes.Boxes(PropKind.Crate, 1f, 2f, true);
            Assert.AreEqual(1, boxes.Count);
            Assert.AreEqual(0f, boxes[0].Bottom, 1e-4f);
            Assert.AreEqual(1.2f, boxes[0].Top, 1e-4f);
            Assert.AreEqual(0.6f, boxes[0].HalfX, 1e-4f);
            Assert.AreEqual(1f, boxes[0].CenterX, 1e-4f);
        }

        private static bool SegmentHitsBox(float ax, float az, float bx, float bz, PropBox box, float inflate)
        {
            const int steps = 200;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float x = ax + (bx - ax) * t;
                float z = az + (bz - az) * t;
                if (Math.Abs(x - box.CenterX) <= box.HalfX + inflate && Math.Abs(z - box.CenterZ) <= box.HalfZ + inflate)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
