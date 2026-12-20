using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The screens around a match: choose one or two players, look over the map and ready up, and the coop result.
    /// Modern tactical survival UI styling with high-contrast buttons and readable fonts.
    /// </summary>
    public class MatchController : MonoBehaviour
    {
        public GrayboxGame Game;

        /// <summary>Something the players should know right now, e.g. that player two needs a gamepad.</summary>
        public string Hint { get; private set; } = "";

        private GUIStyle titleStyle;
        private GUIStyle subTitleStyle;
        private GUIStyle textStyle;
        private GUIStyle buttonStyle;
        private GUIStyle readyButtonStyle;
        private GUIStyle badgeStyle;
        private GUIStyle intelStyle;
        private bool introTriggeredThisSession;
        private float menuReveal = 1f;
        private AudioSource standbyHumSource;
        private AudioClip standbyHumClip;
        private int lastObservedFloor = -1;

        private void OnEnable()
        {
            StoryVideoOverlay.OnPlaybackEnded += HandleVideoEnded;
        }

        private void OnDisable()
        {
            StoryVideoOverlay.OnPlaybackEnded -= HandleVideoEnded;
        }

        private void OnDestroy()
        {
            if (standbyHumClip != null)
            {
                Destroy(standbyHumClip);
                standbyHumClip = null;
            }
        }

        private void Start()
        {
            if (Game != null && Game.Run != null)
            {
                lastObservedFloor = Game.Run.CurrentFloor;
            }

            TryStartIntroVideo();
        }

        private void SyncFloorTransition()
        {
            if (Game == null || Game.Run == null)
            {
                return;
            }

            int currentFloor = Game.Run.CurrentFloor;
            if (lastObservedFloor < 0)
            {
                lastObservedFloor = currentFloor;
                return;
            }

            if (Game.Flow.Phase == MatchPhase.ModeSelect)
            {
                lastObservedFloor = currentFloor;
                if (TapeSwapTransition.CurrentInstance != null && TapeSwapTransition.CurrentInstance.IsVisible)
                {
                    TapeSwapTransition.CurrentInstance.HideImmediate();
                }
                return;
            }

            if (currentFloor != lastObservedFloor)
            {
                int prevFloor = lastObservedFloor;
                lastObservedFloor = currentFloor;
                if (currentFloor > prevFloor)
                {
                    TapeSwapTransition transition = TapeSwapTransition.Ensure();
                    if (!transition.IsVisible)
                    {
                        transition.BeginTransition(prevFloor, currentFloor);
                        transition.CompleteTransition();
                    }
                }
            }
        }

        private bool TryStartIntroVideo()
        {
            if (Game == null
                || Game.Flow.Phase != MatchPhase.ModeSelect
                || GrayboxBootstrap.SkipMenu
                || Application.isBatchMode
                || StoryStore.ReadOnly
                || StoryStore.Progress.IntroVideoPlayed
                || introTriggeredThisSession)
            {
                return false;
            }

            introTriggeredThisSession = true;
            StoryStore.Progress.IntroVideoPlayed = true;
            StoryStore.Save();
            return StoryVideoOverlay.Play(StoryVideoCatalog.OpeningVideoFile, "V-00 · 深夜收件");
        }

        private void HandleVideoEnded()
        {
            if (Game == null || Game.Flow.Phase != MatchPhase.ModeSelect || StoryArchive.IsOpen)
            {
                return;
            }

            menuReveal = 0f;
            if (Game.MenuCamera != null)
            {
                RetroIndustrialCameraEffect fx = Game.MenuCamera.GetComponent<RetroIndustrialCameraEffect>();
                if (fx != null)
                {
                    fx.Screen.WarmUp();
                    fx.TriggerGlitchBurst(0.85f, 0.28f);
                }
            }
        }

        private void TickStandbyHum(bool active)
        {
            if (Application.isBatchMode)
            {
                return;
            }

            if (active && standbyHumSource == null)
            {
                standbyHumSource = gameObject.AddComponent<AudioSource>();
                standbyHumSource.playOnAwake = false;
                standbyHumSource.loop = true;
                standbyHumSource.spatialBlend = 0f;
                standbyHumSource.volume = 0f;
                standbyHumClip = BuildStandbyHumClip();
                standbyHumSource.clip = standbyHumClip;
            }

            if (standbyHumSource == null)
            {
                return;
            }

            float targetVol = active ? 0.045f : 0f;
            if (active && !standbyHumSource.isPlaying)
            {
                standbyHumSource.Play();
            }

            standbyHumSource.volume = Mathf.MoveTowards(standbyHumSource.volume, targetVol, Time.unscaledDeltaTime * 0.12f);
            if (!active && standbyHumSource.volume <= 0.0001f && standbyHumSource.isPlaying)
            {
                standbyHumSource.Pause();
            }
        }

        private static AudioClip BuildStandbyHumClip()
        {
            const int rate = 44100;
            const float secs = 2.0f;
            int samples = Mathf.RoundToInt(rate * secs);
            float[] data = new float[samples];
            System.Random rng = new System.Random(19650414);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float hum = Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.45f
                          + Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.22f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.94f + white * 0.06f;
                data[i] = Mathf.Clamp(hum + lp * 0.6f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("CrtStandbyHum", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void Update()
        {
            if (Game == null)
            {
                return;
            }

            SyncFloorTransition();
            InputDeviceTracker.Tick();
            bool wantHum = Game.Flow.Phase == MatchPhase.ModeSelect && !StoryVideoOverlay.IsPlaying;
            TickStandbyHum(wantHum);
            if (!StoryVideoOverlay.IsPlaying && menuReveal < 1f)
            {
                menuReveal = Mathf.MoveTowards(menuReveal, 1f, Time.unscaledDeltaTime / 0.55f);
            }

            if (StoryVideoOverlay.BlocksInput)
            {
                if (StoryVideoOverlay.IsPlaying)
                {
                    StoryVideoOverlay.Tick();
                }

                return;
            }

            if (TryStartIntroVideo())
            {
                return;
            }

            // The archive has every key while it is open, and on the frame it closes.
            if (StoryArchive.IsOpen || StoryArchive.BlocksInput)
            {
                // Between floors the archive is ticked by GrayboxGame.UpdateIntermission and drawn by the HUD.
                if (StoryArchive.IsOpen && Game.Flow.Phase == MatchPhase.ModeSelect)
                {
                    StoryArchive.Tick(StoryArchive.ReadInput());
                }

                return;
            }

            MatchPhase phase = Game.Flow.Phase;
            Hint = "";
            if (phase != MatchPhase.Playing && !Game.IsPaused)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (Game.JustLeftIntermission)
            {
                return;
            }

            if (phase == MatchPhase.ModeSelect && !Game.SkipPreview)
            {
                BootIntroSplash.TryStart();
            }
            if (BootIntroSplash.IsPlaying)
            {
                return;
            }

            GamepadMenuInput.MenuNav nav = GamepadMenuInput.Read();

            if (phase == MatchPhase.ModeSelect)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Q) || nav.Cancel)
                {
                    Game.QuitGame();
                    return;
                }
            }

            if ((Input.GetKeyDown(KeyCode.Escape) || nav.Cancel) && (phase == MatchPhase.MapPreview || (phase == MatchPhase.Over && Game.OverAcceptsInput)))
            {
                Game.BackToMenu();
                return;
            }

            if (phase == MatchPhase.Over && Game.OverAcceptsInput && Input.GetKeyDown(KeyCode.Q))
            {
                Game.QuitGame();
                return;
            }

            switch (phase)
            {
                case MatchPhase.ModeSelect:
                    if (Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0))
                    {
                        Game.StartTutorial();
                    }
                    else if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
                    {
                        Game.SelectPlayers(1);
                    }
                    else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
                    {
                        Game.SelectPlayers(2);
                    }
                    else if (Input.GetKeyDown(KeyCode.D) || (menuIndex == 2 && (nav.Left || nav.Right)))
                    {
                        ToggleDifficulty();
                    }
                    else
                    {
                        HandleMenuKeys(nav);
                    }
                    break;

                case MatchPhase.MapPreview:
                    UpdatePreview(nav);
                    break;

                case MatchPhase.Over:
                    UpdateOver(nav);
                    break;
            }
        }

        private int overIndex;

        private void UpdateOver(GamepadMenuInput.MenuNav nav)
        {
            if (Input.GetKeyDown(KeyCode.UpArrow) || nav.Up)
            {
                overIndex = (overIndex + 2) % 3;
            }
            else if (Input.GetKeyDown(KeyCode.DownArrow) || nav.Down)
            {
                overIndex = (overIndex + 1) % 3;
            }

            bool confirm = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || nav.Confirm || PadPressedReady();
            if (confirm && Game.OverAcceptsInput)
            {
                if (overIndex == 0) Game.ResetRound();
                else if (overIndex == 1) Game.BackToMenu();
                else Game.QuitGame();
            }
        }

        /// <summary>A confirm press on the result screen counts only once <see cref="GrayboxGame.OverInputDelay"/> has passed, so a key held at the moment of death does nothing.</summary>
        internal void HandleOverConfirm(bool pressed)
        {
            if (pressed && Game.OverAcceptsInput)
            {
                Game.ResetRound();
            }
        }

        private void ToggleDifficulty()
        {
            if (Game.Run == null)
            {
                return;
            }

            Game.SetDifficulty(DifficultyCatalog.Next(Game.Run.Difficulty));
        }

        private PadSlotInput SecondPad => Game.Players.Count > 1 ? Game.Players[1].Controller.InputSource as PadSlotInput : null;

        private bool PadPressedReady()
        {
            PadSlotInput pad = SecondPad;
            return pad != null && pad.ReadyPressed();
        }

        private Vector3 prevMousePosition;
        private bool isDraggingMap;

        private void UpdatePreview(GamepadMenuInput.MenuNav nav)
        {
            MapView map = Game.Preview;
            if (map != null)
            {
                // Mouse drag: Left-click (0) or Right-click (1) drag
                if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))
                {
                    prevMousePosition = Input.mousePosition;
                    isDraggingMap = true;
                }
                else if (Input.GetMouseButtonUp(0) && Input.GetMouseButtonUp(1))
                {
                    isDraggingMap = false;
                }

                if (isDraggingMap && (Input.GetMouseButton(0) || Input.GetMouseButton(1)))
                {
                    Vector3 delta = Input.mousePosition - prevMousePosition;
                    prevMousePosition = Input.mousePosition;
                    float rotDelta = Mathf.Abs(delta.x) > 0.001f ? delta.x * 0.35f : Input.GetAxis("Mouse X") * 3f;
                    map.Rotate(rotDelta);
                }

                // Keyboard rotation: Left/Right arrows or A/D keys
                float rotKey = 0f;
                if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) rotKey += 1f;
                if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) rotKey -= 1f;
                if (Mathf.Abs(rotKey) > 0f)
                {
                    map.Rotate(rotKey * 75f * Time.unscaledDeltaTime);
                }

                // Zoom: Mouse scroll wheel or W/S / Up/Down keys
                float zoom = Input.mouseScrollDelta.y * 0.1f;
                if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) zoom += 0.5f * Time.unscaledDeltaTime;
                if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) zoom -= 0.5f * Time.unscaledDeltaTime;
                if (Mathf.Abs(zoom) > 0.0001f)
                {
                    map.Zoom(zoom);
                }

                if (Game.Flow.PlayerCount == 1 && UnityEngine.InputSystem.Gamepad.all.Count > 0)
                {
                    var pad1 = UnityEngine.InputSystem.Gamepad.all[0];
                    if (pad1 != null && pad1.added)
                    {
                        Vector2 rs = pad1.rightStick.ReadValue();
                        map.Rotate(rs.x * 110f * Time.unscaledDeltaTime);
                        map.Zoom(rs.y * 0.6f * Time.unscaledDeltaTime);
                    }
                }

                PadSlotInput pad = SecondPad;
                if (pad != null && pad.Pad != null)
                {
                    PlayerInputFrame look = pad.Read();
                    map.Rotate(look.LookX * 2f);
                    map.Zoom(look.LookY * 0.02f);
                }
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || (Game.Flow.PlayerCount == 1 && nav.Confirm))
            {
                Game.SetReady(0, !Game.Flow.ReadyOf(0));
            }

            PadSlotInput pad2 = SecondPad;
            if (Game.Flow.PlayerCount > 1)
            {
                if (pad2 != null && pad2.ReadyPressed())
                {
                    Game.SetReady(1, !Game.Flow.ReadyOf(1));
                }

                if (pad2 == null || pad2.Pad == null)
                {
                    Hint = "Connect a gamepad for player 2 (PS DualSense).";
                }
            }
        }

        private void EnsureStyles()
        {
            if (titleStyle != null)
            {
                return;
            }

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(26),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            subTitleStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(18),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.CyanAccent }
            };

            textStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(16),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.TextMuted }
            };

            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(20),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.TextWhite, background = TacticalUI.ButtonNormalTex },
                hover = { textColor = TacticalUI.CyanAccent, background = TacticalUI.ButtonHoverTex },
                active = { textColor = TacticalUI.GreenAccent, background = TacticalUI.ButtonActiveTex }
            };

            readyButtonStyle = new GUIStyle(GUI.skin.button)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(24),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.TextWhite, background = TacticalUI.ButtonNormalTex },
                hover = { textColor = TacticalUI.GreenAccent, background = TacticalUI.ButtonHoverTex },
                active = { textColor = TacticalUI.GoldAccent, background = TacticalUI.ButtonActiveTex }
            };

            badgeStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(16),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.TextWhite }
            };

            intelStyle = new GUIStyle(GUI.skin.label)
            {
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(16),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.CyanAccent },
                richText = true
            };
        }

        private void OnGUI()
        {
            if (Game == null)
            {
                return;
            }

            if (BootIntroSplash.IsPlaying)
            {
                return;
            }

            EnsureStyles();
            if (StoryVideoOverlay.IsPlaying)
            {
                StoryVideoOverlay.Draw();
                return;
            }

            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

            if (StoryArchive.IsOpen && Game.Flow.Phase == MatchPhase.ModeSelect)
            {
                StoryArchive.Draw();
                return;
            }

            switch (Game.Flow.Phase)
            {
                case MatchPhase.ModeSelect:
                    DrawModeSelect(cx);
                    break;
                case MatchPhase.MapPreview:
                    DrawPreview(cx);
                    break;
                case MatchPhase.Over:
                    DrawGameOver(cx, cy);
                    break;
            }
        }

        private const float ChromeInset = 14f;

        /// <summary>The menu is the same machine: body frame, scanlines, and a STANDBY line instead of a channel.</summary>
        private void DrawMenuChrome()
        {
            if (!CrtScreen.Enabled)
            {
                return;
            }

            Camera menuCamera = Game.MenuCamera;
            RetroIndustrialCameraEffect fx = menuCamera != null ? menuCamera.GetComponent<RetroIndustrialCameraEffect>() : null;
            CrtScreen tube = fx != null ? fx.Screen : null;

            int s = TacticalUI.Scale;
            Rect body = new Rect(ChromeInset, ChromeInset, Screen.width - ChromeInset * 2f, Screen.height - ChromeInset * 2f);
            TacticalUI.DrawDeviceFrame(body);
            if (!CrtScreen.SimplifiedFx)
            {
                TacticalUI.DrawScanlines(new Rect(0f, 0f, Screen.width, Screen.height));
            }

            if (tube != null && tube.Phase != CrtPowerPhase.On && tube.Phase != CrtPowerPhase.WarmUp)
            {
                return;
            }

            if (chromeLabelStyle == null)
            {
                chromeLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(13),
                    alignment = TextAnchor.MiddleLeft,
                    clipping = TextClipping.Overflow,
                    normal = { textColor = TacticalUI.ChromeText }
                };
            }

            float rowH = 16f * s;
            float rowY = body.y + 8f * s;
            Rect dot = new Rect(body.x + 8f * s, rowY + 4f * s, 8f * s, 8f * s);
            TacticalUI.DrawRecDot(dot, CrtHudRules.RecLit(Time.unscaledTime));
            GUI.Label(new Rect(dot.xMax + 6f * s, rowY, 220f * s, rowH), "REC  " + CrtHudRules.IdleTimecode, chromeLabelStyle);
            if (!CrtScreen.SimplifiedFx)
            {
                GUIStyle right = new GUIStyle(chromeLabelStyle) { alignment = TextAnchor.MiddleRight };
                GUI.Label(new Rect(body.xMax - 128f * s, rowY, 120f * s, rowH), "STANDBY", right);
                GUI.Label(new Rect(body.x + 8f * s, body.yMax - rowH - 6f * s, 140f * s, rowH), "VT-1965", chromeLabelStyle);
            }
        }

        private GUIStyle chromeLabelStyle;

        internal static readonly string[] MenuLabels =
        {
            "N-TAP-E", "// 終端待機 · 等待操作員 //", "單人潛入", "雙人協力", "難度", "切換", "離開",
            "單人：鍵盤與滑鼠獨自脫逃", "雙人：分割畫面（P1 鍵鼠，P2 遊戲手把）",
            "檔案庫", "包裹已收到", "新紀錄", "紙袋已拆", "校準測試帶"
        };

        private int menuIndex;
        private const int MenuItemCount = 6;

        /// <summary>The archive is open (or closed this very frame): the home page's other keys wait.</summary>
        internal static bool ArchiveOpen => StoryArchive.BlocksInput;

        /// <summary>Activates a home-page entry: 0 one player, 1 two players, 2 difficulty, 3 archive, 4 tutorial floor 0, 5 quit.</summary>
        internal void ActivateMenu(int index)
        {
            switch (index)
            {
                case 0: Game.SelectPlayers(1); break;
                case 1: Game.SelectPlayers(2); break;
                case 2: ToggleDifficulty(); break;
                case 3: StoryArchive.Open(); break;
                case 4: Game.StartTutorial(); break;
                default: Game.QuitGame(); break;
            }
        }

        private void HandleMenuKeys(GamepadMenuInput.MenuNav nav)
        {
            if (Input.GetKeyDown(KeyCode.UpArrow) || nav.Up) menuIndex = (menuIndex + MenuItemCount - 1) % MenuItemCount;
            else if (Input.GetKeyDown(KeyCode.DownArrow) || nav.Down) menuIndex = (menuIndex + 1) % MenuItemCount;
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || nav.Confirm) ActivateMenu(menuIndex);
        }

        /// <summary>Where the home page's parts sit (pure). Units of <c>s</c>: title 44 high, sub 24 at +46, rows 28 high from +86 at a pitch of 32, tips 18 high after them.</summary>
        internal struct MenuRects
        {
            public Rect Plate, Title, Sub;
            public Rect[] Rows, Tips;
        }

        internal static MenuRects MenuLayout(Rect screen, int items, int tips)
        {
            float s = TacticalUI.ScaleFor(screen.height);
            const float pad = 20f;
            float contentH = 82f + items * 34f + (tips > 0 ? 12f + tips * 18f : 4f);
            float plateW = Mathf.Min(420f * s, screen.width - 40f * s);
            float plateH = (contentH + 2f * pad) * s;
            Rect chrome = new Rect(screen.x + ChromeInset, screen.y + ChromeInset, screen.width - 2f * ChromeInset, screen.height - 2f * ChromeInset);

            // Left-aligned cinema terminal rail so 65% of the screen showcases the live 3D underground scene.
            float leftMargin = Mathf.Min(36f * s, Mathf.Max(8f * s, (chrome.width - plateW) * 0.5f));
            MenuRects r = new MenuRects();
            r.Plate = new Rect(chrome.x + leftMargin, chrome.center.y - plateH * 0.5f, plateW, plateH);
            float x = r.Plate.x + 18f * s;
            float innerW = plateW - 36f * s;
            float y = r.Plate.y + pad * s;
            r.Title = new Rect(x, y, innerW, 44f * s);
            r.Sub = new Rect(x, y + 44f * s, innerW, 22f * s);
            r.Rows = new Rect[items];
            for (int i = 0; i < items; i++)
            {
                r.Rows[i] = new Rect(x, y + (82f + i * 34f) * s, innerW, 28f * s);
            }

            float tipY = y + (82f + items * 34f + 12f) * s;
            r.Tips = new Rect[tips];
            for (int i = 0; i < tips; i++)
            {
                r.Tips[i] = new Rect(x, tipY + i * 18f * s, innerW, 18f * s);
            }

            return r;
        }

        private void DrawModeSelect(float cx)
        {
            DrawMenuChrome();

            Color old = GUI.color;
            GUIStyle title = TacticalUI.MakeStyle(4, TacticalUI.Phosphor, TextAnchor.MiddleLeft);
            GUIStyle sub = TacticalUI.MakeStyle(1, TacticalUI.TextMuted, TextAnchor.MiddleLeft);
            GUIStyle tip = TacticalUI.MakeStyle(1, TacticalUI.TextMuted, TextAnchor.MiddleLeft);
            int s = TacticalUI.Scale;

            string diffLabel = "";
            if (Game.Run != null)
            {
                DifficultyDefinition d = Game.Run.Difficulty;
                diffLabel = "難度 · " + d.Name;
            }

            int unread = StoryBox.UnreadCount;
            string archive = unread > 0 ? "檔案庫  ● " + unread : "檔案庫";
            string[] items = { "單人潛入", "雙人協力", diffLabel, archive, "校準測試帶", "離開" };
            string navTip = InputDeviceTracker.UsingGamepad ? "↑↓ 選擇 · 確認" : "↑↓ 選擇 · Enter 確認";
            string[] tips = { navTip };

            MenuRects r = MenuLayout(new Rect(0f, 0f, Screen.width, Screen.height), items.Length, tips.Length);

            // Subtle translucent dark glass wash over live 3D CCTV feed (no heavy opaque box)
            GUI.color = new Color(0.006f, 0.011f, 0.016f, 0.36f * menuReveal);
            GUI.DrawTexture(r.Plate, TacticalUI.WhiteTexture);
            GUI.color = new Color(TacticalUI.Phosphor.r, TacticalUI.Phosphor.g, TacticalUI.Phosphor.b, 0.42f * menuReveal);
            GUI.DrawTexture(new Rect(r.Plate.x, r.Plate.y, 2f * s, r.Plate.height), TacticalUI.WhiteTexture);

            // Drop shadow + crisp phosphor title
            GUIStyle titleShadow = TacticalUI.MakeStyle(4, new Color(0f, 0f, 0f, 0.75f), TextAnchor.MiddleLeft);
            GUI.color = new Color(1f, 1f, 1f, menuReveal);
            GUI.Label(new Rect(r.Title.x + 2f * s, r.Title.y + 2f * s, r.Title.width, r.Title.height), "N-TAP-E", titleShadow);
            GUI.Label(r.Title, "N-TAP-E", title);

            // Story-authentic redacted facility stamp (solid black bar, per Story Bible §3) + standby tag
            float redactW = 24f * s;
            float redactH = Mathf.Max(10f * s, r.Sub.height * 0.52f);
            float redactY = r.Sub.y + (r.Sub.height - redactH) * 0.5f;
            GUI.color = new Color(0.01f, 0.01f, 0.01f, 0.92f * menuReveal);
            GUI.DrawTexture(new Rect(r.Sub.x, redactY, redactW, redactH), TacticalUI.WhiteTexture);
            GUI.color = new Color(1f, 1f, 1f, menuReveal);
            GUI.Label(new Rect(r.Sub.x + redactW + 6f * s, r.Sub.y, r.Sub.width - redactW - 6f * s, r.Sub.height), "地質地震觀測所  //  REEL STANDBY", sub);

            Event e = Event.current;
            Color selectedTextColor = new Color(0.86f, 1.0f, 0.93f, 1f);
            Color idleTextColor = new Color(TacticalUI.Phosphor.r, TacticalUI.Phosphor.g, TacticalUI.Phosphor.b, 0.78f);
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].Length == 0) continue;
                Rect row = r.Rows[i];
                if (e != null && e.type == EventType.MouseMove && row.Contains(e.mousePosition)) menuIndex = i;
                bool selected = menuIndex == i || (e != null && row.Contains(e.mousePosition));
                if (selected)
                {
                    // Sleek CRT OSD selection: translucent phosphor wash + left bar + thin underline
                    GUI.color = new Color(TacticalUI.Phosphor.r, TacticalUI.Phosphor.g, TacticalUI.Phosphor.b, 0.16f * menuReveal);
                    GUI.DrawTexture(row, TacticalUI.WhiteTexture);
                    GUI.color = new Color(TacticalUI.Phosphor.r, TacticalUI.Phosphor.g, TacticalUI.Phosphor.b, 0.90f * menuReveal);
                    GUI.DrawTexture(new Rect(row.x, row.y, 3f * s, row.height), TacticalUI.WhiteTexture);
                    GUI.color = new Color(TacticalUI.Phosphor.r, TacticalUI.Phosphor.g, TacticalUI.Phosphor.b, 0.45f * menuReveal);
                    GUI.DrawTexture(new Rect(row.x, row.yMax - 1f * s, row.width, 1f * s), TacticalUI.WhiteTexture);
                    GUI.color = new Color(1f, 1f, 1f, menuReveal);
                }
                GUIStyle st = TacticalUI.MakeStyle(2, selected ? selectedTextColor : idleTextColor, TextAnchor.MiddleLeft);
                GUI.Label(new Rect(row.x + 10f * s, row.y, row.width - 18f * s, row.height), (selected ? "▸ " : "  ") + items[i], st);
                if (e != null && e.type == EventType.MouseDown && row.Contains(e.mousePosition))
                {
                    e.Use();
                    menuIndex = i;
                    ActivateMenu(i);
                    GUI.color = old;
                    return;
                }
            }

            for (int i = 0; i < tips.Length; i++)
            {
                GUI.Label(r.Tips[i], tips[i], tip);
            }
            GUI.color = old;
        }

        private void DrawPreview(float cx)
        {
            int s = TacticalUI.Scale;
            float inset = (ChromeInset + 8f) * s;
            float fieldW = Screen.width - inset * 2f;
            DrawMenuChrome();

            // Only show the top recon header & 4 intel badges when the overhead map preview is explicitly enabled.
            // In unmapped CCTV deployment mode, leave the upper 80% of the CRT viewport completely clear.
            float storyY = ChromeInset + 36f * s;
            if (GrayboxGame.RevealMapInPreview)
            {
                float topY = ChromeInset + 30f * s;
                float titleH = TacticalUI.LegacyFontSize(26) + 10f * s;
                GUI.Label(new Rect(inset, topY, fieldW, titleH), "迷宮戰術偵察與撤離準備 // TACTICAL RECON", titleStyle);
                float hintH = 18f * s;
                string previewHint = InputDeviceTracker.UsingGamepad
                    ? "右搖桿旋轉／縮放 · " + InputDeviceTracker.CancelLabel() + " 返回"
                    : "滑鼠拖曳 / [A][D] 旋轉 · 滾輪 / [W][S] 縮放 · [Esc] 返回";
                GUI.Label(new Rect(inset, topY + titleH + 2f * s, fieldW, hintH), previewHint, TacticalUI.MakeStyle(1, TacticalUI.TextMuted, TextAnchor.MiddleCenter));

                var intel = Game.Run?.Intel;
                float badgeY = topY + titleH + hintH + 14f * s;
                float badgeGap = 12f * s;
                float badgeWidth = Mathf.Min(260f * s, (fieldW - 3f * badgeGap) / 4f);
                float badgeHeight = 30f * s;
                float totalBadgesWidth = 4 * badgeWidth + 3 * badgeGap;
                float badgeStartX = cx - totalBadgesWidth * 0.5f;

                bool exitUnlocked = intel != null && intel.RevealExit;
                TacticalUI.DrawBadge(
                    new Rect(badgeStartX, badgeY, badgeWidth, badgeHeight),
                    exitUnlocked ? "撤離點：已定位" : "撤離點：未探知",
                    exitUnlocked ? TacticalUI.GreenAccent : TacticalUI.TextMuted,
                    exitUnlocked ? new Color(0.05f, 0.22f, 0.12f, 0.9f) : TacticalUI.BgCard,
                    exitUnlocked ? TacticalUI.GreenAccent : TacticalUI.BorderSubtle,
                    badgeStyle);

                bool pickupUnlocked = intel != null && intel.RevealPickups;
                TacticalUI.DrawBadge(
                    new Rect(badgeStartX + badgeWidth + badgeGap, badgeY, badgeWidth, badgeHeight),
                    pickupUnlocked ? "補給品：已標記" : "補給品：盲區",
                    pickupUnlocked ? TacticalUI.GoldAccent : TacticalUI.TextMuted,
                    pickupUnlocked ? new Color(0.22f, 0.18f, 0.05f, 0.9f) : TacticalUI.BgCard,
                    pickupUnlocked ? TacticalUI.GoldAccent : TacticalUI.BorderSubtle,
                    badgeStyle);

                bool oniUnlocked = intel != null && intel.RevealOnis;
                TacticalUI.DrawBadge(
                    new Rect(badgeStartX + 2 * (badgeWidth + badgeGap), badgeY, badgeWidth, badgeHeight),
                    oniUnlocked ? "魔王熱源：追蹤中" : "魔王熱源：未掌握",
                    oniUnlocked ? TacticalUI.RedAccent : TacticalUI.TextMuted,
                    oniUnlocked ? new Color(0.24f, 0.06f, 0.06f, 0.9f) : TacticalUI.BgCard,
                    oniUnlocked ? TacticalUI.RedAccent : TacticalUI.BorderSubtle,
                    badgeStyle);

                bool hazardUnlocked = intel != null && intel.RevealHazards;
                TacticalUI.DrawBadge(
                    new Rect(badgeStartX + 3 * (badgeWidth + badgeGap), badgeY, badgeWidth, badgeHeight),
                    hazardUnlocked ? "尖刺：測繪完成" : "尖刺：未知",
                    hazardUnlocked ? TacticalUI.AmberAccent : TacticalUI.TextMuted,
                    hazardUnlocked ? new Color(0.22f, 0.14f, 0.04f, 0.9f) : TacticalUI.BgCard,
                    hazardUnlocked ? TacticalUI.AmberAccent : TacticalUI.BorderSubtle,
                    badgeStyle);

                storyY = badgeY + badgeHeight + 10f * s;
            }

            // The story's one line (a box that arrived), subtle when present.
            StoryArchive.DrawFlash(new Rect(inset, storyY, fieldW, 22f * s), StoryScreen.Preview, 2);

            // Bottom readiness deck
            int playerCount = Game.Flow.PlayerCount;
            float rowH = 22f * s;
            float bottomDeckWidth = Mathf.Min(560f * s, fieldW);
            float backHintH = GrayboxGame.RevealMapInPreview ? 0f : 16f * s;
            float bottomDeckHeight = rowH * (playerCount + (string.IsNullOrEmpty(Hint) ? 0 : 1)) + 56f * s + backHintH;
            float bottomDeckX = cx - bottomDeckWidth * 0.5f;
            float bottomDeckY = Screen.height - bottomDeckHeight - inset - 10f * s;
            TacticalUI.DrawGlassPanel(new Rect(bottomDeckX, bottomDeckY, bottomDeckWidth, bottomDeckHeight), TacticalUI.BgDark, TacticalUI.PhosphorDim, 1.5f);

            float statusY = bottomDeckY + 8f * s;
            for (int i = 0; i < playerCount; i++)
            {
                bool isReady = Game.Flow.ReadyOf(i);
                string pTag = i == 0
                    ? (InputDeviceTracker.UsingGamepad && playerCount == 1 ? "P1 手把 " + InputDeviceTracker.ConfirmLabel() : "P1 鍵鼠 [Enter]")
                    : "P2 手把 " + GamepadBindingProfile.ButtonLabel(GamepadButtonId.South, InputDeviceTracker.Profile.GlyphStyle);
                string statusText = pTag + " : " + (isReady ? "已就緒" : "等待準備");
                Color old = textStyle.normal.textColor;
                textStyle.normal.textColor = isReady ? TacticalUI.Phosphor : TacticalUI.TextMuted;
                GUI.Label(new Rect(bottomDeckX, statusY + i * rowH, bottomDeckWidth, rowH), statusText, textStyle);
                textStyle.normal.textColor = old;
            }

            float hintRows = playerCount;
            if (!string.IsNullOrEmpty(Hint))
            {
                Color old = textStyle.normal.textColor;
                textStyle.normal.textColor = TacticalUI.AmberAccent;
                GUI.Label(new Rect(bottomDeckX, statusY + hintRows * rowH, bottomDeckWidth, rowH), Hint, textStyle);
                textStyle.normal.textColor = old;
                hintRows += 1f;
            }

            // Ready / deploy button
            bool p1Ready = Game.Flow.ReadyOf(0);
            string btnText = p1Ready ? "已就緒（點選取消）" : (InputDeviceTracker.UsingGamepad && playerCount == 1 ? "出發 " + InputDeviceTracker.ConfirmLabel() : "出發 [Space / Enter]");
            float btnW = Mathf.Min(360f * s, bottomDeckWidth - 24f * s);
            Rect readyBtnRect = new Rect(cx - btnW * 0.5f, statusY + hintRows * rowH + 6f * s, btnW, 32f * s);
            if (GUI.Button(readyBtnRect, btnText, readyButtonStyle))
            {
                Game.SetReady(0, !Game.Flow.ReadyOf(0));
            }

            if (!GrayboxGame.RevealMapInPreview)
            {
                string backHint = InputDeviceTracker.UsingGamepad
                    ? InputDeviceTracker.CancelLabel() + " 返回"
                    : "[Esc] 返回";
                GUI.Label(
                    new Rect(bottomDeckX, readyBtnRect.yMax + 4f * s, bottomDeckWidth, backHintH),
                    backHint,
                    TacticalUI.MakeStyle(1, TacticalUI.TextMuted, TextAnchor.MiddleCenter));
            }
        }

        internal static readonly string[] DefeatLabels =
        {
            "操作員失聯", "CAUGHT BY", "FLOOR", "用時", "探索房間", "被抓住", "掙脫", "評級",
            "重新連線", "回首頁", "離開", "Enter", "Esc", "Q", "新紀錄", "首頁", "檔案庫"
        };

        /// <summary>The single-player defeat screen: what ended the run and how the floor went.</summary>
        private void DrawDefeat(float cx, float cy)
        {
            int s = TacticalUI.Scale;
            Color old = GUI.color;
            GUI.color = new Color(0.01f, 0.05f, 0.04f, 0.96f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), TacticalUI.WhiteTexture);
            GUI.color = old;
            TacticalUI.DrawDeviceFrame(new Rect(ChromeInset, ChromeInset, Screen.width - ChromeInset * 2f, Screen.height - ChromeInset * 2f));

            GUIStyle big = TacticalUI.MakeStyle(4, TacticalUI.Danger, TextAnchor.MiddleCenter);
            GUIStyle mid = TacticalUI.MakeStyle(2, TacticalUI.Phosphor, TextAnchor.MiddleLeft);
            GUIStyle midRight = TacticalUI.MakeStyle(2, TacticalUI.Phosphor, TextAnchor.MiddleRight);
            GUIStyle dim = TacticalUI.MakeStyle(2, TacticalUI.TextMuted, TextAnchor.MiddleCenter);

            float lh = 30f * s;
            float top = cy - lh * 6.5f;
            GUI.Label(new Rect(0f, top, Screen.width, 50f * s), "操作員失聯", big);

            int floor = Game.Run != null ? Game.Run.CurrentFloor : 1;
            string cause = Game.DefeatCause ?? "";
            string causeLine = cause.Contains("爬不起來") || cause.Contains("太累") || cause.Contains("太重")
                ? cause
                : "CAUGHT BY " + cause.ToUpperInvariant();
            GUI.Label(new Rect(0f, top + 52f * s, Screen.width, lh), causeLine + "  ·  FLOOR " + floor.ToString("00"), dim);

            float w = Mathf.Min(520f * s, Screen.width - 80f);
            float x = cx - w * 0.5f;
            float y = top + 52f * s + lh * 1.8f;
            int rooms = Game.Map != null ? Game.Map.RoomCount : 0;
            string[] labels = { "用時", "探索房間", "被抓住", "評級" };
            string[] values =
            {
                CrtHudRules.Timecode(Game.Stats.Seconds),
                Game.Stats.RoomsEntered + (rooms > 0 ? " / " + rooms : ""),
                Game.Stats.Grabs + "（掙脫 " + Game.Stats.Escapes + "）",
                "--"
            };
            TacticalUI.DrawGlassPanel(new Rect(x - 12f * s, y - 6f * s, w + 24f * s, lh * 4f + 12f * s), TacticalUI.BgDark, TacticalUI.PhosphorDim);
            for (int i = 0; i < labels.Length; i++)
            {
                GUI.Label(new Rect(x, y + i * lh, w * 0.5f, lh), labels[i], mid);
                GUI.Label(new Rect(x + w * 0.5f, y + i * lh, w * 0.5f, lh), values[i], midRight);
            }

            // The story's one line (a fragment that came with this death), between the stats and the options.
            StoryArchive.DrawFlash(new Rect(0f, y + lh * 4f + 8f * s, Screen.width, 30f * s), StoryScreen.Defeat, 2);

            // Options: highlight bar on the hovered or selected one; the keys and gamepad work too (after the input delay).
            string[] opts =
            {
                "重新連線 " + InputDeviceTracker.ConfirmLabel(),
                "回首頁 " + InputDeviceTracker.CancelLabel(),
                "離開" + (InputDeviceTracker.UsingGamepad ? "" : " [Q]")
            };
            Event e = Event.current;
            bool live = Game.OverAcceptsInput;
            float oy = y + lh * 4f + 40f * s;
            for (int i = 0; i < opts.Length; i++)
            {
                Rect row = new Rect(x, oy + i * lh * 1.4f, w, lh * 1.3f);
                if (live && e != null && e.type == EventType.MouseMove && row.Contains(e.mousePosition))
                {
                    overIndex = i;
                }
                bool hover = live && (overIndex == i || (e != null && row.Contains(e.mousePosition)));
                if (hover)
                {
                    old = GUI.color;
                    GUI.color = TacticalUI.Phosphor;
                    GUI.DrawTexture(row, TacticalUI.WhiteTexture);
                    GUI.color = old;
                }
                GUIStyle st = TacticalUI.MakeStyle(2, hover ? new Color(0.01f, 0.05f, 0.04f, 1f) : (live ? TacticalUI.Phosphor : TacticalUI.PhosphorDim), TextAnchor.MiddleLeft);
                GUI.Label(new Rect(row.x + 8f * s, row.y, row.width, row.height), (hover ? "> " : "  ") + opts[i], st);
                if (live && e != null && e.type == EventType.MouseDown && row.Contains(e.mousePosition))
                {
                    e.Use();
                    if (i == 0) Game.ResetRound();
                    else if (i == 1) Game.BackToMenu();
                    else Game.QuitGame();
                    return;
                }
            }
        }

        private void DrawGameOver(float cx, float cy)
        {
            if (Game.Players.Count == 1 && Game.RoundOver && Game.Run != null && !Game.Message.Contains("ESCAPED"))
            {
                DrawDefeat(cx, cy);
                return;
            }

            // Dark Overlay
            Color old = GUI.color;
            GUI.color = new Color(0.02f, 0.04f, 0.07f, 0.88f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), TacticalUI.WhiteTexture);
            GUI.color = old;

            // Result Title
            bool won = Game.Message.Contains("PERFECT") || Game.Message.Contains("ESCAPED") || Game.Message.Contains("CLEARED");
            Color titleColor = won ? TacticalUI.GreenAccent : TacticalUI.RedAccent;

            Color oldTitleColor = titleStyle.normal.textColor;
            titleStyle.normal.textColor = titleColor;
            GUI.Label(new Rect(cx - 450f, cy - 110f, 900f, 64f), Game.Message, titleStyle);
            titleStyle.normal.textColor = oldTitleColor;

            if (Game.Run != null)
            {
                string floorSummary = "當前進度: 第 " + Game.Run.CurrentFloor + " 層  |  最高生存紀錄: 第 " + Game.Run.HighestFloor + " 層";
                GUI.Label(new Rect(cx - 400f, cy - 42f, 800f, 30f), floorSummary, subTitleStyle);
            }

            // Big Restart Action Button
            Rect restartBtnRect = new Rect(cx - 170f, cy + 20f, 340f, 62f);
            if (GUI.Button(restartBtnRect, "再次出發 (Enter / Space)", readyButtonStyle))
            {
                Game.ResetRound();
            }

            // Return to Menu & Quit Buttons
            float actionBtnW = 200f;
            float actionBtnH = 48f;
            float actionGap = 20f;
            float startActionX = cx - actionBtnW - actionGap * 0.5f;
            float actionY = cy + 96f;

            Rect menuBtnRect = new Rect(startActionX, actionY, actionBtnW, actionBtnH);
            if (GUI.Button(menuBtnRect, "返回主選單 (Esc)", buttonStyle))
            {
                Game.BackToMenu();
            }

            Rect quitOverRect = new Rect(startActionX + actionBtnW + actionGap, actionY, actionBtnW, actionBtnH);
            Event currentEvent = Event.current;
            bool quitClicked = GUI.Button(quitOverRect, "退出遊戲 (Q)", buttonStyle) ||
                (currentEvent != null && currentEvent.type == EventType.MouseDown && quitOverRect.Contains(currentEvent.mousePosition));

            if (quitClicked)
            {
                Game.QuitGame();
            }
        }
    }
}
