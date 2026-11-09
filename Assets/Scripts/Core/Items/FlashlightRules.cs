using System;

namespace HideNSeek.Core
{
    /// <summary>What the use button did to the flashlight this frame.</summary>
    public enum FlashlightAction
    {
        None,
        Toggle,
        Strobe
    }

    /// <summary>
    /// The flashlight (B-037, the user's picks 2026-11-09): a tap of the use button switches the lamp, a hold flashes the strobe, and how
    /// bright a point is lit decides what an oni can see or be dazzled by. The model of light is a stated one: a point source with an
    /// intensity, the inverse square law, a smooth fall from the beam's axis to its rim, and Beer-Lambert absorption by smoke
    /// (e to the minus the optical depth, the same depth that stops sight in <c>SmokeAir.OpticalDepth</c>). Reflection off the lit surface
    /// is not modelled (a spot is as bright as the light that reaches it). The numbers marked "set value" are the user's calls or ours, not measurements.
    /// </summary>
    public static class FlashlightRules
    {
        /// <summary>Held shorter than this is a tap; the same 0.2 s as the use button's tap on a throwable (set value, the user's pick).</summary>
        public static readonly float TapSeconds = new ThrowTuning().TapSeconds;

        /// <summary>The lamp's luminous intensity, in the units of <see cref="Illuminance"/> (set value: 1 at 1 m).</summary>
        public const float NormalIntensity = 1f;

        /// <summary>The strobe is this many times the lamp (set value).</summary>
        public const float StrobeIntensity = 6f;

        /// <summary>Full beam angle of the lamp in degrees (set value).</summary>
        public const float BeamAngle = 40f;

        /// <summary>Full beam angle of the strobe in degrees (set value; the strobe has always been 55).</summary>
        public const float StrobeAngle = 55f;

        /// <summary>An oni notices a lit spot (a surface the beam falls on) at this illuminance or more (set value: about 7 m from the lamp for the normal beam).</summary>
        public const float SpotNoticeLux = 0.02f;

        /// <summary>An oni notices the lamp itself at this illuminance at its eye or more (set value: looking into a light is easier than seeing what it lights).</summary>
        public const float LampNoticeLux = 0.005f;

        /// <summary>A strobe dazzles an oni that sees the lamp at this illuminance at its eye or more (set value: the strobe within about 6 m).</summary>
        public const float DazzleLux = 0.15f;

        /// <summary>No distance is taken as closer than this (a point source would give infinite light at 0).</summary>
        public const float MinDistance = 0.3f;

        /// <summary>
        /// One frame of the button. <paramref name="held"/> is the level now, <paramref name="wasHeld"/> whether a press was going on,
        /// <paramref name="heldSeconds"/> how long it has been down, <paramref name="strobedThisPress"/> whether it already flashed.
        /// </summary>
        public static FlashlightAction Press(bool held, bool wasHeld, float heldSeconds, bool strobedThisPress)
        {
            if (strobedThisPress)
            {
                return FlashlightAction.None;
            }

            if (held)
            {
                return heldSeconds >= TapSeconds ? FlashlightAction.Strobe : FlashlightAction.None;
            }

            if (!wasHeld)
            {
                return FlashlightAction.None;
            }

            // Let go: short is a tap; a long press whose strobe was never seen while it was held (one long frame) flashes now.
            return heldSeconds < TapSeconds ? FlashlightAction.Toggle : FlashlightAction.Strobe;
        }

        /// <summary>
        /// How lit a point is: intensity / d^2, times a smooth fall (smoothstep of 1 - angle / half beam angle: 1 on the axis, 0 at the rim),
        /// times e^-smokeDepth. Zero outside the beam.
        /// </summary>
        public static float Illuminance(float intensity, float distance, float angleOffAxisDeg, float beamAngleDeg, float smokeDepth)
        {
            float half = beamAngleDeg * 0.5f;
            if (half <= 0f || angleOffAxisDeg >= half)
            {
                return 0f;
            }

            float t = 1f - Math.Max(0f, angleOffAxisDeg) / half;
            float shape = t * t * (3f - 2f * t);
            float d = Math.Max(distance, MinDistance);
            return intensity / (d * d) * shape * (float)Math.Exp(-Math.Max(0f, smokeDepth));
        }
    }
}
