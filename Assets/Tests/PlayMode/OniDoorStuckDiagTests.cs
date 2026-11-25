using System.Collections;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Diagnostic (by name): long patrols of the game as built (props and archetypes on), logging every time an oni stands at a door it wants to go through.</summary>
    public class OniDoorStuckDiagTests : GrabArenaTests
    {
        /// <summary>Log stills anywhere, not only at doors.</summary>
        public static bool AnyWhere = true;

        private static string Near(OniController o)
        {
            var names = new System.Collections.Generic.SortedSet<string>();
            foreach (Collider c in Physics.OverlapSphere(o.PhysicalPosition, 1.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(o.transform)) continue;
                OniController other = c.GetComponentInParent<OniController>();
                names.Add(other != null ? "oni:" + other.Archetype : c.name);
            }

            return string.Join(",", names);
        }

        private static string GridDump(OniController o, RoomMap map)
        {
            var grid = (RoomNavGrid)typeof(OniController).GetMethod("GridFor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(o, new object[] { o.CurrentRoom });
            o.LineUpPoint(map.Get(o.LastIntent.NextRoom), out Vector3 lu);
            Vector3 c = o.PhysicalPosition;
            var sb = new StringBuilder($"GRIDDUMP oni {c} lineup {lu} (o = oni, L = line-up, # blocked, . free, x = 0.25 m, rows +z down):\n");
            for (int zi = 24; zi >= -24; zi--)
            {
                for (int xi = -24; xi <= 24; xi++)
                {
                    float x = c.x + xi * 0.25f, z = c.z + zi * 0.25f;
                    char ch = grid == null ? '?' : grid.IsBlocked(x, z, true) ? '#' : '.';
                    if (Mathf.Abs(x - c.x) < 0.13f && Mathf.Abs(z - c.z) < 0.13f) ch = 'o';
                    else if (Mathf.Abs(x - lu.x) < 0.13f && Mathf.Abs(z - lu.z) < 0.13f) ch = 'L';
                    sb.Append(ch);
                }

                sb.Append('\n');
            }

            return sb.ToString();
        }

        private static string LineUp(OniController o, RoomMap map)
        {
            Room next = map.Get(o.LastIntent.NextRoom);
            Door d = map.GetDoorBetween(RoomMap.ToId(o.CurrentRoom), o.LastIntent.NextRoom);
            bool ok = o.LineUpPoint(next, out Vector3 p);
            Vector3 mid = (o.CurrentRoom.Center + next.Center) * 0.5f;
            return $"ok {ok} point {p} dist {Vector3.Distance(Flat(p), Flat(o.PhysicalPosition)):F2} door {(d != null ? d.Kind.ToString() + " pass " + d.CanOniPass() + " mid " + d.Midpoint : "none")} centersMid {mid}";
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static object F(OniController o, string field) =>
            typeof(OniController).GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(o);

        [TearDown]
        public void DiagTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.StartFloor = 1;
            Time.timeScale = 1f;
        }

        /// <summary>The same on a floor that moves (the user's recording, 2026-11-07: a heavy oni stood in a doorway on floor 3 for over 20 s).</summary>
        public static bool Observe = true;

        [UnityTest, Explicit]
        public IEnumerator DiagStuckWithThePlayerThere([Values(11UL, 12UL, 13UL, 14UL, 15UL, 16UL, 639298394083414540UL, 639305935692942430UL)] ulong seed)
        {
            GrayboxBootstrap.StartFloor = 3;
            Observe = false;
            yield return DiagStuckAtDoors(seed);
            Observe = true;
            GrayboxBootstrap.StartFloor = 1;
        }

        [UnityTest, Explicit]
        public IEnumerator DiagStuckOnFloorThree([Values(11UL, 12UL, 13UL, 14UL, 15UL, 16UL, 639298394083414540UL, 639305935692942430UL)] ulong seed)
        {
            GrayboxBootstrap.StartFloor = 3;
            yield return DiagStuckAtDoors(seed);
            GrayboxBootstrap.StartFloor = 1;
        }

        [UnityTest, Explicit]
        public IEnumerator DiagStuckAtDoors([Values(639292250058305580UL, 4UL, 9UL)] ulong seed)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.SeedOverride = seed;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            game.Run.MarkGrabbed();
            yield return Seconds(0.5f);
            // As the user watches: F3 observe, the onis ignore the player and patrol. Or the player stands there in play, as in a recording: seen, chased, never caught.
            if (Observe)
            {
                rig.Observer.Cycle();
                Assert.IsTrue(rig.Observing, "setup: observing");
            }
            else
            {
                rig.Pressure.SetSafeSeconds(100000f);
                rig.Controller.Frozen = true;
            }

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            var still = new float[onis.Length];
            var logged = new float[onis.Length];
            var mark = new float[onis.Length];
            var moved = new float[onis.Length];
            var markPos = new Vector3[onis.Length];
            for (int i = 0; i < onis.Length; i++) { moved[i] = 99f; markPos[i] = Flat(onis[i].PhysicalPosition); }
            foreach (OniController o in onis) o.HoldOff(6000f);
            Time.timeScale = 3f;
            float end = Time.time + 300f;
            var log = new StringBuilder($"DOORSTUCK seed {seed}:");
            int episodes = 0;
            bool dumped = false;
            while (Time.time < end)
            {
                yield return null;
                // A fall restarts the floor and builds new onis: these are gone, and so is the run being watched.
                if (System.Array.Exists(onis, x => x == null))
                {
                    log.Append($"\n floor rebuilt at t {Time.time:F0}, stopped");
                    break;
                }

                for (int i = 0; i < onis.Length; i++)
                {
                    OniController o = onis[i];
                    float speed = new Vector2(o.Rigid.linearVelocity.x, o.Rigid.linearVelocity.z).magnitude;
                    Door near = null;
                    float nd = float.MaxValue;
                    foreach (Door d in game.Map.Doors)
                    {
                        float dd = Vector2.Distance(new Vector2(d.Midpoint.x, d.Midpoint.z), new Vector2(o.PhysicalPosition.x, o.PhysicalPosition.z));
                        if (dd < nd) { nd = dd; near = d; }
                    }

                    // Not getting anywhere: under 0.6 m from where it was 3 s ago (a body wiggling in place is not still, but is stuck).
                    if (Time.time >= mark[i] + 3f)
                    {
                        moved[i] = Vector3.Distance(Flat(o.PhysicalPosition), markPos[i]);
                        mark[i] = Time.time;
                        markPos[i] = Flat(o.PhysicalPosition);
                    }

                    bool isStill = moved[i] < 0.6f && (nd < 3f || AnyWhere) && !o.IsHolding && !o.IsScanning;
                    if (!isStill && still[i] > 6f)
                    {
                        log.Append($"\n   ...{o.Archetype} was still {still[i]:F1}s" +
                                   $"\n    pos {o.PhysicalPosition} steer {F(o, "steerPoint")} pressing {F(o, "pressing")} transit {F(o, "inDoorwayTransit")} unstick {F(o, "unstickTimer")} stuck {F(o, "stuckSeconds")} waypoint {F(o, "waypoint")}" +
                                   $"\n    near {Near(o)} crouch {o.CurrentHeight:F2} lineup {LineUp(o, game.Map)}" +
                                   $"\n    others {string.Join(" ", System.Array.ConvertAll(onis, x => x.Archetype + "@" + x.PhysicalPosition))} doorMid {near.Midpoint} normal {near.Normal}");
                    }

                    still[i] = isStill ? still[i] + Time.deltaTime : 0f;
                    if (still[i] > 3f && Time.time - logged[i] > 3f)
                    {
                        logged[i] = Time.time;
                        episodes++;
                        Vector3 n = near.Normal; n.y = 0f; n.Normalize();
                        Vector3 rel = o.PhysicalPosition - near.Midpoint; rel.y = 0f;
                        float along = Vector3.Dot(rel, n);
                        float side = Vector3.Dot(rel, Vector3.Cross(Vector3.up, n));
                        float facing = Vector3.SignedAngle(Mathf.Sign(-along) * n, o.transform.forward, Vector3.up);
                        Collider l0 = near.LeafCollider(0), l1 = near.LeafCollider(1);
                        string leaves = l0 != null ? $"{Mathf.DeltaAngle(0f, l0.attachedRigidbody.rotation.eulerAngles.y - near.transform.eulerAngles.y):F0}/{(l1 != null ? Mathf.DeltaAngle(0f, l1.attachedRigidbody.rotation.eulerAngles.y - near.transform.eulerAngles.y) : 0f):F0}" : "none";
                        if (!dumped && o.Archetype == OniArchetype.Breaker && still[i] > 5f && ((Vector3)F(o, "pressing")).sqrMagnitude < 0.01f)
                        {
                            dumped = true;
                            Debug.Log(GridDump(o, game.Map));
                        }

                        log.Append($"\n t {Time.time:F0} {o.Archetype} door {near.Kind} along {along:F2} side {side:F2} facing-vs-axis {facing:F0} speed {speed:F2} state {o.LastIntent.State} next {o.LastIntent.NextRoom} room {RoomMap.ToId(o.CurrentRoom)} A {near.RoomA} B {near.RoomB} model {near.Angle:F0} leaves {leaves} closed {near.IsClosed} canPass {near.CanOniPass()} pushing {o.IsPushingDoor} hands {(o.Hands != null && o.Hands.IsOut)} still {still[i]:F1}s" +
                                   $"\n    pos {o.PhysicalPosition} steer {F(o, "steerPoint")} pressing {F(o, "pressing")} transit {F(o, "inDoorwayTransit")} unstick {F(o, "unstickTimer")} stuck {F(o, "stuckSeconds")} waypoint {F(o, "waypoint")}" +
                                   $"\n    near {Near(o)} crouch {o.CurrentHeight:F2} lineup {LineUp(o, game.Map)}" +
                                   $"\n    others {string.Join(" ", System.Array.ConvertAll(onis, x => x.Archetype + "@" + x.PhysicalPosition))} doorMid {near.Midpoint} normal {near.Normal}");
                    }
                }
            }

            log.Append($"\n episodes {episodes}");
            Debug.Log(log.ToString());
        }
    }
}
