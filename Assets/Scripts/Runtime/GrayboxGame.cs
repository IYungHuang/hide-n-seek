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
        public OniController Oni;
        public List<OniController> Onis = new List<OniController>();
        public Vector3 SpawnPosition;
        public string Message = "";
        public bool RoundOver { get; private set; }
        public bool IsPaused { get; private set; }

        public RunState Run { get; set; }
        public GrayboxBootstrap Bootstrap { get; set; }

        /// <summary>Mode select, map preview, play, result. Nothing in the maze moves unless this is <see cref="MatchPhase.Playing"/>.</summary>
        public MatchFlow Flow { get; } = new MatchFlow();

        /// <summary>Full-screen map shown behind the menu and during the preview.</summary>
        public MapView Preview;

        /// <summary>Builds the players and onis for the chosen player count. Set by the bootstrap.</summary>
        public System.Action<int> BuildMatch;

        /// <summary>Skip the map preview when a round restarts (tests drive the maze directly).</summary>
        public bool SkipPreview;

        public bool IsPreviewShowing => Preview != null && Preview.Camera != null && Preview.Camera.enabled;
        public bool IsPlaying => Flow.Phase == MatchPhase.Playing;
        public bool IsSimulationRunning => IsPlaying && !IsPaused && !RoundOver && !IsPreviewShowing;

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
            if (Flow.Phase == MatchPhase.ModeSelect)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Q))
                {
                    QuitGame();
                }
                return;
            }

            if (Flow.Phase == MatchPhase.Over)
            {
                if (Input.GetKeyDown(KeyCode.Q))
                {
                    QuitGame();
                }
            }

            if (!IsPlaying && Flow.Phase != MatchPhase.Over && !IsPreviewShowing)
            {
                return;
            }

            bool padPause = Players.Count > 1 && Players[1].Controller.InputSource is PadSlotInput pad && pad.PausePressed();
            if ((Input.GetKeyDown(KeyCode.Escape) || padPause) && IsPlaying)
            {
                TogglePause();
            }

            if (Run != null && Run.InCardDraft)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
                {
                    SelectPerkAndAdvance(0);
                }
                else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
                {
                    SelectPerkAndAdvance(1);
                }
                else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
                {
                    SelectPerkAndAdvance(2);
                }
                return;
            }

            if (IsPreviewShowing)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
                {
                    Message = "";
                    BeginPlay();
                    return;
                }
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
            try
            {
                System.Diagnostics.Process.GetCurrentProcess().Kill();
            }
            catch
            {
                // Fallback in case process killing is restricted
            }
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
                if (Run != null)
                {
                    Run.MarkDefeat();
                    EndRound("CAUGHT by " + source + " (Floor " + Run.CurrentFloor + ") — press R to restart", false, 0f);
                }
                else
                {
                    EndRound("CAUGHT by " + source + " — resetting...", false, 2f);
                }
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
                TriggerFloorClear();
            }
            else if (Round.IsOver)
            {
                FinishCoopRound();
            }
        }

        private void TriggerFloorClear(string outcomeMessage = null)
        {
            RoundOver = true;
            if (Run != null)
            {
                Run.TriggerFloorClear(new SeededRandom((ulong)System.DateTime.UtcNow.Ticks));
                Message = outcomeMessage ?? ("FLOOR " + Run.CurrentFloor + " CLEARED! SELECT A PERK");
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                EndRound(outcomeMessage ?? "ESCAPED — press R to restart", true, 4f);
            }

            if (Players.Count > 1)
            {
                Flow.End();
            }

            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.StopAlarmSiren();
                GrayboxAudio.Instance.PlayWin();
            }
        }

        public void SelectPerkAndAdvance(int index)
        {
            if (Run == null || !Run.InCardDraft || index < 0 || index >= Run.CurrentDraft.Count)
            {
                return;
            }

            CardDefinition card = Run.CurrentDraft[index];
            Run.SelectDraftCard(index);

            foreach (PlayerRig rig in Players)
            {
                card.ApplyToModifiers(rig.Stamina.Modifiers);
            }

            if (Bootstrap != null)
            {
                Bootstrap.RebuildFloor(Run.CurrentFloorState);
            }
        }

        public void PrepareFloorPreview()
        {
            if (resetRoutine != null)
            {
                StopCoroutine(resetRoutine);
                resetRoutine = null;
            }

            IsPaused = false;
            Time.timeScale = 1f;
            RoundOver = false;
            round = null;

            if (Map != null)
            {
                foreach (Door door in Map.Doors)
                {
                    door.ForceClose();
                }
                Map.NoiseLog.Clear();
            }

            if (ExitGate.Instance != null)
            {
                ExitGate.Instance.ResetGate();
            }
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.StopAlarmSiren();
            }

            foreach (PlayerRig rig in Players)
            {
                if (rig != null && rig.Pressure != null)
                {
                    rig.Pressure.ResetAll();
                }
            }

            Flow.ResetToPreview(Players.Count > 0 ? Players.Count : 1);
            if (SkipPreview)
            {
                BeginPlay();
            }
            else
            {
                Message = "第 " + (Run != null ? Run.CurrentFloor : 1) + " 層迷宮已就緒 — 按 [Space] 或點選出發準備！";
                ShowPreview();
            }
        }

        private void FinishCoopRound()
        {
            switch (Round.Outcome)
            {
                case CoopOutcome.Perfect:
                    TriggerFloorClear("PERFECT — both escaped");
                    break;
                case CoopOutcome.Success:
                    TriggerFloorClear("ONE ESCAPED — the team made it out");
                    break;
                default:
                    if (Run != null)
                    {
                        Run.MarkDefeat();
                    }
                    EndRound("BOTH CAUGHT — resetting...", false, 0f);
                    break;
            }
        }

        private void EndRound(string message, bool won, float resetDelay)
        {
            RoundOver = true;
            Message = message;
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.StopAlarmSiren();
                if (won)
                {
                    GrayboxAudio.Instance.PlayWin();
                }
                else
                {
                    GrayboxAudio.Instance.PlayLose();
                }
            }

            if (Players.Count > 1)
            {
                // Two players get a result screen and restart by choice; one player resets by itself as before.
                Flow.End();
            }
            else
            {
                ScheduleReset(resetDelay);
            }
        }

        /// <summary>Menu choice: build the maze's players for this count and show the map preview.</summary>
        public void SelectPlayers(int count)
        {
            if (Flow.Phase != MatchPhase.ModeSelect || count < 1 || count > 2)
            {
                return;
            }

            BuildMatch?.Invoke(count);
            Flow.SelectPlayers(count);
            ShowPreview();
        }

        /// <summary>Tear the match down and return to the one/two player choice.</summary>
        public void BackToMenu()
        {
            if (Flow.Phase != MatchPhase.MapPreview && Flow.Phase != MatchPhase.Over)
            {
                return;
            }

            if (resetRoutine != null)
            {
                StopCoroutine(resetRoutine);
                resetRoutine = null;
            }

            foreach (PlayerRig rig in Players)
            {
                if (rig.GodView != null)
                {
                    Destroy(rig.GodView.gameObject);
                    Destroy(rig.SpectateCamera.gameObject);
                }

                Destroy(rig.gameObject);
            }

            foreach (OniController oni in Onis)
            {
                if (oni != null)
                {
                    Destroy(oni.gameObject);
                }
            }

            Players.Clear();
            Onis.Clear();
            Oni = null;
            Player = null;
            Health = null;
            Pressure = null;
            Stamina = null;
            round = null;
            RoundOver = false;
            IsPaused = false;
            Time.timeScale = 1f;
            Message = "";
            if (Map != null)
            {
                Map.Doors.ForEach(door => door.SetBodies(new IDoorBody[0]));
                foreach (Door door in Map.Doors)
                {
                    door.ForceClose();
                }

                Map.NoiseLog.Clear();
            }

            Flow.Back();
            ShowPreview();
        }

        /// <summary>A player says they are ready (or not) on the map preview; when everyone is, the match begins.</summary>
        public void SetReady(int playerId, bool ready)
        {
            bool wasPlaying = Flow.Phase == MatchPhase.Playing;
            Flow.SetReady(playerId, ready);
            Flow.Tick();
            if (!wasPlaying && Flow.Phase == MatchPhase.Playing)
            {
                BeginPlay();
            }
        }

        /// <summary>The full-screen map covers the maze: players' own cameras go dark and the cursor is free.</summary>
        public void ShowPreview()
        {
            if (Preview != null)
            {
                if (Run != null)
                {
                    Preview.ApplyIntel(Run.Intel);
                }
                Preview.Camera.enabled = true;
            }

            foreach (PlayerRig rig in Players)
            {
                rig.HideCameras();
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void BeginPlay()
        {
            if (Preview != null)
            {
                Preview.Camera.enabled = false;
            }

            if (Flow.Phase == MatchPhase.MapPreview)
            {
                for (int i = 0; i < Flow.PlayerCount; i++)
                {
                    Flow.SetReady(i, true);
                }
                Flow.Tick();
            }

            foreach (PlayerRig rig in Players)
            {
                rig.ShowFirstPerson();
                if (rig.Pressure != null)
                {
                    rig.Pressure.ResetAll();
                }
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void ResetRound()
        {
            if (resetRoutine != null)
            {
                StopCoroutine(resetRoutine);
                resetRoutine = null;
            }

            if (Run != null && Run.IsRunOver)
            {
                Run.Reset((ulong)System.DateTime.UtcNow.Ticks);
                if (Bootstrap != null)
                {
                    Bootstrap.RebuildFloor(Run.CurrentFloorState);
                    return;
                }
            }

            bool restartedFromResult = Flow.Phase == MatchPhase.Over;
            if (restartedFromResult)
            {
                Flow.Restart();
            }

            IsPaused = false;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            RoundOver = false;
            Message = "";

            round = null;

            if (Map != null)
            {
                foreach (Door door in Map.Doors)
                {
                    door.ForceClose();
                }

                Map.NoiseLog.Clear();
            }

            if (ExitGate.Instance != null)
            {
                ExitGate.Instance.ResetGate();
            }
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.StopAlarmSiren();
            }

            foreach (PlayerRig rig in Players)
            {
                rig.ResetForRound();
            }

            if (restartedFromResult)
            {
                if (SkipPreview)
                {
                    for (int i = 0; i < Players.Count; i++)
                    {
                        Flow.SetReady(i, true);
                    }

                    Flow.Tick();
                }
                else
                {
                    ShowPreview();
                }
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
