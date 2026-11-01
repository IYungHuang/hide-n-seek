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

        /// <summary>True when the body can pick the prop up: it moves and weighs no more than the body's lift limit.</summary>
        public static bool CanLift(BodySpec body, PhysicalPropSpec prop)
        {
            return body != null && prop != null && prop.Movable && prop.Mass <= body.LiftLimit;
        }

        /// <summary>
        /// The most force (N) a pair of hands pulls or holds with before the grip gives: the arms' pull, or the squeeze times the
        /// hand's friction on the thing held, whichever is less.
        /// </summary>
        public static float GripLimit(StrengthSpec strength)
        {
            return System.Math.Min(strength.PullForce, strength.GripForce * strength.HandFriction);
        }

        /// <summary>True when the drive beats the prop's static friction.</summary>
        public static bool CanShift(float drive, PhysicalPropSpec prop)
        {
            return prop != null && prop.Movable && TipRules.SteadyPushSlides(prop, drive);
        }

        /// <summary>Mass the body drives while it grips: its own plus the prop's once they move together.</summary>
        public static float CarriedMass(BodySpec body, PhysicalPropSpec prop, GripMode mode)
        {
            if (prop == null || mode == GripMode.None)
            {
                return body.Mass;
            }

            return body.Mass + prop.Mass;
        }
    }
}
