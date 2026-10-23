using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HideNSeek
{
    public class GrayboxGame : MonoBehaviour
    {
        public static GrayboxGame Instance { get; private set; }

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
            if (RoundOver)
            {
                return;
            }

            RoundOver = true;
            Message = "CAUGHT by " + source + " — resetting...";
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayLose();
            }

            ScheduleReset(2f);
        }

        public void Win()
        {
            if (RoundOver)
            {
                return;
            }

            RoundOver = true;
            Message = "ESCAPED — press R to restart";
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayWin();
            }

            ScheduleReset(4f);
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

            if (Health != null)
            {
                Health.ResetHealth();
            }

            if (Pressure != null)
            {
                Pressure.ResetAll();
            }

            if (Stamina != null)
            {
                Stamina.ResetStamina();
            }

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

            if (Player != null)
            {
                Player.Teleport(SpawnPosition);
                Player.transform.rotation = Quaternion.identity;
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
