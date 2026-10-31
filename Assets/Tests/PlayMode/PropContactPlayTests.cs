using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Spec section 7: what a character does to the 200 kg gas cylinder array, and what it does back.</summary>
    public class PropContactPlayTests : PropArenaTests
    {
        private struct Contact
        {
            public IPhysicalBody Body;
            public float Impulse;
            public float SpeedAfter;
            public Vector3 Point;
        }

        private readonly System.Collections.Generic.List<Contact> contacts = new System.Collections.Generic.List<Contact>();

        private void Listen()
        {
            contacts.Clear();
            Object.FindObjectOfType<CharacterContacts>().PropContacted += (body, prop, j, point) =>
                contacts.Add(new Contact { Body = body, Impulse = j, SpeedAfter = body.PlanarVelocity.magnitude, Point = point });
        }

        private static void Stand0(OniController who)
        {
            who.PatrolSpeed = 0f;
            who.InvestigateSpeed = 0f;
            who.ChaseSpeed = 0f;
            who.HoldOff(60f);
        }

        /// <summary>The array stands in the open, its 0.88 m depth along Z, so a body coming from -Z hits it along the depth.</summary>
        private IEnumerator Array(System.Action<PhysicalProp> got)
        {
            PhysicalProp prop = SpawnProp(PropKind.GasCylinder, InSpawnRoom(3f, 0f));
            yield return Seconds(1f);
            got(prop);
        }

        /// <summary>Where a body of <paramref name="radius"/> stands just touching the array's -Z face.</summary>
        private static Vector3 Behind(PhysicalProp prop, float radius, float gap = 0.1f)
        {
            return prop.transform.position + new Vector3(0f, 0f, -(PropShapes.GasCylinderHalfZ + radius + gap));
        }

        private PhysicalProp prop;

        private IEnumerator PlayerHits(float speed, bool walk, bool sprint)
        {
            yield return PropArena();
            yield return Array(p => prop = p);
            Listen();
            Vector3 at = Behind(prop, rig.Controller.Body.Radius);
            Teleport(rig.Controller, new Vector3(at.x, 0.05f, at.z));
            rig.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            input.Current.MoveY = 1f;
            input.Current.Walk = walk;
            input.Current.Sprint = sprint;
            rig.Controller.TakeImpulse(Vector3.forward * (rig.Controller.Body.Mass * speed), null);
        }

        [UnityTest]
        public IEnumerator PlayerWalkingIntoTheCylindersOnlyRocksThem()
        {
            yield return PlayerHits(2.8f, true, false);
            Vector3 start = prop.transform.position;
            yield return Seconds(2f);
            Assert.Greater(contacts.Count, 0, "the player reached the array");
            Assert.IsFalse(prop.IsToppled, "a walk only rocks it");
            Assert.Less(Vector3.Distance(prop.transform.position, start), 0.1f, "and does not shove it");
            Assert.Less(contacts[0].SpeedAfter, 2.8f, "the player was slowed");
        }

        [UnityTest]
        public IEnumerator PlayerRunningIntoTheCylindersKnocksThemOver()
        {
            yield return PlayerHits(4.6f, false, false);
            Vector3 start = prop.transform.position;
            yield return Seconds(2f);
            Assert.Greater(contacts.Count, 0);
            Assert.IsTrue(prop.IsToppled, "a run tips the array");
            Assert.Less(contacts[0].SpeedAfter, 4.6f);
        }

        [UnityTest]
        public IEnumerator PlayerSprintingIntoTheCylindersKnocksThemOver()
        {
            yield return PlayerHits(7.2f, false, true);
            Vector3 start = prop.transform.position;
            yield return Seconds(2f);
            Assert.IsTrue(prop.IsToppled);
            Assert.Less(contacts[0].SpeedAfter, 7.2f);
        }

        private IEnumerator OniHits(OniArchetype archetype, float speed)
        {
            yield return PropArena(1, true);
            yield return Array(p => prop = p);
            Listen();
            oni.ApplyArchetype(archetype);
            Stand0(oni);
            Vector3 at = Behind(prop, oni.Body.Radius);
            oni.transform.position = new Vector3(at.x, oni.transform.position.y, at.z);
            oni.transform.rotation = Quaternion.identity;
            Teleport(rig.Controller, InSpawnRoom(-3f, -3f) + Vector3.up * 0.05f);
            Physics.SyncTransforms();
            oni.TakeImpulse(Vector3.forward * (oni.Body.Mass * speed), null);
            // Charging, as in a chase: its brain (which differs by run seed) must not brake it before the hit.
            oni.ScriptedPress = Vector3.forward * speed;
        }

        [UnityTest]
        public IEnumerator StalkerKnocksThemOver()
        {
            yield return OniHits(OniArchetype.Stalker, 4.85f);
            Vector3 start = prop.transform.position;
            yield return Seconds(2f);
            Assert.Greater(contacts.Count, 0);
            Assert.IsTrue(prop.IsToppled, "at its 1.36 m shoulder the Stalker tips it (PhysX agrees with TipRules)");
            Assert.Less(contacts[0].SpeedAfter, 4.85f);
        }

        [UnityTest]
        public IEnumerator BreakerKnocksThemOverAndShovesThemAway()
        {
            yield return OniHits(OniArchetype.Breaker, 4.15f);
            Vector3 start = prop.transform.position;
            yield return Seconds(2.5f);
            Assert.Greater(contacts.Count, 0);
            Assert.IsTrue(prop.IsToppled);
            Assert.Greater(prop.transform.position.z - start.z, 0.4f, "pushed along the hit");
            Assert.Less(contacts[0].SpeedAfter, 4.15f);
        }

        [UnityTest]
        public IEnumerator LeaningOnTheCylindersNeverTipsThem()
        {
            yield return PlayerHits(0f, true, false);
            Vector3 start = prop.transform.position;
            yield return Seconds(3f);
            Assert.IsFalse(prop.IsToppled);
            Assert.Less(Vector3.Distance(prop.transform.position, start), 0.05f);
        }

        [UnityTest]
        public IEnumerator RunningIntoTheRoboticArmStopsThePlayer()
        {
            yield return PropArena();
            GameObject arm = GrayboxProps.Spawn(PropKind.RoboticArm, InSpawnRoom(3f, 0f), false, map, null);
            Physics.SyncTransforms();
            Listen();
            Vector3 armStart = arm.transform.position;
            Vector3 at = arm.transform.position + new Vector3(0f, 0.05f, -(PropShapes.RoboticArmHalfZ + rig.Controller.Body.Radius + 0.1f));
            Teleport(rig.Controller, at);
            rig.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            input.Current.MoveY = 1f;
            rig.Controller.TakeImpulse(Vector3.forward * (rig.Controller.Body.Mass * 4.6f), null);
            yield return null;
            yield return null;
            Assert.Greater(contacts.Count, 0);
            Assert.LessOrEqual(rig.Controller.PlanarVelocity.z, 0.05f, "no speed left into the arm");
            yield return Seconds(1f);
            Assert.AreEqual(0f, Vector3.Distance(arm.transform.position, armStart), 1e-4f, "the arm did not move");
        }
    }
}
