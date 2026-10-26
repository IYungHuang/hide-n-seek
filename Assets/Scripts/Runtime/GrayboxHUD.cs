using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// In-game heads up display, player health and pressure status, tactical item slot, and perk draft UI.
    /// Modern tactical sci-fi styling with high-contrast health pips, readable fonts, and responsive layout.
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
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                normal = { textColor = TacticalUI.CyanAccent }
            };

            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                normal = { textColor = TacticalUI.TextWhite }
            };

            smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                normal = { textColor = TacticalUI.TextMuted }
            };

            warningStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.RedAccent }
            };

            messageStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.TextWhite }
            };

            pauseTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 44,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.TextWhite }
            };

            pauseTextStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.TextMuted }
            };

            cardTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.GoldAccent }
            };

            cardDescStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                wordWrap = true,
                alignment = TextAnchor.UpperCenter,
                normal = { textColor = TacticalUI.TextWhite }
            };

            cardButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.TextWhite, background = TacticalUI.ButtonNormalTex },
                hover = { textColor = TacticalUI.GoldAccent, background = TacticalUI.ButtonHoverTex },
                active = { textColor = TacticalUI.GreenAccent, background = TacticalUI.ButtonActiveTex }
            };

            pauseButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = TacticalUI.TextWhite, background = TacticalUI.ButtonNormalTex },
                hover = { textColor = TacticalUI.CyanAccent, background = TacticalUI.ButtonHoverTex },
                active = { textColor = TacticalUI.GreenAccent, background = TacticalUI.ButtonActiveTex }
            };
        }

        private const float PanelWidth = 360f;
        private const float PanelHeight = 246f;

        /// <summary>A player's HUD panel, kept inside their half of the screen.</summary>
        public static Rect PanelRect(Rect half)
        {
            return new Rect(half.x + 16f, half.y + 16f, Mathf.Min(PanelWidth, half.width - 32f), PanelHeight);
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
                float bannerWidth = 320f;
                Rect bannerRect = new Rect(Screen.width * 0.5f - bannerWidth * 0.5f, 10f, bannerWidth, 34f);
                TacticalUI.DrawGlassPanel(bannerRect, TacticalUI.BgDark, TacticalUI.CyanAccent, 1f);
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
                GUI.DrawTexture(new Rect(Screen.width * 0.5f - 1.5f, 0f, 3f, Screen.height), TacticalUI.WhiteTexture);
                GUI.color = oldLine;
            }

            if (!string.IsNullOrEmpty(Game.Message) && Game.Flow.Phase != Core.MatchPhase.Over)
            {
                float msgW = 600f;
                Rect msgRect = new Rect(Screen.width * 0.5f - msgW * 0.5f, 50f, msgW, 42f);
                TacticalUI.DrawGlassPanel(msgRect, TacticalUI.BgDark, TacticalUI.BorderSubtle, 1f);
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
            float x = panel.x + 14f;
            float y = panel.y;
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

            // Header Tag: Player ID & Status
            string pTitle = labelled ? (rig.Id == 0 ? "[ P1 COMMANDER ]" : "[ P2 OPERATIVE ]") : "[ TACTICAL OPERATIVE ]";
            GUI.Label(new Rect(x, y + 8f, inner - 80f, 24f), pTitle, headerStyle);

            string statusTag = rig.IsActive ? "LIVE" : (rig.Status == Core.PlayerStatus.Escaped ? "ESCAPED" : "DOWN");
            Color statusColor = rig.IsActive ? TacticalUI.GreenAccent : (rig.Status == Core.PlayerStatus.Escaped ? TacticalUI.CyanAccent : TacticalUI.RedAccent);
            Rect statusBadge = new Rect(panel.xMax - 78f, y + 8f, 64f, 22f);
            TacticalUI.DrawBadge(statusBadge, statusTag, statusColor, new Color(0.06f, 0.10f, 0.14f, 0.9f), statusColor, smallStyle);

            // Segmented Health Bar
            GUI.Label(new Rect(x, y + 36f, 60f, 22f), "HP " + health.CurrentHealth + "/" + health.MaxHealth, labelStyle);
            Rect hpBarRect = new Rect(x + 70f, y + 38f, inner - 70f, 16f);
            TacticalUI.DrawHealthPips(hpBarRect, health.CurrentHealth, health.MaxHealth);

            // Sector Pressure & Stay Time
            Room room = pressure.CurrentRoom;
            string roomLabel = room != null ? "SECTOR [" + room.Coord.x + "," + room.Coord.y + "]" : "DOORWAY THRESHOLD";
            float time = pressure.CurrentRoomTime;
            float remaining = Mathf.Max(0f, pressure.SafeSeconds - time);
            GUI.Label(new Rect(x, y + 62f, inner, 22f), roomLabel + "  (" + remaining.ToString("0.0") + "s 安全時間)", labelStyle);

            float ratio = Mathf.Clamp01(time / Mathf.Max(0.01f, pressure.SafeSeconds));
            Color barColor = ratio < 0.6f ? TacticalUI.GreenAccent : (ratio < 0.9f ? TacticalUI.AmberAccent : TacticalUI.RedAccent);
            TacticalUI.DrawProgressBar(new Rect(x, y + 86f, inner, 12f), ratio, barColor);

            // Stamina & Injury Indicator
            DrawStamina(rig.Stamina, x, y + 104f, inner);

            // Equipped Tactical Item Slot
            string itemText = rig.Inventory != null && rig.Inventory.HasItem
                ? "裝備道具: " + Core.TacticalItemInfo.GetName(rig.Inventory.Slot)
                : "戰術道具: (空槽)";
            Rect itemRect = new Rect(x, y + 150f, inner, 26f);
            Color itemBorder = (rig.Inventory != null && rig.Inventory.HasItem) ? TacticalUI.CyanAccent : TacticalUI.BorderSubtle;
            TacticalUI.DrawGlassPanel(itemRect, new Color(0.06f, 0.09f, 0.14f, 0.85f), itemBorder, 1f);
            GUI.Label(new Rect(x + 8f, y + 152f, inner - 16f, 22f), "[F] " + itemText, labelStyle);

            // Keycap Controls Guide
            if (rig.Id == 0)
            {
                GUI.Label(new Rect(x, y + 182f, inner, 20f), "WASD 移動 · Shift 衝刺 · Ctrl 慢走 · Space 跳躍", smallStyle);
                GUI.Label(new Rect(x, y + 200f, inner, 20f), "E 窺視門縫 · F 使用道具 · Esc 暫停 · R 重開", smallStyle);
                int oniCount = Game.Onis != null ? Game.Onis.Count : (Game.Oni != null ? 1 : 0);
                string soundLabel = "鬼怪巡邏: " + oniCount + " 隻 · " +
                    (GrayboxAudio.Instance != null && GrayboxAudio.Instance.Muted ? "[M] 靜音中" : "[M] 音效開");
                GUI.Label(new Rect(x, y + 218f, inner, 20f), soundLabel, smallStyle);
            }
            else
            {
                GUI.Label(new Rect(x, y + 182f, inner, 20f), "左搖桿 移動 · 右搖桿 視角 · R1 衝刺 · L1 慢走", smallStyle);
                GUI.Label(new Rect(x, y + 200f, inner, 20f), "X 跳躍 · ▫ 窺視門扉 · F 道具 · Start 暫停", smallStyle);
                GUI.Label(new Rect(x, y + 218f, inner, 20f), PadSlotConnected(rig) ? "手把已連線 (DualSense)" : "無手把 (請連線第2隻控制器)", smallStyle);
            }

            if (!rig.IsActive)
            {
                string state = rig.Status == Core.PlayerStatus.Escaped ? "ESCAPED 撤離成功" : "OUT 倒地失聯";
                string hint = rig.Id == 0 ? "按 [Tab] 查看地圖 / 隊友視角" : "按 [△] 查看地圖 / 隊友視角";
                GUI.Label(new Rect(half.x, half.yMax - 130f, half.width, 44f), state, pauseTitleStyle);
                GUI.Label(new Rect(half.x, half.yMax - 80f, half.width, 30f), hint, pauseTextStyle);
                return;
            }

            if (pressure.IsOverstay)
            {
                GUI.Label(
                    new Rect(half.center.x - 250f, half.yMax - 130f, 500f, 44f),
                    "⚠ 停留過久 · 地刺啟動 ⚠",
                    warningStyle
                );
            }

            if (!Game.IsPaused)
            {
                Color oldCrosshair = GUI.color;
                GUI.color = new Color(0f, 0.9f, 1f, 0.8f);
                GUI.DrawTexture(new Rect(half.center.x - 1.5f, half.center.y - 1.5f, 3f, 3f), TacticalUI.WhiteTexture);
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
            string label = "體力 STA  " + Mathf.CeilToInt(stamina.Pool.Current) + "/" + Mathf.CeilToInt(stamina.Pool.Max);
            if (injuries > 0)
            {
                label += "   ⚠ 負傷 x" + injuries;
            }

            GUI.Label(new Rect(x, y, width, 20f), label, smallStyle);

            Color fillColor = injuries > 0 ? TacticalUI.AmberAccent : TacticalUI.CyanAccent;
            TacticalUI.DrawProgressBar(new Rect(x, y + 20f, width, 10f), ratio, fillColor);
        }

        private void DrawPauseOverlay()
        {
            // Dark Backdrop
            Color oldColor = GUI.color;
            GUI.color = new Color(0.02f, 0.04f, 0.07f, 0.88f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), TacticalUI.WhiteTexture);
            GUI.color = oldColor;

            float centerX = Screen.width * 0.5f;
            float centerY = Screen.height * 0.5f;

            GUI.Label(new Rect(centerX - 300f, centerY - 170f, 600f, 60f), "// 任務暫停 PAUSED //", pauseTitleStyle);
            GUI.Label(
                new Rect(centerX - 300f, centerY - 100f, 600f, 30f),
                "滑鼠已解鎖 · 迷宮模擬已暫停",
                pauseTextStyle
            );

            float btnWidth = 280f;
            float btnHeight = 54f;

            if (GUI.Button(new Rect(centerX - btnWidth * 0.5f, centerY - 40f, btnWidth, btnHeight), "繼續遊戲 RESUME (Esc)", pauseButtonStyle))
            {
                Game.TogglePause();
            }

            if (GUI.Button(new Rect(centerX - btnWidth * 0.5f, centerY + 28f, btnWidth, btnHeight), "重新挑戰 RESTART (R)", pauseButtonStyle))
            {
                Game.ResetRound();
            }

            if (GUI.Button(new Rect(centerX - btnWidth * 0.5f, centerY + 96f, btnWidth, btnHeight), "退出遊戲 QUIT (Q)", pauseButtonStyle))
            {
                Game.QuitGame();
            }

            GUI.Label(
                new Rect(centerX - 300f, centerY + 168f, 600f, 30f),
                "Esc 繼續 · R 重啟回合 · Q 退出",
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
            float topY = Screen.height * 0.08f;

            GUI.Label(new Rect(0f, topY, Screen.width, 54f), "第 " + Game.Run.CurrentFloor + " 層迷宮突破成功！ // PERK REWARD", pauseTitleStyle);
            GUI.Label(new Rect(0f, topY + 58f, Screen.width, 32f), "請選擇 1 項被動戰術模組，即刻突入第 " + (Game.Run.CurrentFloor + 1) + " 層迷宮：", pauseTextStyle);

            var draft = Game.Run.CurrentDraft;
            int count = draft.Count;
            float cardWidth = 330f;
            float cardHeight = 320f;
            float gap = 32f;
            float totalWidth = count * cardWidth + (count - 1) * gap;
            float startX = centerX - totalWidth * 0.5f;
            float cardY = topY + 110f;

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
                string modTag = isIntel ? "【 戰術偵察模組 RECON 】" : "【 核心強化模組 PERK 】";
                GUI.Label(new Rect(cardRect.x + 12f, cardRect.y + 14f, cardRect.width - 24f, 26f), modTag, smallStyle);

                // Card Name (Large & Golden/Cyan)
                Color oldTitleColor = cardTitleStyle.normal.textColor;
                cardTitleStyle.normal.textColor = borderColor;
                GUI.Label(new Rect(cardRect.x + 12f, cardRect.y + 44f, cardRect.width - 24f, 38f), card.Name, cardTitleStyle);
                cardTitleStyle.normal.textColor = oldTitleColor;

                // Card Description
                GUI.Label(new Rect(cardRect.x + 16f, cardRect.y + 98f, cardRect.width - 32f, 110f), card.Description, cardDescStyle);

                // Big prominent select button
                Rect btnRect = new Rect(cardRect.x + 24f, cardRect.y + 235f, cardRect.width - 48f, 58f);
                if (GUI.Button(btnRect, "裝載此模組 [" + (i + 1) + "]", cardButtonStyle))
                {
                    Game.SelectPerkAndAdvance(i);
                    GUIUtility.ExitGUI();
                    return;
                }
            }

            GUI.Label(new Rect(0f, cardY + cardHeight + 35f, Screen.width, 32f), "點選上方按鈕，或按鍵盤數字鍵 [1] / [2] / [3] 快速裝載出發", messageStyle);
        }
    }
}
