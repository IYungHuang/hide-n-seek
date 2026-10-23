using System.Collections;
using UnityEngine;

namespace HideNSeek
{
    public class GrayboxGame : MonoBehaviour
    {
        public static GrayboxGame Instance { get; private set; }

        public PlayerController Player;
        public PlayerHealth Health;
        public PlayerPressure Pressure;
        public OniController Oni;
        public Vector3 SpawnPosition;
        public string Message = "";
        public bool RoundOver { get; private set; }

        private Coroutine resetRoutine;

        private void Awake()
        {
            Instance = this;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.R))
            {
                ResetRound();
            }
        }

        public void OnPlayerDown(string source)
        {
            if (RoundOver)
            {
                return;
            }

            RoundOver = true;
            Message = "CAUGHT by " + source + " — resetting...";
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
            ScheduleReset(4f);
        }

        public void ResetRound()
        {
            if (resetRoutine != null)
            {
                StopCoroutine(resetRoutine);
                resetRoutine = null;
            }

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

            if (Player != null)
            {
                Player.Teleport(SpawnPosition);
                Player.transform.rotation = Quaternion.identity;
            }

            if (Oni != null)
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
