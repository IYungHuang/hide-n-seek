using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// A Breaker in the middle of a doorway whose two leaves stand open opposite ways, one toward each room (the diag of 2026-11-22: a chasing
    /// Breaker stood 140 s at a door with its leaves at -37/+49 degrees, pressing on with no speed either way).
    /// </summary>
    public class OniSplitLeavesPlayTests : PushDoorArenaTests
    {
        /// <summary>An endurance held at one effort (a spent oni chases at its walk and drives with half its force).</summary>
        private sealed class FixedEffort : IEndurance
        {
            public FixedEffort(float effort) => Effort = effort;

            public float Effort { get; }
            public bool IsSpent => Effort < 0.5f;
            public float Ratio => Effort;

            public void Tick(float deltaTime, Exertion exertion)
            {
            }

            public void Reset()
            {
            }
        }

        [UnityTest]
        public IEnumerator ABreakerPressingAlongTheAxisGetsOutOfSplitLeaves([Values(1f, -1f)] float way, [Values(0.37f, 0f)] float startAlong, [Values(1f, 0f)] float effort)
        {
            yield return DoorArena(OniArchetype.Breaker);
            oni.Endurance = new FixedEffort(effort);
            Vector3 start = door.Midpoint + toward * startAlong;
            oni.MoveTo(new Vector3(start.x, oni.CurrentHeight * 0.5f + 0.02f, start.z));
            oni.ScriptedFacing = toward * way;
            oni.transform.rotation = Quaternion.LookRotation(toward * way);
            door.PlaceLeaf(0, -40f);
            door.PlaceLeaf(1, 40f);
            Physics.SyncTransforms();
            oni.ScriptedPress = toward * (way * 2.15f);
            float begun = Time.time;
            while (Time.time - begun < 6f && Mathf.Abs(Along(oni.PhysicalPosition)) < 1.8f)
            {
                yield return new WaitForFixedUpdate();
            }

            float along = Along(oni.PhysicalPosition);
            Debug.Log($"SPLITLEAVES effort {effort} way {way} from {startAlong} along {along:F2} after {Time.time - begun:F1} s leaves {door.LeafAngle(0):F0}/{door.LeafAngle(1):F0}");
            Assert.GreaterOrEqual(along * way, 1.8f, "through the doorway within 6 s");
        }

        /// <summary>
        /// Diagnostic (by name): the oni's own chase, not a scripted press. A Breaker stands in the middle of the doorway between split
        /// leaves, facing on through it; the player stands still in the room behind it, off to one side, where it can see them. Logs where it
        /// presses and what it wants every quarter second until it touches the player, or 12 s.
        /// </summary>
        [UnityTest, Explicit]
        public IEnumerator DiagABreakerTurningBackInSplitLeaves([Values(0.37f, -0.3f)] float startAlong, [Values(0f, 60f, 120f)] float playerAngle)
        {
            yield return DoorArena(OniArchetype.Breaker);
            oni.TurnSharpness = 12f;
            oni.ScriptedPress = null;
            oni.ScriptedFacing = null;
            Vector3 start = door.Midpoint + toward * startAlong;
            oni.MoveTo(new Vector3(start.x, oni.CurrentHeight * 0.5f + 0.02f, start.z));
            oni.transform.rotation = Quaternion.LookRotation(toward);
            door.PlaceLeaf(0, -40f);
            door.PlaceLeaf(1, 40f);
            // The player behind the oni (on the side it came from), 5 m from the door, turned off the axis by playerAngle.
            Vector3 back = Quaternion.AngleAxis(playerAngle, Vector3.up) * -toward;
            Vector3 at = door.Midpoint + back * 5f;
            Teleport(rig.Controller, new Vector3(at.x, 0.05f, at.z));
            rig.Controller.Frozen = true;
            rig.Pressure.SetSafeSeconds(100000f);
            Physics.SyncTransforms();
            float begun = Time.time;
            var log = new System.Text.StringBuilder($"SPLITCHASE from {startAlong} player at {playerAngle} deg behind:");
            float next = 0f;
            while (Time.time - begun < 12f)
            {
                yield return new WaitForFixedUpdate();
                Vector3 toP = rig.Controller.PhysicalPosition - oni.PhysicalPosition;
                toP.y = 0f;
                if (Time.time - begun >= next)
                {
                    next += 0.25f;
                    Vector3 v = oni.Rigid.linearVelocity;
                    log.Append($"\n {Time.time - begun:F2} {oni.LastIntent.State} next {oni.LastIntent.NextRoom} direct {oni.LastIntent.PursueDirect} along {Along(oni.PhysicalPosition):F2} facing {Vector3.SignedAngle(toward, oni.transform.forward, Vector3.up):F0} sight {Vector3.SignedAngle(toward, oni.SightDirection, Vector3.up):F0} v {Vector3.Dot(v, toward):F2}/{Vector3.Dot(v, door.Direction):F2} leaves {door.LeafAngle(0):F0}/{door.LeafAngle(1):F0} toPlayer {toP.magnitude:F1}");
                }

                if (toP.magnitude < 1.6f)
                {
                    break;
                }
            }

            Debug.Log(log + $"\n reached {(rig.Controller.PhysicalPosition - oni.PhysicalPosition).magnitude:F1} m after {Time.time - begun:F1} s");
        }
    }
}
