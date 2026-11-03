using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// The player is a rigidbody (D-061): the legs are a force, gravity and every contact are PhysX's. Expectations come from
    /// the mechanics (BodyMotion integration, the classical collision with the stated restitution, ballistic rise), never from a feel.
    /// </summary>
    public class RigidPlayerPlayTests : GrabArenaTests
    {
        private const float Step = 0.02f;

        /// <summary>The players alone in the spawn room: every oni is switched off, the floor is clear.</summary>
        protected IEnumerator OpenArena(int players = 1)
        {
            yield return Load(players);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                each.gameObject.SetActive(false);
            }

            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            game.Run.MarkGrabbed();
            yield return Fixed(15);
        }

        protected static IEnumerator Fixed(int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                yield return new WaitForFixedUpdate();
            }
        }

        protected static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>
        /// Walking or sprinting onto a 0.33 m kerb (the fallen door frame's bars) lifts the body onto it and no higher: the
        /// legs give at most sqrt(2 g h), whose coast tops out on the edge (RigidCharacter.StepUp). It used to leave at
        /// rise * speed / radius, 3.3 m/s at a walk, and sail half a metre over the kerb.
        /// </summary>
        [UnityTest]
        public IEnumerator SteppingOntoAKerbLiftsTheBodyOnlyOntoIt([Values(false, true)] bool sprint)
        {
            yield return OpenArena();
            PlayerController player = rig.Controller;
            const float kerb = 0.33f;
            Vector3 spawn = game.SpawnPosition;
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.transform.position = new Vector3(spawn.x, kerb * 0.5f, spawn.z + 1.5f);
            block.transform.localScale = new Vector3(2f, kerb, 1.5f);
            player.MoveTo(new Vector3(spawn.x, 0.02f, spawn.z - 2f));
            player.transform.rotation = Quaternion.identity;
            yield return Fixed(10);
            Assert.Less(player.Rigid.position.y, 0.05f, "setup: on the floor");

            input.Current.MoveY = 1f;
            input.Current.Sprint = sprint;
            float highest = 0f;
            bool on = false;
            for (int i = 0; i < 100; i++)
            {
                yield return new WaitForFixedUpdate();
                float feet = RigidCharacter.Feet(player.Rigid, player.Capsule).y;
                highest = Mathf.Max(highest, feet);
                on |= feet > kerb - 0.03f && player.Rigid.position.z > block.transform.position.z - 0.75f;
                if (player.Rigid.position.z > block.transform.position.z)
                {
                    break;
                }
            }

            Object.Destroy(block);
            Debug.Log($"KERB sprint={sprint} highest={highest}");
            Assert.IsTrue(on, "the body steps up onto the kerb");
            Assert.LessOrEqual(highest, kerb + 0.03f, "and rises no higher than the kerb");
        }

        [UnityTest]
        public IEnumerator APlayerReachesRunSpeedLikeBodyMotionSays()
        {
            yield return OpenArena();
            PlayerController player = rig.Controller;
            player.transform.rotation = Quaternion.identity;
            Assert.Less(player.PlanarVelocity.magnitude, 0.01f, "at rest");
            input.Current.MoveY = 1f;

            // Fixed steps since the legs first pushed; 25 steps = 0.5 s of BodyMotion integration at dt 0.02.
            int steps = 0;
            float speedAtHalfSecond = 0f;
            for (int i = 0; i < 200 && steps < 25; i++)
            {
                yield return new WaitForFixedUpdate();
                if (player.PlanarVelocity.magnitude > 0.01f)
                {
                    steps++;
                    speedAtHalfSecond = player.PlanarVelocity.magnitude;
                }
            }

            Planar v = default;
            for (int i = 0; i < 25; i++)
            {
                v = BodyMotion.Step(v, new Planar(0f, player.RunSpeed), player.Body.Mass, player.Body.DriveForce, player.Body.BrakeForce, Step);
            }

            Debug.Log($"MEASURE run speed after 25 steps {speedAtHalfSecond:F3} expected {v.Length:F3}");
            Assert.AreEqual(v.Length, speedAtHalfSecond, v.Length * 0.05f);
            Assert.AreEqual(3.0f, v.Length, 0.01f, "420 N on 70 kg is 6 m/s2: 3 m/s after half a second");
        }

        [UnityTest]
        public IEnumerator APlayerStaysOnTheFloorAndJumps()
        {
            yield return OpenArena();
            PlayerController player = rig.Controller;
            float floorY = player.Rigid.position.y;
            yield return Fixed(50);
            Assert.AreEqual(floorY, player.Rigid.position.y, 0.01f, "standing, the feet stay on the floor");
            Assert.IsTrue(player.IsGrounded);

            input.Current.Jump = true;
            float apex = floorY;
            bool leftTheGround = false;
            for (int i = 0; i < 80; i++)
            {
                yield return new WaitForFixedUpdate();
                apex = Mathf.Max(apex, player.Rigid.position.y);
                leftTheGround |= !player.IsGrounded;
            }

            Assert.IsTrue(leftTheGround);

            // Take-off at v0 = sqrt(2 g h); the engine integrates v then x each 0.02 s step, so the highest sample is
            // dt * (N v0 - g dt N (N + 1) / 2) with N = floor(v0 / (g dt)) steps going up.
            float g = -Physics.gravity.y;
            float v0 = Mathf.Sqrt(2f * g * player.JumpHeight);
            int n = Mathf.FloorToInt(v0 / (g * Step));
            float expected = Step * (n * v0 - g * Step * n * (n + 1) / 2f);
            Debug.Log($"MEASURE jump apex {apex - floorY:F4} expected {expected:F4} (JumpHeight {player.JumpHeight})");
            Assert.AreEqual(expected, apex - floorY, 0.02f);
            Assert.AreEqual(player.JumpHeight, apex - floorY, player.JumpHeight * 0.05f);
            Assert.IsTrue(player.IsGrounded, "and it comes back down");
        }

        [UnityTest]
        public IEnumerator TwoPlayersPushEachOther()
        {
            yield return OpenArena(2);
            PlayerRig a = game.Players[0];
            PlayerRig b = game.Players[1];
            ScriptedPlayerInput inputB = new ScriptedPlayerInput();
            b.Controller.InputSource = inputB;
            Vector3 centre = a.Spawn;
            a.Controller.Teleport(centre + new Vector3(0f, 0f, -1.5f));
            b.Controller.Teleport(centre);
            a.transform.rotation = Quaternion.identity;
            b.transform.rotation = Quaternion.LookRotation(Vector3.back);
            Physics.SyncTransforms();
            yield return Fixed(10);

            // A runs at B (who stands): carrying the run speed, legs steady, so the legs add nothing before the hit.
            input.Current.MoveY = 1f;
            a.Controller.TakeImpulse(Vector3.forward * (a.Controller.Body.Mass * a.Controller.RunSpeed), null);
            Vector3 beforeA = Vector3.zero;
            Vector3 beforeB = Vector3.zero;
            Vector3 afterA = Vector3.zero;
            Vector3 afterB = Vector3.zero;
            bool hit = false;
            Object.FindObjectOfType<CharacterContacts>().Contacted += (p, q, j) =>
            {
                if (hit)
                {
                    return;
                }

                hit = true;
                afterA = a.Controller.Rigid.linearVelocity;
                afterB = b.Controller.Rigid.linearVelocity;
            };

            for (int i = 0; i < 100 && !hit; i++)
            {
                beforeA = a.Controller.Rigid.linearVelocity;
                beforeB = b.Controller.Rigid.linearVelocity;
                yield return new WaitForFixedUpdate();
            }

            Assert.IsTrue(hit, "they met");
            Debug.Log($"MEASURE two players before A {beforeA.z:F3} B {beforeB.z:F3} after A {afterA.z:F3} B {afterB.z:F3}");
            ImpulseResult result = ContactImpulse.Resolve(
                new Planar(beforeA.x, beforeA.z), a.Controller.Body, new Planar(beforeB.x, beforeB.z), b.Controller.Body, new Planar(0f, 1f));
            Assert.Greater(result.Impulse, 0f);
            float mass = a.Controller.Body.Mass;
            float expectedA = beforeA.z - result.Impulse / mass;
            float expectedB = beforeB.z + result.Impulse / mass;
            Assert.AreEqual(expectedA, afterA.z, Mathf.Abs(expectedA - beforeA.z) * 0.15f, "A slows by the collision solution (e = 0.2)");
            Assert.AreEqual(expectedB, afterB.z, Mathf.Abs(expectedB) * 0.15f, "B is pushed on by the collision solution");
            Assert.AreEqual(0.4f * beforeA.z - 0f, expectedA, 0.05f, "equal masses, e 0.2: A keeps (1 - e) / 2 of the speed");
        }

        [UnityTest]
        public IEnumerator APlayerDoesNotJitterInACorner()
        {
            yield return OpenArena();
            PlayerController player = rig.Controller;
            Vector3 centre = rig.Spawn + Vector3.up * 0.9f;

            // The corner is the direction in which the wall is furthest from the room's middle.
            float far = 0f;
            Vector3 corner = Vector3.forward;
            for (float angle = 0f; angle < 360f; angle += 5f)
            {
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                if (Physics.Raycast(centre, dir, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore) && hit.distance > far)
                {
                    far = hit.distance;
                    corner = dir;
                }
            }

            player.Teleport(rig.Spawn + corner * (far - 1.5f));
            player.transform.rotation = Quaternion.LookRotation(corner);
            Physics.SyncTransforms();
            yield return Fixed(10);

            input.Current.MoveY = 1f;
            yield return Fixed(100); // 2 s of leaning on the corner
            Vector3 min = player.Rigid.position;
            Vector3 max = min;
            for (int i = 0; i < 50; i++)
            {
                yield return new WaitForFixedUpdate();
                Vector3 p = player.Rigid.position;
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }

            Debug.Log($"MEASURE corner span {max - min} vel {player.PlanarVelocity.magnitude}");
            Assert.Less(max.x - min.x, 0.005f);
            Assert.Less(max.z - min.z, 0.005f);
            Assert.Less(max.y - min.y, 0.005f);
            Assert.Less(player.PlanarVelocity.magnitude, 0.05f, "stopped by the walls");

            // Not through the wall: every wall within a radius of the body is outside it (no penetration).
            Vector3 chest = player.transform.position + Vector3.up * 0.9f;
            for (float angle = 0f; angle < 360f; angle += 15f)
            {
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                if (Physics.Raycast(chest + dir * (player.Body.Radius - 0.05f), dir, out RaycastHit hit, 1f, ~0, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<PlayerController>() == null)
                {
                    Assert.GreaterOrEqual(hit.distance + player.Body.Radius - 0.05f, player.Body.Radius - 0.02f, "wall at " + angle);
                }
            }
        }

        [UnityTest]
        public IEnumerator PauseFreezesTheBody()
        {
            yield return OpenArena();
            PlayerController player = rig.Controller;
            player.transform.rotation = Quaternion.identity;
            input.Current.MoveY = 1f;
            yield return Fixed(40);
            Vector3 velocity = player.Rigid.linearVelocity;
            Vector3 position = player.Rigid.position;
            Assert.Greater(velocity.magnitude, 1.5f);

            game.TogglePause();
            float until = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.AreEqual(position, player.Rigid.position, "no motion while paused");
            Assert.AreEqual(velocity, player.Rigid.linearVelocity, "and no force builds up");

            game.TogglePause();
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(velocity.z, player.Rigid.linearVelocity.z, 0.15f, "the first step after the pause continues the run");
        }

        [UnityTest]
        public IEnumerator CrouchUnderALowCeilingDoesNotPopUp()
        {
            yield return OpenArena();
            PlayerController player = rig.Controller;
            input.Current.Crouch = true;
            yield return Seconds(0.6f);
            Assert.AreEqual(Posture.Crouch, player.Posture);
            float feetY = player.Rigid.position.y;

            // A ceiling 1.2 m above the floor appears over the crouching player.
            GameObject ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceiling.transform.position = new Vector3(player.transform.position.x, feetY + 1.2f + 0.15f, player.transform.position.z);
            ceiling.transform.localScale = new Vector3(4f, 0.3f, 4f);
            Physics.SyncTransforms();

            input.Current.Crouch = true; // toggle: try to stand
            yield return Seconds(1.0f);
            Assert.LessOrEqual(player.Capsule.bounds.max.y, feetY + 1.2f + 0.02f, "the body stays under the ceiling");
            Assert.AreEqual(feetY, player.Rigid.position.y, 0.01f, "and was not lifted");
            Object.Destroy(ceiling);
        }

        /// <summary>
        /// Measurement for the report: the arms come out inside a prop the body already stands against (0.4 m from a 15 kg crate,
        /// walking into it). How hard is the body thrown back, how far does the crate go? Run by name.
        /// </summary>
        [UnityTest]
        [Explicit("measurement: arms coming out inside a prop")]
        public IEnumerator HandsComingOutInsideAProp()
        {
            yield return OpenArena();
            PlayerController player = rig.Controller;
            Vector3 at = rig.Spawn + new Vector3(2f, 0f, 0f);
            GameObject root = GrayboxProps.Spawn(PropKind.SmallCrate, at + Vector3.forward * (0.4f + 0.35f + PropShapes.SmallCrateHalfZ), false, game.Map, null);
            PhysicalProp crate = root.GetComponent<PhysicalProp>();
            player.MoveTo(at + Vector3.up * 0.02f);
            player.transform.rotation = Quaternion.identity;
            yield return Fixed(10);
            Vector3 crateStart = crate.transform.position;
            float fastestBack = 0f;
            float fastestCrate = 0f;
            input.Current.MoveY = 1f;
            for (int i = 0; i < 15; i++)
            {
                yield return new WaitForFixedUpdate();
                fastestBack = Mathf.Max(fastestBack, -player.Rigid.linearVelocity.z);
                fastestCrate = Mathf.Max(fastestCrate, crate.Body.linearVelocity.magnitude);
            }

            Debug.Log($"MEASURE hands inside a prop: fastest backward speed {fastestBack:F2} m/s, fastest crate {fastestCrate:F2} m/s, crate moved {(crate.transform.position - crateStart).magnitude:F3} m in 0.3 s");
            Assert.Pass();
        }
    }
}
