using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class PhysicalPropPlayTests : PropArenaTests
    {
        private static IPhysicalBody NoOne => null;

        private RoomId RoomOf(Vector3 position) => RoomMap.ToId(map.Nearest(position));

        [UnityTest]
        public IEnumerator GasCylinderSpawnsAsA200KgRigidbody()
        {
            yield return PropArena();
            Vector3 at = InSpawnRoom(3f, 0f);
            PhysicalProp prop = SpawnProp(PropKind.GasCylinder, at);
            yield return Seconds(1f);

            Rigidbody body = prop.GetComponent<Rigidbody>();
            Assert.IsNotNull(body);
            Assert.AreEqual(200f, body.mass, 0.01f);
            Assert.AreEqual(0.95f, body.centerOfMass.y, 0.001f);
            Assert.IsTrue(body.IsSleeping(), "at rest after a second");
            var blocks = map.PropsIn(RoomOf(at));
            Assert.AreEqual(1, blocks.Count);
            Assert.AreEqual(at.x, blocks[0].CenterX, 0.02f);
            Assert.AreEqual(at.z, blocks[0].CenterZ, 0.02f);
            Assert.AreEqual(PropShapes.GasCylinderHalfX, blocks[0].HalfX, 0.02f);
            Assert.AreEqual(PropShapes.GasCylinderHalfZ, blocks[0].HalfZ, 0.02f);
            Assert.AreEqual(PropShapes.GasCylinderHeight, blocks[0].Top, 0.02f);
        }

        [UnityTest]
        public IEnumerator RoboticArmIsAnchored()
        {
            yield return PropArena();
            GameObject arm = GrayboxProps.Spawn(PropKind.RoboticArm, InSpawnRoom(-3f, 0f), false, map, null);
            Assert.IsNotNull(arm.GetComponent<AnchoredProp>());
            Assert.IsNull(arm.GetComponent<Rigidbody>());
            Assert.IsNull(arm.GetComponent<PhysicalProp>());
            Assert.AreEqual(Vector3.zero, arm.GetComponent<AnchoredProp>().PointVelocity(arm.transform.position));
        }

        [UnityTest]
        public IEnumerator AToppledPropReRegistersItsBlocksAfterSettling()
        {
            yield return PropArena();
            Vector3 at = InSpawnRoom(3f, 0f);
            PhysicalProp prop = SpawnProp(PropKind.GasCylinder, at);
            yield return Seconds(1f);
            int version = map.PropVersion;

            prop.TakeImpulseAt(new Vector3(0f, 0f, 600f), at + Vector3.up * 1.5f, NoOne);
            yield return Seconds(0.3f);
            Assert.AreEqual(1, map.PropsIn(RoomOf(at)).Count, "the upright block stays until it has settled");
            yield return Settled(prop, 8f);

            Assert.IsTrue(prop.IsToppled);
            Assert.Greater(map.PropVersion, version);
            var blocks = map.PropsIn(RoomOf(prop.transform.position));
            Assert.AreEqual(1, blocks.Count, "the old upright block is gone");
            Assert.Less(blocks[0].Top, 1.0f, "lying down");
            Assert.Greater(blocks[0].Top, 0.5f);
        }

        [UnityTest]
        public IEnumerator ATiltedPropAgainstAWallStillRegisters()
        {
            yield return PropArena();
            // Stand it close to the wall of the spawn room nearest a neighbour and knock it that way: it falls onto the
            // wall (or through a doorway) and may rest tilted or across two rooms.
            Vector3 centre = game.SpawnPosition;
            Room self = map.Nearest(centre);
            Room best = null;
            float bestDistance = float.MaxValue;
            foreach (RoomId id in map.Layout.Rooms)
            {
                Room other = map.Get(id);
                float d = Vector3.Distance(other.Center, self.Center);
                if (other != self && d < bestDistance)
                {
                    bestDistance = d;
                    best = other;
                }
            }

            Vector3 toward = best.Center - self.Center;
            toward.y = 0f;
            toward.Normalize();
            Vector3 at = new Vector3(centre.x, 0f, centre.z) + toward * (bestDistance * 0.5f - 1.0f);
            float yaw = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
            PhysicalProp prop = SpawnProp(PropKind.GasCylinder, at, yaw);
            yield return Seconds(1f);
            int version = map.PropVersion;

            prop.TakeImpulseAt(toward * 900f, at + Vector3.up * 1.5f, NoOne);
            yield return Settled(prop, 8f);

            Assert.Greater(map.PropVersion, version);
            int total = 0;
            foreach (RoomId id in map.Layout.Rooms)
            {
                total += map.PropsIn(id).Count;
            }

            Assert.AreEqual(1, total, "one block for the one prop, wherever it came to rest");
        }

        [UnityTest]
        public IEnumerator ResetRoundMidFallRestoresTheSpawnPose()
        {
            yield return PropArena();
            Vector3 at = InSpawnRoom(3f, 0f);
            PhysicalProp prop = SpawnProp(PropKind.GasCylinder, at);
            yield return Seconds(1f);

            prop.TakeImpulseAt(new Vector3(0f, 0f, 900f), at + Vector3.up * 1.5f, NoOne);
            yield return Seconds(0.25f);
            Assert.IsFalse(prop.Body.IsSleeping(), "still moving");

            game.ResetRound();
            yield return null;

            Assert.Greater(prop.transform.up.y, 0.99f, "upright");
            Assert.AreEqual(0f, Vector3.Distance(prop.transform.position, at), 0.01f);
            Assert.IsTrue(prop.Body.IsSleeping() || prop.Body.linearVelocity.magnitude < 0.01f);
            int total = 0;
            foreach (RoomId id in map.Layout.Rooms)
            {
                total += map.PropsIn(id).Count;
            }

            Assert.AreEqual(1, total, "its original block, registered once");
            yield return Seconds(1.2f);
            Assert.AreEqual(1, map.PropsIn(RoomOf(at)).Count, "and still once after it would have settled");
            Assert.AreEqual(0f, Vector3.Distance(prop.transform.position, at), 0.01f);
        }

        [UnityTest]
        public IEnumerator CaptureApplyRoundTrips()
        {
            yield return PropArena();
            Vector3 at = InSpawnRoom(3f, 0f);
            PhysicalProp prop = SpawnProp(PropKind.GasCylinder, at);
            yield return Seconds(1f);
            prop.TakeImpulseAt(new Vector3(0f, 0f, 600f), at + Vector3.up * 1.5f, NoOne);
            yield return Settled(prop, 8f);

            PropState lying = prop.Capture();
            Assert.IsTrue(lying.Toppled);
            Assert.IsTrue(lying.Asleep);

            prop.ResetToSpawn();
            Assert.IsFalse(prop.IsToppled);
            prop.Apply(lying);
            yield return null;

            PropState again = prop.Capture();
            Assert.AreEqual(0f, Vector3.Distance(lying.Position, again.Position), 0.01f);
            Assert.Less(Quaternion.Angle(lying.Rotation, again.Rotation), 1f);
            Assert.IsTrue(again.Toppled);
        }

        [UnityTest]
        public IEnumerator AToppledSingleCylinderRollsFarAndStops()
        {
            yield return PropArena();
            Vector3 at = InSpawnRoom(-3.2f, 3f);
            PhysicalProp prop = SpawnProp(PropKind.SingleCylinder, at);
            yield return Seconds(0.5f);

            // Lying along Z, rolling toward +X at 1.5 m/s along the room's long clear run.
            const float speed = 1.5f;
            float radius = PropShapes.SingleCylinderRadius;
            Vector3 start = new Vector3(at.x, radius, at.z);
            prop.Apply(new PropState
            {
                Position = start,
                Rotation = Quaternion.Euler(90f, 0f, 0f),
                Velocity = new Vector3(speed, 0f, 0f),
                AngularVelocity = new Vector3(0f, 0f, -speed / radius)
            });
            yield return Seconds(10f);

            PhysicalPropSpec spec = prop.Spec;
            Assert.Less(prop.Body.linearVelocity.magnitude, 0.05f, "stopped within ten seconds");
            float rolled = Vector3.Distance(prop.transform.position, start);
            float expected = speed * speed / (2f * spec.RollingResistance * TipRules.Gravity);
            float slides = speed * speed / (2f * spec.Friction * TipRules.Gravity);
            Assert.AreEqual(expected, rolled, expected * 0.3f, "rolling distance v^2 / (2 c g)");
            Assert.Greater(rolled, slides * 5f, "far further than the same speed sliding");
        }
    }
}
