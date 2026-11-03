using System.Collections;
using System.Collections.Generic;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Diagnostic (by name): the door (1,1)-(2,1) of the user's map, where the Breaker kept stalling: what stands around it, and a straight push through.</summary>
    public class OneDoorDiagTests : GrabArenaTests
    {
        [TearDown]
        public void OneDoorTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.SeedOverride = null;
        }

        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator DiagTheDoor()
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.SeedOverride = 639292250058305580UL;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            yield return Seconds(0.3f);
            rig.Observer.Cycle();
            OniController oni = null;
            foreach (OniController o in Object.FindObjectsOfType<OniController>())
            {
                o.HoldOff(6000f);
                if (o.Archetype == OniArchetype.Breaker) oni = o;
                else o.gameObject.SetActive(false);
            }

            Door door = game.Map.GetDoorBetween(new RoomId(1, 1), new RoomId(2, 1));
            Room a = game.Map.Get(new RoomId(1, 1)), b = game.Map.Get(new RoomId(2, 1));
            Vector3 mid = door.Midpoint; mid.y = 0f;
            Vector3 axis = (b.Center - a.Center); axis.y = 0f; axis.Normalize();
            Vector3 across = Vector3.Cross(Vector3.up, axis);
            var log = new StringBuilder($"ONEDOOR door {door.Kind} mid {mid} axis (1,1)->(2,1) {axis}; leaf length {door.LeafLength:F2}");
            var seen = new HashSet<Collider>();
            foreach (Collider c in Physics.OverlapSphere(mid, 3.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.name == "FloorCollider" || c.transform.IsChildOf(door.transform) || !seen.Add(c)) continue;
                Vector3 rel = c.bounds.center - mid; rel.y = 0f;
                log.Append($"\n  {c.name} ({c.GetType().Name}) along {Vector3.Dot(rel, axis):F2} side {Vector3.Dot(rel, across):F2} size {c.bounds.size} y {c.bounds.min.y:F2}..{c.bounds.max.y:F2}");
            }

            log.Append($"\n  fits (1,1)->(2,1) {oni.BodyFitsDoor(new RoomId(1, 1), new RoomId(2, 1))} (2,1)->(1,1) {oni.BodyFitsDoor(new RoomId(2, 1), new RoomId(1, 1))}");
            foreach (float sign in new[] { 1f, -1f })
            {
                Vector3 dir = axis * sign;
                Vector3 start = mid - dir * 2.2f;
                oni.ScriptedPress = Vector3.zero;
                oni.transform.rotation = Quaternion.LookRotation(dir);
                oni.MoveTo(start + Vector3.up * (oni.CurrentHeight * 0.5f + 0.05f));
                oni.Rigid.linearVelocity = Vector3.zero;
                Physics.SyncTransforms();
                yield return Seconds(0.3f);
                oni.ScriptedPress = dir * oni.PatrolSpeed;
                float t0 = Time.time, next = 0f;
                log.Append($"\n push {(sign > 0 ? "(1,1)->(2,1)" : "(2,1)->(1,1)")}:");
                while (Time.time - t0 < 6f)
                {
                    yield return new WaitForFixedUpdate();
                    if (Time.time - t0 < next) continue;
                    next += 0.5f;
                    Vector3 rel = oni.PhysicalPosition - mid; rel.y = 0f;
                    float a0 = Mathf.DeltaAngle(0f, door.LeafCollider(0).attachedRigidbody.rotation.eulerAngles.y - door.transform.eulerAngles.y);
                    float a1 = Mathf.DeltaAngle(0f, door.LeafCollider(1).attachedRigidbody.rotation.eulerAngles.y - door.transform.eulerAngles.y);
                    Vector3 v = oni.Rigid.linearVelocity; v.y = 0f;
                    log.Append($" [{Time.time - t0:F1}s along {Vector3.Dot(rel, dir):F2} side {Vector3.Dot(rel, across):F2} v {v.magnitude:F2} leaves {a0:F0}/{a1:F0}]");
                }
            }

            oni.ScriptedPress = null;
            Debug.Log(log.ToString());
        }
    }
}
