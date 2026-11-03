namespace HideNSeek.Core
{
    /// <summary>What a character does with a prop it holds on to (spec 5.7).</summary>
    public enum GripMode { None, Push, Drag, Carry }

    /// <summary>
    /// The numbers of a steady push, drag or carry (spec 5.7, 5.8): how much of a body's drive reaches the prop and who can
    /// shift or lift what. Data in, number out; PhysX still decides how the prop moves.
    /// </summary>
    public static class PushRules
    {
        /// <summary>
        /// Normal force (N) a body leaning on a prop hands it. If the drive cannot beat static friction, mu m g, all of it
        /// presses on the prop and friction holds. If it can, body and prop speed up together: N = f + m_p (drive - f) / (m_b + m_p),
        /// f being the friction the prop drags with.
        /// </summary>
        public static float ContactForce(float drive, float bodyMass, PhysicalPropSpec prop)
        {
            if (prop == null || prop.Anchored || !TipRules.SteadyPushSlides(prop, drive))
            {
                return drive;
            }

            float friction = prop.Friction * prop.Mass * TipRules.Gravity;
            return friction + prop.Mass * (drive - friction) / (bodyMass + prop.Mass);
        }

        /// <summary>
        /// True when the body can pick the prop up: it moves and its weight is no more than the force the arms hold with
        /// (<see cref="StrengthSpec.HoldForce"/>, 245 N for a human = 25 kg).
        /// </summary>
        public static bool CanLift(BodySpec body, PhysicalPropSpec prop)
        {
            return body != null && prop != null && prop.Movable && prop.Mass * TipRules.Gravity <= body.Strength.HoldForce;
        }

        /// <summary>
        /// The most force (N) a pair of hands pulls or holds with before the grip gives: the arms' pull, or the squeeze times the
        /// hand's friction on the thing held, whichever is less.
        /// </summary>
        public static float GripLimit(StrengthSpec strength)
        {
            return System.Math.Min(strength.PullForce, strength.GripForce * strength.HandFriction);
        }

        /// <summary>
        /// Seconds a body takes to shove a prop <paramref name="distance"/> metres along the floor from rest: its push (the drive,
        /// but never more than its soles grip) less the prop's sliding friction accelerates the two together,
        /// a = (F - mu m_p g) / (m_body + m_p), t = sqrt(2 d / a). A push that cannot beat static friction never gets there:
        /// positive infinity (the prop is a wall to it).
        /// </summary>
        public static float ShoveSeconds(BodySpec body, PhysicalPropSpec prop, float distance)
        {
            return prop == null || !prop.Movable ? float.PositiveInfinity : ShoveSeconds(body, prop.Mass, prop.Friction, distance);
        }

        /// <summary>The same for a prop known by its mass (kg) and friction coefficient only.</summary>
        public static float ShoveSeconds(BodySpec body, float propMass, float propFriction, float distance)
        {
            float push = System.Math.Min(body.DriveForce, BodyMotion.TractionLimit(body));
            float friction = propFriction * propMass * TipRules.Gravity;
            if (!(propMass > 0f) || !(push > friction))
            {
                return float.PositiveInfinity;
            }

            float acceleration = (push - friction) / (body.Mass + propMass);
            return (float)System.Math.Sqrt(2f * System.Math.Max(0f, distance) / acceleration);
        }

        /// <summary>True when the drive beats the prop's static friction.</summary>
        public static bool CanShift(float drive, PhysicalPropSpec prop)
        {
            return prop != null && prop.Movable && TipRules.SteadyPushSlides(prop, drive);
        }
    }
}
