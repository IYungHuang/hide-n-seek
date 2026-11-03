using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Anything rigid a character can hit: a gas cylinder that tips, a robotic arm bolted to the floor. The contact system
    /// only talks to this, so a new prop is a catalog entry and a model; nothing branches on <see cref="PropKind"/>.
    /// </summary>
    public interface IPhysicalProp
    {
        PhysicalPropSpec Spec { get; }

        /// <summary>The nearest point on the prop's colliders, world space (the point itself when inside).</summary>
        Vector3 ClosestPoint(Vector3 point);

        /// <summary>The velocity of the prop at a world point; zero when anchored or asleep.</summary>
        Vector3 PointVelocity(Vector3 point);

        /// <summary>Gives the prop an impulse at a world point; anchored props ignore it.</summary>
        void TakeImpulseAt(Vector3 newtonSeconds, Vector3 point, IPhysicalBody from);
    }
}
