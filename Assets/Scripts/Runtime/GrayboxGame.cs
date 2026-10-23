using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public class GrayboxGame : MonoBehaviour
    {
        public static GrayboxGame Instance { get; private set; }

        /// <summary>Every player in this match; one in single-player. The fields below are shortcuts for the first.</summary>
        public List<PlayerRig> Players = new List<PlayerRig>();
        public PlayerController Player;
        public PlayerHealth Health;
        public PlayerPressure Pressure;
        public PlayerStamina Stamina;
        public RoomMap Map;
        public OniDirector Director;
        public OniController Oni;
        public List<OniController> Onis = new List<OniController>();
        public Vector3 SpawnPosition;
        public string Message = "";
        public bool RoundOver { get; private set; }
        public bool IsPaused { get; private set; }

        /// <summary>Who is still in the maze and how the round ended.</summary>
        public CoopRound Round => round ?? (round = new CoopRound(Mathf.Max(1, Players.Count)));

        private CoopRound round;
        private Coroutine resetRoutine;

        private void Awake()
        {
            Instance = this;
        }

        public void RegisterOni(OniController oni)
        {
            if (oni == null)
            {
                return;
            }

            if (Onis == null)
            {
                Onis = new List<OniController>();
            }

            if (!Onis.Contains(oni))
            {
                Onis.Add(oni);
            }

            if (Oni == null)
            {
                Oni = oni;
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                TogglePause();
            }

            if (IsPaused)
            {
                if (Input.GetKeyDown(KeyCode.Q))
                {
                    QuitGame();
                }
                else if (Input.GetKeyDown(KeyCode.R))
                {
                    TogglePause();
                    ResetRound();
                }

                return;
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                ResetRound();
            }
        }

        public void TogglePause()
        {
            IsPaused = !IsPaused;
            Time.timeScale = IsPaused ? 0f : 1f;
            Cursor.lockState = IsPaused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = IsPaused;
        }

        public void QuitGame()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void OnPlayerDown(string source)
        {
            if (Players.Count > 0)
            {
                OnPlayerDown(Players[0], source);
            }
        }

        public void OnPlayerDown(PlayerRig rig, string source)
        {
            if (RoundOver || rig == null || !rig.IsActive)
            {
                return;
            }

            rig.SetOut();
            Round.MarkOut(rig.Id);
            if (Players.Count <= 1)
            {
                EndRound("CAUGHT by " + source + " — resetting...", false, 2f);
            }
            else if (Round.IsOver)
            {
                FinishCoopRound();
            }
        }

        public void Win()
        {
            if (Players.Count > 0)
            {
                PlayerEscaped(Players[0]);
            }
        }

        public void PlayerEscaped(PlayerRig rig)
        {
            if (RoundOver || rig == null || !rig.IsActive)
            {
                return;
            }

            rig.SetEscaped();
            Round.MarkEscaped(rig.Id);
            if (Players.Count <= 1)
            {
                EndRound("ESCAPED — press R to restart", true, 4f);
            }
            else if (Round.IsOver)
            {
                FinishCoopRound();
            }
        }

        private void FinishCoopRound()
        {
            switch (Round.Outcome)
            {
                case CoopOutcome.Perfect:
                    EndRound("PERFECT — both escaped", true, 4f);
                    break;
                case CoopOutcome.Success:
                    EndRound("ONE ESCAPED — the team made it out", true, 4f);
                    break;
                default:
                    EndRound("BOTH CAUGHT — resetting...", false, 4f);
                    break;
            }
        }

        private void EndRound(string message, bool won, float resetDelay)
        {
            RoundOver = true;
            Message = message;
            if (GrayboxAudio.Instance != null)
            {
                if (won)
                {
                    GrayboxAudio.Instance.PlayWin();
                }
                else
                {
                    GrayboxAudio.Instance.PlayLose();
                }
            }

            ScheduleReset(resetDelay);
        }

        public void ResetRound()
        {
            if (resetRoutine != null)
            {
                StopCoroutine(resetRoutine);
                resetRoutine = null;
            }

            IsPaused = false;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            RoundOver = false;
            Message = "";

            round = null;

            if (Director != null)
            {
                Director.ResetRun();
            }

            if (Map != null)
            {
                foreach (Door door in Map.Doors)
                {
                    door.ForceClose();
                }

                Map.NoiseLog.Clear();
            }

            foreach (PlayerRig rig in Players)
            {
                rig.ResetForRound();
            }

            if (Onis != null && Onis.Count > 0)
            {
                for (int i = 0; i < Onis.Count; i++)
                {
                    if (Onis[i] != null)
                    {
                        Onis[i].ResetOni();
                    }
                }
            }
            else if (Oni != null)
            {
                Oni.ResetOni();
            }
        }

        private void ScheduleReset(float delay)
        {
            if (resetRoutine != null)
            {
                StopCoroutine(resetRoutine);
            }

            resetRoutine = StartCoroutine(ResetAfter(delay));
        }

        private IEnumerator ResetAfter(float delay)
        {
            yield return new WaitForSeconds(delay);
            resetRoutine = null;
            ResetRound();
        }
    }
}
