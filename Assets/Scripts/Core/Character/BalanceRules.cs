using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// When the floor under a standing body speeds up or slows down, the body's centre of mass
    /// stays behind (inertia) and, once it is outside the line of the feet, the body must step.
    /// Model: a rigid rod standing on feet whose outer edges are <see cref="StanceHalfWidth"/> from the
    /// middle of the stance, centre of mass at <see cref="CentreOfMassShare"/> of the height; it tips about the
    /// outer foot edge when floor acceleration a satisfies a * h_com > g * halfWidth.
    /// </summary>
    public static class BalanceRules
    {
        /// <summary>Half the standing stance from the middle of the feet to an outer edge, metres (shoulder-width stance is about 0.3).</summary>
        public const float StanceHalfWidth = 0.15f;
        /// <summary>Height of a standing person's centre of mass as a share of the height (about 0.55 for adults).</summary>
        public const float CentreOfMassShare = 0.55f;

        /// <summary>Floor acceleration (m/s^2) above which a standing body is unbalanced.</summary>
        public static float TopplingAccel(BodySpec body, float gravity)
        {
            return gravity * StanceHalfWidth / (body.Height * CentreOfMassShare);
        }
    }
}
