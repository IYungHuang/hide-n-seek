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

        private const float PanelWidth = 440f;
        private const float BasePanelHeight = 256f;

        /// <summary>A player's HUD panel, kept inside their half of the screen.</summary>
        public static Rect PanelRect(Rect half)
        {
            float w = Mathf.Min(PanelWidth, half.width - 32f);
            float h = Mathf.Min(BasePanelHeight, half.height - 32f);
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

            if (Game.IsInIntermission)
            {
                DrawIntermissionScreen();
                return;
            }

            if (Game.Run != null)
            {
                string floorText = "◆ 第 " + Game.Run.CurrentFloor + " 層迷宮 // " + Game.Run.Difficulty.Name + " // 尋找逃脫出口 ◆";
                float bannerWidth = 460f;
                Rect bannerRect = new Rect(Screen.width * 0.5f - bannerWidth * 0.5f, 12f, bannerWidth, 40f);
                TacticalUI.DrawGlassPanel(bannerRect, TacticalUI.BgDark, TacticalUI.CyanAccent, 1.2f);
                GUI.Label(bannerRect, floorText, messageStyle);
            }

            int count = Game.Players.Count;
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

            if (!string.IsNullOrEmpty(Game.Message) && Game.Flow.Phase != Core.MatchPhase.Over)
            {
                float msgW = 680f;
                Rect msgRect = new Rect(Screen.width * 0.5f - msgW * 0.5f, 58f, msgW, 46f);
                TacticalUI.DrawGlassPanel(msgRect, TacticalUI.BgDark, TacticalUI.BorderSubtle, 1.2f);
                GUI.Label(msgRect, Game.Message, messageStyle);
            }

            if (Game.IsPaused)
            {
                DrawPauseOverlay();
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
                default:
                    return "BOX";
            }
        }

        internal static string GetShortItemSummary(Core.PickupType type)
        {
            switch (type)
            {
                case Core.PickupType.MedicalInjector:
                    return "[F] 使用 · 治癒 1 點生命與 50 體力";
                case Core.PickupType.AdrenalineShot:
                    return "[F] 使用 · 8 秒衝刺加速 +25%";
                case Core.PickupType.DecoyBeacon:
                    return "[F] 投擲 · 拋射金屬罐聲東擊西調虎離山";
                case Core.PickupType.LockpickKit:
                    return "[被動] 開鎖速度提升 2.5 倍且不消耗髮夾";
                case Core.PickupType.DoorJammer:
                    return "[F / 面門按 E] 安裝卡死門板 (抗魔王 3 次猛砸)";
                case Core.PickupType.SmokeGrenade:
                    return "[F] 投擲 · 爆發 3.5m 濃霧遮蔽魔王視線 5s";
                case Core.PickupType.TacticalFlashlight:
                    return "[F] 爆閃 · 強光致盲正面魔王 2.5s (電量有限)";
                case Core.PickupType.BlueKeycard:
                    return "[任務卡] 靠近氣壓防爆門自動解鎖刷卡槽";
                case Core.PickupType.RedKeycard:
                    return "[任務卡] 解鎖深層隔離艙最高權限門";
                case Core.PickupType.ManualCrank:
                    return "[任務工具] 插入格柵捲門齒輪箱手動升起";
                case Core.PickupType.FuseCell:
                    return "[任務耗材] 放入配電箱恢復電動門供電";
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

            bool simplified = Core.CrtScreen.SimplifiedFx;
            Rect body = new Rect(half.x + ChromeInset, half.y + ChromeInset, half.width - ChromeInset * 2f, half.height - ChromeInset * 2f);
            TacticalUI.DrawDeviceFrame(body);
            if (!simplified)
            {
                TacticalUI.DrawScanlines(half);
            }

            Core.CrtScreen tube = rig.Screen;
            if (tube != null && tube.Phase == Core.CrtPowerPhase.Off && !rig.IsActive)
            {
                GUI.Label(new Rect(half.x, half.center.y - 12f, half.width, 24f), "NO SIGNAL", chromeCenterStyle);
            }

            bool lit = tube == null || tube.Phase == Core.CrtPowerPhase.On || tube.Phase == Core.CrtPowerPhase.WarmUp;
            if (!lit)
            {
                return;
            }

            float rowY = body.yMax - 36f;
            Rect dot = new Rect(body.x + 14f, rowY + 5f, 8f, 8f);
            TacticalUI.DrawRecDot(dot, Core.CrtHudRules.RecLit(Time.unscaledTime));
            GUI.Label(new Rect(dot.xMax + 6f, rowY, 220f, 18f), "REC  " + Core.CrtHudRules.Timecode(Game.Stats.Seconds), chromeStyle);
            if (simplified)
            {
                return;
            }

            GUI.Label(new Rect(body.center.x - 36f, rowY, 90f, 18f), ModelTag, chromeStyle);
            GUI.Label(new Rect(body.xMax - 150f, rowY, 60f, 18f), "CH-0" + (rig.Id + 1), chromeStyle);
            TacticalUI.DrawSignalBars(new Rect(body.xMax - 80f, rowY + 2f, 30f, 14f), Core.CrtHudRules.SignalBars, Core.CrtHudRules.SignalBars);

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
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Core.CrtHudRules.PostAlpha(elapsed, false, ChromeTuning));
            for (int i = 0; i < lines; i++)
            {
                GUI.Label(new Rect(body.center.x - 60f, body.center.y - 24f + i * 20f, 140f, 20f), text[i], chromeStyle);
            }
            GUI.color = old;
        }

        private void DrawPlayer(PlayerRig rig, Rect half, bool labelled)
        {
            PlayerHealth health = rig.Health;
            PlayerPressure pressure = rig.Pressure;
            PlayerStamina stamina = rig.Stamina;

            int activeCardCount = (Game.Run != null && Game.Run.ActiveCards != null) ? Game.Run.ActiveCards.Count : 0;
            bool adrenalineActive = stamina != null && stamina.Modifiers.CountWith(Core.StatId.MoveSpeed, "Adrenaline") > 0;
            int totalAbilities = activeCardCount + (adrenalineActive ? 1 : 0);

            float perkSectionHeight = totalAbilities > 0 ? (36f + totalAbilities * 30f) : 0f;
            float totalPanelHeight = BasePanelHeight + perkSectionHeight;

            float w = Mathf.Min(PanelWidth, half.width - 32f);
            float h = Mathf.Min(totalPanelHeight, half.height - 32f);
            Rect panel = new Rect(half.x + 16f, half.y + 16f, w, h);
            float x = panel.x + 16f;
            float y = panel.y + 12f;
            float inner = panel.width - 32f;

            // Damage flash vignette
            if (Time.time - health.LastDamageTime < 0.25f)
            {
                Color oldColor = GUI.color;
                GUI.color = new Color(1f, 0.1f, 0.1f, 0.22f);
                GUI.DrawTexture(half, TacticalUI.WhiteTexture);
                GUI.color = oldColor;
            }

            DrawGrabCues(rig, half);

            // High-Tech Semi-Transparent Glass Container
            TacticalUI.DrawGlassPanel(panel, TacticalUI.BgDark, TacticalUI.BorderSubtle, 1.5f);

            // Row 1: Vital Integrity (HP Pips + Safe Countdown)
            GUI.Label(new Rect(x, y, 46f, 30f), "HP", labelStyle);
            Rect hpBarRect = new Rect(x + 48f, y + 2f, 150f, 26f);
            TacticalUI.DrawHealthBar(hpBarRect, health.Ratio, health.IsCritical);
            // Critical: the number turns red and "危急" sits on the bar itself; the room timer owns the right end of this row.
            Color labelOld = labelStyle.normal.textColor;
            if (health.IsCritical)
            {
                labelStyle.normal.textColor = TacticalUI.RedAccent;
                GUIStyle onBar = new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleCenter };
                GUI.Label(hpBarRect, "危急", onBar);
            }

            GUI.Label(new Rect(x + 206f, y, 70f, 30f), health.CurrentHealth + "/" + health.MaxHealth, labelStyle);
            labelStyle.normal.textColor = labelOld;

            // Sector Safe Time (Clean countdown timer)
            float remainingSafe = Mathf.Max(0f, pressure.SafeSeconds - pressure.CurrentRoomTime);
            if (remainingSafe < 25f)
            {
                string safeStr = "" + remainingSafe.ToString("0.0") + "s";
                Color safeColor = remainingSafe < 6f ? TacticalUI.RedAccent : TacticalUI.AmberAccent;
                GUIStyle timerStyle = new GUIStyle(labelStyle) { normal = { textColor = safeColor }, alignment = TextAnchor.MiddleRight };
                GUI.Label(new Rect(panel.xMax - 16f - 120f, y, 120f, 30f), safeStr, timerStyle);
            }

            // Row 2: Stamina Bar
            y += 36f;
            GUI.Label(new Rect(x, y, 54f, 26f), "體力", labelStyle);
            float staRatio = (stamina != null && stamina.Pool != null) ? Mathf.Clamp01(stamina.Pool.Ratio) : 1f;
            int injuries = stamina != null ? stamina.InjuryCount : 0;
            Color staColor = injuries > 0 ? TacticalUI.AmberAccent : TacticalUI.CyanAccent;

            float barWidth = inner - 175f;
            TacticalUI.DrawProgressBar(new Rect(x + 56f, y + 4f, barWidth, 18f), staRatio, staColor);
            int staPct = Mathf.RoundToInt(staRatio * 100f);

            string gaitStr = "";
            Color gaitColor = TacticalUI.TextMuted;
            if (rig.Controller != null)
            {
                if (rig.Controller.IsSliding)
                {
                    gaitStr = "滑行 (不耗)";
                    gaitColor = TacticalUI.CyanAccent;
                }
                else
                {
                    switch (rig.Controller.CurrentGait)
                    {
                        case Core.Gait.Sprint:
                            gaitStr = "衝刺 (-20)";
                            gaitColor = TacticalUI.RedAccent;
                            break;
                        case Core.Gait.Run:
                            gaitStr = "跑動 (-5)";
                            gaitColor = TacticalUI.AmberAccent;
                            break;
                        case Core.Gait.Walk:
                            gaitStr = "慢走 (+8)";
                            gaitColor = TacticalUI.GreenAccent;
                            break;
                        case Core.Gait.Crouch:
                            gaitStr = "蹲伏 (+8)";
                            gaitColor = TacticalUI.GreenAccent;
                            break;
                        default:
                            gaitStr = "靜止 (+15)";
                            gaitColor = TacticalUI.CyanAccent;
                            break;
                    }
                }
            }

            GUIStyle staPctStyle = new GUIStyle(labelStyle) { font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(19) };
            GUI.Label(new Rect(x + 62f + barWidth, y, 46f, 26f), staPct + "%", staPctStyle);

            GUIStyle gaitStyle = new GUIStyle(labelStyle) { normal = { textColor = gaitColor }, font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(17), alignment = TextAnchor.MiddleRight };
            GUI.Label(new Rect(x + 110f + barWidth, y, 65f, 26f), gaitStr, gaitStyle);

            if (injuries > 0)
            {
                GUIStyle injStyle = new GUIStyle(labelStyle) { normal = { textColor = TacticalUI.AmberAccent }, font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(19), alignment = TextAnchor.MiddleRight };
                GUI.Label(new Rect(panel.xMax - 16f - 100f, y - 28f, 100f, 24f), "負傷 x" + injuries, injStyle);
            }

            // Row 3: Mission Key Pouch & Lockpicking Equipment
            y += 34f;
            string keyPouchStr = "鑰匙包：";
            bool hasAnyKey = false;
            if (rig.HairpinCount > 0)
            {
                keyPouchStr += "髮夾x" + rig.HairpinCount + "  ";
                hasAnyKey = true;
            }
            if (rig.HasLockpickKit)
            {
                keyPouchStr += "開鎖組  ";
                hasAnyKey = true;
            }
            if (rig.Inventory != null)
            {
                if (rig.Inventory.HasKeyItem(Core.PickupType.BlueKeycard))
                {
                    keyPouchStr += "藍卡  ";
                    hasAnyKey = true;
                }
                if (rig.Inventory.HasKeyItem(Core.PickupType.RedKeycard))
                {
                    keyPouchStr += "紅卡  ";
                    hasAnyKey = true;
                }
                if (rig.Inventory.HasKeyItem(Core.PickupType.ManualCrank))
                {
                    keyPouchStr += "曲柄  ";
                    hasAnyKey = true;
                }
                if (rig.Inventory.HasKeyItem(Core.PickupType.FuseCell))
                {
                    keyPouchStr += "保險絲  ";
                    hasAnyKey = true;
                }
            }
            if (!hasAnyKey)
            {
                keyPouchStr += "(空)";
            }
            Color pinColor = hasAnyKey ? TacticalUI.GoldAccent : TacticalUI.TextMuted;
            GUIStyle pinStyle = new GUIStyle(labelStyle) { normal = { textColor = pinColor }, font = TacticalUI.Font, fontSize = TacticalUI.LegacyFontSize(19) };
            GUI.Label(new Rect(x, y, inner, 24f), keyPouchStr, pinStyle);

            // Row 4: Tactical Equipment Backpack Slots ([1] [2] [3] [4])
            y += 28f;
            float tabGap = 8f;
            float tabW = (inner - tabGap * 3f) / Core.PlayerInventory.SlotCount;
            float tabH = 32f;
            bool hasBackpack = rig.Inventory != null && rig.Inventory.HasBackpack;
            for (int s = 0; s < Core.PlayerInventory.SlotCount; s++)
            {
                Rect tabRect = new Rect(x + s * (tabW + tabGap), y, tabW, tabH);
                bool isUnlocked = (rig.Inventory != null) && (s < rig.Inventory.UnlockedSlots);
                bool isSelected = (rig.Inventory != null && rig.Inventory.SelectedIndex == s);
                Core.PickupType slotItem = (rig.Inventory != null && s < rig.Inventory.Slots.Length) ? rig.Inventory.Slots[s] : Core.PickupType.None;

                if (!isUnlocked)
                {
                    TacticalUI.DrawGlassPanel(tabRect, new Color(0.04f, 0.06f, 0.08f, 0.65f), new Color(0.14f, 0.17f, 0.20f, 0.40f), 1.0f);
                    string tabText = "[" + (s + 1) + "] LCK";
                    GUI.Label(tabRect, tabText, slotTabStyle);
                }
                else
                {
                    Color tabBg = isSelected ? new Color(0.10f, 0.22f, 0.32f, 0.95f) : new Color(0.05f, 0.08f, 0.12f, 0.90f);
                    Color tabBorder = isSelected ? TacticalUI.CyanAccent : (slotItem != Core.PickupType.None ? TacticalUI.BorderSubtle : new Color(0.18f, 0.22f, 0.26f, 0.45f));
                    TacticalUI.DrawGlassPanel(tabRect, tabBg, tabBorder, isSelected ? 2.0f : 1.0f);

                    string tabText = "[" + (s + 1) + "] " + (slotItem != Core.PickupType.None ? GetItemIcon(slotItem) : "—");
                    GUI.Label(tabRect, tabText, isSelected ? slotTabSelectedStyle : slotTabStyle);
                }
            }

            // Row 5: Current Selected Slot Detail Card
            y += 38f;
            bool hasItem = rig.Inventory != null && rig.Inventory.HasItem;
            Rect itemRect = new Rect(x, y, inner, 58f);
            Color itemBorder = hasItem ? TacticalUI.CyanAccent : TacticalUI.BorderSubtle;
            TacticalUI.DrawGlassPanel(itemRect, new Color(0.06f, 0.10f, 0.16f, 0.94f), itemBorder, hasItem ? 1.5f : 1.0f);

            if (hasItem)
            {
                string itemIcon = GetItemIcon(rig.Inventory.Slot);
                string itemName = Core.TacticalItemInfo.GetName(rig.Inventory.Slot);
                if (rig.Inventory.Slot == Core.PickupType.TacticalFlashlight && rig.Flashlight != null)
                {
                    itemName += " (電量: " + rig.Flashlight.BatteryCharges + "/3)";
                }
                string shortDesc = GetShortItemSummary(rig.Inventory.Slot);
                string headerTag = hasBackpack ? "[F] 裝備中" : "[F] 手持道具";
                GUI.Label(new Rect(itemRect.x + 12f, itemRect.y + 4f, itemRect.width - 24f, 26f), headerTag + " · " + itemIcon + " " + itemName, itemTitleStyle);
                GUI.Label(new Rect(itemRect.x + 12f, itemRect.y + 30f, itemRect.width - 24f, 22f), shortDesc, itemSubStyle);
            }
            else
            {
                int currentSlotNum = rig.Inventory != null ? (rig.Inventory.SelectedIndex + 1) : 1;
                string slotHeader = hasBackpack ? ("[F] 第 " + currentSlotNum + " 欄：(空)") : "[F] 手持道具：(空)";
                string slotHint = hasBackpack
                    ? "按 1~4 / 滾輪切換 · 對地面道具按 E 收納"
                    : "對準地面道具按 E 拾取 · 通過第 1 層解鎖 4 欄戰術腰帶";
                GUI.Label(new Rect(itemRect.x + 12f, itemRect.y + 5f, itemRect.width - 24f, 26f), slotHeader, emptySlotStyle);
                GUI.Label(new Rect(itemRect.x + 12f, itemRect.y + 30f, itemRect.width - 24f, 22f), slotHint, itemSubStyle);
            }

            // Row 6: Active Abilities / Perks ("目前的能力是什麼" - Only shown if active!)
            if (totalAbilities > 0)
            {
                y += 66f;
                float perkBoxH = 30f + totalAbilities * 28f;
                Rect perkRect = new Rect(x, y, inner, perkBoxH);
                TacticalUI.DrawGlassPanel(perkRect, new Color(0.08f, 0.11f, 0.16f, 0.94f), TacticalUI.GoldAccent, 1.5f);

                GUI.Label(new Rect(perkRect.x + 12f, perkRect.y + 4f, perkRect.width - 24f, 24f), "戰術能力加成 // ACTIVE PERKS:", perkBadgeStyle);

                float py = perkRect.y + 30f;
                if (adrenalineActive)
                {
                    GUI.Label(new Rect(perkRect.x + 12f, py, perkRect.width - 24f, 24f), "腎上腺素爆發 (+25% 移速 · 快速回體)", itemTitleStyle);
                    py += 28f;
                }
                if (Game.Run != null && Game.Run.ActiveCards != null)
                {
                    for (int c = 0; c < Game.Run.ActiveCards.Count; c++)
                    {
                        var card = Game.Run.ActiveCards[c];
                        string summary = GetShortPerkSummary(card);
                        GUI.Label(new Rect(perkRect.x + 12f, py, perkRect.width - 24f, 24f), "◆ " + card.Name + " (" + summary + ")", labelStyle);
                        py += 28f;
                    }
                }
            }

            // Real-time Pick-up Toast Notification (Large 30pt & 22pt)
            if (Time.time - rig.LastAcquiredTime < 3.5f && rig.LastAcquiredItem != Core.PickupType.None)
            {
                float elapsed = Time.time - rig.LastAcquiredTime;
                float alpha = elapsed < 2.7f ? 1f : Mathf.Clamp01((3.5f - elapsed) / 0.8f);
                Color oldGuiColor = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);

                float toastW = Mathf.Min(560f, half.width - 40f);
                Rect toastRect = new Rect(half.center.x - toastW * 0.5f, half.yMax - 130f, toastW, 68f);
                TacticalUI.DrawGlassPanel(toastRect, new Color(0.04f, 0.12f, 0.18f, 0.96f), TacticalUI.CyanAccent, 2.0f);

                string tIcon = GetItemIcon(rig.LastAcquiredItem);
                string tName = Core.TacticalItemInfo.GetName(rig.LastAcquiredItem);
                string tDesc = Core.TacticalItemInfo.GetDescription(rig.LastAcquiredItem);

                GUI.Label(new Rect(toastRect.x + 8f, toastRect.y + 6f, toastRect.width - 16f, 32f), "【 拾獲道具 】" + tIcon + " " + tName, toastTitleStyle);
                GUI.Label(new Rect(toastRect.x + 8f, toastRect.y + 38f, toastRect.width - 16f, 24f), tDesc + "  [按 F 使用]", toastDescStyle);

                GUI.color = oldGuiColor;
            }
            else if (Time.time - rig.LastAcquiredTime < 3.2f && rig.HairpinCount > 0)
            {
                float elapsed = Time.time - rig.LastAcquiredTime;
                float alpha = elapsed < 2.5f ? 1f : Mathf.Clamp01((3.2f - elapsed) / 0.7f);
                Color oldGuiColor = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);

                float toastW = Mathf.Min(560f, half.width - 40f);
                Rect toastRect = new Rect(half.center.x - toastW * 0.5f, half.yMax - 130f, toastW, 68f);
                TacticalUI.DrawGlassPanel(toastRect, new Color(0.05f, 0.12f, 0.08f, 0.96f), TacticalUI.GoldAccent, 2.0f);

                GUI.Label(new Rect(toastRect.x + 8f, toastRect.y + 6f, toastRect.width - 16f, 32f), "【 拾獲開鎖物資 】開鎖髮夾 +1", toastTitleStyle);
                GUI.Label(new Rect(toastRect.x + 8f, toastRect.y + 38f, toastRect.width - 16f, 24f), "可用於解鎖逃生防爆大門 (目前持有: x" + rig.HairpinCount + ")", toastDescStyle);

                GUI.color = oldGuiColor;
            }

            // Exit Gate Holdout & Lockpicking Interaction Overlays
            if (ExitGate.Instance != null)
            {
                var gate = ExitGate.Instance;
                var state = gate.State;

                // 1. Top Emergency Alarm Holdout Banner
                if (state.Stage == Core.ExtractionStage.Opening)
                {
                    float bannerW = Mathf.Min(620f, half.width - 40f);
                    Rect bannerRect = new Rect(half.center.x - bannerW * 0.5f, half.y + 18f, bannerW, 68f);
                    TacticalUI.DrawGlassPanel(bannerRect, new Color(0.24f, 0.04f, 0.04f, 0.96f), TacticalUI.RedAccent, 2.5f);
                    string secStr = state.RemainingGateSeconds.ToString("0.0") + "s";
                    GUI.Label(new Rect(bannerRect.x, bannerRect.y + 6f, bannerRect.width, 28f), "逃生警報已觸發！魔王正在逼近！", toastTitleStyle);
                    GUI.Label(new Rect(bannerRect.x, bannerRect.y + 34f, bannerRect.width, 24f), "防爆閘門液壓開啟中：" + secStr + "  [就地掩護！]", toastDescStyle);
                }
                else if (state.Stage == Core.ExtractionStage.Escaping)
                {
                    float bannerW = Mathf.Min(520f, half.width - 40f);
                    Rect bannerRect = new Rect(half.center.x - bannerW * 0.5f, half.y + 18f, bannerW, 56f);
                    TacticalUI.DrawGlassPanel(bannerRect, new Color(0.04f, 0.20f, 0.08f, 0.96f), TacticalUI.GreenAccent, 2.0f);
                    GUI.Label(new Rect(bannerRect.x, bannerRect.y + 6f, bannerRect.width, 26f), "閘門已開啟 — 立即撤離！", toastTitleStyle);
                    GUI.Label(new Rect(bannerRect.x, bannerRect.y + 30f, bannerRect.width, 20f), "穿過閘門進入撤離光圈", toastDescStyle);
                }

                // 2. Lockpicking & Locked Prompt near gate
                if (gate.IsPlayerInRange(rig))
                {
                    if (state.Stage == Core.ExtractionStage.Lockpicking)
                    {
                        float pickW = Mathf.Min(480f, half.width - 40f);
                        Rect pickRect = new Rect(half.center.x - pickW * 0.5f, half.center.y + 45f, pickW, 68f);
                        TacticalUI.DrawGlassPanel(pickRect, new Color(0.06f, 0.12f, 0.18f, 0.96f), TacticalUI.AmberAccent, 2.0f);
                        int pct = Mathf.RoundToInt(state.PickProgress * 100f);
                        string pickTitle = rig.HasLockpickKit ? ("專業工具包開鎖中... " + pct + "%") : ("撥動鎖芯開鎖中... " + pct + "%");
                        GUI.Label(new Rect(pickRect.x, pickRect.y + 8f, pickRect.width, 24f), pickTitle, itemTitleStyle);
                        TacticalUI.DrawProgressBar(new Rect(pickRect.x + 24f, pickRect.y + 38f, pickRect.width - 48f, 16f), state.PickProgress, TacticalUI.AmberAccent);
                    }
                    else if (state.Stage == Core.ExtractionStage.Locked)
                    {
                        float promptW = Mathf.Min(560f, half.width - 40f);
                        Rect promptRect = new Rect(half.center.x - promptW * 0.5f, half.center.y + 55f, promptW, 60f);
                        if (rig.HasLockpickKit || rig.HairpinCount > 0)
                        {
                            TacticalUI.DrawGlassPanel(promptRect, new Color(0.04f, 0.14f, 0.10f, 0.96f), TacticalUI.CyanAccent, 2.0f);
                            string toolText = rig.HasLockpickKit
                                ? "【長按 E】使用專業工具包開鎖 (極速 1.5s)"
                                : ("【長按 E】使用開鎖髮夾開鎖 (持有髮夾: x" + rig.HairpinCount + ")");
                            GUI.Label(new Rect(promptRect.x, promptRect.y + 6f, promptRect.width, 24f), "逃生閘門已加鎖鎖死", toastTitleStyle);
                            GUI.Label(new Rect(promptRect.x, promptRect.y + 32f, promptRect.width, 22f), toolText, toastDescStyle);
                        }
                        else
                        {
                            TacticalUI.DrawGlassPanel(promptRect, new Color(0.18f, 0.04f, 0.04f, 0.96f), TacticalUI.RedAccent, 2.0f);
                            GUI.Label(new Rect(promptRect.x, promptRect.y + 6f, promptRect.width, 24f), "逃生閘門已鎖死！", toastTitleStyle);
                            GUI.Label(new Rect(promptRect.x, promptRect.y + 32f, promptRect.width, 22f), "需要在迷宮房間中搜尋【開鎖髮夾】或【開鎖工具包】！", toastDescStyle);
                        }
                    }
                }
            }

            // Barricade Door Prompt when holding DoorJammer and facing a door
            if (rig.Inventory != null && rig.Inventory.Slot == Core.PickupType.DoorJammer && rig.Peek != null)
            {
                Door targetDoor = rig.Peek.FindDoor();
                if (targetDoor != null && targetDoor.IsClosed && !targetDoor.IsBarricaded)
                {
                    float promptW = Mathf.Min(480f, half.width - 40f);
                    Rect promptRect = new Rect(half.center.x - promptW * 0.5f, half.yMax - 250f, promptW, 46f);
                    TacticalUI.DrawGlassPanel(promptRect, new Color(0.16f, 0.08f, 0.02f, 0.96f), TacticalUI.AmberAccent, 2.0f);
                    GUI.Label(promptRect, "【按 F 鍵】安裝戰術阻門器 (卡死門板 · 抗 3 次猛撞)", toastDescStyle);
                }
            }

            // Pickup / Swap Item Prompt if standing on an item
            if (rig.NearbyPickup != null && rig.Inventory != null)
            {
                float promptW = Mathf.Min(520f, half.width - 40f);
                Rect promptRect = new Rect(half.center.x - promptW * 0.5f, half.yMax - 195f, promptW, 44f);
                TacticalUI.DrawGlassPanel(promptRect, new Color(0.14f, 0.09f, 0.02f, 0.94f), TacticalUI.AmberAccent, 1.8f);
                string nIcon = GetItemIcon(rig.NearbyPickup.Type);
                string nName = Core.TacticalItemInfo.GetName(rig.NearbyPickup.Type);

                string promptMsg;
                if (Core.TacticalItemInfo.IsKeyItem(rig.NearbyPickup.Type))
                {
                    promptMsg = "按 [E] 拾取任務關鍵物品 " + nIcon + " " + nName + " (直接入袋)";
                }
                else if (!hasBackpack)
                {
                    if (rig.Inventory.Slot == Core.PickupType.None)
                        promptMsg = "按 [E] 拾取手持 " + nIcon + " " + nName;
                    else
                        promptMsg = "按 [E] 置換手持道具為 " + nIcon + " " + nName;
                }
                else if (rig.Inventory.Slots[rig.Inventory.SelectedIndex] == Core.PickupType.None)
                {
                    promptMsg = "按 [E] 拾取 " + nIcon + " " + nName + " (裝備至第 " + (rig.Inventory.SelectedIndex + 1) + " 欄)";
                }
                else
                {
                    bool hasEmpty = false;
                    for (int s = 0; s < rig.Inventory.UnlockedSlots; s++)
                    {
                        if (rig.Inventory.Slots[s] == Core.PickupType.None) { hasEmpty = true; break; }
                    }
                    if (hasEmpty)
                    {
                        promptMsg = "按 [E] 拾取 " + nIcon + " " + nName + " (收納至背包空位)";
                    }
                    else
                    {
                        promptMsg = "背包已滿 · 按 [E] 置換第 " + (rig.Inventory.SelectedIndex + 1) + " 欄為 " + nIcon + " " + nName;
                    }
                }
                GUI.Label(promptRect, promptMsg, toastDescStyle);
            }

            // Prompt when near a Turnstile Gate
            Door nearTurnstile = null;
            float nearTurnstileDist = 2.4f;
            if (Game != null && Game.Map != null && Game.Map.Doors != null)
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

                float promptW = Mathf.Min(560f, half.width - 40f);
                Rect turnstilePromptRect = new Rect(half.center.x - promptW * 0.5f, half.yMax - 250f, promptW, 46f);

                if (dotNormal < 0.15f) // Room A (entrance side)
                {
                    TacticalUI.DrawGlassPanel(turnstilePromptRect, new Color(0.04f, 0.16f, 0.10f, 0.95f), TacticalUI.GreenAccent, 2.0f);
                    GUI.Label(turnstilePromptRect, "【單向旋轉安全閥門】向前推動進入 · 機械棘輪單向鎖定 (不可逆)", toastDescStyle);
                }
                else // Room B (exit/locked side)
                {
                    TacticalUI.DrawGlassPanel(turnstilePromptRect, new Color(0.20f, 0.05f, 0.05f, 0.95f), TacticalUI.RedAccent, 2.0f);
                    GUI.Label(turnstilePromptRect, "【安全閥門反向鎖死】棘輪機構單向咬死 · 無法逆向返回！", toastDescStyle);
                }
            }

            // Prompt when near a Roll-up Grate
            Door nearGrate = null;
            float nearGrateDist = 2.5f;
            if (Game != null && Game.Map != null && Game.Map.Doors != null)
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
                float promptW = Mathf.Min(560f, half.width - 40f);
                Rect gratePromptRect = new Rect(half.center.x - promptW * 0.5f, half.yMax - 250f, promptW, 52f);

                if (hasCrank)
                {
                    if (nearGrate.GrateLiftProgress > 0f && nearGrate.GrateLiftProgress < 1f)
                    {
                        TacticalUI.DrawGlassPanel(gratePromptRect, new Color(0.16f, 0.12f, 0.04f, 0.95f), TacticalUI.AmberAccent, 2.0f);
                        int pct = Mathf.RoundToInt(nearGrate.GrateLiftProgress * 100f);
                        GUI.Label(new Rect(gratePromptRect.x, gratePromptRect.y + 4f, gratePromptRect.width, 22f), "齒輪曲柄轉動升起中... " + pct + "%", toastDescStyle);
                        TacticalUI.DrawProgressBar(new Rect(gratePromptRect.x + 20f, gratePromptRect.y + 28f, gratePromptRect.width - 40f, 14f), nearGrate.GrateLiftProgress, TacticalUI.GoldAccent);
                    }
                    else
                    {
                        TacticalUI.DrawGlassPanel(gratePromptRect, new Color(0.04f, 0.14f, 0.18f, 0.95f), TacticalUI.CyanAccent, 2.0f);
                        GUI.Label(new Rect(gratePromptRect.x, gratePromptRect.y + 4f, gratePromptRect.width, 22f), "【長按 E】插入手動曲柄旋轉齒輪升起捲門", toastTitleStyle);
                        GUI.Label(new Rect(gratePromptRect.x, gratePromptRect.y + 26f, gratePromptRect.width, 22f), "或【蹲下 C】/ 衝刺按跳【滑行鑽過門底】逃生！", toastDescStyle);
                    }
                }
                else
                {
                    TacticalUI.DrawGlassPanel(gratePromptRect, new Color(0.18f, 0.08f, 0.02f, 0.95f), TacticalUI.AmberAccent, 2.0f);
                    GUI.Label(new Rect(gratePromptRect.x, gratePromptRect.y + 4f, gratePromptRect.width, 22f), "【重型格柵捲門】需搜尋【手動曲柄】升起", toastTitleStyle);
                    GUI.Label(new Rect(gratePromptRect.x, gratePromptRect.y + 26f, gratePromptRect.width, 22f), "或【蹲下 C】/ 衝刺按跳【滑行鑽過門底 1.2m 縫隙】脫逃！", toastDescStyle);
                }
            }

            // Prompt when near a Bulkhead Door
            Door nearBulkhead = null;
            float nearBulkheadDist = 2.5f;
            if (Game != null && Game.Map != null && Game.Map.Doors != null)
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
                float promptW = Mathf.Min(560f, half.width - 40f);
                Rect bhPromptRect = new Rect(half.center.x - promptW * 0.5f, half.yMax - 250f, promptW, 52f);

                if (nearBulkhead.RequiresFuse && !nearBulkhead.HasPower)
                {
                    bool hasFuse = rig.Inventory != null && rig.Inventory.HasKeyItem(Core.PickupType.FuseCell);
                    if (hasFuse)
                    {
                        TacticalUI.DrawGlassPanel(bhPromptRect, new Color(0.18f, 0.12f, 0.04f, 0.95f), TacticalUI.AmberAccent, 2.0f);
                        GUI.Label(new Rect(bhPromptRect.x, bhPromptRect.y + 4f, bhPromptRect.width, 22f), "【配電箱保險絲燒毀】按 [E] 裝填【高壓保險絲】", toastTitleStyle);
                        GUI.Label(new Rect(bhPromptRect.x, bhPromptRect.y + 26f, bhPromptRect.width, 22f), "修復電路以啟動雙開氣動防爆門系統", toastDescStyle);
                    }
                    else
                    {
                        TacticalUI.DrawGlassPanel(bhPromptRect, new Color(0.20f, 0.06f, 0.06f, 0.95f), TacticalUI.RedAccent, 2.0f);
                        GUI.Label(new Rect(bhPromptRect.x, bhPromptRect.y + 4f, bhPromptRect.width, 22f), "【防爆門斷電鎖死】配電箱保險絲燒斷", toastTitleStyle);
                        GUI.Label(new Rect(bhPromptRect.x, bhPromptRect.y + 26f, bhPromptRect.width, 22f), "請搜尋迷宮房間尋找【高壓保險絲】更換供電", toastDescStyle);
                    }
                }
                else
                {
                    bool hasCard = rig.Inventory != null && rig.Inventory.HasKeyItem(nearBulkhead.RequiredKeycard);
                    string cardName = Core.TacticalItemInfo.GetName(nearBulkhead.RequiredKeycard);
                    if (nearBulkhead.IsBulkheadOpen)
                    {
                        TacticalUI.DrawGlassPanel(bhPromptRect, new Color(0.04f, 0.16f, 0.10f, 0.95f), TacticalUI.GreenAccent, 2.0f);
                        GUI.Label(new Rect(bhPromptRect.x, bhPromptRect.y + 4f, bhPromptRect.width, 22f), "【氣壓雙開防爆門 · 通行中】按 [E] 氣密閉鎖", toastTitleStyle);
                        GUI.Label(new Rect(bhPromptRect.x, bhPromptRect.y + 26f, bhPromptRect.width, 22f), "可關閉防爆門隔絕魔王追擊", toastDescStyle);
                    }
                    else if (hasCard)
                    {
                        TacticalUI.DrawGlassPanel(bhPromptRect, new Color(0.04f, 0.14f, 0.18f, 0.95f), TacticalUI.CyanAccent, 2.0f);
                        GUI.Label(new Rect(bhPromptRect.x, bhPromptRect.y + 4f, bhPromptRect.width, 22f), "【氣壓防爆門】按 [E] 感應【" + cardName + "】開啟", toastTitleStyle);
                        GUI.Label(new Rect(bhPromptRect.x, bhPromptRect.y + 26f, bhPromptRect.width, 22f), "RFID 授權通過 · 氣動活塞雙向卸壓滑動", toastDescStyle);
                    }
                    else
                    {
                        TacticalUI.DrawGlassPanel(bhPromptRect, new Color(0.20f, 0.06f, 0.06f, 0.95f), TacticalUI.RedAccent, 2.0f);
                        GUI.Label(new Rect(bhPromptRect.x, bhPromptRect.y + 4f, bhPromptRect.width, 22f), "【需要 " + cardName + "】安全許可不足", toastTitleStyle);
                        GUI.Label(new Rect(bhPromptRect.x, bhPromptRect.y + 26f, bhPromptRect.width, 22f), "RFID 終端拒絕通行 · 請在迷宮搜尋門禁卡", toastDescStyle);
                    }
                }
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
                if (pressure.IsStandingOnSpikeFloor)
                {
                    GUI.Label(
                        new Rect(half.center.x - 280f, half.yMax - 140f, 560f, 50f),
                        "停留過久 · 地刺啟動 ",
                        warningStyle
                    );
                }
                else
                {
                    GUIStyle safeStyle = new GUIStyle(warningStyle) { normal = { textColor = TacticalUI.CyanAccent } };
                    GUI.Label(
                        new Rect(half.center.x - 280f, half.yMax - 140f, 560f, 50f),
                        "避難於高處 · 地刺傷害無效 ",
                        safeStyle
                    );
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
                Color old = GUI.color;
                GUI.color = new Color(0.9f, 0.05f, 0.05f, 0.16f);
                GUI.DrawTexture(half, TacticalUI.WhiteTexture);
                GUI.color = old;
                GUIStyle tired = new GUIStyle(warningStyle) { normal = { textColor = TacticalUI.RedAccent } };
                GUI.Label(new Rect(half.center.x - 280f, half.yMax - 200f, 560f, 50f), "太累了 · 倒下就爬不起來", tired);
            }

            if (grab.HasHint)
            {
                GUI.Label(new Rect(half.center.x - 320f, half.yMax - 260f, 640f, 50f), grab.Hint, warningStyle);
            }
        }

        private void DrawPauseOverlay()
        {
            // Dark Backdrop
            Color oldColor = GUI.color;
            GUI.color = new Color(0.02f, 0.04f, 0.07f, 0.95f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), TacticalUI.WhiteTexture);
            GUI.color = oldColor;

            float centerX = Screen.width * 0.5f;
            float topY = 40f;

            GUI.Label(new Rect(0f, topY, Screen.width, 52f), "// 任務暫停 · 戰術檔案 TACTICAL DOSSIER //", pauseTitleStyle);
            GUI.Label(new Rect(0f, topY + 52f, Screen.width, 30f), "滑鼠游標已解鎖 · 隨時按 [Esc] 返回遊戲", pauseTextStyle);
            GUI.Label(new Rect(0f, topY + 76f, Screen.width, 24f),
                "減少畫面晃動：" + (PlayerCameraBob.ReduceMotion ? "開" : "關") + " [V]　　螢幕特效：" + (Core.CrtScreen.SimplifiedFx ? "簡化" : "完整") + " [B]", pauseTextStyle);

            // Two Information Glass Panels: Controls & Status
            float colWidth = Mathf.Min(480f, Screen.width * 0.44f);
            float colHeight = 350f;
            float gap = 24f;
            float startX = centerX - colWidth - gap * 0.5f;
            float cardY = topY + 108f;

            // Column 1: Controls Manual
            Rect col1 = new Rect(startX, cardY, colWidth, colHeight);
            TacticalUI.DrawGlassPanel(col1, TacticalUI.BgCard, TacticalUI.CyanAccent, 1.5f);
            GUI.Label(new Rect(col1.x + 16f, col1.y + 14f, col1.width - 32f, 28f), "操作控制指南 CONTROLS", pauseHeaderStyle);

            string[] controls = new[]
            {
                "【 W / A / S / D 】  前後左右移動",
                "【 Shift 鍵 】  衝刺快跑 (消耗體力)",
                "【 Ctrl 鍵 】   靜音慢走 (無腳步聲)",
                "【 Space 空白鍵 】  跳躍 / 滑行 (衝刺中按跳)",
                "【 1 / 2 / 3 / 4 / 滾輪 】 切換戰術背包欄位",
                "【 E 鍵 】     窺視門縫 / 拾取收納道具",
                "【 F 鍵 】     使用當前手持戰術道具",
                "【 Tab 鍵 】   切換全景俯瞰地圖 (單人/陣亡)"
            };

            for (int i = 0; i < controls.Length; i++)
            {
                GUI.Label(new Rect(col1.x + 18f, col1.y + 50f + i * 35f, col1.width - 36f, 28f), controls[i], pauseItemStyle);
            }

            // Column 2: Tactical Status & Active Perks
            Rect col2 = new Rect(startX + colWidth + gap, cardY, colWidth, colHeight);
            TacticalUI.DrawGlassPanel(col2, TacticalUI.BgCard, TacticalUI.GoldAccent, 1.5f);
            GUI.Label(new Rect(col2.x + 16f, col2.y + 14f, col2.width - 32f, 28f), "當前裝備與戰術能力 STATUS", pauseHeaderStyle);

            // Backpack 4 slots summary
            PlayerRig p1 = Game.Players != null && Game.Players.Count > 0 ? Game.Players[0] : null;
            string backpackInfo = "背包欄位：";
            if (p1 != null && p1.Inventory != null)
            {
                for (int s = 0; s < Core.PlayerInventory.SlotCount; s++)
                {
                    Core.PickupType it = p1.Inventory.Slots[s];
                    string prefix = (s == p1.Inventory.SelectedIndex) ? ">" : "";
                    string itemLabel = it != Core.PickupType.None ? (GetItemIcon(it) + " " + Core.TacticalItemInfo.GetName(it)) : "—";
                    backpackInfo += prefix + "[" + (s + 1) + ":" + itemLabel + "] ";
                }
            }
            else
            {
                backpackInfo += "(空)";
            }
            GUI.Label(new Rect(col2.x + 18f, col2.y + 48f, col2.width - 36f, 28f), backpackInfo, pauseItemStyle);

            // Mission Key Pouch
            string keyInfo = "鑰匙包：";
            if (p1 != null && p1.Inventory != null)
            {
                bool hasK = false;
                if (p1.HairpinCount > 0) { keyInfo += "髮夾x" + p1.HairpinCount + " "; hasK = true; }
                if (p1.HasLockpickKit) { keyInfo += "開鎖組 "; hasK = true; }
                if (p1.Inventory.HasKeyItem(Core.PickupType.BlueKeycard)) { keyInfo += "藍卡 "; hasK = true; }
                if (p1.Inventory.HasKeyItem(Core.PickupType.RedKeycard)) { keyInfo += "紅卡 "; hasK = true; }
                if (p1.Inventory.HasKeyItem(Core.PickupType.ManualCrank)) { keyInfo += "曲柄 "; hasK = true; }
                if (p1.Inventory.HasKeyItem(Core.PickupType.FuseCell)) { keyInfo += "保險絲 "; hasK = true; }
                if (!hasK) keyInfo += "(空)";
            }
            GUI.Label(new Rect(col2.x + 18f, col2.y + 78f, col2.width - 36f, 28f), keyInfo, pauseItemStyle);

            // Active cards
            var activeCards = Game.Run != null ? Game.Run.ActiveCards : null;
            string perkHeader = "已啟動戰術模組 (" + (activeCards != null ? activeCards.Count : 0) + " 項)：";
            GUI.Label(new Rect(col2.x + 18f, col2.y + 116f, col2.width - 36f, 28f), perkHeader, pauseHeaderStyle);

            if (activeCards == null || activeCards.Count == 0)
            {
                GUI.Label(new Rect(col2.x + 18f, col2.y + 150f, col2.width - 36f, 28f), "◆ 尚未解鎖被動能力 (突破第 1 層後可 3 選 1)", pauseItemStyle);
            }
            else
            {
                float aY = col2.y + 150f;
                for (int c = 0; c < activeCards.Count && c < 5; c++)
                {
                    var card = activeCards[c];
                    GUI.Label(new Rect(col2.x + 18f, aY, col2.width - 36f, 32f), "◆ " + card.Name + "：" + card.Description, pauseItemStyle);
                    aY += 34f;
                }
            }

            // Bottom action buttons
            float btnWidth = 260f;
            float btnHeight = 54f;
            float btnGap = 20f;
            float totalBtnW = btnWidth * 3 + btnGap * 2;
            float btnStartX = centerX - totalBtnW * 0.5f;
            float btnY = cardY + colHeight + 35f;

            if (GUI.Button(new Rect(btnStartX, btnY, btnWidth, btnHeight), "繼續遊戲 RESUME (Esc)", pauseButtonStyle))
            {
                Game.TogglePause();
            }

            if (GUI.Button(new Rect(btnStartX + btnWidth + btnGap, btnY, btnWidth, btnHeight), "重新挑戰 RESTART (R)", pauseButtonStyle))
            {
                Game.ResetRound();
            }

            Rect quitRect = new Rect(btnStartX + (btnWidth + btnGap) * 2, btnY, btnWidth, btnHeight);
            Event currentEvent = Event.current;
            bool quitClicked = GUI.Button(quitRect, "退出遊戲 QUIT (Q)", pauseButtonStyle) ||
                (currentEvent != null && currentEvent.type == EventType.MouseDown && quitRect.Contains(currentEvent.mousePosition));

            if (quitClicked)
            {
                Game.QuitGame();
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
            string label = ready ? "啟動電梯 · 出發準備就緒 [Space]" : "請先選擇一項被動模組";
            if (GUI.Button(rect, label, cardButtonStyle))
            {
                swapPlayer = -1;
                swapSlot = -1;
                Game.AdvanceFromIntermission();
                GUI.enabled = oldEnabled;
                GUIUtility.ExitGUI();
                return;
            }

            GUI.enabled = oldEnabled;
        }
    }
}
