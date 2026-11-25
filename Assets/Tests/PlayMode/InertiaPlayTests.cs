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
        private OniController[] onis;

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

            // Off the board, not only switched off: a switched-off oni still has a body, and one may start in the room these tests run in.
            onis = Object.FindObjectsOfType<OniController>();
            foreach (OniController oni in onis)
            {
                oni.enabled = false;
                oni.gameObject.SetActive(false);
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

        private OniController WakeOneOni()
        {
            onis[0].gameObject.SetActive(true);
            return onis[0];
        }

        /// <summary>Player stands still in plain view 4.5 m to the right; the oni starts from rest facing it.</summary>
        private IEnumerator StartAChase(OniController oni, bool tired)
        {
            player.Teleport(c + Vector3.right * 4.5f + Vector3.up * 0.1f);
            player.transform.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
            yield return Frames(90); // let the landing noise from the teleport fade
            oni.ResetOni();
            oni.MoveTo(c - Vector3.right * 4.5f + Vector3.up);
            oni.transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            Physics.SyncTransforms();
            oni.Endurance.Reset();
            if (tired)
            {
                oni.Endurance.Tick(9f, Exertion.Chase);
            }

            oni.enabled = true;
        }

        private static float Flat(Vector3 v) => new Vector3(v.x, 0f, v.z).magnitude;

        [UnityTest]
        public IEnumerator TheOniTakesTimeToGetUpToAChase()
        {
            yield return Setup();
            OniController oni = WakeOneOni();
            yield return StartAChase(oni, false);
            yield return Frames(6);
            Assert.Less(Flat(oni.Velocity), 1.0f, "a tenth of a second in");

            float fastest = 0f;
            for (int i = 0; i < 100 && oni.State == OniState.Chase; i++)
            {
                yield return null;
                fastest = Mathf.Max(fastest, Flat(oni.Velocity));
            }

            Assert.AreEqual(4.59f, fastest, 0.25f, "up to a chase within two seconds");
        }

        [UnityTest]
        public IEnumerator ATiredOniStillOnlyReachesItsWalk()
        {
            yield return Setup();
            OniController oni = WakeOneOni();
            yield return StartAChase(oni, true);
            yield return Frames(3); // skip the frame the test moved it
            float fastest = 0f;
            for (int i = 0; i < 120; i++)
            {
                yield return null;
                fastest = Mathf.Max(fastest, Flat(oni.Velocity));
            }

            Assert.LessOrEqual(fastest, 2.52f * 1.05f);
            Assert.Greater(fastest, 2f, "but it does get to its walk");
        }

        [UnityTest]
        public IEnumerator TheOniSlidesToAStopWhenItStopsWanting()
        {
            yield return Setup();
            OniController oni = WakeOneOni();
            yield return StartAChase(oni, false);
            yield return Frames(45);
            float before = Flat(oni.Velocity);
            Assert.Greater(before, 2.5f, "running");

            oni.ChaseSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.PatrolSpeed = 0f;
            yield return null;
            Assert.Greater(Flat(oni.Velocity), before * 0.7f, "still moving right after");

            yield return Frames(90);
            Assert.Less(Flat(oni.Velocity), 0.05f, "stopped within a second and a half");
        }

        [UnityTest]
        public IEnumerator PushedOffAWallTheOniKeepsNoStoredSpeed()
        {
            yield return Setup();
            OniController oni = WakeOneOni();
            // A knee-high wall between them: the oni sees over it and runs straight into it.
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "WallTest";
            wall.transform.position = c + Vector3.up * 0.5f;
            wall.transform.localScale = new Vector3(0.4f, 1f, 8f);
            Physics.SyncTransforms();
            yield return StartAChase(oni, false);
            yield return Frames(150);

            // Seeing the player over a wall no longer stops the back-off (2026-11-25), so it now and then steps back from the wall and runs
            // at it again: the speed is read while it is up against it (blocked for a moment), not during a back-off.
            System.Reflection.FieldInfo stuck = typeof(OniController).GetField("stuckSeconds", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            for (int i = 0; i < 300 && (float)stuck.GetValue(oni) < 0.2f; i++)
            {
                yield return null;
            }

            Assert.GreaterOrEqual((float)stuck.GetValue(oni), 0.2f, "setup: it comes up against the wall");
            Assert.Less(oni.PlanarVelocity.magnitude, 0.5f, "pressed against the wall, nothing stored");
            Assert.Less(oni.transform.position.x, c.x, "and it did not go through");
            Object.Destroy(wall);
        }

        [UnityTest]
        public IEnumerator AStoppedOniStillTurnsTowardWhereItWantsToGo()
        {
            yield return Setup();
            OniController oni = WakeOneOni();
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;

            // The player stands in view 45 degrees off the oni's nose; the oni cannot move but should face them.
            player.Teleport(c + new Vector3(3f, 0.1f, 3f));
            yield return Frames(90);
            oni.ResetOni();
            oni.MoveTo(c + Vector3.up);
            oni.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            Physics.SyncTransforms();
            oni.enabled = true;
            yield return Frames(60);

            Vector3 toPlayer = player.transform.position - oni.transform.position;
            toPlayer.y = 0f;
            Assert.AreEqual(OniState.Chase, oni.State);
            Assert.Less(Vector3.Angle(oni.transform.forward, toPlayer), 10f, "turned to face the player without moving");
            Assert.Less(Flat(oni.transform.position - (c + Vector3.up)), 0.05f, "and did not move");
        }
    }
}
