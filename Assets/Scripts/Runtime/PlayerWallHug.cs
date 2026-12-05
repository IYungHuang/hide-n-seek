using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Back-to-the-wall mode (the user's picks, 2026-12-05): a key toggles it next to a wall, the body goes only along the wall at
    /// <see cref="WallHugRules.Speed"/>, the view looks freely within <see cref="WallHugRules.MaxLookYaw"/> of straight out of the wall,
    /// and it changes no rule (vision and noise are untouched). This class holds the mode's state and probes the real walls; the
    /// <see cref="PlayerController"/> asks it for the velocity and the body's turn, and <see cref="PlayerBodyView"/> reads it for the clip.
    /// </summary>
    public sealed class PlayerWallHug
    {
        private static readonly float[] ProbeHeights = { 0.4f, 0.95f, 1.4f };
        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        /// <summary>The mode is on: the body has its back to <see cref="Normal"/>'s wall.</summary>
        public bool Active { get; private set; }

        /// <summary>The wall's outward normal (flat, unit): the way the body faces while hugging.</summary>
        public Vector3 Normal { get; private set; } = Vector3.forward;

        /// <summary>Where the view looks, in degrees from straight out of the wall (positive is to the body's right).</summary>
        public float LookOffset { get; private set; }

        /// <summary>The body's speed along the wall now (m/s, positive is the body's right).</summary>
        public float LateralSpeed { get; private set; }

        /// <summary>The body is shuffling along the wall (not standing still against it).</summary>
        public bool Moving => Active && Mathf.Abs(LateralSpeed) > 0.05f;

        /// <summary>The way along the wall that is the body's right while it faces <see cref="Normal"/>.</summary>
        public Vector3 Tangent => Vector3.Cross(Vector3.up, Normal);

        /// <summary>
        /// Looks for the nearest wall around the body (eight flat directions) and starts the mode on it. Returns false with nothing
        /// near enough. <paramref name="radius"/> is the capsule's radius: the reach counts from the body's surface.
        /// </summary>
        public bool TryEnter(Transform body, float radius, float scale)
        {
            float best = float.MaxValue;
            Vector3 bestNormal = Vector3.zero;
            for (int i = 0; i < 8; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, body.eulerAngles.y + i * 45f, 0f) * Vector3.forward;
                if (!Probe(body, direction, radius, scale, WallHugRules.EnterReach, out float distance, out Vector3 normal))
                {
                    continue;
                }

                if (distance < best)
                {
                    best = distance;
                    bestNormal = normal;
                }
            }

            if (bestNormal == Vector3.zero)
            {
                return false;
            }

            Active = true;
            Normal = bestNormal;
            LateralSpeed = 0f;
            LookOffset = 0f;
            return true;
        }

        /// <summary>True while the hugged wall is still under the back (three probes, <see cref="WallHugRules.ProbesNeeded"/> must touch it).</summary>
        public bool WallStillThere(Transform body, float radius, float scale)
        {
            int hits = 0;
            foreach (float height in ProbeHeights)
            {
                if (ProbeAt(body.position + Vector3.up * (height * scale), -Normal, radius, WallHugRules.StayReach, out _, out Vector3 normal)
                    && Vector3.Dot(normal, Normal) > 0.9f)
                {
                    hits++;
                }
            }

            return WallHugRules.WallStillThere(hits);
        }

        /// <summary>Ends the mode. The view's offset is returned so the body can take it as its own yaw (the view does not jump).</summary>
        public float Leave()
        {
            float offset = LookOffset;
            Active = false;
            LookOffset = 0f;
            LateralSpeed = 0f;
            return offset;
        }

        /// <summary>The wanted velocity for a strafe input: along the wall at the fixed speed, with a little push into it.</summary>
        public Vector3 Wanted(float moveX)
        {
            LateralSpeed = WallHugRules.LateralSpeed(moveX);
            return Tangent * LateralSpeed - Normal * WallHugRules.PressSpeed;
        }

        /// <summary>Turns the view by a mouse delta, held within range of straight out of the wall.</summary>
        public void Look(float deltaYaw)
        {
            LookOffset = WallHugRules.StepLook(LookOffset, deltaYaw);
        }

        /// <summary>Turns the body toward facing out of the wall; the view stays on the world direction it had (its offset takes the difference).</summary>
        public float TurnBody(Transform body, float deltaTime)
        {
            float target = WallHugRules.FacingYaw(Normal.x, Normal.z);
            float yaw = body.eulerAngles.y;
            float step = Mathf.MoveTowardsAngle(yaw, target, WallHugRules.TurnSpeed * deltaTime);
            float turned = Mathf.DeltaAngle(yaw, step);
            if (Mathf.Abs(turned) > 0f)
            {
                body.rotation = Quaternion.Euler(0f, step, 0f);
                // The camera is a child of the body: counter-rotate its offset so the view does not swing with the body.
                LookOffset = WallHugRules.StepLook(LookOffset, -turned);
            }

            return turned;
        }

        private static bool Probe(Transform body, Vector3 direction, float radius, float scale, float reach, out float distance, out Vector3 normal)
        {
            return ProbeAt(body.position + Vector3.up * (ProbeHeights[1] * scale), direction, radius, reach, out distance, out normal);
        }

        private static bool ProbeAt(Vector3 origin, Vector3 direction, float radius, float reach, out float distance, out Vector3 normal)
        {
            distance = float.MaxValue;
            normal = Vector3.zero;
            int count = Physics.RaycastNonAlloc(origin, direction, Hits, radius + reach, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = Hits[i];
                // Only fixed, upright wall faces: not a prop, a door leaf, another body or a floor.
                if (hit.rigidbody != null || Mathf.Abs(hit.normal.y) > 0.3f)
                {
                    continue;
                }

                float surface = hit.distance - radius;
                if (surface < distance)
                {
                    distance = surface;
                    Vector3 flat = new Vector3(hit.normal.x, 0f, hit.normal.z);
                    normal = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.zero;
                }
            }

            return normal != Vector3.zero;
        }
    }
}
