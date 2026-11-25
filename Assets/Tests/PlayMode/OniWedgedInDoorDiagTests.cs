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
    /// Diagnostic (by name): a Breaker chasing a player through a swing door stood in the doorway for about 140 s, pressing on and getting
    /// nowhere (OniDoorStuckDiagTests, seed 639298394083414540, 2026-11-22). This replays that floor and, while a Breaker is still in a
    /// doorway, logs each leaf, every contact the body has with the door and what the oni wants.
    /// </summary>
    public class OniWedgedInDoorDiagTests : GrabArenaTests
    {
        private sealed class DoorContacts : MonoBehaviour
        {
            public readonly Dictionary<string, (Vector3 Normal, Vector3 Impulse, int Count)> Seen = new Dictionary<string, (Vector3, Vector3, int)>();

            private void OnCollisionStay(Collision collision) => Note(collision);

            private void OnCollisionEnter(Collision collision) => Note(collision);

            private void Note(Collision collision)
            {
                string other = collision.collider.name;
                if (!other.StartsWith("Leaf") && !other.StartsWith("DoorPost") && !other.StartsWith("Wall") && !other.StartsWith("Prop"))
                {
                    return;
                }

                for (int i = 0; i < collision.contactCount; i++)
                {
                    ContactPoint c = collision.GetContact(i);
                    string key = c.thisCollider.name + ">" + other;
                    Seen.TryGetValue(key, out var was);
                    Seen[key] = (was.Normal + c.normal, was.Impulse + c.impulse, was.Count + 1);
                }
            }
        }

        [TearDown]
        public void WedgeTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.StartFloor = 1;
            Time.timeScale = 1f;
        }

        [UnityTest, Explicit]
        public IEnumerator DiagBreakerWedgedInADoorway([Values(14UL, 16UL)] ulong seed)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.SeedOverride = seed;
            GrayboxBootstrap.StartFloor = 3;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            game.Run.MarkGrabbed();
            rig.Pressure.SetSafeSeconds(100000f);
            rig.Controller.Frozen = true;
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            var contacts = new Dictionary<OniController, DoorContacts>();
            foreach (OniController o in onis)
            {
                o.HoldOff(6000f);
                contacts[o] = o.gameObject.AddComponent<DoorContacts>();
            }

            Time.timeScale = 3f;
            var markPos = new Dictionary<OniController, Vector3>();
            var markAt = new Dictionary<OniController, float>();
            var moved = new Dictionary<OniController, float>();
            var loggedAt = new Dictionary<OniController, float>();
            var intentFlips = new Dictionary<OniController, int>();
            var lastNext = new Dictionary<OniController, RoomId>();
            foreach (OniController o in onis)
            {
                markPos[o] = o.PhysicalPosition;
                markAt[o] = Time.time;
                moved[o] = 99f;
                loggedAt[o] = -99f;
                intentFlips[o] = 0;
                lastNext[o] = o.LastIntent.NextRoom;
            }

            var log = new StringBuilder($"WEDGE seed {seed}:");
            bool traced = false;
            int lines = 0;
            float end = Time.time + 300f;
            while (Time.time < end && lines < 400)
            {
                yield return new WaitForFixedUpdate();
                foreach (OniController o in onis)
                {
                    if (!o.isActiveAndEnabled || o.Archetype != OniArchetype.Breaker)
                    {
                        contacts[o].Seen.Clear();
                        continue;
                    }

                    if (!o.LastIntent.NextRoom.Equals(lastNext[o]))
                    {
                        intentFlips[o]++;
                        lastNext[o] = o.LastIntent.NextRoom;
                    }

                    if (Time.time >= markAt[o] + 3f)
                    {
                        moved[o] = Vector3.Distance(Flat(o.PhysicalPosition), Flat(markPos[o]));
                        markPos[o] = o.PhysicalPosition;
                        markAt[o] = Time.time;
                    }

                    Door near = null;
                    float best = float.MaxValue;
                    foreach (Door d in game.Map.Doors)
                    {
                        float dd = Vector3.Distance(Flat(d.Midpoint), Flat(o.PhysicalPosition));
                        if (dd < best) { best = dd; near = d; }
                    }

                    bool apart = game.Reconfig != null && game.Reconfig.IsApart;
                    bool inDoorway = !apart && near != null && o.LastIntent.State == OniState.Chase;
                    if (!inDoorway || moved[o] > 0.4f || Time.time < loggedAt[o] + 1.5f)
                    {
                        if (Time.time >= loggedAt[o] + 1.5f)
                        {
                            contacts[o].Seen.Clear();
                        }

                        continue;
                    }

                    loggedAt[o] = Time.time;
                    lines++;
                    if (!traced)
                    {
                        traced = true;
                        yield return Trace(o, near, log);
                    }
                    Vector3 n = near.Normal; n.y = 0f; n.Normalize();
                    Vector3 rel = o.PhysicalPosition - near.Midpoint; rel.y = 0f;
                    float along = Vector3.Dot(rel, n);
                    float aside = Vector3.Dot(rel, near.Direction);
                    float facing = Vector3.SignedAngle(n, o.transform.forward, Vector3.up);
                    Vector3 v = o.Rigid.linearVelocity;
                    var sb = new StringBuilder();
                    foreach (var kv in contacts[o].Seen)
                    {
                        Vector3 nm = kv.Value.Normal / Mathf.Max(1, kv.Value.Count);
                        sb.Append($" [{kv.Key} x{kv.Value.Count} n(along {Vector3.Dot(nm, n):F2} aside {Vector3.Dot(nm, near.Direction):F2}) J {kv.Value.Impulse.magnitude:F1}]");
                    }

                    contacts[o].Seen.Clear();
                    Rigidbody l0 = near.LeafCollider(0) != null ? near.LeafCollider(0).attachedRigidbody : null;
                    Rigidbody l1 = near.LeafCollider(1) != null ? near.LeafCollider(1).attachedRigidbody : null;
                    log.Append($"\n t {Time.time:F1} {o.name} door {near.name} A {near.RoomA} B {near.RoomB} along {along:F2} aside {aside:F2} facing {facing:F0} | leaves {near.LeafAngle(0):F0}/{near.LeafAngle(1):F0} w {(l0 != null ? l0.angularVelocity.y : 0f):F2}/{(l1 != null ? l1.angularVelocity.y : 0f):F2}" +
                               $" | state {o.LastIntent.State} next {o.LastIntent.NextRoom} direct {o.LastIntent.PursueDirect} room {RoomMap.ToId(o.CurrentRoom)} flips {intentFlips[o]}" +
                               $" | pressing along {Vector3.Dot(Pressing(o), n):F2} aside {Vector3.Dot(Pressing(o), near.Direction):F2} v along {Vector3.Dot(v, n):F2} aside {Vector3.Dot(v, near.Direction):F2} hands {(o.Hands != null && o.Hands.IsOut)} pushDoor {o.IsPushingDoor}" +
                               $"\n    contacts{sb}");
                }
            }

            Debug.Log(log.ToString());
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static object Field(OniController o, string name) =>
            typeof(OniController).GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(o);

        /// <summary>Six seconds of every physics step of one oni stuck in a doorway: what it sees and wants, and where it presses.</summary>
        private IEnumerator Trace(OniController o, Door near, StringBuilder log)
        {
            Vector3 n = near.Normal; n.y = 0f; n.Normalize();
            log.Append($"\n  TRACE {o.name} at {near.name} (along = +Normal, A {near.RoomA} -> B {near.RoomB}); ambush room {o.LastIntent.AmbushRoom} watch {o.LastIntent.AmbushWatch}");
            string last = null;
            float begun = Time.time;
            while (Time.time - begun < 10f)
            {
                yield return new WaitForFixedUpdate();
                Vector3 rel = o.PhysicalPosition - near.Midpoint; rel.y = 0f;
                Vector3 p = Pressing(o);
                string state = $"{o.LastIntent.State} next {o.LastIntent.NextRoom} direct {o.LastIntent.PursueDirect} sees {Field(o, "canSeePlayer")} transit {Field(o, "inDoorwayTransit")} unstick {((float)Field(o, "unstickTimer") > 0f)}";
                Vector3 pl = GrayboxGame.Instance.Players[0].Controller.PhysicalPosition;
                Vector3 toP = pl - o.PhysicalPosition; toP.y = 0f;
                state += $" playerRoom {RoomMap.ToId(GrayboxGame.Instance.Map.Nearest(pl))} oniRoom {RoomMap.ToId(o.CurrentRoom)}";
                string line = $"   {Time.time - begun:F2} {state} | toPlayer {toP.magnitude:F1} m at {Vector3.SignedAngle(n, toP, Vector3.up):F0} wp {Field(o, "waypoint")} steer {Field(o, "steerPoint")} | along {Vector3.Dot(rel, n):F2} aside {Vector3.Dot(rel, near.Direction):F2} facing {Vector3.SignedAngle(n, o.transform.forward, Vector3.up):F0} press {Vector3.Dot(p, n):F1}/{Vector3.Dot(p, near.Direction):F1} v {Vector3.Dot(o.Rigid.linearVelocity, n):F2}/{Vector3.Dot(o.Rigid.linearVelocity, near.Direction):F2} leaves {near.LeafAngle(0):F0}/{near.LeafAngle(1):F0}";
                if (state != last || Mathf.Repeat(Time.time - begun, 0.25f) < Time.fixedDeltaTime)
                {
                    log.Append("\n" + line);
                    last = state;
                }
            }
        }

        private static Vector3 Pressing(OniController o) =>
            (Vector3)typeof(OniController).GetField("pressing", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(o);
    }
}
