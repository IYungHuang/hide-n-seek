using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class AiSurvivorCompanionPlayTests
    {
        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.AiCompanionEnabled = false;
            GrayboxBootstrap.SkipMenu = true;
        }

        private static IEnumerator LoadSinglePlayerWithCompanion()
        {
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.AiCompanionEnabled = true;
            GrayboxBootstrap.SkipMenu = true;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator SinglePlayerKeepsFullScreenAndOneAudioListenerWithCompanion()
        {
            yield return LoadSinglePlayerWithCompanion();
            GrayboxGame game = GrayboxGame.Instance;
            Assert.IsNotNull(game);

            Assert.AreEqual(1, game.Players.Count, "Human player count stays 1 so single-player HUD and defeat rules are unaffected.");
            Assert.IsNotNull(game.AiCompanion, "AI companion should spawn in single-player when AiCompanionEnabled is true.");
            Assert.IsTrue(game.AiCompanion.IsAiCompanion);
            Assert.IsNotNull(game.CompanionBrain);

            PlayerRig p1 = game.Players[0];
            Assert.AreEqual(new Rect(0f, 0f, 1f, 1f), p1.Camera.rect, "P1 must keep full-screen viewport (no split-screen).");
            Assert.IsTrue(p1.Camera.enabled);
            Assert.IsFalse(game.AiCompanion.Camera.enabled, "Companion camera must stay disabled.");

            AudioListener[] listeners = Object.FindObjectsOfType<AudioListener>();
            Assert.AreEqual(1, listeners.Length, "Only one AudioListener should exist.");
            Assert.AreSame(p1.Camera.transform, listeners[0].transform);

            // Verify companion going down NEVER triggers single-player defeat
            game.OnPlayerDown(game.AiCompanion, "TestOni");
            yield return null;
            Assert.IsFalse(game.RoundOver, "Companion down must not end the single-player round.");
            Assert.AreEqual(MatchPhase.Playing, game.Flow.Phase);
            Assert.IsTrue(p1.IsActive);
        }

        [UnityTest]
        public IEnumerator CompanionSpawnsWithRealPlayerRigVisibleToP1AndMovesNaturally()
        {
            yield return LoadSinglePlayerWithCompanion();
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig p1 = game.Players[0];
            PlayerRig companion = game.AiCompanion;
            AiSurvivorCompanion brain = game.CompanionBrain;

            Assert.IsNotNull(companion);
            Assert.IsNotNull(companion.Controller);
            Assert.IsInstanceOf<AiSurvivorInputSource>(companion.Controller.InputSource);
            Assert.IsNotNull(brain);

            // Disable Onis so we test Follow / Explore locomotion cleanly
            foreach (OniController oni in game.Onis)
            {
                if (oni != null)
                {
                    oni.gameObject.SetActive(false);
                }
            }

            // Verify at least one enabled renderer on the companion is on a layer visible to P1's camera cullingMask
            int p1Mask = p1.Camera.cullingMask;
            Renderer[] renderers = companion.GetComponentsInChildren<Renderer>(false);
            bool anyVisibleToP1 = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r != null && r.enabled && (p1Mask & (1 << r.gameObject.layer)) != 0)
                {
                    anyVisibleToP1 = true;
                    break;
                }
            }
            Assert.IsTrue(anyVisibleToP1, "Companion must have third-person renderers on a layer visible to P1's camera.");

            // Let companion move naturally for 1.6s
            Vector3 startPos = companion.Controller.PhysicalPosition;
            float elapsed = 0f;
            float maxDisplacement = 0f;
            while (elapsed < 1.6f)
            {
                elapsed += Time.deltaTime;
                Vector3 delta = companion.Controller.PhysicalPosition - startPos;
                delta.y = 0f;
                if (delta.magnitude > maxDisplacement)
                {
                    maxDisplacement = delta.magnitude;
                }
                yield return null;
            }

            Assert.Greater(maxDisplacement, 0.35f, "Companion should move naturally during Follow/Explore without getting stuck.");

            // Verify runtime toggle & summon
            brain.ToggleCompanion();
            yield return null;
            Assert.IsFalse(brain.CompanionActive);
            Assert.IsFalse(game.OniTargets.Contains(companion), "Disabled companion should not be in OniTargets.");

            brain.SummonNearPlayer();
            yield return null;
            Assert.IsTrue(brain.CompanionActive);
            Assert.IsTrue(game.OniTargets.Contains(companion));
            Assert.IsFalse(companion.Camera.enabled, "Companion camera must remain disabled after summon.");
        }

        [UnityTest]
        public IEnumerator CompanionDetectsNearbyOniAndEntersEvadeAndOniEvaluatesSight()
        {
            yield return LoadSinglePlayerWithCompanion();
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig companion = game.AiCompanion;
            AiSurvivorCompanion brain = game.CompanionBrain;

            Assert.IsNotNull(companion);
            Assert.IsNotNull(brain);
            Assert.IsTrue(game.OniTargets.Contains(companion), "Active companion must be registered in OniTargets.");
            Assert.Greater(game.Onis.Count, 0);

            OniController oni = game.Onis[0];
            for (int i = 1; i < game.Onis.Count; i++)
            {
                if (game.Onis[i] != null)
                {
                    game.Onis[i].gameObject.SetActive(false);
                }
            }

            // Place the Oni and companion on an unobstructed sightline inside the same room
            Vector3 compPos = companion.Controller.PhysicalPosition;
            Room compRoom = game.Map.Nearest(compPos);
            Vector3 roomCenter = compRoom != null ? compRoom.Center : compPos;
            Vector3 compStart = roomCenter + new Vector3(-1.2f, 0f, -1.8f);
            Vector3 oniPos = roomCenter + new Vector3(1.2f, 0f, -1.8f);
            float[] zCandidates = { -1.8f, 1.8f, -1.1f, 1.1f, 0f };
            for (int c = 0; c < zCandidates.Length; c++)
            {
                Vector3 testComp = roomCenter + new Vector3(-1.2f, 0f, zCandidates[c]);
                Vector3 testOni = roomCenter + new Vector3(1.2f, 0f, zCandidates[c]);
                if (!Physics.Linecast(testOni + Vector3.up * 1.4f, testComp + Vector3.up * 1.2f, GrayboxLayers.SightQueries))
                {
                    compStart = testComp;
                    oniPos = testOni;
                    break;
                }
            }

            companion.Controller.Teleport(compStart);
            oni.MoveTo(oniPos + Vector3.up * (oni.CurrentHeight * 0.5f + 0.02f));
            Vector3 toComp = compStart - oniPos;
            toComp.y = 0f;
            if (toComp.sqrMagnitude > 0.01f)
            {
                Quaternion lookRot = Quaternion.LookRotation(toComp.normalized);
                oni.transform.rotation = lookRot;
                if (oni.Rigid != null)
                {
                    oni.Rigid.MoveRotation(lookRot);
                }
            }
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(oni.EvaluateSight(companion), "Oni must be able to evaluate sight against the AI companion.");

            float waited = 0f;
            while (waited < 0.6f && brain.State != CompanionState.Evade)
            {
                waited += Time.deltaTime;
                yield return null;
            }

            Assert.AreEqual(CompanionState.Evade, brain.State, "Companion should detect nearby Oni and enter Evade state.");
            Assert.AreSame(oni, brain.NearestThreat);
        }
    }
}
