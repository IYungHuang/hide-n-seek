using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Spec 5.7 and 7: a body that leans on a movable prop pushes it with its share of the drive.</summary>
    public class PropPushPlayTests : PropArenaTests
    {
        private PhysicalProp prop;

        /// <summary>The prop's -Z face is where a body walking toward +Z meets it.</summary>
        private static Vector3 Behind(PhysicalProp target, float halfDepth, float radius, float x = 0f, float gap = 0.02f)
        {
            return target.transform.position + new Vector3(x, 0f, -(halfDepth + radius + gap));
        }

        private void Lean(PlayerRig who, ScriptedPlayerInput with, Vector3 at)
        {
            Teleport(who.Controller, new Vector3(at.x, 0.05f, at.z));
            who.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            with.Current.MoveY = 1f;
        }

        [UnityTest]
        public IEnumerator OnePlayerLeansOnTheArrayAndNothingMoves()
        {
            yield return PropArena();
            prop = SpawnProp(PropKind.GasCylinder, InSpawnRoom(3f, 0f));
            yield return Seconds(1f);
            Vector3 start = prop.transform.position;
            // The hands on the face (the bent arms reach BodySpec.ArmsFront ahead of the body's axis), as a leaning body stands.
            Lean(rig, input, Behind(prop, PropShapes.GasCylinderHalfZ, rig.Controller.Body.ArmsFront));
            yield return Seconds(3f);

            Assert.Less(Vector3.Distance(prop.transform.position, start), 0.05f);
            Assert.IsFalse(prop.IsToppled);
        }

        /// <summary>
        /// Two players lean on the array with their hands at the shoulder: 840 N at 1.4 m beats its weight over the edge
        /// (1176 against 863 N m), so it tips, but it has to go 24.8 degrees before it falls, and by about 13 degrees its near face
        /// overhangs the pushers' legs (the body is a 0.25 m column to the floor; a real knee, 0.1 m ahead, meets it before 24.8 too).
        /// Pushed at the shoulder alone it only rocks far over; a run at it knocks it down (PropContactPlayTests). With the old
        /// 0.71 m arms (0.2 m longer than the survivor's) it used to go over.
        /// </summary>
        [UnityTest]
        public IEnumerator TwoPlayersTipTheArrayUntilItsFaceMeetsTheirLegs()
        {
            yield return PropArena(2);
            PlayerRig mate = game.Players[1];
            ScriptedPlayerInput mateInput = new ScriptedPlayerInput();
            mate.Controller.InputSource = mateInput;
            prop = SpawnProp(PropKind.GasCylinder, InSpawnRoom(3f, 0f));
            yield return Seconds(1f);
            float reach = rig.Controller.Body.ArmsFront;
            Lean(rig, input, Behind(prop, PropShapes.GasCylinderHalfZ, reach, -0.36f));
            Lean(mate, mateInput, Behind(prop, PropShapes.GasCylinderHalfZ, reach, 0.36f));
            float tilt = 0f;
            float until = Time.time + 5f;
            while (Time.time < until)
            {
                yield return null;
                tilt = Mathf.Max(tilt, Vector3.Angle(prop.transform.up, Vector3.up));
            }

            Assert.Greater(tilt, 10f, "two pushes at the shoulder tip it well over");
        }

        [UnityTest]
        public IEnumerator APlayerPushesTheSmallCrateAlong()
        {
            yield return PropArena();
            prop = SpawnProp(PropKind.SmallCrate, InSpawnRoom(-2f, -2f));
            yield return Seconds(1f);
            Vector3 start = prop.transform.position;
            Vector3 playerStart = Behind(prop, PropShapes.SmallCrateHalfZ, rig.Controller.Body.ArmsFront);
            Lean(rig, input, playerStart);
            yield return Seconds(3f);
            float crateMoved = prop.transform.position.z - start.z;
            float playerMoved = rig.transform.position.z - playerStart.z;

            // The same walk with nothing in the way.
            prop.gameObject.SetActive(false);
            Teleport(rig.Controller, new Vector3(playerStart.x, 0.05f, playerStart.z));
            rig.Controller.TakeImpulse(-rig.Controller.PlanarVelocity * rig.Controller.Body.Mass, null);
            Physics.SyncTransforms();
            yield return Seconds(3f);
            float freeMoved = rig.transform.position.z - playerStart.z;

            Assert.Greater(crateMoved, 1.5f, "the crate went along");
            Assert.IsFalse(prop.IsToppled, "pushed at its middle it slides, it does not tip");
            Assert.Less(playerMoved, freeMoved - 0.1f, "pushing slowed the player down");
        }

        [UnityTest]
        public IEnumerator TheBreakerPushesTheArrayAside()
        {
            yield return PropArena(1, true);
            prop = SpawnProp(PropKind.GasCylinder, InSpawnRoom(3f, 0f));
            yield return Seconds(1f);
            oni.ApplyArchetype(OniArchetype.Breaker);
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            Vector3 start = prop.transform.position;
            // Far enough back that the arms (out as the array comes within their reach) are not already inside it.
            float runUp = oni.Body.TorsoHalfDepth + oni.Body.ArmReach * GrabGeometry.ReachBend + 0.4f - oni.Body.Radius;
            Vector3 at = Behind(prop, PropShapes.GasCylinderHalfZ, oni.Body.Radius, 0f, runUp);
            oni.transform.position = new Vector3(at.x, oni.transform.position.y, at.z);
            oni.transform.rotation = Quaternion.identity;
            Teleport(rig.Controller, InSpawnRoom(-3f, -3f) + Vector3.up * 0.05f);
            Physics.SyncTransforms();
            oni.ScriptedPress = Vector3.forward * 3f;
            yield return Seconds(4f);

            bool moved = Vector3.Distance(prop.transform.position, start) > 0.1f;
            Assert.IsTrue(moved || prop.IsToppled, "660 N at the Breaker's 1.9 m reach tips or moves the array");
        }
    }
}
