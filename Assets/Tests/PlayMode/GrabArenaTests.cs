using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HideNSeek.Tests
{
    /// <summary>Shared setup for grab tests: one oni next to the player(s), the other onis off, the first-grab tutorial spent.</summary>
    public abstract class GrabArenaTests
    {
        protected GrayboxGame game;
        protected PlayerRig rig;
        protected OniController oni;
        protected ScriptedPlayerInput input;

        [TearDown]
        public void ArenaTearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
            Time.captureFramerate = 0;
        }

        protected static IEnumerator Load(int players)
        {
            GrayboxBootstrap.PlayerCount = players;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        protected static void Teleport(PlayerController player, Vector3 position)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            cc.enabled = false;
            player.transform.position = position;
            cc.enabled = true;
        }

        protected static IEnumerator Seconds(float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                yield return null;
            }
        }

        protected static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds && !done())
            {
                yield return null;
            }
        }

        /// <summary>Players in the maze, oni 0 awake and every other oni off. Nobody acts before the test does.</summary>
        protected IEnumerator Arena(int players = 1, bool keepOtherOnis = false)
        {
            yield return Load(players);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            oni = onis[0];
            if (!keepOtherOnis)
            {
                for (int i = 1; i < onis.Length; i++)
                {
                    onis[i].enabled = false;
                }
            }

            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            game.Run.MarkGrabbed();
            Stand(rig, 1f, 0f);
        }

        /// <summary>Puts a player <paramref name="distance"/> metres from the oni (to its side by <paramref name="angle"/> degrees), facing it.</summary>
        protected void Stand(PlayerRig who, float distance, float angle)
        {
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * oni.transform.forward;
            Teleport(who.Controller, oni.transform.position + dir * distance + new Vector3(0f, -0.9f, 0f));
            Vector3 toOni = oni.transform.position - who.transform.position;
            toOni.y = 0f;
            who.transform.rotation = Quaternion.LookRotation(toOni.normalized);
            Physics.SyncTransforms();
        }

        protected static int Lost(PlayerRig who, int from) => from - who.Health.CurrentHealth;
    }
}
