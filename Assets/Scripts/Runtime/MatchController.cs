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

        private void Update()
        {
            if (Game == null)
            {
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

            if (phase == MatchPhase.ModeSelect)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Q))
                {
                    Game.QuitGame();
                    return;
                }
            }

            if (Input.GetKeyDown(KeyCode.Escape) && (phase == MatchPhase.MapPreview || phase == MatchPhase.Over))
            {
                Game.BackToMenu();
                return;
            }

            if (phase == MatchPhase.Over && Input.GetKeyDown(KeyCode.Q))
            {
                Game.QuitGame();
                return;
            }

            switch (phase)
            {
                case MatchPhase.ModeSelect:
                    if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
                    {
                        Game.SelectPlayers(1);
                    }
                    else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
                    {
                        Game.SelectPlayers(2);
                    }
                    else if (Input.GetKeyDown(KeyCode.D))
                    {
                        ToggleDifficulty();
                    }
                    break;

                case MatchPhase.MapPreview:
                    UpdatePreview();
                    break;

                case MatchPhase.Over:
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || PadPressedReady())
                    {
                        Game.ResetRound();
                    }
                    break;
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

        private void UpdatePreview()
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

                PadSlotInput pad = SecondPad;
                if (pad != null && pad.Pad != null)
                {
                    PlayerInputFrame look = pad.Read();
                    map.Rotate(look.LookX * 2f);
                    map.Zoom(look.LookY * 0.02f);
                }
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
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
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(42),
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
                font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(17),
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

            EnsureStyles();
            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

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

            float rowY = body.y + 12f;
            Rect dot = new Rect(body.x + 14f, rowY + 5f, 8f, 8f);
            TacticalUI.DrawRecDot(dot, CrtHudRules.RecLit(Time.unscaledTime));
            GUI.Label(new Rect(dot.xMax + 6f, rowY, 220f, 18f), "REC  " + CrtHudRules.IdleTimecode, chromeLabelStyle);
            if (!CrtScreen.SimplifiedFx)
            {
                GUI.Label(new Rect(body.xMax - 110f, rowY, 100f, 18f), "STANDBY", chromeLabelStyle);
                GUI.Label(new Rect(body.x + 14f, body.yMax - 36f, 90f, 18f), "VT-1965", chromeLabelStyle);
            }
        }

        private GUIStyle chromeLabelStyle;

        private void DrawModeSelect(float cx)
        {
            DrawMenuChrome();

            // Title Header Banner
            float topY = 28f;
            GUI.Label(new Rect(cx - 400f, topY, 800f, 52f), "HIDE - N - SEEK", titleStyle);
            GUI.Label(new Rect(cx - 400f, topY + 52f, 800f, 28f), "// 蜂巢維生迷宮 · 生存撤離戰 // HONEYCOMB PROTOCOL", subTitleStyle);
            GUI.Label(new Rect(cx - 400f, topY + 78f, 800f, 24f), "// 終端待機 · 等待操作員 //", textStyle);

            // Bottom Mode Select Deck
            float deckWidth = Mathf.Min(820f, Screen.width - 40f);
            float deckHeight = 265f;
            float deckX = cx - deckWidth * 0.5f;
            float deckY = Screen.height - deckHeight - 20f;

            TacticalUI.DrawGlassPanel(new Rect(deckX, deckY, deckWidth, deckHeight), TacticalUI.BgDark, TacticalUI.BorderSubtle, 1.5f);

            float btnWidth = (deckWidth - 60f) * 0.5f;
            float btnHeight = 70f;
            float btnY = deckY + 18f;

            // 1 Player Button
            Rect p1Rect = new Rect(deckX + 20f, btnY, btnWidth, btnHeight);
            if (GUI.Button(p1Rect, "【 1 】 單人潛入行動 (1)", buttonStyle))
            {
                Game.SelectPlayers(1);
            }

            // 2 Players Button
            Rect p2Rect = new Rect(deckX + 40f + btnWidth, btnY, btnWidth, btnHeight);
            if (GUI.Button(p2Rect, "【 2 】 雙人協力作戰 (2)", buttonStyle))
            {
                Game.SelectPlayers(2);
            }

            // Explanatory Tips
            float tipY = btnY + btnHeight + 10f;
            GUI.Label(
                new Rect(deckX, tipY, deckWidth, 24f),
                "單人模式: 鍵盤 + 滑鼠 獨自脫逃  |  雙人模式: 分割畫面 (P1 鍵鼠 + P2 遊戲手把)",
                textStyle
            );

            // Difficulty for the whole run (DifficultyCatalog); locked once play begins.
            float diffY = tipY + 30f;
            if (Game.Run != null)
            {
                DifficultyDefinition difficulty = Game.Run.Difficulty;
                Rect diffRect = new Rect(cx - 300f, diffY, 600f, 44f);
                string diffLabel = "難度：" + difficulty.Name + "（" + difficulty.Summary + "）· 切換 [D]";
                if (GUI.Button(diffRect, diffLabel, buttonStyle))
                {
                    ToggleDifficulty();
                }
            }

            // Quit Button at bottom
            float quitW = 280f;
            float quitH = 40f;
            Rect quitRect = new Rect(cx - quitW * 0.5f, diffY + 56f, quitW, quitH);
            Event currentEvent = Event.current;
            bool quitClicked = GUI.Button(quitRect, "退出遊戲 QUIT (Esc / Q)", buttonStyle) ||
                (currentEvent != null && currentEvent.type == EventType.MouseDown && quitRect.Contains(currentEvent.mousePosition));

            if (quitClicked)
            {
                Game.QuitGame();
            }
        }

        private void DrawPreview(float cx)
        {
            // Top Briefing Header
            float topY = 16f;
            GUI.Label(new Rect(cx - 450f, topY, 900f, 44f), "迷宮戰術偵察與撤離準備 // TACTICAL RECON", titleStyle);
            GUI.Label(new Rect(cx - 450f, topY + 46f, 900f, 24f), "滑鼠拖曳 / [A][D] 旋轉視角 · 滾輪 / [W][S] 縮放 · [Esc] 返回主選單", textStyle);

            // Tactical Recon Deck (4 Badges)
            var intel = Game.Run?.Intel;
            float badgeY = topY + 76f;
            float badgeWidth = 240f;
            float badgeHeight = 46f;
            float badgeGap = 16f;
            float totalBadgesWidth = 4 * badgeWidth + 3 * badgeGap;
            float badgeStartX = cx - totalBadgesWidth * 0.5f;

            // Exit Badge
            bool exitUnlocked = intel != null && intel.RevealExit;
            Rect exitRect = new Rect(badgeStartX, badgeY, badgeWidth, badgeHeight);
            TacticalUI.DrawBadge(
                exitRect,
                exitUnlocked ? "◎ 撤離點: 已定位" : "◎ 撤離點: 未探知",
                exitUnlocked ? TacticalUI.GreenAccent : TacticalUI.TextMuted,
                exitUnlocked ? new Color(0.05f, 0.22f, 0.12f, 0.9f) : TacticalUI.BgCard,
                exitUnlocked ? TacticalUI.GreenAccent : TacticalUI.BorderSubtle,
                badgeStyle
            );

            // Pickup Badge
            bool pickupUnlocked = intel != null && intel.RevealPickups;
            Rect pickupRect = new Rect(badgeStartX + badgeWidth + badgeGap, badgeY, badgeWidth, badgeHeight);
            TacticalUI.DrawBadge(
                pickupRect,
                pickupUnlocked ? "◆ 補給品: 標記完畢" : "◆ 補給品: 盲區",
                pickupUnlocked ? TacticalUI.GoldAccent : TacticalUI.TextMuted,
                pickupUnlocked ? new Color(0.22f, 0.18f, 0.05f, 0.9f) : TacticalUI.BgCard,
                pickupUnlocked ? TacticalUI.GoldAccent : TacticalUI.BorderSubtle,
                badgeStyle
            );

            // Oni Badge
            bool oniUnlocked = intel != null && intel.RevealOnis;
            Rect oniRect = new Rect(badgeStartX + 2 * (badgeWidth + badgeGap), badgeY, badgeWidth, badgeHeight);
            TacticalUI.DrawBadge(
                oniRect,
                oniUnlocked ? "鬼怪熱源: 追蹤中" : "鬼怪熱源: 未掌握",
                oniUnlocked ? TacticalUI.RedAccent : TacticalUI.TextMuted,
                oniUnlocked ? new Color(0.24f, 0.06f, 0.06f, 0.9f) : TacticalUI.BgCard,
                oniUnlocked ? TacticalUI.RedAccent : TacticalUI.BorderSubtle,
                badgeStyle
            );

            // Hazard Badge
            bool hazardUnlocked = intel != null && intel.RevealHazards;
            Rect hazardRect = new Rect(badgeStartX + 3 * (badgeWidth + badgeGap), badgeY, badgeWidth, badgeHeight);
            TacticalUI.DrawBadge(
                hazardRect,
                hazardUnlocked ? "尖刺陷阱: 測繪完成" : "尖刺區域: 未知",
                hazardUnlocked ? TacticalUI.AmberAccent : TacticalUI.TextMuted,
                hazardUnlocked ? new Color(0.22f, 0.14f, 0.04f, 0.9f) : TacticalUI.BgCard,
                hazardUnlocked ? TacticalUI.AmberAccent : TacticalUI.BorderSubtle,
                badgeStyle
            );

            // Bottom Readiness Deck
            float bottomDeckWidth = Mathf.Min(740f, Screen.width - 40f);
            float bottomDeckHeight = 165f;
            float bottomDeckX = cx - bottomDeckWidth * 0.5f;
            float bottomDeckY = Screen.height - bottomDeckHeight - 20f;

            TacticalUI.DrawGlassPanel(new Rect(bottomDeckX, bottomDeckY, bottomDeckWidth, bottomDeckHeight), TacticalUI.BgDark, TacticalUI.BorderSubtle, 1.5f);

            // Player Ready Statuses
            int playerCount = Game.Flow.PlayerCount;
            float statusY = bottomDeckY + 16f;
            for (int i = 0; i < playerCount; i++)
            {
                bool isReady = Game.Flow.ReadyOf(i);
                string pTag = i == 0 ? "P1 COMMANDER (鍵鼠 [Enter])" : "P2 OPERATIVE (手把 [X])";
                string statusText = pTag + " : " + (isReady ? "【 OK 已就緒 READY 】" : "【 等待準備 NOT READY 】");
                Color statusColor = isReady ? TacticalUI.GreenAccent : new Color(0.9f, 0.75f, 0.3f);

                Color old = textStyle.normal.textColor;
                textStyle.normal.textColor = statusColor;
                GUI.Label(new Rect(bottomDeckX, statusY + i * 28f, bottomDeckWidth, 26f), statusText, textStyle);
                textStyle.normal.textColor = old;
            }

            if (!string.IsNullOrEmpty(Hint))
            {
                Color old = textStyle.normal.textColor;
                textStyle.normal.textColor = TacticalUI.AmberAccent;
                GUI.Label(new Rect(bottomDeckX, statusY + 58f, bottomDeckWidth, 26f), "" + Hint, textStyle);
                textStyle.normal.textColor = old;
            }

            // Big Prominent Ready / Deploy Action Button
            bool p1Ready = Game.Flow.ReadyOf(0);
            string btnText = p1Ready ? "OK 已就緒 (點選取消準備)" : "出發準備 (Space / Enter)";
            Rect readyBtnRect = new Rect(cx - 190f, bottomDeckY + 84f, 380f, 66f);

            if (GUI.Button(readyBtnRect, btnText, readyButtonStyle))
            {
                Game.SetReady(0, !Game.Flow.ReadyOf(0));
            }
        }

        private void DrawGameOver(float cx, float cy)
        {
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
