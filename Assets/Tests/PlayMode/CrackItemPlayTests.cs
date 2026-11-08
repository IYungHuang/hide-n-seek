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
    /// The crowbar and the breach gel (D-082): a crowbar pries a cracked wall open in three pries, quieter and faster than a kick, and is not used up;
    /// a charge sticks only to a crack, goes off after its fuse whether or not the one who put it there is still near, hurts what stands close and
    /// only pushes an oni. Both come only on floors that move.
    /// </summary>
    public class CrackItemPlayTests : GrabArenaTests
    {
        private RoomMap map;
        private PlayerRig player;
        private ScriptedPlayerInput scripted;

        [TearDown]
        public void ItemsTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
            Time.timeScale = 1f;
        }

        private IEnumerator LoadFloor(ulong seed, bool oniOn = false, int floor = 3)
        {
            GrayboxBootstrap.StartFloor = floor;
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

        /// <summary>The player stands <paramref name="along"/> metres from the wall's face along the facing, straight at it.</summary>
        private IEnumerator StandAlong(CrackedWall crack, float along)
        {
            Vector3 at = crack.Midpoint - crack.Normal * 2.5f;
            Teleport(player.Controller, new Vector3(at.x, 0.1f, at.z));
            player.transform.rotation = Quaternion.LookRotation(crack.Normal);
            Physics.SyncTransforms();
            Assert.IsTrue(crack.TryAlong(player.Controller.PhysicalPosition, crack.Normal, out float now));
            Vector3 to = player.Controller.PhysicalPosition + crack.Normal * (now - along);
            Teleport(player.Controller, new Vector3(to.x, 0.1f, to.z));
            player.transform.rotation = Quaternion.LookRotation(crack.Normal);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
        }

        private void Hold(bool on) => scripted.Current = new PlayerInputFrame { Peek = on };

        /// <summary>Uses the gel in the hand facing a crack and waits for the placing to be over: the charge is on the wall, armed, and the body stands again.</summary>
        private IEnumerator PlaceGel()
        {
            scripted.Current = new PlayerInputFrame { UseItem = true };
            yield return null;
            yield return null;
            scripted.Current = default;
            Assert.IsTrue(player.Gel.IsPlacing, "the use starts the placing");
            yield return Until(() => !player.Gel.IsPlacing, CrackRules.GelClipSeconds + AlignAllowance);
            Assert.AreEqual(1, BreachGel.All.Count, "the charge is on the wall");
            Assert.IsTrue(BreachGel.All[0].Armed, "armed by the end of the placing");
        }

        /// <summary>Turning square and walking to the spot take at most this long (s) before the squat starts.</summary>
        private const float AlignAllowance = 2.5f;

        private float PryAlong => CrackRules.PryReach(player.Controller.Body.ArmsFront) - CrackRules.KickBand * 0.5f;

        [UnityTest]
        public IEnumerator TheCrowbarBreaksFasterAndQuieter()
        {
            yield return LoadFloor(51UL);
            CrackedWall crack = CrackSomeWall();
            player.Inventory.TryEquip(PickupType.Crowbar);
            yield return StandAlong(crack, PryAlong);

            int before = map.NoiseLog.TotalAdded;
            var loudness = new List<float>();
            int seen = before;
            Hold(true);
            float start = Time.time;
            while (map.Cracks.Contains(crack) && Time.time - start < 6f)
            {
                yield return null;
                foreach (DoorNoiseLog.Entry entry in map.NoiseLog.Entries)
                {
                    if (entry.Id > seen)
                    {
                        loudness.Add(entry.Loudness);
                        seen = (int)entry.Id;
                    }
                }
            }

            float took = Time.time - start;
            Hold(false);
            Assert.IsFalse(map.Cracks.Contains(crack), "three pries break the wall");
            Assert.AreEqual(3, player.Kick.Landed);
            Assert.Less(took, CrackRules.PryHitSeconds + 2f * CrackRules.PrySeconds + 0.5f, "3 pries of 0.8 s, not 5 kicks of 1.2 s");
            Assert.Less(took, CrackRules.KickHitSeconds + 4f * CrackRules.KickSeconds, "faster than kicking it down");
            Assert.GreaterOrEqual(loudness.Count, 3);
            Assert.AreEqual(CrackRules.PryLoudness, loudness[0], 1e-4f);
            Assert.AreEqual(CrackRules.PryLoudness, loudness[1], 1e-4f);
            Assert.Less(CrackRules.PryLoudness, CrackRules.KickLoudness, "quieter than a kick");
            Assert.AreEqual(PickupType.Crowbar, player.Inventory.Slot, "a crowbar is not used up");
        }

        /// <summary>
        /// The look of a pry (the user's rejection of the squeezed drag clip, 2026-11-08): both hands are on the bar (<see cref="PlayerBodyView.HandMode.Pry"/>, the two authored
        /// takes), the bar is laid between the fists and at the blow its chisel is in the wall in front of the body, in the seam when the body faces the wall's middle.
        /// </summary>
        [UnityTest]
        public IEnumerator ThePryPutsTheChiselInTheSeamAtTheBlowWithBothHandsOnTheBar()
        {
            GrayboxBootstrap.BodiesEnabled = true;
            yield return LoadFloor(51UL);
            CrackedWall crack = CrackSomeWall();
            player.Inventory.TryEquip(PickupType.Crowbar);
            yield return StandAlong(crack, PryAlong);
            PlayerBodyView view = player.BodyView;
            if (view == null)
            {
                Assert.Ignore("no body model in this run");
            }

            Hold(true);
            float start = Time.time;
            yield return Until(() => player.Kick.IsPrying && view.PryBlend > 0.995f && view.HasPryChisel, 3f);
            Assert.IsTrue(player.Kick.IsPrying, "the crowbar pries");
            Assert.AreEqual(PlayerBodyView.HandMode.Pry, view.Mode, "the hands are on the bar, not the drag's");
            Assert.AreEqual(PlayerBodyView.ArmPose.PryInsert, view.Pose);
            Assert.AreEqual(1f, view.BothPoseWeight, 1e-3f, "both arms are in the pose by the blow");
            Assert.IsFalse(view.GetComponent<Animator>().GetBool("Dragging"), "the legs just stand: the pull clip is not played any more");
            Assert.IsTrue(view.HasPryChisel);
            Assert.IsTrue(player.Kick.TryPryTip(out Vector3 tip));
            Vector3 tangent = Vector3.Cross(Vector3.up, crack.Normal).normalized;
            float lateral = Vector3.Dot(view.PryChisel - crack.Midpoint, tangent);
            Debug.Log($"PRYBLOW chisel {view.PryChisel} tip {tip} to the tip {(view.PryChisel - tip).magnitude * 100f:F1} cm, from the seam across the wall {lateral * 100f:F1} cm, height {view.PryChisel.y - player.transform.position.y:F2} m");
            Assert.Less(Vector3.Distance(view.PryChisel, tip), 0.03f, "the chisel stands on the wall in front of the body");
            Assert.Less(Mathf.Abs(lateral), 0.03f, "facing the wall's middle, in the seam between its two panels");
            Assert.AreEqual(1.30f, view.PryChisel.y - player.transform.position.y, 0.05f, "chest to shoulder height");
            Hold(false);
            GrayboxBootstrap.BodiesEnabled = true;
        }

        [UnityTest]
        public IEnumerator TheGelGoesOffAfterItsFuseAndThePlayerCanWalkAway()
        {
            yield return LoadFloor(52UL);
            CrackedWall crack = CrackSomeWall();
            player.Inventory.TryEquip(PickupType.BreachGel);
            yield return StandAlong(crack, 0.55f);

            BreachGel gel = null;
            yield return PlaceGel();
            gel = BreachGel.All[0];
            Assert.AreEqual(PickupType.None, player.Inventory.Slot, "it is used up once stuck");
            int noiseBefore = map.NoiseLog.TotalAdded;

            // Walks away backwards, out of the blast, during the fuse (the squat is over by now; the fuse has about 1.7 s to run).
            scripted.Current = new PlayerInputFrame { MoveY = -1f };
            yield return Until(() => gel.Remaining < 1f, CrackRules.GelFuseSeconds + 1f);
            Assert.IsTrue(map.Cracks.Contains(crack), "not yet");
            Assert.IsFalse(gel.HasGoneOff);
            scripted.Current = default;
            int hp = player.Health.CurrentHealth;
            yield return Until(() => !map.Cracks.Contains(crack), 3f);
            Assert.IsFalse(map.Cracks.Contains(crack), "the wall is gone");
            Assert.AreEqual(0, BreachGel.All.Count);
            Assert.AreEqual(1, map.NoiseLog.TotalAdded - noiseBefore, "one noise: the wall's break");
            Assert.AreEqual(CrackRules.GelLoudness, map.NoiseLog.Entries.Last().Loudness, 1e-4f);
            Assert.AreEqual(hp, player.Health.CurrentHealth, "out of the blast, unhurt");
        }

        [UnityTest]
        public IEnumerator TheGelHurtsWhoeverStaysClose()
        {
            yield return LoadFloor(53UL);
            CrackedWall crack = CrackSomeWall();
            player.Inventory.TryEquip(PickupType.BreachGel);
            yield return StandAlong(crack, 0.55f);
            yield return PlaceGel();
            Assert.AreEqual(1, BreachGel.All.Count);
            int hp = player.Health.CurrentHealth;
            scripted.Current = default;
            yield return Until(() => BreachGel.All.Count == 0, CrackRules.GelFuseSeconds + 1f);
            yield return Seconds(0.2f);
            Assert.Less(player.Health.CurrentHealth, hp, "next to the charge it hurts");

            // The same blow at the edge of the radius is the lightest tier, and beyond it nothing.
            DamageEvent edge = BlastRules.Blow(CrackRules.GelBlastRadius * 0.9f, CrackRules.GelBlastRadius, "t");
            DamageEvent centre = BlastRules.Blow(0.1f, CrackRules.GelBlastRadius, "t");
            Assert.AreEqual(DamageTier.Hit, edge.Tier);
            Assert.AreEqual(DamageTier.Slam, centre.Tier);
            Assert.Greater(centre.Amount, edge.Amount);
            Assert.AreEqual(DamageTier.Fixed, BlastRules.Blow(CrackRules.GelBlastRadius + 0.1f, CrackRules.GelBlastRadius, "t").Tier);
        }

        [UnityTest]
        public IEnumerator TheGelBlastPushesAnOniWithoutStunningItAndItHearsIt()
        {
            yield return LoadFloor(54UL, oniOn: true);
            CrackedWall crack = CrackSomeWall();
            player.Inventory.TryEquip(PickupType.BreachGel);
            yield return StandAlong(crack, 0.55f);
            yield return PlaceGel();
            BreachGel gel = BreachGel.All.Single();
            Vector3 stuck = gel.StuckAt;
            Vector3 beside = stuck + crack.Normal * 1.2f;
            // The player steps out of the blast; the oni walks about during the fuse, so it is put beside the charge just before it goes off.
            Teleport(player.Controller, new Vector3(stuck.x, 0.1f, stuck.z) + crack.Normal * 5f);
            scripted.Current = default;
            yield return Until(() => gel.Remaining < 0.15f, CrackRules.GelFuseSeconds + 1f);
            oni.MoveTo(new Vector3(beside.x, oni.CurrentHeight * 0.5f + 0.05f, beside.z));
            Physics.SyncTransforms();
            float fastest = 0f;
            float end = Time.time + 1f;
            while (Time.time < end)
            {
                yield return null;
                fastest = Mathf.Max(fastest, oni.Rigid.linearVelocity.magnitude);
            }

            Assert.IsFalse(oni.IsStunned, "pushed, not stunned");
            Assert.Greater(fastest, 0.3f, "the blast moved it");
        }

        [UnityTest]
        public IEnumerator TheGelOnlySticksToACrack()
        {
            yield return LoadFloor(55UL);
            CrackedWall crack = CrackSomeWall();
            player.Inventory.TryEquip(PickupType.BreachGel);

            // Too far from a crack: not consumed.
            yield return StandAlong(crack, 3f);
            scripted.Current = new PlayerInputFrame { UseItem = true };
            yield return null;
            yield return null;
            Assert.AreEqual(0, BreachGel.All.Count);
            Assert.AreEqual(PickupType.BreachGel, player.Inventory.Slot);

            // Close, but turned away: not consumed.
            yield return StandAlong(crack, 0.55f);
            player.transform.rotation = Quaternion.LookRotation(-crack.Normal);
            Physics.SyncTransforms();
            yield return null;
            scripted.Current = new PlayerInputFrame { UseItem = true };
            yield return null;
            yield return null;
            Assert.AreEqual(0, BreachGel.All.Count);
            Assert.AreEqual(PickupType.BreachGel, player.Inventory.Slot);

            // Facing a wall that is not cracked: not consumed.
            crack.Break();
            yield return null;
            Room other = Object.FindObjectsOfType<Room>().First();
            Teleport(player.Controller, new Vector3(other.Center.x, 0.1f, other.Center.z));
            yield return null;
            scripted.Current = new PlayerInputFrame { UseItem = true };
            yield return null;
            yield return null;
            Assert.AreEqual(0, BreachGel.All.Count);
            Assert.AreEqual(PickupType.BreachGel, player.Inventory.Slot);
        }

        private void Use()
        {
            scripted.Current = new PlayerInputFrame { UseItem = true };
        }

        private IEnumerator UseOnce()
        {
            Use();
            yield return null;
            yield return null;
            scripted.Current = default;
        }

        private void FaceOffNormal(CrackedWall crack, float degrees)
        {
            // The body faces the wall: along the wall's normal, which points away from the player (the stick point's own normal points back at them).
            player.transform.rotation = Quaternion.LookRotation(Quaternion.Euler(0f, degrees, 0f) * crack.Normal);
            Physics.SyncTransforms();
        }

        /// <summary>The fuse does not run until the left hand has drawn the ring (0.75 s after the press), and runs from then.</summary>
        [UnityTest]
        public IEnumerator TheFuseDoesNotRunBeforeThePullAndDoesAfter()
        {
            yield return LoadFloor(56UL);
            CrackedWall crack = CrackSomeWall();
            player.Inventory.TryEquip(PickupType.BreachGel);
            yield return StandAlong(crack, 0.55f);
            yield return UseOnce();
            Assert.AreEqual(0, BreachGel.All.Count, "nothing is on the wall while the body is still squatting down");
            Assert.AreEqual(PickupType.BreachGel, player.Inventory.Slot, "the item stays in the belt until the press");
            yield return Until(() => BreachGel.All.Count == 1, CrackRules.GelClipSeconds + AlignAllowance);
            BreachGel gel = BreachGel.All.Single();
            float pressedAt = Time.time;
            Assert.AreEqual(PickupType.None, player.Inventory.Slot, "the press takes it from the belt");
            Assert.IsFalse(gel.Armed, "on the wall, not yet armed");
            yield return Seconds(0.5f);
            Assert.IsFalse(gel.Armed);
            Assert.AreEqual(CrackRules.GelFuseSeconds, gel.Remaining, 1e-4f, "the fuse has not run");
            yield return Until(() => gel.Armed, 1f);
            float armedAfter = Time.time - pressedAt;
            Assert.IsTrue(gel.Armed, "the ring is drawn");
            Assert.AreEqual(CrackRules.GelArmSeconds - CrackRules.GelPressSeconds, armedAfter, 0.12f, "0.75 s after the press");
            float at = gel.Remaining;
            yield return Seconds(0.4f);
            Assert.Less(gel.Remaining, at - 0.3f, "the fuse runs now");
        }

        /// <summary>Broken off before the press the item stays in the belt and nothing is on the wall; after it the charge stays and is armed at once.</summary>
        [UnityTest]
        public IEnumerator CancelBeforeThePressKeepsTheItemAndAfterItArmsTheGel()
        {
            yield return LoadFloor(57UL);
            CrackedWall crack = CrackSomeWall();
            player.Inventory.TryEquip(PickupType.BreachGel);
            yield return StandAlong(crack, 0.55f);
            yield return UseOnce();
            yield return Until(() => player.Gel.IsSquatting, AlignAllowance);
            yield return Seconds(0.2f);
            Assert.IsTrue(player.Gel.IsSquatting);
            Assert.IsFalse(player.Gel.Pressed);
            player.Gel.Cancel();
            yield return Seconds(0.3f);
            Assert.IsFalse(player.Gel.IsPlacing);
            Assert.AreEqual(0, BreachGel.All.Count, "nothing on the wall");
            Assert.AreEqual(PickupType.BreachGel, player.Inventory.Slot, "the item stays in the belt");

            // Again, broken off after the press (the body stands side-on after the first try: face the wall again, as a player would to use it).
            FaceOffNormal(crack, 0f);
            yield return Seconds(0.1f);
            yield return UseOnce();
            yield return Until(() => BreachGel.All.Count == 1, CrackRules.GelClipSeconds + AlignAllowance);
            BreachGel gel = BreachGel.All.Single();
            Assert.IsFalse(gel.Armed);
            player.Gel.Cancel();
            Assert.IsTrue(gel.Armed, "the ring went with the hand: armed at once");
            Assert.AreEqual(PickupType.None, player.Inventory.Slot);
            Assert.IsFalse(player.Gel.IsPlacing);
            yield return Until(() => BreachGel.All.Count == 0, CrackRules.GelFuseSeconds + 1f);
            Assert.AreEqual(0, BreachGel.All.Count, "it goes off");
        }

        /// <summary>Going out (grabbed, knocked down, observing and the rest take the same cancel) before the press leaves the belt as it was.</summary>
        [UnityTest]
        public IEnumerator BeingPutOutBreaksThePlacingOff()
        {
            yield return LoadFloor(58UL);
            CrackedWall crack = CrackSomeWall();
            player.Inventory.TryEquip(PickupType.BreachGel);
            yield return StandAlong(crack, 0.55f);
            yield return UseOnce();
            yield return Until(() => player.Gel.IsSquatting, AlignAllowance);
            Assert.IsTrue(player.Gel.IsSquatting);
            player.SetOut();
            yield return null;
            Assert.IsFalse(player.Gel.IsPlacing);
            Assert.AreEqual(0, BreachGel.All.Count);
        }

        /// <summary>Within 30 degrees of straight at the wall the gel goes on (the body turns square first); 40 degrees off it is refused and stays in the belt.</summary>
        [UnityTest]
        public IEnumerator FacingFortyDegreesOffRefusesAndTwentyAccepts()
        {
            yield return LoadFloor(59UL);
            CrackedWall crack = CrackSomeWall();
            player.Inventory.TryEquip(PickupType.BreachGel);
            yield return StandAlong(crack, 0.55f);
            FaceOffNormal(crack, 40f);
            yield return null;
            Assert.IsFalse(player.Kick.TryStickGel(out _, out _, out _, out _), "40 degrees off the normal");
            yield return UseOnce();
            Assert.IsFalse(player.Gel.IsPlacing);
            Assert.AreEqual(PickupType.BreachGel, player.Inventory.Slot);
            Assert.AreEqual(0, BreachGel.All.Count);

            FaceOffNormal(crack, 20f);
            yield return null;
            Assert.IsTrue(player.Kick.TryStickGel(out _, out _, out _, out _), "20 degrees off the normal");
            yield return UseOnce();
            Assert.IsTrue(player.Gel.IsPlacing);
            yield return Until(() => player.Gel.IsSquatting, AlignAllowance);
            Assert.IsTrue(player.Gel.IsSquatting);
            // Side-on: the wall on the body's right, GelSideDegrees off straight ahead (the clip's own trunk turn and head turn come on top, in the look).
            Vector3 toWall = Quaternion.Euler(0f, -CrackRules.GelSideDegrees, 0f) * crack.Normal;
            Assert.Less(Vector3.Angle(player.transform.forward, toWall), 3.5f, "turned side-on to the wall before it kneels");
            Assert.AreEqual(CrackRules.GelSideDegrees, Vector3.Angle(player.transform.forward, crack.Normal), 3.5f, "the wall is 45 degrees off straight ahead");
            Assert.IsTrue(crack.TryAlong(player.Controller.PhysicalPosition, crack.Normal, out float along));
            GelHipsPath.At(0f, out float fwd0, out float left0);
            Vector3 start = player.transform.rotation * new Vector3(-left0, 0f, fwd0);
            float expected = CrackRules.GelStandAt + Vector3.Dot(start, -crack.Normal);
            Assert.AreEqual(expected, along, CrackRules.GelStandBand + 0.02f, "stood where the clip's first hips put the hold GelStandAt from the wall");
        }

        /// <summary>The body holds still while it places: no walking, no turning with the mouse, no jumping.</summary>
        [UnityTest]
        public IEnumerator TheBodyHoldsStillWhilePlacing()
        {
            yield return LoadFloor(61UL);
            CrackedWall crack = CrackSomeWall();
            player.Inventory.TryEquip(PickupType.BreachGel);
            yield return StandAlong(crack, 0.55f);
            yield return UseOnce();
            yield return Until(() => player.Gel.IsSquatting, AlignAllowance);
            yield return Seconds(0.2f);
            Vector3 where = player.Controller.PhysicalPosition;
            Quaternion facing = player.transform.rotation;
            float t0 = player.Gel.Seconds;
            scripted.Current = new PlayerInputFrame { MoveX = 1f, MoveY = 1f, LookX = 8f, Jump = true, Sprint = true };
            float until = Time.time + 1.0f;
            while (Time.time < until && player.Gel.IsSquatting && player.Gel.Seconds < CrackRules.GelRiseAtSeconds - 0.1f)
            {
                yield return null;
            }

            // The capsule goes where the clip's hips go (that is all it does): the keys change nothing.
            float t1 = player.Gel.Seconds;
            GelHipsPath.At(t0, out float f0, out float l0);
            GelHipsPath.At(t1, out float f1, out float l1);
            Vector3 expected = facing * new Vector3(-(l1 - l0), 0f, f1 - f0);
            Vector3 moved = Vector3.ProjectOnPlane(player.Controller.PhysicalPosition - where, Vector3.up);
            Assert.Less((moved - expected).magnitude, 0.06f, $"moved {moved} expected {expected}: did not walk");
            Assert.Less(Quaternion.Angle(facing, player.transform.rotation), 0.5f, "did not turn");
            scripted.Current = default;
            yield return Until(() => !player.Gel.IsPlacing, CrackRules.GelClipSeconds);
            Assert.IsFalse(player.Gel.IsPlacing);
            // Free again.
            scripted.Current = new PlayerInputFrame { MoveY = 1f };
            Vector3 after = player.Controller.PhysicalPosition;
            yield return Seconds(0.4f);
            Assert.Greater(Vector3.Distance(after, player.Controller.PhysicalPosition), 0.1f, "walks again once it has stood up");
            scripted.Current = default;
        }

        /// <summary>The capsule follows the clip's hips through the rise (a velocity, like the climb): nothing glides back at the end and the body ends where the clip's last frame has it.</summary>
        [UnityTest]
        public IEnumerator TheCapsuleFollowsTheHipsThroughTheRiseAndStaysClearOfTheWall()
        {
            yield return LoadFloor(62UL);
            CrackedWall crack = CrackSomeWall();
            player.Inventory.TryEquip(PickupType.BreachGel);
            yield return StandAlong(crack, 0.55f);
            yield return UseOnce();
            yield return Until(() => player.Gel.IsSquatting && player.Gel.Seconds > CrackRules.GelDownSeconds + 0.3f, AlignAllowance + 2f);
            Quaternion facing = player.transform.rotation;
            float tHold = player.Gel.Seconds;
            Vector3 hold = player.Controller.PhysicalPosition;
            float nearest = float.MaxValue;
            while (player.Gel.IsPlacing)
            {
                yield return null;
                if (crack.TryAlong(player.Controller.PhysicalPosition, crack.Normal, out float a))
                {
                    nearest = Mathf.Min(nearest, a);
                }
            }

            GelHipsPath.At(tHold, out float f0, out float l0);
            GelHipsPath.At(CrackRules.GelClipSeconds, out float f1, out float l1);
            Vector3 expected = facing * new Vector3(-(l1 - l0), 0f, f1 - f0);
            Vector3 moved = Vector3.ProjectOnPlane(player.Controller.PhysicalPosition - hold, Vector3.up);
            Assert.Less((moved - expected).magnitude, 0.08f, $"moved {moved} expected {expected}");
            Assert.Greater(moved.magnitude, 0.1f, "the rise carries the hips about 0.2 m: the capsule goes with them");
            Assert.Greater(nearest, player.Controller.Body.Radius - 0.02f, "never into the wall");
            yield return Seconds(0.3f);
            Assert.Less(Vector3.ProjectOnPlane(player.Controller.PhysicalPosition - (hold + moved), Vector3.up).magnitude, 0.08f, "nothing glides back once the clip is over");
        }

        [UnityTest]
        public IEnumerator ItemsOnlyAppearOnFloorsThatMove()
        {
            bool Has() => Object.FindObjectsOfType<PickupItem>().Any(p => p.Type == PickupType.Crowbar || p.Type == PickupType.BreachGel);
            foreach (int floor in new[] { 1, 2 })
            {
                for (ulong seed = 60; seed < 63; seed++)
                {
                    yield return LoadFloor(seed, false, floor);
                    Assert.IsFalse(Has(), $"floor {floor} seed {seed} does not move its rooms");
                }
            }

            bool found = false;
            for (ulong seed = 60; seed < 76 && !found; seed++)
            {
                yield return LoadFloor(seed, false, 3);
                found = Has();
            }

            Assert.IsTrue(found, "floor 3 has them in its mix");
        }
    }
}
