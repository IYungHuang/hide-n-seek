using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// Wall-hug mode (the user's picks, 2026-12-05: a key toggles it, the body goes only along the wall at a slow fixed speed, the view looks
    /// freely within ±100 degrees of straight out from the wall, and it changes no rule: no vision or noise effect yet). Engine-free numbers
    /// and small helpers; the probing of real walls is <c>PlayerWallHug</c> (Runtime).
    /// </summary>
    public static class WallHugRules
    {
        /// <summary>Speed along the wall (m/s). Slow and fixed: a crab-walk with the back on the wall.</summary>
        public const float Speed = 0.6f;

        /// <summary>The speed the authored WallShimmy clip was built for (m/s): a feet-planted shuffle at this speed.</summary>
        public const float ClipSpeed = 0.4f;

        /// <summary>The clip's playback rate is capped, so a fast body does not make a blur of legs.</summary>
        public const float MaxClipRate = 2f;

        /// <summary>How far the view may turn from straight out of the wall (degrees, either side).</summary>
        public const float MaxLookYaw = 100f;

        /// <summary>A wall this near the body's surface (m, past the capsule's radius) can be hugged when the key is pressed.</summary>
        public const float EnterReach = 0.45f;

        /// <summary>A hugged wall farther than this from the body's surface (m) is lost (a doorway, a corner): the mode ends.</summary>
        public const float StayReach = 0.7f;

        /// <summary>Speed (m/s) the body presses into the wall, so the capsule stays in touch along the whole wall.</summary>
        public const float PressSpeed = 0.3f;

        /// <summary>How fast the body turns its back to the wall on entering (degrees per second).</summary>
        public const float TurnSpeed = 360f;

        /// <summary>The wall is still there when this many of the probes (at three heights) still touch it.</summary>
        public const int ProbesNeeded = 2;

        /// <summary>The clip's playback rate for a body moving along the wall at <paramref name="lateralSpeed"/> (m/s, either direction).</summary>
        public static float ClipRate(float lateralSpeed)
        {
            return Math.Min(MaxClipRate, Math.Abs(lateralSpeed) / ClipSpeed);
        }

        /// <summary>The view's yaw offset from straight out of the wall after turning by <paramref name="delta"/>, held within the range.</summary>
        public static float StepLook(float offset, float delta)
        {
            return Math.Max(-MaxLookYaw, Math.Min(MaxLookYaw, offset + delta));
        }

        /// <summary>The wall is still under the back: enough of the probes hit it.</summary>
        public static bool WallStillThere(int hits)
        {
            return hits >= ProbesNeeded;
        }

        /// <summary>The body's yaw (degrees) that faces straight out of a wall whose outward normal is (<paramref name="normalX"/>, <paramref name="normalZ"/>).</summary>
        public static float FacingYaw(float normalX, float normalZ)
        {
            return (float)(Math.Atan2(normalX, normalZ) * 180.0 / Math.PI);
        }

        /// <summary>Speed along the wall for a strafe input (-1..1, positive is the body's right). Forward and back do nothing here.</summary>
        public static float LateralSpeed(float moveX)
        {
            return Math.Max(-1f, Math.Min(1f, moveX)) * Speed;
        }

        /// <summary>Whether the mode ends right now for a reason that is not the wall: the key again, or the body is not free to hug.</summary>
        public static bool ShouldLeave(bool keyPressed, bool bodyBusy)
        {
            return keyPressed || bodyBusy;
        }
    }
}
