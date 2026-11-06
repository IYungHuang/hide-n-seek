using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// A roll-up grate or bulkhead door the reconfiguration alarm opens by itself and closes again, or that breaks and stays open (D-081).
    /// One door at (60, 0, 60) on a plane, built the way <c>DoorTests</c> builds them, with the player south of it.
    /// </summary>
    public class DoorCyclePlayTests : GrabArenaTests
    {
        private static readonly Vector3 Mid = new Vector3(60f, 0f, 60f);

        private PlayerController player;
        private GameObject floor;
        private GameObject doorObject;
        private Door door;

        [TearDown]
        public void CycleTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            Object.Destroy(floor);
            Object.Destroy(doorObject);
        }

        private IEnumerator Scene(DoorKind kind, bool facesNothing = false, bool fuse = false, bool breaker = false)
        {
            GrayboxBootstrap.ArchetypesEnabled = breaker;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            player = rig.Controller;
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            game.Run.MarkGrabbed();
            oni = null;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (breaker && oni == null && each.Archetype == OniArchetype.Breaker)
                {
                    oni = each;
                    each.HoldOff(600f);
                }
                else
                {
                    each.gameObject.SetActive(false);
                }
            }

            Time.captureFramerate = 60;
            floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.position = Mid;
            floor.transform.localScale = new Vector3(2f, 1f, 2f);
            doorObject = new GameObject("CycleDoor");
            door = doorObject.AddComponent<Door>();
            DoorDefinition def = new DoorDefinition { OpeningWidth = 1.9f };
            RoomId a = new RoomId(1, 0);
            RoomId b = facesNothing ? a : new RoomId(1, 1);
            if (kind == DoorKind.RollupGrate)
            {
                door.BuildRollupGrate(def, a, b, Mid, Vector3.right, Vector3.forward, 2.7f, game.Map.NoiseLog);
            }
            else
            {
                door.BuildBulkheadDoor(def, a, b, Mid, Vector3.right, Vector3.forward, 2.7f, game.Map.NoiseLog, PickupType.BlueKeycard, fuse);
            }

            door.SetBodies(new IDoorBody[] { player });
            Teleport(player, new Vector3(60f, 0.1f, 58.8f));
            Physics.SyncTransforms();
            yield return null;
        }

        private float Progress => door.Kind == DoorKind.RollupGrate ? door.GrateLiftProgress : door.BulkheadSlideProgress;

        private bool FullyOpen => door.Kind == DoorKind.RollupGrate ? door.IsGrateLifted : door.IsBulkheadOpen;

        /// <summary>Whether something solid is across the doorway at body height (a ray across the door plane, starting past the player's spot south of it).</summary>
        private bool Blocks(float height)
        {
            return Physics.Raycast(Mid + new Vector3(0f, height, -0.7f), Vector3.forward, 1.4f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
        }

        private float HeadTop => player.GetComponent<CapsuleCollider>().bounds.max.y;

        [UnityTest]
        public IEnumerator AutoOpenLiftsTheGrateWithNoCrank()
        {
            yield return Scene(DoorKind.RollupGrate);
            Assert.IsFalse(rig.Inventory.HasKeyItem(PickupType.ManualCrank));
            Assert.IsTrue(door.BeginAutoOpen());
            Assert.IsTrue(door.IsCycling);
            Assert.IsFalse(door.BeginAutoOpen(), "already cycling");
            yield return Until(() => FullyOpen, 4f);
            Assert.IsTrue(door.IsGrateLifted);
            Assert.IsTrue(door.CanOniPass(), "wide open, an oni can pass");
            Assert.IsFalse(Blocks(2.0f));
        }

        [UnityTest]
        public IEnumerator AutoOpenOpensTheBulkheadWithNoCardOrPower()
        {
            yield return Scene(DoorKind.BulkheadDoor, fuse: true);
            Assert.IsFalse(door.HasPower);
            Assert.IsFalse(rig.Inventory.HasKeyItem(PickupType.BlueKeycard));
            Assert.IsTrue(door.BeginAutoOpen());
            yield return Until(() => FullyOpen, 3f);
            Assert.IsTrue(door.IsBulkheadOpen);
            Assert.IsTrue(door.CanOniPass());
            Assert.IsFalse(Blocks(1.0f));
            Assert.IsFalse(door.HasPower, "the cycle does not repair the fuse");
        }

        [UnityTest]
        public IEnumerator AfterCloseTheLockIsBack()
        {
            yield return Scene(DoorKind.BulkheadDoor, fuse: true);
            door.BeginAutoOpen();
            yield return Until(() => FullyOpen, 3f);
            door.CloseAfterCycle();
            yield return Until(() => !door.IsCycling, 4f);
            Assert.IsFalse(door.IsCycling);
            Assert.IsTrue(door.IsClosed);
            Assert.IsTrue(Blocks(1.0f));
            Assert.IsFalse(door.HasPower, "the power is as it was");

            // No card and no power: pressing the reader does nothing.
            input.Current = new PlayerInputFrame { Interact = true };
            yield return Seconds(0.3f);
            input.Current = default;
            yield return Seconds(1f);
            Assert.IsFalse(door.IsBulkheadOpen);

            // With power and the card it opens as any bulkhead door does.
            door.RepairFuse();
            rig.Inventory.AddKeyItem(PickupType.BlueKeycard);
            input.Current = new PlayerInputFrame { Interact = true };
            yield return Seconds(0.2f);
            input.Current = default;
            yield return Until(() => door.IsBulkheadOpen, 2f);
            Assert.IsTrue(door.IsBulkheadOpen, "the lock works again");
        }

        [UnityTest]
        public IEnumerator TheGrateKeepsItsCrankAfterTheCycle()
        {
            yield return Scene(DoorKind.RollupGrate);
            rig.Inventory.AddKeyItem(PickupType.ManualCrank);
            door.BeginAutoOpen();
            input.Current = new PlayerInputFrame { Interact = true };
            yield return Until(() => FullyOpen, 4f);
            door.CloseAfterCycle();
            yield return Until(() => !door.IsCycling, 4f);
            input.Current = default;
            Assert.AreEqual(0f, door.GrateLiftProgress, 1e-4f);
            Assert.IsTrue(Blocks(2.0f), "shut again");

            // Cranking starts from nothing: it takes the whole two seconds.
            input.Current = new PlayerInputFrame { Interact = true };
            yield return Seconds(1.2f);
            Assert.IsFalse(door.IsGrateLifted, "the lock is back, the crank starts from the bottom");
            yield return Until(() => door.IsGrateLifted, 2f);
            Assert.IsTrue(door.IsGrateLifted);
            input.Current = default;
        }

        [UnityTest]
        public IEnumerator AClosingGrateStopsAtAHeadAndFinishesWhenItLeaves()
        {
            yield return Scene(DoorKind.RollupGrate);
            door.BeginAutoOpen();
            yield return Until(() => FullyOpen, 4f);
            Teleport(player, new Vector3(60f, 0.1f, 60f));
            Physics.SyncTransforms();
            yield return Seconds(0.2f);
            int hp = rig.Health.CurrentHealth;
            Vector3 where = player.transform.position;

            door.CloseAfterCycle();
            yield return Seconds(3f);
            float footer = 1.45f + 1.35f * door.GrateLiftProgress;
            Assert.Greater(footer, HeadTop, "the footer beam stays above the head");
            Assert.Less(door.GrateLiftProgress, 1f, "but it did come down");
            Assert.IsTrue(door.IsCycling, "it is waiting");
            Assert.AreEqual(hp, rig.Health.CurrentHealth);
            Assert.Less(Vector3.Distance(player.transform.position, where), 0.05f, "nobody is pushed");

            Teleport(player, new Vector3(60f, 0.1f, 58.8f));
            Physics.SyncTransforms();
            yield return Until(() => !door.IsCycling, 3f);
            Assert.IsFalse(door.IsCycling);
            Assert.AreEqual(0f, door.GrateLiftProgress, 1e-4f);
            Assert.AreEqual(hp, rig.Health.CurrentHealth);
        }

        [UnityTest]
        public IEnumerator AClosingBulkheadWaitsForTheBodyInTheDoorway()
        {
            yield return Scene(DoorKind.BulkheadDoor);
            door.BeginAutoOpen();
            yield return Until(() => FullyOpen, 3f);
            Teleport(player, new Vector3(60f, 0.1f, 60f));
            Physics.SyncTransforms();
            yield return Seconds(0.2f);
            int hp = rig.Health.CurrentHealth;
            Vector3 where = player.transform.position;

            door.CloseAfterCycle();
            yield return Seconds(3f);
            Assert.Greater(door.BulkheadSlideProgress, 0.05f, "the leaves wait");
            Assert.IsTrue(door.IsCycling);
            Assert.AreEqual(hp, rig.Health.CurrentHealth);
            Assert.Less(Vector3.Distance(player.transform.position, where), 0.05f, "nobody is pushed");

            Teleport(player, new Vector3(60f, 0.1f, 58.8f));
            Physics.SyncTransforms();
            yield return Until(() => !door.IsCycling, 3f);
            Assert.IsFalse(door.IsCycling);
            Assert.IsTrue(door.IsClosed);
            Assert.AreEqual(hp, rig.Health.CurrentHealth);
        }

        [UnityTest]
        public IEnumerator ABulkheadDoesNotShoveSomeoneStandingBesideTheLeaves()
        {
            // Standing inside the thick barrier slab (0.4 m either side of the door plane) but beside the leaves' path.
            yield return Scene(DoorKind.BulkheadDoor);
            door.BeginAutoOpen();
            yield return Until(() => FullyOpen, 3f);
            Teleport(player, new Vector3(60.6f, 0.1f, 60.5f));
            Physics.SyncTransforms();
            yield return Seconds(0.2f);
            Vector3 where = player.transform.position;
            door.CloseAfterCycle();
            yield return Seconds(3f);
            Assert.Less(Vector3.Distance(player.transform.position, where), 0.05f, "the barrier never came on over the player");
            Assert.IsTrue(door.IsCycling);
            Teleport(player, new Vector3(60f, 0.1f, 58.8f));
            Physics.SyncTransforms();
            yield return Until(() => !door.IsCycling, 3f);
            Assert.IsTrue(door.IsClosed);
        }

        [UnityTest]
        public IEnumerator AJammedDoorEndsWideOpenAndAnOniCanPass([Values(DoorKind.RollupGrate, DoorKind.BulkheadDoor)] DoorKind kind)
        {
            yield return Scene(kind, breaker: true);
            Assert.IsNotNull(oni, "setup: a Breaker");
            Assert.IsTrue(door.BeginAutoOpen());
            yield return Until(() => FullyOpen, 4f);
            door.JamOpen();
            Assert.IsTrue(door.IsCycling || door.IsStuckOpen);
            yield return Seconds(3f);
            Assert.IsTrue(door.IsStuckOpen);
            Assert.IsFalse(door.IsCycling);
            Assert.IsTrue(door.CanOniPass());
            Assert.AreEqual(1f, Progress, 1e-3f, "wide open at the end");
            Assert.IsFalse(Blocks(1.0f));
            Assert.IsFalse(Blocks(2.0f));
            Assert.IsFalse(door.BeginAutoOpen(), "a broken door is not cycled again");

            Teleport(player, new Vector3(60f, 0.1f, 50f));
            oni.ScriptedPress = Vector3.zero;
            oni.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            oni.MoveTo(Mid + new Vector3(0f, oni.CurrentHeight * 0.5f + 0.05f, -4f));
            oni.Rigid.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            oni.ScriptedPress = Vector3.forward * oni.PatrolSpeed;
            yield return Until(() => oni.PhysicalPosition.z > Mid.z + 2.5f, 10f);
            Assert.Greater(oni.PhysicalPosition.z, Mid.z + 2.5f, "the Breaker walked through the jammed " + kind);
            oni.ScriptedPress = null;
        }

        [UnityTest]
        public IEnumerator AJammedDoorFacingNothingStaysOpenAndIsNoWayForAnOni([Values(DoorKind.RollupGrate, DoorKind.BulkheadDoor)] DoorKind kind)
        {
            yield return Scene(kind, facesNothing: true);
            Assert.IsTrue(door.FacesNothing);
            Assert.IsTrue(door.BeginAutoOpen(), "a door onto the abyss cycles like any other");
            yield return Until(() => FullyOpen, 4f);
            Assert.IsFalse(door.CanOniPass());
            door.JamOpen();
            yield return Seconds(3f);
            Assert.IsTrue(door.IsStuckOpen);
            Assert.IsFalse(door.CanOniPass(), "no room across");
            Assert.IsFalse(Blocks(1.0f));

            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Seconds(2f);
            input.Current = default;
            Assert.Greater(player.transform.position.z, Mid.z + 0.5f, "the hole in the wall is open to walk through");
        }

        [UnityTest]
        public IEnumerator InteractingDuringTheCycleChangesNothing()
        {
            yield return Scene(DoorKind.BulkheadDoor);
            rig.Inventory.AddKeyItem(PickupType.BlueKeycard);
            door.BeginAutoOpen();
            // A press while it is still sliding, and one when it is open: the card would close it.
            yield return Seconds(0.1f);
            input.Current = new PlayerInputFrame { Interact = true };
            yield return Seconds(0.2f);
            input.Current = default;
            yield return Until(() => FullyOpen, 3f);
            input.Current = new PlayerInputFrame { Interact = true };
            yield return Seconds(0.2f);
            input.Current = default;
            yield return Seconds(1f);
            Assert.IsTrue(door.IsBulkheadOpen, "pressing the reader during the cycle does nothing");
            Assert.IsTrue(door.IsCycling);
        }

        [UnityTest]
        public IEnumerator ADoorThePlayerOpenedSitsOutTheCycle([Values(DoorKind.RollupGrate, DoorKind.BulkheadDoor)] DoorKind kind)
        {
            yield return Scene(kind);
            if (kind == DoorKind.BulkheadDoor)
            {
                door.SetBulkheadOpen(true);
            }
            else
            {
                rig.Inventory.AddKeyItem(PickupType.ManualCrank);
                input.Current = new PlayerInputFrame { Interact = true };
                yield return Until(() => door.IsGrateLifted, 4f);
                input.Current = default;
            }

            yield return Until(() => FullyOpen, 3f);
            Assert.IsTrue(FullyOpen);
            Assert.IsFalse(door.BeginAutoOpen(), "already open: not cycled");
            Assert.IsFalse(door.IsCycling);
            door.CloseAfterCycle();
            yield return Seconds(3f);
            Assert.IsTrue(FullyOpen, "it was not closed behind the player's back");
        }

        [UnityTest]
        public IEnumerator ResetCycleLeavesNoDoorHalfOpen([Values(DoorKind.RollupGrate, DoorKind.BulkheadDoor)] DoorKind kind)
        {
            yield return Scene(kind);
            door.BeginAutoOpen();
            yield return Seconds(kind == DoorKind.RollupGrate ? 0.5f : 0.15f);
            Assert.Greater(Progress, 0f);
            Assert.Less(Progress, 1f, "setup: half way");
            door.ResetCycle(false);
            Assert.IsFalse(door.IsCycling);
            Assert.IsFalse(door.IsStuckOpen);
            Assert.AreEqual(0f, Progress, 1e-4f);
            Physics.SyncTransforms();
            Assert.IsTrue(Blocks(kind == DoorKind.RollupGrate ? 2.0f : 1.0f), "shut as the floor began");
            Assert.IsTrue(door.BeginAutoOpen(), "and it cycles again");

            door.ResetCycle(true);
            Physics.SyncTransforms();
            Assert.IsTrue(door.IsStuckOpen, "a door broken when the floor began is broken again");
            Assert.IsFalse(door.IsCycling);
            Assert.AreEqual(1f, Progress, 1e-4f);
            Assert.IsFalse(Blocks(kind == DoorKind.RollupGrate ? 2.0f : 1.0f));
            Assert.IsFalse(door.BeginAutoOpen());

            door.ResetCycle(false);
            Physics.SyncTransforms();
            Assert.IsFalse(door.IsStuckOpen);
            Assert.AreEqual(0f, Progress, 1e-4f);
        }

        [UnityTest]
        public IEnumerator SetStuckOpenNowHasNoShow()
        {
            yield return Scene(DoorKind.BulkheadDoor);
            door.SetStuckOpenNow();
            Assert.IsTrue(door.IsStuckOpen);
            Assert.IsFalse(door.IsCycling);
            Assert.AreEqual(1f, Progress, 1e-4f);
            Physics.SyncTransforms();
            Assert.IsFalse(Blocks(1.0f));
        }
    }
}
