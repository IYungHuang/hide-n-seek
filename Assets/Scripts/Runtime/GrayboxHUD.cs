using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// In-game heads up display, player health and pressure status, equipped tactical item, and perk draft UI.
    /// Modern tactical sci-fi styling with large high-contrast health pips, readable fonts, and responsive layout.
    /// </summary>
    public class GrayboxHUD : MonoBehaviour
    {
        public GrayboxGame Game;

        private GUIStyle headerStyle;
        private GUIStyle badgeStyle;
        private GUIStyle labelStyle;
        private GUIStyle itemTitleStyle;
        private GUIStyle perkTitleStyle;
        private GUIStyle subLabelStyle;
        private GUIStyle smallStyle;
        private GUIStyle toastTitleStyle;
        private GUIStyle toastDescStyle;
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

            badgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.GreenAccent }
            };

            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            itemTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.CyanAccent }
            };

            perkTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.GoldAccent }
            };

            subLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
            };

            smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextMuted }
            };

            toastTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.GoldAccent }
            };

            toastDescStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = TacticalUI.TextWhite }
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
        private const float PanelHeight = 360f;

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

        private static string GetItemIcon(Core.PickupType type)
        {
            switch (type)
            {
                case Core.PickupType.MedicalInjector:
                    return "💉";
                case Core.PickupType.AdrenalineShot:
                    return "⚡";
                case Core.PickupType.DecoyBeacon:
                    return "📡";
                default:
                    return "📦";
            }
        }

        private void DrawPlayer(PlayerRig rig, Rect half, bool labelled)
        {
            PlayerHealth health = rig.Health;
            PlayerPressure pressure = rig.Pressure;
            PlayerStamina stamina = rig.Stamina;

            int activeCardCount = (Game.Run != null && Game.Run.ActiveCards != null) ? Game.Run.ActiveCards.Count : 0;
            bool adrenalineActive = stamina != null && stamina.Modifiers.CountWith(Core.StatId.MoveSpeed, "Adrenaline") > 0;
            int totalAbilities = activeCardCount + (adrenalineActive ? 1 : 0);
            float extraHeight = Mathf.Max(0, totalAbilities - 1) * 22f;

            float w = Mathf.Min(PanelWidth, half.width - 32f);
            float h = Mathf.Min(PanelHeight + extraHeight, half.height - 32f);
            Rect panel = new Rect(half.x + 16f, half.y + 16f, w, h);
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

            // 1. Header Tag: Player ID & Status
            string pTitle = labelled ? (rig.Id == 0 ? "[ P1 COMMANDER ]" : "[ P2 OPERATIVE ]") : "[ TACTICAL OPERATIVE ]";
            GUI.Label(new Rect(x, y + 12f, inner - 96f, 28f), pTitle, headerStyle);

            string statusTag = rig.IsActive ? "LIVE" : (rig.Status == Core.PlayerStatus.Escaped ? "ESCAPED" : "DOWN");
            Color statusColor = rig.IsActive ? TacticalUI.GreenAccent : (rig.Status == Core.PlayerStatus.Escaped ? TacticalUI.CyanAccent : TacticalUI.RedAccent);
            Rect statusBadge = new Rect(panel.xMax - 96f, y + 12f, 80f, 26f);
            TacticalUI.DrawBadge(statusBadge, statusTag, statusColor, new Color(0.06f, 0.10f, 0.14f, 0.92f), statusColor, badgeStyle);

            // 2. Segmented Health Bar (HP 3/3)
            GUI.Label(new Rect(x, y + 46f, 95f, 26f), "HP " + health.CurrentHealth + "/" + health.MaxHealth, labelStyle);
            Rect hpBarRect = new Rect(x + 95f, y + 46f, inner - 95f, 24f);
            TacticalUI.DrawHealthPips(hpBarRect, health.CurrentHealth, health.MaxHealth);

            // 3. Sector Pressure & Stay Time
            Room room = pressure.CurrentRoom;
            string roomLabel = room != null ? "SECTOR [" + room.Coord.x + "," + room.Coord.y + "]" : "DOORWAY THRESHOLD";
            float time = pressure.CurrentRoomTime;
            float remaining = Mathf.Max(0f, pressure.SafeSeconds - time);
            GUI.Label(new Rect(x, y + 78f, inner, 26f), roomLabel + "  (" + remaining.ToString("0.0") + "s 安全時間)", labelStyle);

            float ratio = Mathf.Clamp01(time / Mathf.Max(0.01f, pressure.SafeSeconds));
            Color barColor = ratio < 0.6f ? TacticalUI.GreenAccent : (ratio < 0.9f ? TacticalUI.AmberAccent : TacticalUI.RedAccent);
            TacticalUI.DrawProgressBar(new Rect(x, y + 106f, inner, 14f), ratio, barColor);

            // 4. Stamina & Injury Indicator
            DrawStamina(rig.Stamina, x, y + 128f, inner);

            // 5. Equipped Tactical Item Slot ("我到底吃到什麼")
            y += 180f;
            bool hasItem = rig.Inventory != null && rig.Inventory.HasItem;
            Rect itemRect = new Rect(x, y, inner, 54f);
            Color itemBorder = hasItem ? TacticalUI.CyanAccent : TacticalUI.BorderSubtle;
            TacticalUI.DrawGlassPanel(itemRect, new Color(0.06f, 0.10f, 0.16f, 0.92f), itemBorder, hasItem ? 1.5f : 1.0f);

            if (hasItem)
            {
                string itemIcon = GetItemIcon(rig.Inventory.Slot);
                string itemName = Core.TacticalItemInfo.GetName(rig.Inventory.Slot);
                string itemDesc = Core.TacticalItemInfo.GetDescription(rig.Inventory.Slot);
                GUI.Label(new Rect(itemRect.x + 10f, itemRect.y + 5f, itemRect.width - 20f, 22f), "[F] 裝備道具: " + itemIcon + " " + itemName, itemTitleStyle);
                GUI.Label(new Rect(itemRect.x + 10f, itemRect.y + 28f, itemRect.width - 20f, 20f), "▶ 效果: " + itemDesc, subLabelStyle);
            }
            else
            {
                GUI.Label(new Rect(itemRect.x + 10f, itemRect.y + 5f, itemRect.width - 20f, 22f), "[F] 裝備道具: (空槽 - 尚未持有道具)", smallStyle);
                GUI.Label(new Rect(itemRect.x + 10f, itemRect.y + 28f, itemRect.width - 20f, 20f), "▶ 提示: 探索艙房地面尋找補給箱以獲得戰術物資", smallStyle);
            }

            // 6. Active Roguelite Perks & Abilities ("目前的能力是什麼")
            y += 62f;
            float perkBoxH = 26f + Mathf.Max(1, totalAbilities) * 22f + 4f;
            Rect perkRect = new Rect(x, y, inner, perkBoxH);
            Color perkBorder = totalAbilities > 0 ? TacticalUI.GoldAccent : TacticalUI.BorderSubtle;
            TacticalUI.DrawGlassPanel(perkRect, new Color(0.06f, 0.09f, 0.14f, 0.92f), perkBorder, totalAbilities > 0 ? 1.5f : 1.0f);

            string perkHeader = totalAbilities > 0
                ? "戰術被動能力 // ACTIVE PERKS (已啟動 " + totalAbilities + " 項):"
                : "戰術被動能力 // ACTIVE PERKS:";
            GUI.Label(new Rect(perkRect.x + 10f, perkRect.y + 4f, perkRect.width - 20f, 20f), perkHeader, perkTitleStyle);

            if (totalAbilities == 0)
            {
                GUI.Label(new Rect(perkRect.x + 10f, perkRect.y + 26f, perkRect.width - 20f, 20f), "◈ 無被動模組 (突破第 1 層迷宮後可 3 選 1)", smallStyle);
            }
            else
            {
                float py = perkRect.y + 26f;
                if (adrenalineActive)
                {
                    GUI.Label(new Rect(perkRect.x + 10f, py, perkRect.width - 20f, 20f), "⚡ 腎上腺素爆發中: 移動速度 +25% 且體力快速回復", subLabelStyle);
                    py += 22f;
                }
                if (Game.Run != null && Game.Run.ActiveCards != null)
                {
                    for (int c = 0; c < Game.Run.ActiveCards.Count; c++)
                    {
                        var card = Game.Run.ActiveCards[c];
                        GUI.Label(new Rect(perkRect.x + 10f, py, perkRect.width - 20f, 20f), "◈ " + card.Name + ": " + card.Description, subLabelStyle);
                        py += 22f;
                    }
                }
            }

            // 7. Keycap Controls Guide
            y += perkBoxH + 8f;
            if (rig.Id == 0)
            {
                GUI.Label(new Rect(x, y, inner, 20f), "WASD 移動 · Shift 衝刺 · Space 跳躍 · [F] 道具 · Esc 暫停", smallStyle);
                int oniCount = Game.Onis != null ? Game.Onis.Count : (Game.Oni != null ? 1 : 0);
                string soundLabel = "鬼怪巡邏: " + oniCount + " 隻 · " +
                    (GrayboxAudio.Instance != null && GrayboxAudio.Instance.Muted ? "[M] 靜音中" : "[M] 音效開");
                GUI.Label(new Rect(x, y + 20f, inner, 20f), "E 窺門 · " + soundLabel + " · R 重啟回合", smallStyle);
            }
            else
            {
                GUI.Label(new Rect(x, y, inner, 20f), "左搖桿 移動 · 右搖桿 視角 · R1 衝刺 · X 跳躍 · [F] 道具 · Start 暫停", smallStyle);
                GUI.Label(new Rect(x, y + 20f, inner, 20f), PadSlotConnected(rig) ? "手把已連線 (DualSense)" : "無手把 (請連線第2隻控制器)", smallStyle);
            }

            // Real-time Pick-up Toast Notification
            if (Time.time - rig.LastAcquiredTime < 3.5f && rig.LastAcquiredItem != Core.PickupType.None)
            {
                float elapsed = Time.time - rig.LastAcquiredTime;
                float alpha = elapsed < 2.8f ? 1f : Mathf.Clamp01((3.5f - elapsed) / 0.7f);
                Color oldGuiColor = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);

                float toastW = Mathf.Min(480f, half.width - 40f);
                Rect toastRect = new Rect(half.center.x - toastW * 0.5f, half.yMax - 110f, toastW, 52f);
                TacticalUI.DrawGlassPanel(toastRect, new Color(0.04f, 0.12f, 0.18f, 0.95f), TacticalUI.CyanAccent, 2.0f);

                string tIcon = GetItemIcon(rig.LastAcquiredItem);
                string tName = Core.TacticalItemInfo.GetName(rig.LastAcquiredItem);
                string tDesc = Core.TacticalItemInfo.GetDescription(rig.LastAcquiredItem);

                GUI.Label(new Rect(toastRect.x + 8f, toastRect.y + 4f, toastRect.width - 16f, 22f), "【 拾獲戰術道具 】" + tIcon + " " + tName, toastTitleStyle);
                GUI.Label(new Rect(toastRect.x + 8f, toastRect.y + 26f, toastRect.width - 16f, 20f), tDesc + "  (按 [F] 立即施放)", toastDescStyle);

                GUI.color = oldGuiColor;
            }

            // Swap Item Prompt if standing on another item
            if (rig.NearbyPickup != null && rig.Inventory != null && rig.Inventory.HasItem)
            {
                float promptW = Mathf.Min(420f, half.width - 40f);
                Rect promptRect = new Rect(half.center.x - promptW * 0.5f, half.yMax - 168f, promptW, 36f);
                TacticalUI.DrawGlassPanel(promptRect, new Color(0.12f, 0.08f, 0.02f, 0.92f), TacticalUI.AmberAccent, 1.5f);
                string nIcon = GetItemIcon(rig.NearbyPickup.Type);
                string nName = Core.TacticalItemInfo.GetName(rig.NearbyPickup.Type);
                GUI.Label(promptRect, "按 [E] 鍵將手持道具替換為 " + nIcon + " " + nName, toastDescStyle);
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
