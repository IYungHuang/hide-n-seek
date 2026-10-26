using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// In-game heads up display, player health and pressure status, tactical item slot, and perk draft UI.
    /// Modern tactical sci-fi styling with large high-contrast health pips, readable fonts, and responsive layout.
    /// </summary>
    public class GrayboxHUD : MonoBehaviour
    {
        public GrayboxGame Game;

        private GUIStyle headerStyle;
        private GUIStyle badgeStyle;
        private GUIStyle labelStyle;
        private GUIStyle hpValueStyle;
        private GUIStyle staminaValueStyle;
        private GUIStyle miniLabelStyle;
        private GUIStyle miniValueStyle;
        private GUIStyle miniKeyHintStyle;
        private GUIStyle slotTagStyle;
        private GUIStyle slotKeyStyle;
        private GUIStyle slotActiveTextStyle;
        private GUIStyle slotEmptyTextStyle;
        private GUIStyle smallStyle;
        private GUIStyle warningStyle;
        private GUIStyle messageStyle;
        private GUIStyle pauseTitleStyle;
        private GUIStyle pauseTextStyle;
        private GUIStyle cardTitleStyle;
        private GUIStyle cardDescStyle;
        private GUIStyle cardButtonStyle;
        private GUIStyle pauseButtonStyle;

        private void EnsureStyles()
        {
            if (labelStyle != null)
            {
                return;
            }

            headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.CyanAccent }
            };

            badgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.CyanAccent }
            };

            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            hpValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.GreenAccent }
            };

            staminaValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.CyanAccent }
            };

            miniLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextMuted }
            };

            miniValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            miniKeyHintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleRight,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextMuted }
            };

            slotTagStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.CyanAccent }
            };

            slotKeyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleRight,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextMuted }
            };

            slotActiveTextStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            slotEmptyTextStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextMuted }
            };

            smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextMuted }
            };

            warningStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 30,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.RedAccent }
            };

            messageStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            pauseTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 48,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            pauseTextStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextMuted }
            };

            cardTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.GoldAccent }
            };

            cardDescStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                wordWrap = true,
                alignment = TextAnchor.UpperCenter,
                normal = { textColor = TacticalUI.TextWhite }
            };

            cardButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.TextWhite, background = TacticalUI.ButtonNormalTex },
                hover = { textColor = TacticalUI.GoldAccent, background = TacticalUI.ButtonHoverTex },
                active = { textColor = TacticalUI.GreenAccent, background = TacticalUI.ButtonActiveTex }
            };

            pauseButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.TextWhite, background = TacticalUI.ButtonNormalTex },
                hover = { textColor = TacticalUI.CyanAccent, background = TacticalUI.ButtonHoverTex },
                active = { textColor = TacticalUI.GreenAccent, background = TacticalUI.ButtonActiveTex }
            };
        }

        private const float PanelWidth = 470f;
        private const float PanelHeight = 356f;

        /// <summary>A player's HUD panel, kept inside their half of the screen.</summary>
        public static Rect PanelRect(Rect half)
        {
            float w = Mathf.Min(PanelWidth, half.width - 32f);
            float h = Mathf.Min(PanelHeight, half.height - 32f);
            return new Rect(half.x + 16f, half.y + 16f, w, h);
        }

        private void OnGUI()
        {
            if (Game == null || Game.Players.Count == 0 ||
                Game.Flow.Phase == Core.MatchPhase.ModeSelect || Game.Flow.Phase == Core.MatchPhase.MapPreview)
            {
                return;
            }

            EnsureStyles();

            if (Game.Run != null && Game.Run.InCardDraft)
            {
                DrawCardDraft();
                return;
            }

            if (Game.Run != null)
            {
                string floorText = "◆ FLOOR " + Game.Run.CurrentFloor + (Game.Run.HighestFloor > 1 ? "  (BEST: " + Game.Run.HighestFloor + ")" : "") + " ◆";
                float bannerWidth = 360f;
                Rect bannerRect = new Rect(Screen.width * 0.5f - bannerWidth * 0.5f, 10f, bannerWidth, 38f);
                TacticalUI.DrawGlassPanel(bannerRect, TacticalUI.BgDark, TacticalUI.CyanAccent, 1.2f);
                GUI.Label(bannerRect, floorText, messageStyle);
            }

            int count = Game.Players.Count;
            for (int i = 0; i < count; i++)
            {
                DrawPlayer(Game.Players[i], SplitScreen.PixelRect(i, count, Screen.width, Screen.height), count > 1);
            }

            if (count > 1)
            {
                Color oldLine = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.95f);
                GUI.DrawTexture(new Rect(Screen.width * 0.5f - 2f, 0f, 4f, Screen.height), TacticalUI.WhiteTexture);
                GUI.color = oldLine;
            }

            if (!string.IsNullOrEmpty(Game.Message) && Game.Flow.Phase != Core.MatchPhase.Over)
            {
                float msgW = 680f;
                Rect msgRect = new Rect(Screen.width * 0.5f - msgW * 0.5f, 54f, msgW, 46f);
                TacticalUI.DrawGlassPanel(msgRect, TacticalUI.BgDark, TacticalUI.BorderSubtle, 1.2f);
                GUI.Label(msgRect, Game.Message, messageStyle);
            }

            if (Game.IsPaused)
            {
                DrawPauseOverlay();
            }
        }

        private void DrawPlayer(PlayerRig rig, Rect half, bool labelled)
        {
            PlayerHealth health = rig.Health;
            PlayerPressure pressure = rig.Pressure;
            PlayerStamina stamina = rig.Stamina;
            Rect panel = PanelRect(half);
            float x = panel.x + 14f;
            float y = panel.y + 12f;
            float inner = panel.width - 28f;

            // Damage flash vignette
            if (Time.time - health.LastDamageTime < 0.25f)
            {
                Color oldColor = GUI.color;
                GUI.color = new Color(1f, 0.1f, 0.1f, 0.22f);
                GUI.DrawTexture(half, TacticalUI.WhiteTexture);
                GUI.color = oldColor;
            }

            // High-Tech Semi-Transparent Glass Container
            TacticalUI.DrawGlassPanel(panel, TacticalUI.BgDark, TacticalUI.BorderSubtle, 1.5f);

            // Row 1: Header Row
            string titlePrefix = labelled ? (rig.Id == 0 ? "// P1 TACTICAL HUD" : "// P2 TACTICAL HUD") : "// TACTICAL HUD";
            GUI.Label(new Rect(x, y, 150f, 22f), titlePrefix, headerStyle);

            string floorStr = "FLOOR " + (Game.Run != null ? Game.Run.CurrentFloor.ToString("00") : "01") + " / ESCAPE";
            Rect floorBadgeRect = new Rect(x + 154f, y - 1f, 134f, 22f);
            TacticalUI.DrawBadge(floorBadgeRect, floorStr, TacticalUI.CyanAccent, new Color(0.04f, 0.15f, 0.22f, 0.9f), TacticalUI.CyanAccent, badgeStyle);

            string gaitStr = "GAIT: WALK";
            Color gaitColor = TacticalUI.GreenAccent;
            Color gaitBg = new Color(0.04f, 0.20f, 0.10f, 0.9f);
            if (rig.Controller.IsSliding)
            {
                gaitStr = "GAIT: SLIDING";
                gaitColor = TacticalUI.AmberAccent;
                gaitBg = new Color(0.24f, 0.15f, 0.04f, 0.9f);
            }
            else if (rig.Controller.CurrentGait == Core.Gait.Crouch)
            {
                gaitStr = "GAIT: CROUCH";
                gaitColor = TacticalUI.CyanAccent;
                gaitBg = new Color(0.04f, 0.18f, 0.24f, 0.9f);
            }
            else if (rig.Controller.CurrentGait == Core.Gait.Sprint)
            {
                gaitStr = "GAIT: SPRINT";
                gaitColor = TacticalUI.GreenAccent;
                gaitBg = new Color(0.04f, 0.22f, 0.12f, 0.9f);
            }
            else if (rig.Controller.CurrentGait == Core.Gait.Run)
            {
                gaitStr = "GAIT: RUN";
                gaitColor = TacticalUI.GreenAccent;
                gaitBg = new Color(0.04f, 0.20f, 0.10f, 0.9f);
            }
            Rect gaitBadgeRect = new Rect(panel.xMax - 14f - 110f, y - 1f, 110f, 22f);
            TacticalUI.DrawBadge(gaitBadgeRect, gaitStr, gaitColor, gaitBg, gaitColor, badgeStyle);

            // Row 2: Vital Integrity (Health)
            y += 30f;
            GUI.Label(new Rect(x, y, 240f, 20f), "生體完整度 // VITAL INTEGRITY", labelStyle);
            GUI.Label(new Rect(x + inner - 90f, y, 90f, 20f), health.CurrentHealth + " / " + health.MaxHealth + " HP", hpValueStyle);
            y += 22f;
            Rect hpRect = new Rect(x, y, inner, 20f);
            TacticalUI.DrawHealthPips(hpRect, health.CurrentHealth, health.MaxHealth, TacticalUI.GreenAccent);

            // Row 3: Stamina
            y += 28f;
            int injuries = stamina != null ? stamina.InjuryCount : 0;
            string staLabel = "心肺衝刺耐力 // STAMINA" + (injuries > 0 ? "  (⚠ 負傷 x" + injuries + ")" : "");
            GUI.Label(new Rect(x, y, 260f, 20f), staLabel, labelStyle);
            float staRatio = (stamina != null && stamina.Pool != null) ? Mathf.Clamp01(stamina.Pool.Ratio) : 1f;
            int staminaPct = Mathf.RoundToInt(staRatio * 100f);
            GUI.Label(new Rect(x + inner - 60f, y, 60f, 20f), staminaPct + "%", staminaValueStyle);
            y += 22f;
            Color staColor = injuries > 0 ? TacticalUI.AmberAccent : TacticalUI.CyanAccent;
            TacticalUI.DrawProgressBar(new Rect(x, y, inner, 12f), staRatio, staColor);

            // Row 4: Dual Gauges (Noise & Shadow Pressure)
            y += 20f;
            float colWidth = (inner - 10f) * 0.5f;
            Rect noiseCol = new Rect(x, y, colWidth, 44f);
            Rect pressureCol = new Rect(x + colWidth + 10f, y, colWidth, 44f);
            TacticalUI.DrawGlassPanel(noiseCol, new Color(0.05f, 0.08f, 0.12f, 0.90f), TacticalUI.BorderSubtle, 1.0f);
            TacticalUI.DrawGlassPanel(pressureCol, new Color(0.05f, 0.08f, 0.12f, 0.90f), TacticalUI.BorderSubtle, 1.0f);

            // Noise gauge
            float noise = rig.Controller.NoiseLevel;
            string noiseDesc = noise < 0.25f ? "(靜音)" : (noise < 0.65f ? "(腳步)" : "(巨響)");
            GUI.Label(new Rect(noiseCol.x + 8f, noiseCol.y + 4f, 80f, 18f), "噪音分貝指數", miniLabelStyle);
            GUI.Label(new Rect(noiseCol.xMax - 95f, noiseCol.y + 4f, 90f, 18f), noise.ToString("0.00") + " " + noiseDesc, miniValueStyle);
            Color noiseFill = noise < 0.3f ? TacticalUI.GreenAccent : (noise < 0.7f ? TacticalUI.AmberAccent : TacticalUI.RedAccent);
            TacticalUI.DrawProgressBar(new Rect(noiseCol.x + 8f, noiseCol.y + 26f, colWidth - 16f, 8f), noise, noiseFill);

            // Pressure gauge
            float pTime = pressure.CurrentRoomTime;
            float pSafe = pressure.SafeSeconds;
            float pRatio = Mathf.Clamp01(pTime / Mathf.Max(0.01f, pSafe));
            string pDesc = pressure.IsOverstay ? "(地刺啟動)" : (pRatio > 0.7f ? "(警戒)" : "(安全)");
            GUI.Label(new Rect(pressureCol.x + 8f, pressureCol.y + 4f, 80f, 18f), "暗影壓力指數", miniLabelStyle);
            GUI.Label(new Rect(pressureCol.xMax - 95f, pressureCol.y + 4f, 90f, 18f), pRatio.ToString("0.00") + " " + pDesc, miniValueStyle);
            Color pFill = pRatio < 0.6f ? TacticalUI.CyanAccent : (pRatio < 0.9f ? TacticalUI.AmberAccent : TacticalUI.RedAccent);
            TacticalUI.DrawProgressBar(new Rect(pressureCol.x + 8f, pressureCol.y + 26f, colWidth - 16f, 8f), pRatio, pFill);

            // Row 5: Tactical Slots
            y += 50f;
            GUI.Label(new Rect(x, y, 260f, 20f), "戰術背包快捷裝備 // TACTICAL SLOTS", labelStyle);
            GUI.Label(new Rect(x + inner - 110f, y, 110f, 20f), "[F] 鍵施放使用", miniKeyHintStyle);
            y += 22f;
            float slotGap = 8f;
            float slotWidth = (inner - slotGap * 2f) / 3f;
            float slotHeight = 44f;

            // Slot 1: Active tactical item
            Rect s1Rect = new Rect(x, y, slotWidth, slotHeight);
            bool hasItem = rig.Inventory != null && rig.Inventory.HasItem;
            Color s1Border = hasItem ? TacticalUI.CyanAccent : TacticalUI.BorderSubtle;
            TacticalUI.DrawGlassPanel(s1Rect, new Color(0.06f, 0.09f, 0.14f, 0.92f), s1Border, hasItem ? 1.5f : 1.0f);
            GUI.Label(new Rect(s1Rect.x + 6f, s1Rect.y + 3f, 50f, 16f), "SLOT 1", slotTagStyle);
            GUI.Label(new Rect(s1Rect.xMax - 26f, s1Rect.y + 3f, 22f, 16f), "[F]", slotKeyStyle);
            string s1Name = hasItem ? "⚡ " + Core.TacticalItemInfo.GetName(rig.Inventory.Slot) : "-- 空 --";
            GUI.Label(new Rect(s1Rect.x + 6f, s1Rect.y + 20f, slotWidth - 12f, 20f), s1Name, hasItem ? slotActiveTextStyle : slotEmptyTextStyle);

            // Slot 2: Active Perk 1 / Secondary
            Rect s2Rect = new Rect(x + slotWidth + slotGap, y, slotWidth, slotHeight);
            bool hasPerk1 = Game.Run != null && Game.Run.ActiveCards != null && Game.Run.ActiveCards.Count > 0;
            Color s2Border = hasPerk1 ? TacticalUI.AmberAccent : TacticalUI.BorderSubtle;
            TacticalUI.DrawGlassPanel(s2Rect, new Color(0.06f, 0.09f, 0.14f, 0.92f), s2Border, hasPerk1 ? 1.5f : 1.0f);
            GUI.Label(new Rect(s2Rect.x + 6f, s2Rect.y + 3f, 50f, 16f), "SLOT 2", slotTagStyle);
            GUI.Label(new Rect(s2Rect.xMax - 26f, s2Rect.y + 3f, 22f, 16f), "[2]", slotKeyStyle);
            string s2Name = hasPerk1 ? "◈ " + Game.Run.ActiveCards[0].Name : "-- 空 --";
            GUI.Label(new Rect(s2Rect.x + 6f, s2Rect.y + 20f, slotWidth - 12f, 20f), s2Name, hasPerk1 ? slotActiveTextStyle : slotEmptyTextStyle);

            // Slot 3: Active Perk 2 / Keycard
            Rect s3Rect = new Rect(x + (slotWidth + slotGap) * 2f, y, slotWidth, slotHeight);
            bool hasPerk2 = Game.Run != null && Game.Run.ActiveCards != null && Game.Run.ActiveCards.Count > 1;
            Color s3Border = hasPerk2 ? TacticalUI.GoldAccent : TacticalUI.BorderSubtle;
            TacticalUI.DrawGlassPanel(s3Rect, new Color(0.06f, 0.09f, 0.14f, 0.92f), s3Border, hasPerk2 ? 1.5f : 1.0f);
            GUI.Label(new Rect(s3Rect.x + 6f, s3Rect.y + 3f, 50f, 16f), "SLOT 3", slotTagStyle);
            GUI.Label(new Rect(s3Rect.xMax - 26f, s3Rect.y + 3f, 22f, 16f), "[3]", slotKeyStyle);
            string s3Name = hasPerk2 ? "◈ " + Game.Run.ActiveCards[1].Name : "-- 空 --";
            GUI.Label(new Rect(s3Rect.x + 6f, s3Rect.y + 20f, slotWidth - 12f, 20f), s3Name, hasPerk2 ? slotActiveTextStyle : slotEmptyTextStyle);

            // Row 6: Keycap guide
            y += 50f;
            string keyHint = rig.Id == 0
                ? "WASD 移動 · Shift 衝刺 · Space 跳躍 · C 滑行 · E 窺門 · F 道具 · Esc 暫停"
                : "左搖桿 移動 · 右搖桿 視角 · R1 衝刺 · X 跳躍 · F 道具 · Start 暫停";
            GUI.Label(new Rect(x, y, inner, 18f), keyHint, smallStyle);

            if (!rig.IsActive)
            {
                string state = rig.Status == Core.PlayerStatus.Escaped ? "ESCAPED 撤離成功" : "OUT 倒地失聯";
                string hint = rig.Id == 0 ? "按 [Tab] 查看地圖 / 隊友視角" : "按 [△] 查看地圖 / 隊友視角";
                GUI.Label(new Rect(half.x, half.yMax - 140f, half.width, 50f), state, pauseTitleStyle);
                GUI.Label(new Rect(half.x, half.yMax - 85f, half.width, 32f), hint, pauseTextStyle);
                return;
            }

            if (pressure.IsOverstay)
            {
                GUI.Label(
                    new Rect(half.center.x - 280f, half.yMax - 140f, 560f, 50f),
                    "⚠ 停留過久 · 地刺啟動 ⚠",
                    warningStyle
                );
            }

            if (!Game.IsPaused)
            {
                Color oldCrosshair = GUI.color;
                GUI.color = new Color(0f, 0.9f, 1f, 0.85f);
                GUI.DrawTexture(new Rect(half.center.x - 2f, half.center.y - 2f, 4f, 4f), TacticalUI.WhiteTexture);
                GUI.color = oldCrosshair;
            }
        }

        private static bool PadSlotConnected(PlayerRig rig)
        {
            PadSlotInput slot = rig.Controller.InputSource as PadSlotInput;
            return slot != null && slot.Pad != null;
        }

        private void DrawStamina(PlayerStamina stamina, float x, float y, float width)
        {
            if (stamina == null || stamina.Pool == null)
            {
                return;
            }

            float ratio = Mathf.Clamp01(stamina.Pool.Ratio);
            int injuries = stamina.InjuryCount;
            string label = "體力 STA  " + Mathf.CeilToInt(stamina.Pool.Current) + " / " + Mathf.CeilToInt(stamina.Pool.Max);
            if (injuries > 0)
            {
                label += "   ⚠ 負傷 x" + injuries;
            }

            GUI.Label(new Rect(x, y, width, 24f), label, labelStyle);

            Color fillColor = injuries > 0 ? TacticalUI.AmberAccent : TacticalUI.CyanAccent;
            TacticalUI.DrawProgressBar(new Rect(x, y + 26f, width, 14f), ratio, fillColor);
        }

        private void DrawPauseOverlay()
        {
            // Dark Backdrop
            Color oldColor = GUI.color;
            GUI.color = new Color(0.02f, 0.04f, 0.07f, 0.90f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), TacticalUI.WhiteTexture);
            GUI.color = oldColor;

            float centerX = Screen.width * 0.5f;
            float centerY = Screen.height * 0.5f;

            GUI.Label(new Rect(centerX - 350f, centerY - 190f, 700f, 64f), "// 任務暫停 PAUSED //", pauseTitleStyle);
            GUI.Label(
                new Rect(centerX - 350f, centerY - 115f, 700f, 32f),
                "滑鼠已解鎖 · 迷宮模擬已暫停",
                pauseTextStyle
            );

            float btnWidth = 320f;
            float btnHeight = 60f;

            if (GUI.Button(new Rect(centerX - btnWidth * 0.5f, centerY - 45f, btnWidth, btnHeight), "繼續遊戲 RESUME (Esc)", pauseButtonStyle))
            {
                Game.TogglePause();
            }

            if (GUI.Button(new Rect(centerX - btnWidth * 0.5f, centerY + 30f, btnWidth, btnHeight), "重新挑戰 RESTART (R)", pauseButtonStyle))
            {
                Game.ResetRound();
            }

            if (GUI.Button(new Rect(centerX - btnWidth * 0.5f, centerY + 105f, btnWidth, btnHeight), "退出遊戲 QUIT (Q)", pauseButtonStyle))
            {
                Game.QuitGame();
            }

            GUI.Label(
                new Rect(centerX - 350f, centerY + 185f, 700f, 32f),
                "快捷鍵: Esc 繼續 · R 重啟回合 · Q 退出",
                pauseTextStyle
            );
        }

        private void DrawCardDraft()
        {
            if (Game == null || Game.Run == null || !Game.Run.InCardDraft)
            {
                return;
            }

            Color old = GUI.color;
            GUI.color = new Color(0.02f, 0.03f, 0.06f, 0.96f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), TacticalUI.WhiteTexture);
            GUI.color = old;

            float centerX = Screen.width * 0.5f;
            float topY = Screen.height * 0.07f;

            GUI.Label(new Rect(0f, topY, Screen.width, 58f), "第 " + Game.Run.CurrentFloor + " 層迷宮突破成功！ // PERK REWARD", pauseTitleStyle);
            GUI.Label(new Rect(0f, topY + 62f, Screen.width, 34f), "請選擇 1 項被動戰術模組，即刻突入第 " + (Game.Run.CurrentFloor + 1) + " 層迷宮：", pauseTextStyle);

            var draft = Game.Run.CurrentDraft;
            int count = draft.Count;
            float cardWidth = 360f;
            float cardHeight = 350f;
            float gap = 36f;
            float totalWidth = count * cardWidth + (count - 1) * gap;
            float startX = centerX - totalWidth * 0.5f;
            float cardY = topY + 115f;

            for (int i = 0; i < count; i++)
            {
                Core.CardDefinition card = draft[i];
                Rect cardRect = new Rect(startX + i * (cardWidth + gap), cardY, cardWidth, cardHeight);

                // Card Rarity/Type Styling
                bool isIntel = card.Id.Contains("Radar") || card.Id.Contains("Sensor") || card.Id.Contains("Scanner") || card.Id.Contains("Blueprint");
                Color borderColor = isIntel ? TacticalUI.CyanAccent : TacticalUI.GoldAccent;

                // Dark framed glass card box
                TacticalUI.DrawGlassPanel(cardRect, TacticalUI.BgCard, borderColor, 2f);

                // Module Tag
                string modTag = isIntel ? "【 戰術情報模組 RECON 】" : "【 核心強化模組 PERK 】";
                GUI.Label(new Rect(cardRect.x + 14f, cardRect.y + 16f, cardRect.width - 28f, 28f), modTag, smallStyle);

                // Card Name (Large & Golden/Cyan)
                Color oldTitleColor = cardTitleStyle.normal.textColor;
                cardTitleStyle.normal.textColor = borderColor;
                GUI.Label(new Rect(cardRect.x + 14f, cardRect.y + 48f, cardRect.width - 28f, 42f), card.Name, cardTitleStyle);
                cardTitleStyle.normal.textColor = oldTitleColor;

                // Card Description
                GUI.Label(new Rect(cardRect.x + 18f, cardRect.y + 108f, cardRect.width - 36f, 120f), card.Description, cardDescStyle);

                // Big prominent select button
                Rect btnRect = new Rect(cardRect.x + 24f, cardRect.y + 255f, cardRect.width - 48f, 64f);
                if (GUI.Button(btnRect, "裝載此模組 [" + (i + 1) + "]", cardButtonStyle))
                {
                    Game.SelectPerkAndAdvance(i);
                    GUIUtility.ExitGUI();
                    return;
                }
            }

            GUI.Label(new Rect(0f, cardY + cardHeight + 35f, Screen.width, 34f), "點選上方按鈕，或按鍵盤數字鍵 [1] / [2] / [3] 快速裝載出發", messageStyle);
        }
    }
}
