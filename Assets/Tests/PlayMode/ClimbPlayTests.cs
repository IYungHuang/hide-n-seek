using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Pulling up onto a block the jump does not clear (<see cref="ClimbRules"/>; the user's pick, 2026-11-04).</summary>
    public class ClimbPlayTests : GrabArenaTests
    {
        private static readonly Vector3 At = new Vector3(1000f, 0f, 1000f);
        private PlayerRig rig;
        private ScriptedPlayerInput input;

        private IEnumerator Arena()
        {
            yield return Load(1);
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.gameObject.SetActive(false);
            }

            GrayboxGame game = GrayboxGame.Instance;
            game.Run.MarkGrabbed();
            rig = game.Players[0];
            rig.Pressure.SetSafeSeconds(100000f);
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = At + Vector3.down * 0.5f;
            ground.transform.localScale = new Vector3(60f, 1f, 60f);
            rig.Controller.MoveTo(At);
            rig.Controller.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.2f);
        }

        private static GameObject Block(float height, float distance = 2.5f)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Block";
            box.transform.localScale = new Vector3(3f, height, 3f);
            box.transform.position = At + new Vector3(0f, height * 0.5f, distance + 1.5f);
            Physics.SyncTransforms();
            return box;
        }

        /// <summary>Runs at the block, jumps a little in front of it, keeps pressing, and gives the climb time to finish.</summary>
        private IEnumerator RunAndJump(float input01 = 1f, float jumpAt = 1.6f)
        {
            input.Current.MoveY = input01;
            float start = Time.time;
            while (rig.Controller.PhysicalPosition.z < At.z + jumpAt && Time.time - start < 3f)
            {
                yield return null;
            }

            input.Current.Jump = true;
            yield return new WaitForFixedUpdate();
            yield return null;
            input.Current.Jump = false;
            // Pressing on until the climb is over; further on the body would walk across the block and off it.
            start = Time.time;
            bool climbed = false;
            while (Time.time - start < 2f && !(climbed && !rig.Controller.Climb.IsClimbing))
            {
                climbed |= rig.Controller.Climb.IsClimbing;
                yield return null;
            }

            input.Current.MoveY = 0f;
            yield return new WaitForSeconds(0.8f);
        }

        [UnityTest]
        public IEnumerator AWalkingJumpPullsUpOntoTheCrate()
        {
            yield return Arena();
            Block(PropShapes.CrateSize);
            yield return RunAndJump(0.5f);
            Assert.AreEqual(PropShapes.CrateSize, rig.Controller.PhysicalPosition.y, 0.05f, "on top of the crate");
            Assert.IsFalse(rig.Controller.Climb.IsClimbing);
        }

        [UnityTest]
        public IEnumerator ARunningJumpPullsUpOntoTheCrateToo()
        {
            yield return Arena();
            Block(PropShapes.CrateSize);
            yield return RunAndJump(1f, 1.2f);
            Assert.AreEqual(PropShapes.CrateSize, rig.Controller.PhysicalPosition.y, 0.05f, "on top of the crate");
        }

        [UnityTest]
        public IEnumerator AJumpFromBesideTheCrateTakesTheEdge()
        {
            yield return Arena();
            Block(PropShapes.CrateSize, 0.3f);
            yield return null;
            input.Current.MoveY = 0.5f;
            input.Current.Jump = true;
            yield return new WaitForFixedUpdate();
            yield return null;
            input.Current.Jump = false;
            yield return new WaitForSeconds(2f);
            input.Current.MoveY = 0f;
            Assert.AreEqual(PropShapes.CrateSize, rig.Controller.PhysicalPosition.y, 0.05f, "on top of the crate");
        }

        [UnityTest]
        public IEnumerator AHigherBlockIsOutOfReach()
        {
            yield return Arena();
            Block(1.4f);
            yield return RunAndJump(0.5f);
            Assert.Less(rig.Controller.PhysicalPosition.y, 0.1f, "still on the floor");
        }

        [UnityTest]
        public IEnumerator ALooseBlockIsNotAnEdge()
        {
            yield return Arena();
            GameObject box = Block(PropShapes.CrateSize);
            Rigidbody body = box.AddComponent<Rigidbody>();
            body.mass = 300f;
            bool climbed = false;
            input.Current.MoveY = 0.5f;
            float start = Time.time;
            while (rig.Controller.PhysicalPosition.z < At.z + 1.6f && Time.time - start < 3f)
            {
                yield return null;
            }

            input.Current.Jump = true;
            yield return new WaitForFixedUpdate();
            yield return null;
            input.Current.Jump = false;
            start = Time.time;
            while (Time.time - start < 2f)
            {
                climbed |= rig.Controller.Climb.IsClimbing;
                yield return null;
            }

            Assert.IsFalse(climbed);
        }

        [UnityTest]
        public IEnumerator NoRoomOnTopIsNoClimb()
        {
            yield return Arena();
            Block(PropShapes.CrateSize);
            GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.transform.localScale = new Vector3(3f, 0.2f, 3f);
            roof.transform.position = At + new Vector3(0f, PropShapes.CrateSize + 0.6f, 4f);
            Physics.SyncTransforms();
            yield return RunAndJump(0.5f);
            Assert.Less(rig.Controller.PhysicalPosition.y, 0.1f, "still on the floor");
        }

        [UnityTest]
        public IEnumerator AJumpStraightUpTakesNoEdge()
        {
            yield return Arena();
            Block(PropShapes.CrateSize, 0.3f);
            yield return null;
            input.Current.Jump = true;
            yield return new WaitForFixedUpdate();
            yield return null;
            input.Current.Jump = false;
            yield return new WaitForSeconds(1.5f);
            Assert.Less(rig.Controller.PhysicalPosition.y, 0.1f, "came straight down");
        }

        [UnityTest]
        public IEnumerator AfterTheClimbTheBodyStandsAndCanWalkOff()
        {
            yield return Arena();
            Block(PropShapes.CrateSize);
            yield return RunAndJump(0.5f);
            Assert.AreEqual(Posture.Stand, rig.Controller.Posture, "stands up on top");
            input.Current.MoveY = 1f;
            yield return new WaitForSeconds(2.5f);
            Assert.Less(rig.Controller.PhysicalPosition.y, 0.1f, "walked off the far side");
            Assert.Greater(rig.Controller.PhysicalPosition.y, -0.02f, "and stands on the floor, not in it");
            Assert.IsTrue(rig.Controller.Rigid.useGravity);
        }

        private IEnumerator CrateAndOni(int which, Vector3 oniOffset)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            yield return Load(1);
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxGame game = GrayboxGame.Instance;
            game.Run.MarkGrabbed();
            rig = game.Players[0];
            rig.Pressure.SetSafeSeconds(100000f);
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            OniController oni = game.Onis[which];
            foreach (OniController each in game.Onis)
            {
                each.gameObject.SetActive(each == oni);
            }

            Room room = game.Map.Nearest(rig.Controller.PhysicalPosition);
            GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.transform.localScale = Vector3.one * PropShapes.CrateSize;
            crate.transform.position = room.Center + Vector3.up * PropShapes.CrateSize * 0.5f;
            rig.Controller.MoveTo(room.Center + Vector3.up * (PropShapes.CrateSize + 0.02f));
            oni.MoveTo(room.Center + oniOffset + Vector3.up * (oni.Body.Height * 0.5f + 0.05f));
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            rig.Grab.Begin(oni, 0f);
        }

        [UnityTest]
        public IEnumerator AnOniHaulsTheBodyOffTheCrate([Values(0, 1)] int which)
        {
            yield return CrateAndOni(which, new Vector3(1.3f, 0f, 0f));
            OniController oni = rig.Grab.GrabbedBy;
            Assert.IsTrue(rig.Grab.IsPullingDown, "taken from up on the crate");
            float progress = rig.Grab.Struggle.Progress;
            input.Current.MoveX = -1f;
            float start = Time.time;
            while (rig.Grab.IsPullingDown && Time.time - start < 2.5f)
            {
                Assert.AreEqual(progress, rig.Grab.Struggle.Progress, 1e-4f, "no struggle on the way down");
                yield return null;
            }

            Assert.IsFalse(rig.Grab.IsPullingDown);
            Assert.IsTrue(rig.Grab.IsHolding, "still held, on the floor");
            Assert.Less(rig.Controller.PhysicalPosition.y, 0.1f, "on the floor");
            Debug.Log($"HAUL {oni.Archetype}: {Time.time - start:F2} s, flat {Vector3.Distance(new Vector3(oni.PhysicalPosition.x, 0f, oni.PhysicalPosition.z), new Vector3(rig.Controller.PhysicalPosition.x, 0f, rig.Controller.PhysicalPosition.z)):F2} m");
            float grounded = Time.time;
            while (Time.time - grounded < 0.5f && rig.Grab.IsHolding)
            {
                yield return null;
            }

            Assert.Greater(rig.Grab.Struggle != null ? rig.Grab.Struggle.Progress : 1f, progress, "the struggle runs now");
        }

        [UnityTest]
        public IEnumerator WithAWallBehindItTheHandLetsGo()
        {
            yield return CrateAndOni(1, new Vector3(1.3f, 0f, 0f));
            OniController oni = rig.Grab.GrabbedBy;
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.localScale = new Vector3(0.3f, 4f, 6f);
            wall.transform.position = oni.PhysicalPosition + new Vector3(oni.Body.Radius + 0.2f, 0f, 0f);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(2.4f);
            Assert.IsFalse(rig.Grab.IsPullingDown);
            Assert.Greater(rig.Controller.PhysicalPosition.y, 1f, "still up on the crate");
        }

        /// <summary>Diagnostic: can each oni take a player standing on the crate? Logs the first touch and how close it got.</summary>
        [UnityTest]
        public IEnumerator AnOniBesideTheCrateTakesHoldOfSomeoneStandingOnIt([Values(OniArchetype.Breaker, OniArchetype.Stalker)] OniArchetype kind)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            yield return Load(1);
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxGame game = GrayboxGame.Instance;
            game.Run.MarkGrabbed();
            rig = game.Players[0];
            rig.Pressure.SetSafeSeconds(100000f);
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            OniController oni = null;
            foreach (OniController each in game.Onis)
            {
                each.gameObject.SetActive(oni == null && each.Archetype == kind);
                if (each.gameObject.activeSelf)
                {
                    oni = each;
                }
            }

            Room room = game.Map.Nearest(rig.Controller.PhysicalPosition);
            GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.transform.localScale = Vector3.one * PropShapes.CrateSize;
            crate.transform.position = room.Center + Vector3.up * PropShapes.CrateSize * 0.5f;
            rig.Controller.MoveTo(room.Center + Vector3.up * (PropShapes.CrateSize + 0.02f));
            // Already standing at the crate, facing the body on it: no closing speed to carry the hand there (the user's recording, 2026-11-06).
            float beside = PropShapes.CrateSize * 0.5f + oni.Body.ClearanceRadius(0f, PropShapes.CrateSize, false) + 0.03f;
            oni.MoveTo(room.Center + new Vector3(beside, oni.Body.Height * 0.5f + 0.05f, 0f));
            oni.transform.rotation = Quaternion.LookRotation(Vector3.left);
            oni.Rigid.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            float hp = rig.Health.CurrentHealth;
            float start = Time.time;
            while (Time.time - start < 6f && !rig.Grab.IsBusy)
            {
                yield return null;
            }

            Debug.Log($"CRATEGRAB {kind} after {Time.time - start:F1} s busy {rig.Grab.IsBusy} hp {hp} -> {rig.Health.CurrentHealth} flat {new Vector2(oni.PhysicalPosition.x - room.Center.x, oni.PhysicalPosition.z - room.Center.z).magnitude:F2}");
            Assert.IsTrue(rig.Grab.IsBusy, "a hand that reaches a body on the crate takes hold of it, it does not only graze");
            Assert.Greater(rig.Health.CurrentHealth, hp - 10f, "not chipped away on the way");
            Object.Destroy(crate);
        }

        [UnityTest, Explicit]
        public IEnumerator WhatAnOniDoesToSomeoneOnTheCrate([Values(0, 1)] int which, [Values(false, true)] bool crouched)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            yield return Load(1);
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxGame game = GrayboxGame.Instance;
            game.Run.MarkGrabbed();
            rig = game.Players[0];
            rig.Pressure.SetSafeSeconds(100000f);
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            OniController oni = game.Onis[which];
            foreach (OniController each in game.Onis)
            {
                each.gameObject.SetActive(each == oni);
            }

            Room room = game.Map.Nearest(rig.Controller.PhysicalPosition);
            GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.transform.localScale = Vector3.one * PropShapes.CrateSize;
            crate.transform.position = room.Center + Vector3.up * PropShapes.CrateSize * 0.5f;
            rig.Controller.MoveTo(room.Center + Vector3.up * (PropShapes.CrateSize + 0.02f));
            if (crouched)
            {
                rig.Controller.PostureState.Set(Posture.Crouch);
            }

            oni.MoveTo(room.Center + new Vector3(3.5f, oni.Body.Height * 0.5f + 0.05f, 0f));
            Physics.SyncTransforms();
            float hp = rig.Health.CurrentHealth;
            float closest = float.MaxValue;
            string first = "nothing";
            float start = Time.time;
            while (Time.time - start < 15f)
            {
                Vector3 d = oni.PhysicalPosition - rig.Controller.PhysicalPosition;
                d.y = 0f;
                closest = Mathf.Min(closest, d.magnitude);
                if (first == "nothing" && rig.Grab.IsBusy)
                {
                    first = $"grabbed at {Time.time - start:F1} s";
                }
                else if (first == "nothing" && rig.Health.CurrentHealth < hp)
                {
                    first = $"hit at {Time.time - start:F1} s";
                }

                yield return null;
            }

            Debug.Log($"ONCRATE {oni.Archetype} crouched {crouched}: {first}; closest {closest:F2} m; state {oni.State}; player y {rig.Controller.PhysicalPosition.y:F2}; hp {rig.Health.CurrentHealth}");
        }

        [UnityTest]
        public IEnumerator HandsOffGivesTheBodyBackToGravity()
        {
            yield return Arena();
            Block(PropShapes.CrateSize);
            input.Current.MoveY = 0.5f;
            float start = Time.time;
            while (rig.Controller.PhysicalPosition.z < At.z + 1.6f && Time.time - start < 3f)
            {
                yield return null;
            }

            input.Current.Jump = true;
            yield return new WaitForFixedUpdate();
            yield return null;
            input.Current.Jump = false;
            start = Time.time;
            while (!rig.Controller.Climb.IsClimbing && Time.time - start < 2f)
            {
                yield return null;
            }

            Assert.IsTrue(rig.Controller.Climb.IsClimbing, "it started");
            rig.Controller.Climb.Cancel();
            input.Current.MoveY = 0f;
            yield return new WaitForSeconds(1.5f);
            Assert.Less(rig.Controller.PhysicalPosition.y, 0.1f, "fell back down");
        }
    }
}
