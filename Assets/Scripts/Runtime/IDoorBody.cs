using UnityEngine;

namespace HideNSeek
{
    /// <summary>Something that can push a door and can also block one from opening (players, onis, later props).</summary>
    public interface IDoorBody
    {
        Vector3 Position { get; }

        /// <summary>
        /// The velocity the body is pressing with: what it is trying to move at, not what it manages. Doors only count a
        /// body as pushing when it presses toward them, so leaning on a door that will not give still counts.
        /// </summary>
        Vector3 Velocity { get; }

        /// <summary>Noise made by shoving a door open, on the same scale as the player's noise level.</summary>
        float PushLoudness { get; }

        float Radius { get; }

        /// <summary>The door's kick when this body shoulders it open; the body loses speed by its own mass.</summary>
        void TakeDoorImpulse(float newtonSeconds);
    }
}
