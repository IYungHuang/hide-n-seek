using UnityEngine;

namespace HideNSeek
{
    public class GrayboxHUD : MonoBehaviour
    {
        public GrayboxGame Game;

        private GUIStyle labelStyle;
        private GUIStyle smallStyle;
        private GUIStyle warningStyle;
        private GUIStyle messageStyle;
        private GUIStyle pauseTitleStyle;
        private GUIStyle pauseTextStyle;
        private GUIStyle cardTitleStyle;
        private GUIStyle cardDescStyle;
        private GUIStyle cardButtonStyle;

        private void EnsureStyles()
        {
            if (labelStyle != null)
            {
                return;
            }

            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                normal = { textColor = Color.white }
            };

            smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                normal = { textColor = new Color(0.75f, 0.8f, 0.9f) }
            };

            warningStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 0.3f, 0.2f) }
            };

            messageStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };

            pauseTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 48,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };

            pauseTextStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.8f, 0.85f, 0.95f) }
            };

            cardTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 0.88f, 0.35f) }
            };

            cardDescStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                wordWrap = true,
                alignment = TextAnchor.UpperCenter,
                normal = { textColor = new Color(0.92f, 0.94f, 0.98f) }
            };

            cardButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        }

        private const float PanelWidth = 360f;
        private const float PanelHeight = 238f;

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
                string floorText = "FLOOR " + Game.Run.CurrentFloor + (Game.Run.HighestFloor > 1 ? "  (Best: " + Game.Run.HighestFloor + ")" : "");
                GUI.Label(new Rect(Screen.width * 0.5f - 200f, 10f, 400f, 32f), floorText, messageStyle);
            }

            int count = Game.Players.Count;
            for (int i = 0; i < count; i++)
            {
                DrawPlayer(Game.Players[i], SplitScreen.PixelRect(i, count, Screen.width, Screen.height), count > 1);
            }

            if (count > 1)
            {
                Color oldLine = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.9f);
                GUI.DrawTexture(new Rect(Screen.width * 0.5f - 1f, 0f, 2f, Screen.height), Texture2D.whiteTexture);
                GUI.color = oldLine;
            }

            if (!string.IsNullOrEmpty(Game.Message) && Game.Flow.Phase != Core.MatchPhase.Over)
            {
                GUI.Label(
                    new Rect(Screen.width * 0.5f - 320f, 40f, 640f, 50f),
                    Game.Message,
                    messageStyle
                );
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
            float x = panel.x + 12f;
            float y = panel.y;
            float inner = panel.width - 24f;

            if (Time.time - health.LastDamageTime < 0.25f)
            {
                Color oldColor = GUI.color;
                GUI.color = new Color(1f, 0.1f, 0.1f, 0.18f);
                GUI.DrawTexture(half, Texture2D.whiteTexture);
                GUI.color = oldColor;
            }

            GUI.Box(panel, GUIContent.none);

            string hearts = new string('■', health.CurrentHealth) +
                            new string('□', Mathf.Max(0, health.MaxHealth - health.CurrentHealth));
            GUI.Label(new Rect(x, y + 8f, inner, 28f), (labelled ? "P" + (rig.Id + 1) + "  " : "") + "HP  " + hearts, labelStyle);

            Room room = pressure.CurrentRoom;
            string roomLabel = room != null ? "Room " + room.Coord.x + "," + room.Coord.y : "Doorway / threshold";
            float time = pressure.CurrentRoomTime;
            GUI.Label(
                new Rect(x, y + 40f, inner, 28f),
                roomLabel + "   " + time.ToString("0.0") + "s / " + pressure.SafeSeconds.ToString("0") + "s",
                labelStyle
            );

            float ratio = Mathf.Clamp01(time / Mathf.Max(0.01f, pressure.SafeSeconds));
            Color oldBarColor = GUI.color;
            if (ratio < 0.6f)
            {
                GUI.color = new Color(0.2f, 0.9f, 0.45f);
            }
            else if (ratio < 1f)
            {
                GUI.color = new Color(1f, 0.8f, 0.2f);
            }
            else
            {
                GUI.color = new Color(1f, 0.2f, 0.15f);
            }

            GUI.DrawTexture(new Rect(x, y + 80f, (inner - 8f) * ratio, 18f), Texture2D.whiteTexture);
            GUI.color = oldBarColor;

            DrawStamina(rig.Stamina, x, y + 98f, inner - 8f);

            string itemText = rig.Inventory != null && rig.Inventory.HasItem
                ? "[F] " + Core.TacticalItemInfo.GetName(rig.Inventory.Slot)
                : "[F] 戰術道具 (空)";
            GUI.Label(new Rect(x, y + 138f, inner, 20f), itemText, smallStyle);

            if (rig.Id == 0)
            {
                GUI.Label(new Rect(x, y + 160f, inner, 22f), "WASD run · Ctrl walk · Shift sprint · Space jump", smallStyle);
                GUI.Label(new Rect(x, y + 178f, inner, 22f), "E peek at door · F use item · Esc pause · R reset", smallStyle);
                int oniCount = Game.Onis != null ? Game.Onis.Count : 0;
                if (oniCount == 0 && Game.Oni != null)
                {
                    oniCount = 1;
                }

                string soundLabel = "Oni x" + oniCount + " · " +
                    (GrayboxAudio.Instance != null && GrayboxAudio.Instance.Muted
                        ? "M sound OFF"
                        : "M sound ON");
                GUI.Label(new Rect(x, y + 196f, inner, 22f), soundLabel, smallStyle);
            }
            else
            {
                GUI.Label(new Rect(x, y + 160f, inner, 22f), "L-stick move · R-stick look · R1 sprint", smallStyle);
                GUI.Label(new Rect(x, y + 178f, inner, 22f), "L1 walk · X jump · Square peek · F item", smallStyle);
                GUI.Label(new Rect(x, y + 196f, inner, 22f), PadSlotConnected(rig) ? "Gamepad connected" : "No gamepad — connect one", smallStyle);
            }

            if (!rig.IsActive)
            {
                string state = rig.Status == Core.PlayerStatus.Escaped ? "ESCAPED" : "OUT";
                string hint = rig.Id == 0 ? "Tab: map / watch teammate" : "Triangle: map / watch teammate";
                GUI.Label(new Rect(half.x, half.yMax - 120f, half.width, 40f), state, pauseTitleStyle);
                GUI.Label(new Rect(half.x, half.yMax - 70f, half.width, 30f), hint, pauseTextStyle);
                return;
            }

            if (pressure.IsOverstay)
            {
                GUI.Label(
                    new Rect(half.center.x - 220f, half.yMax - 130f, 440f, 44f),
                    "MOVE — SPIKES ACTIVE",
                    warningStyle
                );
            }

            if (!Game.IsPaused)
            {
                Color oldCrosshair = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.7f);
                GUI.DrawTexture(new Rect(half.center.x - 1f, half.center.y - 1f, 2f, 2f), Texture2D.whiteTexture);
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
            string label = "STA  " + Mathf.CeilToInt(stamina.Pool.Current);
            if (injuries > 0)
            {
                label += "   Injury x" + injuries;
            }

            GUI.Label(new Rect(x, y, width, 22f), label, smallStyle);

            Color oldColor = GUI.color;
            GUI.color = new Color(0.1f, 0.1f, 0.12f, 0.9f);
            GUI.DrawTexture(new Rect(x, y + 22f, width, 12f), Texture2D.whiteTexture);
            GUI.color = injuries > 0 ? new Color(0.9f, 0.45f, 0.25f) : new Color(0.3f, 0.65f, 1f);
            GUI.DrawTexture(new Rect(x, y + 22f, width * ratio, 12f), Texture2D.whiteTexture);
            GUI.color = oldColor;
        }

        private void DrawPauseOverlay()
        {
            Color oldColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = oldColor;

            float centerX = Screen.width * 0.5f;
            float centerY = Screen.height * 0.5f;

            GUI.Label(new Rect(centerX - 250f, centerY - 150f, 500f, 64f), "PAUSED", pauseTitleStyle);
            GUI.Label(
                new Rect(centerX - 300f, centerY - 78f, 600f, 30f),
                "Mouse unlocked. The game is paused.",
                pauseTextStyle
            );

            if (GUI.Button(new Rect(centerX - 160f, centerY - 20f, 140f, 42f), "Resume (Esc)"))
            {
                Game.TogglePause();
            }

            if (GUI.Button(new Rect(centerX + 20f, centerY - 20f, 140f, 42f), "Quit (Q)"))
            {
                Game.QuitGame();
            }

            GUI.Label(
                new Rect(centerX - 300f, centerY + 40f, 600f, 30f),
                "Esc resume · Q quit · R restart",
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
            GUI.color = new Color(0.015f, 0.02f, 0.04f, 0.96f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;

            float centerX = Screen.width * 0.5f;
            float topY = Screen.height * 0.12f;

            GUI.Label(new Rect(0f, topY, Screen.width, 56f), "FLOOR " + Game.Run.CurrentFloor + " 逃脫成功！", pauseTitleStyle);
            GUI.Label(new Rect(0f, topY + 62f, Screen.width, 32f), "請選擇 1 項被動卡片獎勵，即刻降落第 " + (Game.Run.CurrentFloor + 1) + " 層迷宮：", pauseTextStyle);

            var draft = Game.Run.CurrentDraft;
            int count = draft.Count;
            float cardWidth = 320f;
            float cardHeight = 290f;
            float gap = 32f;
            float totalWidth = count * cardWidth + (count - 1) * gap;
            float startX = centerX - totalWidth * 0.5f;
            float cardY = topY + 115f;

            for (int i = 0; i < count; i++)
            {
                Core.CardDefinition card = draft[i];
                Rect cardRect = new Rect(startX + i * (cardWidth + gap), cardY, cardWidth, cardHeight);

                // Dark framed card box
                GUI.Box(cardRect, GUIContent.none);

                // Slot tag
                GUI.Label(new Rect(cardRect.x + 12f, cardRect.y + 14f, cardRect.width - 24f, 26f), "—— 卡片 [" + (i + 1) + "] ——", smallStyle);

                // Card Name (Large & Golden)
                GUI.Label(new Rect(cardRect.x + 12f, cardRect.y + 44f, cardRect.width - 24f, 36f), card.Name, cardTitleStyle);

                // Card Description
                GUI.Label(new Rect(cardRect.x + 16f, cardRect.y + 95f, cardRect.width - 32f, 85f), card.Description, cardDescStyle);

                // Big prominent select button
                Rect btnRect = new Rect(cardRect.x + 24f, cardRect.y + 205f, cardRect.width - 48f, 54f);
                if (GUI.Button(btnRect, "選擇此卡片 [" + (i + 1) + "]", cardButtonStyle))
                {
                    Game.SelectPerkAndAdvance(i);
                    GUIUtility.ExitGUI();
                    return;
                }
            }

            GUI.Label(new Rect(0f, cardY + cardHeight + 35f, Screen.width, 32f), "點選卡片按鈕，或按鍵盤數字鍵 [1] / [2] / [3] 進行確認", messageStyle);
        }
    }
}
