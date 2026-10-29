using System;

namespace HideNSeek.Core
{
    public enum ContactGrade
    {
        Miss,
        Graze,
        Grab
    }

    /// <summary>Which side of the target the attacker touched.</summary>
    public enum ContactSide
    {
        Front,
        Side,
        Back
    }

    /// <summary>Tentative numbers; expect tuning after playtests.</summary>
    public sealed class ContactTuning
    {
        /// <summary>How long the oni's hand takes to get there once it reaches out.</summary>
        public float ReachSeconds = 0.25f;

        /// <summary>The hand closes on the body only if the target is still this close when it arrives; farther is fingertips.</summary>
        public float SolidGrabDistance = 1.0f;

        /// <summary>Crossing the oni's front faster than this (relative, sideways) tears out of the hand: only a graze.</summary>
        public float CrossSpeedForGraze = 3.0f;
    }

    public struct Contact
    {
        public ContactGrade Grade;
        public ContactSide Side;
    }

    /// <summary>
    /// Grades an oni touch: it misses, grazes (tempo cost) or grabs (a struggle starts). The hand takes a moment to arrive,
    /// so what counts is where the target will be when it does, from the two bodies' relative velocity: standing or
    /// coming closer is grabbed, fleeing about as fast is only grazed, outrunning the hand is missed, and cutting across
    /// the oni's front fast tears free.
    /// </summary>
    public static class ContactRules
    {
        public static Contact Classify(
            float flatDistance, float reach, float grabBottom, float grabTop,
            float targetBottom, float targetTop, bool targetSliding,
            Planar targetForward, Planar targetToOni,
            Planar oniVelocity, Planar targetVelocity, ContactTuning tuning)
        {
            var contact = new Contact { Side = SideOf(targetForward, targetToOni) };
            if (!CatchRules.InReach(flatDistance, reach, grabBottom, grabTop, targetBottom, targetTop))
            {
                contact.Grade = ContactGrade.Miss;
                return contact;
            }

            if (targetSliding)
            {
                contact.Grade = ContactGrade.Graze;
                return contact;
            }

            // Relative motion, split into closing speed along oni -> target and sideways speed across it.
            float relX = Finite(oniVelocity.X) - Finite(targetVelocity.X);
            float relZ = Finite(oniVelocity.Z) - Finite(targetVelocity.Z);
            float length = targetToOni.Length;
            float closing = 0f;
            float across = 0f;
            if (length > 1e-6f)
            {
                float dirX = -targetToOni.X / length;
                float dirZ = -targetToOni.Z / length;
                closing = relX * dirX + relZ * dirZ;
                float sideX = relX - closing * dirX;
                float sideZ = relZ - closing * dirZ;
                across = (float)Math.Sqrt(sideX * sideX + sideZ * sideZ);
            }

            float whenTheHandArrives = flatDistance - closing * tuning.ReachSeconds;
            if (whenTheHandArrives > reach)
            {
                contact.Grade = ContactGrade.Miss;
            }
            else if (whenTheHandArrives > tuning.SolidGrabDistance || across > tuning.CrossSpeedForGraze)
            {
                contact.Grade = ContactGrade.Graze;
            }
            else
            {
                contact.Grade = ContactGrade.Grab;
            }

            return contact;
        }

        private static float Finite(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;

        private static ContactSide SideOf(Planar forward, Planar toOni)
        {
            float fl = forward.Length;
            float ol = toOni.Length;
            if (fl <= 1e-6f || ol <= 1e-6f)
            {
                return ContactSide.Front;
            }

            float cos = (forward.X * toOni.X + forward.Z * toOni.Z) / (fl * ol);
            if (cos >= 0.5f)
            {
                return ContactSide.Front;
            }

            return cos <= -0.5f ? ContactSide.Back : ContactSide.Side;
        }
    }
}
