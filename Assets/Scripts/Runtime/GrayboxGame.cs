using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public class GrayboxGame : MonoBehaviour
    {
        public static GrayboxGame Instance { get; private set; }

        /// <summary>Every human player in this match; one in single-player. The fields below are shortcuts for the first.</summary>
        public List<PlayerRig> Players = new List<PlayerRig>();

        /// <summary>Optional autonomous third-person AI companion survivor (single-player only, excluded from <see cref="Players"/>).</summary>
        public PlayerRig AiCompanion;

        /// <summary>AI brain driving <see cref="AiCompanion"/>.</summary>
        public AiSurvivorCompanion CompanionBrain;

        /// <summary>All survivor rigs that Onis can perceive, chase, and grab (all human <see cref="Players"/> plus active <see cref="AiCompanion"/>).</summary>
        public List<PlayerRig> OniTargets { get; } = new List<PlayerRig>();

        /// <summary>Rebuilds <see cref="OniTargets"/> in place so all existing <see cref="OniController"/> references see updates immediately.</summary>
        public void SyncOniTargets()
        {
            OniTargets.Clear();
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i] != null)
                {
                    OniTargets.Add(Players[i]);
                }
            }

            if (AiCompanion != null && (CompanionBrain == null || CompanionBrain.CompanionActive))
            {
                OniTargets.Add(AiCompanion);
            }
        }
        public PlayerController Player;
        public PlayerHealth Health;
        public PlayerPressure Pressure;
        public PlayerStamina Stamina;
        public RoomMap Map;
        public OniController Oni;
        public List<OniController> Onis = new List<OniController>();
        public Vector3 SpawnPosition;

        /// <summary>Runs the floor's reconfigurations (moving rooms); null on floors that do not reconfigure.</summary>
        public ReconfigDirector Reconfig;

        /// <summary>The smoke of the floor (D-083): a grid in every room's frame, the canisters' sources, what sight and the picture read.</summary>
        public SmokeAir Air;

        /// <summary>
        /// Whether there is an abyss to fall into: on a floor whose rooms move apart, or that has a door opening onto nothing. A bare map
        /// (tests) has neither, and a body parked outside the maze there has not fallen.
        /// </summary>
        public bool HasAbyss => Reconfig != null || (Map != null && Map.Doors.Exists(door => door.FacesNothing));
        public string Message = "";
        public bool RoundOver { get; private set; }

        /// <summary>Unscaled time the result screen came up; confirmations are ignored for <see cref="OverInputDelay"/> after it.</summary>
        public float OverShownAt { get; private set; }

        public const float OverInputDelay = 0.6f;

        /// <summary>A single player's defeat reason (the name that downed them), for the result screen.</summary>
        public string DefeatCause { get; private set; } = "";

        public bool OverAcceptsInput => Flow.Phase == MatchPhase.Over && Time.unscaledTime - OverShownAt >= OverInputDelay;
        public bool IsPaused { get; private set; }

        public RunState Run { get; set; }
        public CalibrationTutorial Tutorial { get; } = new CalibrationTutorial();
        public GrayboxBootstrap Bootstrap { get; set; }

        /// <summary>Mode select, map preview, play, result. Nothing in the maze moves unless this is <see cref="MatchPhase.Playing"/>.</summary>
        public MatchFlow Flow { get; } = new MatchFlow();

        /// <summary>Full-screen map shown behind the menu and during the preview.</summary>
        public MapView Preview;
        public Bounds MazeBounds;
        public bool IsLayoutScanOpen { get; private set; }
        private PlayerRig layoutScanRig;

        /// <summary>Camera showing a dark CRT tube during the mode-select menu (B-024).</summary>
        public Camera MenuCamera;

        /// <summary>Builds the players and onis for the chosen player count. Set by the bootstrap.</summary>
        public System.Action<int> BuildMatch;

        /// <summary>Skip the map preview when a round restarts (tests drive the maze directly).</summary>
        public bool SkipPreview;

        /// <summary>
        /// Design decision (2026-12-15): Do NOT reveal the overhead hex maze map during pre-deploy briefing.
        /// Map discovery / recon is reserved as in-game gameplay content (e.g. LayoutScanner, terminal intel).
        /// </summary>
        public static bool RevealMapInPreview = false;

        public bool IsPreviewShowing => RevealMapInPreview && Flow.Phase == MatchPhase.MapPreview && Preview != null && Preview.Camera != null && Preview.Camera.enabled;
        public bool IsPlaying => Flow.Phase == MatchPhase.Playing;

        /// <summary>The floor was cleared and the players are in the intermission room (debrief, loadout, perk, medical).</summary>
        public bool IsInIntermission => Flow.Phase == MatchPhase.Intermission;

        /// <summary>What happened on the current floor; the intermission's debrief reads it.</summary>
        public FloorStats Stats { get; } = new FloorStats();

        /// <summary>A player is watching the onis through the observe camera (development tool).</summary>
        public bool AnyObserving
        {
            get
            {
                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i] != null && Players[i].Observing)
                    {
                        return true;
                    }
                }

                return false;
            }
        }
        public bool IsSimulationRunning => IsPlaying && !IsPaused && !RoundOver && !IsPreviewShowing;

        /// <summary>Who is still in the maze and how the round ended.</summary>
        public CoopRound Round => round ?? (round = new CoopRound(Mathf.Max(1, Players.Count)));

        private CoopRound round;
        private Coroutine resetRoutine;
        private bool metricsWritten;
        private int leftIntermissionFrame = -1;

        /// <summary>The intermission closed this frame; the key press that closed it must not also ready up the preview.</summary>
        public bool JustLeftIntermission => Time.frameCount == leftIntermissionFrame;

        private const string ReduceMotionPref = "ReduceMotion";
        private const string CrtFxPref = "CrtFx";

        private void Awake()
        {
            Instance = this;
            StoryVideoOverlay.ResetForScene();
            StoryArchive.ResetForScene();
            StoryBox.ResetForScene();
            PlayerCameraBob.ReduceMotion = PlayerPrefs.GetInt(ReduceMotionPref, 0) == 1;
            CrtScreen.SimplifiedFx = PlayerPrefs.GetInt(CrtFxPref, 0) == 1;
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
            InputDeviceTracker.Tick();
            if (IsSimulationRunning)
            {
                // Time spent watching onis through the observe camera is not play time: it has its own counter.
                if (AnyObserving)
                {
                    Stats.TickObserved(Time.deltaTime);
                }
                else
                {
                    Stats.Tick(Time.deltaTime);
                }
            }

            if (Flow.Phase == MatchPhase.Intermission)
            {
                UpdateIntermission();
                return;
            }

            if (Flow.Phase == MatchPhase.ModeSelect)
            {
                if (ModeSelectQuits(Input.GetKeyDown(KeyCode.Escape), Input.GetKeyDown(KeyCode.Q)))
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

            GamepadMenuInput.MenuNav nav = GamepadMenuInput.Read();
            bool padPause = (Players.Count > 1 && Players[1].Controller.InputSource is PadSlotInput pad && pad.PausePressed())
                || (Players.Count == 1 && nav.Pause);
            if ((Input.GetKeyDown(KeyCode.Escape) || padPause) && IsPlaying)
            {
                if (IsLayoutScanOpen)
                {
                    CloseLayoutScan();
                }
                else
                {
                    TogglePause();
                }
            }

            if (IsLayoutScanOpen && IsPlaying && !IsPaused && Preview != null)
            {
                if (Input.GetKey(KeyCode.Q))
                {
                    Preview.Rotate(-90f * Time.deltaTime);
                }
                else if (Input.GetKey(KeyCode.E))
                {
                    Preview.Rotate(90f * Time.deltaTime);
                }

                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    Preview.Zoom(scroll * 0.15f);
                }
            }

            if (IsPreviewShowing)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || (Players.Count == 1 && nav.Confirm))
                {
                    Message = "";
                    BeginPlay();
                    return;
                }
            }

            if (IsPaused)
            {
                if (Input.GetKeyDown(KeyCode.V))
                {
                    ToggleReduceMotion();
                }
                else if (Input.GetKeyDown(KeyCode.B))
                {
                    ToggleSimplifiedFx();
                }
                else if (Input.GetKeyDown(KeyCode.Q))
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

            if (Input.GetKeyDown(KeyCode.R) && (Flow.Phase != MatchPhase.Over || OverAcceptsInput))
            {
                ResetRound();
            }
        }

        public void ToggleReduceMotion()
        {
            PlayerCameraBob.ReduceMotion = !PlayerCameraBob.ReduceMotion;
            PlayerPrefs.SetInt(ReduceMotionPref, PlayerCameraBob.ReduceMotion ? 1 : 0);
        }

        public void ToggleSimplifiedFx()
        {
            CrtScreen.SimplifiedFx = !CrtScreen.SimplifiedFx;
            PlayerPrefs.SetInt(CrtFxPref, CrtScreen.SimplifiedFx ? 1 : 0);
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
            FinishFloor(FloorOutcome.Abandoned);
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

        /// <summary>Esc / Q on the home page leave the game, unless the archive has them (or closed this very frame).</summary>
        internal bool ModeSelectQuits(bool escape, bool q) => !StoryArchive.BlocksInput && (escape || q);

        public void OnPlayerDown(PlayerRig rig, string source)
        {
            if (RoundOver || rig == null || !rig.IsActive)
            {
                return;
            }

            if (rig.IsAiCompanion)
            {
                rig.SetOut();
                return;
            }

            if (IsLayoutScanOpen && (layoutScanRig == null || layoutScanRig == rig))
            {
                CloseLayoutScan();
            }

            bool alone = Players.Count <= 1;
            PlayerCameraBob bob = alone ? rig.GetComponent<PlayerCameraBob>() : null;
            float topple = bob != null && PlayerCameraBob.Enabled ? PlayerCameraBob.ToppleSeconds : 0f;
            rig.SetOut();
            if (bob != null)
            {
                bob.Topple(rig.Screen);
            }
            else if (rig.Screen != null)
            {
                rig.Screen.BeginCollapse();
            }

            Round.MarkOut(rig.Id);
            if (Players.Count <= 1)
            {
                // A knockdown that cannot get up comes with its reason; every other source is a name.
                string cause = source != null && source.Contains("爬不起來") ? source : "CAUGHT by " + source;
                DefeatCause = source ?? "";
                if (Run != null)
                {
                    Run.MarkDefeat();
                    StoryBox.OnFloorEnded(Run.CurrentFloor, StoryFloorEnd.Died, Stats, source);
                    EndRound(cause + " (Floor " + Run.CurrentFloor + ") — press R to restart", false, topple + DownHoldSeconds(rig));
                }
                else
                {
                    EndRound(cause + " — press R to restart", false, topple + DownHoldSeconds(rig));
                }
            }
            else if (Round.IsOver)
            {
                if (AllOutFell())
                {
                    // Nobody is left because they all fell: the floor starts over on a new map, nobody is caught.
                    BeginRestartAfterFall(DownHoldSeconds(rig));
                }
                else
                {
                    FinishCoopRound();
                }
            }
        }

        /// <summary>Players that went out by falling into the gap this floor (two players).</summary>
        private readonly HashSet<int> fellOut = new HashSet<int>();

        private Coroutine fallRoutine;

        private bool AllOutFell()
        {
            if (Round.Outcome != CoopOutcome.Failed)
            {
                return false;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                if (!fellOut.Contains(Players[i].Id))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// A player went over the edge of a room into the gap. Alone: the floor starts over on a new map with nothing in hand
        /// (<see cref="RestartFloorAfterFall"/>), not a defeat. Two players: the one who fell is out like any other, and only if
        /// both fell does the floor start over.
        /// </summary>
        public void PlayerFell(PlayerRig rig)
        {
            if (RoundOver || rig == null || !rig.IsActive || fallRoutine != null)
            {
                return;
            }

            if (rig.IsAiCompanion)
            {
                rig.SetOut();
                return;
            }

            Stats.AddFall();
            bool heldByOni = rig.Grab != null && rig.Grab.IsHolding;
            string reconfigPhase = Reconfig != null ? Reconfig.Phase.ToString() : "None";
            int rerolls = Run != null ? Run.Rerolls : -1;
            Debug.LogWarning($"[B-038] PlayerFell pos={rig.transform.position} held={heldByOni} reconfig={reconfigPhase} rerolls={rerolls}");
            if (Players.Count <= 1)
            {
                BeginRestartAfterFall(DownHoldSeconds(rig), rig);
                return;
            }

            fellOut.Add(rig.Id);
            OnPlayerDown(rig, "墜入深淵");
        }

        private void BeginRestartAfterFall(float delay, PlayerRig collapsing = null)
        {
            CloseLayoutScan();
            if (fallRoutine != null)
            {
                return;
            }

            // The maze stops while the screen goes dark; the body keeps falling.
            RoundOver = true;
            if (collapsing != null && collapsing.Screen != null)
            {
                collapsing.Screen.BeginCollapse();
            }

            fallRoutine = StartCoroutine(RestartAfterFallRoutine(delay));
        }

        private IEnumerator RestartAfterFallRoutine(float delay)
        {
            yield return new WaitForSeconds(delay);
            fallRoutine = null;
            RestartFloorAfterFall();
        }

        private const ulong FallSeedSalt = 0xFA11000000000000UL;

        /// <summary>
        /// Lays the current floor out again on a new map (the same floor number, the same cards): every item is gone, belt and key
        /// pouch included; health and injuries stay as they were at the fall. The floor's row is written as a fall. False when there
        /// is no run or no bootstrap to build with.
        /// </summary>
        public bool RestartFloorAfterFall()
        {
            if (Run == null || Bootstrap == null)
            {
                return false;
            }

            FinishFloor(FloorOutcome.Fell);
            var health = new List<int>();
            var injuries = new List<List<InjuryRecord>>();
            foreach (PlayerRig each in Players)
            {
                health.Add(each.Health != null ? each.Health.CurrentHealth : 0);
                injuries.Add(each.Stamina != null ? InjuryRecords.Read(each.Stamina.Modifiers) : new List<InjuryRecord>());
                each.Inventory?.ClearAll();
                each.CarriedInjuries.Clear();
            }

            fellOut.Clear();
            Run.RerollFloor(SeededRandom.Derive(Run.MasterSeed, FallSeedSalt + (ulong)Run.Rerolls).NextUInt64());
            Bootstrap.RebuildFloor(Run.CurrentFloorState);
            if (Players.Count <= 1)
            {
                StoryBox.OnPlayerFell(Run.CurrentFloor);
            }

            for (int i = 0; i < Players.Count; i++)
            {
                PlayerRig each = Players[i];
                if (each.Health != null && health[i] > 0)
                {
                    each.Health.SetCurrent(health[i]);
                }

                if (each.Stamina != null)
                {
                    each.Stamina.Modifiers.RemoveByTag(Injuries.Tag);
                    InjuryRecords.Apply(each.Stamina.Modifiers, injuries[i]);
                    each.CarriedInjuries = new List<InjuryRecord>(injuries[i]);
                }
            }

            return true;
        }

        /// <summary>An oni fell into the gap: it is gone from the maze and comes back later in the room farthest from every player.</summary>
        public void OniFell(OniController oni)
        {
            if (oni == null || !oni.gameObject.activeSelf)
            {
                return;
            }

            oni.gameObject.SetActive(false);
            StartCoroutine(OniReturnsRoutine(oni));
        }

        private IEnumerator OniReturnsRoutine(OniController oni)
        {
            yield return new WaitForSeconds(AbyssRules.OniRespawnSeconds);
            if (oni == null)
            {
                yield break;
            }

            Room farthest = null;
            float best = -1f;
            foreach (Room room in Object.FindObjectsOfType<Room>())
            {
                float nearestPlayer = float.MaxValue;
                foreach (PlayerRig rig in Players)
                {
                    if (rig != null && rig.IsActive)
                    {
                        nearestPlayer = Mathf.Min(nearestPlayer, Vector3.Distance(room.Center, rig.Controller.PhysicalPosition));
                    }
                }

                if (nearestPlayer > best)
                {
                    best = nearestPlayer;
                    farthest = room;
                }
            }

            oni.gameObject.SetActive(true);
            if (farthest != null)
            {
                oni.MoveTo(farthest.Center + Vector3.up * (oni.Body.Height * 0.5f + 0.05f));
            }

            oni.ResetOni();
        }

        /// <summary>Seconds the screen keeps going dark after a single player goes down: the collapse, the afterglow, then NO SIGNAL for a beat.</summary>
        private static float DownHoldSeconds(PlayerRig rig)
        {
            if (!CrtScreen.Enabled || rig == null || rig.Screen == null)
            {
                return 0f;
            }

            float scale = rig.Screen.Simplified || rig.Screen.Reduced ? rig.Screen.Tuning.SimplifiedScale : 1f;
            return (rig.Screen.Tuning.CollapseSeconds + rig.Screen.Tuning.AfterglowSeconds) * scale + NoSignalHoldSeconds;
        }

        private const float NoSignalHoldSeconds = 0.9f;

        public void Win()
        {
            if (Players.Count > 0)
            {
                PlayerEscaped(Players[0]);
            }
        }

        public void PlayerEscaped(PlayerRig rig)
        {
            if (RoundOver || rig == null || !rig.IsActive || rig.IsAiCompanion)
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
            CloseLayoutScan();
            FinishFloor(FloorOutcome.Cleared);
            if (Run != null && Run.CurrentFloor == 0)
            {
                Run.CompleteTutorial();
                Message = "第 0 卷校準完成 — 下放至第 1 層觀測站";
                if (Bootstrap != null)
                {
                    Bootstrap.RebuildFloor(Run.CurrentFloorState);
                }
                return;
            }

            RoundOver = true;
            if (Run != null)
            {
                // Out of the maze and into the intermission room: debrief, status, loadout and perk, then the next floor.
                Run.TriggerFloorClear(new SeededRandom((ulong)System.DateTime.UtcNow.Ticks));
                if (Players.Count <= 1)
                {
                    bool hasStandard = Onis.Exists(o => o != null && o.Archetype == OniArchetype.Standard);
                    StoryBox.OnFloorEnded(Run.CurrentFloor, StoryFloorEnd.Cleared, Stats, null, hasStandard);
                }

                Message = outcomeMessage ?? ("FLOOR " + Run.CurrentFloor + " CLEARED — 第 " + Run.CurrentFloor + " 層突破！");
                Flow.EnterIntermission();
                foreach (PlayerRig rig in Players)
                {
                    if (rig.Inventory != null)
                    {
                        rig.Inventory.HasBackpack = Run.HasTacticalBackpack;
                    }
                }

                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                EndRound(outcomeMessage ?? "ESCAPED — press R to restart", true, 4f);
                if (Players.Count > 1)
                {
                    Flow.End();
                }
            }

            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.StopAlarmSiren();
                GrayboxAudio.Instance.PlayWin();
            }
        }

        /// <summary>Keyboard side of the intermission (the HUD handles clicks): 1-3 pick a perk, arrows reorder the belt, H bandages (Harsh), Space leaves.</summary>
        private void UpdateIntermission()
        {
            if (StoryVideoOverlay.BlocksInput)
            {
                if (StoryVideoOverlay.IsPlaying)
                {
                    StoryVideoOverlay.Tick();
                }

                return;
            }

            if (StoryArchive.IsOpen)
            {
                StoryArchive.Tick(StoryArchive.ReadInput());
                return;
            }

            GamepadMenuInput.MenuNav nav = GamepadMenuInput.Read();
            IntermissionInput input = new IntermissionInput
            {
                Perk1 = Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1),
                Perk2 = Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2),
                Perk3 = Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3),
                Left = Input.GetKeyDown(KeyCode.LeftArrow) || nav.Left,
                Right = Input.GetKeyDown(KeyCode.RightArrow) || nav.Right,
                Up = Input.GetKeyDown(KeyCode.UpArrow) || nav.Up,
                Down = Input.GetKeyDown(KeyCode.DownArrow) || nav.Down,
                Treat = Input.GetKeyDown(KeyCode.H),
                Archive = Input.GetKeyDown(KeyCode.A) || nav.Alt,
            };
            bool padReady = Players.Count > 1 && Players[1].Controller.InputSource is PadSlotInput pad && pad.ReadyPressed();
            input.Advance = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || padReady || (Players.Count == 1 && nav.Confirm);
            ApplyIntermissionInput(input);
        }

        /// <summary>One frame of the intermission's keys (read from Input in <see cref="UpdateIntermission"/>; tests pass their own).</summary>
        internal struct IntermissionInput
        {
            public bool Perk1, Perk2, Perk3, Left, Right, Up, Down, Treat, Advance, Archive;
        }

        internal void ApplyIntermissionInput(IntermissionInput i)
        {
            // The archive owns every key while it is open, and on the frame it closes (that Esc / Enter is not ours).
            if (StoryArchive.BlocksInput)
            {
                return;
            }

            if (i.Archive && GrayboxHUD.UsesTerminalIntermission(Players.Count))
            {
                StoryArchive.Open();
                return;
            }

            if (i.Perk1)
            {
                PickPerk(0);
            }
            else if (i.Perk2)
            {
                PickPerk(1);
            }
            else if (i.Perk3)
            {
                PickPerk(2);
            }

            PlayerRig first = Players.Count > 0 ? Players[0] : null;
            if (first != null && first.Inventory != null)
            {
                if (i.Left)
                {
                    MoveSelectedSlot(first, -1);
                }
                else if (i.Right)
                {
                    MoveSelectedSlot(first, 1);
                }
                else if (i.Up)
                {
                    first.Inventory.PrevSlot();
                }
                else if (i.Down)
                {
                    first.Inventory.NextSlot();
                }

                if (i.Treat)
                {
                    TreatInjuries(first);
                }
            }

            if (i.Advance)
            {
                AdvanceFromIntermission();
            }
        }

        /// <summary>Marks the perk to take into the next floor; it can still be changed until the players leave.</summary>
        public bool PickPerk(int index)
        {
            return IsInIntermission && Run != null && Run.PickDraftCard(index);
        }

        /// <summary>Moves the item in the selected slot one slot over (and the selection with it).</summary>
        public bool MoveSelectedSlot(PlayerRig rig, int direction)
        {
            if (!IsInIntermission || rig == null || rig.Inventory == null)
            {
                return false;
            }

            PlayerInventory inventory = rig.Inventory;
            int from = inventory.SelectedIndex;
            int to = from + direction;
            if (!inventory.SwapSlots(from, to))
            {
                return false;
            }

            inventory.SelectSlot(to);
            return true;
        }

        /// <summary>Swaps two of a player's belt slots in the intermission.</summary>
        public bool SwapSlots(PlayerRig rig, int a, int b)
        {
            return IsInIntermission && rig != null && rig.Inventory != null && rig.Inventory.SwapSlots(a, b);
        }

        /// <summary>
        /// Uses a medical injector from the belt on the player's injuries in the intermission. Only on difficulties that
        /// carry injuries over; elsewhere the next floor's reset clears them anyway and the injector would be wasted.
        /// </summary>
        public bool TreatInjuries(PlayerRig rig)
        {
            if (!IsInIntermission || Run == null || !Run.Difficulty.IntermissionTreatment ||
                rig == null || rig.Inventory == null || rig.Stamina == null || rig.Stamina.InjuryCount == 0)
            {
                return false;
            }

            if (!rig.Inventory.Consume(PickupType.MedicalInjector))
            {
                return false;
            }

            // Same effect as using the injector in the maze (UseTacticalItem).
            rig.Stamina.Modifiers.RemoveByTag(Injuries.Tag);
            rig.Stamina.Pool?.Restore(50f);
            if (rig.Health != null)
            {
                rig.Health.Heal(ItemTuning.MedicalInjectorHeal);
            }

            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayItemPickup();
            }

            return true;
        }

        /// <summary>Picks the run's difficulty on the mode select; locked once the run's play begins.</summary>
        public bool SetDifficulty(DifficultyDefinition difficulty)
        {
            return Flow.Phase == MatchPhase.ModeSelect && Run != null && Run.SetDifficulty(difficulty);
        }

        /// <summary>Leaves the intermission with the picked perk: the elevator starts and the next floor's preview opens.</summary>
        public bool AdvanceFromIntermission()
        {
            if (!IsInIntermission || Run == null || !Run.HasPendingDraft)
            {
                return false;
            }

            Run.ConfirmPendingDraft();
            foreach (PlayerRig rig in Players)
            {
                rig.CarriedInjuries = FloorStart.Carry(rig.Stamina != null ? rig.Stamina.Modifiers : null, Run.Difficulty);
            }

            Flow.LeaveIntermission();
            leftIntermissionFrame = Time.frameCount;
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayElevatorStart();
            }

            if (Bootstrap != null)
            {
                Bootstrap.RebuildFloor(Run.CurrentFloorState);
            }
            else
            {
                PrepareFloorPreview();
            }

            return true;
        }

        /// <summary>Picks a perk and leaves the intermission at once (the old one-step choice).</summary>
        public void SelectPerkAndAdvance(int index)
        {
            if (PickPerk(index))
            {
                AdvanceFromIntermission();
            }
        }

        /// <summary>What a player starts a floor with after the reset cleared every modifier (Core <see cref="FloorStart"/>).</summary>
        public void ApplyFloorStart(PlayerRig rig)
        {
            if (rig == null || rig.Stamina == null)
            {
                return;
            }

            FloorStart.Apply(rig.Stamina.Modifiers, Run, rig.CarriedInjuries);
            if (rig.Pressure != null && Run != null)
            {
                foreach (CardDefinition card in Run.ActiveCards)
                {
                    if (card.EffectKind == CardEffectKind.SpikeSafeBonus)
                    {
                        rig.Pressure.AdjustTiming(card, card.BonusValue);
                    }
                }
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
            StoryBox.Flash.Clear();
            if (Players.Count <= 1 && Run != null && Run.CurrentFloor >= 4)
            {
                StoryBox.OnFloorEntered(Run.CurrentFloor);
            }

            Stats.Reset();
            metricsWritten = false;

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

            if (AiCompanion != null && AiCompanion.Pressure != null)
            {
                AiCompanion.Pressure.ResetAll();
            }

            Flow.ResetToPreview(Players.Count > 0 ? Players.Count : 1);
            if (SkipPreview)
            {
                BeginPlay();
            }
            else
            {
                string startKey = InputDeviceTracker.UsingGamepad ? InputDeviceTracker.ConfirmLabel() : "[Space]";
                Message = "第 " + (Run != null ? Run.CurrentFloor : 1) + " 層迷宮已就緒 — 按 " + startKey + " 或點選出發準備！";
                ShowPreview();
            }
        }

        /// <summary>Records how the floor ended and appends its CSV row, once per floor. Floors nobody played (no seconds) write nothing.</summary>
        private void FinishFloor(FloorOutcome outcome)
        {
            if (metricsWritten || Stats.Seconds <= 0f)
            {
                return;
            }

            metricsWritten = true;
            Stats.SetOutcome(outcome);
            FloorMetricsContext context = new FloorMetricsContext
            {
                Timestamp = System.DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture),
                RunSeed = Run != null ? Run.MasterSeed : 0UL,
                Floor = Run != null ? Run.CurrentFloor : 1,
                Difficulty = Run != null ? Run.Difficulty.Id : string.Empty,
                Players = Mathf.Max(1, Players.Count),
            };
            FloorMetricsLog.Append(FloorMetricsCsv.Header, FloorMetricsCsv.Row(Stats, context));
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
            FinishFloor(won ? FloorOutcome.Cleared : FloorOutcome.Died);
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
                OverShownAt = Time.unscaledTime;
            }
            else if (!won)
            {
                // A single player's defeat stops on the result screen once the tube has gone dark.
                ScheduleOver(resetDelay);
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
            if (count == 1)
            {
                StoryBox.OnSinglePlayerStart();
            }

            ShowPreview();
        }

        /// <summary>Starts the story-integrated Floor 0 calibration tutorial (1 slow oni, no spikes, descends to Floor 1 on clear).</summary>
        public void StartTutorial()
        {
            if (Flow.Phase != MatchPhase.ModeSelect)
            {
                return;
            }

            Run.Reset((ulong)System.DateTime.UtcNow.Ticks);
            Run.StartAtFloor(0);
            Tutorial.Reset();
            BuildMatch?.Invoke(1);
            Flow.SelectPlayers(1);
            if (Bootstrap != null)
            {
                Bootstrap.RebuildFloor(Run.CurrentFloorState);
            }
            StoryBox.OnSinglePlayerStart();
            Message = "";
            BeginPlay();
            SetSpawnRoomDoorsLocked(true);
            SetTutorialOnisEnabled(false);
        }

        internal void SetSpawnRoomDoorsLocked(bool locked)
        {
            if (Map == null)
            {
                return;
            }

            Room spawn = Map.Nearest(SpawnPosition);
            if (spawn == null)
            {
                return;
            }

            RoomId spawnId = new RoomId(spawn.Coord.x, spawn.Coord.y);
            for (int i = 0; i < Map.Doors.Count; i++)
            {
                Door door = Map.Doors[i];
                if (door != null && (door.RoomA.Equals(spawnId) || door.RoomB.Equals(spawnId)))
                {
                    door.SetTutorialLocked(locked);
                }
            }
        }

        internal void SetTutorialOnisEnabled(bool active)
        {
            for (int i = 0; i < Onis.Count; i++)
            {
                if (Onis[i] != null)
                {
                    Onis[i].enabled = active;
                }
            }
        }

        public void OnTutorialRoom1Unlocked()
        {
            SetSpawnRoomDoorsLocked(false);
            SetTutorialOnisEnabled(true);
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayGateOpened();
                GrayboxAudio.Instance.PlayLockSuccess();
            }
        }

        /// <summary>A new run on a new seed, on the floor the game was started for (1 unless <see cref="GrayboxBootstrap.StartFloor"/> says otherwise).</summary>
        private void StartNewRun()
        {
            Run.Reset((ulong)System.DateTime.UtcNow.Ticks);
            Run.StartAtFloor(GrayboxBootstrap.StartFloor);
        }

        /// <summary>Tear the match down and return to the one/two player choice.</summary>
        public void BackToMenu()
        {
            if (Flow.Phase != MatchPhase.MapPreview && Flow.Phase != MatchPhase.Over)
            {
                return;
            }

            FinishFloor(FloorOutcome.Abandoned);
            StoryBox.Flash.Clear();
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

            if (AiCompanion != null)
            {
                Destroy(AiCompanion.gameObject);
                AiCompanion = null;
            }

            CompanionBrain = null;
            Players.Clear();
            OniTargets.Clear();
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
            StartFreshRunForMenu();
            ShowPreview();
        }

        /// <summary>
        /// Back on the menu after play began, the next match is a new run, so the difficulty can be chosen again. Still on
        /// floor 1 the maze is kept (same seed); past it, floor 1 of a new seed is built.
        /// </summary>
        private void StartFreshRunForMenu()
        {
            if (Run == null || !Run.HasStarted)
            {
                return;
            }

            if (Run.CurrentFloor == 1)
            {
                Run.Reset(Run.MasterSeed);
                return;
            }

            StartNewRun();
            if (Bootstrap != null)
            {
                Bootstrap.RebuildFloor(Run.CurrentFloorState, forMenu: true);
            }
        }

        /// <summary>A player says they are ready (or not) on the map preview; when everyone is, the match begins.</summary>
        public void SetReady(int playerId, bool ready)
        {
            bool wasPlaying = Flow.Phase == MatchPhase.Playing;
            Flow.SetReady(playerId, ready);
            Flow.Tick();
            if (!wasPlaying && Flow.Phase == MatchPhase.Playing)
            {
                VcrDeployTransition.Play(this, BeginPlay, skipImmediately: SkipPreview);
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
                Preview.Camera.enabled = RevealMapInPreview && Flow.Phase != MatchPhase.ModeSelect;
            }

            if (MenuCamera != null && !RevealMapInPreview)
            {
                MenuCamera.enabled = true;
            }

            foreach (PlayerRig rig in Players)
            {
                rig.HideCameras();
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>Toggles the Floor 6+ LayoutScanner 45-degree true-layout view (B-029 Plan 4).</summary>
        public bool ToggleLayoutScan(PlayerRig rig)
        {
            if (!IsPlaying || Preview == null || Preview.Camera == null || rig == null || !rig.IsInPlay)
            {
                return false;
            }

            if (IsLayoutScanOpen)
            {
                CloseLayoutScan();
                return true;
            }

            layoutScanRig = rig;
            if (MazeBounds.size.sqrMagnitude > 0.01f)
            {
                Preview.Frame(MazeBounds);
            }

            if (Run != null)
            {
                Preview.ApplyIntel(Run.Intel);
            }

            Preview.Camera.enabled = true;
            foreach (PlayerRig p in Players)
            {
                p.HideCameras();
            }

            IsLayoutScanOpen = true;
            return true;
        }

        public void CloseLayoutScan()
        {
            if (!IsLayoutScanOpen)
            {
                return;
            }

            IsLayoutScanOpen = false;
            layoutScanRig = null;
            if (Preview != null && Preview.Camera != null)
            {
                Preview.Camera.enabled = false;
            }

            if (IsPlaying)
            {
                foreach (PlayerRig p in Players)
                {
                    if (p != null && p.IsInPlay)
                    {
                        p.ShowFirstPerson();
                    }
                }
            }
        }

        private void BeginPlay()
        {
            Message = "";

            if (Run != null)
            {
                Run.Begin();
            }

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
                if (rig.Screen != null)
                {
                    // The map has gone; a dark beat, then the picture opens from the line. Input is not held back.
                    rig.Screen.WarmUp(rig.Screen.Tuning.StartBlackSeconds);
                }
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void ResetRound()
        {
            CloseLayoutScan();
            FinishFloor(FloorOutcome.Abandoned);
            StoryBox.Flash.Clear();
            if (resetRoutine != null)
            {
                StopCoroutine(resetRoutine);
                resetRoutine = null;
            }

            if (Run != null && Run.IsRunOver)
            {
                StartNewRun();
                foreach (PlayerRig rig in Players)
                {
                    rig.CarriedInjuries.Clear();
                }

                if (Bootstrap != null)
                {
                    Bootstrap.RebuildFloor(Run.CurrentFloorState);
                    return;
                }
            }

            // From the intermission this replays the same floor and takes no perk.
            bool restartedFromResult = Flow.Phase == MatchPhase.Over || Flow.Phase == MatchPhase.Intermission;
            if (Flow.Phase == MatchPhase.Intermission && Run != null)
            {
                Run.CancelDraft();
            }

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
            Stats.Reset();
            metricsWritten = false;

            fellOut.Clear();

            // Every room home and the clock from the start, whatever the last round left moving.
            BreachGel.ClearAll();
            if (Air != null)
            {
                Air.Clear();
            }

            if (Reconfig != null)
            {
                Reconfig.ResetFloor();
            }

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
                ApplyFloorStart(rig);
            }

            if (AiCompanion != null)
            {
                AiCompanion.ResetForRound();
                CompanionBrain?.ResetBrain();
                if (CompanionBrain != null && !CompanionBrain.CompanionActive)
                {
                    CompanionBrain.SetCompanionActive(false);
                }
            }

            SyncOniTargets();

            // Props the round knocked about go back to where they were built.
            foreach (IPhysicalProp prop in PhysicalProps.All)
            {
                (prop as PhysicalProp)?.ResetToSpawn();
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

        private void ScheduleOver(float delay)
        {
            if (resetRoutine != null)
            {
                StopCoroutine(resetRoutine);
            }

            resetRoutine = StartCoroutine(OverAfter(delay));
        }

        private IEnumerator OverAfter(float delay)
        {
            yield return new WaitForSeconds(delay);
            resetRoutine = null;
            if (RoundOver && Flow.Phase == MatchPhase.Playing)
            {
                Flow.End();
                OverShownAt = Time.unscaledTime;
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
