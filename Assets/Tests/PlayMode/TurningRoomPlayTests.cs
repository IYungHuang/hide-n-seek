using System.Collections;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>A room that turns about its middle (moving rooms, D-080) and everything on it: bodies, props, a carried crate, its doors.</summary>
    public class TurningRoomPlayTests : PropArenaTests
    {
        private RoomPlatform platform;
        private Room spawnRoom;

        [TearDown]
        public void TurningTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
        }

        private IEnumerator OnFloor(int floor, bool keepOni = false)
        {
            GrayboxBootstrap.StartFloor = floor;
            yield return PropArena(1, keepOni);
            spawnRoom = null;
            foreach (Room room in Object.FindObjectsOfType<Room>())
            {
                if (spawnRoom == null || Vector3.Distance(room.Center, game.SpawnPosition) < Vector3.Distance(spawnRoom.Center, game.SpawnPosition))
                {
                    spawnRoom = room;
                }
            }

            platform = spawnRoom.Platform;
        }

        /// <summary>A place in the spawn room: <paramref name="distance"/> metres from the middle toward the corner at 30 degrees (clear of the doors).</summary>
        private Vector3 TowardTheCorner(float distance)
        {
            Vector3 dir = new Vector3(Mathf.Cos(30f * Mathf.Deg2Rad), 0f, Mathf.Sin(30f * Mathf.Deg2Rad));
            return platform.Home + dir * distance;
        }

        /// <summary>Turns the platform from where it is by <paramref name="degrees"/> (Unity's yaw) over <paramref name="seconds"/> the way a room moves (ReconfigRules.Travel01).</summary>
        private IEnumerator Turn(float degrees, float seconds, System.Action each = null)
        {
            float from = platform.Yaw;
            float dt = Time.fixedDeltaTime;
            for (float t = dt; t < seconds + dt * 0.5f; t += dt)
            {
                platform.MoveTo(Vector3.zero, from + degrees * ReconfigRules.Travel01(t, seconds));
                each?.Invoke();
                yield return new WaitForFixedUpdate();
            }

            platform.MoveTo(Vector3.zero, from + degrees);
            yield return new WaitForFixedUpdate();
        }

        private Vector3 InTheRoom(Vector3 world) => platform.ToLocal(world);

        [UnityTest]
        public IEnumerator SomeoneStandingOnATurningRoomStaysOnItsSpot()
        {
            yield return OnFloor(3);
            Vector3 at = TowardTheCorner(4f);
            Teleport(rig.Controller, new Vector3(at.x, 0.05f, at.z));
            Physics.SyncTransforms();
            yield return Seconds(0.6f);
            Vector3 before = InTheRoom(rig.Controller.PhysicalPosition);
            float facing = rig.transform.eulerAngles.y;
            yield return Turn(-60f, 6f);
            yield return Seconds(0.6f);
            Assert.AreEqual(-60f, platform.Yaw, 0.01f);
            Assert.Less(Vector3.Distance(before, InTheRoom(rig.Controller.PhysicalPosition)), 0.3f, "the player kept its place in the room");
            Assert.AreEqual(-60f, Mathf.DeltaAngle(facing, rig.transform.eulerAngles.y), 5f, "and turned with it");
        }

        [UnityTest]
        public IEnumerator ACrateRidesByFriction()
        {
            yield return OnFloor(3);
            Vector3 at = TowardTheCorner(3f);
            PhysicalProp crate = SpawnProp(PropKind.SmallCrate, at);
            yield return Settled(crate, 3f);
            Vector3 before = InTheRoom(crate.Body.position);
            yield return Turn(-60f, 6f);
            yield return Seconds(0.5f);
            Assert.Less(Vector3.Distance(before, InTheRoom(crate.Body.position)), 0.5f, "the crate kept its place in the room");
        }

        [UnityTest]
        public IEnumerator ACarriedCrateRidesATurningRoom()
        {
            yield return OnFloor(3);
            Vector3 at = TowardTheCorner(2.5f);
            Teleport(rig.Controller, new Vector3(at.x, 0.05f, at.z));
            rig.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            Physics.SyncTransforms();
            PhysicalProp crate = SpawnProp(PropKind.SmallCrate, at + Vector3.forward * 0.6f);
            yield return Seconds(1f);
            input.Current.GripHeld = true;
            yield return Seconds(LiftRules.StandSeconds + 0.3f);
            Assert.AreEqual(GripMode.Carry, rig.Grip.Mode);
            yield return Turn(-60f, 6f);
            yield return Seconds(0.5f);
            Assert.AreEqual(GripMode.Carry, rig.Grip.Mode, "the crate stayed in the hands");
            Assert.Less(Vector3.Distance(rig.Controller.PhysicalPosition, crate.Body.position), 1.6f, "and with the carrier");
            input.Current.GripHeld = false;
        }

        [UnityTest]
        public IEnumerator ADoorTurnsWithItsRoom()
        {
            // This room turns alone with its neighbours still touching it: a seed whose first door turns into a neighbour's wall (seed 1) wedges the leaf there; in a real move the rooms have spread apart first.
            GrayboxBootstrap.SeedOverride = 2UL;
            yield return OnFloor(3);
            GrayboxBootstrap.SeedOverride = null;
            Door door = null;
            Room owner = null;
            foreach (Door each in map.Doors.OrderBy(d => d.Midpoint.x).ThenBy(d => d.Midpoint.z))
            {
                Room room = each.GetComponentInParent<Room>();
                if (each.Kind == DoorKind.StandardSwing && !each.FacesNothing && room != null && room.Platform != null)
                {
                    door = each;
                    owner = room;
                    break;
                }
            }

            Assert.IsNotNull(door);
            platform = owner.Platform;
            Vector3 normal = door.Normal;
            Vector3 hinge = door.Hinge(0);
            Vector3 hingeInRoom = platform.ToLocal(hinge);
            yield return Turn(-60f, 6f);
            yield return Seconds(2.5f);
            Assert.AreEqual(-60f, Vector3.SignedAngle(normal, door.Normal, Vector3.up), 0.5f, "the door's normal turned with the room");
            Assert.Less(Vector3.Distance(platform.ToWorld(hingeInRoom), door.Hinge(0)), 0.05f, "the hinge is where the room carries it");
            Assert.Less(Mathf.Abs(door.Angle), 3f, "and the leaf hangs shut in the turned frame");
        }

        [UnityTest]
        public IEnumerator AGripAcrossTurningRoomsLetsGo()
        {
            yield return OnFloor(3, keepOni: true);
            oni.enabled = true;
            oni.HoldOff(0f);
            oni.ScriptedPress = Vector3.zero;
            rig.Pressure.SetSafeSeconds(100000f);

            // Control: both on the one room, which turns slowly: the grip is not stretched.
            Vector3 at = TowardTheCorner(4.5f);
            oni.MoveTo(at + Vector3.up * (oni.Body.Height * 0.5f + 0.05f));
            Teleport(rig.Controller, at + new Vector3(0.8f, 0.05f, 0f));
            Physics.SyncTransforms();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f), "the oni has the player");
            float start = Time.time;
            bool heldThroughout = true;
            yield return Turn(-30f, 2.3f, () => heldThroughout &= rig.Grab.IsBusy);
            Assert.IsTrue(heldThroughout, "turning with its room does not stretch the grip");
            Assert.Less(Time.time - start, 2.5f);
        }

        [UnityTest]
        public IEnumerator AGripAcrossTwoRoomsThatTurnApartLetsGo()
        {
            yield return OnFloor(3, keepOni: true);
            oni.enabled = true;
            oni.HoldOff(0f);
            oni.ScriptedPress = Vector3.zero;
            rig.Pressure.SetSafeSeconds(100000f);
            Door door = map.Doors.OrderBy(d => d.Midpoint.x).ThenBy(d => d.Midpoint.z).First(d => d.Kind == DoorKind.StandardSwing && d.GetComponentInParent<Room>().Platform != null);
            Vector3 normal = door.Normal;
            door.PlaceLeaves(88f);
            Room roomA = door.GetComponentInParent<Room>();
            Room roomB = Object.FindObjectsOfType<Room>().First(r => r.Coord.x == door.RoomB.Q && r.Coord.y == door.RoomB.R);
            oni.MoveTo(door.Midpoint - normal * 0.5f + Vector3.up * (oni.Body.Height * 0.5f + 0.05f));
            Teleport(rig.Controller, door.Midpoint + normal * 0.5f + Vector3.up * 0.05f);
            rig.transform.rotation = Quaternion.LookRotation(-normal);
            Physics.SyncTransforms();
            if (!rig.Grab.IsBusy)
            {
                Assert.IsTrue(rig.Grab.Begin(oni, 0f), "the oni has the player");
            }

            platform = roomB.Platform;
            Assert.IsNotNull(roomA.Platform);
            string trace = "";
            float traced = 0f;
            yield return Turn(-60f, 2f, () =>
            {
                if (Time.time - traced > 0.25f)
                {
                    traced = Time.time;
                    trace += $" [{rig.Grab.IsHolding}/{rig.Grab.IsKnockedDown} stretch {rig.Grab.FloorStretch:F2}]";
                }
            });
            Assert.IsFalse(rig.Grab.IsBusy, "the hand let go when the room under the player turned away; floors " + rig.Grab.FloorsAtGrab.Mine + "/" + rig.Grab.FloorsAtGrab.Theirs + " rooms " + roomA.Coord + "/" + roomB.Coord + " style " + oni.Archetype + trace);
        }

        [UnityTest]
        public IEnumerator NearTheMiddleATurnDoesNotUnbalanceAStander()
        {
            yield return OnFloor(3);
            Vector3 at = TowardTheCorner(1.5f);
            Teleport(rig.Controller, new Vector3(at.x, 0.05f, at.z));
            Physics.SyncTransforms();
            yield return Seconds(0.6f);
            bool staggered = false;
            yield return Turn(-60f, 6f, () => staggered |= rig.Controller.IsStaggered);
            Assert.IsFalse(staggered || rig.Controller.IsStaggered, "1.5 m from the middle the floor's acceleration stays below what a stander keeps balance on");
        }

        [UnityTest]
        public IEnumerator NearTheWallTheDockOfATurnUnbalancesAStander()
        {
            yield return OnFloor(3);
            Vector3 at = TowardTheCorner(5.5f);
            Teleport(rig.Controller, new Vector3(at.x, 0.05f, at.z));
            Physics.SyncTransforms();
            yield return Seconds(0.6f);
            bool staggered = false;
            bool beforeDock = false;
            yield return Turn(-60f, 6f, () =>
            {
                bool now = rig.Controller.IsStaggered;
                if (platform.YawRate != 0f && Mathf.Abs(platform.Yaw) < 56f)
                {
                    beforeDock |= now;
                }

                staggered |= now;
            });
            yield return Seconds(0.1f);
            staggered |= rig.Controller.IsStaggered;
            Assert.IsFalse(beforeDock, "the start and the cruise are gentle");
            Assert.IsTrue(staggered, "5.5 m out, the room stopping its turn pulls the feet faster than a stander can keep up with");
        }
    }
}
