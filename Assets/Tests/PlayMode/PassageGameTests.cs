using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// One oni discovers a player in a low passage from its own eyes and ears, then crawls in after them or runs
    /// around to the far mouth and waits. Nothing here shares another oni's memory.
    /// </summary>
    public class PassagePlayTests
    {
        private OniController oni;
        private OniController ally;
        private PlayerController player;
        private ScriptedPlayerInput input;
        private GrayboxGame game;
        private RoomMap map;
        private Room room;
        private PassageInfo passage;

        private IEnumerator Setup()
        {
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PropsEnabled = false;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            for (int i = 0; i < onis.Length; i++)
            {
                onis[i].enabled = false;

                // The first frames after loading already ran the onis: drop whatever they glimpsed of the spawn.
                onis[i].ResetOni();
            }

            oni = onis[0];
            ally = onis.Length > 1 ? onis[1] : null;
            game = Object.FindObjectOfType<GrayboxGame>();
            map = game.Map;
            player = Object.FindObjectOfType<PlayerController>();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            Object.FindObjectOfType<PlayerPressure>().SafeSeconds = 1000000f;
            room = map.Nearest(player.transform.position);
            Time.captureFramerate = 60;

            // Crouch in the open, then put a crawl along X through the room's middle.
            player.Teleport(room.Center + new Vector3(-4f, 0.1f, 0f));
            player.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            input.Current.Crouch = true;
            yield return null;
            for (int i = 0; i < 60 && player.CurrentHeight > 1.12f; i++)
            {
                yield return null;
            }

            GrayboxProps.Spawn(PropKind.LowPassage, room.Center, true, map, null);
            passage = map.Passages[0];
            Physics.SyncTransforms();
            yield return null;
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

        /// <summary>Puts the crouching player at a spot (the crawl's roof is only 1.2 m off the floor).</summary>
        private void StandPlayerAt(Vector3 position)
        {
            player.Teleport(position);
            player.PostureState.Snap(Posture.Crouch);
            Physics.SyncTransforms();
        }

        private void PlaceOni(Vector3 position, Vector3 facing)
        {
            oni.transform.position = new Vector3(position.x, room.Center.y + 1f, position.z);
            oni.transform.rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
            Physics.SyncTransforms();
        }

        private void PlaceAlly(Vector3 position)
        {
            ally.transform.position = new Vector3(position.x, room.Center.y + 1f, position.z);
            ally.transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            ally.enabled = false;
            Physics.SyncTransforms();
        }

        /// <summary>Skips the coin toss for the behaviour tests; the choice itself is covered by PassageGameTests.</summary>
        private void ForcePlan(PassagePlan plan)
        {
            AllySeen because = plan == PassagePlan.Flank ? AllySeen.InPassage : AllySeen.AtFarMouth;
            oni.PassagePlay.Begin(0, 0, 0, because, oni.Intel.Passages, null);
            Assert.AreEqual(plan, oni.PassagePlay.Plan);
        }

        private bool AtMouth(int end, float standOff, float within)
        {
            passage.Mouth(end, standOff, out float x, out float z);
            float dx = x - oni.transform.position.x;
            float dz = z - oni.transform.position.z;
            return dx * dx + dz * dz <= within * within;
        }

        /// <summary>Deep enough in the crawl that its roof hides the crouching player from both mouths.</summary>
        private Vector3 HiddenSpot => room.Center + new Vector3(0.45f, 0.1f, 0f);

        [UnityTest]
        public IEnumerator NoGameWithoutPerception()
        {
            yield return Setup();
            StandPlayerAt(room.Center + new Vector3(-1f, 0.1f, 0f));
            yield return Frames(40);

            // Facing away, standing still: it neither sees nor hears the crouching player.
            oni.TurnSharpness = 0f;
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            PlaceOni(new Vector3(-4f, 0f, 0f), Vector3.left);
            oni.enabled = true;

            for (int i = 0; i < 180; i++)
            {
                yield return null;
                Assert.IsFalse(oni.PassagePlay.Active, "frame " + i + ": a game started without seeing or hearing the player");
            }
        }

        [UnityTest]
        public IEnumerator SeeingThePlayerGoInStartsAGame()
        {
            yield return Setup();
            StandPlayerAt(room.Center + new Vector3(-1f, 0.1f, 0f));
            PlaceOni(new Vector3(-4f, 0f, 0f), Vector3.right);
            oni.enabled = true;

            bool started = false;
            for (int i = 0; i < 120 && !started; i++)
            {
                yield return null;
                started = oni.PassagePlay.Active;
            }

            Assert.IsTrue(started, "seeing the player in the crawl starts the game within 2 s");
            Assert.AreNotEqual(PassagePlan.None, oni.PassagePlay.Plan);
            Assert.AreEqual(0, oni.PassagePlay.EntryMouth, "it enters by the mouth it is nearest");
        }

        [UnityTest]
        public IEnumerator AFlankingOniWaitsAtTheFarMouth()
        {
            yield return Setup();
            StandPlayerAt(HiddenSpot);
            ForcePlan(PassagePlan.Flank);
            PlaceOni(new Vector3(-4f, 0f, 0f), Vector3.right);
            oni.enabled = true;

            // HiddenSpot is hidden from the far mouth's waiting spot by about a centimetre of roof. A rigid oni carries its
            // speed round the far end (D-061; the baseline took the same arc) and can come to rest a few centimetres off
            // the spot, where it sees the player and goes in after them: that is the game working, not a failed flank. So
            // the walk is judged up to arriving or first seeing the player, whichever comes first.
            float lowest = oni.CurrentHeight;
            bool arrived = false;
            bool spotted = false;
            for (int i = 0; i < 240 && !arrived && !spotted; i++)
            {
                yield return null;
                lowest = Mathf.Min(lowest, oni.CurrentHeight);
                arrived = AtMouth(1, oni.Passage.StandOff, 0.5f);
                spotted = oni.CanSeePlayer;
            }

            Assert.IsTrue(arrived || (spotted && AtMouth(1, oni.Passage.StandOff, 1.5f)), "it reaches the far mouth within 4 s");
            Assert.GreaterOrEqual(lowest, 2.1f, "the whole way is on its feet, not through the crawl");
            Assert.AreEqual(PassagePlan.Flank, oni.PassagePlay.Plan);
        }

        [UnityTest]
        public IEnumerator FlankTimesOutIntoFollow()
        {
            yield return Setup();
            StandPlayerAt(HiddenSpot);

            // A crate fills the spot outside the far mouth: the flank can never arrive and wait there.
            passage.Mouth(1, oni.Passage.StandOff, out float x, out float z);
            GrayboxProps.Spawn(PropKind.Crate, new Vector3(x, room.Center.y, z), false, map, null);
            Physics.SyncTransforms();

            ForcePlan(PassagePlan.Flank);
            PlaceOni(new Vector3(-4f, 0f, 0f), Vector3.right);
            oni.enabled = true;

            bool flipped = false;
            int limit = Mathf.CeilToInt((oni.Passage.WaitSeconds + 3f) * 60f);
            for (int i = 0; i < limit && !flipped; i++)
            {
                yield return null;
                flipped = oni.PassagePlay.Plan == PassagePlan.Follow;
            }

            Assert.IsTrue(flipped, "a flank that cannot reach its mouth gives up and follows instead");
            Assert.AreEqual(1, oni.PassagePlay.EntryMouth, "it goes in from the far side after all");

            float moved = 0f;
            for (int i = 0; i < 180 && moved < 0.2f; i++)
            {
                yield return null;
                moved = Mathf.Max(moved, oni.PlanarVelocity.magnitude);
            }

            Assert.Greater(moved, 0.2f, "it keeps moving instead of idling");
        }

        [UnityTest]
        public IEnumerator SeeingAnAllyInThePassageMeansFlank()
        {
            yield return Setup();
            Assert.IsNotNull(ally, "the maze spawns two onis");
            StandPlayerAt(room.Center + new Vector3(-2f, 0.1f, 0.55f));
            PlaceAlly(room.Center);
            PlaceOni(new Vector3(-4f, 0f, 0f), Vector3.right);
            oni.enabled = true;

            // Five fresh triggers against an empty habit record: only the sight of the ally can make every one a flank.
            for (int cycle = 0; cycle < 5; cycle++)
            {
                oni.PassagePlay.Clear();
                PlaceOni(new Vector3(-4f, 0f, 0f), Vector3.right);

                bool started = false;
                for (int i = 0; i < 120 && !started; i++)
                {
                    yield return null;
                    started = oni.PassagePlay.Active;
                }

                Assert.IsTrue(started, "cycle " + cycle + ": the game starts");
                Assert.AreEqual(PassagePlan.Flank, oni.PassagePlay.Plan, "cycle " + cycle + ": an ally already inside sends it around");
            }
        }

        [UnityTest]
        public IEnumerator LosingThePlayerEndsTheGame()
        {
            yield return Setup();
            // The passage is 1.2 m between its walls: the standard oni's shoulder plates (1.34 m across, D-061) no longer fit it,
            // so the oni that follows the player in is a Stalker body (radius 0.32, shoulders inside its capsule).
            oni.ApplyArchetype(OniArchetype.Stalker);
            StandPlayerAt(HiddenSpot);
            ForcePlan(PassagePlan.Follow);
            PlaceOni(new Vector3(-4f, 0f, 0f), Vector3.right);
            oni.enabled = true;
            yield return Frames(5);

            Room elsewhere = room.Neighbors[0];
            StandPlayerAt(elsewhere.Center + new Vector3(0f, 0.1f, 0f));

            bool ended = false;
            int limit = Mathf.CeilToInt((oni.Passage.WaitSeconds + 5f) * 60f);
            for (int i = 0; i < limit && !ended; i++)
            {
                yield return null;
                ended = !oni.PassagePlay.Active;
            }

            Assert.IsTrue(ended, "coming out with nothing in sight ends the game");
            Assert.IsFalse(oni.LastIntent.Hold, "and it goes back to its own hunt, not a guard post");
        }

        [UnityTest]
        public IEnumerator ResetDuringFlankClearsIt()
        {
            yield return Setup();
            StandPlayerAt(HiddenSpot);
            ForcePlan(PassagePlan.Flank);
            PlaceOni(new Vector3(-4f, 0f, 0f), Vector3.right);
            oni.enabled = true;
            yield return Frames(30);
            Assert.IsTrue(oni.PassagePlay.Active);

            game.ResetRound();
            yield return null;

            Assert.IsFalse(oni.PassagePlay.Active, "a reset ends the passage game");
            Assert.AreEqual(0, oni.Intel.Passages.Through(0), "the run's habits are gone");
            Assert.AreEqual(0, oni.Intel.Passages.Reverse(0));
            Assert.AreEqual(Posture.Stand, oni.PostureState.Target, "it stands again");
        }

        [UnityTest]
        public IEnumerator EmergingAtTheFarEndRecordsThrough()
        {
            yield return Setup();
            StandPlayerAt(HiddenSpot);
            ForcePlan(PassagePlan.Flank);
            PlaceOni(new Vector3(-4f, 0f, 0f), Vector3.right);
            oni.enabled = true;

            bool arrived = false;
            for (int i = 0; i < 240 && !arrived; i++)
            {
                yield return null;
                arrived = AtMouth(1, oni.Passage.StandOff, 0.5f);
            }

            Assert.IsTrue(arrived, "the flank reaches the far mouth");
            StandPlayerAt(room.Center + new Vector3(2.4f, 0.1f, 0f));

            int limit = Mathf.CeilToInt((oni.Passage.WaitSeconds + 3f) * 60f);
            for (int i = 0; i < limit && oni.Intel.Passages.Through(0) == 0; i++)
            {
                yield return null;
            }

            Assert.AreEqual(1, oni.Intel.Passages.Through(0), "out the far mouth counts as going through");
            Assert.IsFalse(oni.PassagePlay.Active, "and the game is over");
        }
    }
}
