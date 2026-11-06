using UnityEngine;

namespace HideNSeek
{
    /// <summary>Something that can push a door and can also block one from opening (players, onis, later props).</summary>
    public interface IDoorBody
    {
        Vector3 Position { get; }

        /// <summary>The velocity the body is carrying (what it actually moves at).</summary>
        Vector3 Velocity { get; }

        /// <summary>
        /// The velocity the body is pressing with: what it is trying to move at. A door counts a body as pushing when
        /// either this or <see cref="Velocity"/> heads into it, so leaning on a stuck door and coasting into one both count.
        /// </summary>
        Vector3 Pressing { get; }

        /// <summary>Noise made by shoving a door open, on the same scale as the player's noise level.</summary>
        float PushLoudness { get; }

        float Radius { get; }

        /// <summary>How far ahead of itself this body keeps a hand on a door leaf as it goes through (m); 0 = it does not.</summary>
        float DoorHandReach => 0f;

        /// <summary>The door's kick when this body shoulders it open; the body loses speed by its own mass.</summary>
        void TakeDoorImpulse(float newtonSeconds);
    }
}
