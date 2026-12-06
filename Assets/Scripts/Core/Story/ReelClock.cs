using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// Game time as the time on the tape: floors 1-12 are reels 1-12 (1965-04-12 through the day of watching).
    /// Look and story only; no rule reads it.
    /// </summary>
    public static class ReelClock
    {
        public const int Reel1Start = 9 * 3600;
        public const int Reel2Start = 11 * 3600 + 30 * 60;
        public const int Reel3Start = 13 * 3600 + 58 * 60;
        public const int Reel4Start = 16 * 3600 + 10 * 60;
        public const int Reel5Start = 18 * 3600 + 45 * 60;
        public const int Reel6Start = 20 * 3600 + 15 * 60;
        public const int Reel7Start = 21 * 3600 + 5 * 60;
        public const int Reel8Start = 21 * 3600 + 40 * 60;
        public const int Reel9Start = 22 * 3600 + 12 * 60;
        public const int Reel10Start = 22 * 3600 + 48 * 60;
        public const int Reel11Start = 23 * 3600 + 14 * 60;
        public const int Reel12Start = 23 * 3600 + 42 * 60;

        static float Clean(float seconds)
        {
            return !(seconds > 0f) || float.IsInfinity(seconds) ? 0f : seconds;
        }

        static int StartOf(int floor)
        {
            switch (floor)
            {
                case 1: return Reel1Start;
                case 2: return Reel2Start;
                case 3: return Reel3Start;
                case 4: return Reel4Start;
                case 5: return Reel5Start;
                case 6: return Reel6Start;
                case 7: return Reel7Start;
                case 8: return Reel8Start;
                case 9: return Reel9Start;
                case 10: return Reel10Start;
                case 11: return Reel11Start;
                case 12: return Reel12Start;
                default: return -1;
            }
        }

        public static int BoxOfFloor(int floor)
        {
            if (floor >= 1 && floor <= 3) return 1;
            if (floor >= 4 && floor <= 6) return 2;
            if (floor >= 7 && floor <= 9) return 3;
            if (floor >= 10 && floor <= 12) return 4;
            return 0;
        }

        static string FormatIsoDate(DateTime d)
        {
            return string.Format("{0:0000}-{1:00}-{2:00}", d.Year, d.Month, d.Day);
        }

        public static string InnerReelDate(int floor, DateTime today)
        {
            int recentYear = today.Year > 1 ? today.Year - 1 : 1;
            switch (floor)
            {
                case 1:
                case 2:
                case 3:
                    return "1965-04-12";
                case 4:
                    return "1974-09-18";
                case 5:
                    return "1989-11-03";
                case 6:
                    return string.Format("{0:0000}-03-19", recentYear);
                case 7:
                    return string.Format("{0:0000}-10-08", recentYear);
                case 8:
                    return string.Format("{0:0000}-10-14", recentYear);
                case 9:
                    return string.Format("{0:0000}-11-02", recentYear);
                case 10:
                    return FormatIsoDate(today.AddDays(-4));
                case 11:
                    return FormatIsoDate(today.AddDays(-1));
                case 12:
                    return FormatIsoDate(today);
                default:
                    return "";
            }
        }

        public static string OuterDubDate(int floor, DateTime today)
        {
            int recentYear = today.Year > 1 ? today.Year - 1 : 1;
            switch (BoxOfFloor(floor))
            {
                case 2:
                    return string.Format("{0}.6.14", recentYear);
                case 3:
                    return StoryRules.FormatDate(today.AddDays(-3));
                case 4:
                    return StoryRules.FormatDate(today.AddDays(3));
                default:
                    return "";
            }
        }

        /// <summary>The REC counter: <c>HH:MM:SS:FF</c>, same width as <see cref="CrtHudRules.Timecode"/>. Floors outside 1-12 count from 0.</summary>
        public static string ReelTimecode(int floor, float seconds)
        {
            int start = StartOf(floor);
            if (start < 0)
            {
                return CrtHudRules.Timecode(seconds);
            }

            seconds = Clean(seconds);
            int whole = (int)seconds;
            int frames = (int)((seconds - whole) * CrtHudRules.FramesPerSecond);
            if (frames >= (int)CrtHudRules.FramesPerSecond)
            {
                frames = (int)CrtHudRules.FramesPerSecond - 1;
            }

            long total = (long)start + whole;
            return string.Format("{0:00}:{1:00}:{2:00}:{3:00}", total / 3600 % 24, total / 60 % 60, total % 60, frames);
        }

        /// <summary>Observatory document format from reel start: <c>22 時 18 分</c>.</summary>
        public static string FormalTime(int floor, float seconds)
        {
            int start = StartOf(floor);
            if (start < 0)
            {
                start = 0;
            }

            long total = (long)start + (long)Clean(seconds);
            long hour24 = total / 3600 % 24;
            long minute = total / 60 % 60;
            return string.Format("{0:00} 時 {1:00} 分", hour24, minute);
        }

        /// <summary>Modern timestamp format from reel start: <c>20:18</c>.</summary>
        public static string ModernTime(int floor, float seconds)
        {
            int start = StartOf(floor);
            if (start < 0)
            {
                start = 0;
            }

            long total = (long)start + (long)Clean(seconds);
            long hour24 = total / 3600 % 24;
            long minute = total / 60 % 60;
            return string.Format("{0:00}:{1:00}", hour24, minute);
        }

        /// <summary>The newspaper's way to say it, from the start of reel 3: <c>下午 2 時 31 分</c>.</summary>
        public static string ClippingTime(float seconds)
        {
            long total = (long)Reel3Start + (long)Clean(seconds);
            long hour24 = total / 3600 % 24;
            long minute = total / 60 % 60;
            long hour12 = hour24 % 12;
            if (hour12 == 0)
            {
                hour12 = 12;
            }

            return (hour24 >= 12 ? "下午 " : "上午 ") + hour12 + " 時 " + minute + " 分";
        }

        /// <summary>First move of the rooms, else the first warning, else the time the floor was cleared.</summary>
        public static float ClippingSeconds(float firstMoveAt, float firstWarningAt, float clearSeconds)
        {
            if (!float.IsNaN(firstMoveAt))
            {
                return firstMoveAt;
            }

            return !float.IsNaN(firstWarningAt) ? firstWarningAt : clearSeconds;
        }

        /// <summary>Earliest of room move or wall breach, else first warning, else clear seconds (for Box 3 Floor 9 paper tape sync).</summary>
        public static float PeakSeconds(float firstMoveAt, float firstBreachAt, float firstWarningAt, float clearSeconds)
        {
            bool hasMove = !float.IsNaN(firstMoveAt);
            bool hasBreach = !float.IsNaN(firstBreachAt);
            if (hasMove && hasBreach)
            {
                return Math.Min(firstMoveAt, firstBreachAt);
            }

            if (hasMove)
            {
                return firstMoveAt;
            }

            if (hasBreach)
            {
                return firstBreachAt;
            }

            return !float.IsNaN(firstWarningAt) ? firstWarningAt : clearSeconds;
        }
    }
}
