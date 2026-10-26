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

        private GUIStyle labelStyle;
        private GUIStyle headerStyle;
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
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.CyanAccent }
            };

            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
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

        private const float PanelWidth = 460f;
        private const float PanelHeight = 330f;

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
            Rect panel = PanelRect(half);
            float x = panel.x + 16f;
            float y = panel.y;
            float inner = panel.width - 32f;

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

            // Header Tag: Player ID & Status
            string pTitle = labelled ? (rig.Id == 0 ? "[ P1 COMMANDER ]" : "[ P2 OPERATIVE ]") : "[ TACTICAL OPERATIVE ]";
            GUI.Label(new Rect(x, y + 12f, inner - 100f, 28f), pTitle, headerStyle);

            string statusTag = rig.IsActive ? "LIVE" : (rig.Status == Core.PlayerStatus.Escaped ? "ESCAPED" : "DOWN");
            Color statusColor = rig.IsActive ? TacticalUI.GreenAccent : (rig.Status == Core.PlayerStatus.Escaped ? TacticalUI.CyanAccent : TacticalUI.RedAccent);
            Rect statusBadge = new Rect(panel.xMax - 96f, y + 12f, 80f, 26f);
            TacticalUI.DrawBadge(statusBadge, statusTag, statusColor, new Color(0.06f, 0.10f, 0.14f, 0.92f), statusColor, smallStyle);

            // Segmented Health Bar
            GUI.Label(new Rect(x, y + 48f, 90f, 26f), "HP " + health.CurrentHealth + "/" + health.MaxHealth, labelStyle);
            Rect hpBarRect = new Rect(x + 95f, y + 48f, inner - 95f, 24f);
            TacticalUI.DrawHealthPips(hpBarRect, health.CurrentHealth, health.MaxHealth);

            // Sector Pressure & Stay Time
            Room room = pressure.CurrentRoom;
            string roomLabel = room != null ? "SECTOR [" + room.Coord.x + "," + room.Coord.y + "]" : "DOORWAY THRESHOLD";
            float time = pressure.CurrentRoomTime;
            float remaining = Mathf.Max(0f, pressure.SafeSeconds - time);
            GUI.Label(new Rect(x, y + 84f, inner, 26f), roomLabel + "  (" + remaining.ToString("0.0") + "s 安全時間)", labelStyle);

            float ratio = Mathf.Clamp01(time / Mathf.Max(0.01f, pressure.SafeSeconds));
            Color barColor = ratio < 0.6f ? TacticalUI.GreenAccent : (ratio < 0.9f ? TacticalUI.AmberAccent : TacticalUI.RedAccent);
            TacticalUI.DrawProgressBar(new Rect(x, y + 114f, inner, 16f), ratio, barColor);

            // Stamina & Injury Indicator
            DrawStamina(rig.Stamina, x, y + 138f, inner);

            // Equipped Tactical Item Slot
            string itemText = rig.Inventory != null && rig.Inventory.HasItem
                ? "裝備道具: " + Core.TacticalItemInfo.GetName(rig.Inventory.Slot)
                : "戰術道具: (空槽)";
            Rect itemRect = new Rect(x, y + 192f, inner, 38f);
            Color itemBorder = (rig.Inventory != null && rig.Inventory.HasItem) ? TacticalUI.CyanAccent : TacticalUI.BorderSubtle;
            TacticalUI.DrawGlassPanel(itemRect, new Color(0.06f, 0.09f, 0.14f, 0.90f), itemBorder, 1.2f);
            GUI.Label(new Rect(x + 10f, y + 198f, inner - 20f, 26f), "[F] " + itemText, labelStyle);

            // Keycap Controls Guide
            if (rig.Id == 0)
            {
                GUI.Label(new Rect(x, y + 242f, inner, 22f), "WASD 移動 · Shift 衝刺 · Ctrl 慢走 · Space 跳躍", smallStyle);
                GUI.Label(new Rect(x, y + 268f, inner, 22f), "E 窺視門縫 (無噪音) · F 使用道具 · Esc 暫停 · R 重開", smallStyle);
                int oniCount = Game.Onis != null ? Game.Onis.Count : (Game.Oni != null ? 1 : 0);
                string soundLabel = "鬼怪巡邏: " + oniCount + " 隻 · " +
                    (GrayboxAudio.Instance != null && GrayboxAudio.Instance.Muted ? "[M] 靜音中" : "[M] 音效開");
                GUI.Label(new Rect(x, y + 294f, inner, 22f), soundLabel, smallStyle);
            }
            else
            {
                GUI.Label(new Rect(x, y + 242f, inner, 22f), "左搖桿 移動 · 右搖桿 視角 · R1 衝刺 · L1 慢走", smallStyle);
                GUI.Label(new Rect(x, y + 268f, inner, 22f), "X 跳躍 · ▫ 窺視門扉 · F 道具 · Start 暫停", smallStyle);
                GUI.Label(new Rect(x, y + 294f, inner, 22f), PadSlotConnected(rig) ? "手把已連線 (DualSense)" : "無手把 (請連線第2隻控制器)", smallStyle);
            }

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
