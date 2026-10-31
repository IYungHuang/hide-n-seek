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
            Lean(rig, input, Behind(prop, PropShapes.GasCylinderHalfZ, rig.Controller.Body.Radius));
            yield return Seconds(3f);

            Assert.Less(Vector3.Distance(prop.transform.position, start), 0.05f);
            Assert.IsFalse(prop.IsToppled);
        }

        [UnityTest]
        public IEnumerator TwoPlayersPushTheArrayOver()
        {
            yield return PropArena(2);
            PlayerRig mate = game.Players[1];
            ScriptedPlayerInput mateInput = new ScriptedPlayerInput();
            mate.Controller.InputSource = mateInput;
            prop = SpawnProp(PropKind.GasCylinder, InSpawnRoom(3f, 0f));
            yield return Seconds(1f);
            float radius = rig.Controller.Body.Radius;
            Lean(rig, input, Behind(prop, PropShapes.GasCylinderHalfZ, radius, -0.36f));
            Lean(mate, mateInput, Behind(prop, PropShapes.GasCylinderHalfZ, radius, 0.36f));
            yield return Seconds(5f);

            Assert.IsTrue(prop.IsToppled, "840 N at shoulder height beats the array's weight over its edge");
        }

        [UnityTest]
        public IEnumerator APlayerPushesTheSmallCrateAlong()
        {
            yield return PropArena();
            prop = SpawnProp(PropKind.SmallCrate, InSpawnRoom(-2f, -2f));
            yield return Seconds(1f);
            Vector3 start = prop.transform.position;
            Vector3 playerStart = Behind(prop, PropShapes.SmallCrateHalfZ, rig.Controller.Body.Radius);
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
            Vector3 at = Behind(prop, PropShapes.GasCylinderHalfZ, oni.Body.Radius);
            oni.transform.position = new Vector3(at.x, oni.transform.position.y, at.z);
            oni.transform.rotation = Quaternion.identity;
            Teleport(rig.Controller, InSpawnRoom(-3f, -3f) + Vector3.up * 0.05f);
            Physics.SyncTransforms();
            oni.ScriptedPress = Vector3.forward * 3f;
            // The oni's own sideways drift off the rocking array is not what is measured: keep it on the array's centre line.
            float lineX = start.x;
            float until = Time.time + 3f;
            while (Time.time < until)
            {
                Vector3 p = oni.transform.position;
                oni.transform.position = new Vector3(lineX, p.y, p.z);
                yield return null;
            }

            bool moved = Vector3.Distance(prop.transform.position, start) > 0.1f;
            Assert.IsTrue(moved || prop.IsToppled, "660 N at the Breaker's 1.9 m reach tips or moves the array");
        }
    }
}
