using UnityEngine;

namespace HideNSeek
{
    /// <summary>Lets the player hold a nearby door ajar to look through the crack. Release (or step away) and it springs shut.</summary>
    public class PlayerPeek : MonoBehaviour
    {
        public RoomMap Map;
        public float MaxDistance = 1.5f;
        public float MaxAngleDegrees = 45f;

        public bool IsPeeking => current != null;

        private Door current;
        private IDoorBody self;

        private IDoorBody Self => self ?? (self = GetComponent<PlayerController>());

        /// <summary>Called once per frame with whether the peek key is held; returns whether a door is being held ajar.</summary>
        public bool Tick(bool held)
        {
            Door target = held ? FindDoor() : null;

            if (current != null && current != target)
            {
                current.SetPeek(Self, 0, false);
            }

            current = target;
            if (current != null)
            {
                Vector3 relative = transform.position - current.Midpoint;
                int side = Vector3.Dot(relative, current.Normal) >= 0f ? 1 : -1;
                current.SetPeek(Self, side, true);
            }

            return current != null;
        }

        private Door FindDoor()
        {
            if (Map == null)
            {
                return null;
            }

            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward.Normalize();

            Door best = null;
            float bestDistance = MaxDistance;
            foreach (Door door in Map.Doors)
            {
                Vector3 toDoor = door.Midpoint - transform.position;
                toDoor.y = 0f;
                float distance = toDoor.magnitude;
                if (distance > bestDistance || distance < 0.01f)
                {
                    continue;
                }

                if (Vector3.Angle(forward, toDoor) > MaxAngleDegrees)
                {
                    continue;
                }

                best = door;
                bestDistance = distance;
            }

            return best;
        }
    }
}
