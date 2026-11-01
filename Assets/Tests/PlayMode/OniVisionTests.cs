using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;

namespace HideNSeek.Tests
{
    public class OniVisionTests
    {
        private PlayerController player;
        private PlayerHealth health;
        private ScriptedPlayerInput input;
        private OniController oni;
        private RoomMap map;

        private IEnumerator Setup()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            oni = onis[0];
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].gameObject.SetActive(false);
            }

            player = Object.FindObjectOfType<PlayerController>();
            health = Object.FindObjectOfType<PlayerHealth>();
            health.MaxHealth = 999;
            health.ResetHealth();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            map = Object.FindObjectOfType<GrayboxGame>().Map;
            Time.captureFramerate = 60;
            Physics.SyncTransforms();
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

        private void Freeze()
        {
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            oni.TurnSharpness = 0f; // a stopped oni still turns toward its goal; these checks need a fixed facing
        }

        private void PlaceOni(Vector3 position, Vector3 facing)
        {
            oni.ResetOni();
            oni.transform.position = position + Vector3.up;
            oni.transform.rotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z), Vector3.up);
            Physics.SyncTransforms();
        }

        private void PlacePlayer(Vector3 position, Vector3 facing)
        {
            player.Teleport(position + Vector3.up * 0.1f);
            player.transform.rotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z), Vector3.up);
            Physics.SyncTransforms();
        }

        private Vector3 RoomCenter => map.Get(new RoomId(1, 1)).Center;

        [UnityTest]
        public IEnumerator SightFollowsFacingWithinTheCone()
        {
            yield return Setup();
            oni.enabled = false;
            Vector3 c = RoomCenter;
            PlacePlayer(c + Vector3.right * 3f, Vector3.left);

            PlaceOni(c - Vector3.right * 3f, Vector3.right);
            Assert.IsTrue(oni.EvaluateSight(), "facing the player");

            PlaceOni(c - Vector3.right * 3f, Vector3.left);
            Assert.IsFalse(oni.EvaluateSight(), "back turned");

            PlaceOni(c - Vector3.right * 3f, Quaternion.Euler(0f, -50f, 0f) * Vector3.right);
            Assert.IsTrue(oni.EvaluateSight(), "50 degrees off is still inside the 60 degree half angle");

            PlaceOni(c - Vector3.right * 3f, Quaternion.Euler(0f, -75f, 0f) * Vector3.right);
            Assert.IsFalse(oni.EvaluateSight(), "75 degrees off is outside it");
        }

        [UnityTest]
        public IEnumerator ClosedDoorBlocksTheOnisSight()
        {
            yield return Setup();
            oni.enabled = false;
            Door door = map.Doors[0];
            PlaceOni(door.Midpoint - door.Normal * 2f, door.Normal);
            PlacePlayer(door.Midpoint + door.Normal * 2f, -door.Normal);
            Assert.IsFalse(oni.EvaluateSight(), "a closed door hides the player");
        }

        [UnityTest]
        public IEnumerator OniFacingAPlayerInTheSameRoomChasesAndCatches()
        {
            yield return Setup();
            Vector3 c = RoomCenter;
            PlacePlayer(c + Vector3.right * 3f, Vector3.left);
            PlaceOni(c - Vector3.right * 3f, Vector3.right);

            float start = Time.time;
            while (health.CurrentHealth == health.MaxHealth && Time.time - start < 6f)
            {
                yield return null;
            }

            Assert.Less(health.CurrentHealth, health.MaxHealth, "a visible player should be caught");
        }

        [UnityTest]
        public IEnumerator QuietPlayerBehindTheOniAtADistanceIsNotNoticed()
        {
            yield return Setup();
            Freeze();
            Vector3 c = RoomCenter;
            PlaceOni(c + Vector3.right * 3f, Vector3.right);
            PlacePlayer(c - Vector3.right * 3f, Vector3.right);
            yield return Frames(180);

            Assert.AreEqual(health.MaxHealth, health.CurrentHealth);
            Assert.AreNotEqual(OniState.Chase, oni.State, "6 m behind and silent: not noticed as a chase target");
            Assert.IsFalse(oni.CanSeePlayer);
        }

        [UnityTest]
        public IEnumerator PlayerRightBehindTheOniIsNoticedAtCloseRange()
        {
            yield return Setup();
            Freeze();
            Vector3 c = RoomCenter;
            PlaceOni(c + Vector3.right * 1f, Vector3.right);
            PlacePlayer(c - Vector3.right * 0.2f, Vector3.right);
            yield return Frames(30);

            Assert.AreEqual(OniState.Chase, oni.State);
        }

        [UnityTest]
        public IEnumerator SprintingBehindAClosedDoorIsHeardButWalkingIsNot()
        {
            yield return Setup();
            Freeze();
            Door door = map.Doors[0];

            // Let the player land first: dropping 0.1 m after a teleport counts as a loud landing.
            PlacePlayer(door.Midpoint + door.Normal * 3f, door.Normal);
            yield return Frames(60);

            PlaceOni(door.Midpoint - door.Normal * 2f, door.Normal);
            input.Current = new PlayerInputFrame { MoveY = 1f, Sprint = true };
            yield return Frames(30);
            Assert.IsFalse(oni.CanSeePlayer, "the door hides the player");
            Assert.AreEqual(OniState.Chase, oni.State, "but sprinting is loud enough to hear through it");

            PlacePlayer(door.Midpoint + door.Normal * 3f, door.Normal);
            input.Current = new PlayerInputFrame { MoveY = 1f, Walk = true };
            yield return Frames(60);

            PlaceOni(door.Midpoint - door.Normal * 2f, door.Normal);
            yield return Frames(30);
            Assert.AreEqual(OniState.Patrol, oni.State, "walking behind a closed door is silent");
        }

        [UnityTest]
        public IEnumerator OniFollowsAFleeingPlayerThroughADoor()
        {
            yield return Setup();
            Door door = map.Doors[0];
            Room roomA = map.Get(door.RoomA);
            Room roomB = map.Get(door.RoomB);

            PlacePlayer(door.Midpoint - door.Normal * 2f, door.Normal);
            PlaceOni(door.Midpoint - door.Normal * 6f, door.Normal);
            input.Current = new PlayerInputFrame { MoveY = 1f, Sprint = true };

            float start = Time.time;
            bool crossed = false;
            while (Time.time - start < 10f && !crossed)
            {
                yield return null;
                crossed = map.Nearest(oni.transform.position) == roomB;
            }

            Assert.IsTrue(crossed, "the oni should push through the door after the player (started in " + roomA.Coord + ")");
        }

        [UnityTest]
        public IEnumerator OniNeverStandsStillExceptWhileScanning()
        {
            yield return Setup();
            Room[] rooms = Object.FindObjectsOfType<Room>();
            System.Random rng = new System.Random(77);
            Vector3 last = oni.transform.position;
            float still = 0f;
            float worst = 0f;
            string worstWhere = "";
            float nextTeleport = 0f;

            for (int frame = 0; frame < 60 * 90; frame++)
            {
                if (Time.time >= nextTeleport)
                {
                    nextTeleport = Time.time + 10f;
                    Room room = rooms[rng.Next(rooms.Length)];
                    PlacePlayer(room.Center + new Vector3((float)(rng.NextDouble() - 0.5) * 8f, 0f, (float)(rng.NextDouble() - 0.5) * 8f), Vector3.forward);
                }

                yield return null;

                float moved = Vector3.Distance(oni.transform.position, last);
                last = oni.transform.position;
                float toPlayer = Vector3.Distance(
                    new Vector3(oni.transform.position.x, 0f, oni.transform.position.z),
                    new Vector3(player.transform.position.x, 0f, player.transform.position.z));

                // Standing on top of the player is attacking, not idling.
                if (moved > 0.005f || oni.IsScanning || oni.IsHolding || toPlayer < 2f)
                {
                    still = 0f;
                }
                else
                {
                    still += Time.deltaTime;
                    if (still > worst)
                    {
                        worst = still;
                        worstWhere = "t=" + Time.time.ToString("F1") + " state=" + oni.State + " toPlayer=" + toPlayer.ToString("F1") +
                                     " oni=" + oni.transform.position + " room=" + oni.CurrentRoom.Coord + " sees=" + oni.CanSeePlayer;
                    }
                }
            }

            Assert.Less(worst, 2.5f, "the oni stood still for " + worst.ToString("F1") + " s without scanning: " + worstWhere);
        }
    }
}
