using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Moves the camera pivot (the camera's parent) by <see cref="CameraBob"/> after everything else has moved. The
    /// controller keeps writing the camera's own local pose (height, lean, pitch), so the two never fight and nothing
    /// accumulates. Rules (sight, catching) use <c>SightPoint</c>/<c>BodySpec</c>, never the pivot (D-039); item aim and the
    /// flashlight use the camera's world pose, so the bob nudges them by at most a few centimetres and ~1.5 degrees.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class PlayerCameraBob : MonoBehaviour
    {
        /// <summary>Off for PlayMode tests that check camera positions exactly (set in <c>PlayModeSetUp</c>).</summary>
        public static bool Enabled = true;

        /// <summary>Accessibility: every bob amplitude and the grab pull drift shrink to 30 % (toggled with V on the pause screen).</summary>
        public static bool ReduceMotion;

        public const float ReducedScale = 0.3f;

        /// <summary>The longest the view drifts toward a pull, in local metres.</summary>
        public const float PullDrift = 0.06f;

        /// <summary>Degrees of yaw at the full drift.</summary>
        public const float PullYawDegrees = 2f;

        /// <summary>
        /// Where a grab is pulling the view, in local metres (right, up, forward); zero when free. Set by
        /// <see cref="PlayerGrab"/>. It is the direction channel of a struggle; the grip timing goes through sound.
        /// </summary>
        public Vector3 ExternalPull;

        /// <summary>
        /// How far the eyes sink below the controller's eye height (metres, look only): <see cref="PlayerBodyView"/> sets it to where
        /// the sprinting body's head really is, so a crouched, leaning sprint looks from the body's own eyes. Rules never read it.
        /// </summary>
        public float EyeDrop;

        /// <summary>How far the view is tipped up on top of where the player looks (degrees, looks only): falling, the eyes go back to the light they are leaving.</summary>
        public float LookUp;

        /// <summary>How far the view is turned to the right on top of where the player looks (degrees, looks only): placing a gel, the view turns toward the work on the body's side.</summary>
        public float LookRight;

        private float lookRightShown;
        private float lookUpShown;

        /// <summary>The time the eyes take to go to the floor when the player dies alone (s), before the tube goes dark.</summary>
        public const float ToppleSeconds = 0.9f;

        private const float ToppleRollDegrees = 78f;
        private const float TopplePitchDegrees = 14f;

        /// <summary>The lens stops this far above the floor (m).</summary>
        private const float ToppleEyeHeight = 0.2f;

        private float toppleStart = -1f;
        private CrtScreen toppleScreen;

        /// <summary>
        /// Dead and alone, the view goes down with the body: the eyes drop to the floor and roll onto their side, and only then does the tube go dark. With the bob off (tests) the tube goes dark at once.
        /// </summary>
        public void Topple(CrtScreen screen)
        {
            if (!Enabled || Pivot == null)
            {
                screen?.BeginCollapse();
                return;
            }

            toppleStart = Time.time;
            toppleScreen = screen;
        }

        private void ApplyTopple(ref CameraBobPose pose, float scale)
        {
            if (toppleStart < 0f)
            {
                return;
            }

            float t = Mathf.Clamp01((Time.time - toppleStart) / ToppleSeconds);
            if (t >= 1f && toppleScreen != null)
            {
                toppleScreen.BeginCollapse();
                toppleScreen = null;
            }

            // A body folding: slow to go, then all at once, with a small bounce where the head meets the floor.
            float fall = t * t * (3f - 2f * t) * t;
            float height = controller != null && controller.Cam != null ? controller.Cam.transform.localPosition.y : 1.6f;
            EyeDrop = Mathf.Max(0f, height - ToppleEyeHeight) * fall;
            pose.Roll += ToppleRollDegrees * fall * scale;
            pose.Pitch += TopplePitchDegrees * fall * scale;
        }

        public CameraBobTuning Tuning = new CameraBobTuning();

        /// <summary>The camera's parent; moved here, never the camera itself.</summary>
        public Transform Pivot;

        public CameraBob Bob => bob ?? (bob = new CameraBob(Tuning));

        private CameraBob bob;
        private PlayerController controller;
        private PlayerStamina stamina;
        private float lastYaw;
        private bool hasYaw;
        private Vector3 pullShown;

        private void Awake()
        {
            controller = GetComponent<PlayerController>();
            stamina = GetComponent<PlayerStamina>();
        }

        /// <summary>A short jolt of the view (a fright): <paramref name="strength"/> 0..1 over <paramref name="seconds"/>.</summary>
        public void Shake(float strength, float seconds) => Shake(strength, seconds, ShakeDegrees);

        /// <summary>As <see cref="Shake(float, float)"/> with its own peak angle; a weaker shake never cuts a stronger one short.</summary>
        public void Shake(float strength, float seconds, float degrees)
        {
            float wanted = Mathf.Clamp01(strength) * degrees;
            if (wanted < shakeStrength * shakeDegrees * ShakeLeft())
            {
                return;
            }

            shakeStrength = Mathf.Clamp01(strength);
            shakeDegrees = degrees;
            shakeSeconds = Mathf.Max(0.01f, seconds);
            shakeStart = Time.time;
        }

        private float shakeDegrees = ShakeDegrees;

        /// <summary>
        /// A steady tremor while something holds the body (a grab): 0 none, 1 full. Set every frame by its owner and read
        /// as irregular noise, not a swing, so it feels like being gripped rather than rocked.
        /// </summary>
        public float HeldTremor;

        /// <summary>
        /// A slow sway of a dazed head (thrown down and getting up, the user's call 2026-11-03): roll and yaw drift of up to
        /// <see cref="DazeDegrees"/>, fading out over <paramref name="seconds"/>. Look only.
        /// </summary>
        public void Daze(float seconds)
        {
            dazeSeconds = Mathf.Max(0.01f, seconds);
            dazeStart = Time.time;
        }

        /// <summary>Peak sway (degrees) at the start of a daze.</summary>
        public const float DazeDegrees = 4f;

        private float dazeSeconds = 0.01f;
        private float dazeStart = -999f;

        /// <summary>How much daze is left, 1 at the start, 0 when over.</summary>
        public float DazeLeft => Mathf.Clamp01(1f - (Time.time - dazeStart) / dazeSeconds);

        /// <summary>Peak tremor angle (degrees) and head jerk (metres) at full <see cref="HeldTremor"/>.</summary>
        public const float TremorDegrees = 2.2f;
        public const float TremorMetres = 0.035f;

        /// <summary>Head jerk (metres) at full shake strength, on top of the angle.</summary>
        public const float ShakeMetres = 0.06f;

        /// <summary>Peak shake angle (degrees) at full strength.</summary>
        public const float ShakeDegrees = 3.2f;

        private float shakeStrength;
        private float shakeSeconds = 0.01f;
        private float shakeStart = -999f;

        private float ShakeLeft() => Mathf.Clamp01(1f - (Time.time - shakeStart) / shakeSeconds);

        /// <summary>Smooth noise in -1..1.</summary>
        private static float Noise(float t, float seed) => Mathf.PerlinNoise(t, seed) * 2f - 1f;

        public void ResetBob()
        {
            shakeStrength = 0f;
            HeldTremor = 0f;
            dazeStart = -999f;
            EyeDrop = 0f;
            LookUp = 0f;
            LookRight = 0f;
            lookUpShown = 0f;
            toppleStart = -1f;
            toppleScreen = null;
            Bob.Reset();
            hasYaw = false;
            pullShown = Vector3.zero;
            if (Pivot != null)
            {
                Pivot.localPosition = Vector3.zero;
                Pivot.localRotation = Quaternion.identity;
            }
        }

        private void LateUpdate()
        {
            if (Pivot == null)
            {
                return;
            }

            if (!Enabled)
            {
                Pivot.localPosition = Vector3.down * EyeDrop;
                Pivot.localRotation = Quaternion.identity;
                KeepLensOutOfThings();
                return;
            }

            float dt = Time.deltaTime;
            float yaw = transform.eulerAngles.y;
            float yawRate = 0f;
            if (hasYaw && dt > 0f)
            {
                float turned = Mathf.DeltaAngle(lastYaw, yaw);
                // A teleport or respawn snaps the facing; that is not a turn of the neck.
                yawRate = Mathf.Abs(turned) > 90f ? 0f : turned / dt;
            }

            lastYaw = yaw;
            hasYaw = true;

            Vector3 velocity = controller != null ? controller.PlanarVelocity : Vector3.zero;
            CameraBobInput input = new CameraBobInput
            {
                DeltaTime = dt,
                Speed = velocity.magnitude,
                Lateral = Vector3.Dot(velocity, transform.right),
                YawRate = yawRate,
                StaminaRatio = stamina != null && stamina.Pool != null ? stamina.Pool.Ratio : 1f,
                Grounded = controller == null || controller.Rigid == null || controller.Rigid.isKinematic || controller.IsGrounded,
                Sliding = controller != null && controller.IsSliding,
                Crouched = controller != null && controller.Posture == Posture.Crouch
            };

            CameraBobPose pose = Bob.Step(input);
            float scale = ReduceMotion ? ReducedScale : 1f;
            pullShown = Vector3.Lerp(pullShown, ExternalPull * scale, 1f - Mathf.Exp(-10f * dt));
            float drift = PullDrift * scale;
            pose.X = pose.X * scale + pullShown.x;
            pose.Y *= scale;
            pose.Pitch *= scale;
            lookUpShown = Mathf.MoveTowards(lookUpShown, LookUp, LookUpRate * dt);
            pose.Pitch -= lookUpShown;
            lookRightShown = Mathf.MoveTowards(lookRightShown, LookRight, LookUpRate * dt);
            ApplyTopple(ref pose, scale);
            pose.Roll *= scale;
            if (controller != null)
            {
                if (controller.Ladder != null && controller.Ladder.IsOnLadder)
                {
                    pose.Roll += controller.Ladder.SwayRoll * scale;
                    pose.Y += controller.Ladder.SwayBobY * scale;
                }
                if (controller.VentCrawl != null && controller.VentCrawl.TransitionBlend01 > 0.001f)
                {
                    pose.Roll += controller.VentCrawl.CrawlRoll * scale;
                }
            }
            // Shakes are irregular (noise), not a sine: a swing reads as rocking, noise reads as being jarred.
            float left = ShakeLeft();
            float shake = shakeStrength * left * shakeDegrees * scale;
            float tremor = Mathf.Clamp01(HeldTremor) * TremorDegrees * scale;
            float jerk = (shakeStrength * left * ShakeMetres * (shakeDegrees / ShakeDegrees) + Mathf.Clamp01(HeldTremor) * TremorMetres) * scale;
            if (shake + tremor > 0f)
            {
                float t = Time.time;
                pose.Pitch += shake * Noise(t * 22f, 0.1f) + tremor * Noise(t * 9f, 3.3f);
                pose.Roll += shake * 0.8f * Noise(t * 19f, 7.7f) + tremor * 0.8f * Noise(t * 8f, 11.1f);
                float daze = DazeDegrees * DazeLeft * scale;
                pose.Roll += daze * Noise(t * 0.7f, 3.3f);
                pose.Yaw += daze * 0.6f * Noise(t * 0.5f, 5.9f);
                pose.Yaw += shake * 0.5f * Noise(t * 17f, 5.5f) + tremor * 0.5f * Noise(t * 7f, 13.3f);
                pose.X += jerk * Noise(t * 20f, 17.7f);
                pose.Y += jerk * Noise(t * 18f, 19.9f);
            }
            pose.Yaw = pose.Yaw * scale + lookRightShown + (drift > 0f ? pullShown.x / drift * PullYawDegrees * scale : 0f);
            // Turn about the eyes, not the feet: the pivot sits at the feet and the camera above it.
            Quaternion turn = Quaternion.Euler(pose.Pitch, pose.Yaw, pose.Roll);
            Vector3 eyes = controller != null && controller.Cam != null ? controller.Cam.transform.localPosition : Vector3.zero;
            Pivot.localRotation = turn;
            Pivot.localPosition = new Vector3(pose.X, pose.Y - EyeDrop, pullShown.z) + eyes - turn * eyes;
            KeepLensOutOfThings();
        }

        /// <summary>How fast the view tips up (degrees per second).</summary>
        private const float LookUpRate = 180f;

        private static readonly RaycastHit[] lensHits = new RaycastHit[16];

        /// <summary>
        /// Looks only: the eyes sit ahead of the body's axis (<see cref="BodySpec.CameraAhead"/>, 0.09 m inside the capsule's front),
        /// and a sprint carries the body up to a physics step (0.14 m) into a door leaf before the engine pushes it out, which
        /// showed the inside of the leaf for a frame. The lens is drawn back along the line from the axis to the eyes until its
        /// near plane is clear of anything solid (the body's own colliders aside); the rules never read the camera.
        /// </summary>
        private void KeepLensOutOfThings()
        {
            if (controller == null || controller.Cam == null)
            {
                return;
            }

            Camera lens = controller.Cam;
            Vector3 eye = lens.transform.position;
            Vector3 origin = new Vector3(transform.position.x, eye.y, transform.position.z);
            Vector3 toEye = eye - origin;
            float distance = toEye.magnitude;
            if (distance < 1e-4f)
            {
                return;
            }

            Vector3 dir = toEye / distance;
            float halfHeight = Mathf.Tan(lens.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float nearCorner = lens.nearClipPlane * Mathf.Sqrt(1f + halfHeight * halfHeight * (1f + lens.aspect * lens.aspect));
            int count = Physics.SphereCastNonAlloc(origin, nearCorner, dir, lensHits, distance, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            float free = distance;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = lensHits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform) || hit.distance <= 0f)
                {
                    continue;
                }

                free = Mathf.Min(free, hit.distance);
            }

            // A leaf the body is passing through (Door.UpdateLeafContacts) can be at the axis itself, where the cast starts inside it
            // and sees nothing: then the first of these places whose near plane is clear, back to a little behind the axis.
            float back = distance - free;
            foreach (float along in new[] { free, 0f, -nearCorner * 1.5f })
            {
                if (!LensOverlaps(origin + dir * along, nearCorner))
                {
                    back = distance - along;
                    break;
                }
            }

            if (back > 0f)
            {
                Pivot.position -= dir * back;
            }
        }

        private static readonly Collider[] lensOverlaps = new Collider[16];

        private bool LensOverlaps(Vector3 at, float radius)
        {
            int count = Physics.OverlapSphereNonAlloc(at, radius, lensOverlaps, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (lensOverlaps[i] != null && !lensOverlaps[i].transform.IsChildOf(transform))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
