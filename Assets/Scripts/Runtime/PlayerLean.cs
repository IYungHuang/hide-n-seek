using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Leans the head out around a corner while the feet stay put. Only the head moves: the camera and the point
    /// others aim at to see this player. A wall beside the head stops the lean short.
    /// </summary>
    public class PlayerLean : MonoBehaviour
    {
        public float Distance = 0.45f;
        public float RollDegrees = 12f;
        public float Seconds = 0.15f;

        /// <summary>The head's radius for the wall check.</summary>
        public float HeadRadius = 0.15f;

        /// <summary>-1 fully left, 0 upright, 1 fully right.</summary>
        public float Amount { get; private set; }

        /// <summary>A lean key is held.</summary>
        public bool IsLeaning { get; private set; }

        /// <summary>How far the head is out to the side right now (metres, negative is left).</summary>
        public float Sideways { get; private set; }

        /// <summary>World offset of the head from where it would be upright.</summary>
        public Vector3 HeadOffset => transform.right * Sideways;

        private readonly RaycastHit[] hits = new RaycastHit[8];

        /// <summary>Called once per frame with which lean keys are held and where the upright head is (world).</summary>
        public void Tick(bool left, bool right, Vector3 head, float deltaTime)
        {
            int target = (right ? 1 : 0) - (left ? 1 : 0);
            IsLeaning = target != 0;
            float step = Seconds > 0f ? deltaTime / Seconds : 1f;
            Amount = Mathf.MoveTowards(Amount, target, step);

            float wanted = Amount * Distance;
            float room = Room(head, wanted >= 0f ? transform.right : -transform.right, Mathf.Abs(wanted));
            Sideways = Mathf.Sign(wanted) * Mathf.Min(Mathf.Abs(wanted), room);
        }

        public void ResetLean()
        {
            Amount = 0f;
            Sideways = 0f;
            IsLeaning = false;
        }

        /// <summary>How far the head can move along <paramref name="direction"/> before it would touch something.</summary>
        private float Room(Vector3 head, Vector3 direction, float distance)
        {
            if (distance <= 0f)
            {
                return 0f;
            }

            float free = distance;
            int count = Physics.SphereCastNonAlloc(head, HeadRadius, direction, hits, distance + 0.05f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.distance <= 0f || hit.collider.transform.IsChildOf(transform))
                {
                    continue;
                }

                free = Mathf.Min(free, Mathf.Max(0f, hit.distance - 0.05f));
            }

            return free;
        }
    }
}
