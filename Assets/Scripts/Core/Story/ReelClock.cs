using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// Game time as the time on the tape (1965-04-12): floors 1-3 are reels 1-3. Look and story only; no rule reads it.
    /// </summary>
    public static class ReelClock
    {
        public const int Reel1Start = 9 * 3600;
        public const int Reel2Start = 11 * 3600 + 30 * 60;
        public const int Reel3Start = 13 * 3600 + 58 * 60;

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
                default: return -1;
            }
        }

        /// <summary>The REC counter: <c>HH:MM:SS:FF</c>, same width as <see cref="CrtHudRules.Timecode"/>. Floors 4 and up count from 0 as before.</summary>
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
    }
}
