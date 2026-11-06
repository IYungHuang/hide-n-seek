using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// Everything the physics needs to know about one kind of prop. Data only: the rigidbody, the contact system and the
    /// tests all read the same numbers, and a new prop is one catalog entry.
    /// </summary>
    public sealed class PhysicalPropSpec : IPhysicalProperties
    {
        public PropKind Kind { get; set; }
        public float HalfX { get; set; }
        public float HalfZ { get; set; }
        public float Height { get; set; }

        /// <summary>Kilograms.</summary>
        public float Mass { get; set; }

        /// <summary>Centre of mass above the floor, in metres.</summary>
        public float CenterOfMassHeight { get; set; }

        public float Friction { get; set; }
        public float Restitution { get; set; }

        /// <summary>
        /// Moment of inertia about the bottom edge it tips over, kg*m2. 0 = work it out as a uniform box from the size
        /// (parallel-axis theorem); an odd-shaped prop supplies its own.
        /// </summary>
        public float PivotInertia { get; set; }

        /// <summary>Rolling resistance coefficient (force / weight) for a prop that rolls once it lies down; 0 = nothing extra.</summary>
        public float RollingResistance { get; set; }

        /// <summary>
        /// Lies low enough to step over once it is down (the wreck of a turnstile frame, lying under <c>RigidCharacter.MaxStep</c>): the oni's
        /// navigation does not file it as a block. Only meant for a prop whose lying height is at most a step.
        /// </summary>
        public bool StepOver { get; set; }

        /// <summary>Bolted down: infinite mass, never moves.</summary>
        public bool Anchored { get; set; }

        public bool Movable => !Anchored;

        /// <summary>How far from its centre the prop can reach once toppled: max(HalfX, HalfZ) + Height.</summary>
        public float ToppledReach => Math.Max(HalfX, HalfZ) + Height;
    }
}
