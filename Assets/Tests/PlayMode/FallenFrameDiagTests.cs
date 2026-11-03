using System.Collections;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Diagnostic (by name): a heavy oni pressed across a breached doorway and its fallen door frame from several angles.</summary>
    public class FallenFrameDiagTests : GrabArenaTests
    {
        [TearDown]
        public void FrameTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.SeedOverride = null;
        }

        [UnityTest, Explicit]
        public IEnumerator DiagCrossTheFallenFrame([Values(639292250058305580UL)] ulong seed)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.SeedOverride = seed;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            yield return Seconds(0.3f);
            rig.Observer.Cycle();
            OniController oni = null;
            foreach (OniController o in Object.FindObjectsOfType<OniController>())
            {
                o.HoldOff(600f);
                if (o.Archetype == OniArchetype.Breaker) oni = o;
            }

            GameObject frame = GameObject.Find("FallenDoorFrame");
            GameObject breach = GameObject.Find("BreachedWallOpening");
            Assert.IsNotNull(frame, "setup: this seed has a breached doorway");
            Bounds fb = new Bounds(frame.transform.position, Vector3.zero);
            foreach (Collider c in frame.GetComponentsInChildren<Collider>()) fb.Encapsulate(c.bounds);
            var log = new StringBuilder($"FRAMEDIAG frame bounds {fb.min} .. {fb.max}; breach at {breach.transform.position} normal {breach.transform.forward}");
            foreach (Collider c in breach.GetComponentsInChildren<Collider>()) log.Append($"\n  breach collider {c.name} {c.bounds.min} .. {c.bounds.max}");
            Vector3 n = breach.transform.forward; n.y = 0f; n.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, n);
            Vector3 mid = breach.transform.position; mid.y = 0f;
            foreach (float h in new[] { 0.1f, 0.3f, 0.5f, 0.8f, 1.2f, 1.6f, 2.0f, 2.3f, 2.6f })
            {
                foreach (float d in new[] { -0.15f, 0f, 0.15f })
                {
                    Vector3 o = mid + Vector3.up * h + n * d;
                    float l = Physics.Raycast(o, -side, out RaycastHit hl, 3f, ~0, QueryTriggerInteraction.Ignore) ? hl.distance : 9f;
                    float r = Physics.Raycast(o, side, out RaycastHit hr, 3f, ~0, QueryTriggerInteraction.Ignore) ? hr.distance : 9f;
                    log.Append($"\n  clear at h {h:F1} depth {d:F2}: left {l:F2} ({(l < 9f ? hl.collider.name : "-")}) right {r:F2} ({(r < 9f ? hr.collider.name : "-")})");
                }
            }
            foreach (float sign in new[] { 1f, -1f })
            {
                foreach (float lateral in new[] { -1.5f, -0.5f, 0.5f, 1.5f })
                {
                    foreach (float angle in new[] { 0f, 30f })
                    {
                        Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * (n * sign);
                        Vector3 start = mid - n * sign * 4.5f + side * lateral;
                        oni.ScriptedPress = Vector3.zero;
                        oni.transform.rotation = Quaternion.LookRotation(dir);
                        oni.MoveTo(start + Vector3.up * (oni.CurrentHeight * 0.5f + 0.05f));
                        oni.Rigid.linearVelocity = Vector3.zero;
                        Physics.SyncTransforms();
                        yield return Seconds(0.3f);
                        oni.ScriptedPress = dir * oni.PatrolSpeed;
                        float t0 = Time.time, crossedAt = -1f, peakY = 0f;
                        while (Time.time - t0 < 6f)
                        {
                            yield return new WaitForFixedUpdate();
                            peakY = Mathf.Max(peakY, oni.PhysicalPosition.y - (oni.CurrentHeight * 0.5f));
                            if (crossedAt < 0f && Vector3.Dot(oni.PhysicalPosition - mid, n * sign) > 2.5f) crossedAt = Time.time - t0;
                        }

                        log.Append($"\n  side {sign} lateral {lateral} angle {angle}: crossed {(crossedAt >= 0 ? crossedAt.ToString("F1") + " s" : "NO")} end {oni.PhysicalPosition} feet peak {peakY:F2}");
                    }
                }
            }

            oni.ScriptedPress = null;
            Debug.Log(log.ToString());
        }
    }
}
