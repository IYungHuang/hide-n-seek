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
        private static object F(OniController o, string field) =>
            typeof(OniController).GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(o);

        [TearDown]
        public void DiagTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.SeedOverride = null;
            Time.timeScale = 1f;
        }

        [UnityTest, Explicit]
        public IEnumerator DiagStuckAtDoors([Values(5UL, 11UL, 13UL, 14UL)] ulong seed)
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
            rig.Controller.MoveTo(rig.Controller.transform.position + Vector3.up * 30f);
            rig.Controller.Rigid.isKinematic = true;
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            var still = new float[onis.Length];
            var logged = new float[onis.Length];
            foreach (OniController o in onis) o.HoldOff(6000f);
            Time.timeScale = 3f;
            float end = Time.time + 300f;
            var log = new StringBuilder($"DOORSTUCK seed {seed}:");
            int episodes = 0;
            while (Time.time < end)
            {
                yield return null;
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

                    bool isStill = speed < 0.25f && nd < 3f && !o.IsHolding && !o.IsScanning;
                    if (!isStill && still[i] > 3f)
                    {
                        log.Append($"\n   ...{o.Archetype} was still {still[i]:F1}s" +
                                   $"\n    pos {o.PhysicalPosition} steer {F(o, "steerPoint")} pressing {F(o, "pressing")} transit {F(o, "inDoorwayTransit")} unstick {F(o, "unstickTimer")} stuck {F(o, "stuckSeconds")} waypoint {F(o, "waypoint")}" +
                                   $"\n    others {string.Join(" ", System.Array.ConvertAll(onis, x => x.Archetype + "@" + x.PhysicalPosition))} doorMid {near.Midpoint} normal {near.Normal}");
                    }

                    still[i] = isStill ? still[i] + Time.deltaTime : 0f;
                    if (still[i] > 1.5f && Time.time - logged[i] > 3f)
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
                        log.Append($"\n t {Time.time:F0} {o.Archetype} door {near.Kind} along {along:F2} side {side:F2} facing-vs-axis {facing:F0} speed {speed:F2} state {o.LastIntent.State} next {o.LastIntent.NextRoom} room {RoomMap.ToId(o.CurrentRoom)} A {near.RoomA} B {near.RoomB} model {near.Angle:F0} leaves {leaves} closed {near.IsClosed} canPass {near.CanOniPass()} pushing {o.IsPushingDoor} hands {(o.Hands != null && o.Hands.IsOut)} still {still[i]:F1}s" +
                                   $"\n    pos {o.PhysicalPosition} steer {F(o, "steerPoint")} pressing {F(o, "pressing")} transit {F(o, "inDoorwayTransit")} unstick {F(o, "unstickTimer")} stuck {F(o, "stuckSeconds")} waypoint {F(o, "waypoint")}" +
                                   $"\n    others {string.Join(" ", System.Array.ConvertAll(onis, x => x.Archetype + "@" + x.PhysicalPosition))} doorMid {near.Midpoint} normal {near.Normal}");
                    }
                }
            }

            log.Append($"\n episodes {episodes}");
            Debug.Log(log.ToString());
        }
    }
}
