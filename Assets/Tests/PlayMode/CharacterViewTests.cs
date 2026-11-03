using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Test view: remembers the last pose it was given.</summary>
    public sealed class RecordingView : MonoBehaviour, ICharacterView
    {
        public CharacterPose Last;
        public int Count;
        public bool EverHurt;

        public void Apply(in CharacterPose pose, float deltaTime)
        {
            Last = pose;
            Count++;
            EverHurt |= pose.HurtPulse;
        }
    }

    public class CharacterViewTests
    {
        private GrayboxGame game;
        private OniController oni;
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

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            oni = onis[0];
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].gameObject.SetActive(false);
            }

            game = GrayboxGame.Instance;
            player = game.Player;
            game.Health.MaxHealth = 999;
            game.Health.ResetHealth();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            c = game.Map.Get(new RoomId(1, 1)).Center;
            Time.captureFramerate = 60;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        private static T AddView<T>(Component owner) where T : Component
        {
            T view = owner.gameObject.AddComponent<T>();
            return view;
        }

        [UnityTest]
        public IEnumerator ARecordingViewGetsTheOnisPose()
        {
            yield return Setup();
            RecordingView view = AddView<RecordingView>(oni);
            oni.RefreshViews();

            // Far from the player: it patrols.
            player.Teleport(new Vector3(1000f, 0.1f, 1000f));
            yield return Frames(30);
            Assert.Greater(view.Count, 0, "the view is called every frame");
            Assert.AreEqual(CharacterPoses.ForOni(oni.State, oni.Endurance.IsSpent), view.Last.Mode);
            Assert.AreEqual(PoseMode.Patrol, view.Last.Mode);
            Assert.That(view.Last.Speed01, Is.InRange(0f, 1f));

            // In plain sight: it chases.
            oni.enabled = false;
            player.Teleport(c + Vector3.right * 4f + Vector3.up * 0.1f);
            yield return Frames(90); // let the landing noise from the teleport fade
            oni.ResetOni();
            oni.transform.position = c - Vector3.right * 4f + Vector3.up;
            oni.transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            Physics.SyncTransforms();
            oni.enabled = true;
            yield return Frames(10);
            Assert.AreEqual(OniState.Chase, oni.State);
            Assert.AreEqual(PoseMode.Chase, view.Last.Mode);
            Assert.Greater(view.Last.Speed01, 0f, "it is running");

            // Out of wind mid-chase.
            oni.Endurance.Tick(9f, Exertion.Chase);
            yield return Frames(2);
            Assert.AreEqual(PoseMode.Exhausted, view.Last.Mode);

            // Standing still.
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            yield return Frames(3);
            Assert.AreEqual(0f, view.Last.Speed01, 0.001f);
        }

        [UnityTest]
        public IEnumerator ARecordingViewGetsThePlayersPose()
        {
            yield return Setup();
            oni.enabled = false;
            RecordingView view = AddView<RecordingView>(player);
            player.RefreshViews();
            player.Teleport(c + Vector3.up * 0.1f);
            yield return Frames(30);
            Assert.AreEqual(PoseMode.Idle, view.Last.Mode);
            Assert.AreEqual(0f, view.Last.Speed01, 0.001f);

            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(40); // up to speed
            Assert.AreEqual(PoseMode.Run, view.Last.Mode);
            Assert.Greater(view.Last.Speed01, 0.5f);

            input.Current = new PlayerInputFrame { MoveY = 1f, Walk = true };
            yield return Frames(10);
            Assert.AreEqual(PoseMode.Walk, view.Last.Mode);

            input.Current = default;
            game.Health.TakeDamage(1, "test");
            yield return Frames(2);
            Assert.IsTrue(view.Last.HurtPulse, "just hurt");
            yield return Frames(60);
            Assert.IsFalse(view.Last.HurtPulse, "the pulse is short");

            game.Players[0].SetOut();
            yield return Frames(2);
            Assert.AreEqual(PoseMode.Out, view.Last.Mode);
        }

        [UnityTest]
        public IEnumerator AnEscapedPlayerShowsEscaped()
        {
            yield return Setup();
            oni.enabled = false;
            RecordingView view = AddView<RecordingView>(player);
            player.RefreshViews();
            game.Players[0].SetEscaped();
            yield return Frames(2);
            Assert.AreEqual(PoseMode.Escaped, view.Last.Mode);
        }

        [UnityTest]
        public IEnumerator ViewsGetPostureAndHeight()
        {
            yield return Setup();
            RecordingView playerView = AddView<RecordingView>(player);
            RecordingView oniView = AddView<RecordingView>(oni);
            player.RefreshViews();
            oni.RefreshViews();

            input.Current.Crouch = true;
            yield return Frames(30);
            Assert.AreEqual(Posture.Crouch, playerView.Last.Posture);
            Assert.AreEqual(1.1f, playerView.Last.Height, 0.02f);
            Assert.AreEqual(Posture.Stand, oniView.Last.Posture);
            Assert.AreEqual(2.2f, oniView.Last.Height, 0.02f);
        }

        [UnityTest]
        public IEnumerator SecondPlayerCrouchesAndOnlyItsMarkerShrinks()
        {
            GrayboxBootstrap.PlayerCount = 2;
            // The capsule marker is what players look like without the survivor model.
            GrayboxBootstrap.BodiesEnabled = false;
            try
            {
                yield return Setup();
                PlayerRig first = game.Players[0];
                PlayerRig second = game.Players[1];
                ScriptedPlayerInput pad = new ScriptedPlayerInput();
                second.Controller.InputSource = pad;
                first.Controller.InputSource = new ScriptedPlayerInput();

                pad.Current.Crouch = true;
                yield return Frames(30);

                Assert.AreEqual(1.8f, first.Controller.CurrentHeight, 0.02f);
                Assert.AreEqual(1.1f, second.Controller.CurrentHeight, 0.02f);
                Renderer marker = second.Body.GetComponent<Renderer>();
                Assert.AreEqual(1.1f, marker.bounds.size.y, 0.05f, "the marker others see is crouched too");
                Assert.AreEqual(GrayboxLayers.FirstBody + 1, second.Body.layer, "still hidden from its own camera");
                Assert.AreEqual(1.8f, first.Body.GetComponent<Renderer>().bounds.size.y, 0.05f);
            }
            finally
            {
                GrayboxBootstrap.PlayerCount = 1;
                GrayboxBootstrap.BodiesEnabled = true;
            }
        }

        [UnityTest]
        public IEnumerator NothingBreaksWithoutAnyView()
        {
            yield return Setup();
            foreach (MonoBehaviour behaviour in Object.FindObjectsOfType<MonoBehaviour>())
            {
                if (behaviour is ICharacterView)
                {
                    Object.DestroyImmediate(behaviour);
                }
            }

            oni.RefreshViews();
            player.RefreshViews();
            input.Current = new PlayerInputFrame { MoveY = 1f };
            Vector3 oniStart = oni.transform.position;
            Vector3 playerStart = player.transform.position;
            yield return Frames(180);
            Assert.Greater(Vector3.Distance(oniStart, oni.transform.position), 0.5f, "the oni still moves");
            Assert.Greater(Vector3.Distance(playerStart, player.transform.position), 0.5f, "the player still moves");
        }
    }
}
