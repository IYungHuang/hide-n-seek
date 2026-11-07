using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Lets the player hold a nearby door ajar to look through the crack. Release (or step away) and it springs shut. The door is held with
    /// the hand (the user's pick, 2026-11-07), so it opens only once the hand is on it: farther off the body first steps up to the door.
    /// A door in hand stays in hand while the key is held and the body turns, up to <see cref="MaxHeldTurn"/> (the user's recording, 2026-11-07:
    /// the view from the body to the door's middle was asked again every frame, and past its 45 degrees near the door the hand let go and took hold again).
    /// </summary>
    public class PlayerPeek : MonoBehaviour
    {
        public RoomMap Map;
        public float MaxDistance = 1.5f;
        public float MaxAngleDegrees = 45f;

        /// <summary>How close to the door's plane the body must be for the hand to be on the leaf (m).</summary>
        public const float HandReach = 0.55f;

        /// <summary>
        /// Where the body stops (m from the plane): the leaf under the hand has swung about 0.2 m past the plane by then, so a 0.25 m capsule stands
        /// a little into the opening's depth and the arm (about 0.44 m from the axis) reaches it. It comes this last part slowly, so the leaf has gone.
        /// </summary>
        public const float StandAt = 0.20f;

        /// <summary>How hard the stick is pressed for the last steps under the hand (of a full press).</summary>
        private const float SlowPress = 0.25f;

        private const float CrouchStandAt = 0.12f;

        /// <summary>Out to here (m from the plane) it steps back when it lets go: clear of the shut leaf.</summary>
        private const float StepBackTo = 0.33f;

        /// <summary>How far the body may turn from square to the door it holds before the hand comes off (degrees).</summary>
        public const float MaxHeldTurn = 90f;

        private Door lastDoor;
        private int heldSide;

        /// <summary>The forward press the body walks up with this frame (0 = none).</summary>
        public float StepPress { get; private set; }

        /// <summary>A door is being held ajar with the hand.</summary>
        public bool IsPeeking => current != null;

        /// <summary>The door being held ajar, or null.</summary>
        public Door Current => current;

        /// <summary>The key is held and the body is walking up to the door.</summary>
        public bool IsSteppingIn { get; private set; }

        /// <summary>The key is held facing the door: a forward press is only <see cref="StepPress"/>, so the body stops at the crack it holds.</summary>
        public bool CapsForward { get; private set; }

        private Door current;
        private IDoorBody self;

        private IDoorBody Self => self ?? (self = GetComponent<PlayerController>());

        /// <summary>Called once per frame with whether the peek key is held; returns whether a door is being held ajar.</summary>
        public bool Tick(bool held)
        {
            Door target = !held ? null : current != null && KeepsHold(current) ? current : FindDoor();
            IsSteppingIn = false;
            CapsForward = false;
            StepPress = 0f;
            if (target != null)
            {
                lastDoor = target;
            }
            else if (lastDoor != null)
            {
                // Let go: it stands where the shut leaf will be, so it steps back out of the way.
                if (Mathf.Abs(Vector3.Dot(transform.position - lastDoor.Midpoint, lastDoor.Normal)) < StepBackTo)
                {
                    StepPress = -SlowPress * 2f;
                }
                else
                {
                    lastDoor = null;
                }
            }

            if (target != null)
            {
                float toPlane = Mathf.Abs(Vector3.Dot(transform.position - target.Midpoint, target.Normal));
                int facingSide = Vector3.Dot(transform.position - target.Midpoint, target.Normal) >= 0f ? 1 : -1;
                CapsForward = Vector3.Dot(transform.forward, target.Normal * -facingSide) > 0.5f;
                // Crouched the shoulders sit further back, so the body comes closer.
                PlayerController body = Self as PlayerController;
                IsSteppingIn = CapsForward && toPlane > (body != null && body.Posture == HideNSeek.Core.Posture.Crouch ? CrouchStandAt : StandAt);
                StepPress = !IsSteppingIn ? 0f : toPlane > HandReach ? 1f : SlowPress;
                float reach = target == current ? HandReach + 0.1f : HandReach;
                if (toPlane > reach)
                {
                    SetFar();
                    return true;
                }
            }

            if (current != null && current != target)
            {
                current.SetPeek(Self, 0, false);
            }

            if (target != null && target != current)
            {
                heldSide = Vector3.Dot(transform.position - target.Midpoint, target.Normal) >= 0f ? 1 : -1;
            }

            current = target;
            if (current != null)
            {
                current.SetPeek(Self, heldSide, true);
            }

            return current != null;
        }

        /// <summary>The door in hand stays while the body is on the side it took hold from, near it, and not turned away.</summary>
        private bool KeepsHold(Door door)
        {
            Vector3 relative = transform.position - door.Midpoint;
            relative.y = 0f;
            if (relative.magnitude > MaxDistance || Vector3.Dot(relative, door.Normal) * heldSide < 0f)
            {
                return false;
            }

            Vector3 forward = transform.forward;
            forward.y = 0f;
            return Vector3.Angle(forward, door.Normal * -heldSide) <= MaxHeldTurn;
        }

        /// <summary>Not in reach yet: whatever was held is let go, and the door wanted is only walked up to.</summary>
        private void SetFar()
        {
            if (current != null)
            {
                current.SetPeek(Self, 0, false);
                current = null;
            }
        }

        public Door FindDoor()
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

                // Close to the door its middle can lie to the side: the body must face the door itself too.
                Vector3 square = door.Normal * Mathf.Sign(Vector3.Dot(toDoor, door.Normal));
                if (Vector3.Angle(forward, square) > MaxHeldTurn)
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
