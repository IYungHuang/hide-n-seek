using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class InertiaPlayTests
    {
        private GrayboxGame game;
        private PlayerController player;
        private ScriptedPlayerInput input;
        private Vector3 c;

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        private IEnumerator Setup()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            game = GrayboxGame.Instance;
            player = game.Player;
            game.Health.MaxHealth = 999;
            game.Health.ResetHealth();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            c = game.Map.Get(new RoomId(1, 1)).Center;
            Time.captureFramerate = 60;
            player.Teleport(c + Vector3.up * 0.1f);
            player.transform.rotation = Quaternion.identity;
            yield return Frames(30);
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        private float FlatSpeed => new Vector3(player.Velocity.x, 0f, player.Velocity.z).magnitude;

        [UnityTest]
        public IEnumerator ThePlayerTakesTimeToGetUpToARun()
        {
            yield return Setup();
            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(6);
            Assert.Less(FlatSpeed, 1.5f, "a tenth of a second in");
            yield return Frames(54);
            Assert.AreEqual(4.6f, FlatSpeed, 0.2f, "up to a run after a second");
        }

        [UnityTest]
        public IEnumerator ThePlayerSlidesAShortWayWhenLettingGo()
        {
            yield return Setup();
            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(60);

            input.Current = default;
            Vector3 letGo = player.transform.position;
            yield return null;
            Assert.Greater(FlatSpeed, 3f, "still moving right after letting go");

            int frames = 1;
            while (FlatSpeed > 0.01f && frames < 120)
            {
                yield return null;
                frames++;
            }

            Assert.Less(frames, 120, "stops within two seconds");
            Vector3 slid = player.transform.position - letGo;
            slid.y = 0f;
            Assert.That(slid.magnitude, Is.InRange(0.8f, 1.6f));
        }

        [UnityTest]
        public IEnumerator ATurnAtARunIsAnArc()
        {
            yield return Setup();
            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(60);

            input.Current = new PlayerInputFrame { MoveX = 1f };
            yield return Frames(12);
            Vector3 v = player.Velocity;
            Assert.Greater(v.z, 0.5f, "still carrying some of the old direction");
            Assert.Greater(v.x, 0.5f, "already bending toward the new one");
        }

        [UnityTest]
        public IEnumerator RunningIntoAWallLeavesNoStoredSpeed()
        {
            yield return Setup();
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "TestWall";
            wall.transform.position = player.transform.position + Vector3.forward * 2.5f + Vector3.up;
            wall.transform.localScale = new Vector3(6f, 3f, 0.4f);
            Physics.SyncTransforms();

            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(120);
            input.Current = default;
            yield return null;
            Assert.Less(player.PlanarVelocity.magnitude, 0.3f, "pressed against the wall, nothing stored");

            Vector3 before = player.transform.position;
            yield return Frames(10);
            Assert.Less(Vector3.Distance(before, player.transform.position), 0.1f, "no bounce once the key is released");
            Object.Destroy(wall);
        }
    }
}
