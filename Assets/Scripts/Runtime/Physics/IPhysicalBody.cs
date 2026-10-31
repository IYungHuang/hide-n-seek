using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Anything that can be hit and changes speed when it is: characters now, props and doors later. The contact system
    /// only talks to this, so a new kind of body is one implementation plus (for characters) a catalog entry.
    /// </summary>
    public interface IPhysicalBody
    {
        /// <summary>Centre of the body; contacts use the flat (x, z) distance.</summary>
        Vector3 Position { get; }

        float Radius { get; }

        /// <summary>Where the body meets a prop, world space: a charging body leads with its shoulder.</summary>
        Vector3 ShoulderPoint { get; }

        /// <summary>The horizontal velocity the body is carrying (y is 0).</summary>
        Vector3 PlanarVelocity { get; }

        IPhysicalProperties Physical { get; }

        /// <summary>False while the body is held, holding, knocked down, out or escaped: it is not a target for a contact.</summary>
        bool TakesContacts { get; }

        /// <summary>Adds <paramref name="newtonSeconds"/> / mass to the carried planar velocity; inertia carries it on.</summary>
        void TakeImpulse(Vector3 newtonSeconds, IPhysicalBody from);
    }
}
