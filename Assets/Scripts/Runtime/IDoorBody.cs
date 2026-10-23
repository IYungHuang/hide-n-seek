using UnityEngine;

namespace HideNSeek
{
    /// <summary>Something that can push a door and can also block one from opening (players, onis, later props).</summary>
    public interface IDoorBody
    {
        Vector3 Position { get; }

        /// <summary>World-space velocity; doors only count a body as pushing when it moves toward them.</summary>
        Vector3 Velocity { get; }

        /// <summary>Noise made by shoving a door open, on the same scale as the player's noise level.</summary>
        float PushLoudness { get; }

        float Radius { get; }

        /// <summary>Briefly slows the body; doors call this when it pushes them open.</summary>
        void ApplyPushDrag(float speedMultiplier, float seconds);
    }
}
