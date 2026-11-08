using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// The timeline of putting a breach gel on a cracked wall (<see cref="CrackRules.GelPressSeconds"/> and its neighbours), from the moment the body starts to squat:
    /// it kneels (<see cref="CrackRules.GelDownSeconds"/>), the right hand presses the tube's nozzle on the stick point (the gel goes on the wall, unarmed), the left hand
    /// takes the ring and draws it back, which arms the gel (<see cref="CrackRules.GelArmSeconds"/>), the body holds a moment, then rises
    /// (<see cref="CrackRules.GelRiseAtSeconds"/> to <see cref="CrackRules.GelClipSeconds"/>). Rules only; the look follows it (<c>PlayerBodyView</c>).
    /// </summary>
    public static class GelPlaceRules
    {
        public enum Phase { Squatting, Pressing, Pinching, Pulling, Rising, Done }

        /// <summary>Which part of the placing it is <paramref name="seconds"/> into the squat.</summary>
        public static Phase PhaseAt(float seconds)
        {
            if (seconds >= CrackRules.GelClipSeconds) return Phase.Done;
            if (seconds >= CrackRules.GelRiseAtSeconds) return Phase.Rising;
            if (seconds >= CrackRules.GelPinchSeconds) return Phase.Pulling;
            if (seconds >= CrackRules.GelPressSeconds) return Phase.Pinching;
            if (seconds >= CrackRules.GelDownSeconds) return Phase.Pressing;
            return Phase.Squatting;
        }

        /// <summary>The gel is on the wall from here.</summary>
        public static bool Pressed(float seconds) => seconds >= CrackRules.GelPressSeconds;

        /// <summary>The fuse runs from here.</summary>
        public static bool Armed(float seconds) => seconds >= CrackRules.GelArmSeconds;

        /// <summary>
        /// How far the arm takes have moved on from <c>gel_press</c> (0) to <c>gel_pinch</c> (1) between the press and <see cref="CrackRules.GelPinchSeconds"/>
        /// (eased), then on to <c>gel_pull</c> (1) by <see cref="CrackRules.GelArmSeconds"/>: the two blends the look slerps the bones by.
        /// </summary>
        public static void Blends(float seconds, out float pinch, out float pull)
        {
            pinch = Ease(Clamp01((seconds - CrackRules.GelPressSeconds) / (CrackRules.GelPinchSeconds - CrackRules.GelPressSeconds)));
            pull = Ease(Clamp01((seconds - CrackRules.GelPinchSeconds) / (CrackRules.GelArmSeconds - CrackRules.GelPinchSeconds)));
        }

        /// <summary>
        /// How much the arms are up (0 standing to 1 at the bottom of the kneel and through the hold): they go up in the last 0.15 s of the way down and go down over the
        /// 0.25 s after the rise begins (to the clip's hanging arms: the rise clip's own arms hold a rifle and are not used).
        /// </summary>
        public static float ArmsUp(float seconds)
        {
            const float upLead = 0.15f, upStart = 0.15f, downLead = 0.25f;
            float up = Clamp01((seconds - (CrackRules.GelDownSeconds - upStart)) / upLead);
            float down = Clamp01((CrackRules.GelRiseAtSeconds + downLead - seconds) / downLead);
            return Ease(Math.Min(up, down));
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        private static float Ease(float t) => t * t * (3f - 2f * t);
    }
}
