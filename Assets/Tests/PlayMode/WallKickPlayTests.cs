using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Holding the peek key facing a cracked wall kicks it (D-082): one cycle of <see cref="CrackRules.KickSeconds"/> per kick, the blow landing
    /// <see cref="CrackRules.KickHitSeconds"/> into it, from the spot the sole just reaches the wall from (<see cref="CrackRules.KickReach"/>).
    /// </summary>
    public class WallKickPlayTests : GrabArenaTests
    {
        private RoomMap map;
        private PlayerRig player;
        private ScriptedPlayerInput scripted;
        private WallKick kick;

        [TearDown]
        public void KickTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
            Time.timeScale = 1f;
        }

        /// <summary>Floor 3 with every oni off, or with the first one on.</summary>
        private IEnumerator LoadFloor(ulong seed, bool oniOn = false)
        {
            GrayboxBootstrap.StartFloor = 3;
            GrayboxBootstrap.SeedOverride = seed;
            yield return Load(1);
            game = GrayboxGame.Instance;
            map = game.Map;
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            for (int i = 0; i < onis.Length; i++)
            {
                onis[i].gameObject.SetActive(oniOn && i == 0);
            }

            oni = oniOn ? onis[0] : null;
            player = game.Players[0];
            scripted = new ScriptedPlayerInput();
            player.Controller.InputSource = scripted;
            player.Pressure.SetSafeSeconds(100000f);
            kick = player.Kick;
        }

        private ArrangedLayout Layout => (ArrangedLayout)map.Layout;

        private CrackedWall CrackSomeWall()
        {
            foreach (Room room in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                RoomId id = RoomMap.ToId(room);
                for (int e = 0; e < 6; e++)
                {
                    ResolvedEdge edge = Layout.Edges(id)[e];
                    if (edge.State == EdgeState.Wall && edge.Across.HasValue && room.Edges[e] != null && room.Edges[e].Panels != null)
                    {
                        map.RoomDoors.SetCracked(id, e, true);
                        game.Reconfig.SyncCracks();
                        CrackedWall crack = map.Cracks.Single(c => c.Room == room && c.LocalEdge == e);
                        crack.Dock();
                        return crack;
                    }
                }
            }

            Assert.Fail("no wall to crack");
            return null;
        }

        /// <summary>The player stands <paramref name="metres"/> from the plug's middle, on this room's side, turned <paramref name="yawOff"/> degrees off straight at it.</summary>
        private IEnumerator StandAt(CrackedWall crack, float metres, float yawOff = 0f)
        {
            Vector3 at = crack.Midpoint - crack.Normal * metres;
            Teleport(player.Controller, new Vector3(at.x, 0.1f, at.z));
            player.transform.rotation = Quaternion.LookRotation(Quaternion.Euler(0f, yawOff, 0f) * crack.Normal);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
        }

        /// <summary>
        /// The player stands <paramref name="along"/> metres from the wall's face along the facing (the sole just reaches it from
        /// <see cref="CrackRules.KickReach"/>), turned <paramref name="yawOff"/> degrees off straight at it. At an angle the body is moved along the new
        /// facing until it is that far, so the cone is tested on its own.
        /// </summary>
        private IEnumerator StandInReach(CrackedWall crack, float along = -1f, float yawOff = 0f)
        {
            if (along < 0f)
            {
                along = CrackRules.KickReach - CrackRules.KickBand * 0.5f;
            }

            yield return StandAt(crack, 2.5f);
            for (int pass = 0; pass < 2; pass++)
            {
                // Straight at the wall first (so the ray meets it), then turned, moved along the new facing to the same distance.
                Vector3 facing = pass == 0 ? crack.Normal : Quaternion.Euler(0f, yawOff, 0f) * crack.Normal;
                player.transform.rotation = Quaternion.LookRotation(facing);
                if (crack.TryAlong(player.Controller.PhysicalPosition, facing, out float now))
                {
                    Vector3 to = player.Controller.PhysicalPosition + facing * (now - along);
                    Teleport(player.Controller, new Vector3(to.x, 0.1f, to.z));
                    player.transform.rotation = Quaternion.LookRotation(facing);
                }
            }

            Physics.SyncTransforms();
            yield return Seconds(0.3f);
        }

        private void Hold(bool on) => scripted.Current = new PlayerInputFrame { Peek = on };

        private static float OneKick => CrackRules.Damage(CrackRules.KickMomentum);

        [UnityTest]
        public IEnumerator HoldingKicksEveryKickSeconds()
        {
            yield return LoadFloor(51UL);
            CrackedWall crack = CrackSomeWall();
            yield return StandInReach(crack);
            Assert.IsFalse(kick.IsKicking);
            Hold(true);
            yield return Seconds(CrackRules.KickHitSeconds - 0.1f);
            Assert.AreEqual(0, kick.Landed, "the blow is not at the press: the leg has not got there yet");
            yield return Seconds(0.3f);
            Assert.IsTrue(kick.IsKicking);
            Assert.AreEqual(1, kick.Landed, "it lands when the boot is at the wall");
            Assert.AreEqual(1, kick.Cycle);
            if (player.BodyView != null)
            {
                Assert.AreEqual(PlayerBodyView.ArmPose.KickGuard, player.BodyView.Pose, "both fists up while the leg swings");
                Assert.IsTrue(player.BodyView.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName(CrackRules.KickClip) || player.BodyView.GetComponent<Animator>().IsInTransition(0), "the body plays the kick");
            }

            Assert.AreEqual(OneKick, crack.Damage, 1e-3f);
            Assert.That(kick.KickPhase, Is.InRange(0f, 1f));
            yield return Seconds(CrackRules.KickSeconds);
            Assert.AreEqual(2, kick.Landed, "then one every cycle");
            Assert.AreEqual(2, kick.Cycle);
            Assert.AreEqual(2f * OneKick, crack.Damage, 1e-3f);
            Hold(false);
        }

        [UnityTest]
        public IEnumerator FiveKicksBreakTheWallInAboutFiveSeconds()
        {
            yield return LoadFloor(52UL);
            CrackedWall crack = CrackSomeWall();
            RoomId id = RoomMap.ToId(crack.Room);
            int edge = crack.LocalEdge;
            yield return StandInReach(crack);
            Hold(true);
            float start = Time.time;
            yield return Until(() => map.RoomDoors[id, edge] == EdgeDoorKind.Hole, 8f);
            Hold(false);
            float took = Time.time - start;
            Assert.AreEqual(EdgeDoorKind.Hole, map.RoomDoors[id, edge]);
            Assert.AreEqual(CrackRules.KickHitSeconds + 4 * CrackRules.KickSeconds, took, 0.3f, "the fifth blow, the first being a hit time in");
            Assert.AreEqual(5, kick.Landed);
            yield return null;
            Assert.IsFalse(kick.IsKicking, "the wall is gone, so is the kick");
        }

        [UnityTest]
        public IEnumerator LettingGoStopsAndKeepsTheDamage()
        {
            yield return LoadFloor(53UL);
            CrackedWall crack = CrackSomeWall();
            yield return StandInReach(crack);
            Hold(true);
            yield return Seconds(CrackRules.KickHitSeconds + 0.3f);
            Hold(false);
            yield return Seconds(0.2f);
            Assert.IsFalse(kick.IsKicking);
            Assert.AreEqual(0f, kick.KickPhase);
            Assert.AreEqual(OneKick, crack.Damage, 1e-3f, "what it took stays");
            // A swing let go just before its blow is lost, not remembered: held again, the next blow is a whole hit time away.
            Hold(true);
            yield return Seconds(CrackRules.KickHitSeconds * 0.9f);
            Hold(false);
            yield return Seconds(0.1f);
            Hold(true);
            yield return Seconds(CrackRules.KickHitSeconds * 0.6f);
            Assert.AreEqual(1, kick.Landed);
            Hold(false);
        }

        [UnityTest]
        public IEnumerator TooCloseTheBodyBacksOffToTheSpotTheSoleReachesFromThenKicks()
        {
            yield return LoadFloor(61UL);
            CrackedWall crack = CrackSomeWall();
            yield return StandInReach(crack, 0.55f);
            Vector3 from = player.Controller.PhysicalPosition;
            Hold(true);
            yield return Seconds(0.2f);
            Assert.IsFalse(kick.IsKicking, "no leg swings at a wall 55 cm away");
            Assert.AreEqual(0, kick.Landed);
            Assert.Less(Vector3.Dot(player.Controller.PhysicalPosition - from, player.transform.forward), -0.01f, "the body is going backwards");
            yield return Until(() => kick.IsKicking, 3f);
            Assert.IsTrue(kick.IsKicking, "it kicks once it is at the spot");
            Assert.IsTrue(crack.TryAlong(player.Controller.PhysicalPosition, player.transform.forward, out float along));
            Assert.That(along, Is.InRange(CrackRules.KickReach - CrackRules.KickBand - 0.04f, CrackRules.KickReach + 0.01f), "the sole just reaches the wall");
            Assert.AreEqual(0, kick.Landed);
            yield return Seconds(CrackRules.KickHitSeconds + 0.2f);
            Assert.AreEqual(1, kick.Landed);
            Hold(false);
        }

        [UnityTest]
        public IEnumerator AnItemInTheRightHandCanStayWhileTheOtherArmGuards()
        {
            yield return LoadFloor(64UL);
            CrackedWall crack = CrackSomeWall();
            player.Inventory.Slots[0] = PickupType.TacticalFlashlight;
            yield return StandInReach(crack);
            if (player.BodyView == null)
            {
                Assert.Ignore("no body model in this run");
            }

            Hold(true);
            yield return Seconds(0.6f);
            Assert.IsTrue(kick.IsKicking);
            Assert.AreEqual(PlayerBodyView.ArmPose.KickGuard, player.BodyView.Pose, "by default the guard takes both hands and the item is put away");
            PlayerBodyView.KickGuardOverItem = false;
            yield return Seconds(0.6f);
            PlayerBodyView.KickGuardOverItem = true;
            Assert.AreEqual(PlayerBodyView.ArmPose.Flashlight, player.BodyView.Pose, "with the item kept the right hand holds the torch");
            Hold(false);
        }

        [UnityTest]
        public IEnumerator TheTorchIsPutAwayAndDarkWhileKicking()
        {
            yield return LoadFloor(64UL);
            CrackedWall crack = CrackSomeWall();
            player.Inventory.Slots[0] = PickupType.TacticalFlashlight;
            yield return StandInReach(crack);
            Light torch = player.GetComponentsInChildren<Light>(true).First(l => l.name == "TacticalFlashlightSpot");
            yield return Seconds(0.2f);
            Assert.IsFalse(torch.enabled, "the lamp starts off (B-037, the user's pick, 2026-11-09)");
            player.Flashlight.Toggle();
            yield return Seconds(0.2f);
            Assert.IsTrue(torch.enabled, "lit before the kicking");
            Hold(true);
            yield return Seconds(0.6f);
            Assert.IsTrue(kick.IsKicking);
            Assert.IsFalse(torch.enabled, "put away while both fists guard (the user's pick, 2026-11-08)");
            Hold(false);
            yield return Until(() => !kick.IsKicking, 3f);
            yield return Seconds(0.1f);
            Assert.IsTrue(torch.enabled, "lit again once the kicking stops");
        }

        [UnityTest]
        public IEnumerator ALittleTooFarTheBodyStepsInToTheSpot()
        {
            yield return LoadFloor(63UL);
            CrackedWall crack = CrackSomeWall();
            yield return StandInReach(crack, CrackRules.KickReach + 0.08f);
            Hold(true);
            yield return Until(() => kick.IsKicking, 3f);
            Assert.IsTrue(kick.IsKicking);
            Assert.IsTrue(crack.TryAlong(player.Controller.PhysicalPosition, player.transform.forward, out float along));
            Assert.That(along, Is.InRange(CrackRules.KickReach - CrackRules.KickBand - 0.02f, CrackRules.KickReach + 0.01f));
            yield return Seconds(CrackRules.KickHitSeconds + 0.2f);
            Assert.AreEqual(1, kick.Landed);
            Hold(false);
        }

        [UnityTest]
        public IEnumerator WithSomethingBehindItTheBodyKicksFromWhereItStands()
        {
            yield return LoadFloor(62UL);
            CrackedWall crack = CrackSomeWall();
            yield return StandInReach(crack, 0.55f);
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.transform.localScale = new Vector3(3f, 3f, 0.5f);
            block.transform.position = player.Controller.PhysicalPosition - player.transform.forward * 0.55f + Vector3.up * 1.5f;
            block.transform.rotation = player.transform.rotation;
            Physics.SyncTransforms();
            Hold(true);
            yield return Until(() => kick.IsKicking, 3f);
            Assert.IsTrue(kick.IsKicking, "it gives up backing off and swings the leg");
            yield return Until(() => kick.Landed >= 1, 2f);
            Assert.AreEqual(1, kick.Landed);
            Hold(false);
            Object.Destroy(block);
        }

        [UnityTest]
        public IEnumerator EveryKickIsANoiseAnOniHears()
        {
            yield return LoadFloor(54UL);
            CrackedWall crack = CrackSomeWall();
            ResolvedEdge across = Layout.Edges(RoomMap.ToId(crack.Room))[crack.LocalEdge];
            yield return StandInReach(crack);
            int before = map.NoiseLog.TotalAdded;
            Hold(true);
            yield return Until(() => kick.Landed >= 1, CrackRules.KickSeconds * 2f);
            Hold(false);
            Assert.AreEqual(1, kick.Landed);
            Assert.AreEqual(1, map.NoiseLog.TotalAdded - before);
            DoorNoiseLog.Entry entry = map.NoiseLog.Entries[map.NoiseLog.Entries.Count - 1];
            Assert.AreEqual(CrackRules.KickLoudness, entry.Loudness, 1e-4f);
            Assert.AreSame(player.Controller, entry.Source);
            CollectionAssert.AreEquivalent(new[] { RoomMap.ToId(crack.Room), across.Across.Value }, new[] { entry.RoomA, entry.RoomB });

            // An oni listening in the room across hears it, as it hears any door.
            List<DoorNoise> heard = new List<DoorNoise>();
            map.NoiseLog.Collect(crack.Midpoint + crack.Normal * 3f, null, heard);
            Assert.AreEqual(1, heard.Count);
            Assert.AreEqual(CrackRules.KickLoudness, heard[0].Loudness, 1e-4f);
            Assert.Less(heard[0].Distance, 4f);
        }

        [UnityTest]
        public IEnumerator APatrollingOniAcrossTheWallTurnsToTheNoise()
        {
            yield return LoadFloor(55UL, true);
            CrackedWall crack = CrackSomeWall();
            ResolvedEdge across = Layout.Edges(RoomMap.ToId(crack.Room))[crack.LocalEdge];
            Room other = map.Get(across.Across.Value);
            yield return StandInReach(crack);
            // The oni walks its patrol in the room across, 4 m from the wall, away from the player.
            Vector3 spot = crack.Midpoint + crack.Normal * 4f;
            oni.transform.rotation = Quaternion.LookRotation(crack.Normal);
            oni.MoveTo(new Vector3(spot.x, oni.CurrentHeight * 0.5f + 0.05f, spot.z));
            Physics.SyncTransforms();
            yield return Seconds(0.5f);
            Assert.AreEqual(OniState.Patrol, oni.State);
            Hold(true);
            yield return Seconds(CrackRules.KickSeconds * 1.5f);
            Hold(false);
            yield return Seconds(0.3f);
            Assert.AreEqual(OniState.Investigate, oni.State, "the kick was heard through the wall");
        }

        [UnityTest]
        public IEnumerator FacingADoorThePeekStillWins()
        {
            yield return LoadFloor(56UL);
            CrackedWall crack = CrackSomeWall();
            // A door in play, and the player at it: the cracked wall's plug is moved to stand a short way in front, in reach, as a test arrangement.
            Door door = map.Doors.First(d => d.Kind == DoorKind.StandardSwing);
            Vector3 normal = door.Normal;
            Vector3 stand = door.Midpoint - normal * 1.0f;
            stand.y = 0.1f;
            RoomEdgePanels panels = crack.Room.Edges[crack.LocalEdge].Panels;
            Vector3 shift = (door.Midpoint - normal * 0.5f) - panels.transform.TransformPoint(panels.ClosedMidLocal);
            shift.y = 0f;
            foreach (BoxCollider box in panels.Colliders)
            {
                box.transform.position += shift;
            }

            Teleport(player.Controller, stand);
            player.transform.rotation = Quaternion.LookRotation(normal);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            Assert.IsNotNull(player.Peek.FindDoor(), "a door is in reach");
            Assert.IsTrue(map.CrackNear(player.Controller.PhysicalPosition, normal, CrackRules.KickReach) != null, "and so is the cracked wall");
            Hold(true);
            yield return Seconds(CrackRules.KickSeconds * 2.2f);
            Assert.IsTrue(player.Peek.IsPeeking || player.Peek.IsSteppingIn, "the key held the door");
            Assert.AreEqual(0, kick.Landed);
            Assert.AreEqual(0f, crack.Damage);
            Hold(false);
        }

        [UnityTest]
        public IEnumerator TooFarOrFacingAwayDoesNothing()
        {
            yield return LoadFloor(57UL);
            CrackedWall crack = CrackSomeWall();
            Hold(true);
            yield return StandInReach(crack, CrackRules.KickReach + CrackRules.KickStepIn + 0.2f);
            yield return Seconds(CrackRules.KickSeconds * 1.5f);
            Assert.AreEqual(0, kick.Landed, "too far: the sole does not reach it");
            Assert.IsFalse(kick.IsKicking);
            yield return StandInReach(crack, -1f, 180f);
            yield return Seconds(CrackRules.KickSeconds * 1.5f);
            Assert.AreEqual(0, kick.Landed, "facing away");
            yield return StandInReach(crack, -1f, CrackRules.KickAngleDegrees + 15f);
            yield return Seconds(CrackRules.KickSeconds * 1.5f);
            Assert.AreEqual(0, kick.Landed, "turned too far to the side");
            yield return StandInReach(crack, -1f, CrackRules.KickAngleDegrees - 15f);
            yield return Seconds(CrackRules.KickHitSeconds + 0.4f);
            Assert.AreEqual(1, kick.Landed, "inside the cone it kicks");
            Hold(false);
        }

        [UnityTest]
        public IEnumerator GrabbedOrKnockedDownStopsTheKick()
        {
            yield return LoadFloor(58UL, true);
            CrackedWall crack = CrackSomeWall();
            yield return StandInReach(crack);
            oni.transform.rotation = Quaternion.LookRotation(-crack.Normal);
            Vector3 beside = player.Controller.PhysicalPosition - crack.Normal * 1.0f;
            oni.MoveTo(new Vector3(beside.x, oni.CurrentHeight * 0.5f + 0.05f, beside.z));
            Physics.SyncTransforms();
            Hold(true);
            yield return Seconds(CrackRules.KickSeconds * 0.5f);
            Assert.IsTrue(kick.IsKicking);
            Assert.IsTrue(player.Grab.Begin(oni, 0f), "the oni takes hold");
            yield return Seconds(0.2f);
            Assert.IsFalse(kick.IsKicking, "held, the leg comes down");
            float damage = crack.Damage;
            yield return Seconds(CrackRules.KickSeconds * 1.5f);
            Assert.AreEqual(damage, crack.Damage, "and nothing lands while it is held");
            Hold(false);
        }

        [UnityTest]
        public IEnumerator TheRoomsMovingStopsTheKick()
        {
            yield return LoadFloor(59UL);
            CrackedWall crack = CrackSomeWall();
            yield return StandInReach(crack);
            Hold(true);
            yield return Seconds(CrackRules.KickHitSeconds + 0.3f);
            Assert.AreEqual(1, kick.Landed);
            game.Reconfig.TriggerNow();
            yield return Seconds(0.3f);
            Assert.AreNotEqual(ReconfigPhase.Idle, game.Reconfig.Phase);
            Assert.IsFalse(kick.IsKicking, "no kicking while the floor moves");
            yield return Seconds(CrackRules.KickSeconds * 1.5f);
            Assert.AreEqual(1, kick.Landed);
            Assert.AreEqual(OneKick, crack.Damage, 1e-3f, "the progress is kept");
            Hold(false);
        }

        [UnityTest]
        public IEnumerator ObservingOrOutCannotKick()
        {
            yield return LoadFloor(60UL, true);
            CrackedWall crack = CrackSomeWall();
            yield return StandInReach(crack);
            Hold(true);
            player.GetComponent<OniObserver>().Cycle();
            Assert.IsTrue(player.Observing);
            yield return Seconds(CrackRules.KickSeconds * 1.5f);
            Assert.AreEqual(0, kick.Landed, "watching an oni through its eyes");
            player.GetComponent<OniObserver>().Cycle();
            Assert.IsFalse(player.Observing);
            player.SetOut();
            yield return Seconds(CrackRules.KickSeconds * 1.5f);
            Assert.AreEqual(0, kick.Landed, "out of the round");
            Assert.AreEqual(0f, crack.Damage);
        }
    }
}
