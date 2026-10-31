using System.Collections.Generic;
using System.Text;

namespace HideNSeek.Core
{
    public enum PulseLevel
    {
        Calm,
        Raised,
        Racing
    }

    /// <summary>Text helpers for the terminal display; no engine types.</summary>
    public static class TerminalText
    {
        /// <summary>A bar of <paramref name="cells"/> characters; <paramref name="ratio"/> is clamped to 0-1 (NaN counts as 0).</summary>
        public static string Bar(float ratio, int cells, string filled, string empty)
        {
            if (cells <= 0) return string.Empty;
            float r = float.IsNaN(ratio) ? 0f : (ratio < 0f ? 0f : (ratio > 1f ? 1f : ratio));
            int on = (int)System.Math.Round(r * cells, System.MidpointRounding.AwayFromZero);
            var sb = new StringBuilder();
            for (int i = 0; i < cells; i++)
            {
                sb.Append(i < on ? filled : empty);
            }
            return sb.ToString();
        }

        /// <summary>A heart-rate reading worked out from how hard the room and the body are pushing the player.</summary>
        public static PulseLevel Pulse(float pressureRatio, float staminaRatio, bool critical)
        {
            if (critical) return PulseLevel.Racing;
            if (pressureRatio >= 0.66f || staminaRatio <= 0.25f) return PulseLevel.Racing;
            if (pressureRatio >= 0.33f || staminaRatio <= 0.5f) return PulseLevel.Raised;
            return PulseLevel.Calm;
        }

        public static string PulseLabel(PulseLevel level)
        {
            switch (level)
            {
                case PulseLevel.Raised: return "偏高";
                case PulseLevel.Racing: return "急促";
                default: return "平穩";
            }
        }
    }

    /// <summary>Body parts of the injury diagram. Declaration order is the order injuries land on them.</summary>
    public enum BodyPart
    {
        LegLeft,
        ArmRight,
        LegRight,
        ArmLeft,
        Torso,
        Head
    }

    public struct InjuryLine
    {
        public BodyPart Part;
        public int Count;
    }

    /// <summary>
    /// Display-only mapping from the n-th injury to a body part (injuries carry no location in the rules, D-039).
    /// </summary>
    public static class InjuryMap
    {
        private const int PartCount = 6;

        public static BodyPart PartFor(int injuryIndex)
        {
            int i = injuryIndex < 0 ? 0 : injuryIndex;
            return (BodyPart)(i % PartCount);
        }

        public static List<InjuryLine> Describe(int injuryCount)
        {
            var lines = new List<InjuryLine>();
            if (injuryCount <= 0) return lines;

            var counts = new int[PartCount];
            for (int i = 0; i < injuryCount; i++)
            {
                counts[(int)PartFor(i)]++;
            }
            for (int p = 0; p < PartCount; p++)
            {
                if (counts[p] > 0)
                {
                    lines.Add(new InjuryLine { Part = (BodyPart)p, Count = counts[p] });
                }
            }
            return lines;
        }

        public static string PartName(BodyPart part)
        {
            switch (part)
            {
                case BodyPart.LegLeft: return "左腿";
                case BodyPart.ArmRight: return "右臂";
                case BodyPart.LegRight: return "右腿";
                case BodyPart.ArmLeft: return "左臂";
                case BodyPart.Torso: return "軀幹";
                default: return "頭部";
            }
        }
    }
}
