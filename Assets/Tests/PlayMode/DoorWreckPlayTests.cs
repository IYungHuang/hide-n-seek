using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// A turnstile's wreck on a real floor (D-081): one that lies there from the start shares its room with props, pickups and the spawn point,
    /// and one that fell may leave the neighbour's swing door as the door its edge uses.
    /// </summary>
    public class DoorWreckPlayTests : GrabArenaTests
    {
        private RoomMap map;

        [TearDown]
        public void WreckTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
            Time.timeScale = 1f;
        }

        private IEnumerator LoadFloor(int floor, ulong seed)
        {
            GrayboxBootstrap.StartFloor = floor;
            GrayboxBootstrap.SeedOverride = seed;
            GrayboxBootstrap.PropsEnabled = true;
            yield return Load(1);
            game = GrayboxGame.Instance;
            map = game.Map;
            game.Players[0].Pressure.SetSafeSeconds(100000f);
            game.Run.MarkGrabbed();
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                each.gameObject.SetActive(false);
            }
        }

        private IEnumerable<Door> AllDoors()
        {
            foreach (Room room in map.Rooms)
            {
                foreach (RoomEdge edge in room.Edges)
                {
                    if (edge != null && edge.Door != null)
                    {
                        yield return edge.Door;
                    }
                }
            }
        }

        private static List<string> OverlapsOf(GameObject wreck)
        {
            List<string> found = new List<string>();
            if (wreck == null)
            {
                return found;
            }

            foreach (Collider mine in wreck.GetComponentsInChildren<Collider>())
            {
                if (!mine.enabled)
                {
                    continue;
                }

                foreach (Collider other in Physics.OverlapBox(mine.bounds.center, mine.bounds.extents, Quaternion.identity, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore))
                {
                    if (other.transform.IsChildOf(wreck.transform) || !other.name.StartsWith("Prop_") && other.GetComponentInParent<PhysicalProp>() == null)
                    {
                        continue;
                    }

                    if (Physics.ComputePenetration(mine, mine.transform.position, mine.transform.rotation, other, other.transform.position, other.transform.rotation, out _, out float depth) && depth > 0.02f)
                    {
                        found.Add($"{wreck.name}/{mine.name} in {other.name} by {depth:F2} m");
                    }
                }
            }

            return found;
        }

        private static bool IsIn(GameObject wreck, Vector3 point, float radius)
        {
            if (wreck == null)
            {
                return false;
            }

            foreach (Collider mine in wreck.GetComponentsInChildren<Collider>())
            {
                // ClosestPoint gives a disabled collider's point back unchanged (the lamps' boxes are off).
                if (mine.enabled && Vector3.Distance(mine.ClosestPoint(point), point) < radius)
                {
                    return true;
                }
            }

            return false;
        }

        [UnityTest]
        public IEnumerator NothingLiesInAWreckAtTheStartOfAFloor([Values(3, 4, 6)] int floor)
        {
            int wrecks = 0;
            List<string> problems = new List<string>();
            for (ulong seed = 1; seed <= 15; seed++)
            {
                yield return LoadFloor(floor, seed);
                yield return new WaitForFixedUpdate();
                List<Door> down = AllDoors().Where(d => d.IsCollapsed && (d.FrameWreck != null || d.CageWreck != null)).ToList();
                wrecks += down.Count;
                foreach (Door door in down)
                {
                    foreach (string overlap in OverlapsOf(door.FrameWreck).Concat(OverlapsOf(door.CageWreck)))
                    {
                        problems.Add($"seed {seed}: {overlap}");
                    }

                    Vector3 spawn = game.Players[0].Spawn;
                    if (IsIn(door.CageWreck, spawn + Vector3.up * 0.9f, game.Players[0].Controller.Body.Radius) || IsIn(door.FrameWreck, spawn + Vector3.up * 0.2f, game.Players[0].Controller.Body.Radius))
                    {
                        problems.Add($"seed {seed}: {door.name} on the spawn point");
                    }

                    foreach (PickupItem pickup in Object.FindObjectsOfType<PickupItem>())
                    {
                        if (IsIn(door.CageWreck, pickup.transform.position, 0.3f) || IsIn(door.FrameWreck, pickup.transform.position, 0.3f))
                        {
                            problems.Add($"seed {seed}: {door.name} on a pickup {pickup.name}");
                        }
                    }
                }
            }

            foreach (string problem in problems)
            {
                Debug.Log($"WRECKSTART floor {floor} {problem}");
            }

            Debug.Log($"WRECKSTART floor {floor}: {wrecks} wrecks, {problems.Count} problems");
            Assert.AreEqual(0, problems.Count, string.Join("; ", problems));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ASwingDoorThatTakesOverAFallenTurnstilesEdgeOpensBothWays()
        {
            int tried = 0;
            List<string> stuck = new List<string>();
            for (ulong seed = 1; seed <= 30 && tried < 4; seed++)
            {
                yield return LoadFloor(4, seed);
                int done = game.Reconfig.Done;
                Time.timeScale = 4f;
                game.Reconfig.TriggerNow();
                float start = Time.time;
                while (game.Reconfig.Done == done && Time.time - start < 60f)
                {
                    yield return null;
                }

                Time.timeScale = 1f;
                yield return Seconds(6f);

                foreach (Door each in AllDoors().Where(d => d.FrameWreck != null))
                {
                    float top = each.FrameWreck.GetComponentsInChildren<Collider>().Where(c => c.enabled).Max(c => c.bounds.max.y);
                    Assert.Less(top - each.Midpoint.y, RigidCharacter.MaxStep, $"seed {seed}: {each.name}'s frame lies down");
                }

                Door fallen = AllDoors().FirstOrDefault(d => d.IsCollapsed && d.FrameWreck != null && !d.gameObject.activeSelf
                    && map.Doors.Exists(s => s.Kind == DoorKind.StandardSwing && Vector3.Distance(s.Midpoint, d.Midpoint) < 0.6f));
                if (fallen == null)
                {
                    continue;
                }

                Door swing = map.Doors.Find(s => s.Kind == DoorKind.StandardSwing && Vector3.Distance(s.Midpoint, fallen.Midpoint) < 0.6f);
                tried++;
                PlayerController player = game.Players[0].Controller;
                ScriptedPlayerInput scripted = new ScriptedPlayerInput();
                player.InputSource = scripted;
                foreach (int side in new[] { 1, -1 })
                {
                    Vector3 from = swing.Midpoint + swing.Normal * (side * 4f) + Vector3.up * 1f;
                    player.MoveTo(from);
                    player.transform.rotation = Quaternion.LookRotation(-swing.Normal * side);
                    Physics.SyncTransforms();
                    scripted.Current = new PlayerInputFrame { MoveY = 1f };
                    float begun = Time.time;
                    bool through = false;
                    while (Time.time - begun < 8f && !through)
                    {
                        through = Vector3.Dot(player.PhysicalPosition - swing.Midpoint, swing.Normal) * side < -0.8f;
                        yield return null;
                    }
                    scripted.Current = default;
                    Debug.Log($"WRECKDOOR seed {seed} door {swing.name} side {side} through {through} in {Time.time - begun:F1} s");
                    if (!through)
                    {
                        stuck.Add($"seed {seed} side {side}");
                    }

                    yield return Seconds(2.5f);
                }
            }

            Debug.Log($"WRECKDOOR tried {tried}, stuck {stuck.Count}");
            Assert.Greater(tried, 0, "no fallen turnstile left its edge to a swing door in 30 seeds");
            Assert.AreEqual(0, stuck.Count, string.Join("; ", stuck));
        }
        /// <summary>
        /// A Breaker's shoulders fill the opening but for 0.11 m a side: pushed aside by the leaf, or turned, it met the posts and took up to 5.7 s
        /// over the 5.2 m round a door (2.42 s at its walk; the user's playtest, 2026-11-06). Ambush holds beside a door do not count.
        /// </summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator ABreakerOnPatrolDoesNotStallInADoorway()
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            yield return LoadFloor(1, 9UL);
            GrayboxBootstrap.ArchetypesEnabled = false;
            yield return null;
            OniController breaker = null;
            foreach (OniController each in Resources.FindObjectsOfTypeAll<OniController>())
            {
                if (each.gameObject.scene.IsValid() && each.Archetype == OniArchetype.Breaker)
                {
                    breaker = each;
                }
            }

            breaker.gameObject.SetActive(true);
            ScriptedPlayerInput scripted = new ScriptedPlayerInput();
            game.Players[0].Controller.InputSource = scripted;
            game.Players[0].Observer.Cycle();
            Assert.IsTrue(game.Players[0].Observing, "setup: the onis ignore the player");
            Time.timeScale = 3f;
            float end = Time.time + 150f;
            Door current = null;
            float entered = 0f;
            bool held = false;
            int startSide = 0;
            int crossings = 0;
            float worst = 0f;
            while (Time.time < end)
            {
                yield return null;
                Door near = null;
                float nearest = 2.6f;
                foreach (Door door in map.Doors)
                {
                    Vector3 r = breaker.PhysicalPosition - door.Midpoint;
                    r.y = 0f;
                    if (door.Kind == DoorKind.StandardSwing && r.magnitude < nearest)
                    {
                        nearest = r.magnitude;
                        near = door;
                    }
                }

                if (current == null && near != null)
                {
                    current = near;
                    entered = Time.time;
                    held = false;
                    startSide = System.Math.Sign(Vector3.Dot(breaker.PhysicalPosition - near.Midpoint, near.Normal));
                }

                if (current != null)
                {
                    held |= breaker.State == OniState.Ambush;
                    Vector3 r = breaker.PhysicalPosition - current.Midpoint;
                    r.y = 0f;
                    if (r.magnitude > 2.6f)
                    {
                        int side = System.Math.Sign(Vector3.Dot(r, current.Normal));
                        if (side != startSide && side != 0 && !held)
                        {
                            crossings++;
                            worst = Mathf.Max(worst, Time.time - entered);
                        }

                        current = null;
                    }
                }
            }

            Time.timeScale = 1f;
            Debug.Log($"DOORCROSS {crossings} crossings, worst {worst:F1} s");
            Assert.Greater(crossings, 3, "it walked through doors");
            Assert.Less(worst, 5f, "no stall in a doorway");
        }
    }
}
