using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class BunkerDoorwayTests
    {
        private GrayboxGame game;
        private RoomMap map;

        private IEnumerator Load(bool propsEnabled)
        {
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PropsEnabled = propsEnabled;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            game = Object.FindObjectOfType<GrayboxGame>();
            map = game.Map;
            Time.captureFramerate = 60;
        }

        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PropsEnabled = false;
            Time.captureFramerate = 0;
        }

        [UnityTest]
        public IEnumerator BunkerDoorFramesSpawnOnNormalDoorways()
        {
            yield return Load(propsEnabled: false);

            List<GameObject> frames = new List<GameObject>();
            foreach (GameObject obj in Object.FindObjectsOfType<GameObject>())
            {
                if (obj.name == "BunkerDoorFrame")
                {
                    frames.Add(obj);
                }
            }

            Assert.Greater(frames.Count, 0, "BunkerDoorFrame visual models spawn in doorway openings");

            int doorPostColliders = 0;
            foreach (BoxCollider col in Object.FindObjectsOfType<BoxCollider>())
            {
                if (col.name.StartsWith("DoorPost"))
                {
                    doorPostColliders++;
                }
            }

            Assert.Greater(doorPostColliders, 0, "DoorPost colliders exist for clipping and Oni patrol compatibility");
        }

        [UnityTest]
        public IEnumerator BreachedDoorwaysSpawnWithOctagonalVoidAndFallenFrame()
        {
            yield return Load(propsEnabled: true);

            List<GameObject> breachedOpenings = new List<GameObject>();
            List<GameObject> fallenFrames = new List<GameObject>();

            foreach (GameObject obj in Object.FindObjectsOfType<GameObject>())
            {
                if (obj.name == "BreachedWallOpening")
                {
                    breachedOpenings.Add(obj);
                }
                else if (obj.name == "FallenDoorFrame")
                {
                    fallenFrames.Add(obj);
                }
            }

            Assert.GreaterOrEqual(breachedOpenings.Count, 1, "There should be at least 1 breached octagonal wall opening");
            Assert.LessOrEqual(breachedOpenings.Count, 2, "There should be at most 2 breached octagonal wall openings");
            Assert.AreEqual(breachedOpenings.Count, fallenFrames.Count, "Each breached doorway spawns a fallen door frame prop on the floor");
        }

        [UnityTest]
        public IEnumerator PlayerStandingOnFallenFrameIsImmuneToFloorSpikes()
        {
            yield return Load(propsEnabled: true);

            // Only this scene's frame: a frame from the previous test's maze can still be alive for a frame after the load.
            GameObject fallen = null;
            foreach (GameObject candidate in Object.FindObjectsOfType<GameObject>())
            {
                if (candidate.name == "FallenDoorFrame" && candidate.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene())
                {
                    fallen = candidate;
                    break;
                }
            }

            Assert.IsNotNull(fallen, "FallenDoorFrame must exist when PropsEnabled is true");

            PlayerController player = Object.FindObjectOfType<PlayerController>();
            Assert.IsNotNull(player, "PlayerController must exist");

            PlayerPressure pressure = player.GetComponent<PlayerPressure>();
            Assert.IsNotNull(pressure, "PlayerPressure component must exist");

            // Teleport player right on top of the fallen door frame
            Vector3 target = fallen.transform.position + Vector3.up * 0.45f;
            player.Teleport(target);
            Physics.SyncTransforms();

            yield return null;
            yield return null;

            Assert.IsFalse(pressure.IsTouchingFloorSpikes(), "Player standing on elevated fallen frame should be immune to floor spikes");
            Assert.IsFalse(pressure.IsStandingOnSpikeFloor, "IsStandingOnSpikeFloor should be false while on top of fallen frame");
        }

        [UnityTest]
        public IEnumerator OniWalkingOnFallenDoorFrameStepsUpWithoutClipping()
        {
            yield return Load(propsEnabled: true);

            // Only this scene's frame: a frame from the previous test's maze can still be alive for a frame after the load.
            GameObject fallen = null;
            foreach (GameObject candidate in Object.FindObjectsOfType<GameObject>())
            {
                if (candidate.name == "FallenDoorFrame" && candidate.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene())
                {
                    fallen = candidate;
                    break;
                }
            }

            Assert.IsNotNull(fallen, "FallenDoorFrame must exist when PropsEnabled is true");

            OniController oni = Object.FindObjectOfType<OniController>();
            Assert.IsNotNull(oni, "OniController must exist");

            // Teleport oni right onto the fallen door frame
            Vector3 target = new Vector3(fallen.transform.position.x, 1.0f, fallen.transform.position.z);
            oni.transform.position = target;
            Physics.SyncTransforms();

            // Run physics for several frames so ResolveGround adapts. Hold the oni over the frame: its AI keeps steering, and
            // in a long full run (bigger frame steps) it used to walk off the frame and land on the floor before the check.
            for (int i = 0; i < 15; i++)
            {
                oni.transform.position = new Vector3(target.x, oni.transform.position.y, target.z);
                Physics.SyncTransforms();
                yield return null;
            }

            float feetY = oni.transform.position.y - oni.CurrentHeight * 0.5f;
            Assert.Greater(feetY, 0.20f, "Oni feet must step up upon the fallen frame rather than clipping at floor level Y=0");
        }
    }
}
