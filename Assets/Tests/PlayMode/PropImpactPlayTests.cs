using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>What a moving prop does to a player, and what the oni hears of it.</summary>
    public class PropImpactPlayTests : PropArenaTests
    {
        private PhysicalProp prop;

        /// <summary>A still player; a 200 kg array just beside them that starts sliding toward them at <paramref name="speed"/>.</summary>
        private IEnumerator Sliding(float speed)
        {
            yield return PropArena();
            Vector3 player = InSpawnRoom(0f, -3f);
            Teleport(rig.Controller, new Vector3(player.x, 0.05f, player.z));
            rig.transform.rotation = Quaternion.identity;
            float radius = rig.Controller.Body.Radius;
            prop = SpawnProp(PropKind.GasCylinder, new Vector3(player.x, 0f, player.z + radius + 0.12f + PropShapes.GasCylinderHalfZ));
            Frictionless(prop);
            Physics.SyncTransforms();
            yield return Seconds(0.6f);
            prop.Body.linearVelocity = new Vector3(0f, 0f, -speed);
        }

        [UnityTest]
        public IEnumerator ASlowSlidingPropDoesNotHurt()
        {
            yield return Sliding(0.8f);
            int before = rig.Health.CurrentHealth;
            yield return Seconds(1f);
            Assert.AreEqual(before, rig.Health.CurrentHealth, "160 kg m/s is under the graze line");
        }

        [UnityTest]
        public IEnumerator AFastSlidingPropGrazes()
        {
            yield return Sliding(2f);
            int before = rig.Health.CurrentHealth;
            yield return Seconds(1f);
            Assert.That(before - rig.Health.CurrentHealth, Is.InRange(3, 8));
            Assert.IsFalse(rig.Grab.IsKnockedDown);
        }

        [UnityTest]
        public IEnumerator AHardHitHurts()
        {
            yield return Sliding(4f);
            int before = rig.Health.CurrentHealth;
            yield return Seconds(1f);
            Assert.That(before - rig.Health.CurrentHealth, Is.InRange(20, 30));
            Assert.IsFalse(rig.Grab.IsKnockedDown);
        }

        [UnityTest]
        public IEnumerator AVeryHardHitKnocksDown()
        {
            yield return PropArena();
            rig.Inventory.Slot = PickupType.DecoyBeacon;
            Vector3 player = InSpawnRoom(0f, -3f);
            Teleport(rig.Controller, new Vector3(player.x, 0.05f, player.z));
            rig.transform.rotation = Quaternion.identity;
            prop = SpawnProp(PropKind.GasCylinder, new Vector3(player.x, 0f, player.z + rig.Controller.Body.Radius + 0.12f + PropShapes.GasCylinderHalfZ));
            Frictionless(prop);
            Physics.SyncTransforms();
            yield return Seconds(0.6f);
            int before = rig.Health.CurrentHealth;
            prop.Body.linearVelocity = new Vector3(0f, 0f, -6f);
            yield return Until(() => rig.Grab.IsKnockedDown, 1f);
            Assert.IsTrue(rig.Grab.IsKnockedDown, "1200 kg m/s knocks the player down");
            float downAt = Time.time;
            yield return Until(() => !rig.Grab.IsKnockedDown, 3f);
            Assert.AreEqual(1.2f, Time.time - downAt, 0.1f);
            Assert.That(before - rig.Health.CurrentHealth, Is.InRange(35, 45), "Tackle damage");
            Assert.AreEqual(PickupType.DecoyBeacon, rig.Inventory.Slot, "nothing is dropped");
        }

        [UnityTest]
        public IEnumerator ARestingPropAgainstThePlayerHurtsOnce()
        {
            yield return Sliding(2f);
            input.Current.MoveY = 1f;
            yield return Seconds(0.6f);
            int afterHit = rig.Health.CurrentHealth;
            Assert.Less(afterHit, rig.Health.MaxHealth, "the hit landed");
            yield return Seconds(2f);
            Assert.AreEqual(afterHit, rig.Health.CurrentHealth, "leaning on it is not another impact");
        }

        [UnityTest]
        public IEnumerator APropNeverHurtsAnOni()
        {
            yield return PropArena(1, true);
            Assert.IsNull(oni.GetComponentInParent<IImpactReceiver>(), "an oni cannot be impacted");
            oni.HoldOff(60f);
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            Teleport(rig.Controller, InSpawnRoom(-5f, 3f) + Vector3.up * 0.05f);
            Vector3 at = InSpawnRoom(0f, 0f);
            oni.transform.position = new Vector3(at.x, oni.transform.position.y, at.z);
            prop = SpawnProp(PropKind.GasCylinder, new Vector3(at.x, 0f, at.z + oni.Body.Radius + 0.12f + PropShapes.GasCylinderHalfZ));
            Frictionless(prop);
            Physics.SyncTransforms();
            yield return Seconds(0.6f);
            int health = rig.Health.CurrentHealth;
            prop.Body.linearVelocity = new Vector3(0f, 0f, -6f);
            float push = 0f;
            float until = Time.time + 1f;
            while (Time.time < until)
            {
                push = Mathf.Min(push, oni.PlanarVelocity.z);
                yield return null;
            }

            Assert.Less(push, -0.1f, "the oni is shoved by the prop");
            Assert.AreEqual(health, rig.Health.CurrentHealth);
            Assert.IsFalse(oni.IsStunned);
        }

        [UnityTest]
        public IEnumerator ToppledPropIsHeardByTheOni()
        {
            yield return PropArena();
            Vector3 at = InSpawnRoom(3f, 0f);
            prop = SpawnProp(PropKind.GasCylinder, at);
            yield return Seconds(1f);
            int before = map.NoiseLog.TotalAdded;
            prop.TakeImpulseAt(new Vector3(0f, 0f, 600f), at + Vector3.up * 1.5f, null);
            yield return Settled(prop, 8f);
            Assert.Greater(map.NoiseLog.TotalAdded, before);
            bool loud = false;
            foreach (DoorNoiseLog.Entry entry in map.NoiseLog.Entries)
            {
                loud |= entry.Loudness > 0f && Vector3.Distance(entry.Position, at) < 4f;
            }

            Assert.IsTrue(loud, "a noise with loudness, at the prop");
        }

        [UnityTest]
        public IEnumerator AnOniCausedFallIsHeardUnlessTheListenerSeesWhoDidIt()
        {
            yield return PropArena(1, true);
            Vector3 at = InSpawnRoom(3f, 0f);
            prop = SpawnProp(PropKind.GasCylinder, at);
            yield return Seconds(1f);
            var heard = new List<DoorNoise>();

            map.NoiseLog.Clear();
            prop.TakeImpulseAt(new Vector3(0f, 0f, 600f), at + Vector3.up * 1.5f, null);
            map.NoiseLog.Collect(at, null, heard);
            Assert.Greater(heard.Count, 0, "control: a player-made fall is heard");

            yield return Settled(prop, 8f);
            prop.ResetToSpawn();
            yield return Seconds(0.6f);
            map.NoiseLog.Clear();
            prop.TakeImpulseAt(new Vector3(0f, 0f, 600f), at + Vector3.up * 1.5f, oni);
            yield return Seconds(0.4f);
            Assert.Greater(map.NoiseLog.TotalAdded, 0);
            // A listener cannot tell who knocked it over by the sound (the user's call, 2026-11-03), only by seeing who did.
            map.NoiseLog.Collect(at, null, heard, (_, _) => false);
            Assert.Greater(heard.Count, 0, "a fall an oni caused is heard like any other");
            map.NoiseLog.Collect(at, null, heard, (source, _) => ReferenceEquals(source, oni));
            Assert.AreEqual(0, heard.Count, "a listener that sees the oni do it knows it was not the player");
        }
    }
}
