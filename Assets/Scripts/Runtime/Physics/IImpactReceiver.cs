using UnityEngine;

namespace HideNSeek
{
    /// <summary>Something a moving prop can hurt. Momentum is the prop's mass times its own speed toward the body.</summary>
    public interface IImpactReceiver
    {
        void TakeImpact(float momentum, Vector3 direction, string source);
    }
}
