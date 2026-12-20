using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Minimalist, high-immersion first-person heads-up display.
    /// Clean visual gauges, large legible typography (20pt~32pt), and zero paragraph clutter during gameplay.
    /// Full tactical dossier, controls manual, and perk breakdowns are available via the [Esc] pause screen.
    /// </summary>
    public class GrayboxHUD : MonoBehaviour
    {
        public GrayboxGame Game;

        private GUIStyle headerStyle;
        private GUIStyle labelStyle;
        private GUIStyle itemTitleStyle;
        private GUIStyle itemSubStyle;
        private GUIStyle perkBadgeStyle;
        private GUIStyle emptySlotStyle;
        private GUIStyle toastTitleStyle;
        private GUIStyle toastDescStyle;
        private GUIStyle warningStyle;
        private GUIStyle messageStyle;
        private GUIStyle pauseTitleStyle;
        private GUIStyle pauseTextStyle;
        private GUIStyle pauseHeaderStyle;
        private GUIStyle pauseItemStyle;
        private GUIStyle cardTitleStyle;
        private GUIStyle cardDescStyle;
        private GUIStyle cardButtonStyle;
        private GUIStyle pauseButtonStyle;
        private GUIStyle slotTabStyle;
        private GUIStyle slotTabSelectedStyle;
        private GUIStyle chromeStyle;
        private GUIStyle chromeCenterStyle;
        private static readonly Core.CrtScreenTuning ChromeTuning = new Core.CrtScreenTuning();
        private const string ModelTag = "VT-1965";

        private void EnsureStyles()
        {
            if (labelStyle != null)
            {
                return;
            }

            headerStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(26),
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.CyanAccent }
            };

            labelStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(24),
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            itemTitleStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(26),
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.GoldAccent }
            };

            itemSubStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(20),
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            perkBadgeStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(22),
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.CyanAccent }
            };

            emptySlotStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(22),
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextMuted }
            };

            toastTitleStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(30),
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.GoldAccent }
            };

            toastDescStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(22),
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            warningStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(32),
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.RedAccent }
            };

            messageStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(24),
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            pauseTitleStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(42),
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            pauseTextStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(20),
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextMuted }
            };

            pauseHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(24),
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.CyanAccent }
            };

            pauseItemStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(20),
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            cardTitleStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(26),
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.GoldAccent }
            };

            cardDescStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(20),
                wordWrap = true,
                alignment = TextAnchor.UpperCenter,
                normal = { textColor = TacticalUI.TextWhite }
            };

            cardButtonStyle = new GUIStyle(GUI.skin.button)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(22),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.TextWhite, background = TacticalUI.ButtonNormalTex },
                hover = { textColor = TacticalUI.GoldAccent, background = TacticalUI.ButtonHoverTex },
                active = { textColor = TacticalUI.GreenAccent, background = TacticalUI.ButtonActiveTex }
            };

            pauseButtonStyle = new GUIStyle(GUI.skin.button)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(22),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.TextWhite, background = TacticalUI.ButtonNormalTex },
                hover = { textColor = TacticalUI.CyanAccent, background = TacticalUI.ButtonHoverTex },
                active = { textColor = TacticalUI.GreenAccent, background = TacticalUI.ButtonActiveTex }
            };

            slotTabStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(19),
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextMuted }
            };

            slotTabSelectedStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(20),
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.CyanAccent }
            };

            chromeStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(13),
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.ChromeText }
            };

            chromeCenterStyle = new GUIStyle(chromeStyle)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(18),
                alignment = TextAnchor.MiddleCenter
            };
        }

        /// <summary>The camera-OSD layout of one player's half: four corners, a clear middle and the Tab readout panel.</summary>
        public struct HudCorners
        {
            public Rect TopLeft, TopRight, BottomLeft, BottomRight, Center, DispPanel;
        }

        /// <summary>Text size in font units for corner text: 2 with room, 1 in a narrow half.</summary>
        public static int HudUnits(Rect half)
        {
            return half.width >= 560f ? 2 : 1;
        }

        /// <summary>Line height of corner text for a given half.</summary>
        public static float HudLineHeight(Rect half)
        {
            return (TacticalUI.UnitSize(HudUnits(half)) + 4) * TacticalUI.ScaleFor(half.height);
        }

        /// <summary>
        /// Pure layout. The four corners never overlap each other and stay inside <paramref name="half"/>; the readout
        /// panel sits on the left between the two left corners and is never wider than half of the half.
        /// </summary>
        public static HudCorners CornerRects(Rect half)
        {
            float s = TacticalUI.ScaleFor(half.height);
            float lh = HudLineHeight(half);
            float m = (ChromeInset + 4f) * s;
            float gap = 8f * s;
            float cw = Mathf.Min(360f * s, half.width * 0.5f - m - gap * 0.5f);
            cw = Mathf.Max(cw, 40f);

            HudCorners c = new HudCorners();
            c.TopLeft = new Rect(half.x + m, half.y + m, cw, lh * 2f);
            c.TopRight = new Rect(half.xMax - m - cw, half.y + m, cw, lh * 2f);
            c.BottomLeft = new Rect(half.x + m, half.yMax - m - lh * 3f, cw, lh * 3f);
            c.BottomRight = new Rect(half.xMax - m - cw, half.yMax - m - lh * 3f, cw, lh * 3f);

            float centerW = Mathf.Min(560f * s, half.width - m * 2f);
            c.Center = new Rect(half.center.x - centerW * 0.5f, half.center.y + 40f * s, centerW, lh * 3f);

            float panelTop = c.TopLeft.yMax + gap;
            float panelBottom = c.BottomLeft.y - gap;
            float panelW = Mathf.Min(half.width * 0.5f, 440f * s);
            c.DispPanel = new Rect(half.x + m, panelTop, panelW, Mathf.Max(0f, panelBottom - panelTop));
            return c;
        }

        /// <summary>The top-left block of a player's HUD (kept for layout tests).</summary>
        public static Rect PanelRect(Rect half)
        {
            return CornerRects(half).TopLeft;
        }

        private int pauseIndex;
        private bool controlsMenuOpen;
        private int controlsIndex;
        private bool listeningRebind;

        private static readonly Core.GameAction[] RebindActions =
        {
            Core.GameAction.Walk,
            Core.GameAction.Sprint,
            Core.GameAction.Jump,
            Core.GameAction.Crouch,
            Core.GameAction.WallHug,
            Core.GameAction.PeekInteract,
            Core.GameAction.UseItem,
            Core.GameAction.Grip,
            Core.GameAction.LeanLeft,
            Core.GameAction.LeanRight,
            Core.GameAction.MapStatus,
            Core.GameAction.Pause
        };

        private string tutorialToast = "";
        private float tutorialToastUntil;
        private string statusToast = "";
        private float statusToastUntil;

        /// <summary>Shows a brief unobtrusive status toast at top-center (used by runtime tools like [F7]/[F8] companion controls).</summary>
        public void ShowStatusToast(string text, float seconds = 2.5f)
        {
            statusToast = text ?? "";
            statusToastUntil = Time.unscaledTime + Mathf.Max(0.2f, seconds);
        }

        // Diegetic HUD restraint state (per-player, max 2): vitals auto-fade during calm full-health exploration,
        // and verbose item descriptions appear only briefly on pickup/switch or when holding Tab.
        private readonly float[] vitalsAlpha = { 1f, 1f };
        private readonly float[] vitalsCalmTime = { 0f, 0f };
        private readonly float[] itemHintTimer = { 0f, 0f };
        private readonly int[] lastObservedSlot = { -1, -1 };
        private readonly Core.PickupType[] lastObservedItem = { Core.PickupType.None, Core.PickupType.None };
        private readonly bool[] lastObservedHasItem = { false, false };

        private void UpdateHudRestraint()
        {
            if (Game == null || Game.Players == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < Game.Players.Count && i < 2; i++)
            {
                PlayerRig rig = Game.Players[i];
                if (rig == null)
                {
                    continue;
                }

                bool dispOpen = rig.Readout != null && rig.Readout.Open > 0.01f;
                float hpRatio = rig.Health != null ? rig.Health.Ratio : 1f;
                bool hpCrit = rig.Health != null && rig.Health.IsCritical;
                float staRatio = (rig.Stamina != null && rig.Stamina.Pool != null) ? Mathf.Clamp01(rig.Stamina.Pool.Ratio) : 1f;
                int injuries = rig.Stamina != null ? Core.InjuryRecords.Read(rig.Stamina.Modifiers).Count : 0;

                bool vitalsActive = dispOpen || hpRatio < 0.995f || hpCrit || staRatio < 0.985f || injuries > 0 || Game.Stats.Seconds < 2.2f;
                if (vitalsActive)
                {
                    vitalsCalmTime[i] = 0f;
                    vitalsAlpha[i] = Mathf.MoveTowards(vitalsAlpha[i], 1f, dt * 7.0f);
                }
                else
                {
                    vitalsCalmTime[i] += dt;
                    if (vitalsCalmTime[i] >= 2.5f)
                    {
                        vitalsAlpha[i] = Mathf.MoveTowards(vitalsAlpha[i], 0f, dt * 1.6f);
                    }
                }

                bool hasItem = rig.Inventory != null && rig.Inventory.HasItem;
                Core.PickupType itemKind = hasItem ? rig.Inventory.Slot : Core.PickupType.None;
                int slotIdx = rig.Inventory != null ? rig.Inventory.SelectedIndex : -1;
                if (hasItem != lastObservedHasItem[i] || itemKind != lastObservedItem[i] || slotIdx != lastObservedSlot[i])
                {
                    lastObservedHasItem[i] = hasItem;
                    lastObservedItem[i] = itemKind;
                    lastObservedSlot[i] = slotIdx;
                    if (hasItem)
                    {
                        itemHintTimer[i] = 3.2f;
                    }
                }
                else if (itemHintTimer[i] > 0f)
                {
                    itemHintTimer[i] = Mathf.Max(0f, itemHintTimer[i] - dt);
                }
            }
        }

        private void Update()
        {
            UpdateHudRestraint();
            if (Game != null && Game.Run != null && Game.Run.CurrentFloor == 0 && Game.IsPlaying && !Game.IsPaused && Game.Players.Count > 0)
            {
                PlayerRig rig0 = Game.Players[0];
                PlayerController c0 = rig0 != null ? rig0.Controller : null;
                if (c0 != null)
                {
                    bool moved = c0.IsMoving;
                    bool sprinted = c0.IsSprinting;
                    bool crouched = c0.Posture == Core.Posture.Crouch || c0.IsSliding;
                    bool wallHugMoved = c0.WallHug != null && c0.WallHug.Moving;
                    bool peeking = rig0.Peek != null && rig0.Peek.IsPeeking;
                    bool itemUsedOrHeld = (rig0.Inventory != null && rig0.Inventory.HasItem) || Game.Stats.ItemsCollected > 0 || Game.Stats.ItemsUsed > 0;
                    PlayerLean leanComp = rig0.GetComponent<PlayerLean>();
                    bool leaned = leanComp != null && leanComp.IsLeaning;
                    Core.CalibrationTutorial.ReportResult res = Game.Tutorial.Report(moved, sprinted, crouched, wallHugMoved, peeking, itemUsedOrHeld, leaned);
                    if (res.JustUnlockedRoom1)
                    {
                        Game.OnTutorialRoom1Unlocked();
                        tutorialToast = "[OK] 氣密門已解鎖 — 前往門邊練習偷看與拾取裝備";
                        tutorialToastUntil = Time.unscaledTime + 4.5f;
                    }
                    else if (res.AnyNewCheck)
                    {
                        if (GrayboxAudio.Instance != null)
                        {
                            GrayboxAudio.Instance.PlayLockpickTick();
                        }
                        tutorialToast = "[OK] 項目通過：" + res.CompletedLabel;
                        tutorialToastUntil = Time.unscaledTime + 2.5f;
                    }
                }
            }

            if (Game == null || !Game.IsPaused)
            {
                controlsMenuOpen = false;
                listeningRebind = false;
                return;
            }

            GamepadMenuInput.MenuNav nav = GamepadMenuInput.Read();

            if (controlsMenuOpen)
            {
                if (listeningRebind)
                {
                    if (Input.GetKeyDown(KeyCode.Escape))
                    {
                        listeningRebind = false;
                        return;
                    }

                    if (InputDeviceTracker.TryReadAnyPressedButton(out Core.GamepadButtonId pressed))
                    {
                        int actionIdx = controlsIndex - 1;
                        if (actionIdx >= 0 && actionIdx < RebindActions.Length)
                        {
                            InputDeviceTracker.Profile.Set(RebindActions[actionIdx], pressed);
                            InputDeviceTracker.SaveProfile();
                        }
                        listeningRebind = false;
                    }
                    return;
                }

                int totalRows = 1 + RebindActions.Length + 2; // style + actions + reset + back
                if (Input.GetKeyDown(KeyCode.UpArrow) || nav.Up)
                {
                    controlsIndex = (controlsIndex + totalRows - 1) % totalRows;
                }
                else if (Input.GetKeyDown(KeyCode.DownArrow) || nav.Down)
                {
                    controlsIndex = (controlsIndex + 1) % totalRows;
                }
                else if (controlsIndex == 0 && (nav.Left || nav.Right || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow)))
                {
                    InputDeviceTracker.Profile.GlyphStyle = Core.GamepadBindingProfile.NextStyle(InputDeviceTracker.Profile.GlyphStyle);
                    InputDeviceTracker.SaveProfile();
                }
                else if (Input.GetKeyDown(KeyCode.Escape) || nav.Cancel)
                {
                    controlsMenuOpen = false;
                }
                else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || nav.Confirm)
                {
                    ActivateControlsRow(controlsIndex);
                }
                return;
            }

            const int pauseCount = 6;
            if (Input.GetKeyDown(KeyCode.UpArrow) || nav.Up)
            {
                pauseIndex = (pauseIndex + pauseCount - 1) % pauseCount;
            }
            else if (Input.GetKeyDown(KeyCode.DownArrow) || nav.Down)
            {
                pauseIndex = (pauseIndex + 1) % pauseCount;
            }
            else if (nav.Cancel)
            {
                Game.TogglePause();
            }
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || nav.Confirm)
            {
                ActivatePauseRow(pauseIndex);
            }
        }

        private void ActivatePauseRow(int i)
        {
            switch (i)
            {
                case 0: Game.TogglePause(); break;
                case 1: Game.ToggleReduceMotion(); break;
                case 2: Game.ToggleSimplifiedFx(); break;
                case 3:
                    controlsMenuOpen = true;
                    controlsIndex = 0;
                    listeningRebind = false;
                    break;
                case 4:
                    Game.TogglePause();
                    Game.ResetRound();
                    break;
                default: Game.QuitGame(); break;
            }
        }

        private void ActivateControlsRow(int idx)
        {
            if (idx == 0)
            {
                InputDeviceTracker.Profile.GlyphStyle = Core.GamepadBindingProfile.NextStyle(InputDeviceTracker.Profile.GlyphStyle);
                InputDeviceTracker.SaveProfile();
            }
            else if (idx <= RebindActions.Length)
            {
                listeningRebind = true;
            }
            else if (idx == RebindActions.Length + 1)
            {
                InputDeviceTracker.Profile.ResetDefaults();
                InputDeviceTracker.SaveProfile();
            }
            else
            {
                controlsMenuOpen = false;
            }
        }

        private void OnGUI()
        {
            if (Game == null || Game.Players.Count == 0 ||
                Game.Flow.Phase == Core.MatchPhase.ModeSelect || Game.Flow.Phase == Core.MatchPhase.MapPreview)
            {
                return;
            }

            EnsureStyles();

            if (Game.IsInIntermission)
            {
                if (StoryVideoOverlay.IsPlaying)
                {
                    StoryVideoOverlay.Draw();
                }
                else if (StoryArchive.IsOpen)
                {
                    StoryArchive.Draw();
                }
                else
                {
                    DrawIntermissionScreen();
                }

                return;
            }

            if (Game.IsLayoutScanOpen)
            {
                DrawLayoutScanOverlay();
                return;
            }

            if (Game.IsPaused)
            {
                DrawPauseOverlay();
                return;
            }

            int count = Game.Players.Count;
            if (count == 1 && Game.Flow.Phase == Core.MatchPhase.Over)
            {
                // The single-player result screen (MatchController) owns the whole display; no HUD underneath it.
                return;
            }

            for (int i = 0; i < count; i++)
            {
                Rect half = SplitScreen.PixelRect(i, count, Screen.width, Screen.height);
                DrawPlayer(Game.Players[i], half, count > 1);
                DrawDeviceChrome(Game.Players[i], half);
            }

            if (count > 1)
            {
                Color oldLine = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.95f);
                GUI.DrawTexture(new Rect(Screen.width * 0.5f - 2f, 0f, 4f, Screen.height), TacticalUI.WhiteTexture);
                GUI.color = oldLine;
            }

            if (!string.IsNullOrEmpty(Game.Message) && Game.Flow.Phase != Core.MatchPhase.Over
                && !(Game.IsPlaying && Game.Message.Contains("迷宮已就緒")))
            {
                Rect full = new Rect(0f, 0f, Screen.width, Screen.height);
                BeginPrompts(full, CornerRects(full));
                DrawPrompt(full, Game.Message, "", PromptKind.Info, -1f, true);
            }

            if (Game.Run != null && Game.Run.CurrentFloor == 0 && Game.IsPlaying && !Game.IsPaused)
            {
                DrawTutorialDirective(Game.Players[0]);
            }

            if (Time.unscaledTime < statusToastUntil && !string.IsNullOrEmpty(statusToast))
            {
                float s = Mathf.Clamp(Screen.height / 720f, 0.85f, 1.4f);
                float hdrH = Mathf.Round(24f * s);
                float tw = Mathf.Min(520f * s, Screen.width - 80f * s);
                float tx = Screen.width * 0.5f - tw * 0.5f;
                float ty = ChromeInset + 10f * s;
                Color prev = GUI.color;
                GUI.color = new Color(0.05f, 0.06f, 0.07f, 0.90f);
                GUI.DrawTexture(new Rect(tx, ty, tw, hdrH + 8f * s), TacticalUI.WhiteTexture);
                GUI.color = prev;
                TacticalUI.DrawDeviceFrame(new Rect(tx, ty, tw, hdrH + 8f * s));
                HudText(new Rect(tx + 8f * s, ty + 4f * s, tw - 16f * s, hdrH), statusToast, 2, new Color(0.84f, 0.88f, 0.90f, 1f), TextAnchor.MiddleCenter);
            }
        }

        private void DrawLayoutScanOverlay()
        {
            float w = Mathf.Min(760f, Screen.width - 32f);
            float h = 36f;
            Rect bar = new Rect((Screen.width - w) * 0.5f, 16f, w, h);
            Color prev = GUI.color;
            GUI.color = new Color(0.03f, 0.08f, 0.09f, 0.90f);
            GUI.DrawTexture(bar, TacticalUI.WhiteTexture);
            GUI.color = new Color(0.22f, 0.88f, 0.92f, 0.95f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width, 2f), TacticalUI.WhiteTexture);
            GUI.DrawTexture(new Rect(bar.x, bar.yMax - 2f, bar.width, 2f), TacticalUI.WhiteTexture);
            GUIStyle centered = new GUIStyle(headerStyle) { alignment = TextAnchor.MiddleCenter };
            GUI.Label(bar, "測站配置掃描 // SITE LAYOUT   [F / ESC] 關閉   [Q / E] 旋轉   [滾輪] 縮放", centered);
            GUI.color = prev;
        }

        private void DrawTutorialDirective(PlayerRig rig)
        {
            int s = TacticalUI.Scale;
            PlayerController ctrl = rig != null ? rig.Controller : null;
            bool pad = InputDeviceTracker.UsingGamepad || (ctrl != null && ctrl.InputSource is PadSlotInput);
            Core.CalibrationTutorial tut = Game.Tutorial;

            float lh = (TacticalUI.UnitSize(1) + 6) * s;
            float hdrH = (TacticalUI.UnitSize(2) + 6) * s;
            float x = ChromeInset + 10f * s;
            float y = Screen.height * 0.25f;
            float w = Mathf.Min(420f * s, Screen.width * 0.44f);

            string sprintKey = InputDeviceTracker.Prompt(Core.GameAction.Sprint, ctrl);
            string crouchKey = InputDeviceTracker.Prompt(Core.GameAction.Crouch, ctrl);
            string leanLeftKey = InputDeviceTracker.Prompt(Core.GameAction.LeanLeft, ctrl);
            string leanRightKey = InputDeviceTracker.Prompt(Core.GameAction.LeanRight, ctrl);
            string hugKey = InputDeviceTracker.Prompt(Core.GameAction.WallHug, ctrl);
            string peekKey = InputDeviceTracker.Prompt(Core.GameAction.PeekInteract, ctrl);
            string useKey = InputDeviceTracker.Prompt(Core.GameAction.UseItem, ctrl);
            string moveKey = pad ? "[左/右搖桿]" : "[WASD / 滑鼠]";

            string title;
            (bool done, string label)[] rows;
            if (!tut.Room1Unlocked)
            {
                title = "第 0 卷 · 安全校準房（門鎖定中）";
                rows = new[]
                {
                    (tut.Moved, "移動與視角  " + moveKey),
                    (tut.Sprinted, "衝刺        " + sprintKey),
                    (tut.Crouched, "蹲伏 / 滑鏟  " + crouchKey + "（衝刺中滑鏟）"),
                    (tut.Leaned, "左右探頭    " + leanLeftKey + " / " + leanRightKey + "（轉角傾身窺看）"),
                    (tut.WallHugged, "貼牆橫移    " + hugKey + "（靠牆切換並移動）")
                };
            }
            else
            {
                title = "第 0 卷 · 實戰校準（無地刺 · 低速疊加體）";
                string dir = "搜尋出口";
                if (ExitGate.Instance != null && rig != null)
                {
                    Vector3 toExit = ExitGate.Instance.transform.position - rig.transform.position;
                    toExit.y = 0f;
                    if (toExit.sqrMagnitude > 0.01f)
                    {
                        toExit.Normalize();
                        Vector3 fwd = rig.transform.forward;
                        Vector3 right = rig.transform.right;
                        fwd.y = 0f;
                        right.y = 0f;
                        dir = Core.CalibrationTutorial.RelativeDirection(Vector3.Dot(fwd.normalized, toExit), Vector3.Dot(right.normalized, toExit));
                    }
                }

                rows = new[]
                {
                    (tut.Peeked, "門縫偷看    靠門按住 " + peekKey),
                    (tut.UsedItem, "取用裝備    " + peekKey + " 拾取 / " + useKey + " 使用"),
                    (false, "前往撤離門  方向：" + dir)
                };
            }

            float h = hdrH + rows.Length * lh + 16f * s;
            Color old = GUI.color;
            GUI.color = new Color(0.01f, 0.06f, 0.045f, 0.88f);
            GUI.DrawTexture(new Rect(x, y, w, h), TacticalUI.WhiteTexture);
            GUI.color = old;
            TacticalUI.DrawDeviceFrame(new Rect(x, y, w, h));

            HudText(new Rect(x + 10f * s, y + 6f * s, w - 20f * s, hdrH), title, 2, TacticalUI.Notice);
            for (int i = 0; i < rows.Length; i++)
            {
                bool ok = rows[i].done;
                string mark = ok ? "[V] " : "[ ] ";
                Color c = ok ? TacticalUI.GreenAccent : TacticalUI.Phosphor;
                HudText(new Rect(x + 10f * s, y + 8f * s + hdrH + i * lh, w - 20f * s, lh), mark + rows[i].label, 1, c);
            }

            if (Time.unscaledTime < tutorialToastUntil && !string.IsNullOrEmpty(tutorialToast))
            {
                float tw = Mathf.Min(580f * s, Screen.width - 80f * s);
                float tx = Screen.width * 0.5f - tw * 0.5f;
                float ty = ChromeInset + 10f * s;
                GUI.color = new Color(0.02f, 0.14f, 0.08f, 0.94f);
                GUI.DrawTexture(new Rect(tx, ty, tw, hdrH + 8f * s), TacticalUI.WhiteTexture);
                GUI.color = old;
                TacticalUI.DrawDeviceFrame(new Rect(tx, ty, tw, hdrH + 8f * s));
                HudText(new Rect(tx + 8f * s, ty + 4f * s, tw - 16f * s, hdrH), tutorialToast, 2, TacticalUI.GreenAccent, TextAnchor.MiddleCenter);
            }
        }

        internal static string GetItemIcon(Core.PickupType type)
        {
            switch (type)
            {
                case Core.PickupType.MedicalInjector:
                    return "MED";
                case Core.PickupType.AdrenalineShot:
                    return "ADR";
                case Core.PickupType.DecoyBeacon:
                    return "BCN";
                case Core.PickupType.LockpickKit:
                    return "PIK";
                case Core.PickupType.DoorJammer:
                    return "JAM";
                case Core.PickupType.SmokeGrenade:
                    return "SMK";
                case Core.PickupType.TacticalFlashlight:
                    return "LGT";
                case Core.PickupType.BlueKeycard:
                    return "KEY";
                case Core.PickupType.RedKeycard:
                    return "KEY";
                case Core.PickupType.ManualCrank:
                    return "CRK";
                case Core.PickupType.FuseCell:
                    return "FSE";
                case Core.PickupType.Crowbar:
                    return "BAR";
                case Core.PickupType.BreachGel:
                    return "GEL";
                case Core.PickupType.LayoutScanner:
                    return "SCN";
                default:
                    return "BOX";
            }
        }

        internal static string GetShortItemSummary(Core.PickupType type)
        {
            string use = InputDeviceTracker.Prompt(Core.GameAction.UseItem);
            string interact = InputDeviceTracker.Prompt(Core.GameAction.PeekInteract);
            switch (type)
            {
                case Core.PickupType.MedicalInjector:
                    return use + " 使用 · 治癒 1 點生命與 50 體力";
                case Core.PickupType.AdrenalineShot:
                    return use + " 使用 · 8 秒衝刺加速 +25%";
                case Core.PickupType.DecoyBeacon:
                    return use + " 投擲 · 拋射金屬罐聲東擊西調虎離山";
                case Core.PickupType.LockpickKit:
                    return "[被動] 開鎖速度提升 2.5 倍且不消耗髮夾";
                case Core.PickupType.DoorJammer:
                    return use + " / 面門按 " + interact + " 安裝卡死門板 (抗魔王 3 次猛砸)";
                case Core.PickupType.SmokeGrenade:
                    return use + " 投擲 · 爆發 3.5m 濃霧遮蔽魔王視線 5s";
                case Core.PickupType.TacticalFlashlight:
                    return use + " 開關燈 · 長按 " + use + " 強光閃 (耗一格電)";
                case Core.PickupType.BlueKeycard:
                    return "[任務卡] 靠近氣壓防爆門自動解鎖刷卡槽";
                case Core.PickupType.RedKeycard:
                    return "[任務卡] 解鎖深層隔離艙最高權限門";
                case Core.PickupType.ManualCrank:
                    return "[任務工具] 插入格柵捲門齒輪箱手動升起";
                case Core.PickupType.FuseCell:
                    return "[任務耗材] 放入配電箱恢復電動門供電";
                case Core.PickupType.Crowbar:
                    return "[面裂牆按住 " + interact + "] 撬 3 下破牆，比踢快也安靜";
                case Core.PickupType.BreachGel:
                    return use + " 面裂牆貼上 · 3 秒後爆開，聲音很大";
                case Core.PickupType.LayoutScanner:
                    return use + " 掃描目前樓層配置（重組後需重新掃描）";
                default:
                    return "";
            }
        }

        internal static string GetShortPerkSummary(Core.CardDefinition card)
        {
            if (card == null) return "";
            switch (card.Id)
            {
                case "AdrenalineReserves": return "體力回速 +25%";
                case "SoftSoles": return "移動速度 +8%";
                case "NimbleFootwork": return "地刺安全 +1.5 秒";
                case "FirstAidPouch": return "每層自動清 1 傷勢";
                case "GreasedHinges": return "推門零噪音";
                case "EmergencyRations": return "靜止體力回速翻倍";
                case "AthleticGait": return "移動速度 +15%";
                case "SecondWind": return "體力回速 +40%";
                case "ExitRadar": return "地圖標註逃脫出口";
                case "SupplySensor": return "地圖標註全場物資";
                case "ThermalScanner": return "地圖捕捉魔王方位";
                case "HazardBlueprint": return "地圖標註地刺房間";
                default: return card.Description;
            }
        }

        private const float ChromeInset = 14f;

        /// <summary>
        /// Makes the HUD part of the machine: body frame, scanlines over the HUD, the REC / timecode / channel / signal
        /// line along the bottom edge (the top is taken by the floor banner), and the power-on self-test. Reads the same
        /// <see cref="CrtScreen"/> the image effect does, so the HUD never stays lit over a dark tube.
        /// </summary>
        private void DrawDeviceChrome(PlayerRig rig, Rect half)
        {
            if (!Core.CrtScreen.Enabled)
            {
                return;
            }

            Rect body = new Rect(half.x + ChromeInset, half.y + ChromeInset, half.width - ChromeInset * 2f, half.height - ChromeInset * 2f);
            TacticalUI.DrawDeviceFrame(body);
            // Note: CRT scanlines are rendered natively by RetroIndustrialPostProcess.shader with beam blooming;
            // drawing a second GUI scanline layer here caused moiré interference over 2K PBR textures.

            Core.CrtScreen tube = rig.Screen;
            if (tube != null && tube.Phase == Core.CrtPowerPhase.Off && !rig.IsActive)
            {
                float sc = TacticalUI.ScaleFor(half.height);
                GUI.Label(new Rect(half.x, half.center.y - 12f * sc, half.width, 24f * sc), "NO SIGNAL", chromeCenterStyle);
            }

            bool lit = tube == null || tube.Phase == Core.CrtPowerPhase.On || tube.Phase == Core.CrtPowerPhase.WarmUp;
            if (!lit)
            {
                return;
            }

            DrawSelfTest(rig, body);
        }

        /// <summary>SYS OK / CAM 0N / LINK, one line every 0.2 s from the start of the floor, then fading out.</summary>
        private void DrawSelfTest(PlayerRig rig, Rect body)
        {
            float elapsed = Game.Stats.Seconds;
            int lines = Core.CrtHudRules.PostLines(elapsed, false, ChromeTuning);
            if (lines == 0)
            {
                return;
            }

            string[] text = { "SYS OK", "CAM 0" + (rig.Id + 1), "LINK ======" };
            float sc = TacticalUI.ScaleFor(body.height);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Core.CrtHudRules.PostAlpha(elapsed, false, ChromeTuning));
            for (int i = 0; i < lines; i++)
            {
                GUI.Label(new Rect(body.center.x - 80f * sc, body.center.y - 24f * sc + i * 20f * sc, 160f * sc, 20f * sc), text[i], chromeStyle);
            }
            GUI.color = old;
        }

        private readonly System.Collections.Generic.Dictionary<int, GUIStyle> hudStyles = new System.Collections.Generic.Dictionary<int, GUIStyle>();

        /// <summary>One line of bitmap-font text in the terminal style; the colour comes from <see cref="GUI.contentColor"/> over a white style.</summary>
        private void HudText(Rect rect, string text, int units, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false)
        {
            int key = units * 16 + (int)anchor + (wrap ? 4096 : 0);
            GUIStyle style;
            if (!hudStyles.TryGetValue(key, out style) || style == null)
            {
                style = TacticalUI.MakeStyle(units, Color.white, anchor);
                style.wordWrap = wrap;
                hudStyles[key] = style;
            }
            style.font = TacticalUI.Font;
            style.fontSize = TacticalUI.UnitSize(units) * TacticalUI.Scale;
            Color old = GUI.contentColor;
            GUI.contentColor = color;
            GUI.Label(rect, text, style);
            GUI.contentColor = old;
        }

        private static bool IsTubeLit(PlayerRig rig)
        {
            Core.CrtScreen tube = rig.Screen;
            if (!Core.CrtScreen.Enabled || tube == null)
            {
                return rig.IsActive;
            }

            return rig.IsActive && (tube.Phase == Core.CrtPowerPhase.On || tube.Phase == Core.CrtPowerPhase.WarmUp);
        }

        /// <summary>REC and timecode, floor and channel, HP and stamina, the held item: the four corners of a camera OSD.</summary>
        private void DrawCorners(PlayerRig rig, Rect half, HudCorners c)
        {
            int u = HudUnits(half);
            float fp = TacticalUI.UnitSize(u) * TacticalUI.Scale;
            float lh = HudLineHeight(half);
            bool simplified = Core.CrtScreen.SimplifiedFx;
            PlayerHealth health = rig.Health;
            PlayerStamina stamina = rig.Stamina;

            bool dispOpen = rig.Readout != null && rig.Readout.Open > 0.01f;
            int idx = Mathf.Clamp(rig.Id, 0, 1);
            float stampAlpha = dispOpen ? 0.96f : 0.72f;
            Color oldGui = GUI.color;

            // Top left: restrained recording lamp and timecode; active chapter tape label appears only when holding Tab.
            GUI.color = new Color(oldGui.r, oldGui.g, oldGui.b, oldGui.a * stampAlpha);
            bool lampLit = Core.CrtHudRules.RecLit(Time.unscaledTime);
            HudText(new Rect(c.TopLeft.x, c.TopLeft.y, fp * 1.2f, lh), "●", u, lampLit ? TacticalUI.Danger : TacticalUI.PhosphorDim);
            HudText(new Rect(c.TopLeft.x + fp * 1.3f, c.TopLeft.y, c.TopLeft.width - fp * 1.3f, lh),
                "REC " + RecTimecode(), u, TacticalUI.Phosphor);
            if (dispOpen)
            {
                string tapeLabel = ChapterVisualPreset.Current.TapeLabel;
                if (!string.IsNullOrEmpty(tapeLabel))
                {
                    HudText(new Rect(c.TopLeft.x, c.TopLeft.y + lh, c.TopLeft.width, lh),
                        tapeLabel, 1, TacticalUI.TextMuted);
                }
            }

            // Top right: compact floor and channel stamp; device tag & signal bars appear only in Tab readout so the 3D world breathes.
            int floor = Game.Run != null ? Game.Run.CurrentFloor : 1;
            HudText(new Rect(c.TopRight.x, c.TopRight.y, c.TopRight.width, lh),
                "F" + floor.ToString("00") + " · CH-0" + (rig.Id + 1), u, TacticalUI.Phosphor, TextAnchor.MiddleRight);
            if (!simplified && dispOpen)
            {
                HudText(new Rect(c.TopRight.x, c.TopRight.y + lh, c.TopRight.width, lh), ModelTag, u, TacticalUI.TextMuted, TextAnchor.MiddleRight);
                TacticalUI.DrawSignalBars(
                    new Rect(c.TopRight.xMax - fp * 4.6f - fp * 2.4f, c.TopRight.y + lh + (lh - fp) * 0.5f, fp * 2.4f, fp),
                    Core.CrtHudRules.SignalBars, Core.CrtHudRules.SignalBars);
            }

            // Bottom left: vitals (auto-fade out during calm full-health exploration; snap back on sprint/damage/Tab).
            float vAlpha = vitalsAlpha[idx];
            if (vAlpha > 0.01f)
            {
                GUI.color = new Color(oldGui.r, oldGui.g, oldGui.b, oldGui.a * vAlpha);
                DrawVital(c.BottomLeft.x, c.BottomLeft.y, c.BottomLeft.width, lh, fp, u, "HP", health.Ratio, health.IsCritical,
                    health.CurrentHealth.ToString(), health.IsCritical ? TacticalUI.Danger : TacticalUI.Phosphor);
                float staRatio = (stamina != null && stamina.Pool != null) ? Mathf.Clamp01(stamina.Pool.Ratio) : 1f;
                DrawVital(c.BottomLeft.x, c.BottomLeft.y + lh, c.BottomLeft.width, lh, fp, u, "STA", staRatio, false,
                    Mathf.RoundToInt(staRatio * 100f).ToString(), TacticalUI.Phosphor);
                int injuries = stamina != null ? Core.InjuryRecords.Read(stamina.Modifiers).Count : 0;
                if (injuries > 0)
                {
                    HudText(new Rect(c.BottomLeft.x, c.BottomLeft.y + lh * 2f, c.BottomLeft.width, lh), "INJ ▲", u, TacticalUI.Notice);
                }
            }

            // Bottom right: held item keybind; verbose Chinese summary only appears for 3.2s after pickup/switch or when Tab is open.
            string useKey = InputDeviceTracker.Prompt(Core.GameAction.UseItem, rig.Controller);
            bool hasItem = rig.Inventory != null && rig.Inventory.HasItem;
            bool hasBackpack = rig.Inventory != null && rig.Inventory.HasBackpack;
            string itemText = hasItem
                ? useKey + " " + GetItemIcon(rig.Inventory.Slot) + " " + Core.TacticalItemInfo.GetName(rig.Inventory.Slot)
                : useKey + " --";

            float itemAlpha = hasItem ? (dispOpen || itemHintTimer[idx] > 0f ? 0.96f : 0.68f) : (dispOpen ? 0.65f : 0.28f);
            GUI.color = new Color(oldGui.r, oldGui.g, oldGui.b, oldGui.a * itemAlpha);
            float rowGap = Mathf.Max(2f, lh * 0.12f);
            float itemY = hasBackpack ? c.BottomRight.y : c.BottomRight.y + lh * 0.55f;
            HudText(new Rect(c.BottomRight.x, itemY, c.BottomRight.width, lh), itemText, u,
                hasItem ? TacticalUI.Notice : TacticalUI.PhosphorDim, TextAnchor.MiddleRight);
            float hintAlpha = dispOpen ? 0.90f : Mathf.Clamp01(itemHintTimer[idx] / 0.5f);
            if (hasItem && hintAlpha > 0.01f)
            {
                string summary = GetShortItemSummary(rig.Inventory.Slot);
                if (!string.IsNullOrEmpty(summary))
                {
                    GUI.color = new Color(oldGui.r, oldGui.g, oldGui.b, oldGui.a * hintAlpha);
                    float sumW = Mathf.Min(c.BottomRight.width * 1.15f, half.width * 0.48f);
                    float sumY = itemY + lh + rowGap;
                    HudText(new Rect(c.BottomRight.xMax - sumW, sumY, sumW, lh), summary, 1, TacticalUI.TextMuted, TextAnchor.MiddleRight);
                }
            }
            if (hasBackpack)
            {
                GUI.color = new Color(oldGui.r, oldGui.g, oldGui.b, oldGui.a * itemAlpha);
                float slotY = c.BottomRight.yMax - lh;
                HudText(new Rect(c.BottomRight.x, slotY, c.BottomRight.width, lh),
                    "SLOT " + (rig.Inventory.SelectedIndex + 1) + "/" + Core.PlayerInventory.SlotCount, u, TacticalUI.TextMuted, TextAnchor.MiddleRight);
            }
            GUI.color = oldGui;
        }

        private void DrawVital(float x, float y, float width, float lh, float fp, int u, string label, float ratio, bool critical, string number, Color numberColor)
        {
            float labW = fp * 2.4f;
            HudText(new Rect(x, y, labW, lh), label, u, TacticalUI.Phosphor);
            Rect bar = new Rect(x + labW, y, fp * 1.09f * VitalCells, lh);
            if (critical)
            {
                TacticalUI.DrawHealthBar(bar, ratio, true, VitalCells);
            }
            else
            {
                TacticalUI.DrawBar(bar, ratio, TacticalUI.Phosphor, VitalCells);
            }

            float numX = bar.xMax + fp * 0.4f;
            HudText(new Rect(numX, y, Mathf.Max(0f, x + width - numX), lh), number + (critical ? " 危急" : ""), u, numberColor);
        }

        private const int VitalCells = 8;

        /// <summary>The room timer speaks up only in its last seconds at the top edge so the center sightline stays unobstructed.</summary>
        private void DrawRoomCountdown(PlayerRig rig, HudCorners c)
        {
            PlayerPressure pressure = rig.Pressure;
            if (pressure == null || pressure.CurrentRoom == null || pressure.IsOverstay)
            {
                return;
            }

            float remaining = pressure.SafeSeconds - pressure.CurrentRoomTime;
            if (remaining >= 6f)
            {
                return;
            }

            float topY = c.TopLeft.y + 4f;
            float h = HudLineHeight(new Rect(0f, 0f, c.Center.width + 200f, 720f)) * 1.25f;
            HudText(new Rect(c.Center.x, topY, c.Center.width, h),
                "地刺 " + Mathf.Max(0f, remaining).ToString("0.0") + "s", 2, TacticalUI.Danger, TextAnchor.MiddleCenter);
        }

        /// <summary>One line of the held-Tab readout.</summary>
        internal struct DispLine
        {
            public string Text;
            public Color Color;
            public bool Header;
        }

        internal const int DispCardLimit = 6;

        /// <summary>The readout's four sections as plain lines; never longer than a fixed bound whatever the run holds.</summary>
        internal System.Collections.Generic.List<DispLine> BuildDispLines(PlayerRig rig)
        {
            var lines = new System.Collections.Generic.List<DispLine>();
            Color normal = TacticalUI.Phosphor;
            Color dim = TacticalUI.TextMuted;
            Color head = TacticalUI.PhosphorDim;
            Color warn = TacticalUI.Notice;

            PlayerStamina stamina = rig.Stamina;
            PlayerHealth health = rig.Health;

            lines.Add(new DispLine { Text = "BIOMETRIC", Color = head, Header = true });
            float pressureRatio = rig.Pressure != null && rig.Pressure.CurrentRoom != null && rig.Pressure.SafeSeconds > 0f
                ? Mathf.Clamp01(rig.Pressure.CurrentRoomTime / rig.Pressure.SafeSeconds) : 0f;
            float staRatio = (stamina != null && stamina.Pool != null) ? Mathf.Clamp01(stamina.Pool.Ratio) : 1f;
            Core.PulseLevel pulse = Core.TerminalText.Pulse(pressureRatio, staRatio, health != null && health.IsCritical);
            Color pulseColor = pulse == Core.PulseLevel.Racing ? TacticalUI.Danger : (pulse == Core.PulseLevel.Raised ? warn : normal);
            lines.Add(new DispLine { Text = "HR  " + Core.TerminalText.PulseLabel(pulse), Color = pulseColor });

            int injuries = stamina != null ? Core.InjuryRecords.Read(stamina.Modifiers).Count : 0;
            if (injuries == 0)
            {
                lines.Add(new DispLine { Text = "傷勢  無", Color = dim });
            }
            else
            {
                foreach (Core.InjuryLine line in Core.InjuryMap.Describe(injuries))
                {
                    lines.Add(new DispLine { Text = Core.InjuryMap.PartName(line.Part) + " 受損 ×" + line.Count, Color = warn });
                }
                lines.Add(new DispLine { Text = "速度與體力回復下降", Color = dim });
            }

            bool hasLight = false;
            if (rig.Inventory != null)
            {
                for (int s = 0; s < rig.Inventory.Slots.Length; s++)
                {
                    if (rig.Inventory.Slots[s] == Core.PickupType.TacticalFlashlight) hasLight = true;
                }
            }
            if (hasLight && rig.Flashlight != null)
            {
                lines.Add(new DispLine { Text = "POWER", Color = head, Header = true });
                lines.Add(new DispLine { Text = "LIGHT " + Core.TerminalText.Bar(rig.Flashlight.BatteryCharges / 3f, 3, TacticalUI.FilledCell, TacticalUI.EmptyCell), Color = normal });
            }

            lines.Add(new DispLine { Text = "MODULES", Color = head, Header = true });
            int moduleCount = 0;
            if (stamina != null && stamina.Modifiers.CountWith(Core.StatId.MoveSpeed, "Adrenaline") > 0)
            {
                lines.Add(new DispLine { Text = "◆ 腎上腺素爆發", Color = warn });
                moduleCount++;
            }
            var cards = Game.Run != null ? Game.Run.ActiveCards : null;
            int total = cards != null ? cards.Count : 0;
            int first = Mathf.Max(0, total - DispCardLimit);
            for (int i = first; i < total; i++)
            {
                lines.Add(new DispLine { Text = "◆ " + cards[i].Name + " " + GetShortPerkSummary(cards[i]), Color = normal });
                moduleCount++;
            }
            if (first > 0)
            {
                lines.Add(new DispLine { Text = "+" + first, Color = dim });
            }
            if (moduleCount == 0)
            {
                lines.Add(new DispLine { Text = "--", Color = dim });
            }

            lines.Add(new DispLine { Text = "BELT", Color = head, Header = true });
            if (rig.Inventory != null)
            {
                for (int s = 0; s < Core.PlayerInventory.SlotCount; s++)
                {
                    bool unlocked = s < rig.Inventory.UnlockedSlots;
                    Core.PickupType item = s < rig.Inventory.Slots.Length ? rig.Inventory.Slots[s] : Core.PickupType.None;
                    bool selected = rig.Inventory.SelectedIndex == s;
                    string body = !unlocked ? "--" : (item == Core.PickupType.None ? "空" : GetItemIcon(item) + " " + Core.TacticalItemInfo.GetName(item));
                    lines.Add(new DispLine
                    {
                        Text = (selected && unlocked ? "> " : "  ") + "[" + (s + 1) + "] " + body,
                        Color = !unlocked ? dim : (item == Core.PickupType.None ? dim : warn)
                    });
                }

                string keys = KeyPouchText(rig);
                if (keys.Length > 0)
                {
                    lines.Add(new DispLine { Text = "KEY " + keys, Color = warn });
                }
            }
            return lines;
        }

        private static string KeyPouchText(PlayerRig rig)
        {
            var sb = new System.Text.StringBuilder();
            if (rig.HairpinCount > 0) sb.Append("髮夾×").Append(rig.HairpinCount).Append(' ');
            if (rig.HasLockpickKit) sb.Append("開鎖組 ");
            if (rig.Inventory != null)
            {
                if (rig.Inventory.HasKeyItem(Core.PickupType.BlueKeycard)) sb.Append("藍卡 ");
                if (rig.Inventory.HasKeyItem(Core.PickupType.RedKeycard)) sb.Append("紅卡 ");
                if (rig.Inventory.HasKeyItem(Core.PickupType.ManualCrank)) sb.Append("曲柄 ");
                if (rig.Inventory.HasKeyItem(Core.PickupType.FuseCell)) sb.Append("保險絲 ");
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>Held Tab: a line grows into a translucent panel on the left with the body, power, modules and belt readouts.</summary>
        private void DrawDispPanel(PlayerRig rig, Rect half, HudCorners c)
        {
            if (rig.Readout == null || rig.Readout.Open <= 0f || c.DispPanel.height < 8f)
            {
                return;
            }

            var lines = BuildDispLines(rig);
            int s = TacticalUI.ScaleFor(half.height);
            float pad = 6f * s;

            // Two font units when the lines fit in the free height, else one.
            int units = HudUnits(half);
            float lineH = (TacticalUI.UnitSize(units) + 4) * s;
            if (lines.Count * lineH + pad * 2f > c.DispPanel.height)
            {
                units = 1;
                lineH = (TacticalUI.UnitSize(1) + 4) * s;
            }

            float fitted = Mathf.Min(c.DispPanel.height, lines.Count * lineH + pad * 2f);
            Rect full = new Rect(c.DispPanel.x, c.DispPanel.y, c.DispPanel.width, fitted);
            float open = rig.Readout.Open;
            float animH = Mathf.Max(2f, full.height * open);
            Rect anim = new Rect(full.x, full.center.y - animH * 0.5f, full.width, animH);

            TacticalUI.DrawGlassPanel(anim, TacticalUI.BgDark, TacticalUI.PhosphorDim);
            if (open < 1f)
            {
                // The opening line: a bright core while the panel is still growing.
                Color old = GUI.color;
                GUI.color = TacticalUI.Phosphor;
                GUI.DrawTexture(new Rect(anim.x, full.center.y - 1f, anim.width, 2f), TacticalUI.WhiteTexture);
                GUI.color = old;
            }

            GUI.BeginGroup(anim);
            float top = pad - (full.y - anim.y);
            for (int i = 0; i < lines.Count; i++)
            {
                Rect row = new Rect(pad, top + i * lineH, full.width - pad * 2f, lineH);
                HudText(row, lines[i].Text, units, lines[i].Color);
            }
            GUI.EndGroup();
        }

        private enum PromptKind { Info, Notice, Danger }

        private float promptBottom;
        private float promptTop;

        /// <summary>Rough width of a line in the bitmap font: wide characters are one em, ASCII about 0.6.</summary>
        private static float TextWidth(string text, float pixelSize)
        {
            float em = 0f;
            foreach (char ch in text)
            {
                em += ch < 128 ? 0.6f : 1f;
            }

            return em * pixelSize * 1.05f;
        }

        /// <summary>Starts the prompt stacks of one player's half: upward from above the bottom corners, downward from below the top ones.</summary>
        private void BeginPrompts(Rect half, HudCorners c)
        {
            float sc = TacticalUI.ScaleFor(half.height);
            promptBottom = Mathf.Min(c.BottomLeft.y, c.BottomRight.y) - 10f * sc;
            promptTop = c.TopLeft.yMax + 8f * sc;
        }

        /// <summary>
        /// Compact terminal prompt sized tightly to its text (verbose secondary descriptions are suppressed unless a progress bar is active)
        /// so gameplay stays immersive instead of reading like a manual.
        /// </summary>
        private void DrawPrompt(Rect half, string title, string desc, PromptKind kind, float progress = -1f, bool top = false)
        {
            int sc = TacticalUI.ScaleFor(half.height);
            Color accent = kind == PromptKind.Danger ? TacticalUI.Danger : kind == PromptKind.Notice ? TacticalUI.Notice : TacticalUI.Phosphor;
            float maxW = Mathf.Min(460f * sc, half.width - 2f * (ChromeInset + 10f) * sc);
            float innerMax = Mathf.Max(40f, maxW - 20f * sc);

            int tu = TextWidth(title, TacticalUI.UnitSize(2) * sc) <= innerMax ? 2 : 1;
            float tPx = TacticalUI.UnitSize(tu) * sc;
            float tW = TextWidth(title, tPx);
            float tH = (TacticalUI.UnitSize(tu) + 4) * sc;
            int tLines = Mathf.Max(1, Mathf.CeilToInt(tW / innerMax));

            // Suppress verbose subtitle copy during normal exploration; only keep short status when progress bar is active.
            bool showDesc = progress >= 0f && !string.IsNullOrEmpty(desc);
            int du = 1;
            float dPx = TacticalUI.UnitSize(du) * sc;
            float dH = (TacticalUI.UnitSize(du) + 4) * sc;
            int dLines = showDesc ? Mathf.Max(1, Mathf.CeilToInt(TextWidth(desc, dPx) / innerMax)) : 0;

            float w = progress >= 0f ? maxW : Mathf.Clamp(tW + 24f * sc, 120f * sc, maxW);
            float inner = Mathf.Max(40f, w - 16f * sc);
            float h = 8f * sc + tLines * tH + dLines * dH + (progress >= 0f ? 14f * sc : 0f);
            float y = top ? promptTop : promptBottom - h;
            Rect r = new Rect(half.center.x - w * 0.5f, y, w, h);
            if (top) promptTop += h + 6f * sc; else promptBottom -= h + 6f * sc;

            TacticalUI.DrawGlassPanel(r, new Color(TacticalUI.BgDark.r, TacticalUI.BgDark.g, TacticalUI.BgDark.b, 0.78f), accent);
            HudText(new Rect(r.x + 8f * sc, r.y + 4f * sc, inner, tLines * tH), title, tu, accent, TextAnchor.UpperCenter, true);
            if (dLines > 0)
            {
                HudText(new Rect(r.x + 8f * sc, r.y + 4f * sc + tLines * tH, inner, dLines * dH), desc, du, TacticalUI.Phosphor, TextAnchor.UpperCenter, true);
            }

            if (progress >= 0f)
            {
                int cells = Mathf.Clamp(Mathf.FloorToInt(inner / (dPx * 1.09f)), 4, 48);
                TacticalUI.DrawBar(new Rect(r.x + 8f * sc, r.yMax - 16f * sc, inner, 12f * sc), progress, accent, cells);
            }
        }

        private void DrawPlayer(PlayerRig rig, Rect half, bool labelled)
        {
            PlayerHealth health = rig.Health;
            PlayerPressure pressure = rig.Pressure;
            PlayerStamina stamina = rig.Stamina;

            HudCorners corners = CornerRects(half);
            bool hasBackpack = rig.Inventory != null && rig.Inventory.HasBackpack;

            // Cinematic radial dark crimson vignette + pulsing heartbeat border (preserves central 45% visibility so the Oni stays terrifyingly visible).
            DrawDamageAndGrabVignette(rig, half);

            BeginPrompts(half, corners);
            DrawGrabCues(rig, half);

            if (IsTubeLit(rig))
            {
                DrawCorners(rig, half, corners);
                DrawRoomCountdown(rig, corners);
                DrawDispPanel(rig, half, corners);
            }

            // Item toasts, exit-gate banners and the "what can I do here" prompts. All of them go through DrawPrompt,
            // which stacks panels upward from the bottom corners (or down from the top), so two never share a place.
            bool grabbed = rig.Grab != null && rig.Grab.IsBusy;

            if (Time.time - rig.LastAcquiredTime < 3.5f && rig.LastAcquiredItem != Core.PickupType.None)
            {
                float elapsed = Time.time - rig.LastAcquiredTime;
                float alpha = elapsed < 2.7f ? 1f : Mathf.Clamp01((3.5f - elapsed) / 0.8f);
                Color oldGuiColor = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                string tIcon = GetItemIcon(rig.LastAcquiredItem);
                string tName = Core.TacticalItemInfo.GetName(rig.LastAcquiredItem);
                string tUse = InputDeviceTracker.Prompt(Core.GameAction.UseItem, rig.Controller);
                string tInt = InputDeviceTracker.Prompt(Core.GameAction.PeekInteract, rig.Controller);
                string tDesc = Core.TacticalItemInfo.GetDescription(rig.LastAcquiredItem, tUse, tInt);
                DrawPrompt(half, "拾獲道具 " + tIcon + " " + tName, tDesc, PromptKind.Info);
                GUI.color = oldGuiColor;
            }
            else if (Time.time - rig.LastAcquiredTime < 3.2f && rig.HairpinCount > 0)
            {
                float elapsed = Time.time - rig.LastAcquiredTime;
                float alpha = elapsed < 2.5f ? 1f : Mathf.Clamp01((3.2f - elapsed) / 0.7f);
                Color oldGuiColor = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                DrawPrompt(half, "拾獲開鎖物資 開鎖髮夾 +1", "可用於解鎖逃生防爆大門 (目前持有: x" + rig.HairpinCount + ")", PromptKind.Notice);
                GUI.color = oldGuiColor;
            }

            // Exit gate holdout banner and lockpicking prompts
            if (ExitGate.Instance != null)
            {
                var gate = ExitGate.Instance;
                var state = gate.State;

                if (state.Stage == Core.ExtractionStage.Opening)
                {
                    DrawPrompt(half, "逃生警報已觸發！魔王正在逼近！", "防爆閘門液壓開啟中：" + state.RemainingGateSeconds.ToString("0.0") + "s  [就地掩護！]", PromptKind.Danger, -1f, true);
                }
                else if (state.Stage == Core.ExtractionStage.Escaping)
                {
                    DrawPrompt(half, "閘門已開啟 — 立即撤離！", "穿過閘門進入撤離光圈", PromptKind.Info, -1f, true);
                }

                if (!grabbed && gate.IsPlayerInRange(rig))
                {
                    if (state.Stage == Core.ExtractionStage.Lockpicking)
                    {
                        int pct = Mathf.RoundToInt(state.PickProgress * 100f);
                        string pickTitle = rig.HasLockpickKit ? ("專業工具包開鎖中... " + pct + "%") : ("撥動鎖芯開鎖中... " + pct + "%");
                        DrawPrompt(half, pickTitle, "", PromptKind.Notice, state.PickProgress);
                    }
                    else if (state.Stage == Core.ExtractionStage.Locked)
                    {
                        if (rig.HasLockpickKit || rig.HairpinCount > 0)
                        {
                            string interactKey = InputDeviceTracker.Prompt(Core.GameAction.PeekInteract, rig.Controller);
                            string toolText = rig.HasLockpickKit
                                ? ("【長按 " + interactKey + "】使用專業工具包開鎖 (極速 1.5s)")
                                : ("【長按 " + interactKey + "】使用開鎖髮夾開鎖 (持有髮夾: x" + rig.HairpinCount + ")");
                            DrawPrompt(half, "逃生閘門已加鎖鎖死", toolText, PromptKind.Info);
                        }
                        else
                        {
                            DrawPrompt(half, "逃生閘門已鎖死！", "需要在迷宮房間中搜尋【開鎖髮夾】或【開鎖工具包】！", PromptKind.Danger);
                        }
                    }
                }
            }

            // Barricade prompt when holding the door jammer and facing a door
            if (!grabbed && rig.Inventory != null && rig.Inventory.Slot == Core.PickupType.DoorJammer && rig.Peek != null)
            {
                Door targetDoor = rig.Peek.FindDoor();
                if (targetDoor != null && targetDoor.IsClosed && !targetDoor.IsBarricaded)
                {
                    DrawPrompt(half, "【按 " + InputDeviceTracker.Prompt(Core.GameAction.UseItem, rig.Controller) + "】安裝戰術阻門器", "卡死門板 · 抗 3 次猛撞", PromptKind.Notice);
                }
            }

            // Pickup / swap prompt when standing on an item
            if (!grabbed && rig.NearbyPickup != null && rig.Inventory != null)
            {
                string nIcon = GetItemIcon(rig.NearbyPickup.Type);
                string nName = Core.TacticalItemInfo.GetName(rig.NearbyPickup.Type);

                string interactKey = InputDeviceTracker.Prompt(Core.GameAction.PeekInteract, rig.Controller);
                string promptMsg;
                if (Core.TacticalItemInfo.IsKeyItem(rig.NearbyPickup.Type))
                {
                    promptMsg = "按 " + interactKey + " 拾取任務關鍵物品 " + nIcon + " " + nName + " (直接入袋)";
                }
                else if (!hasBackpack)
                {
                    if (rig.Inventory.Slot == Core.PickupType.None)
                        promptMsg = "按 " + interactKey + " 拾取手持 " + nIcon + " " + nName;
                    else
                        promptMsg = "按 " + interactKey + " 置換手持道具為 " + nIcon + " " + nName;
                }
                else if (rig.Inventory.Slots[rig.Inventory.SelectedIndex] == Core.PickupType.None)
                {
                    promptMsg = "按 " + interactKey + " 拾取 " + nIcon + " " + nName + " (裝備至第 " + (rig.Inventory.SelectedIndex + 1) + " 欄)";
                }
                else
                {
                    bool hasEmpty = false;
                    for (int slot = 0; slot < rig.Inventory.UnlockedSlots; slot++)
                    {
                        if (rig.Inventory.Slots[slot] == Core.PickupType.None) { hasEmpty = true; break; }
                    }
                    promptMsg = hasEmpty
                        ? "按 " + interactKey + " 拾取 " + nIcon + " " + nName + " (收納至背包空位)"
                        : "背包已滿 · 按 " + interactKey + " 置換第 " + (rig.Inventory.SelectedIndex + 1) + " 欄為 " + nIcon + " " + nName;
                }
                DrawPrompt(half, promptMsg, GetShortItemSummary(rig.NearbyPickup.Type), PromptKind.Notice);
            }

            // Prompt near a turnstile gate
            Door nearTurnstile = null;
            float nearTurnstileDist = 2.4f;
            if (!grabbed && Game != null && Game.Map != null && Game.Map.Doors != null)
            {
                for (int d = 0; d < Game.Map.Doors.Count; d++)
                {
                    Door door = Game.Map.Doors[d];
                    if (door != null && door.Kind == DoorKind.TurnstileGate)
                    {
                        float dist = Vector3.Distance(rig.transform.position, door.Midpoint);
                        if (dist < nearTurnstileDist)
                        {
                            nearTurnstileDist = dist;
                            nearTurnstile = door;
                        }
                    }
                }
            }

            if (nearTurnstile != null)
            {
                Vector3 toTurnstile = rig.transform.position - nearTurnstile.Midpoint;
                float dotNormal = Vector3.Dot(toTurnstile, nearTurnstile.Normal);
                if (dotNormal < 0.15f)
                {
                    DrawPrompt(half, "【單向旋轉安全閥門】向前推動進入", "機械棘輪單向鎖定 (不可逆)", PromptKind.Info);
                }
                else
                {
                    DrawPrompt(half, "【安全閥門反向鎖死】", "棘輪機構單向咬死 · 無法逆向返回！", PromptKind.Danger);
                }
            }

            // Prompt near a roll-up grate
            Door nearGrate = null;
            float nearGrateDist = 2.5f;
            if (!grabbed && Game != null && Game.Map != null && Game.Map.Doors != null)
            {
                for (int d = 0; d < Game.Map.Doors.Count; d++)
                {
                    Door door = Game.Map.Doors[d];
                    if (door != null && door.Kind == DoorKind.RollupGrate && !door.IsGrateLifted)
                    {
                        float dist = Vector3.Distance(rig.transform.position, door.Midpoint);
                        if (dist < nearGrateDist)
                        {
                            nearGrateDist = dist;
                            nearGrate = door;
                        }
                    }
                }
            }

            if (nearGrate != null)
            {
                bool hasCrank = rig.Inventory != null && rig.Inventory.HasKeyItem(Core.PickupType.ManualCrank);
                if (hasCrank)
                {
                    if (nearGrate.GrateLiftProgress > 0f && nearGrate.GrateLiftProgress < 1f)
                    {
                        int pct = Mathf.RoundToInt(nearGrate.GrateLiftProgress * 100f);
                        DrawPrompt(half, "齒輪曲柄轉動升起中... " + pct + "%", "", PromptKind.Notice, nearGrate.GrateLiftProgress);
                    }
                    else
                    {
                        DrawPrompt(half, "【長按 E】插入手動曲柄升起捲門", "或【蹲下 C】/ 衝刺按跳【滑行鑽過門底】逃生！", PromptKind.Info);
                    }
                }
                else
                {
                    DrawPrompt(half, "【重型格柵捲門】需搜尋【手動曲柄】升起", "或【蹲下 C】/ 衝刺按跳【滑行鑽過門底 1.2m 縫隙】脫逃！", PromptKind.Notice);
                }
            }

            // Prompt near a bulkhead door
            Door nearBulkhead = null;
            float nearBulkheadDist = 2.5f;
            if (!grabbed && Game != null && Game.Map != null && Game.Map.Doors != null)
            {
                for (int d = 0; d < Game.Map.Doors.Count; d++)
                {
                    Door door = Game.Map.Doors[d];
                    if (door != null && door.Kind == DoorKind.BulkheadDoor)
                    {
                        float dist = Vector3.Distance(rig.transform.position, door.Midpoint);
                        if (dist < nearBulkheadDist)
                        {
                            nearBulkheadDist = dist;
                            nearBulkhead = door;
                        }
                    }
                }
            }

            if (nearBulkhead != null)
            {
                if (nearBulkhead.RequiresFuse && !nearBulkhead.HasPower)
                {
                    string interactKey = InputDeviceTracker.Prompt(Core.GameAction.PeekInteract, rig.Controller);
                    bool hasFuse = rig.Inventory != null && rig.Inventory.HasKeyItem(Core.PickupType.FuseCell);
                    if (hasFuse)
                    {
                        DrawPrompt(half, "【配電箱保險絲燒毀】按 " + interactKey + " 裝填【高壓保險絲】", "修復電路以啟動雙開氣動防爆門系統", PromptKind.Notice);
                    }
                    else
                    {
                        DrawPrompt(half, "【防爆門斷電鎖死】配電箱保險絲燒斷", "請搜尋迷宮房間尋找【高壓保險絲】更換供電", PromptKind.Danger);
                    }
                }
                else
                {
                    string interactKey = InputDeviceTracker.Prompt(Core.GameAction.PeekInteract, rig.Controller);
                    bool hasCard = rig.Inventory != null && rig.Inventory.HasKeyItem(nearBulkhead.RequiredKeycard);
                    string cardName = Core.TacticalItemInfo.GetName(nearBulkhead.RequiredKeycard);
                    if (nearBulkhead.IsBulkheadOpen)
                    {
                        DrawPrompt(half, "【氣壓雙開防爆門 · 通行中】按 " + interactKey + " 氣密閉鎖", "可關閉防爆門隔絕魔王追擊", PromptKind.Info);
                    }
                    else if (hasCard)
                    {
                        DrawPrompt(half, "【氣壓防爆門】按 " + interactKey + " 感應【" + cardName + "】開啟", "RFID 授權通過 · 氣動活塞雙向卸壓滑動", PromptKind.Info);
                    }
                    else
                    {
                        DrawPrompt(half, "【需要 " + cardName + "】安全許可不足", "RFID 終端拒絕通行 · 請在迷宮搜尋門禁卡", PromptKind.Danger);
                    }
                }
            }
            else if (rig.Controller != null && rig.Controller.Ladder != null && rig.Controller.Ladder.IsOnLadder)
            {
                DrawPrompt(half, "[W/S] 攀爬 · [Ctrl] 靜音 · [Space] 跳下", "", PromptKind.Info);
            }
            else if (rig.Controller != null && rig.Controller.VentCrawl != null && rig.Controller.VentCrawl.IsCrawling)
            {
                PlayerVentCrawl vc = rig.Controller.VentCrawl;
                if (vc.IsAtGrate && vc.CurrentVent != null && !vc.CurrentVent.IsGrateOpen)
                {
                    if (vc.IsQuietOpeningGrate)
                    {
                        DrawPrompt(half, "正在靜音鬆開柵欄扣鎖…", "", PromptKind.Info);
                    }
                    else
                    {
                        DrawPrompt(half, "[E] 靜音開柵欄 · [Space] 踹開掉落", "", PromptKind.Info);
                    }
                }
                else if (vc.IsAtGrate)
                {
                    DrawPrompt(half, "[E / Space] 從通風口掉落", "", PromptKind.Info);
                }
                else
                {
                    DrawPrompt(half, "[W/S] 爬行 · [Shift] 急爬 · [Ctrl] 靜音", "", PromptKind.Info);
                }
            }
            else if (rig.Controller != null && rig.Controller.Ladder != null && rig.Controller.Ladder.FindNearest(1.35f) != null)
            {
                DrawPrompt(half, "[E] 攀爬梯子", "", PromptKind.Info);
            }
            else if (rig.Controller != null && VentDuctVolume.FindNearestTo(rig.Controller.PhysicalPosition, 1.65f) != null)
            {
                DrawPrompt(half, "[E] 鑽入通風管", "", PromptKind.Info);
            }

            if (!rig.IsActive)
            {
                string state = rig.Status == Core.PlayerStatus.Escaped ? "撤離成功" : "OUT 倒地失聯";
                string hint = "按 " + InputDeviceTracker.Prompt(Core.GameAction.MapStatus, rig.Controller) + " 查看地圖 / 隊友視角";
                DrawPrompt(half, state, hint, rig.Status == Core.PlayerStatus.Escaped ? PromptKind.Info : PromptKind.Danger);
                return;
            }

            if (rig.Observing)
            {
                // Development tool: one line, no crosshair, nothing about the player's own room or spikes.
                OniObserver watcher = rig.Observer;
                DrawPrompt(half, watcher.Label, "[" + OniObserver.KeyName + "] 下一隻 / 回到自己　滑鼠 轉向　滾輪 縮放", PromptKind.Notice);
                return;
            }

            if (pressure.IsOverstay)
            {
                if (pressure.IsStandingOnSpikeFloor)
                {
                    DrawPrompt(half, "停留過久 · 地刺啟動", "", PromptKind.Danger);
                }
                else
                {
                    DrawPrompt(half, "避難於高處 · 地刺傷害無效", "", PromptKind.Info);
                }
            }

            if (!Game.IsPaused)
            {
                Color oldCrosshair = GUI.color;
                GUI.color = new Color(0f, 0.9f, 1f, 0.85f);
                GUI.DrawTexture(new Rect(half.center.x - 2f, half.center.y - 2f, 4f, 4f), TacticalUI.WhiteTexture);
                GUI.color = oldCrosshair;
            }
        }

        private static Texture2D crimsonVignetteTex;
        private static bool tracedFirstPlayingHud;

        /// <summary>
        /// Lazily generates a 256x256 radial dark crimson blood-vein vignette texture whose central 45% radius
        /// is strictly transparent (alpha = 0) so the player always keeps clear sight of the Oni during grabs/damage.
        /// </summary>
        private static Texture2D GetCrimsonVignetteTexture()
        {
            if (crimsonVignetteTex != null)
            {
                return crimsonVignetteTex;
            }

            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "HUD_RadialCrimsonVignette",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) / size - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size - 0.5f) * 2f;
                    // Smooth corner-only falloff (r in [0 .. 1.414]): zero hard oval ring or cutout!
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float t = Mathf.Clamp01((r - 0.58f) / 0.84f);
                    float alpha = Mathf.Pow(t, 2.5f) * 0.65f;

                    // Subtle dark-crimson tint fading smoothly to zero toward the center
                    byte cr = (byte)Mathf.RoundToInt(Mathf.Lerp(95f, 48f, t));
                    byte cg = 6;
                    byte cb = 8;
                    byte ca = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(cr, cg, cb, ca);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            crimsonVignetteTex = tex;
            return crimsonVignetteTex;
        }

        /// <summary>
        /// Draws a cinematic peripheral dark-crimson radial vignette with subtle lub-dub heartbeat border pulse
        /// on damage, Oni grab struggle, or critical health — preserving central 45% visibility.
        /// </summary>
        private void DrawDamageAndGrabVignette(PlayerRig rig, Rect half)
        {
            PlayerHealth health = rig.Health;
            PlayerGrab grab = rig.Grab;

            float damageAge = health != null ? Time.time - health.LastDamageTime : 99f;
            float damageStrength = damageAge >= 0f && damageAge < 0.45f
                ? Mathf.Pow(1f - damageAge / 0.45f, 1.5f) * 0.85f
                : 0f;

            bool grabbed = grab != null && grab.IsBusy;
            bool tooTired = grabbed && grab.TooTired;
            bool critical = health != null && health.IsCritical;

            if (damageStrength <= 0.001f && !grabbed && !critical)
            {
                return;
            }

            // Double-beat lub-dub heartbeat curve.
            float t = Time.unscaledTime;
            float beat1 = Mathf.Pow(Mathf.Sin(t * 7.2f) * 0.5f + 0.5f, 4f);
            float beat2 = Mathf.Pow(Mathf.Sin(t * 7.2f - 0.85f) * 0.5f + 0.5f, 6f) * 0.55f;
            float heartbeat = Mathf.Clamp01(beat1 + beat2);
            if (Core.CrtScreen.SimplifiedFx)
            {
                heartbeat *= 0.35f;
            }

            float grabStrength = grabbed
                ? (tooTired ? 0.55f + heartbeat * 0.15f : 0.40f + heartbeat * 0.14f)
                : 0f;
            float criticalStrength = critical ? (0.22f + heartbeat * 0.16f) : 0f;
            float vignetteAlpha = Mathf.Clamp(Mathf.Max(damageStrength * 0.65f, Mathf.Max(grabStrength, criticalStrength)), 0f, 0.68f);

            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, vignetteAlpha);
            GUI.DrawTexture(half, GetCrimsonVignetteTexture(), ScaleMode.StretchToFill, alphaBlend: true);

            // Subtle pulsing dark-crimson heartbeat border frame during grabs, impacts, or critical HP.
            float borderAlpha = Mathf.Clamp01((grabbed ? 0.28f + heartbeat * 0.38f : 0f) + damageStrength * 0.45f + (critical ? heartbeat * 0.24f : 0f));
            if (borderAlpha > 0.02f)
            {
                float thickness = Mathf.Round(Mathf.Lerp(2f, 4f, heartbeat) * TacticalUI.ScaleFor(half.height));
                GUI.color = new Color(0.55f, 0.025f, 0.035f, borderAlpha);
                GUI.DrawTexture(new Rect(half.x, half.y, half.width, thickness), TacticalUI.WhiteTexture);
                GUI.DrawTexture(new Rect(half.x, half.yMax - thickness, half.width, thickness), TacticalUI.WhiteTexture);
                GUI.DrawTexture(new Rect(half.x, half.y + thickness, thickness, Mathf.Max(0f, half.height - thickness * 2f)), TacticalUI.WhiteTexture);
                GUI.DrawTexture(new Rect(half.xMax - thickness, half.y + thickness, thickness, Mathf.Max(0f, half.height - thickness * 2f)), TacticalUI.WhiteTexture);
            }

            GUI.color = old;
        }

        /// <summary>
        /// A grab shows the 1/4 stamina threshold (spec 5.3) and, on the first grab of a run, how to get out. Nothing here is a
        /// button prompt: timing is carried by sound, direction by the camera.
        /// </summary>
        private void DrawGrabCues(PlayerRig rig, Rect half)
        {
            PlayerGrab grab = rig.Grab;
            if (grab == null)
            {
                return;
            }

            if (grab.IsBusy && grab.TooTired)
            {
                DrawPrompt(half, "太累了 · 倒下就爬不起來", "", PromptKind.Danger);
            }

            if (grab.HasHint)
            {
                DrawPrompt(half, grab.Hint, "", PromptKind.Notice);
            }

            DrawGripHint(rig, half);
            DrawKickHint(rig, half);
            DrawReconfigWarning(rig, half);
        }

        /// <summary>One small line low in the view (one player): the kick key when a cracked wall is in front, within reach (and no door has the key).</summary>
        private void DrawKickHint(PlayerRig rig, Rect half)
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || game.Players.Count != 1 || !rig.IsInPlay || (rig.Grab != null && rig.Grab.IsBusy) || rig.Peek == null || rig.Peek.IsPeeking)
            {
                return;
            }

            string key = InputDeviceTracker.Prompt(Core.GameAction.PeekInteract, rig.Controller);
            if (rig.Kick.Target != null && rig.Peek.FindDoor() == null)
            {
                DrawPrompt(half, key + (rig.Kick.HasCrowbar ? " 撬牆" : " 踢牆"), "", PromptKind.Info);
            }
            else if (rig.Inventory != null && rig.Inventory.Slot == Core.PickupType.BreachGel && rig.Kick.TryStickGel(out _, out _, out _, out _))
            {
                DrawPrompt(half, InputDeviceTracker.Prompt(Core.GameAction.UseItem, rig.Controller) + " 貼上凝膠", "", PromptKind.Info);
            }
        }

        /// <summary>The fixed text of the floor's reconfiguration warning (the glyph scan sees it).</summary>
        internal const string ReconfigWarning = "警告：樓層重組";

        /// <summary>One amber line low in the view (one player) from the alarm until the rooms are home again.</summary>
        private void DrawReconfigWarning(PlayerRig rig, Rect half)
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || game.Players.Count != 1 || !rig.IsInPlay || game.Reconfig == null || game.Reconfig.Phase == Core.ReconfigPhase.Idle)
            {
                return;
            }

            DrawPrompt(half, ReconfigWarning, "", PromptKind.Notice);
        }

        /// <summary>One small line low in the view (one player): the grip button when a prop is within reach, then what the grip is doing.</summary>
        private void DrawGripHint(PlayerRig rig, Rect half)
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || game.Players.Count != 1 || !rig.IsInPlay || (rig.Grab != null && rig.Grab.IsBusy) || rig.Grip == null)
            {
                return;
            }

            string key = InputDeviceTracker.Prompt(Core.GameAction.Grip, rig.Controller);
            switch (rig.Grip.Mode)
            {
                case Core.GripMode.Carry:
                    DrawPrompt(half, key + " 搬起", "", PromptKind.Info);
                    return;
                case Core.GripMode.Push:
                    DrawPrompt(half, key + " 推", "", PromptKind.Info);
                    return;
                case Core.GripMode.Drag:
                    DrawPrompt(half, key + " 拖", "", PromptKind.Info);
                    return;
            }

            if (rig.Grip.Candidate(out _) != null)
            {
                DrawPrompt(half, key + " 抓住", "", PromptKind.Info);
            }
        }

        /// <summary>Every fixed string of the pause screen, so the glyph scan and tests can see them.</summary>
        internal static readonly string[] PauseLabels =
        {
            "繼續", "減少畫面晃動", "螢幕特效", "重來本層", "離開",
            "PAUSED", "PAUSE", "STANDBY", "OPERATOR", "FLOOR", "操作",
            "移動", "衝刺", "慢走", "跳躍", "滑行", "蹲伏", "探頭", "道具", "狀態讀數", "地圖"
        };

        private readonly System.Collections.Generic.List<string> pauseScratch = new System.Collections.Generic.List<string>();

        /// <summary>
        /// 1965 Cold War Archival VCR STILL / TAPE HOLD pause overlay:
        /// Translucent warm-charcoal veil keeping the frozen 3D room visible underneath, archival ivory/ash
        /// typography with muted crimson tape-head accent (zero neon mint-green), and a structured Field Manual card.
        /// </summary>
        private void DrawPauseOverlay()
        {
            int s = TacticalUI.Scale;
            Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);

            // Cold P4 1965 monochrome silver-gelatin CCTV OSD palette (unified with TacticalUI across all screens)
            Color archivalSilver = TacticalUI.Phosphor;
            Color archivalBright = new Color(0.95f, 0.98f, 1.00f, 1.00f);
            Color archivalAsh = new Color(0.50f, 0.56f, 0.60f, 0.86f);
            Color archivalLine = new Color(0.70f, 0.76f, 0.80f, 0.24f);
            Color tapeCrimson = TacticalUI.Danger;

            // Soft cold-charcoal veil so the paused 3D horror frame stays dimly visible behind the VCR OSD
            Color old = GUI.color;
            GUI.color = new Color(0.012f, 0.016f, 0.020f, 0.48f);
            GUI.DrawTexture(screen, TacticalUI.WhiteTexture);
            GUI.color = old;

            Rect body = new Rect(ChromeInset, ChromeInset, Screen.width - ChromeInset * 2f, Screen.height - ChromeInset * 2f);
            TacticalUI.DrawDeviceFrame(body);

            float m = (ChromeInset + 14f) * s;
            float lh = (TacticalUI.UnitSize(2) + 4) * s;
            int floor = Game.Run != null ? Game.Run.CurrentFloor : 1;
            string diff = Game.Run != null ? Game.Run.Difficulty.Name : "";

            // Top archival VCR tape-hold header strip (restrained, no giant blocky arcade watermark)
            bool lampLit = Core.CrtHudRules.RecLit(Time.unscaledTime);
            HudText(new Rect(m, m, 22f * s, lh), "●", 2, lampLit ? tapeCrimson : new Color(0.36f, 0.14f, 0.14f, 0.65f));
            HudText(new Rect(m + 24f * s, m, 460f * s, lh), "STILL // TAPE HOLD   " + RecTimecode(), 2, archivalSilver);
            HudText(new Rect(Screen.width - m - 360f * s, m, 360f * s, lh), "VT-1965  ·  FLOOR " + floor.ToString("00") + " / " + diff, 1, archivalAsh, TextAnchor.MiddleRight);

            // Subtle archival horizontal hairline under header
            old = GUI.color;
            GUI.color = archivalLine;
            GUI.DrawTexture(new Rect(m, m + lh + 6f * s, Screen.width - m * 2f, 1f * s), TacticalUI.WhiteTexture);
            GUI.color = old;

            // Subtle bottom-right operator stamp
            float opW = 360f * s;
            HudText(new Rect(Screen.width - m - opW, Screen.height - m - lh, opW, lh), "OPERATOR: P1  //  STANDBY", 1, archivalAsh, TextAnchor.MiddleRight);

            if (controlsMenuOpen)
            {
                DrawControlsSubmenu(m, lh, s);
                return;
            }

            // Left command dossier rail
            bool pad = InputDeviceTracker.UsingGamepad;
            string[] names = { "繼續潛入", "減少畫面晃動", "螢幕特效", "控制設定", "重來本層", "離開設施" };
            string[] keys = pad
                ? new[] { InputDeviceTracker.Prompt(Core.GameAction.Pause), "", "", "", "", "" }
                : new[] { "ESC", "V", "B", "", "R", "Q" };
            string[] values =
            {
                "",
                PlayerCameraBob.ReduceMotion ? "開" : "關",
                Core.CrtScreen.SimplifiedFx ? "簡化" : "完整",
                Core.GamepadBindingProfile.StyleDisplayName(InputDeviceTracker.Profile.GlyphStyle),
                "",
                ""
            };

            float rowH = lh * 1.48f;
            float menuW = Mathf.Min(400f * s, Screen.width * 0.42f);
            float menuX = m + 8f * s;
            float panelPad = 14f * s;
            float menuTotalH = rowH * names.Length;
            float menuY = Screen.height * 0.5f - menuTotalH * 0.5f;

            // Smoked archival glass card behind command rail
            Rect menuCard = new Rect(menuX - panelPad, menuY - panelPad - 22f * s, menuW + panelPad * 2f, menuTotalH + panelPad * 2f + 22f * s);
            old = GUI.color;
            GUI.color = new Color(0.018f, 0.020f, 0.018f, 0.64f);
            GUI.DrawTexture(menuCard, TacticalUI.WhiteTexture);
            // Thin top & left archival borders
            GUI.color = archivalLine;
            GUI.DrawTexture(new Rect(menuCard.x, menuCard.y, menuCard.width, 1f * s), TacticalUI.WhiteTexture);
            GUI.DrawTexture(new Rect(menuCard.x, menuCard.yMax - 1f * s, menuCard.width, 1f * s), TacticalUI.WhiteTexture);
            GUI.color = new Color(tapeCrimson.r, tapeCrimson.g, tapeCrimson.b, 0.72f);
            GUI.DrawTexture(new Rect(menuCard.x, menuCard.y, 2f * s, menuCard.height), TacticalUI.WhiteTexture);
            GUI.color = old;

            HudText(new Rect(menuX, menuCard.y + 8f * s, menuW, 18f * s), "TAPE CONTROL // 指令選單", 1, archivalAsh);

            Event e = Event.current;
            for (int i = 0; i < names.Length; i++)
            {
                Rect row = new Rect(menuX, menuY + i * rowH, menuW, rowH);
                if (e != null && e.type == EventType.MouseMove && row.Contains(e.mousePosition))
                {
                    pauseIndex = i;
                }
                bool hover = pauseIndex == i || (e != null && row.Contains(e.mousePosition));
                if (hover)
                {
                    old = GUI.color;
                    GUI.color = new Color(0.86f, 0.84f, 0.76f, 0.13f);
                    GUI.DrawTexture(row, TacticalUI.WhiteTexture);
                    GUI.color = tapeCrimson;
                    GUI.DrawTexture(new Rect(row.x, row.y + 3f * s, 3f * s, row.height - 6f * s), TacticalUI.WhiteTexture);
                    GUI.color = archivalLine;
                    GUI.DrawTexture(new Rect(row.x, row.yMax - 1f * s, row.width, 1f * s), TacticalUI.WhiteTexture);
                    GUI.color = old;
                }
                Color text = hover ? archivalBright : archivalSilver;
                string label = (hover ? "▸ " : "  ") + names[i] + (values[i].Length > 0 ? "  ·  " + values[i] : "");
                HudText(new Rect(row.x + 10f * s, row.y, row.width * 0.74f, row.height), label, 2, text);
                if (!string.IsNullOrEmpty(keys[i]))
                {
                    HudText(new Rect(row.x, row.y, row.width - 10f * s, row.height), keys[i], 1, hover ? archivalBright : archivalAsh, TextAnchor.MiddleRight);
                }
                if (e != null && e.type == EventType.MouseDown && row.Contains(e.mousePosition))
                {
                    e.Use();
                    pauseIndex = i;
                    ActivatePauseRow(i);
                    return;
                }
            }

            // Right structured Field Manual card (2-column aligned key + action table)
            string[] ctrlKeys = pad
                ? new[]
                {
                    "左搖桿", "右搖桿",
                    InputDeviceTracker.Prompt(Core.GameAction.Sprint),
                    InputDeviceTracker.Prompt(Core.GameAction.Walk),
                    InputDeviceTracker.Prompt(Core.GameAction.Jump),
                    InputDeviceTracker.Prompt(Core.GameAction.Crouch),
                    InputDeviceTracker.Prompt(Core.GameAction.WallHug),
                    InputDeviceTracker.Prompt(Core.GameAction.PeekInteract),
                    InputDeviceTracker.Prompt(Core.GameAction.LeanLeft) + " / " + InputDeviceTracker.Prompt(Core.GameAction.LeanRight),
                    "← / →",
                    InputDeviceTracker.Prompt(Core.GameAction.UseItem),
                    InputDeviceTracker.Prompt(Core.GameAction.Grip),
                    InputDeviceTracker.Prompt(Core.GameAction.MapStatus)
                }
                : new[]
                {
                    "W A S D", "SHIFT", "CTRL", "SPACE", "C", "V", "Q / E", "1-4 · 滾輪", "F", "右鍵 / G", "TAB"
                };

            string[] ctrlDescs = pad
                ? new[]
                {
                    "移動", "視角", "衝刺", "慢走（切換）", "跳躍", "蹲伏 / 滑鏟", "貼牆橫移",
                    "互動 / 偷看", "左右探頭", "切換道具", "使用道具", "抓取推拉", "狀態讀數"
                }
                : new[]
                {
                    "移動", "衝刺", "慢走", "跳躍", "蹲伏（衝刺中滑鏟）", "貼牆橫移",
                    "左右探頭 / 互動", "切換道具", "使用道具", "抓取推拉", "狀態讀數"
                };

            float cx = menuCard.xMax + 28f * s;
            float cw = Mathf.Min(380f * s, Screen.width - cx - m);
            if (cw > 210f * s)
            {
                float maxControlsBottom = Screen.height - m - lh * 2.2f;
                float controlsStep = Mathf.Min(lh * 0.92f, Mathf.Max(lh * 0.62f, (maxControlsBottom - menuY) / Mathf.Max(1, ctrlKeys.Length)));
                float cardH = ctrlKeys.Length * controlsStep + panelPad * 2f + 22f * s;
                Rect ctrlCard = new Rect(cx - panelPad, menuY - panelPad - 22f * s, cw + panelPad * 2f, cardH);

                old = GUI.color;
                GUI.color = new Color(0.018f, 0.020f, 0.018f, 0.52f);
                GUI.DrawTexture(ctrlCard, TacticalUI.WhiteTexture);
                GUI.color = archivalLine;
                GUI.DrawTexture(new Rect(ctrlCard.x, ctrlCard.y, ctrlCard.width, 1f * s), TacticalUI.WhiteTexture);
                GUI.DrawTexture(new Rect(ctrlCard.x, ctrlCard.yMax - 1f * s, ctrlCard.width, 1f * s), TacticalUI.WhiteTexture);
                GUI.color = old;

                string manualTitle = pad
                    ? "FIELD MANUAL // 手把（" + Core.GamepadBindingProfile.StyleDisplayName(InputDeviceTracker.Profile.GlyphStyle) + "）"
                    : "FIELD MANUAL // 操作指引";
                HudText(new Rect(cx, ctrlCard.y + 8f * s, cw, 18f * s), manualTitle, 1, archivalAsh);

                float keyColW = cw * 0.40f;
                for (int i = 0; i < ctrlKeys.Length; i++)
                {
                    float ry = menuY + i * controlsStep;
                    HudText(new Rect(cx, ry, keyColW, controlsStep), ctrlKeys[i], 1, archivalSilver);
                    HudText(new Rect(cx + keyColW, ry, cw - keyColW, controlsStep), ctrlDescs[i], 1, archivalAsh);
                }
            }
        }

        private void DrawControlsSubmenu(float m, float lh, int s)
        {
            float w = Mathf.Min(560f * s, Screen.width - m * 2f);
            float x = Screen.width * 0.5f - w * 0.5f;
            float rowH = Mathf.Min(lh * 1.15f, (Screen.height - m * 4f) / (RebindActions.Length + 5));
            float y = m + lh * 1.6f;

            HudText(new Rect(x, y, w, lh), "控制設定 · 手把按鍵自訂（點擊或按 " + InputDeviceTracker.ConfirmLabel() + " 改鍵）", 2, TacticalUI.Phosphor);
            y += lh * 1.3f;

            int totalRows = 1 + RebindActions.Length + 2;
            Event e = Event.current;
            for (int i = 0; i < totalRows; i++)
            {
                Rect row = new Rect(x, y + i * rowH, w, rowH);
                if (!listeningRebind && e != null && e.type == EventType.MouseMove && row.Contains(e.mousePosition))
                {
                    controlsIndex = i;
                }

                bool selected = controlsIndex == i;
                if (selected)
                {
                    Color old = GUI.color;
                    GUI.color = new Color(TacticalUI.Phosphor.r, TacticalUI.Phosphor.g, TacticalUI.Phosphor.b, 0.85f);
                    GUI.DrawTexture(row, TacticalUI.WhiteTexture);
                    GUI.color = old;
                }

                Color text = selected ? new Color(0.01f, 0.06f, 0.045f, 1f) : TacticalUI.Phosphor;
                string leftText;
                string rightText = "";
                if (i == 0)
                {
                    leftText = "手把圖示風格";
                    rightText = Core.GamepadBindingProfile.StyleDisplayName(InputDeviceTracker.Profile.GlyphStyle);
                }
                else if (i <= RebindActions.Length)
                {
                    Core.GameAction act = RebindActions[i - 1];
                    leftText = Core.GamepadBindingProfile.ActionDisplayName(act);
                    rightText = (listeningRebind && selected) ? "請按下手把按鍵..." : InputDeviceTracker.Profile.ActionLabel(act, true);
                }
                else if (i == RebindActions.Length + 1)
                {
                    leftText = "重設預設按鍵";
                }
                else
                {
                    leftText = "返回";
                }

                HudText(new Rect(row.x + 8f * s, row.y, row.width * 0.6f, row.height), (selected ? "> " : "  ") + leftText, 1, text);
                if (rightText.Length > 0)
                {
                    HudText(new Rect(row.x, row.y, row.width - 8f * s, row.height), rightText, 1, selected ? text : TacticalUI.Notice, TextAnchor.MiddleRight);
                }

                if (!listeningRebind && e != null && e.type == EventType.MouseDown && row.Contains(e.mousePosition))
                {
                    e.Use();
                    controlsIndex = i;
                    ActivateControlsRow(i);
                    return;
                }
            }
        }

        // Belt slot picked for a swap in the intermission: which player and which slot, -1 when none.
        private int swapPlayer = -1;
        private int swapSlot = -1;

        /// <summary>
        /// The intermission room after a cleared floor: debrief and player status on the left, belt and key pouch in the middle,
        /// the perk station on the right and the elevator button at the bottom. Keys are read by <see cref="GrayboxGame"/>;
        /// this only draws and takes clicks.
        /// </summary>
        private void DrawIntermissionScreen()
        {
            Core.RunState run = Game.Run;
            if (run == null)
            {
                return;
            }

            if (UsesTerminalIntermission(Game.Players.Count))
            {
                DrawTerminalIntermission(run);
                return;
            }

            Color old = GUI.color;
            GUI.color = new Color(0.02f, 0.03f, 0.06f, 0.97f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), TacticalUI.WhiteTexture);
            GUI.color = old;

            float margin = Mathf.Max(16f, Screen.width * 0.02f);
            float top = 14f;
            GUI.Label(new Rect(0f, top, Screen.width, 52f), "戰備整理室 // 第 " + run.CurrentFloor + " 層突破 // " + run.Difficulty.Name, pauseTitleStyle);
            string sub = run.CurrentFloor == 1
                ? "已解鎖【戰術戰備腰帶（4 格背包）】· 盤點物資、整理背包、裝載模組後啟動電梯"
                : "盤點物資、整理背包、裝載模組後啟動電梯前往第 " + (run.CurrentFloor + 1) + " 層";
            GUI.Label(new Rect(0f, top + 52f, Screen.width, 30f), sub, pauseTextStyle);

            float bodyTop = top + 92f;
            float footer = 92f;
            float bodyH = Screen.height - bodyTop - footer;
            float gap = 16f;
            float colW = (Screen.width - margin * 2f - gap * 2f) / 3f;
            Rect left = new Rect(margin, bodyTop, colW, bodyH);
            Rect mid = new Rect(left.xMax + gap, bodyTop, colW, bodyH);
            Rect right = new Rect(mid.xMax + gap, bodyTop, colW, bodyH);

            float debriefH = Mathf.Min(340f, bodyH * 0.6f);
            DrawDebrief(new Rect(left.x, left.y, left.width, debriefH));
            DrawMedical(new Rect(left.x, left.y + debriefH + gap, left.width, left.height - debriefH - gap));
            DrawLoadout(mid);
            DrawPerkStation(right, run);
            DrawAdvanceButton(new Rect(Screen.width * 0.5f - 260f, Screen.height - footer + 12f, 520f, 64f), run);
        }

        /// <summary>The REC counter: the time on the tape for one player on floors 1-3 (box 1), play time otherwise.</summary>
        private string RecTimecode()
        {
            if (Game.Players.Count == 1)
            {
                return Core.ReelClock.ReelTimecode(Game.Run != null ? Game.Run.CurrentFloor : 1, Game.Stats.Seconds);
            }

            return Core.CrtHudRules.Timecode(Game.Stats.Seconds);
        }

        /// <summary>Where the intermission's sub line sits (pure; see <see cref="IntermissionFlashRect"/>).</summary>
        public static Rect IntermissionSubRect(Rect screen)
        {
            float s = TacticalUI.ScaleFor(screen.height);
            float m = ChromeInset + 14f * s;
            return new Rect(screen.x, screen.y + m + 28f * s, screen.width, (TacticalUI.UnitSize(1) + 4) * s);
        }

        /// <summary>The story's one-line notice, under the sub line and above the panes; not part of <see cref="IntermissionRects"/>.</summary>
        public static Rect IntermissionFlashRect(Rect screen)
        {
            float s = TacticalUI.ScaleFor(screen.height);
            float m = ChromeInset + 14f * s;
            return new Rect(screen.x, screen.y + m + 45f * s, screen.width, (TacticalUI.UnitSize(1) + 4) * s);
        }

        /// <summary>Only one player gets the single-screen terminal summary; two players keep the earlier layout (the two-player version is another branch).</summary>
        public static bool UsesTerminalIntermission(int playerCount)
        {
            return playerCount == 1;
        }

        public struct IntermissionRects
        {
            public Rect Injury, Recovery, Belt, Debrief, Modules, Advance;
        }

        /// <summary>Pure layout: injury, recovery and belt side by side on top; debrief and modules in a row below; the elevator button last.</summary>
        public static IntermissionRects IntermissionLayout(Rect screen)
        {
            float s = TacticalUI.ScaleFor(screen.height);
            float m = ChromeInset + 14f * s;
            float gap = 10f * s;
            float header = 64f * s;
            float footer = 52f * s;

            float x = screen.x + m;
            float w = screen.width - m * 2f;
            float top = screen.y + m + header;
            float bodyH = screen.height - m * 2f - header - footer - gap * 2f;
            float topH = bodyH * 0.5f;
            float botH = bodyH - topH;
            float colW = (w - gap * 2f) / 3f;

            IntermissionRects r = new IntermissionRects();
            r.Injury = new Rect(x, top, colW, topH);
            r.Recovery = new Rect(x + colW + gap, top, colW, topH);
            r.Belt = new Rect(x + (colW + gap) * 2f, top, colW, topH);
            float botY = top + topH + gap;
            float debriefW = w * 0.36f;
            r.Debrief = new Rect(x, botY, debriefW, botH);
            r.Modules = new Rect(x + debriefW + gap, botY, w - debriefW - gap, botH);
            float btnW = Mathf.Min(520f * s, w);
            r.Advance = new Rect(screen.center.x - btnW * 0.5f, botY + botH + gap, btnW, footer);
            return r;
        }

        /// <summary>Where a body part sits in the diagram drawn inside <paramref name="fig"/> (display only).</summary>
        internal static Rect FigurePart(Core.BodyPart part, Rect fig)
        {
            float x, y, w, h;
            switch (part)
            {
                case Core.BodyPart.Head: x = 0.37f; y = 0f; w = 0.26f; h = 0.15f; break;
                case Core.BodyPart.Torso: x = 0.30f; y = 0.17f; w = 0.40f; h = 0.36f; break;
                case Core.BodyPart.ArmLeft: x = 0.08f; y = 0.17f; w = 0.19f; h = 0.36f; break;
                case Core.BodyPart.ArmRight: x = 0.73f; y = 0.17f; w = 0.19f; h = 0.36f; break;
                case Core.BodyPart.LegLeft: x = 0.30f; y = 0.56f; w = 0.19f; h = 0.44f; break;
                default: x = 0.51f; y = 0.56f; w = 0.19f; h = 0.44f; break;
            }
            return new Rect(fig.x + fig.width * x, fig.y + fig.height * y, fig.width * w, fig.height * h);
        }

        /// <summary>The modules already fitted: the latest <see cref="DispCardLimit"/> names, then a +N for the rest.</summary>
        internal static string RecentModulesText(System.Collections.Generic.IList<Core.CardDefinition> cards)
        {
            if (cards == null || cards.Count == 0)
            {
                return "--";
            }

            int first = Mathf.Max(0, cards.Count - DispCardLimit);
            var sb = new System.Text.StringBuilder();
            for (int i = first; i < cards.Count; i++)
            {
                if (sb.Length > 0) sb.Append("  ");
                sb.Append("◆ ").Append(cards[i].Name);
            }
            if (first > 0) sb.Append("  +").Append(first);
            return sb.ToString();
        }

        private void IntermissionPane(Rect r, string title, Color border)
        {
            TacticalUI.DrawGlassPanel(r, TacticalUI.BgDark, border);
            float s = TacticalUI.Scale;
            HudText(new Rect(r.x + 8f * s, r.y + 4f * s, r.width - 16f * s, 16f * s), title, 1, TacticalUI.PhosphorDim);
        }

        private void DrawTerminalIntermission(Core.RunState run)
        {
            int s = TacticalUI.Scale;
            Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
            Color old = GUI.color;
            GUI.color = new Color(0.01f, 0.06f, 0.045f, 1f);
            GUI.DrawTexture(screen, TacticalUI.WhiteTexture);
            GUI.color = old;
            TacticalUI.DrawDeviceFrame(new Rect(ChromeInset, ChromeInset, screen.width - ChromeInset * 2f, screen.height - ChromeInset * 2f));

            IntermissionRects r = IntermissionLayout(screen);
            PlayerRig rig = Game.Players[0];
            float m = ChromeInset + 14f * s;
            float lh = (TacticalUI.UnitSize(1) + 4) * s;
            float fp = TacticalUI.UnitSize(1) * s;
            // Body text goes up to two font units when the screen has the room for it.
            int u = Screen.height / s >= 600 ? 2 : 1;
            float lh2 = (TacticalUI.UnitSize(u) + 4) * s;
            float fp2 = TacticalUI.UnitSize(u) * s;

            HudText(new Rect(0f, m, screen.width, 26f * s), "戰備整理室 // 第 " + run.CurrentFloor + " 層突破 // " + run.Difficulty.Name, 2, TacticalUI.Phosphor, TextAnchor.MiddleCenter);
            string sub = run.CurrentFloor == 1 ? "已解鎖戰術腰帶（4 格背包）" : "前往第 " + (run.CurrentFloor + 1) + " 層";
            HudText(IntermissionSubRect(screen), sub, 1, TacticalUI.TextMuted, TextAnchor.MiddleCenter);
            StoryArchive.DrawFlash(IntermissionFlashRect(screen), Core.StoryScreen.Intermission, 1);

            // Injury: a figure and the lines that go with it.
            IntermissionPane(r.Injury, "INJURY 傷勢", TacticalUI.PhosphorDim);
            int injuries = rig.Stamina != null ? Core.InjuryRecords.Read(rig.Stamina.Modifiers).Count : 0;
            var lines = Core.InjuryMap.Describe(injuries);
            float figH = Mathf.Min(r.Injury.height - 30f * s, 150f * s);
            Rect fig = new Rect(r.Injury.x + 12f * s, r.Injury.y + 24f * s, figH * 0.55f, figH);
            foreach (Core.BodyPart part in System.Enum.GetValues(typeof(Core.BodyPart)))
            {
                bool hurt = lines.Exists(l => l.Part == part);
                Rect pr = FigurePart(part, fig);
                old = GUI.color;
                GUI.color = hurt ? new Color(TacticalUI.Notice.r, TacticalUI.Notice.g, TacticalUI.Notice.b, 0.9f) : new Color(TacticalUI.Phosphor.r, TacticalUI.Phosphor.g, TacticalUI.Phosphor.b, 0.18f);
                GUI.DrawTexture(pr, TacticalUI.WhiteTexture);
                GUI.color = old;
            }
            float tx = fig.xMax + 14f * s;
            float tw = r.Injury.xMax - tx - 8f * s;
            float ty = r.Injury.y + 24f * s;
            if (lines.Count == 0)
            {
                HudText(new Rect(tx, ty, tw, lh2), "無", u, TacticalUI.TextMuted);
                ty += lh2;
            }
            foreach (Core.InjuryLine line in lines)
            {
                HudText(new Rect(tx, ty, tw, lh2), Core.InjuryMap.PartName(line.Part) + " 受損 ×" + line.Count, u, TacticalUI.Notice);
                ty += lh2;
            }
            if (lines.Count > 0)
            {
                HudText(new Rect(tx, ty, tw, lh), "速度與體力回復下降", 1, TacticalUI.TextMuted);
                ty += lh;
            }
            bool canTreat = run.Difficulty.IntermissionTreatment && injuries > 0;
            if (canTreat && ty + lh <= r.Injury.yMax)
            {
                bool hasInjector = rig.Inventory != null && rig.Inventory.IndexOf(Core.PickupType.MedicalInjector) >= 0;
                Rect btn = new Rect(tx, ty + 4f * s, tw, lh * 1.3f);
                if (hasInjector)
                {
                    TacticalUI.DrawGlassPanel(btn, TacticalUI.BgCardHover, TacticalUI.Phosphor);
                    HudText(btn, " [H] 使用急救針劑包紮", 1, TacticalUI.Phosphor);
                    if (GUI.Button(btn, GUIContent.none, GUIStyle.none))
                    {
                        Game.TreatInjuries(rig);
                    }
                }
                else
                {
                    HudText(new Rect(tx, ty + 4f * s, tw, lh * 2f), "背包內沒有急救針劑，傷勢會帶到下一層", 1, TacticalUI.TextMuted, TextAnchor.UpperLeft, true);
                }
            }

            // Recovery: the real numbers, no promise of a refill.
            IntermissionPane(r.Recovery, "RECOVERY 恢復", TacticalUI.PhosphorDim);
            int hp = rig.Health != null ? rig.Health.CurrentHealth : 0;
            int maxHp = rig.Health != null ? rig.Health.MaxHealth : Core.Vitality.DefaultMax;
            float staRatio = (rig.Stamina != null && rig.Stamina.Pool != null) ? Mathf.Clamp01(rig.Stamina.Pool.Ratio) : 1f;
            float ry = r.Recovery.y + 28f * s;
            float rx = r.Recovery.x + 12f * s;
            float avail = r.Recovery.width - 24f * s;
            float labW = fp2 * 2.2f;
            float valW = fp2 * 2.4f;
            int cells = Mathf.Clamp(Mathf.FloorToInt((avail - labW - valW) / (fp2 * 1.09f)), 4, 10);
            float barW = fp2 * 1.09f * cells;
            HudText(new Rect(rx, ry, labW, lh2), "HP", u, TacticalUI.Phosphor);
            TacticalUI.DrawHealthBar(new Rect(rx + labW, ry, barW, lh2), maxHp > 0 ? (float)hp / maxHp : 0f, rig.Health != null && rig.Health.IsCritical, cells);
            HudText(new Rect(rx + labW + barW + fp2 * 0.3f, ry, valW, lh2), hp.ToString(), u, TacticalUI.Phosphor);
            ry += lh2 * 1.3f;
            HudText(new Rect(rx, ry, labW, lh2), "STA", u, TacticalUI.Phosphor);
            TacticalUI.DrawBar(new Rect(rx + labW, ry, barW, lh2), staRatio, TacticalUI.Phosphor, cells);
            HudText(new Rect(rx + labW + barW + fp2 * 0.3f, ry, valW, lh2), Mathf.RoundToInt(staRatio * 100f) + "%", u, TacticalUI.Phosphor);
            ry += lh2 * 1.8f;
            int injectors = 0;
            if (rig.Inventory != null)
            {
                foreach (Core.PickupType t in rig.Inventory.Slots) { if (t == Core.PickupType.MedicalInjector) injectors++; }
            }
            HudText(new Rect(rx, ry, r.Recovery.width - 24f * s, lh2), "INJECTOR ×" + injectors, u, injectors > 0 ? TacticalUI.Notice : TacticalUI.TextMuted);

            // Belt: tap two slots to swap; the arrow keys still work.
            IntermissionPane(r.Belt, "BELT 背包", TacticalUI.PhosphorDim);
            if (rig.Inventory != null)
            {
                Core.PlayerInventory inv = rig.Inventory;
                float by = r.Belt.y + 24f * s;
                for (int i = 0; i < Core.PlayerInventory.SlotCount; i++)
                {
                    bool unlocked = i < inv.UnlockedSlots;
                    Core.PickupType item = inv.Slots[i];
                    bool picked = swapPlayer == 0 && swapSlot == i;
                    bool inHands = inv.SelectedIndex == i;
                    Rect row = new Rect(r.Belt.x + 10f * s, by + i * lh2 * 1.15f, r.Belt.width - 20f * s, lh2 * 1.1f);
                    if (picked)
                    {
                        old = GUI.color;
                        GUI.color = new Color(TacticalUI.Notice.r, TacticalUI.Notice.g, TacticalUI.Notice.b, 0.3f);
                        GUI.DrawTexture(row, TacticalUI.WhiteTexture);
                        GUI.color = old;
                    }
                    string body = !unlocked ? "--" : item == Core.PickupType.None ? "空" : GetItemIcon(item) + " " + Core.TacticalItemInfo.GetName(item);
                    HudText(row, (inHands && unlocked ? "> " : "  ") + "[" + (i + 1) + "] " + body, u,
                        !unlocked || item == Core.PickupType.None ? TacticalUI.TextMuted : TacticalUI.Notice);
                    if (unlocked && GUI.Button(row, GUIContent.none, GUIStyle.none))
                    {
                        ClickSlot(rig, 0, i);
                    }
                }
                float ky = by + Core.PlayerInventory.SlotCount * lh2 * 1.15f + 4f * s;
                string keys = KeyPouchText(rig);
                string hint = "點兩格互換 · [←][→] 移動 · [↑][↓] 選格";
                GUI.BeginGroup(r.Belt);
                HudText(new Rect(10f * s, ky - r.Belt.y, r.Belt.width - 20f * s, r.Belt.yMax - ky - 2f * s),
                    (keys.Length > 0 ? "KEY " + keys + "\n" : "") + hint, 1, TacticalUI.TextMuted, TextAnchor.UpperLeft, true);
                GUI.EndGroup();
            }

            // Debrief: one line.
            IntermissionPane(r.Debrief, "DEBRIEF 戰報", TacticalUI.PhosphorDim);
            Core.FloorStats stats = Game.Stats;
            Core.DebriefGrade grade = Core.Debrief.Grade(stats);
            int mins = Mathf.FloorToInt(stats.Seconds / 60f);
            int secs = Mathf.FloorToInt(stats.Seconds % 60f);
            float score = Core.Debrief.Score(stats, null);
            string[] dLabels = { "用時", "追逐", "地刺", "搜集道具", "被抓住", "評級", "戰術評分" };
            string[] dValues =
            {
                mins + ":" + secs.ToString("00"), stats.Chases.ToString(), stats.SpikeHits.ToString(),
                stats.ItemsCollected + " 件", stats.Grabs + "（掙脫 " + stats.Escapes + "）", grade.ToString(),
                Mathf.RoundToInt(score) + " / 100"
            };
            float dy = r.Debrief.y + 24f * s;
            float dStep = Mathf.Min(lh2 * 1.1f, (r.Debrief.height - 28f * s) / dLabels.Length);
            for (int i = 0; i < dLabels.Length; i++)
            {
                Color dc = i == 5 && grade == Core.DebriefGrade.S ? TacticalUI.Notice : TacticalUI.Phosphor;
                HudText(new Rect(r.Debrief.x + 10f * s, dy, r.Debrief.width * 0.5f, lh2), dLabels[i], u, TacticalUI.TextMuted);
                HudText(new Rect(r.Debrief.x + 10f * s, dy, r.Debrief.width - 20f * s, lh2), dValues[i], u, dc, TextAnchor.MiddleRight);
                dy += dStep;
            }

            // Modules: names only; the picked one opens up.
            IntermissionPane(r.Modules, "MODULE 模組", TacticalUI.PhosphorDim);
            float my = r.Modules.y + 22f * s;
            HudText(new Rect(r.Modules.x + 10f * s, my, r.Modules.width - 20f * s, lh), RecentModulesText(run.ActiveCards), 1, TacticalUI.TextMuted);
            my += lh * 1.4f;
            var draft = run.CurrentDraft;
            for (int i = 0; i < draft.Count; i++)
            {
                Rect row = new Rect(r.Modules.x + 10f * s, my, r.Modules.width - 20f * s, lh2 * 1.1f);
                bool picked = run.PendingDraftIndex == i;
                if (picked)
                {
                    old = GUI.color;
                    GUI.color = new Color(TacticalUI.Phosphor.r, TacticalUI.Phosphor.g, TacticalUI.Phosphor.b, 0.85f);
                    GUI.DrawTexture(row, TacticalUI.WhiteTexture);
                    GUI.color = old;
                }
                HudText(row, (picked ? "> " : "  ") + "[" + (i + 1) + "] " + draft[i].Name, u, picked ? new Color(0.01f, 0.06f, 0.045f, 1f) : TacticalUI.Phosphor);
                if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                {
                    Game.PickPerk(i);
                }
                my += lh2 * 1.2f;
            }
            if (my < r.Modules.yMax)
            {
                string detail = run.HasPendingDraft
                    ? run.CurrentDraft[run.PendingDraftIndex].Description + "\n" + SynergyText(run).Split('\n')[1]
                    : "選一張模組以預覽";
                GUI.BeginGroup(r.Modules);
                HudText(new Rect(10f * s, my - r.Modules.y, r.Modules.width - 20f * s, r.Modules.yMax - my - 2f * s), detail, 1, TacticalUI.TextMuted, TextAnchor.UpperLeft, true);
                GUI.EndGroup();
            }

            DrawAdvanceButton(r.Advance, run);
        }

        private void DrawDebrief(Rect rect)
        {
            TacticalUI.DrawGlassPanel(rect, TacticalUI.BgCard, TacticalUI.CyanAccent, 1.5f);
            Core.FloorStats stats = Game.Stats;
            Core.DebriefGrade grade = Core.Debrief.Grade(stats);
            float score = Core.Debrief.Score(stats, null);
            GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, rect.width - 28f, 30f), "生還戰報 DEBRIEF", pauseHeaderStyle);

            Color gradeColor = grade == Core.DebriefGrade.S ? TacticalUI.GoldAccent : grade == Core.DebriefGrade.A ? TacticalUI.CyanAccent : TacticalUI.TextMuted;
            Color oldTitle = cardTitleStyle.normal.textColor;
            int oldSize = cardTitleStyle.fontSize;
            cardTitleStyle.normal.textColor = gradeColor;
            cardTitleStyle.fontSize = TacticalUI.LegacyFontSize(64);
            GUI.Label(new Rect(rect.xMax - 110f, rect.y + 36f, 96f, 80f), grade.ToString(), cardTitleStyle);
            cardTitleStyle.fontSize = oldSize;
            cardTitleStyle.normal.textColor = oldTitle;

            int minutes = Mathf.FloorToInt(stats.Seconds / 60f);
            int seconds = Mathf.FloorToInt(stats.Seconds % 60f);
            float y = rect.y + 48f;
            float line = 34f;
            GUI.Label(new Rect(rect.x + 18f, y, rect.width - 140f, line), "逃脫耗時　" + minutes + ":" + seconds.ToString("00"), pauseItemStyle);
            GUI.Label(new Rect(rect.x + 18f, y + line, rect.width - 140f, line), "遭鬼追逐　" + stats.Chases + " 次", pauseItemStyle);
            GUI.Label(new Rect(rect.x + 18f, y + line * 2f, rect.width - 140f, line), "觸發地刺　" + stats.SpikeHits + " 次", pauseItemStyle);
            GUI.Label(new Rect(rect.x + 18f, y + line * 3f, rect.width - 140f, line), "搜集道具　" + stats.ItemsCollected + " 件", pauseItemStyle);
            GUI.Label(new Rect(rect.x + 18f, y + line * 4f, rect.width - 140f, line),
                "被抓住　" + stats.Grabs + " 次（掙脫 " + stats.Escapes + "／撲倒 " + stats.Knockdowns + "）", pauseItemStyle);
            GUI.Label(new Rect(rect.x + 18f, y + line * 5f, rect.width - 140f, line), "探索房間　" + stats.RoomsEntered + " 間", pauseItemStyle);
            GUI.Label(new Rect(rect.x + 18f, y + line * 6f + 6f, rect.width - 36f, line), "戰術評分 " + Mathf.RoundToInt(score) + " / 100", messageStyle);
        }

        private void DrawMedical(Rect rect)
        {
            TacticalUI.DrawGlassPanel(rect, TacticalUI.BgCard, TacticalUI.GreenAccent, 1.5f);
            GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, rect.width - 28f, 30f), "醫療與狀態 STATUS", pauseHeaderStyle);
            float y = rect.y + 48f;
            for (int i = 0; i < Game.Players.Count; i++)
            {
                PlayerRig rig = Game.Players[i];
                if (y + 60f > rect.yMax)
                {
                    break;
                }

                int hp = rig.Health != null ? rig.Health.CurrentHealth : 0;
                int maxHp = rig.Health != null ? rig.Health.MaxHealth : Core.Vitality.DefaultMax;
                int injuries = rig.Stamina != null ? rig.Stamina.InjuryCount : 0;
                string who = Game.Players.Count > 1 ? "P" + (i + 1) + "　" : "";
                GUI.Label(new Rect(rect.x + 18f, y, rect.width - 36f, 28f), who + "HP " + hp + "/" + maxHp + "　傷勢 " + injuries + " 層", pauseItemStyle);
                y += 34f;

                // Only Harsh carries injuries to the next floor, so only there is bandaging worth an injector.
                bool canTreat = Game.Run != null && Game.Run.Difficulty.IntermissionTreatment;
                if (!canTreat || injuries == 0)
                {
                    continue;
                }

                bool hasInjector = rig.Inventory != null && rig.Inventory.IndexOf(Core.PickupType.MedicalInjector) >= 0;
                if (hasInjector && y + 40f <= rect.yMax)
                {
                    string key = i == 0 ? " [H]" : "";
                    if (GUI.Button(new Rect(rect.x + 18f, y, rect.width - 36f, 36f), "使用急救針劑包紮" + key, pauseButtonStyle))
                    {
                        Game.TreatInjuries(rig);
                    }

                    y += 42f;
                }
                else if (y + 26f <= rect.yMax)
                {
                    GUI.Label(new Rect(rect.x + 18f, y, rect.width - 36f, 24f), "背包內沒有急救針劑，傷勢會帶到下一層", slotTabStyle);
                    y += 28f;
                }
            }

            if (y + 50f <= rect.yMax && Game.Run != null)
            {
                string note = Game.Run.Difficulty.Name + "：" + Game.Run.Difficulty.Summary;
                GUI.Label(new Rect(rect.x + 18f, y + 6f, rect.width - 36f, 50f), note, slotTabStyle);
            }
        }

        private void DrawLoadout(Rect rect)
        {
            TacticalUI.DrawGlassPanel(rect, TacticalUI.BgCard, TacticalUI.AmberAccent, 1.5f);
            GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, rect.width - 28f, 30f), "戰術背包整頓 LOADOUT", pauseHeaderStyle);
            GUI.Label(new Rect(rect.x + 14f, rect.y + 40f, rect.width - 28f, 24f), "點兩格互換 · [←][→] 移動手上道具 · [↑][↓] 選格", slotTabStyle);

            int count = Game.Players.Count;
            float blockTop = rect.y + 70f;
            float blockH = (rect.height - 80f) / Mathf.Max(1, count);
            for (int p = 0; p < count; p++)
            {
                PlayerRig rig = Game.Players[p];
                if (rig.Inventory == null)
                {
                    continue;
                }

                Core.PlayerInventory inv = rig.Inventory;
                float y = blockTop + p * blockH;
                if (count > 1)
                {
                    GUI.Label(new Rect(rect.x + 14f, y, rect.width - 28f, 26f), "玩家 " + (p + 1), pauseItemStyle);
                    y += 28f;
                }

                float slotGap = 8f;
                float slotW = (rect.width - 28f - slotGap * (Core.PlayerInventory.SlotCount - 1)) / Core.PlayerInventory.SlotCount;
                float slotH = Mathf.Min(92f, blockH * 0.4f);
                for (int s = 0; s < Core.PlayerInventory.SlotCount; s++)
                {
                    Rect slot = new Rect(rect.x + 14f + s * (slotW + slotGap), y, slotW, slotH);
                    bool unlocked = s < inv.UnlockedSlots;
                    bool picked = swapPlayer == p && swapSlot == s;
                    bool inHands = inv.SelectedIndex == s;
                    Color border = !unlocked ? TacticalUI.BorderSubtle : picked ? TacticalUI.GoldAccent : inHands ? TacticalUI.CyanAccent : TacticalUI.BorderSubtle;
                    TacticalUI.DrawGlassPanel(slot, unlocked ? TacticalUI.BgDark : new Color(0.03f, 0.03f, 0.04f, 0.9f), border, picked || inHands ? 2f : 1f);

                    Core.PickupType item = inv.Slots[s];
                    string label = !unlocked ? "LCK" : item == Core.PickupType.None ? "空" : GetItemIcon(item) + "\n" + Core.TacticalItemInfo.GetName(item);
                    GUI.Label(new Rect(slot.x, slot.y + 4f, slot.width, slot.height - 24f), label, inHands ? slotTabSelectedStyle : slotTabStyle);
                    GUI.Label(new Rect(slot.x, slot.yMax - 24f, slot.width, 22f), "[" + (s + 1) + "]", slotTabStyle);

                    if (unlocked && GUI.Button(slot, GUIContent.none, GUIStyle.none))
                    {
                        ClickSlot(rig, p, s);
                    }
                }

                // Key pouch: mission items do not take a belt slot.
                float keyY = y + slotH + 10f;
                GUI.Label(new Rect(rect.x + 14f, keyY, rect.width - 28f, 26f), "任務鑰匙袋 KEY POUCH", pauseItemStyle);
                string keys = KeyLine(inv, Core.PickupType.BlueKeycard) + "　" + KeyLine(inv, Core.PickupType.RedKeycard) + "\n" +
                              KeyLine(inv, Core.PickupType.ManualCrank) + "　" + KeyLine(inv, Core.PickupType.FuseCell) + "\n" +
                              "髮夾 ×" + rig.HairpinCount;
                GUI.Label(new Rect(rect.x + 18f, keyY + 28f, rect.width - 36f, 80f), keys, cardDescStyle);
            }
        }

        private static string KeyLine(Core.PlayerInventory inv, Core.PickupType type)
        {
            return GetItemIcon(type) + " " + Core.TacticalItemInfo.GetName(type) + (inv.HasKeyItem(type) ? " OK" : " —");
        }

        private void ClickSlot(PlayerRig rig, int player, int slot)
        {
            if (swapPlayer == player && swapSlot >= 0 && swapSlot != slot)
            {
                Game.SwapSlots(rig, swapSlot, slot);
                swapPlayer = -1;
                swapSlot = -1;
                return;
            }

            if (swapPlayer == player && swapSlot == slot)
            {
                // A second click on the same slot puts it in hands.
                rig.Inventory.SelectSlot(slot);
                swapPlayer = -1;
                swapSlot = -1;
                return;
            }

            swapPlayer = player;
            swapSlot = slot;
        }

        private void DrawPerkStation(Rect rect, Core.RunState run)
        {
            TacticalUI.DrawGlassPanel(rect, TacticalUI.BgCard, TacticalUI.GoldAccent, 1.5f);
            GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, rect.width - 28f, 30f), "被動模組裝載台 PERKS", pauseHeaderStyle);

            var draft = run.CurrentDraft;
            float cardGap = 10f;
            float synergyH = 96f;
            float listTop = rect.y + 48f;
            float cardH = Mathf.Min(120f, (rect.height - 58f - synergyH - cardGap * draft.Count) / Mathf.Max(1, draft.Count));
            for (int i = 0; i < draft.Count; i++)
            {
                Core.CardDefinition card = draft[i];
                Rect cardRect = new Rect(rect.x + 12f, listTop + i * (cardH + cardGap), rect.width - 24f, cardH);
                bool picked = run.PendingDraftIndex == i;
                TacticalUI.DrawGlassPanel(cardRect, picked ? TacticalUI.BgCardHover : TacticalUI.BgDark, picked ? TacticalUI.GoldAccent : TacticalUI.BorderSubtle, picked ? 2.5f : 1f);

                Color oldTitle = cardTitleStyle.normal.textColor;
                int oldSize = cardTitleStyle.fontSize;
                cardTitleStyle.normal.textColor = picked ? TacticalUI.GoldAccent : TacticalUI.TextWhite;
                cardTitleStyle.fontSize = TacticalUI.LegacyFontSize(22);
                GUI.Label(new Rect(cardRect.x + 10f, cardRect.y + 6f, cardRect.width - 20f, 30f), "[" + (i + 1) + "] " + card.Name + (picked ? "　OK" : ""), cardTitleStyle);
                cardTitleStyle.fontSize = oldSize;
                cardTitleStyle.normal.textColor = oldTitle;
                GUI.Label(new Rect(cardRect.x + 12f, cardRect.y + 38f, cardRect.width - 24f, cardRect.height - 42f), card.Description, slotTabStyle);

                if (GUI.Button(cardRect, GUIContent.none, GUIStyle.none))
                {
                    Game.PickPerk(i);
                }
            }

            // Loadout preview: what is already fitted and how the picked card stacks with it.
            Rect syn = new Rect(rect.x + 12f, rect.yMax - synergyH - 10f, rect.width - 24f, synergyH);
            TacticalUI.DrawGlassPanel(syn, TacticalUI.BgDark, TacticalUI.BorderSubtle, 1f);
            GUI.Label(new Rect(syn.x + 10f, syn.y + 4f, syn.width - 20f, syn.height - 8f), SynergyText(run), slotTabStyle);
        }

        private static string SynergyText(Core.RunState run)
        {
            string fitted = run.ActiveCards.Count == 0 ? "尚未裝載任何模組" : "已裝載：" + string.Join("、", run.ActiveCards.ConvertAll(c => c.Name));
            if (!run.HasPendingDraft)
            {
                return fitted + "\n選一張模組以預覽聯動";
            }

            Core.CardDefinition card = run.CurrentDraft[run.PendingDraftIndex];
            var overlap = Core.CardSynergy.Overlapping(card, run.ActiveCards);
            string link;
            if (overlap.Count == 0)
            {
                link = "與現有模組無重疊，獨立生效";
            }
            else if (card.EffectKind == Core.CardEffectKind.StatMultiplier)
            {
                float total = Core.CardSynergy.CombinedMultiplier(card, run.ActiveCards, card.TargetStat);
                link = "與「" + overlap[0].Name + "」疊加：總倍率 ×" + total.ToString("0.00");
            }
            else
            {
                link = "與「" + overlap[0].Name + "」同類效果疊加";
            }

            return fitted + "\n聯動：" + link;
        }

        private void DrawAdvanceButton(Rect rect, Core.RunState run)
        {
            bool ready = run.HasPendingDraft;
            bool oldEnabled = GUI.enabled;
            GUI.enabled = ready;
            string advKey = InputDeviceTracker.UsingGamepad ? InputDeviceTracker.ConfirmLabel() : "[Space]";
            string label = ready ? "啟動電梯 · 出發準備就緒 " + advKey : "請先選擇一項被動模組";
            if (GUI.Button(rect, label, cardButtonStyle))
            {
                swapPlayer = -1;
                swapSlot = -1;
                int prevFloor = run.CurrentFloor;
                TapeSwapTransition transition = TapeSwapTransition.Ensure();
                transition.BeginTransition(prevFloor, prevFloor + 1);
                bool advanced = Game.AdvanceFromIntermission();
                if (advanced)
                {
                    transition.CompleteTransition();
                }
                else
                {
                    transition.HideImmediate();
                }
                GUI.enabled = oldEnabled;
                GUIUtility.ExitGUI();
                return;
            }

            GUI.enabled = oldEnabled;
        }
    }
}
