using System.Collections;
using System.Collections.Generic;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Diagnostic (by name): the Breaker's slow door passages on the user's map, with the leaves' angles and what each leaf touches.</summary>
    public class OniDoorPushDiagTests : GrabArenaTests
    {
        [TearDown]
        public void PushDiagTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.SeedOverride = null;
            Time.captureFramerate = 0;
        }

        private static readonly Collider[] hits = new Collider[32];

        private static string Touching(Door door, int index)
        {
            Collider leaf = door.LeafCollider(index);
            if (leaf == null) return "-";
            Bounds b = leaf.bounds;
            var names = new SortedSet<string>();
            int count = Physics.OverlapBoxNonAlloc(b.center, b.extents + Vector3.one * 0.05f, hits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = hits[i];
                if (c == leaf || c.transform.IsChildOf(door.transform)) continue;
                OniController o = c.GetComponentInParent<OniController>();
                PlayerController p = c.GetComponentInParent<PlayerController>();
                names.Add(o != null ? "oni:" + o.Archetype + "/" + c.name : p != null ? "player" : c.name);
            }

            return string.Join(",", names);
        }

        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator DiagSlowDoorPassages([Values(0, 0, 20)] int fps)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.SeedOverride = 639292250058305580UL;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            yield return Seconds(0.5f);
            rig.Observer.Cycle();
            OniController oni = null;
            foreach (OniController o in Object.FindObjectsOfType<OniController>())
            {
                o.HoldOff(6000f);
                if (o.Archetype == OniArchetype.Breaker) oni = o;
            }

            Time.captureFramerate = fps;
            var log = new StringBuilder($"DOORPUSH fps {fps} Breaker slow passages (speed < 0.4 m/s within 2.5 m of a door, after 1 s):");
            float slow = 0f, logged = -10f, end = Time.time + 300f;
            while (Time.time < end)
            {
                yield return new WaitForFixedUpdate();
                Door near = null;
                float nd = float.MaxValue;
                foreach (Door d in game.Map.Doors)
                {
                    float dd = Vector2.Distance(new Vector2(d.Midpoint.x, d.Midpoint.z), new Vector2(oni.PhysicalPosition.x, oni.PhysicalPosition.z));
                    if (dd < nd) { nd = dd; near = d; }
                }

                Vector3 v = oni.Rigid.linearVelocity; v.y = 0f;
                bool isSlow = nd < 2.5f && v.magnitude < 0.4f && !oni.IsHolding && !oni.IsScanning && near.Kind == DoorKind.StandardSwing;
                slow = isSlow ? slow + Time.fixedDeltaTime : 0f;
                if (slow > 1f && Time.time - logged > 1f)
                {
                    logged = Time.time;
                    Vector3 n = near.Normal; n.y = 0f; n.Normalize();
                    Vector3 rel = oni.PhysicalPosition - near.Midpoint; rel.y = 0f;
                    float a0 = near.LeafCollider(0) != null ? Mathf.DeltaAngle(0f, near.LeafCollider(0).attachedRigidbody.rotation.eulerAngles.y - near.transform.eulerAngles.y) : 0f;
                    float a1 = near.LeafCollider(1) != null ? Mathf.DeltaAngle(0f, near.LeafCollider(1).attachedRigidbody.rotation.eulerAngles.y - near.transform.eulerAngles.y) : 0f;
                    Vector3 local = oni.transform.InverseTransformDirection(v);
                    log.Append($"\n t {Time.time:F1} slow {slow:F1}s door {near.RoomA}-{near.RoomB} along {Vector3.Dot(rel, n):F2} side {Vector3.Dot(rel, Vector3.Cross(Vector3.up, n)):F2} " +
                               $"facing-vs-normal {Vector3.SignedAngle(n, oni.transform.forward, Vector3.up):F0} speed {v.magnitude:F2} local ({local.x:F2},{local.z:F2}) " +
                               $"leaves {a0:F0}/{a1:F0} pushing {oni.IsPushingDoor} state {oni.LastIntent.State} next {oni.LastIntent.NextRoom}" +
                               $"\n    leaf0 touches [{Touching(near, 0)}] leaf1 touches [{Touching(near, 1)}]");
                    foreach (OniController other in Object.FindObjectsOfType<OniController>())
                    {
                        if (other == oni) continue;
                        Vector3 r2 = other.PhysicalPosition - near.Midpoint; r2.y = 0f;
                        Vector3 p2 = (Vector3)typeof(OniController).GetField("pressing", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(other);
                        Vector3 v2 = other.Rigid.linearVelocity; v2.y = 0f;
                        log.Append($"\n    other {other.Archetype} along {Vector3.Dot(r2, n):F2} side {Vector3.Dot(r2, Vector3.Cross(Vector3.up, n)):F2} state {other.LastIntent.State} next {other.LastIntent.NextRoom} room {(other.CurrentRoom != null ? RoomMap.ToId(other.CurrentRoom).ToString() : "-")} " +
                                   $"press-along {Vector3.Dot(p2, n):F2} press {p2.magnitude:F2} speed {v2.magnitude:F2} holding {other.IsHolding} ambushSpot {other.IsAtAmbushSpot} pushingDoor {other.IsPushingDoor}");
                    }
                }
            }

            Time.captureFramerate = 0;
            Debug.Log(log.ToString());
        }
    }
}
