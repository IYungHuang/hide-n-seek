using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class CharacterContactPlayTests : GrabArenaTests
    {
        private struct Hit
        {
            public IPhysicalBody A;
            public IPhysicalBody B;
            public float Impulse;
        }

        private readonly List<Hit> hits = new List<Hit>();

        private void Listen()
        {
            hits.Clear();
            Object.FindObjectOfType<CharacterContacts>().Contacted += (a, b, j) => hits.Add(new Hit { A = a, B = b, Impulse = j });
        }

        private static void Stand0(OniController who)
        {
            who.PatrolSpeed = 0f;
            who.InvestigateSpeed = 0f;
            who.ChaseSpeed = 0f;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        [UnityTest]
        public IEnumerator AChargingBreakerThrowsTheStandingPlayerBack()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Breaker);
            oni.HoldOff(10f);
            Stand(rig, 1.5f, 0f);
            Listen();
            Vector3 toPlayer = Flat(rig.transform.position - oni.transform.position).normalized;
            oni.TakeImpulse(toPlayer * (oni.Body.Mass * 4.15f), null);
            yield return Until(() => hits.Count > 0, 1.5f);
            Assert.Greater(hits.Count, 0, "the Breaker reached the player");
            float j = hits[0].Impulse;
            Assert.GreaterOrEqual(j / rig.Controller.Body.Mass, 3.0f, "the player is thrown back");
            Assert.That(j / oni.Body.Mass, Is.InRange(1.0f, 1.4f), "the Breaker is slowed a little");
        }

        [UnityTest]
        public IEnumerator ASprintingPlayerKnocksAStalkerBack()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Stalker);
            Stand0(oni);
            oni.HoldOff(10f);
            Stand(rig, 1.1f, 0f);
            Vector3 toOni = Flat(oni.transform.position - rig.transform.position).normalized;
            Listen();
            float away = 0f;
            Vector3 axis = toOni;
            Object.FindObjectOfType<CharacterContacts>().Contacted += (a, b, j) => away = Mathf.Max(away, Vector3.Dot(oni.PlanarVelocity, axis));
            rig.Controller.TakeImpulse(toOni * (rig.Controller.Body.Mass * 7.2f), null);
            yield return Until(() => hits.Count > 0, 1.5f);
            Assert.Greater(hits.Count, 0);
            Assert.GreaterOrEqual(away, 3.5f, "the Stalker is knocked away");
        }

        [UnityTest]
        public IEnumerator LeaningOnABreakerDoesNotShoveItAway()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Breaker);
            Stand0(oni);
            oni.HoldOff(10f);
            Stand(rig, 0.86f, 0f);
            input.Current.MoveY = 1f;
            Vector3 start = oni.transform.position;
            yield return Seconds(1.0f);
            Assert.Less((oni.transform.position - start).magnitude, 0.1f, "a lean is not a charge");
        }

        [UnityTest]
        public IEnumerator AHeldPlayerIsNotKnockedOutOfTheGrip()
        {
            yield return Arena();
            Stand(rig, 1f, 0f);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            Vector3 spot = rig.transform.position;
            Listen();
            yield return Seconds(1.0f);
            Assert.IsTrue(rig.Grab.IsHolding, "still held");
            Assert.Less(Flat(rig.transform.position - spot).magnitude, 0.1f);
            Assert.AreEqual(0, hits.Count, "a grip is not a collision");
        }

        [UnityTest]
        public IEnumerator AKnockedDownPlayerIsNotHit()
        {
            yield return Arena(1, true);
            OniController other = null;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (each != oni)
                {
                    other = each;
                }
            }

            Assert.IsNotNull(other, "a second oni");
            other.HoldOff(60f);
            oni.HoldOff(60f);

            // Control: the same pass at a standing player is a collision.
            Vector3 side = OpenSide(rig.transform.position);
            RunInto(other, side);
            Listen();
            yield return Until(() => hits.Count > 0, 0.5f);
            Assert.Greater(hits.Count, 0, "an upright player is hit");

            // The first oni takes the player down; the second then runs through the spot where they lie.
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            yield return Until(() => rig.Grab.IsKnockedDown, 3.5f);
            Assert.IsTrue(rig.Grab.IsKnockedDown);
            side = OpenSide(rig.transform.position);
            int health = rig.Health.CurrentHealth;
            RunInto(other, side);
            Listen();
            float until = Time.time + 0.6f;
            while (Time.time < until && rig.Grab.IsKnockedDown)
            {
                yield return null;
            }

            // A lying player is still a body in the way (the capsule stays, D-061), so the engine may report the touch; what the
            // rules take from a knocked-down player is that it is nobody's target: no graze, no second grab, no damage.
            Assert.IsFalse(rig.Controller.TakesContacts);
            Assert.AreEqual(health, rig.Health.CurrentHealth, "the second oni does not hurt the player on the floor");
            Assert.IsFalse(other.IsGrabbing, "and cannot take them from the first");
        }

        /// <summary>Puts <paramref name="runner"/> just outside the player's reach on the <paramref name="side"/> and sends it at them.</summary>
        private void RunInto(OniController runner, Vector3 side)
        {
            Stand0(runner);
            runner.enabled = false;
            runner.enabled = true;
            Stand0(runner);
            runner.transform.position = rig.transform.position + side * 0.8f + Vector3.up * 0.9f;
            Physics.SyncTransforms();
            runner.TakeImpulse(-side * (runner.Body.Mass * 5f), null);
        }

        [UnityTest]
        public IEnumerator CoincidentBodiesDoNotProduceNaN()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Breaker);
            oni.HoldOff(10f);
            Teleport(rig.Controller, oni.transform.position + new Vector3(0f, -0.9f, 0f));
            Physics.SyncTransforms();
            yield return Frames(2);
            Assert.IsFalse(float.IsNaN(rig.Controller.PlanarVelocity.x) || float.IsNaN(rig.Controller.PlanarVelocity.z));
            Assert.IsFalse(float.IsNaN(oni.PlanarVelocity.x) || float.IsNaN(oni.PlanarVelocity.z));
            Assert.IsFalse(float.IsNaN(rig.transform.position.x) || float.IsNaN(oni.transform.position.x));
        }

        /// <summary>A direction with open floor for 3.5 m around <paramref name="from"/> (walls and crates would stop the run-in).</summary>
        private static Vector3 OpenSide(Vector3 from)
        {
            for (float angle = 0f; angle < 360f; angle += 30f)
            {
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                if (!Physics.SphereCast(from + Vector3.up * 0.6f, 0.5f, dir, out _, 3.5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    return dir;
                }
            }

            return Vector3.forward;
        }

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                yield return null;
            }
        }
    }
}
