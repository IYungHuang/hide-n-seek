using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// The heavy onis' chest armour (D-061, the user's pick of 2026-11-01): a box measured from the model, a child of the oni's
    /// rigid body, so walls, door posts, door leaves and other characters meet the plates and the back tanks and not just
    /// the capsule inside them.
    /// </summary>
    public class OniArmourPlayTests : PropArenaTests
    {
        private Door door;
        private Vector3 toward;

        private IEnumerator Arena()
        {
            yield return PropArena(1, true);
            RoomId spawn = RoomMap.ToId(map.Nearest(game.SpawnPosition));
            foreach (Door each in map.Doors)
            {
                if (each.Kind != DoorKind.StandardSwing)
                {
                    continue;
                }

                if (each.RoomA.Equals(spawn))
                {
                    door = each;
                    toward = each.Normal;
                    break;
                }

                if (each.RoomB.Equals(spawn))
                {
                    door = each;
                    toward = -each.Normal;
                    break;
                }
            }

            Assert.IsNotNull(door, "the spawn room has a swing door");
            toward.y = 0f;
            toward.Normalize();
            foreach (Door each in map.Doors)
            {
                each.ForceClose();
            }

            oni.HoldOff(600f);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Puts the oni's feet at <paramref name="feet"/> facing <paramref name="facing"/>, standing still.</summary>
        private void Place(Vector3 feet, Vector3 facing)
        {
            oni.transform.rotation = Quaternion.LookRotation(Flat(facing).normalized);
            oni.MoveTo(feet + Vector3.up * (oni.CurrentHeight * 0.5f + 0.02f));
            Physics.SyncTransforms();
        }

        /// <summary>The solid boxes of the door's frame (posts and beam) that bodies and rays meet.</summary>
        private List<BoxCollider> FrameOf(Door of)
        {
            var frame = new List<BoxCollider>();
            foreach (BoxCollider box in Object.FindObjectsOfType<BoxCollider>())
            {
                if ((box.name.StartsWith("DoorPost") || box.name.StartsWith("DoorBeam")) &&
                    Vector3.Distance(Flat(box.bounds.center), Flat(of.Midpoint)) < 1.6f)
                {
                    frame.Add(box);
                }
            }

            return frame;
        }

        /// <summary>The deepest the two colliders overlap right now (0 when they do not).</summary>
        private static float Overlap(Collider a, Collider b)
        {
            if (a == null || b == null || !a.enabled || !b.enabled)
            {
                return 0f;
            }

            return Physics.ComputePenetration(
                a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out float depth)
                ? depth : 0f;
        }

        // ---------------------------------------------------------------- what the body is made of

        [UnityTest]
        public IEnumerator TheHeavyOnisArmourIsPartOfItsRigidBodyAndKeepsItsMassProperties()
        {
            yield return Arena();
            Assert.IsNotNull(oni.Armour, "the standard oni's measured chest leaves its capsule");
            Assert.AreSame(oni.Rigid, oni.Armour.attachedRigidbody, "one compound body");
            Assert.AreSame(oni.Capsule.sharedMaterial, oni.Armour.sharedMaterial, "the capsule's physics material");
            Assert.AreEqual(0f, oni.Armour.sharedMaterial.dynamicFriction);
            Assert.AreEqual(oni.Body.Restitution, oni.Armour.sharedMaterial.bounciness, 1e-5f);
            Assert.AreEqual(oni.Body.Mass, oni.Rigid.mass, 1e-4f, "the mass is the body's, not the plates'");
            Assert.IsNotNull(oni.Hands, "the arms box is there for doors (the user's pick, 2026-11-02: onis push doors with their hands)");
            Assert.IsFalse(oni.Hands.ForProps, "but the armour is the chest for a prop: the arms stay away from props");
            Assert.IsFalse(oni.Hands.IsOut, "and away from a door that is not ahead");
            Assert.IsNotNull(oni.Shoulders, "and the pauldrons are a second box");
            Assert.AreSame(oni.Rigid, oni.Shoulders.attachedRigidbody, "on the same rigid body");
            Assert.AreSame(oni.Capsule.sharedMaterial, oni.Shoulders.sharedMaterial, "with the capsule's physics material");

            // The same capsule on a rigidbody of its own, with no armour: the engine's centre of mass and inertia.
            var reference = new GameObject("ReferenceCapsule");
            try
            {
                Rigidbody body = reference.AddComponent<Rigidbody>();
                body.mass = oni.Body.Mass;
                CapsuleCollider capsule = reference.AddComponent<CapsuleCollider>();
                capsule.direction = 1;
                capsule.radius = oni.Capsule.radius;
                capsule.height = oni.Capsule.height;
                capsule.center = oni.Capsule.center;
                Assert.AreEqual(body.centerOfMass.y, oni.Rigid.centerOfMass.y, 1e-4f, "centre of mass");
                Assert.AreEqual(body.centerOfMass.x, oni.Rigid.centerOfMass.x, 1e-4f);
                Assert.AreEqual(body.centerOfMass.z, oni.Rigid.centerOfMass.z, 1e-4f);
                Vector3 expected = body.inertiaTensor;
                // With its rotation frozen the engine reads the tensor as zero from the first physics step on (the test used to pass only when it read it before that step).
                RigidbodyConstraints frozen = oni.Rigid.constraints;
                oni.Rigid.constraints = RigidbodyConstraints.None;
                RigidCharacter.KeepCapsuleMassProperties(oni.Rigid, oni.Capsule);
                Vector3 actual = oni.Rigid.inertiaTensor;
                oni.Rigid.constraints = frozen;
                Debug.Log($"MEASURE inertia engine {expected} ours {actual}");
                Assert.AreEqual(expected.x, actual.x, expected.x * 0.02f, "inertia about x");
                Assert.AreEqual(expected.y, actual.y, expected.y * 0.02f, "inertia about the vertical axis");
                Assert.AreEqual(expected.z, actual.z, expected.z * 0.02f, "inertia about z");
            }
            finally
            {
                Object.Destroy(reference);
            }
        }

        [UnityTest]
        public IEnumerator TheArmourBoxIsTheMeasuredChestBlockAndShrinksWithTheCrouch()
        {
            yield return Arena();
            foreach (OniArchetype kind in new[] { OniArchetype.Standard, OniArchetype.Breaker })
            {
                oni.ApplyArchetype(kind);
                BodySpec body = oni.Body;
                BoxCollider box = oni.Armour;
                Assert.IsNotNull(box, kind.ToString());
                Assert.AreEqual(2f * body.ArmourHalfWidth, box.size.x, 1e-4f, kind + " width");
                Assert.AreEqual(body.ArmourFront + body.ArmourBack, box.size.z, 1e-4f, kind + " depth");
                Assert.AreEqual(body.ArmourTop - body.ArmourBottom, box.size.y, 1e-4f, kind + " height");
                float feet = oni.Capsule.center.y - oni.Capsule.height * 0.5f;
                Assert.AreEqual(body.ArmourBottom, box.center.y - box.size.y * 0.5f - feet, 1e-4f, kind + " underside above the feet");
                Assert.AreEqual(0.5f * (body.ArmourFront - body.ArmourBack), box.center.z, 1e-4f, kind + " centre along the facing");

                // Crouched, the block comes down with the body like the capsule does (the oni's own posture logic stands it up again
                // at once, so this sizes a box the way ApplyHeight does for a crouched body).
                float crouch = body.CrouchHeight;
                float scale = body.Scale(crouch);
                var probe = new GameObject("ArmourProbe").AddComponent<BoxCollider>();
                RigidCharacter.SizeArmour(probe, body, crouch, -crouch * 0.5f);
                Assert.AreEqual((body.ArmourTop - body.ArmourBottom) * scale, probe.size.y, 1e-4f, kind + " crouched height");
                Assert.AreEqual(body.ArmourBottom * scale, probe.center.y - probe.size.y * 0.5f + crouch * 0.5f, 1e-4f, kind + " crouched underside above the feet");
                Assert.AreEqual(2f * body.ArmourHalfWidth, probe.size.x, 1e-4f, kind + " width does not change");
                Object.Destroy(probe.gameObject);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator TheShoulderBoxIsTheMeasuredPauldronBlockAndShrinksWithTheCrouch()
        {
            yield return Arena();
            foreach (OniArchetype kind in new[] { OniArchetype.Standard, OniArchetype.Breaker })
            {
                oni.ApplyArchetype(kind);
                BodySpec body = oni.Body;
                BoxCollider box = oni.Shoulders;
                Assert.IsTrue(body.HasShoulders, kind + " shoulders leave the capsule (half width " + body.ShoulderHalfWidth + " > " + body.Radius + ")");
                Assert.IsNotNull(box, kind.ToString());
                CollectionAssert.Contains(new List<Collider>(oni.BodyColliders), box, kind + ": the shoulder box is one of the body's colliders");
                Assert.AreEqual(2f * body.ShoulderHalfWidth, box.size.x, 1e-4f, kind + " width");
                Assert.AreEqual(body.ShoulderFront + body.ShoulderBack, box.size.z, 1e-4f, kind + " depth");
                Assert.AreEqual(body.ShoulderTop - body.ShoulderBottom, box.size.y, 1e-4f, kind + " height");
                float feet = oni.Capsule.center.y - oni.Capsule.height * 0.5f;
                Assert.AreEqual(body.ShoulderBottom, box.center.y - box.size.y * 0.5f - feet, 1e-4f, kind + " underside above the feet");
                Assert.AreEqual(0.5f * (body.ShoulderFront - body.ShoulderBack), box.center.z, 1e-4f, kind + " centre along the facing");
                Assert.Greater(box.size.x, oni.Armour.size.x, kind + ": the pauldrons are wider than the chest plate");
                Assert.Greater(box.size.x, 2f * body.Radius, kind + ": and than the capsule");
                Assert.Greater(box.center.y - box.size.y * 0.5f, oni.Armour.center.y, kind + ": they sit up on the chest block");

                float crouch = body.CrouchHeight;
                float scale = body.Scale(crouch);
                var probe = new GameObject("ShoulderProbe").AddComponent<BoxCollider>();
                RigidCharacter.SizeShoulders(probe, body, crouch, -crouch * 0.5f);
                Assert.AreEqual((body.ShoulderTop - body.ShoulderBottom) * scale, probe.size.y, 1e-4f, kind + " crouched height");
                Assert.AreEqual(body.ShoulderBottom * scale, probe.center.y - probe.size.y * 0.5f + crouch * 0.5f, 1e-4f, kind + " crouched underside above the feet");
                Assert.AreEqual(2f * body.ShoulderHalfWidth, probe.size.x, 1e-4f, kind + " width does not change");
                Object.Destroy(probe.gameObject);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator TheShoulderBoxComesAndGoesWithTheArchetypeAndTheColliderVersionSaysSo()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Standard);
            Assert.IsNotNull(oni.Shoulders);
            int version = oni.ColliderVersion;
            oni.ApplyArchetype(OniArchetype.Stalker);
            Assert.IsNull(oni.Shoulders, "the Stalker's shoulders are inside its capsule");
            Assert.AreNotEqual(version, oni.ColliderVersion, "leaving the shoulder box changes the version doors read");
            yield return null;
            Assert.IsNull(oni.transform.Find(RigidCharacter.ShouldersName), "no shoulder object under the body");
            version = oni.ColliderVersion;
            oni.ApplyArchetype(OniArchetype.Breaker);
            Assert.IsNotNull(oni.Shoulders);
            Assert.AreNotEqual(version, oni.ColliderVersion, "and getting it back changes it again");
        }

        [UnityTest]
        public IEnumerator TheLegBoxIsTheMeasuredLowerBodyBlockFromTheHighestStepAndShrinksWithTheCrouch()
        {
            yield return Arena();
            foreach (OniArchetype kind in new[] { OniArchetype.Standard, OniArchetype.Breaker })
            {
                oni.ApplyArchetype(kind);
                BodySpec body = oni.Body;
                BoxCollider box = oni.Legs;
                Assert.IsTrue(body.HasLegs, kind + " lower body leaves the capsule (half width " + body.LegHalfWidth + " > " + body.Radius + ")");
                Assert.IsNotNull(box, kind.ToString());
                Assert.AreSame(oni.Rigid, box.attachedRigidbody, kind + ": the same rigid body");
                Assert.AreSame(oni.Capsule.sharedMaterial, box.sharedMaterial, kind + ": the capsule's physics material");
                CollectionAssert.Contains(new List<Collider>(oni.BodyColliders), box, kind + ": the leg box is one of the body's colliders");
                Assert.AreEqual(2f * body.LegHalfWidth, box.size.x, 1e-4f, kind + " width");
                Assert.AreEqual(body.LegFront + body.LegBack, box.size.z, 1e-4f, kind + " depth");
                Assert.AreEqual(body.LegTop - body.LegBottom, box.size.y, 1e-4f, kind + " height");
                float feet = oni.Capsule.center.y - oni.Capsule.height * 0.5f;
                Assert.AreEqual(RigidCharacter.MaxStep, box.center.y - box.size.y * 0.5f - feet, 1e-4f, kind + " underside is the highest step, not the floor");
                Assert.AreEqual(0.5f * (body.LegFront - body.LegBack), box.center.z, 1e-4f, kind + " centre along the facing");

                float crouch = body.CrouchHeight;
                float scale = body.Scale(crouch);
                var probe = new GameObject("LegProbe").AddComponent<BoxCollider>();
                RigidCharacter.SizeLegs(probe, body, crouch, -crouch * 0.5f);
                Assert.AreEqual((body.LegTop - body.LegBottom) * scale, probe.size.y, 1e-4f, kind + " crouched height");
                Assert.AreEqual(body.LegBottom * scale, probe.center.y - probe.size.y * 0.5f + crouch * 0.5f, 1e-4f, kind + " crouched underside above the feet");
                Assert.AreEqual(2f * body.LegHalfWidth, probe.size.x, 1e-4f, kind + " width does not change");
                Object.Destroy(probe.gameObject);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator TheLegBoxComesAndGoesWithTheArchetypeAndTheColliderVersionSaysSo()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Standard);
            Assert.IsNotNull(oni.Legs);
            int version = oni.ColliderVersion;
            oni.ApplyArchetype(OniArchetype.Stalker);
            Assert.IsNull(oni.Legs, "the Stalker's legs are inside its capsule");
            Assert.AreNotEqual(version, oni.ColliderVersion);
            yield return null;
            Assert.IsNull(oni.transform.Find(RigidCharacter.LegsName), "no leg object under the body");
            version = oni.ColliderVersion;
            oni.ApplyArchetype(OniArchetype.Breaker);
            Assert.IsNotNull(oni.Legs);
            Assert.AreNotEqual(version, oni.ColliderVersion);
        }

        [UnityTest]
        public IEnumerator TheTwoBoxesLeaveTheBodysMassAndInertiaThoseOfItsCapsule()
        {
            yield return Arena();
            Assert.IsNotNull(oni.Armour);
            Assert.IsNotNull(oni.Shoulders);
            Assert.IsNotNull(oni.Legs);
            Assert.AreEqual(oni.Body.Mass, oni.Rigid.mass, 1e-4f);
            Assert.AreEqual(oni.Capsule.center.y, oni.Rigid.centerOfMass.y, 1e-4f, "centre of mass stays the capsule's");
            Assert.AreEqual(0f, oni.Rigid.centerOfMass.z, 1e-4f, "not pulled behind by the plates");
        }

        [UnityTest]
        public IEnumerator TheStalkerHasNoArmourBecauseItsTorsoIsInsideItsCapsule()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Stalker);
            BodySpec body = oni.Body;
            Assert.Less(body.ArmourFront, body.Radius, "measured front");
            Assert.Less(body.ArmourBack, body.Radius, "measured back");
            Assert.Less(body.ArmourHalfWidth, body.Radius, "measured half width");
            Assert.IsNull(oni.Armour, "so no armour collider");
            Assert.IsNotNull(oni.Hands, "and it keeps the barging arms box of an oni without armour");
            Assert.IsTrue(oni.Hands.ForProps);
            Assert.IsTrue(oni.Hands.ForDoors, "and door hands: it plays the heavy oni's push pose (BodySpec.PushesDoorsWithHands)");
            int colliders = 0;
            foreach (Collider each in oni.BodyColliders)
            {
                Assert.IsNotNull(each);
                colliders++;
            }

            Assert.AreEqual(2, colliders, "the capsule and the arms box");
            yield return null;
            Assert.IsNull(oni.transform.Find(RigidCharacter.ArmourName), "no armour object under the body");

            // And back to a heavy one: the armour comes back and the arms go.
            oni.ApplyArchetype(OniArchetype.Breaker);
            Assert.IsNotNull(oni.Armour);
            Assert.IsNotNull(oni.Hands, "the heavy one keeps its arms box, for doors only (the user's pick, 2026-11-02)");
            Assert.IsFalse(oni.Hands.ForProps, "the armour is the chest for a prop");
            Assert.IsTrue(oni.Hands.ForDoors);
        }

        // ---------------------------------------------------------------- walls and posts

        /// <summary>The solver takes a few steps to push a body out of what it struck (measured: 5 times less each step); by this time it is within the contact offset.</summary>
        private const float SettleSeconds = 0.1f;

        private sealed class Depths
        {
            /// <summary>Deepest armour overlap on the step the oni first touched the obstacle, and how fast it was going into it just before.</summary>
            public float Impact;
            public float ImpactSpeed;

            /// <summary>Deepest armour overlap on every step from <see cref="SettleSeconds"/> after that one on.</summary>
            public float After;
            public float TouchedAt = -1f;
            public float Capsule;
        }

        /// <summary>Drives the oni at <paramref name="obstacle"/> along <paramref name="dir"/> for <paramref name="seconds"/> and reports the deepest overlaps.</summary>
        private IEnumerator DriveInto(Collider obstacle, Vector3 start, Vector3 dir, float seconds, Depths result)
        {
            Place(start, dir);
            oni.ScriptedPress = dir * oni.ChaseSpeed;
            float until = Time.time + seconds;
            bool touched = false;
            float speed = 0f;
            while (Time.time < until)
            {
                yield return new WaitForFixedUpdate();
                float depth = Overlap(oni.Armour, obstacle);
                if (!touched && depth > 0f)
                {
                    touched = true;
                    result.Impact = depth;
                    result.ImpactSpeed = speed;
                    result.TouchedAt = Time.time;
                }
                else if (touched && Time.time - result.TouchedAt >= SettleSeconds)
                {
                    result.After = Mathf.Max(result.After, depth);
                }

                result.Capsule = Mathf.Max(result.Capsule, Overlap(oni.Capsule, obstacle));
                speed = Vector3.Dot(oni.Rigid.linearVelocity, dir);
            }

            oni.ScriptedPress = Vector3.zero;
        }

        /// <summary>
        /// On the step it first touches, a fast body can be in the obstacle by what it travels in one step (the continuous
        /// detection leaves it there for the solver to push out: measured 1 to 55 mm for the capsule alone, the same engine
        /// behaviour with or without the armour, and different from run to run); <see cref="SettleSeconds"/> later it is within the
        /// contact offset and stays so. Some runs never overlap at all (the engine stops the sweep at the surface).
        /// </summary>
        private static void AssertPenetration(Depths depths, string what)
        {
            Assert.LessOrEqual(depths.Impact, depths.ImpactSpeed * Time.fixedDeltaTime, "the impact step: no deeper than one step's travel");
            Assert.LessOrEqual(depths.After, Physics.defaultContactOffset, "from the settle time on the armour is within the engine's contact offset of the " + what);
            Assert.LessOrEqual(depths.Capsule, Physics.defaultContactOffset, "and the capsule inside it never touches");
        }

        [UnityTest]
        public IEnumerator AHeavyOniDrivenIntoAWallIsStoppedByItsArmour([Values(OniArchetype.Standard, OniArchetype.Breaker)] OniArchetype kind)
        {
            yield return Arena();
            oni.ApplyArchetype(kind);
            // A flat wall in the oni's room, found by rays from its middle, and the way to it.
            Vector3 centre = oni.transform.position;
            Vector3 dir = Vector3.forward;
            RaycastHit wall = default;
            float nearest = float.MaxValue;
            for (float angle = 0f; angle < 360f; angle += 15f)
            {
                Vector3 ray = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                if (Physics.Raycast(centre, ray, out RaycastHit hit, 20f, 1 << GrayboxLayers.TallWall, QueryTriggerInteraction.Ignore) &&
                    hit.distance < nearest && Mathf.Abs(hit.normal.y) < 0.1f && Vector3.Dot(hit.normal, -ray) > 0.99f)
                {
                    nearest = hit.distance;
                    dir = ray;
                    wall = hit;
                }
            }

            Assert.Less(nearest, 20f, "a wall");
            Vector3 wallFeet = new Vector3(wall.point.x, centre.y - oni.CurrentHeight * 0.5f, wall.point.z);
            Vector3 start = wallFeet - dir * 3f;
            var depths = new Depths();
            yield return DriveInto(wall.collider, start, dir, 3f, depths);

            float gap = Vector3.Dot(wall.point - oni.transform.position, dir);
            Debug.Log($"MEASURE wall {kind}: impact step {depths.Impact:F4} m at {depths.ImpactSpeed:F2} m/s, afterwards {depths.After:F4}, capsule {depths.Capsule:F4}, centre to wall {gap:F3} m, front {oni.Body.ArmourFront:F2}");
            AssertPenetration(depths, "wall");
            Assert.AreEqual(oni.Body.ArmourFront, gap, Physics.defaultContactOffset + 0.02f, "it stops with its armour front on the wall, the plate and not the capsule (radius " + oni.Body.Radius + ")");
            Assert.Greater(gap, oni.Body.Radius + 0.05f);
        }

        [UnityTest]
        public IEnumerator AHeavyOniDrivenIntoADoorPostIsStoppedByItsArmour([Values(OniArchetype.Standard, OniArchetype.Breaker)] OniArchetype kind)
        {
            yield return Arena();
            oni.ApplyArchetype(kind);
            // This is about the armour: the hands that come out toward a leaf (the post stands beside one) have their own tests
            // (OniPushDoorPlayTests) and would meet the post first.
            oni.Hands.ForDoors = false;
            var posts = new List<BoxCollider>();
            foreach (BoxCollider box in Object.FindObjectsOfType<BoxCollider>())
            {
                if (box.name.StartsWith("DoorPost") && Vector3.Distance(Flat(box.bounds.center), Flat(door.Midpoint)) < 1.6f)
                {
                    posts.Add(box);
                }
            }

            Assert.GreaterOrEqual(posts.Count, 1, "the door has posts");
            // The post on the door's A side of the doorway; the oni goes straight at its end, along the door's axis, so the post is
            // narrower than the oni and the plates reach past it on both sides.
            BoxCollider post = posts[0];
            Vector3 postCentre = Flat(post.bounds.center);
            Vector3 start = postCentre - toward * 3f;
            start.y = 0.02f;
            // Straight at the post along toward: find the post's face by a ray from the start.
            Assert.IsTrue(post.Raycast(new Ray(start + Vector3.up * 1.2f, toward), out RaycastHit face, 6f), "the post is ahead");
            var depths = new Depths();
            yield return DriveInto(post, start, toward, 3f, depths);

            float gap = Vector3.Dot(face.point - Flat(oni.transform.position), toward);
            Debug.Log($"MEASURE post {kind}: impact step {depths.Impact:F4} m at {depths.ImpactSpeed:F2} m/s, afterwards {depths.After:F4}, capsule {depths.Capsule:F4}, centre to post {gap:F3} m, front {oni.Body.ArmourFront:F2}");
            AssertPenetration(depths, "post");
            Assert.AreEqual(oni.Body.ArmourFront, gap, Physics.defaultContactOffset + 0.03f, "stopped at the plate, not the capsule");
        }

        // ---------------------------------------------------------------- doors

        [UnityTest]
        public IEnumerator ADoorLeafSweptAtAHeavyOniStopsAtItsArmour()
        {
            yield return Arena();
            // A pusher on the far side opens the door toward the oni, who stands in the leaf's sweep, facing the door. The oni's
            // centre is 0.4 m from the line of the leaf at the start, and the leaf stops at the plate (0.54 m) before reaching
            // the pass-through zone (0.6 radius = 0.27 m) in which every body's colliders let a leaf by (the existing rule).
            Vector3 along = (door.HingeB - door.HingeA).normalized;
            Vector3 at = door.Midpoint + toward * 0.75f - along * (door.Definition.OpeningWidth * 0.25f);
            Place(new Vector3(at.x, 0.02f, at.z), -toward);

            Vector3 playerAt = door.Midpoint - toward * 2f;
            Teleport(rig.Controller, new Vector3(playerAt.x, 0.05f, playerAt.z));
            rig.transform.rotation = Quaternion.LookRotation(toward);
            Physics.SyncTransforms();
            input.Current.MoveY = 1f;
            input.Current.Walk = true;

            float impact = 0f;
            float impactSpeed = 0f;
            float touchedAt = -1f;
            float after = 0f;
            bool everIgnored = false;
            Collider[] leaves = { door.LeafCollider(0), door.LeafCollider(1) };
            float[] leafSpeed = new float[2];
            float until = Time.time + 4f;
            float widest = 0f;
            while (Time.time < until)
            {
                yield return new WaitForFixedUpdate();
                for (int i = 0; i < 2; i++)
                {
                    Collider leaf = leaves[i];
                    if (Physics.GetIgnoreCollision(oni.Armour, leaf))
                    {
                        everIgnored = true;
                        continue;
                    }

                    float depth = Overlap(oni.Armour, leaf);
                    if (touchedAt < 0f && depth > 0f)
                    {
                        touchedAt = Time.time;
                        impact = depth;
                        // The faster of the step before and this one: the pusher's body may have sped the leaf up within the step.
                        impactSpeed = Mathf.Max(leafSpeed[i], leaf.attachedRigidbody.angularVelocity.magnitude * door.LeafLength + oni.PlanarVelocity.magnitude);
                    }
                    else if (touchedAt >= 0f && Time.time - touchedAt >= SettleSeconds)
                    {
                        after = Mathf.Max(after, depth);
                    }

                    // The fastest any point of the leaf is going (angular speed x leaf length), for the next step.
                    Rigidbody leafBody = leaf.attachedRigidbody;
                    // The oni is awake (only its touch is held off), so the gap also closes at its own speed.
                    leafSpeed[i] = leafBody.angularVelocity.magnitude * door.LeafLength + oni.PlanarVelocity.magnitude;
                    widest = Mathf.Max(widest, Mathf.Abs(Mathf.DeltaAngle(0f, leafBody.rotation.eulerAngles.y)));
                }
            }

            Debug.Log($"MEASURE leaf into armour: impact step {impact:F4} m at {impactSpeed:F2} m/s, afterwards {after:F4} m, pass-through ever on {everIgnored}, leaf angle reached {widest:F1}");
            Assert.LessOrEqual(impact, impactSpeed * Time.fixedDeltaTime + Physics.defaultContactOffset, "the impact step: no deeper than one step's travel of the leaf (and the contact offset)");
            Assert.LessOrEqual(after, Physics.defaultContactOffset, "a leaf that is not let through is within the contact offset of the armour from the settle time on");
            Assert.Greater(widest, 5f, "the door did open some way before the oni stopped it");
        }

        [UnityTest]
        public IEnumerator ABreakerWalksThroughAStandardDoorway()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Breaker);
            BodySpec body = oni.Body;
            float opening = door.Definition.OpeningWidth;
            // Why it fits: the widest the body is across the doorway is the armour (2 x 0.47 = 0.94 m) or the capsule (0.96 m),
            // either way about half of the 1.8 m between the posts.
            float width = 2f * Mathf.Max(body.Radius, body.ArmourHalfWidth);
            Assert.Less(width, opening * 0.55f, "the Breaker is " + width + " m wide in a " + opening + " m doorway");

            Vector3 start = door.Midpoint - toward * 2.5f;
            Place(new Vector3(start.x, 0.02f, start.z), toward);
            oni.ScriptedPress = toward * oni.ChaseSpeed;
            List<BoxCollider> frame = FrameOf(door);
            Assert.GreaterOrEqual(frame.Count, 2, "the doorway's posts");
            float inFrame = 0f;
            float lowest = float.MaxValue;
            float stuck = 0f;
            float longestStuck = 0f;
            Vector3 last = Flat(oni.transform.position);
            float t0 = Time.time;
            float through = -1f;
            while (Time.time - t0 < 8f)
            {
                yield return new WaitForFixedUpdate();
                foreach (BoxCollider each in frame)
                {
                    inFrame = Mathf.Max(inFrame, Overlap(oni.Armour, each), Overlap(oni.Capsule, each));
                }

                lowest = Mathf.Min(lowest, oni.CurrentHeight);
                Vector3 now = Flat(oni.transform.position);
                float speed = (now - last).magnitude / Time.fixedDeltaTime;
                last = now;
                float across = Vector3.Dot(now - Flat(door.Midpoint), toward);
                if (speed < 0.3f && across < 1.5f)
                {
                    stuck += Time.fixedDeltaTime;
                    longestStuck = Mathf.Max(longestStuck, stuck);
                }
                else
                {
                    stuck = 0f;
                }

                if (across > 1.5f && through < 0f)
                {
                    through = Time.time - t0;
                    break;
                }
            }

            Debug.Log($"MEASURE breaker doorway: through after {through:F2} s, longest stop {longestStuck:F2} s, width {width:F2} of {opening:F2}, deepest in the frame {inFrame:F4} m, lowest height {lowest:F2}");
            Assert.Greater(through, 0f, "it got through the doorway");
            Assert.LessOrEqual(inFrame, Physics.defaultContactOffset, "and its armour and capsule never went into the posts or the beam");
            Assert.AreEqual(body.Height, lowest, 1e-3f, "it never ducked: nothing of its own was taken for a low ceiling");
            Assert.Less(longestStuck, 1.5f, "without sticking (the door leaves open under its push)");
        }

        // ---------------------------------------------------------------- characters

        [UnityTest]
        public IEnumerator AHitOnTheArmourIsAHitOnTheOni()
        {
            yield return Arena();
            oni.ScriptedPress = Vector3.zero;
            oni.PatrolSpeed = oni.InvestigateSpeed = oni.ChaseSpeed = 0f;
            Place(new Vector3(oni.transform.position.x, 0.02f, oni.transform.position.z), Vector3.forward);
            Vector3 feet = oni.transform.position - Vector3.up * (oni.CurrentHeight * 0.5f);
            rig.Controller.MoveTo(feet + Vector3.forward * 3f);
            rig.transform.rotation = Quaternion.LookRotation(Vector3.back);
            Physics.SyncTransforms();

            float centres = -1f;
            IPhysicalBody other = null;
            Object.FindObjectOfType<CharacterContacts>().Contacted += (a, b, j) =>
            {
                if (centres < 0f)
                {
                    centres = Vector3.Distance(Flat(oni.Rigid.position), Flat(rig.Controller.Rigid.position));
                    other = a is OniController ? b : a;
                }
            };
            input.Current.MoveY = 1f;
            yield return Until(() => centres >= 0f, 4f);
            Assert.GreaterOrEqual(centres, 0f, "the contact was reported");
            Debug.Log($"MEASURE contact at {centres:F3} m between centres; capsules touch at {oni.Body.Radius + rig.Controller.Body.Radius:F2}, armour at {oni.Body.ArmourFront + rig.Controller.Body.Radius:F2}");
            Assert.Greater(centres, oni.Body.Radius + rig.Controller.Body.Radius + 0.03f, "met earlier than the capsules would: it was the armour");
            Assert.AreEqual(oni.Body.ArmourFront + rig.Controller.Body.Radius, centres, 0.06f);
            Assert.AreSame(rig.Controller, other, "and the pair is reported as the two characters");
        }

        [UnityTest]
        public IEnumerator AHeldPlayerStandsAgainstTheArmourNotInIt([Values(OniArchetype.Standard, OniArchetype.Breaker)] OniArchetype kind)
        {
            yield return Arena();
            oni.ApplyArchetype(kind);
            oni.HoldOff(0f);
            oni.PatrolSpeed = oni.InvestigateSpeed = oni.ChaseSpeed = 0f;
            Place(new Vector3(oni.transform.position.x, 0.02f, oni.transform.position.z), Vector3.forward);
            Stand(rig, 1f, 0f);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            float hold = GrabGeometry.HoldDistance(oni.Body, rig.Controller.Body);
            Assert.GreaterOrEqual(hold, oni.Body.ArmourFront + rig.Controller.Body.Radius, "the hold distance clears the plate");
            float deepest = 0f;
            float until = Time.time + 1.5f;
            while (Time.time < until && rig.Grab.IsBusy)
            {
                yield return new WaitForFixedUpdate();
                deepest = Mathf.Max(deepest, Overlap(rig.Controller.Capsule, oni.Armour));
            }

            Debug.Log($"MEASURE hold {kind}: distance {hold:F3} m, player capsule in the armour by at most {deepest:F4} m");
            Assert.LessOrEqual(deepest, Physics.defaultContactOffset, "the held player's capsule is never in the armour");
        }


        /// <summary>
        /// The oni goes by a door post sideways-on: it faces 45 degrees off the way it travels, at a lateral distance where its
        /// capsule alone clears the post by 6 cm. The armour block's corner reaches further than the capsule on that side, so only the
        /// armour meets the post. Run once with the armour (it stops there) and once with a static copy of the box standing in for
        /// plates with no collider: the copy goes well into the post, which is the clipping the armour is there to stop.
        /// </summary>
        [UnityTest]
        public IEnumerator AHeavyOniGoingByAPostSidewaysIsStoppedByTheArmourCornerNotTheCapsule([Values(OniArchetype.Standard, OniArchetype.Breaker)] OniArchetype kind)
        {
            yield return Arena();
            oni.ApplyArchetype(kind);
            // This is about the armour: the hands that come out toward a leaf (the post stands beside one) have their own tests
            // (OniPushDoorPlayTests) and would meet the post first.
            oni.Hands.ForDoors = false;
            BodySpec body = oni.Body;
            List<BoxCollider> frame = FrameOf(door);
            Assert.GreaterOrEqual(frame.Count, 2);
            // The post nearer to the A hinge side, and the lateral axis across it.
            BoxCollider post = frame.Find(b => b.name.StartsWith("DoorPost"));
            Assert.IsNotNull(post, "a post");
            Vector3 lateral = Vector3.Cross(Vector3.up, toward).normalized;
            Vector3 postCentre = Flat(post.bounds.center);
            float side = Mathf.Sign(Vector3.Dot(postCentre - Flat(door.Midpoint), lateral));
            // The post's half extent along the lateral axis (the box may be turned: the doors sit at angles in the honeycomb).
            Vector3 half = Vector3.Scale(post.size, post.transform.lossyScale) * 0.5f;
            float halfAcross = Mathf.Abs(Vector3.Dot(lateral, post.transform.right)) * half.x +
                               Mathf.Abs(Vector3.Dot(lateral, post.transform.up)) * half.y +
                               Mathf.Abs(Vector3.Dot(lateral, post.transform.forward)) * half.z;
            // Facing 45 degrees toward the post: the corner on that side leads.
            Quaternion facing = Quaternion.LookRotation(Quaternion.AngleAxis(side * 45f, Vector3.up) * toward);
            float capsuleClearance = 0.06f;
            // The oni's centre, on the open side of the post, the capsule 6 cm off its face.
            Vector3 pathStart = postCentre - side * lateral * (halfAcross + body.Radius + capsuleClearance) - toward * 3f;
            pathStart.y = 0.02f;
            float reachSideways = body.ArmourHalfWidth * Mathf.Cos(45f * Mathf.Deg2Rad) + body.ArmourFront * Mathf.Sin(45f * Mathf.Deg2Rad);
            Assert.Greater(reachSideways, body.Radius + capsuleClearance + 0.02f, "setup: the leading corner reaches past the capsule's clearance");

            // With the armour. The oni's own logic is off (it would turn the body to face its travel): the body is held at the oblique
            // facing and pushed along with the legs' drive force, up to a walking pace.
            oni.enabled = false;
            Place(pathStart, toward);
            oni.transform.rotation = facing;
            oni.Rigid.rotation = facing;
            Physics.SyncTransforms();
            float with = 0f;
            float capsuleIn = 0f;
            float t0 = Time.time;
            while (Time.time - t0 < 3.5f)
            {
                yield return new WaitForFixedUpdate();
                if (Vector3.Dot(oni.Rigid.linearVelocity, toward) < 1.5f)
                {
                    oni.Rigid.AddForce(toward * body.DriveForce);
                }

                if (Time.time - t0 > 0.1f)
                {
                    with = Mathf.Max(with, Overlap(oni.Armour, post));
                }

                capsuleIn = Mathf.Max(capsuleIn, Overlap(oni.Capsule, post));
            }

            // Without: the same walk, the armour switched off and a static copy of the box standing in for plates with no collider.
            // A static copy of the box that follows the plates' pose each step and touches nothing (it ignores the oni's own colliders).
            GameObject ghost = new GameObject("ArmourWithoutCollider");
            BoxCollider copy = ghost.AddComponent<BoxCollider>();
            copy.size = oni.Armour.size;
            copy.center = oni.Armour.center;
            foreach (Collider own in oni.BodyColliders)
            {
                Physics.IgnoreCollision(copy, own, true);
            }

            oni.Armour.enabled = false;
            Place(pathStart, toward);
            oni.transform.rotation = facing;
            oni.Rigid.rotation = facing;
            Physics.SyncTransforms();
            float without = 0f;
            t0 = Time.time;
            while (Time.time - t0 < 3.5f)
            {
                yield return new WaitForFixedUpdate();
                if (Vector3.Dot(oni.Rigid.linearVelocity, toward) < 1.5f)
                {
                    oni.Rigid.AddForce(toward * body.DriveForce);
                }

                ghost.transform.SetPositionAndRotation(oni.Armour.transform.position, oni.Armour.transform.rotation);
                Physics.SyncTransforms();
                without = Mathf.Max(without, Overlap(copy, post));
            }

            Debug.Log($"MEASURE sideways post {kind}: armour in by {with:F4} m, capsule {capsuleIn:F4}; plates with no collider would be in by {without:F4} m (corner reach {reachSideways:F2} against {body.Radius + capsuleClearance:F2})");
            Assert.LessOrEqual(with, Physics.defaultContactOffset, "with the armour it stays out of the post");
            Assert.Greater(without, 0.05f, "without it the plates are deep in the post");
            Object.Destroy(ghost);
        }

        [UnityTest]
        public IEnumerator AHeldPlayerOffTheForwardAxisStandsAgainstTheArmourCorner([Values(OniArchetype.Standard, OniArchetype.Breaker)] OniArchetype kind)
        {
            yield return Arena();
            oni.ApplyArchetype(kind);
            oni.HoldOff(0f);
            oni.PatrolSpeed = oni.InvestigateSpeed = oni.ChaseSpeed = 0f;
            Place(new Vector3(oni.transform.position.x, 0.02f, oni.transform.position.z), Vector3.forward);
            BodySpec body = oni.Body;
            // Straight at the leading corner of the box: the direction of its front-right corner.
            float angle = Mathf.Atan2(body.ArmourHalfWidth, body.ArmourFront) * Mathf.Rad2Deg;
            Stand(rig, 1.3f, angle);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            float corner = Mathf.Sqrt(body.ArmourHalfWidth * body.ArmourHalfWidth + body.ArmourFront * body.ArmourFront);
            float frontal = GrabGeometry.HoldDistance(body, rig.Controller.Body);
            float expected = Mathf.Max(frontal, corner + rig.Controller.Body.Radius);
            float held = Vector3.Distance(Flat(oni.Rigid.position), Flat(rig.Controller.Rigid.position));
            Debug.Log($"MEASURE corner hold {kind}: at {angle:F1} deg the hold is {held:F3} m, corner {corner:F3} + radius = {corner + rig.Controller.Body.Radius:F3}, frontal {frontal:F3}");
            float deepest = 0f;
            float until = Time.time + 1f;
            while (Time.time < until && rig.Grab.IsBusy)
            {
                yield return new WaitForFixedUpdate();
                deepest = Mathf.Max(deepest, Overlap(rig.Controller.Capsule, oni.Armour));
            }

            Assert.LessOrEqual(deepest, Physics.defaultContactOffset, "the held player's capsule is not in the armour corner");
        }

        // ---------------------------------------------------------------- its own sight

        [UnityTest]
        public IEnumerator AnOnisOwnArmourDoesNotBlockItsSight()
        {
            yield return Arena();
            oni.PatrolSpeed = oni.InvestigateSpeed = oni.ChaseSpeed = 0f;
            Place(new Vector3(oni.transform.position.x, 0.02f, oni.transform.position.z), Vector3.forward);
            Vector3 feet = oni.transform.position - Vector3.up * (oni.CurrentHeight * 0.5f);
            rig.Controller.MoveTo(feet + Vector3.forward * 4f);
            rig.transform.rotation = Quaternion.LookRotation(Vector3.back);
            Physics.SyncTransforms();

            // A line from inside the plates out to the player, the way the eyes' lines run: nothing of the oni's own is in the way.
            Vector3 inside = oni.Armour.transform.TransformPoint(oni.Armour.center);
            Assert.IsTrue(OniController.LinecastIgnoringSelf(oni.transform, inside, rig.Controller.ChestPoint, out RaycastHit hit));
            Assert.AreSame(rig, hit.collider.GetComponentInParent<PlayerRig>(), "the first thing it meets is the player, not the oni's own plates (" + hit.collider.name + ")");
            Assert.IsTrue(oni.EvaluateSight(rig), "and it sees the player straight ahead");
        }
    }
}
