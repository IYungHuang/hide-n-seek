using System;
using System.Collections.Generic;
using System.Text;

namespace HideNSeek.Core
{
    /// <summary>Controller glyph style shown in prompts and menus.</summary>
    public enum GamepadGlyphStyle
    {
        DualSense,
        Xbox,
        Switch
    }

    /// <summary>Physical gamepad buttons supported for remapping.</summary>
    public enum GamepadButtonId
    {
        South,
        East,
        West,
        North,
        LeftShoulder,
        RightShoulder,
        LeftTrigger,
        RightTrigger,
        LeftStick,
        RightStick,
        DpadUp,
        DpadDown,
        DpadLeft,
        DpadRight,
        Start,
        Select
    }

    /// <summary>Remappable player actions.</summary>
    public enum GameAction
    {
        Walk,
        Sprint,
        Jump,
        Crouch,
        WallHug,
        PeekInteract,
        UseItem,
        Grip,
        LeanLeft,
        LeanRight,
        MapStatus,
        Pause
    }

    /// <summary>
    /// Pure-C# gamepad binding profile and glyph label mapper.
    /// Supports DualSense (default), Xbox, and Switch labels, conflict-free swapping on rebind, and serialization.
    /// </summary>
    public sealed class GamepadBindingProfile
    {
        private readonly Dictionary<GameAction, GamepadButtonId> bindings = new Dictionary<GameAction, GamepadButtonId>();

        public GamepadGlyphStyle GlyphStyle { get; set; } = GamepadGlyphStyle.DualSense;

        public GamepadBindingProfile()
        {
            ResetDefaults();
        }

        public void ResetDefaults()
        {
            bindings.Clear();
            bindings[GameAction.Walk] = GamepadButtonId.DpadDown;
            bindings[GameAction.Sprint] = GamepadButtonId.LeftStick;
            bindings[GameAction.Jump] = GamepadButtonId.South;
            bindings[GameAction.Crouch] = GamepadButtonId.East;
            bindings[GameAction.WallHug] = GamepadButtonId.RightStick;
            bindings[GameAction.PeekInteract] = GamepadButtonId.West;
            bindings[GameAction.UseItem] = GamepadButtonId.RightTrigger;
            bindings[GameAction.Grip] = GamepadButtonId.LeftTrigger;
            bindings[GameAction.LeanLeft] = GamepadButtonId.LeftShoulder;
            bindings[GameAction.LeanRight] = GamepadButtonId.RightShoulder;
            bindings[GameAction.MapStatus] = GamepadButtonId.North;
            bindings[GameAction.Pause] = GamepadButtonId.Start;
        }

        public GamepadButtonId Get(GameAction action)
        {
            return bindings.TryGetValue(action, out GamepadButtonId button) ? button : GamepadButtonId.South;
        }

        /// <summary>Assigns <paramref name="button"/> to <paramref name="action"/>, swapping if another action already uses it.</summary>
        public void Set(GameAction action, GamepadButtonId button)
        {
            GamepadButtonId previous = Get(action);
            if (previous == button)
            {
                return;
            }

            GameAction conflict = action;
            bool hasConflict = false;
            foreach (KeyValuePair<GameAction, GamepadButtonId> pair in bindings)
            {
                if (pair.Key != action && pair.Value == button)
                {
                    conflict = pair.Key;
                    hasConflict = true;
                    break;
                }
            }

            bindings[action] = button;
            if (hasConflict)
            {
                bindings[conflict] = previous;
            }
        }

        public static GamepadGlyphStyle NextStyle(GamepadGlyphStyle style)
        {
            switch (style)
            {
                case GamepadGlyphStyle.DualSense: return GamepadGlyphStyle.Xbox;
                case GamepadGlyphStyle.Xbox: return GamepadGlyphStyle.Switch;
                default: return GamepadGlyphStyle.DualSense;
            }
        }

        public static string StyleDisplayName(GamepadGlyphStyle style)
        {
            switch (style)
            {
                case GamepadGlyphStyle.Xbox: return "Xbox";
                case GamepadGlyphStyle.Switch: return "Switch";
                default: return "DualSense";
            }
        }

        public static string ButtonLabel(GamepadButtonId button, GamepadGlyphStyle style)
        {
            switch (style)
            {
                case GamepadGlyphStyle.Xbox:
                    switch (button)
                    {
                        case GamepadButtonId.South: return "[A]";
                        case GamepadButtonId.East: return "[B]";
                        case GamepadButtonId.West: return "[X]";
                        case GamepadButtonId.North: return "[Y]";
                        case GamepadButtonId.LeftShoulder: return "[LB]";
                        case GamepadButtonId.RightShoulder: return "[RB]";
                        case GamepadButtonId.LeftTrigger: return "[LT]";
                        case GamepadButtonId.RightTrigger: return "[RT]";
                        case GamepadButtonId.LeftStick: return "[LS]";
                        case GamepadButtonId.RightStick: return "[RS]";
                        case GamepadButtonId.DpadUp: return "[↑]";
                        case GamepadButtonId.DpadDown: return "[↓]";
                        case GamepadButtonId.DpadLeft: return "[←]";
                        case GamepadButtonId.DpadRight: return "[→]";
                        case GamepadButtonId.Start: return "[Menu]";
                        case GamepadButtonId.Select: return "[View]";
                        default: return "[?]";
                    }
                case GamepadGlyphStyle.Switch:
                    switch (button)
                    {
                        case GamepadButtonId.South: return "[B]";
                        case GamepadButtonId.East: return "[A]";
                        case GamepadButtonId.West: return "[Y]";
                        case GamepadButtonId.North: return "[X]";
                        case GamepadButtonId.LeftShoulder: return "[L]";
                        case GamepadButtonId.RightShoulder: return "[R]";
                        case GamepadButtonId.LeftTrigger: return "[ZL]";
                        case GamepadButtonId.RightTrigger: return "[ZR]";
                        case GamepadButtonId.LeftStick: return "[L3]";
                        case GamepadButtonId.RightStick: return "[R3]";
                        case GamepadButtonId.DpadUp: return "[↑]";
                        case GamepadButtonId.DpadDown: return "[↓]";
                        case GamepadButtonId.DpadLeft: return "[←]";
                        case GamepadButtonId.DpadRight: return "[→]";
                        case GamepadButtonId.Start: return "[+]";
                        case GamepadButtonId.Select: return "[-]";
                        default: return "[?]";
                    }
                default:
                    switch (button)
                    {
                        case GamepadButtonId.South: return "[✕]";
                        case GamepadButtonId.East: return "[○]";
                        case GamepadButtonId.West: return "[□]";
                        case GamepadButtonId.North: return "[△]";
                        case GamepadButtonId.LeftShoulder: return "[L1]";
                        case GamepadButtonId.RightShoulder: return "[R1]";
                        case GamepadButtonId.LeftTrigger: return "[L2]";
                        case GamepadButtonId.RightTrigger: return "[R2]";
                        case GamepadButtonId.LeftStick: return "[L3]";
                        case GamepadButtonId.RightStick: return "[R3]";
                        case GamepadButtonId.DpadUp: return "[↑]";
                        case GamepadButtonId.DpadDown: return "[↓]";
                        case GamepadButtonId.DpadLeft: return "[←]";
                        case GamepadButtonId.DpadRight: return "[→]";
                        case GamepadButtonId.Start: return "[Options]";
                        case GamepadButtonId.Select: return "[Share]";
                        default: return "[?]";
                    }
            }
        }

        public static string KeyboardLabel(GameAction action)
        {
            switch (action)
            {
                case GameAction.Walk: return "[Ctrl]";
                case GameAction.Sprint: return "[Shift]";
                case GameAction.Jump: return "[Space]";
                case GameAction.Crouch: return "[C]";
                case GameAction.WallHug: return "[V]";
                case GameAction.PeekInteract: return "[E]";
                case GameAction.UseItem: return "[F]";
                case GameAction.Grip: return "[右鍵/G]";
                case GameAction.LeanLeft: return "[Q]";
                case GameAction.LeanRight: return "[E]";
                case GameAction.MapStatus: return "[Tab]";
                case GameAction.Pause: return "[Esc]";
                default: return "[?]";
            }
        }

        public string ActionLabel(GameAction action, bool useGamepad)
        {
            return useGamepad ? ButtonLabel(Get(action), GlyphStyle) : KeyboardLabel(action);
        }

        public static string ActionDisplayName(GameAction action)
        {
            switch (action)
            {
                case GameAction.Walk: return "慢走";
                case GameAction.Sprint: return "衝刺";
                case GameAction.Jump: return "跳躍 / 滑行";
                case GameAction.Crouch: return "蹲伏 / 滑行";
                case GameAction.WallHug: return "貼牆橫移";
                case GameAction.PeekInteract: return "互動 / 門縫偷看";
                case GameAction.UseItem: return "使用道具";
                case GameAction.Grip: return "抓取推拉";
                case GameAction.LeanLeft: return "左探頭";
                case GameAction.LeanRight: return "右探頭";
                case GameAction.MapStatus: return "地圖 / 狀態";
                case GameAction.Pause: return "暫停";
                default: return action.ToString();
            }
        }

        public string Serialize()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("style=").Append(GlyphStyle).Append('\n');
            foreach (GameAction action in Enum.GetValues(typeof(GameAction)))
            {
                sb.Append(action).Append('=').Append(Get(action)).Append('\n');
            }

            return sb.ToString();
        }

        public void Deserialize(string data)
        {
            ResetDefaults();
            GlyphStyle = GamepadGlyphStyle.DualSense;
            if (string.IsNullOrEmpty(data))
            {
                return;
            }

            string[] lines = data.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                int eq = lines[i].IndexOf('=');
                if (eq <= 0 || eq >= lines[i].Length - 1)
                {
                    continue;
                }

                string key = lines[i].Substring(0, eq).Trim();
                string val = lines[i].Substring(eq + 1).Trim();
                if (key == "style")
                {
                    if (Enum.TryParse(val, out GamepadGlyphStyle style))
                    {
                        GlyphStyle = style;
                    }
                    continue;
                }

                if (Enum.TryParse(key, out GameAction action) && Enum.TryParse(val, out GamepadButtonId button))
                {
                    Set(action, button);
                }
            }
        }
    }
}
