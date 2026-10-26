using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class ProceduralMazeTests
    {
        [Test]
        public void MazeGeneratorDerivesDeterministicallyFromSeed()
        {
            IMazeGenerator gen = new ProceduralHoneycombGenerator();
            MazeGenParams p1 = MazeGenParams.Default(4, 4, 12345UL);
            MazeGenParams p2 = MazeGenParams.Default(4, 4, 12345UL);
            MazeGenParams pDiff = MazeGenParams.Default(4, 4, 99999UL);

            MazeTopology m1 = gen.Generate(p1);
            MazeTopology m2 = gen.Generate(p2);
            MazeTopology mDiff = gen.Generate(pDiff);

            Assert.AreEqual(m1.Rooms.Count, m2.Rooms.Count);
            Assert.AreEqual(m1.SpawnCoord, m2.SpawnCoord);
            Assert.AreEqual(m1.ExitCoord, m2.ExitCoord);
            Assert.AreEqual(m1.Edges.Count, m2.Edges.Count);

            // Seed difference produces different spawn/exit or room carving
            bool different = m1.SpawnCoord != mDiff.SpawnCoord ||
                             m1.ExitCoord != mDiff.ExitCoord ||
                             m1.Rooms.Count != mDiff.Rooms.Count;
            Assert.IsTrue(different, "Different seed yields different maze topology");
        }

        [Test]
        public void EveryRoomCanReachTheExit()
        {
            IMazeGenerator gen = new ProceduralHoneycombGenerator();
            for (ulong seed = 100; seed < 110; seed++)
            {
                MazeGenParams p = MazeGenParams.Default(4, 4, seed);
                MazeTopology maze = gen.Generate(p);

                Assert.IsTrue(maze.Contains(maze.SpawnCoord), "Spawn room must be active");
                Assert.IsTrue(maze.Contains(maze.ExitCoord), "Exit room must be active");
                Assert.AreNotEqual(maze.SpawnCoord, maze.ExitCoord, "Spawn and exit must be distinct");

                // Every single room in the maze must have a valid path to the exit
                foreach (RoomId room in maze.Rooms)
                {
                    if (room == maze.ExitCoord) continue;
                    Assert.IsTrue(RoomPathing.TryNextStep(maze, room, maze.ExitCoord, out RoomId step),
                        $"Room {room} must have a valid path to exit in seed {seed}");
                    Assert.IsTrue(maze.Contains(step));
                }
            }
        }

        [Test]
        public void MazeContainsBothDoorsAndSolidWalls()
        {
            IMazeGenerator gen = new ProceduralHoneycombGenerator();
            MazeGenParams p = MazeGenParams.Default(4, 4, 42UL);
            MazeTopology maze = gen.Generate(p);

            int doorCount = 0;
            int wallCount = 0;

            foreach (var kvp in maze.Edges)
            {
                if (kvp.Value == MazeEdgeKind.OpenDoor) doorCount++;
                if (kvp.Value == MazeEdgeKind.SolidWall) wallCount++;
            }

            Assert.Greater(doorCount, 5, "Must have doors for passage");
            Assert.Greater(wallCount, 1, "Must have solid walls between rooms to create a true maze");
        }

        [Test]
        public void NeighborsOnlyReturnsDoorsNotSolidWalls()
        {
            IMazeGenerator gen = new ProceduralHoneycombGenerator();
            MazeGenParams p = MazeGenParams.Default(4, 4, 777UL);
            MazeTopology maze = gen.Generate(p);

            foreach (RoomId room in maze.Rooms)
            {
                IReadOnlyList<RoomId> reachable = maze.Neighbors(room);
                foreach (RoomId n in reachable)
                {
                    Assert.IsTrue(maze.HasDoor(room, n), "Reachable neighbor must have an open door");
                    Assert.AreEqual(MazeEdgeKind.OpenDoor, maze.GetEdgeKind(room, n));
                }
            }
        }

        [Test]
        public void MapIntelCorrectlyReflectsCards()
        {
            MapIntel intel = new MapIntel();
            Assert.IsFalse(intel.RevealExit);
            Assert.IsFalse(intel.RevealPickups);
            Assert.IsFalse(intel.RevealOnis);
            Assert.IsFalse(intel.RevealHazards);

            CardDefinition exitCard = CardPool.Find("ExitRadar");
            CardDefinition supplyCard = CardPool.Find("SupplySensor");
            CardDefinition thermalCard = CardPool.Find("ThermalScanner");
            CardDefinition hazardCard = CardPool.Find("HazardBlueprint");

            Assert.IsNotNull(exitCard);
            Assert.IsNotNull(supplyCard);
            Assert.IsNotNull(thermalCard);
            Assert.IsNotNull(hazardCard);

            intel.ApplyCard(exitCard);
            Assert.IsTrue(intel.RevealExit);
            Assert.IsFalse(intel.RevealPickups);

            intel.ApplyCard(supplyCard);
            Assert.IsTrue(intel.RevealPickups);

            intel.ApplyCard(thermalCard);
            Assert.IsTrue(intel.RevealOnis);

            intel.ApplyCard(hazardCard);
            Assert.IsTrue(intel.RevealHazards);

            intel.Reset();
            Assert.IsFalse(intel.RevealExit);
            Assert.IsFalse(intel.RevealPickups);
            Assert.IsFalse(intel.RevealOnis);
            Assert.IsFalse(intel.RevealHazards);
        }
    }
}
