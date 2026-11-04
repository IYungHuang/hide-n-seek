using System;

namespace HideNSeek.Core
{
    /// <summary>The playtest option <c>-startFloor N</c>: every run starts on floor N instead of the first.</summary>
    public static class StartFloorArgument
    {
        public const string Name = "-startFloor";

        public static bool TryRead(string[] args, out int floor)
        {
            floor = 1;
            if (args == null)
            {
                return false;
            }

            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (string.Equals(args[i], Name, StringComparison.OrdinalIgnoreCase))
                {
                    return int.TryParse(args[i + 1], out floor) && floor >= 1;
                }
            }

            return false;
        }
    }
}
