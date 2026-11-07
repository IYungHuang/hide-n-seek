using System.Collections;
using System.IO;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Over the edge of a room into the gap: a player's floor starts over, an oni comes back later, a prop is gone.</summary>
    public class FallingPlayTests : PropArenaTests
    {
        [SetUp]
        public void FreshFile()
        {
            if (File.Exists(FloorMetricsLog.FilePath))
            {
                File.Delete(FloorMetricsLog.FilePath);
            }
        }

        [TearDown]
        public void FallingTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            Time.timeScale = 1f;
        }

        private IEnumerator OnFloorThree(int players = 1, bool keepOni = false)
        {
            GrayboxBootstrap.StartFloor = 3;
            yield return PropArena(players, keepOni);
            if (players > 1)
            {
                // Player two idles on a pad slot that is not connected.
                rig.Controller.InputSource = input;
            }
        }

        private static Door FirstSwingDoor(GrayboxGame game)
        {
            return game.Map.Doors.First(d => d.Kind == DoorKind.StandardSwing && !d.FacesNothing);
        }

        private IEnumerator Apart()
        {
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Swapping, 30f);
            Time.timeScale = 1f;
            Assert.AreEqual(ReconfigPhase.Swapping, game.Reconfig.Phase);
        }

        private static void Plunge(PlayerRig who)
        {
            who.Controller.MoveTo(who.Controller.PhysicalPosition + Vector3.down * 12f);
        }

        private static bool InState(PlayerRig who, string state)
        {
            AnimatorStateInfo now = who.Body.GetComponentInChildren<Animator>().GetCurrentAnimatorStateInfo(0);
            return now.IsName(state);
        }

        /// <summary>With a teammate there a body does not vanish at the abyss line: it goes on down at its speed until the fog has it, and is back for the next round.</summary>
        [UnityTest]
        public IEnumerator ABodyThatFellGoesOnDownOutOfSight()
        {
            GrayboxBootstrap.BodiesEnabled = true;
            yield return OnFloorThree(2);
            // Well outside the floor and already falling, as a real fall comes to the line.
            rig.Controller.MoveTo(rig.Controller.PhysicalPosition + new Vector3(90f, -1f, 0f));
            yield return Until(() => !rig.IsActive, 5f);
            Assert.IsFalse(rig.IsActive);
            float at = rig.Body.transform.position.y;
            Assert.IsTrue(rig.Body.activeSelf, "still there at the line");
            yield return Seconds(0.5f);
            Assert.IsTrue(rig.Body.activeSelf, "still there half a second on");
            Assert.Less(rig.Body.transform.position.y, at - 5f, "going fast");
            Assert.IsTrue(InState(rig, "Plunge") || InState(rig, "PlungeStart"), "still falling, not walking on air");
            yield return Until(() => !rig.Body.activeSelf, 8f);
            Assert.IsFalse(rig.Body.activeSelf, "gone in the end");
            game.ResetRound();
            yield return null;
            yield return null;
            Assert.IsTrue(rig.Body.activeSelf);
            Assert.Less(Vector3.Distance(rig.Body.transform.position, rig.transform.position), 1f, "back on its capsule");
            Assert.IsFalse(InState(rig, "Plunge"));
        }

        /// <summary>Dead on the floor with a teammate there: it falls, it stays, it rides its room, and the next round it stands up from nothing.</summary>
        [UnityTest]
        public IEnumerator ABodyLiesWhereItDiedAndRidesItsRoom()
        {
            GrayboxBootstrap.BodiesEnabled = true;
            yield return OnFloorThree(2);
            yield return Seconds(0.3f);
            Vector3 feet = rig.transform.position;
            Room room = game.Map.Nearest(feet);
            game.OnPlayerDown(rig, "test");
            yield return Seconds(0.5f);
            Assert.IsTrue(rig.Body.activeSelf, "a teammate sees it");
            Assert.IsTrue(InState(rig, "DieOnFloor"));
            Vector3 inRoom = room.transform.InverseTransformPoint(rig.Body.transform.position);
            Assert.Less(Mathf.Abs(rig.Body.transform.position.y - feet.y), 0.05f, "on the floor");
            Vector3 home = room.Center;
            yield return Apart();
            Assert.Greater(Vector3.Distance(room.Center, home), 1f, "setup: the room moved");
            // The body follows in LateUpdate; before it this frame's step of the room is not on it yet. Held still for a frame, it has caught up.
            Time.timeScale = 0f;
            yield return null;
            yield return null;
            Assert.Less(Vector3.Distance(room.transform.InverseTransformPoint(rig.Body.transform.position), inRoom), 0.01f, "the body went with the floor");
            Time.timeScale = 1f;
            game.ResetRound();
            yield return null;
            yield return null;
            Assert.IsFalse(InState(rig, "DieOnFloor"));
            Assert.Less(Vector3.Distance(rig.Body.transform.position, rig.transform.position), 1f, "back on its capsule");
        }

        /// <summary>Alone nobody sees the body, and a clip falling forward would take it through the toppling eyes.</summary>
        [UnityTest]
        public IEnumerator DyingAloneDoesNotPlayTheDeathClip()
        {
            GrayboxBootstrap.BodiesEnabled = true;
            yield return OnFloorThree();
            game.OnPlayerDown(rig, "test");
            yield return Seconds(0.5f);
            Assert.IsFalse(rig.BodyView.GetComponentInChildren<Animator>().GetCurrentAnimatorStateInfo(0).IsName("DieOnFloor"));
        }

        /// <summary>Dying alone the eyes go to the floor first, and only then does the tube go dark and the defeat screen come.</summary>
        [UnityTest]
        public IEnumerator DyingAloneTheViewGoesDownBeforeTheScreenGoesDark()
        {
            PlayerCameraBob.Enabled = true;
            bool screenWas = CrtScreen.Enabled;
            CrtScreen.Enabled = true;
            try
            {
                yield return OnFloorThree();
                float standing = rig.Camera.transform.position.y;
                game.OnPlayerDown(rig, "test");
                yield return Seconds(PlayerCameraBob.ToppleSeconds * 0.7f);
                Assert.AreEqual(CrtPowerPhase.On, rig.Screen.Phase, "still looking");
                Assert.Less(rig.Camera.transform.position.y, standing - 0.3f, "the eyes are going down");
                yield return Seconds(PlayerCameraBob.ToppleSeconds * 0.4f);
                Assert.AreNotEqual(CrtPowerPhase.On, rig.Screen.Phase, "then the tube goes");
                Assert.Less(rig.Camera.transform.position.y, standing - 1f, "from the floor");
            }
            finally
            {
                PlayerCameraBob.Enabled = false;
                CrtScreen.Enabled = screenWas;
            }
        }

        /// <summary>The fall's look starts where nothing is under the feet: not on a jump, not on a drop with a floor below.</summary>
        [UnityTest]
        public IEnumerator OnlyNothingUnderTheFeetIsAPlunge()
        {
            yield return OnFloorThree();
            rig.Pressure.SetSafeSeconds(100000f);
            Vector3 onFloor = rig.Controller.PhysicalPosition;
            rig.Controller.MoveTo(onFloor + Vector3.up * 2f);
            bool dropped = false;
            float start = Time.time;
            while (Time.time - start < 1f)
            {
                dropped |= rig.Controller.IsPlunging;
                yield return null;
            }

            Assert.IsFalse(dropped, "a 2 m drop onto a floor");
            Assert.IsFalse(rig.Controller.IsPlunging);
            rig.Controller.MoveTo(onFloor + new Vector3(-80f, 0f, -80f));
            Physics.SyncTransforms();
            yield return Seconds(0.5f);
            Assert.IsTrue(rig.Controller.IsPlunging, "out over nothing");
        }

        [UnityTest]
        public IEnumerator WalkingOutOfAnOpenDoorWhileApartFalls()
        {
            yield return OnFloorThree();
            Door door = FirstSwingDoor(game);
            rig.Pressure.SetSafeSeconds(100000f);
            yield return Apart();
            Vector3 normal = door.Normal;
            Teleport(rig.Controller, door.Midpoint - normal * 3f + Vector3.up * 0.05f);
            rig.transform.rotation = Quaternion.LookRotation(normal);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            input.Current.MoveY = 1f;
            float fell = 0f;
            float start = Time.time;
            // The floor starts over once it has fallen; before that the body passes the threshold on its way down.
            float lowest = 0f;
            while (Time.time - start < 4f)
            {
                lowest = Mathf.Min(lowest, rig.Controller.PhysicalPosition.y);
                if (lowest < AbyssRules.FallY)
                {
                    fell = Time.time - start;
                    break;
                }

                yield return null;
            }

            input.Current.MoveY = 0f;
            Assert.Greater(fell, 0f, "the player went out of the door into the gap and fell");
        }

        [UnityTest]
        public IEnumerator WalkingOutOfTheOpeningOnTheSideWithoutTheDoorFalls()
        {
            yield return OnFloorThree();
            Door door = FirstSwingDoor(game);
            rig.Pressure.SetSafeSeconds(100000f);
            yield return Apart();
            Room b = Object.FindObjectsOfType<Room>().First(r => r.Coord.x == door.RoomB.Q && r.Coord.y == door.RoomB.R);
            Vector3 normal = door.Normal;
            // In room B, facing the edge it shares with the door's room: nothing there but the opening between two half walls.
            Teleport(rig.Controller, b.Center - normal * 3.5f + Vector3.up * 0.05f);
            rig.transform.rotation = Quaternion.LookRotation(-normal);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            input.Current.MoveY = 1f;
            float lowest = 0f;
            float start = Time.time;
            while (Time.time - start < 4f && lowest >= AbyssRules.FallY)
            {
                lowest = Mathf.Min(lowest, rig.Controller.PhysicalPosition.y);
                yield return null;
            }

            input.Current.MoveY = 0f;
            Assert.Less(lowest, AbyssRules.FallY, "nothing stops the body on the open side");
        }

        [UnityTest]
        public IEnumerator AFallRebuildsTheFloorWithADifferentMapAndNoItems()
        {
            yield return OnFloorThree();
            rig.Inventory.HasBackpack = true;
            rig.Inventory.TryAutoStore(PickupType.DecoyBeacon, out _);
            rig.Inventory.TryAutoStore(PickupType.MedicalInjector, out _);
            rig.Inventory.AddKeyItem(PickupType.BlueKeycard);
            rig.Health.TakeDamage(30, "test");
            rig.Stamina.ApplyInjury("spikes");
            int hp = rig.Health.CurrentHealth;
            int injuries = rig.Stamina.InjuryCount;
            int cards = game.Run.ActiveCards.Count;
            ulong seed = game.Run.CurrentFloorState.FloorSeed;
            Assert.AreEqual(70, hp);
            Assert.AreEqual(1, injuries);
            yield return Seconds(0.5f);

            bool wasOver = false;
            Plunge(rig);
            yield return Until(() => game.Run.CurrentFloorState.FloorSeed != seed, 5f);
            for (int i = 0; i < 20; i++)
            {
                wasOver |= game.Flow.Phase == MatchPhase.Over;
                yield return null;
            }

            Assert.AreNotEqual(seed, game.Run.CurrentFloorState.FloorSeed, "a new map");
            Assert.AreEqual(3, game.Run.CurrentFloor);
            Assert.AreEqual(cards, game.Run.ActiveCards.Count);
            Assert.IsFalse(rig.Inventory.HasAnyItem, "the belt is empty");
            Assert.AreEqual(0, rig.Inventory.KeyPouch.Count, "and so is the key pouch");
            Assert.AreEqual(hp, rig.Health.CurrentHealth, "health stays as it was");
            Assert.AreEqual(injuries, rig.Stamina.InjuryCount, "and so do the injuries");
            Assert.AreEqual(MatchPhase.Playing, game.Flow.Phase);
            Assert.IsFalse(wasOver, "not a defeat");
            Assert.IsFalse(game.RoundOver);
            Assert.IsTrue(rig.IsActive);
            Assert.Greater(rig.Controller.PhysicalPosition.y, -1f, "standing at the start of the new floor");
            Assert.IsNotNull(game.Reconfig, "and it reconfigures like any floor from three");
        }

        [UnityTest]
        public IEnumerator AFallIsCountedInTheFloorRow()
        {
            yield return OnFloorThree();
            yield return Seconds(0.5f);
            ulong seed = game.Run.CurrentFloorState.FloorSeed;
            Plunge(rig);
            yield return Until(() => game.Run.CurrentFloorState.FloorSeed != seed, 5f);
            yield return Seconds(0.2f);
            string[] lines = File.ReadAllLines(FloorMetricsLog.FilePath);
            Assert.AreEqual(2, lines.Length, "a header and one row");
            string[] header = lines[0].Split(',');
            string[] row = lines[1].Split(',');
            Assert.AreEqual("fell", row[System.Array.IndexOf(header, "outcome")]);
            Assert.AreEqual("1", row[System.Array.IndexOf(header, "falls")]);
            Assert.AreEqual("3", row[System.Array.IndexOf(header, "floor")]);
        }

        [UnityTest]
        public IEnumerator InTwoPlayersOneFallingIsOutAndTheOtherPlaysOn()
        {
            yield return OnFloorThree(2);
            PlayerRig other = game.Players[1];
            yield return Seconds(0.5f);
            ulong seed = game.Run.CurrentFloorState.FloorSeed;
            Plunge(rig);
            yield return Seconds(0.5f);
            Assert.AreEqual(PlayerStatus.Out, game.Round.StatusOf(0));
            Assert.AreEqual(PlayerStatus.Alive, game.Round.StatusOf(1));
            Assert.IsFalse(game.RoundOver);
            Assert.IsTrue(other.IsActive);
            Assert.AreEqual(seed, game.Run.CurrentFloorState.FloorSeed, "the floor goes on");
        }

        [UnityTest]
        public IEnumerator InTwoPlayersBothFallingRestartsTheFloor()
        {
            yield return OnFloorThree(2);
            PlayerRig other = game.Players[1];
            other.Inventory.HasBackpack = true;
            other.Inventory.TryAutoStore(PickupType.SmokeGrenade, out _);
            yield return Seconds(0.5f);
            ulong seed = game.Run.CurrentFloorState.FloorSeed;
            Plunge(rig);
            yield return Seconds(0.3f);
            Plunge(other);
            yield return Until(() => game.Run.CurrentFloorState.FloorSeed != seed, 5f);
            yield return Seconds(0.3f);
            Assert.AreNotEqual(seed, game.Run.CurrentFloorState.FloorSeed);
            Assert.AreEqual(3, game.Run.CurrentFloor);
            Assert.IsTrue(rig.IsActive && other.IsActive, "both are back");
            Assert.IsFalse(other.Inventory.HasAnyItem);
            Assert.AreEqual(MatchPhase.Playing, game.Flow.Phase);
            Assert.IsFalse(game.RoundOver);
        }

        [UnityTest]
        public IEnumerator AGripAcrossTheGapLetsGo()
        {
            yield return OnFloorThree(1, keepOni: true);
            oni.enabled = true;
            oni.HoldOff(0f);
            rig.Pressure.SetSafeSeconds(100000f);
            Door door = FirstSwingDoor(game);
            Vector3 normal = door.Normal;
            // The rooms have just started to move.
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Spreading, 30f);
            Time.timeScale = 1f;
            // The oni in the doorway on the door's side, the player just past it, the door open: a grip across the line of the door.
            door.PlaceLeaves(88f);
            oni.ScriptedPress = Vector3.zero;
            oni.MoveTo(door.Midpoint - normal * 0.5f + Vector3.up * (oni.Body.Height * 0.5f + 0.05f));
            Teleport(rig.Controller, door.Midpoint + normal * 0.5f + Vector3.up * 0.05f);
            rig.transform.rotation = Quaternion.LookRotation(-normal);
            Physics.SyncTransforms();
            // (Within its reach the oni may take the player itself.)
            if (!rig.Grab.IsBusy)
            {
                Assert.IsTrue(rig.Grab.Begin(oni, 0f), "the oni has the player");
            }

            Room roomA = door.GetComponentInParent<Room>();
            Room roomB = Object.FindObjectsOfType<Room>().First(r => r.Coord.x == door.RoomB.Q && r.Coord.y == door.RoomB.R);
            ulong seed = game.Run.CurrentFloorState.FloorSeed;
            float slack = oni.Body.ArmReach * (1f - GrabGeometry.ReachBend);
            float apartWhenHeld = 0f;
            float start = Time.time;
            while (Time.time - start < 4f && rig.Grab.IsBusy)
            {
                apartWhenHeld = Mathf.Max(apartWhenHeld, (roomA.Platform.Offset - roomB.Platform.Offset).magnitude);
                yield return null;
            }

            Assert.IsFalse(rig.Grab.IsBusy, "the hand let go when the rooms moved apart");
            // The hand holds at the bent arm and can straighten it, no more: it lets go after that much (plus the steps it took to notice).
            Assert.LessOrEqual(apartWhenHeld, slack + 0.3f, "and not later than the arm's stretch");
            Assert.AreEqual(seed, game.Run.CurrentFloorState.FloorSeed, "the player did not fall");
            Assert.AreEqual(0, game.Run.Rerolls);
            Assert.IsTrue(rig.IsActive);
            Assert.Greater(rig.Controller.PhysicalPosition.y, -0.5f, "nobody was pulled over the gap");
            Vector3 fromB = rig.Controller.PhysicalPosition - roomB.Center;
            fromB.y = 0f;
            Assert.Less(fromB.magnitude, 6.5f, "the player is still on the floor of their room");
        }

        [UnityTest]
        public IEnumerator AnOniPushedOutFallsAndComesBack()
        {
            yield return OnFloorThree(1, keepOni: true);
            oni.enabled = true;
            oni.HoldOff(600f);
            Time.timeScale = 3f;
            oni.MoveTo(oni.PhysicalPosition + Vector3.down * 12f);
            yield return Seconds(0.5f);
            Assert.IsFalse(oni.gameObject.activeSelf, "out of the maze");
            yield return Until(() => oni.gameObject.activeSelf, AbyssRules.OniRespawnSeconds + 3f);
            Assert.IsTrue(oni.gameObject.activeSelf, "and back");
            yield return Seconds(0.3f);
            Time.timeScale = 1f;
            Assert.Greater(oni.Rigid.position.y, -0.5f, "standing in a room");
            Room room = map.Nearest(oni.PhysicalPosition);
            Vector3 d = oni.PhysicalPosition - room.Center;
            d.y = 0f;
            Assert.Less(d.magnitude, 7.5f);
        }

        [UnityTest]
        public IEnumerator ACrateOverTheGapFallsAndIsGone()
        {
            yield return OnFloorThree();
            int blocks = BlocksInSpawnRoom();
            PhysicalProp crate = SpawnProp(PropKind.SmallCrate, InSpawnRoom(2f, 3f));
            yield return Settled(crate, 3f);
            Assert.AreEqual(blocks + 1, BlocksInSpawnRoom());
            crate.Body.position = crate.Body.position + Vector3.down * 12f;
            yield return Seconds(0.5f);
            Assert.IsTrue(crate == null, "gone");
            Assert.IsFalse(PhysicalProps.All.Any(p => p == null), "no dangling entry");
            Assert.AreEqual(blocks, BlocksInSpawnRoom(), "off the nav grid as well");
            game.ResetRound();
            yield return Seconds(0.3f);
            Assert.AreEqual(blocks, BlocksInSpawnRoom(), "and a round reset does not bring it back");
        }
    }
}
