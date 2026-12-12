using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    public class FloorArchetypePlannerTests
    {
        [Test]
        public void FloorCurveRespectsUnlocksAndGuaranteesAcrossFloors()
        {
            int[] floors = { 1, 2, 3, 6, 12 };
            foreach (int floor in floors)
            {
                int gridSize = floor >= 10 ? 6 : (floor >= 6 ? 5 : 4);
                for (ulong s = 1; s <= 10; s++)
                {
                    MazeTopology topology = new ProceduralHoneycombGenerator().Generate(
                        MazeGenParams.Default(gridSize, gridSize, s * 31UL + (ulong)floor));

                    Dictionary<RoomId, RoomArchetypeAssignment> plan = FloorArchetypePlanner.Plan(
                        topology, floor, topology.SpawnCoord, topology.ExitCoord, new SeededRandom(s * 97UL));

                    Assert.AreEqual(topology.Rooms.Count, plan.Count);
                    Assert.AreEqual(RoomArchetypeId.Utility, plan[topology.SpawnCoord].Archetype);
                    Assert.AreEqual(RoomArchetypeId.Utility, plan[topology.ExitCoord].Archetype);

                    var seenStencils = new HashSet<string>();
                    var seenTypes = new HashSet<RoomArchetypeId>();

                    foreach (RoomArchetypeAssignment item in plan.Values)
                    {
                        Assert.IsTrue(seenStencils.Add(item.StencilCode),
                            $"Floor {floor} seed {s} produced duplicate stencil '{item.StencilCode}'.");
                        seenTypes.Add(item.Archetype);

                        if (floor == 1)
                        {
                            Assert.AreNotEqual(RoomArchetypeId.FloodedPump, item.Archetype);
                            Assert.AreNotEqual(RoomArchetypeId.BlackoutSubstation, item.Archetype);
                        }
                        else if (floor == 2)
                        {
                            Assert.AreNotEqual(RoomArchetypeId.BlackoutSubstation, item.Archetype);
                        }

                        if (item.StructurePreset != null && item.StructurePreset.Blocks.Count > 0)
                        {
                            InteriorValidationResult res = InteriorPlacementValidator.ValidateRoom(
                                item.StructurePreset.Blocks, item.LayoutRotationStep * 60f);
                            Assert.IsTrue(res.IsValid,
                                $"Archetype {item.Archetype} preset '{item.StructurePreset.Id}' failed rotation {item.LayoutRotationStep * 60}: {res.FailureReason}");
                        }
                    }

                    if (floor >= 3)
                    {
                        foreach (RoomArchetypeId special in FloorArchetypeCurve.SpecialArchetypes)
                        {
                            Assert.IsTrue(seenTypes.Contains(special),
                                $"Floor {floor} seed {s} missing guaranteed archetype {special}.");
                        }
                    }
                }
            }
        }
    }
}
