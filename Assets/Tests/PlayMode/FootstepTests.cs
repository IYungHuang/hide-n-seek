using System.Collections;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Each oni has a body of sound: 3D for one player, split into two halves for two.</summary>
    public class FootstepTests
    {
        private GrayboxGame game;
        private RoomMap map;
        private Room room;
        private OniController oni;
        private OniFootsteps foot;
        private PlayerController player;
        private ScriptedPlayerInput input;

        private IEnumerator Setup(int players = 1)
        {
            GrayboxBootstrap.PlayerCount = players;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            game = GrayboxGame.Instance;
            map = game.Map;
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].gameObject.SetActive(false);
            }

            oni = onis[0];
            oni.enabled = false;
            foot = oni.GetComponent<OniFootsteps>();
            player = Object.FindObjectOfType<PlayerController>();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            room = map.Nearest(player.transform.position);
            Time.captureFramerate = 60;

            foreach (PlayerRig rig in game.Players)
            {
                rig.Pressure.SafeSeconds = 1000000f;
                rig.Health.InvulnerabilitySeconds = 1000000f;
            }

            // Nobody is found by accident: the oni walks on its own unless a test puts the player in front of it.
            foreach (PlayerController controller in Object.FindObjectsOfType<PlayerController>())
            {
                controller.Teleport(new Vector3(1000f, 0.1f, 1000f));
                Physics.SyncTransforms();
            }

            yield return Frames(5);
        }

        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            Time.captureFramerate = 0;
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.SetMuted(false);
            }
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        private void PlaceOni(Vector3 offset)
        {
            Vector3 spot = room.Center + offset;
            spot.y = room.Center.y + 1f;
            oni.transform.position = spot;
            Vector3 toPlayer = player.transform.position - spot;
            toPlayer.y = 0f;
            oni.transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator EachOniHasSpatialFootstepsInSinglePlayer()
        {
            yield return Setup();
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                OniFootsteps steps = each.GetComponent<OniFootsteps>();
                Assert.NotNull(steps, each.name);
                Assert.AreEqual(1f, steps.Source.spatialBlend, "a 3D sound");
                Assert.AreEqual(18f, steps.Source.maxDistance, 0.01f, "audible about eighteen metres");
                Assert.IsNull(steps.Ears, "one player has no split ears");
            }
        }

        [UnityTest]
        public IEnumerator ChasingStepsAreLouderThanPatrolSteps()
        {
            yield return Setup();
            room = map.Nearest(oni.transform.position);
            PlaceOni(Vector3.zero);
            oni.enabled = true;

            float patrolVolume = 0f;
            int patrolSteps = 0;
            for (int i = 0; i < 240; i++)
            {
                yield return null;
                if (foot.Steps > patrolSteps)
                {
                    patrolSteps = foot.Steps;
                    patrolVolume = foot.LastStepVolume;
                }
            }

            Assert.Greater(patrolSteps, 0, "it takes steps while patrolling");
            Assert.AreEqual(foot.PatrolVolume, patrolVolume, 0.0001f, "a patrolling step is quiet");

            // The player steps into the room in front of it: a sighting starts the chase.
            player.Teleport(room.Center + new Vector3(0f, 0.1f, 4f));
            player.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            PlaceOni(Vector3.zero);
            oni.enabled = true;

            int before = foot.Steps;
            bool chased = false;
            for (int i = 0; i < 180 && !chased; i++)
            {
                yield return null;
                chased = oni.State == OniState.Chase && foot.Steps > before;
            }

            Assert.IsTrue(chased, "it sees the player and runs, taking a step");
            Assert.AreEqual(foot.ChaseVolume, foot.LastStepVolume, 0.0001f);
            Assert.Greater(foot.LastStepVolume, patrolVolume, "a chase is louder than a patrol");
        }

        [UnityTest]
        public IEnumerator CrouchedOniScrapes()
        {
            yield return Setup();
            // The 1.2 m passage is narrower than the standard oni's shoulder plates (1.34 m, D-061): the oni that crawls in is a Stalker body.
            oni.ApplyArchetype(OniArchetype.Stalker);
            input.Current.Crouch = true;
            yield return Frames(30);
            GrayboxProps.Spawn(PropKind.LowPassage, room.Center, false, map, null);
            player.Teleport(room.Center + new Vector3(0f, 0.1f, 0.9f));
            Physics.SyncTransforms();
            yield return Frames(5);

            PlaceOni(new Vector3(0f, 0f, -6f));
            oni.enabled = true;
            int before = foot.Steps;
            bool scraped = false;
            for (int i = 0; i < 300 && !scraped; i++)
            {
                yield return null;
                scraped = foot.Steps > before && foot.LastStepWasScrape;
            }

            Assert.IsTrue(scraped, "a crouched oni scrapes");
            Assert.AreEqual(foot.ScrapeVolume, foot.LastStepVolume, 0.0001f);
        }

        [UnityTest]
        public IEnumerator TwoPlayersGetSplitEars()
        {
            yield return Setup(2);
            Assert.AreEqual(2, game.Players.Count);

            PlayerRig first = game.Players[0];
            PlayerRig second = game.Players[1];
            room = map.Nearest(first.transform.position);
            first.Controller.Teleport(room.Center + new Vector3(0f, 0.1f, 0f));
            second.Controller.Teleport(room.Center + new Vector3(3f, 0.1f, 0f));
            first.transform.rotation = Quaternion.identity;
            second.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();

            // The oni is straight north: dead ahead of player one, off to the left of player two.
            Vector3 spot = room.Center + new Vector3(0f, 1f, 4f);
            oni.transform.position = spot;
            oni.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            Physics.SyncTransforms();
            oni.enabled = true;

            for (int i = 0; i < 180 && foot.Steps == 0; i++)
            {
                yield return null;
            }

            Assert.IsNotNull(foot.Ears, "two players get their own ears");
            Assert.AreEqual(2, foot.Ears.Sources.Count);
            Assert.Greater(foot.Steps, 0, "the oni took a step");
            Assert.LessOrEqual(foot.Ears.Sources[0].panStereo, 0f, "player one hears the left half");
            Assert.GreaterOrEqual(foot.Ears.Sources[1].panStereo, 0f, "player two hears the right half");
            Assert.Greater(
                foot.Ears.Sources[0].volume, foot.Ears.Sources[1].volume,
                "the player nearer the oni hears it louder");
        }

        [UnityTest]
        public IEnumerator FootstepsRespectMute()
        {
            yield return Setup();
            room = map.Nearest(oni.transform.position);
            PlaceOni(Vector3.zero);
            player.Teleport(room.Center + new Vector3(0f, 0.1f, 4f));
            Physics.SyncTransforms();
            oni.enabled = true;

            for (int i = 0; i < 180 && foot.Steps == 0; i++)
            {
                yield return null;
            }

            Assert.Greater(foot.Steps, 0, "it is walking");
            GrayboxAudio.Instance.SetMuted(true);
            yield return null;
            Assert.IsTrue(foot.Source.mute, "the 3D source is muted");

            GrayboxAudio.Instance.SetMuted(false);
            yield return null;
            Assert.IsFalse(foot.Source.mute, "and comes back");
        }
    }
}
