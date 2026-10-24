using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class LeanTests
    {
        private PlayerController player;
        private PlayerLean lean;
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
            foreach (OniController each in onis)
            {
                each.enabled = false;
            }

            oni = onis[0];
            player = Object.FindObjectOfType<PlayerController>();
            lean = player.GetComponent<PlayerLean>();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            map = Object.FindObjectOfType<GrayboxGame>().Map;
            Time.captureFramerate = 60;

            // Stand in the middle of the room facing north, so right is +x.
            Room room = map.Nearest(player.transform.position);
            player.Teleport(room.Center + Vector3.up * 0.5f);
            player.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            yield return Frames(40);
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

        private float CameraSideways => Vector3.Dot(player.Cam.transform.position - player.transform.position, player.transform.right);

        private static GameObject Box(Vector3 centre, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "TestBox";
            box.transform.position = centre;
            box.transform.localScale = size;
            Physics.SyncTransforms();
            return box;
        }

        [UnityTest]
        public IEnumerator LeanMovesCameraSideways()
        {
            yield return Setup();
            Vector3 sightBefore = player.SightPoint - player.transform.position;

            input.Current.LeanRight = true;
            yield return Frames(30);
            Assert.IsTrue(lean.IsLeaning);
            Assert.AreEqual(0.45f, CameraSideways, 0.05f);
            Vector3 sightLeaned = player.SightPoint - player.transform.position;
            Assert.AreEqual(0.45f, Vector3.Dot(sightLeaned - sightBefore, player.transform.right), 0.05f);

            input.Current = default;
            yield return Frames(30);
            Assert.IsFalse(lean.IsLeaning);
            Assert.AreEqual(0f, CameraSideways, 0.02f);
        }

        [UnityTest]
        public IEnumerator LeanStopsAtWall()
        {
            yield return Setup();
            Vector3 right = player.transform.right;
            Box(player.transform.position + right * 0.75f + Vector3.up * 1.5f, new Vector3(0.5f, 3f, 3f));

            input.Current.LeanRight = true;
            yield return Frames(30);
            Assert.LessOrEqual(CameraSideways, 0.4f, "the head stays at least 0.1 m from the wall surface at 0.5 m");
            Assert.Greater(CameraSideways, 0.1f, "it still leans as far as it can");
        }

        [UnityTest]
        public IEnumerator LeaningBlocksMovement()
        {
            yield return Setup();
            Vector3 before = player.transform.position;
            input.Current.LeanLeft = true;
            input.Current.MoveY = 1f;
            yield return Frames(60);

            Vector3 moved = player.transform.position - before;
            moved.y = 0f;
            Assert.Less(moved.magnitude, 0.1f);
        }

        [UnityTest]
        public IEnumerator EFacingDoorStillPeeks()
        {
            yield return Setup();
            Door door = map.Doors[0];
            player.Teleport(door.Midpoint - door.Normal * 1.2f + Vector3.up * 0.1f);
            player.transform.rotation = Quaternion.LookRotation(door.Normal, Vector3.up);
            Physics.SyncTransforms();
            yield return Frames(45);

            // E sends both the door peek and lean right.
            input.Current.Peek = true;
            input.Current.LeanRight = true;
            yield return Frames(30);
            Assert.IsTrue(player.GetComponent<PlayerPeek>().IsPeeking);
            Assert.IsFalse(lean.IsLeaning);
        }

        [UnityTest]
        public IEnumerator OniSeesLeaningHeadPastCorner()
        {
            yield return Setup();
            PlayerRig rig = player.GetComponent<PlayerRig>();
            Vector3 feet = player.transform.position;
            Box(feet + new Vector3(0f, 2f, 1f), new Vector3(0.8f, 4f, 0.8f));
            oni.transform.position = feet + new Vector3(1f, oni.Body.Height * 0.5f, 5f);
            oni.transform.rotation = Quaternion.LookRotation(feet - oni.transform.position, Vector3.up);
            oni.transform.rotation = Quaternion.Euler(0f, oni.transform.eulerAngles.y, 0f);
            Physics.SyncTransforms();
            yield return null;
            Assert.IsFalse(oni.EvaluateSight(rig), "the pillar hides the whole body");

            input.Current.LeanRight = true;
            yield return Frames(30);
            Physics.SyncTransforms();
            Assert.IsTrue(oni.EvaluateSight(rig), "the head leaning out is seen");
        }
    }
}
