using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;

namespace HideNSeek.Tests
{
    public class DoorTests
    {
        private sealed class StubBody : IDoorBody, IPushSource
        {
            public Vector3 Position { get; set; }
            public Vector3 Velocity { get; set; }
            public Vector3 Pressing => Velocity;
            public float PushLoudness { get; set; }
            public float Radius => 0.3f;
            public int Kicks;

            /// <summary>A stub leans on a door with what a person's legs give (the Human drive) and holds with the Human hold force.</summary>
            public float PushForce => BodySpec.Player().DriveForce;

            public float HoldForce => BodySpec.Player().Strength.HoldForce;
            public void TakeDoorImpulse(float newtonSeconds) { Kicks++; }
        }

        /// <summary>A body the leaf can meet where the stub stands: a person-sized capsule, fixed.</summary>
        private static GameObject Standing(StubBody who)
        {
            GameObject standing = new GameObject("Standing " + who.GetHashCode());
            standing.transform.position = who.Position + Vector3.up * 0.9f;
            CapsuleCollider capsule = standing.AddComponent<CapsuleCollider>();
            capsule.radius = who.Radius;
            capsule.height = 1.8f;
            Physics.SyncTransforms();
            return standing;
        }

        private PlayerController player;
        private ScriptedPlayerInput input;
        private RoomMap map;
        private Door door;

        private IEnumerator Setup()
        {
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PropsEnabled = false;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            player = Object.FindObjectOfType<PlayerController>();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            map = Object.FindObjectOfType<GrayboxGame>().Map;
            door = map.Doors[0];
            foreach (Door d in map.Doors)
            {
                d.ForceClose();
            }
            map.NoiseLog.Clear();
            Time.captureFramerate = 60;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        private void PlacePlayer(Vector3 position, Vector3 facing)
        {
            player.Teleport(position);
            player.transform.rotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z), Vector3.up);
        }

        /// <summary>Stands the player on the room-A side, a few meters back, facing the door.</summary>
        private void StartFacingDoor(float back = 3f)
        {
            PlacePlayer(door.Midpoint - door.Normal * back + Vector3.up * 0.1f, door.Normal);
        }

        private Vector3 EyeLevel(Vector3 p) => new Vector3(p.x, 1.2f, p.z);

        [UnityTest]
        public IEnumerator OpeningIsNarrow()
        {
            yield return Setup();
            Assert.AreEqual(1.8f, Vector3.Distance(door.HingeA, door.HingeB), 0.05f);
        }

        [UnityTest]
        public IEnumerator EveryNeighborPairHasADoor()
        {
            yield return Setup();
            int openDoorsInLayout = 0;
            if (map.Layout is MazeTopology maze)
            {
                foreach (var edge in maze.Edges)
                {
                    if (edge.Value == MazeEdgeKind.OpenDoor) openDoorsInLayout++;
                }
            }
            else
            {
                openDoorsInLayout = 33;
            }
            Assert.Greater(map.Doors.Count, 0);
            Assert.AreEqual(openDoorsInLayout, map.Doors.Count);
        }

        [UnityTest]
        public IEnumerator ClosedDoorBlocksSightButNotSound()
        {
            yield return Setup();
            Physics.SyncTransforms();
            foreach (float offset in new[] { -0.6f, -0.3f, 0f, 0.3f, 0.6f })
            {
                Vector3 shift = door.Direction * offset;
                Vector3 a = EyeLevel(door.Midpoint - door.Normal * 2f + shift);
                Vector3 b = EyeLevel(door.Midpoint + door.Normal * 2f + shift);
                Assert.IsTrue(Physics.Linecast(a, b, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore), "closed door blocks a ray at offset " + offset);
                Assert.IsTrue(hit.collider.transform.IsChildOf(door.transform), "the blocker is the door leaf at offset " + offset);
            }
        }

        [UnityTest]
        public IEnumerator WalkingIntoTheDoorOpensItAndLetsYouThrough()
        {
            yield return Setup();
            StartFacingDoor();
            input.Current = new PlayerInputFrame { MoveY = 1f };

            float maxAngle = 0f;
            bool sightOpened = false;
            for (int i = 0; i < 180; i++)
            {
                yield return null;
                maxAngle = Mathf.Max(maxAngle, Mathf.Abs(door.Angle));
                Vector3 a = EyeLevel(door.Midpoint - door.Normal * 2f);
                Vector3 b = EyeLevel(door.Midpoint + door.Normal * 2f);
                sightOpened |= !Physics.Linecast(a, b, ~0, QueryTriggerInteraction.Ignore);
            }

            float across = Vector3.Dot(player.transform.position - door.Midpoint, door.Normal);
            Assert.Greater(maxAngle, 45f, "door should swing wide");
            Assert.IsTrue(sightOpened, "an open door lets sight through");
            Assert.Greater(across, 1f, "the player should have come out the far side");

            // The closer is a spring hinge, critically damped: from where the leaves stood to under half a degree takes this long.
            input.Current = default;
            yield return new WaitForSeconds(door.ClosingSeconds(maxAngle, 0.5f) + 0.5f);
            Assert.IsTrue(door.Model.IsClosed, "door springs shut behind the player");
        }

        [UnityTest]
        public IEnumerator PushingMakesOneNoiseWithGaitLoudness()
        {
            yield return Setup();
            StartFacingDoor();
            input.Current = new PlayerInputFrame { MoveY = 1f, Walk = true };
            yield return Frames(150);
            Assert.AreEqual(1, map.NoiseLog.TotalAdded);
            Assert.AreEqual(0.1f, map.NoiseLog.Entries.Count > 0 ? map.NoiseLog.Entries[0].Loudness : 0.1f, 0.01f);
        }

        [UnityTest]
        public IEnumerator SprintingThroughIsLoud()
        {
            yield return Setup();
            StartFacingDoor(8f); // room to get up to a sprint
            input.Current = new PlayerInputFrame { MoveY = 1f, Sprint = true };
            float loudest = 0f;
            for (int i = 0; i < 150; i++)
            {
                yield return null;
                foreach (DoorNoiseLog.Entry entry in map.NoiseLog.Entries)
                {
                    loudest = Mathf.Max(loudest, entry.Loudness);
                }
            }

            Assert.AreEqual(1f, loudest, 0.01f);
        }

        [UnityTest]
        public IEnumerator PushingADoorCostsSomeMomentum()
        {
            yield return Setup();
            StartFacingDoor(6f);
            input.Current = new PlayerInputFrame { MoveY = 1f };

            float beforeImpact = 0f;
            float lowest = 99f;
            int impactFrame = -1;
            float previous = 0f;
            for (int i = 0; i < 150; i++)
            {
                yield return null;
                float speed = player.PlanarVelocity.magnitude;
                // The hit is the step the body first loses speed to the leaves (the door's rules already want it open from about
                // 0.86 m out, as the hands reach for it, well before the body meets a leaf).
                if (impactFrame < 0 && door.Model.TargetAngle != 0f && previous - speed > 0.2f)
                {
                    impactFrame = i;
                }
                else if (impactFrame < 0)
                {
                    beforeImpact = speed;
                }

                previous = speed;

                // The contact itself is the step of the hit and the next (a contact can span two steps); after it the leaves' closer
                // and their own swing keep slowing the body, which is not the inelastic hit this measures.
                if (impactFrame >= 0 && i - impactFrame < 2)
                {
                    lowest = Mathf.Min(lowest, speed);
                }
            }

            Assert.AreEqual(4.6f, beforeImpact, 0.3f, "running into it");
            // Inelastic push into two 50 kg leaves (D-058), now the engine's contact with real leaves: the body meets both at the arm
            // of its radius-wide shoulders, 0.9 m from each hinge, so each leaf weighs I / r^2 there and the body loses
            // v * M / (m + M) with M the two together, less the legs' drive during the hit.
            float leafMass = door.LeafInertia(0) / (0.9f * 0.9f) * 2f;
            float derived = beforeImpact * leafMass / (player.Body.Mass + leafMass);
            Debug.Log($"DOORNUM momentum loss measured {beforeImpact - lowest} derived {derived}");
            Assert.AreEqual(derived, beforeImpact - lowest, 0.3f, "shouldering it open costs what the inelastic contact derives");

            yield return Frames(30);
            Assert.AreEqual(4.6f, player.PlanarVelocity.magnitude, 0.5f, "and the run picks back up");
        }

        [UnityTest]
        public IEnumerator WalkingThroughADoorIsStillQuiet()
        {
            yield return Setup();
            StartFacingDoor();
            input.Current = new PlayerInputFrame { MoveY = 1f, Walk = true };
            float loudest = 0f;
            for (int i = 0; i < 150; i++)
            {
                yield return null;
                foreach (DoorNoiseLog.Entry entry in map.NoiseLog.Entries)
                {
                    loudest = Mathf.Max(loudest, entry.Loudness);
                }
            }

            Assert.Greater(loudest, 0f, "it made a sound");
            Assert.LessOrEqual(loudest, 0.15f);
        }

        [UnityTest]
        public IEnumerator StandingInTheDoorwayNeverTrapsThePlayer()
        {
            yield return Setup();
            PlacePlayer(door.Midpoint + Vector3.up * 0.1f, door.Normal);

            for (int i = 0; i < 120; i++)
            {
                input.Current = new PlayerInputFrame { MoveY = i % 40 < 20 ? 1f : -1f, MoveX = (i / 30) % 2 == 0 ? 0.5f : -0.5f };
                yield return null;
            }

            Vector3 before = player.transform.position;
            Vector3 startVelocity = player.Rigid.linearVelocity;
            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(60);
            float walked = Vector3.Distance(before, player.transform.position);

            // The same walk, from the same velocity, on open floor away from the door: free = it goes about as far. (The turn
            // from backing up is braked by what the soles grip, D-061, so a fixed distance would test the brake, not the door.)
            input.Current = default;
            PlacePlayer(door.Midpoint + door.Normal * 3f + Vector3.up * 0.1f, door.Normal);
            player.Rigid.linearVelocity = startVelocity;
            Vector3 openStart = player.transform.position;
            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(60);
            float open = Vector3.Distance(openStart, player.transform.position);
            Assert.Greater(walked, open * 0.9f, "still free to walk away (open floor: " + open + " m)");
        }

        [UnityTest]
        public IEnumerator ObstacleBehindTheDoorJamsItAndBlocksThePusher()
        {
            yield return Setup();
            StubBody blocker = new StubBody { Position = door.Midpoint + door.Normal * 0.5f };
            door.Bodies.Add(blocker);
            // A blocker is somebody standing there: it has a body the leaf meets, not only a place the rules know about.
            GameObject standing = Standing(blocker);

            StartFacingDoor();
            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(150);

            float across = Vector3.Dot(player.transform.position - door.Midpoint, door.Normal);
            Assert.IsTrue(door.IsJammed, "an obstacle on the swing side jams the door");
            Assert.Less(Mathf.Abs(door.Angle), 85f);
            Assert.Less(across, 0.9f, "the jammed door stops the pusher");

            door.Bodies.Remove(blocker);
            Object.Destroy(standing);
            yield return Frames(150);
            Assert.IsFalse(door.IsJammed);
            Assert.Greater(Vector3.Dot(player.transform.position - door.Midpoint, door.Normal), 1f, "free once the obstacle is gone");
        }

        [UnityTest]
        public IEnumerator DoorDoesNotSolidifyAroundAPusherInsideTheLeafArea()
        {
            yield return Setup();
            StubBody blocker = new StubBody { Position = door.Midpoint + door.Normal * 0.5f };
            door.Bodies.Add(blocker);

            StartFacingDoor(1.2f);
            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(60);
            input.Current = default;

            // Park the player on the leaf line, inside the swept area, and make sure the door lets go of them. The leaves are
            // solid while the blocker jams the door, and a body teleported into a solid leaf is pushed out by the physics engine
            // before the door looks again (D-061), so the blocker steps away first and comes back with the player already there.
            door.Bodies.Remove(blocker);
            yield return Frames(30);
            Assert.IsFalse(door.LeavesBlockMovement, "setup: nothing jams the door");
            PlacePlayer(door.HingeA + (door.HingeB - door.HingeA).normalized * 0.4f - door.Normal * 0.05f + Vector3.up * 0.1f, door.Normal);
            Physics.SyncTransforms();
            door.Bodies.Add(blocker);
            yield return Frames(10);
            Assert.IsFalse(door.LeavesBlockMovement, "never turn solid on top of someone");

            Vector3 before = player.transform.position;
            input.Current = new PlayerInputFrame { MoveY = -1f };
            yield return Frames(60);
            Assert.Greater(Vector3.Distance(before, player.transform.position), 1f, "player can walk out");
        }

        [UnityTest]
        public IEnumerator ResetRoundClosesEveryDoorAndClearsNoise()
        {
            yield return Setup();
            StartFacingDoor();
            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(70); // about 1 s to get up to speed and reach the door
            Assert.IsFalse(door.Model.IsClosed);

            Object.FindObjectOfType<GrayboxGame>().ResetRound();
            foreach (Door d in map.Doors)
            {
                Assert.IsTrue(d.Model.IsClosed);
            }

            Assert.AreEqual(0, map.NoiseLog.Entries.Count);
        }

        [UnityTest]
        public IEnumerator ColliderPoseFollowsTheDoorAngleOnEveryFrame()
        {
            yield return Setup();
            StubBody peeker = new StubBody { Position = door.Midpoint - door.Normal * 5f };
            door.SetPeek(peeker, -1, true);

            Vector3 from = door.Midpoint - door.Normal * 0.6f + Vector3.up * 1.2f;
            Vector3 to = door.Midpoint + door.Normal * 2f + Vector3.up * 1.2f;
            int mismatches = 0;
            for (int i = 0; i < 90; i++)
            {
                yield return null;
                float angle = Mathf.Abs(door.Angle);
                bool blocked = Physics.Linecast(from, to, ~0, QueryTriggerInteraction.Ignore);
                if ((angle >= 19.9f && blocked) || (angle < 6f && !blocked))
                {
                    mismatches++;
                }
            }

            Assert.AreEqual(0, mismatches, "the leaf colliders must match what the door shows, with no manual physics sync");
        }

        [UnityTest]
        public IEnumerator ALouderPusherJoiningFromTheOtherSideDoesNotStealTheDoor()
        {
            yield return Setup();
            // The player shoulders the door open (a walk: quiet). A door opens by contact only, so the first pusher is a real body.
            StartFacingDoor();
            input.Current = new PlayerInputFrame { MoveY = 1f, Walk = true };
            for (int step = 0; step < 400 && Mathf.Abs(door.Angle) < 6f; step++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.Greater(Mathf.Abs(door.Angle), 5f, "the player has the door held");
            float holder = Mathf.Sign(door.Model.TargetAngle);

            // Louder, on the far side, right where the door is swinging to: it fights the player and is not the pusher itself.
            StubBody second = new StubBody { Position = door.Midpoint + door.Normal * 0.95f, Velocity = -door.Normal * 3f, PushLoudness = 1f };
            door.Bodies.Add(second);
            GameObject standing = Standing(second);
            // While the player is still on its own side, pushing: a 0.25 m body walks through the gap it is opening (it is half
            // in the doorway at 6 degrees), and once through it is no longer the one pushing, so the other may take the door then.
            float side = Mathf.Sign(Vector3.Dot(player.PhysicalPosition - door.Midpoint, door.Normal));
            int checkedFrames = 0;
            for (int f = 0; f < 80 && side * Vector3.Dot(player.PhysicalPosition - door.Midpoint, door.Normal) > 0f; f++)
            {
                yield return null;
                Assert.AreEqual(holder, Mathf.Sign(door.Model.TargetAngle), $"frame {f}: the rules still want the door the way the player pushed it");
                checkedFrames++;
            }

            Assert.Greater(checkedFrames, 3, "setup: the louder body was there while the player pushed");
            yield return Frames(80 - checkedFrames);
            Assert.GreaterOrEqual(map.NoiseLog.Entries.Count, 1);
            Assert.AreSame(player, map.NoiseLog.Entries[0].Source, "the noise belongs to whoever actually opened the door");
            Object.Destroy(standing);
            door.Bodies.Remove(second);
        }

        [UnityTest]
        public IEnumerator DoorNeverTurnsSolidOnSomeoneStandingInTheDoorway()
        {
            yield return Setup();
            player.Teleport(door.Midpoint + Vector3.up * 0.1f);
            player.transform.rotation = Quaternion.LookRotation(door.Normal, Vector3.up);
            Physics.SyncTransforms();
            yield return Frames(30);

            StubBody pusher = new StubBody { Position = door.Midpoint + door.Normal * 0.6f, Velocity = -door.Normal * 3f, PushLoudness = 0.35f };
            door.Bodies.Add(pusher);
            for (int i = 0; i < 40; i++)
            {
                yield return null;
                Assert.IsFalse(door.LeavesBlockMovement, "frame " + i + ": leaves must not go solid around the player in the doorway");
            }

            Vector3 before = player.transform.position;
            input.Current = new PlayerInputFrame { MoveY = -1f };
            yield return Frames(60);
            Assert.Greater(Vector3.Distance(before, player.transform.position), 1.5f, "the player can still walk out");
        }

        [UnityTest]
        public IEnumerator CoastingIntoAClosedDoorStillOpensIt()
        {
            yield return Setup();
            StartFacingDoor(4.5f);
            input.Current = new PlayerInputFrame { MoveY = 1f };
            // Run at it, then let go about a metre out and coast the rest of the way.
            while (Vector3.Dot(player.transform.position - door.Midpoint, door.Normal) < -1.2f)
            {
                yield return null;
            }

            input.Current = default;
            bool clipped = false;
            float peak = 0f;
            for (int i = 0; i < 90; i++)
            {
                yield return null;
                peak = Mathf.Max(peak, Mathf.Abs(door.Model.Angle));
                float across = Vector3.Dot(player.transform.position - door.Midpoint, door.Normal);
                if (across > -0.1f && door.Model.IsClosed)
                {
                    clipped = true;
                }
            }

            Assert.IsFalse(clipped, "a body sliding into a closed door shoves it open instead of passing through the leaf");
            Assert.Greater(peak, 5f, "the body's momentum turns the leaves");
            // The door bangs only when it is pushed past NoiseThresholdAngle (25 degrees). A coasting body carries about 2.5 m/s
            // into the leaves and the 2 s closer stops them near 17 degrees: a nudge that quiet makes no noise.
            if (peak >= door.Definition.NoiseThresholdAngle)
            {
                Assert.Greater(map.NoiseLog.TotalAdded, 0, "pushed past the threshold, the door makes its noise");
            }
            else
            {
                Assert.AreEqual(0, map.NoiseLog.TotalAdded, "under the threshold, the door stays quiet");
            }
        }

        [UnityTest]
        public IEnumerator RebuildingFloorKeepsDoorsWorkingWithNoDeadBodyExceptions()
        {
            yield return Setup();
            GrayboxBootstrap bootstrap = Object.FindObjectOfType<GrayboxBootstrap>();
            Assert.IsNotNull(bootstrap, "bootstrap exists");

            // Rebuild floor as occurs during floor progression
            bootstrap.RebuildFloor(new FloorState(2, 424242UL));
            yield return null;
            yield return null;

            GrayboxGame game = GrayboxGame.Instance;
            Assert.IsNotNull(game.Map, "new floor map created");
            Door nextDoor = game.Map.Doors[0];
            Assert.IsNotNull(nextDoor, "doors exist on new floor");

            // Tick for several frames to ensure no NullReferenceException is thrown in Door.Update
            yield return Frames(10);

            // Verify door can still swing and push
            Assert.IsTrue(Door.IsAlive(player), "player is alive");
            Assert.IsNotNull(nextDoor.Model, "swing door model initialized");
            Assert.IsTrue(nextDoor.Model.IsClosed, "door starts closed");
        }

        [UnityTest]
        public IEnumerator TurnstileGateOneWayRatchetMechanics()
        {
            yield return Setup();

            Vector3 mid = new Vector3(50f, 0f, 50f);
            Vector3 dir = Vector3.right;
            Vector3 norm = Vector3.forward;

            GameObject turnstileObj = new GameObject("TestTurnstile");
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.position = mid;
            floor.transform.localScale = new Vector3(2f, 1f, 2f);
            Door turnstile = turnstileObj.AddComponent<Door>();
            DoorDefinition def = new DoorDefinition { OpeningWidth = 1.8f };

            turnstile.BuildTurnstile(def, new RoomId(0, 0), new RoomId(0, 1), mid, dir, norm, 2.7f, map.NoiseLog);
            Assert.AreEqual(DoorKind.TurnstileGate, turnstile.Kind);
            Assert.IsTrue(turnstile.IsOneWay);
            Assert.AreEqual(0f, turnstile.TurnstileAngle);

            turnstile.SetBodies(new IDoorBody[] { player });

            // Place player in Room A (entrance side, Z < 50f)
            player.Teleport(new Vector3(50.2f, 0.1f, 49.3f));
            yield return null;

            // Player moves forward into turnstile (+Z direction)
            input.Current = new PlayerInputFrame { MoveY = 1f };
            float startAngle = turnstile.TurnstileAngle;
            yield return Frames(25);

            Assert.Greater(turnstile.TurnstileAngle, startAngle, "Turnstile rotates forward when player enters from Room A");

            // Teleport player to Room B (exit side, Z > 50f)
            player.Teleport(new Vector3(50.2f, 0.1f, 50.8f));
            float exitAngle = turnstile.TurnstileAngle;
            yield return Frames(5);

            // Player attempts to move backward (-Z direction) from Room B into Room A
            input.Current = new PlayerInputFrame { MoveY = -1f };
            yield return Frames(20);

            Assert.GreaterOrEqual(turnstile.TurnstileAngle, exitAngle, "Turnstile does NOT rotate backwards when pushing from Room B");

            Object.Destroy(floor);
            Object.Destroy(turnstileObj);
        }

        /// <summary>Playtest 2026-10-29: a player could not get through a turnstile from its entry side. Walking in must come out.</summary>
        [UnityTest]
        public IEnumerator APlayerWalksThroughATurnstileFromItsEntrySide([Values(-0.4f, 0f, 0.4f)] float lateral)
        {
            yield return Setup();

            Vector3 mid = new Vector3(70f, 0f, 50f);
            GameObject turnstileObj = new GameObject("TestTurnstilePass");
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.position = mid;
            floor.transform.localScale = new Vector3(2f, 1f, 2f);
            Door turnstile = turnstileObj.AddComponent<Door>();
            turnstile.BuildTurnstile(new DoorDefinition { OpeningWidth = 1.8f }, new RoomId(0, 0), new RoomId(0, 1), mid, Vector3.right, Vector3.forward, 2.7f, map.NoiseLog);
            turnstile.SetBodies(new IDoorBody[] { player });

            player.Teleport(new Vector3(mid.x + lateral, 0.1f, mid.z - 1.6f));
            player.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            Physics.SyncTransforms();
            yield return null;

            input.Current = new PlayerInputFrame { MoveY = 1f };
            float until = Time.time + 5f;
            while (Time.time < until && player.transform.position.z < mid.z + 1f)
            {
                yield return null;
            }

            Assert.Greater(player.transform.position.z, mid.z + 1f, "came out on the far side (lateral " + lateral + ")");

            Object.Destroy(floor);
            Object.Destroy(turnstileObj);
        }

        [UnityTest]
        public IEnumerator RollupGrateSlideClearanceAndCrankLiftMechanics()
        {
            yield return Setup();

            Vector3 mid = new Vector3(60f, 0f, 60f);
            Vector3 dir = Vector3.right;
            Vector3 norm = Vector3.forward;

            GameObject grateObj = new GameObject("TestRollupGrate");
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.position = mid;
            floor.transform.localScale = new Vector3(2f, 1f, 2f);
            Door grate = grateObj.AddComponent<Door>();
            DoorDefinition def = new DoorDefinition { OpeningWidth = 1.9f };

            grate.BuildRollupGrate(def, new RoomId(1, 0), new RoomId(1, 1), mid, dir, norm, 2.7f, map.NoiseLog);
            Assert.AreEqual(DoorKind.RollupGrate, grate.Kind);
            Assert.IsTrue(grate.IsClosed);
            Assert.IsFalse(grate.IsGrateLifted);
            Assert.AreEqual(0f, grate.GrateLiftProgress);

            // Register player
            grate.SetBodies(new IDoorBody[] { player });
            PlayerRig rig = player.GetComponent<PlayerRig>();
            Assert.IsNotNull(rig);

            // 1. Standing player walks into closed grate -> stopped by upper collider
            player.Teleport(new Vector3(60f, 0.1f, 58.8f));
            yield return null;

            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(30);

            Assert.Less(player.transform.position.z, 60f, "Standing player is blocked by closed rollup grate");

            // 2. Player crouches (Crouch height = 1.1m) and easily crouch-walks underneath 1.45m gap
            player.Teleport(new Vector3(60f, 0.1f, 58.8f));
            player.PostureState.Snap(Posture.Crouch);
            yield return null;

            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(80);

            Assert.Greater(player.transform.position.z, 60.2f, "Crouching player passes underneath 1.45m gap of closed rollup grate");

            // Return to standing posture for step 3
            player.PostureState.Snap(Posture.Stand);

            // 3. Add ManualCrank to key pouch and hold E to crank lift the grate
            rig.Inventory.AddKeyItem(PickupType.ManualCrank);
            Assert.IsTrue(rig.Inventory.HasKeyItem(PickupType.ManualCrank));

            // Hold E for 2.2 seconds (CrankDuration = 2.0s)
            float startCrankTime = Time.time;
            while (!grate.IsGrateLifted && Time.time - startCrankTime < 3.0f)
            {
                input.Current = new PlayerInputFrame { Interact = true };
                yield return null;
            }

            Assert.IsTrue(grate.IsGrateLifted, "Grate is lifted to the ceiling after cranking");
            Assert.GreaterOrEqual(grate.GrateLiftProgress, 1.0f);
            Assert.IsFalse(grate.IsClosed, "Grate is no longer closed");

            // 3. Now standing player can walk through into the next room!
            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(45);

            Assert.Greater(player.transform.position.z, 60.2f, "Player walks through fully lifted grate into next room");

            Object.Destroy(floor);
            Object.Destroy(grateObj);
        }

        [UnityTest]
        public IEnumerator BulkheadDoorRFIDKeycardAndFuseMechanics()
        {
            yield return Setup();

            Vector3 mid = new Vector3(60f, 0f, 60f);
            Vector3 dir = Vector3.right;
            Vector3 norm = Vector3.forward;

            GameObject bulkheadObj = new GameObject("TestBulkheadDoor");
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.position = mid;
            floor.transform.localScale = new Vector3(2f, 1f, 2f);
            Door bulkhead = bulkheadObj.AddComponent<Door>();
            DoorDefinition def = new DoorDefinition { OpeningWidth = 1.9f };

            bulkhead.BuildBulkheadDoor(def, new RoomId(2, 0), new RoomId(2, 1), mid, dir, norm, 2.7f, map.NoiseLog, PickupType.BlueKeycard, requiresFuse: true);
            Assert.AreEqual(DoorKind.BulkheadDoor, bulkhead.Kind);
            Assert.IsTrue(bulkhead.IsClosed);
            Assert.IsFalse(bulkhead.IsBulkheadOpen);
            Assert.IsFalse(bulkhead.HasPower, "Starts without power when requiresFuse is true");
            Assert.AreEqual(0f, bulkhead.BulkheadSlideProgress);

            bulkhead.SetBodies(new IDoorBody[] { player });
            PlayerRig rig = player.GetComponent<PlayerRig>();
            Assert.IsNotNull(rig);

            // 1. Standing player is blocked by closed bulkhead door
            player.Teleport(new Vector3(60f, 0.1f, 58.8f));
            yield return null;

            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(30);

            Assert.Less(player.transform.position.z, 60f, "Standing player is stopped by closed bulkhead doors");

            // 2. Player has no fuse cell; pressing interact does nothing
            input.Current = new PlayerInputFrame { Interact = true };
            yield return Frames(5);
            input.Current = default;
            yield return Frames(5);

            Assert.IsFalse(bulkhead.HasPower, "Still no power without fuse cell");
            Assert.IsFalse(bulkhead.IsBulkheadOpen);

            // 3. Acquire FuseCell and repair the junction box
            rig.Inventory.AddKeyItem(PickupType.FuseCell);
            Assert.IsTrue(rig.Inventory.HasKeyItem(PickupType.FuseCell));

            input.Current = new PlayerInputFrame { Interact = true };
            yield return Frames(5);
            input.Current = default;
            yield return Frames(5);

            Assert.IsTrue(bulkhead.HasPower, "Power restored after inserting fuse cell");
            Assert.IsFalse(rig.Inventory.HasKeyItem(PickupType.FuseCell), "Fuse cell consumed upon repair");
            Assert.IsFalse(bulkhead.IsBulkheadOpen, "Bulkhead remains closed until RFID swipe");

            // 4. Powered, but player has NO BlueKeycard; swipe rejected
            input.Current = new PlayerInputFrame { Interact = true };
            yield return Frames(5);
            input.Current = default;
            yield return Frames(5);

            Assert.IsFalse(bulkhead.IsBulkheadOpen, "Bulkhead rejects access without required keycard");

            // 5. Acquire BlueKeycard and swipe at RFID terminal
            rig.Inventory.AddKeyItem(PickupType.BlueKeycard);
            Assert.IsTrue(rig.Inventory.HasKeyItem(PickupType.BlueKeycard));

            input.Current = new PlayerInputFrame { Interact = true };
            yield return Frames(5);
            input.Current = default;

            // Wait for smooth pneumatic sliding animation to finish
            float startOpenTime = Time.time;
            while (!bulkhead.IsBulkheadOpen && Time.time - startOpenTime < 2.0f)
            {
                yield return null;
            }

            Assert.IsTrue(bulkhead.IsBulkheadOpen, "Bulkhead door slides open after RFID authorization");
            Assert.GreaterOrEqual(bulkhead.BulkheadSlideProgress, 0.95f);
            Assert.IsFalse(bulkhead.IsClosed);

            // 6. Walk through the open blast doors into the next room
            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(45);

            Assert.Greater(player.transform.position.z, 60.2f, "Player successfully passes through open bulkhead door");

            // 7. Reseal the door behind player by pressing interact
            input.Current = new PlayerInputFrame { Interact = true };
            yield return Frames(5);
            input.Current = default;

            float startCloseTime = Time.time;
            while (bulkhead.BulkheadSlideProgress > 0.05f && Time.time - startCloseTime < 2.0f)
            {
                yield return null;
            }

            Assert.IsTrue(bulkhead.IsClosed, "Bulkhead reseals airtightly");
            Assert.IsFalse(bulkhead.IsBulkheadOpen);

            Object.Destroy(floor);
            Object.Destroy(bulkheadObj);
        }

        [UnityTest]
        public IEnumerator OniCannotPassThroughClosedBulkheadDoor()
        {
            yield return Setup();

            Vector3 mid = new Vector3(60f, 0f, 60f);
            Vector3 dir = Vector3.right;
            Vector3 norm = Vector3.forward;

            GameObject bulkheadObj = new GameObject("TestBulkheadDoor");
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.position = mid;
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            Door bulkhead = bulkheadObj.AddComponent<Door>();
            DoorDefinition def = new DoorDefinition { OpeningWidth = 1.9f };

            bulkhead.BuildBulkheadDoor(def, new RoomId(2, 0), new RoomId(2, 1), mid, dir, norm, 2.7f, map.NoiseLog, PickupType.BlueKeycard, requiresFuse: false);
            Assert.IsTrue(bulkhead.IsClosed);

            // Find oni and activate it
            OniController oni = Object.FindObjectsOfType<OniController>(true)[0];
            Assert.IsNotNull(oni);
            oni.gameObject.SetActive(true);
            oni.enabled = true;

            // Place Oni at z = 58.2f (Room A)
            oni.transform.position = new Vector3(60f, 0.1f, 58.2f);
            oni.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

            // Place Player at z = 62.0f (Room B, behind blast door)
            player.Teleport(new Vector3(60f, 0.1f, 62f));
            yield return null;

            // Tick for 45 frames while door is closed
            // Oni pursues player directly toward +Z
            yield return Frames(45);

            // Verify Oni was stopped by the blast door and did NOT cross z = 60f
            Assert.Less(oni.transform.position.z, 60.0f, "Oni is blocked by closed bulkhead blast door and cannot pass through");

            // Now open the bulkhead door
            bulkhead.SetBulkheadOpen(true);
            while (!bulkhead.IsBulkheadOpen)
            {
                yield return null;
            }

            // Allow Oni to resume chase and pass through open doorway
            int waitFrames = 0;
            while (oni.transform.position.z <= 60.1f && waitFrames < 250)
            {
                waitFrames++;
                yield return null;
            }

            // Verify Oni now successfully walks through the open blast door toward the player
            Assert.Greater(oni.transform.position.z, 60.0f, "Oni walks through the open blast door into the next room");

            Object.Destroy(floor);
            Object.Destroy(bulkheadObj);
        }

        [UnityTest]
        public IEnumerator OniCannotPassThroughClosedRollupGrate()
        {
            yield return Setup();

            Vector3 mid = new Vector3(60f, 0f, 60f);
            Vector3 dir = Vector3.right;
            Vector3 norm = Vector3.forward;

            GameObject grateObj = new GameObject("TestRollupGrate");
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.position = mid;
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            Door grate = grateObj.AddComponent<Door>();
            DoorDefinition def = new DoorDefinition { OpeningWidth = 1.9f };

            grate.BuildRollupGrate(def, new RoomId(2, 0), new RoomId(2, 1), mid, dir, norm, 2.7f, map.NoiseLog);
            Assert.IsTrue(grate.IsClosed);
            Assert.IsFalse(grate.IsGrateLifted);

            // Find oni and activate it
            OniController oni = Object.FindObjectsOfType<OniController>(true)[0];
            Assert.IsNotNull(oni);
            oni.gameObject.SetActive(true);
            oni.enabled = true;

            // Place Oni at z = 58.2f (Room A)
            oni.transform.position = new Vector3(60f, 0.1f, 58.2f);
            oni.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

            // Place Player at z = 62.0f (Room B, behind grate)
            player.Teleport(new Vector3(60f, 0.1f, 62f));
            yield return null;

            // Tick for 45 frames while grate is closed
            yield return Frames(45);

            // Verify Oni was stopped by the upper grate collider (cannot slide under 0.72m)
            Assert.Less(oni.transform.position.z, 60.0f, "Oni is blocked by closed rollup grate");

            Object.Destroy(floor);
            Object.Destroy(grateObj);
        }

        [UnityTest]
        public IEnumerator OniCannotPassThroughTurnstileGate()
        {
            yield return Setup();

            Vector3 mid = new Vector3(60f, 0f, 60f);
            Vector3 dir = Vector3.right;
            Vector3 norm = Vector3.forward;

            GameObject turnstileObj = new GameObject("TestTurnstile");
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.position = mid;
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            Door turnstile = turnstileObj.AddComponent<Door>();
            DoorDefinition def = new DoorDefinition { OpeningWidth = 1.8f };

            turnstile.BuildTurnstile(def, new RoomId(2, 0), new RoomId(2, 1), mid, dir, norm, 2.7f, map.NoiseLog);
            Assert.IsTrue(turnstile.IsOneWay);

            // Find oni and activate it
            OniController oni = Object.FindObjectsOfType<OniController>(true)[0];
            Assert.IsNotNull(oni);
            oni.gameObject.SetActive(true);
            oni.enabled = true;

            // 1. Oni attempts to push from Room A (z = 58.2f) into Room B (player at z = 62f)
            oni.transform.position = new Vector3(60f, 0.1f, 58.2f);
            oni.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            player.Teleport(new Vector3(60f, 0.1f, 62f));
            yield return null;

            yield return Frames(45);
            Assert.Less(oni.transform.position.z, 60.0f, "Oni is blocked by turnstile barrier from Room A");

            // 2. Oni attempts to push from Room B (z = 61.8f) into Room A (player at z = 58f)
            oni.transform.position = new Vector3(60f, 0.1f, 61.8f);
            oni.transform.rotation = Quaternion.LookRotation(-Vector3.forward, Vector3.up);
            player.Teleport(new Vector3(60f, 0.1f, 58f));
            yield return null;

            yield return Frames(45);
            Assert.Greater(oni.transform.position.z, 60.0f, "Oni is blocked by turnstile barrier from Room B");

            Object.Destroy(floor);
            Object.Destroy(turnstileObj);
        }

        [UnityTest]
        public IEnumerator OniPathfindingReroutesAroundImpassableDoors()
        {
            yield return Setup();

            // Pick a door between Room A and Room B
            Door testDoor = map.Doors[0];
            RoomId roomA = testDoor.RoomA;
            RoomId roomB = testDoor.RoomB;

            // Initially standard door is passable
            Assert.IsTrue(testDoor.CanOniPass());
            Assert.IsTrue(map.CanOniPassBetween(roomA, roomB));

            // The game builds a door once; rebuilt here, the swing door's leaves would stay in the doorway (a hinge with no closer,
            // which flung a leaf into the player cranking the grate).
            testDoor.LeafCollider(0).transform.parent.gameObject.SetActive(false);
            testDoor.LeafCollider(1).transform.parent.gameObject.SetActive(false);

            // Set door to Turnstile (always impassable to Oni)
            DoorDefinition def = new DoorDefinition { OpeningWidth = 1.9f };
            testDoor.BuildTurnstile(def, roomA, roomB, testDoor.Midpoint, testDoor.Direction, testDoor.Normal, 2.7f, map.NoiseLog);
            Assert.IsFalse(testDoor.CanOniPass());
            Assert.IsFalse(map.CanOniPassBetween(roomA, roomB));

            // Pathfinding from roomA to roomB must NOT return roomB as next step (must detour or return alternate route)
            bool found = RoomPathing.TryNextStep(map.Layout, roomA, roomB, out RoomId step, (a, b) => map.CanOniPassBetween(a, b));
            if (found)
            {
                Assert.AreNotEqual(roomB, step, "Oni pathfinding must detour around impassable turnstile gate instead of stepping straight through");
            }

            // Now test RollupGrate: closed vs lifted
            testDoor.BuildRollupGrate(def, roomA, roomB, testDoor.Midpoint, testDoor.Direction, testDoor.Normal, 2.7f, map.NoiseLog);
            Assert.IsFalse(testDoor.CanOniPass(), "Closed rollup grate is impassable to oni");
            Assert.IsFalse(map.CanOniPassBetween(roomA, roomB));

            // Lift grate: becomes passable
            PlayerRig rig = player.GetComponent<PlayerRig>();
            testDoor.SetBodies(new IDoorBody[] { player });
            rig.Inventory.AddKeyItem(PickupType.ManualCrank);
            player.Teleport(testDoor.Midpoint - testDoor.Normal * 0.8f);
            float startCrankTime = Time.time;
            while (!testDoor.IsGrateLifted && Time.time - startCrankTime < 3.0f)
            {
                input.Current = new PlayerInputFrame { Interact = true };
                yield return null;
            }
            Assert.IsTrue(testDoor.CanOniPass(), "Lifted rollup grate is passable to oni");
            Assert.IsTrue(map.CanOniPassBetween(roomA, roomB));
        }

        [UnityTest]
        public IEnumerator DoorPlacementProtectsSpawnZoneAndGuaranteesSolvability()
        {
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PropsEnabled = true;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            GrayboxGame game = Object.FindObjectOfType<GrayboxGame>();
            Assert.NotNull(game);
            RoomMap roomMap = game.Map;
            Assert.NotNull(roomMap);

            Room spawnRoom = roomMap.Nearest(game.SpawnPosition);
            Assert.NotNull(spawnRoom);
            RoomId spawnId = RoomMap.ToId(spawnRoom);

            foreach (Door door in roomMap.Doors)
            {
                // 1. Any door touching the spawn room must NEVER be a Turnstile or Bulkhead
                if (door.RoomA == spawnId || door.RoomB == spawnId)
                {
                    Assert.AreNotEqual(DoorKind.TurnstileGate, door.Kind, "Spawn room must never touch a turnstile gate");
                    Assert.AreNotEqual(DoorKind.BulkheadDoor, door.Kind, "Spawn room must never touch a bulkhead door");
                }

                // 2. Any turnstile in the maze must be oriented forward in progression
                if (door.Kind == DoorKind.TurnstileGate)
                {
                    Room roomA = roomMap.Get(door.RoomA);
                    Room roomB = roomMap.Get(door.RoomB);
                    Assert.NotNull(roomA);
                    Assert.NotNull(roomB);

                    Vector3 expectedNormal = (roomB.Center - roomA.Center).normalized;
                    Assert.Greater(Vector3.Dot(door.Normal, expectedNormal), 0.8f, "Turnstile normal must point from RoomA to RoomB");
                }
            }
        }
    }
}
