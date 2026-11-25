using System.Collections;
using System.Collections.Generic;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Every door of a generated floor is usable by every oni (the user's pick, 2026-11-02): no fixed prop leaves a body too little
    /// room to line up in front of a door. A cooling tower toward a corner stood in front of the doors beside it and the Breaker, unable
    /// to reach the door, stood still in front of the tower (the user's recording). Built as the game is (props and archetypes on).
    /// </summary>
    public class MapDoorwayPlayTests : GrabArenaTests
    {
        [TearDown]
        public void DoorwayTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.StartFloor = 1;
        }

        public static ulong[] Seeds => new ulong[]
        {
            1UL, 2UL, 3UL, 4UL, 5UL, 6UL, 7UL, 8UL, 9UL, 10UL, 11UL, 12UL, 13UL, 14UL, 15UL, 16UL,
            639292250058305580UL, // the user's recording, 2026-11-02
            639298394083414540UL, 639305935692942430UL, // the user's playtests of floor 3, 2026-11-10 and 2026-11-18 (onis stalled at doors)
        };

        [UnityTest]
        public IEnumerator EveryDoorFitsTheWidestOniAndTheTowersStayOffTheSpawn([ValueSource(nameof(Seeds))] ulong seed)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.SeedOverride = seed;
            yield return Load(1);
            game = GrayboxGame.Instance;
            RoomMap map = game.Map;
            OniController widest = null;
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.HoldOff(600f);
                if (widest == null || oni.Body.ClearanceRadius(0f, float.MaxValue) > widest.Body.ClearanceRadius(0f, float.MaxValue))
                {
                    widest = oni;
                }
            }

            Assert.IsNotNull(widest);
            var report = new StringBuilder($"DOORWAYS seed {seed} widest {widest.Archetype} ({widest.Body.ClearanceRadius(0f, float.MaxValue):F2}):");
            var closed = new List<string>();
            foreach (Door door in map.Doors)
            {
                if (door.Kind == DoorKind.TurnstileGate || !door.CanOniPass())
                {
                    continue;
                }

                if (!widest.BodyFitsDoor(door.RoomA, door.RoomB))
                {
                    closed.Add($"{door.RoomA}-{door.RoomB}");
                }
            }

            var towers = new List<Collider>();
            foreach (Collider c in Object.FindObjectsOfType<Collider>())
            {
                if (c.name == "Prop_CoolingTower")
                {
                    towers.Add(c);
                    report.Append($" tower at {c.bounds.center}");
                }
            }

            Debug.Log(report + (closed.Count > 0 ? " CLOSED " + string.Join(",", closed) : " all doors fit"));
            Assert.IsEmpty(closed, "doors the widest oni cannot reach");

            Vector3 spawn = game.SpawnPosition;
            foreach (Collider tower in towers)
            {
                Vector3 nearest = tower.ClosestPoint(new Vector3(spawn.x, tower.bounds.center.y, spawn.z));
                float gap = new Vector2(nearest.x - spawn.x, nearest.z - spawn.z).magnitude;
                Assert.Greater(gap, 0.6f, "a tower leaves the spawn point clear");
                foreach (Collider other in Object.FindObjectsOfType<Collider>())
                {
                    if (other == tower || !other.name.StartsWith("Prop_") || other.name == "Prop_CoolingTower")
                    {
                        continue;
                    }

                    Assert.IsFalse(Physics.ComputePenetration(tower, tower.transform.position, tower.transform.rotation,
                            other, other.transform.position, other.transform.rotation, out _, out float depth) && depth > 0.05f,
                        $"the tower does not stand in {other.name} at {other.bounds.center}");
                }
            }
        }

        /// <summary>
        /// No cooling tower stands on a door's way in (the diag of 2026-11-22: towers stood on a door's axis 1.65-2.8 m in, a Breaker came
        /// through, met the tower before it was clear of the leaves and stood wedged between the tower, the wall and an open leaf): the widest
        /// oni walks straight in along the axis to its line-up point (a leaf length and its own half width in) with
        /// <see cref="NavBlocks.TowerMargin"/> to spare. On a floor that moves every edge may come to have a door, so all six count.
        /// </summary>
        [UnityTest]
        public IEnumerator NoTowerStandsInADoorsWayIn([ValueSource(nameof(Seeds))] ulong seed, [Values(1, 3)] int floor)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.SeedOverride = seed;
            GrayboxBootstrap.StartFloor = floor;
            yield return Load(1);
            GrayboxBootstrap.StartFloor = 1;
            game = GrayboxGame.Instance;
            RoomMap map = game.Map;
            BodySpec widest = DoorwayClearance.WidestOni();
            float clearance = widest.ClearanceRadius(0f, float.MaxValue);
            var bad = new List<string>();
            int towers = 0;
            foreach (Collider c in Object.FindObjectsOfType<Collider>())
            {
                if (c.name != "Prop_CoolingTower" || !(c is BoxCollider box))
                {
                    continue;
                }

                towers++;
                Room room = map.Nearest(c.bounds.center);
                WallBlock block = NavBlocks.Block(box);
                var ways = new List<(string Name, Vector3 Mid, Vector3 Inward, float Approach)>();
                if (game.Reconfig != null)
                {
                    NavBlocks.DoorLane(null, widest, out _, out float approach, out _);
                    for (int e = 0; e < 6; e++)
                    {
                        NavBlocks.EdgeAxis(room, e, out Vector3 mid, out Vector3 axis);
                        ways.Add(("edge " + e, mid, -axis, approach));
                    }
                }
                else
                {
                    foreach (Door door in map.Doors)
                    {
                        if (door.RoomA.Equals(RoomMap.ToId(room)) || door.RoomB.Equals(RoomMap.ToId(room)))
                        {
                            NavBlocks.DoorLane(door, widest, out _, out float approach, out _);
                            Vector3 inward = room.Center - door.Midpoint;
                            inward.y = 0f;
                            ways.Add((door.name, door.Midpoint, inward.normalized, approach));
                        }
                    }
                }

                foreach (var way in ways)
                {
                    float gap = NavBlocks.AxisGap(block, way.Mid, way.Inward, way.Approach);
                    if (gap < clearance + NavBlocks.TowerMargin - 0.01f)
                    {
                        bad.Add($"room {RoomMap.ToId(room)} {way.Name}: tower {gap:F2} m off the way in (needs {clearance + NavBlocks.TowerMargin:F2})");
                    }
                }
            }

            TestContext.WriteLine($"seed {seed} floor {floor}: {towers} towers");
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>The user's screenshot, 2026-11-07: both rooms of a breached edge built its frame, so one hole had two frames lying by it.</summary>
        [UnityTest]
        public IEnumerator ABreachedDoorwayHasOneFallenFrame([ValueSource(nameof(Seeds))] ulong seed)
        {
            GrayboxBootstrap.SeedOverride = seed;
            yield return Load(1);
            int frames = 0;
            int openings = 0;
            foreach (Transform t in Object.FindObjectsOfType<Transform>())
            {
                frames += t.name == "FallenDoorFrame" ? 1 : 0;
                openings += t.name == "BreachedWallOpening" ? 1 : 0;
            }

            Assert.LessOrEqual(frames, 1, "floor one has one breach");
            Assert.LessOrEqual(openings, 1, "and one hole's model");
        }

        [UnityTest]
        public IEnumerator NoPropPensAnOniInAFallenDoorFrame([ValueSource(nameof(Seeds))] ulong seed)
        {
            // The user's recording, 2026-11-03: a gas cylinder array beside a fallen frame left a Breaker no room to step off its bars.
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.SeedOverride = seed;
            yield return Load(1);
            game = GrayboxGame.Instance;
            float margin = DoorwayClearance.WidestOni().ClearanceRadius(0f, float.MaxValue);
            int frames = 0;
            foreach (Transform t in Object.FindObjectsOfType<Transform>())
            {
                if (t.name != "FallenDoorFrame")
                {
                    continue;
                }

                frames++;
                Bounds frame = new Bounds(t.position, Vector3.zero);
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
                {
                    frame.Encapsulate(r.bounds);
                }

                frame.Expand(new Vector3(2f * margin, 0f, 2f * margin));
                foreach (Collider c in Physics.OverlapBox(frame.center, frame.extents + Vector3.up * 2f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                {
                    bool prop = c.GetComponentInParent<PhysicalProp>() != null || c.GetComponentInParent<AnchoredProp>() != null || c.name.StartsWith("Prop_");
                    Assert.IsFalse(prop, $"seed {seed}: {c.name} stands within the widest oni's clearance of a fallen door frame");
                }
            }

            TestContext.WriteLine($"seed {seed}: {frames} fallen frames");
        }
    }
}
