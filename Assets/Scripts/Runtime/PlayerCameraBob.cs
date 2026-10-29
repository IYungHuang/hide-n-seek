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

        public CameraBobTuning Tuning = new CameraBobTuning();

        /// <summary>The camera's parent; moved here, never the camera itself.</summary>
        public Transform Pivot;

        public CameraBob Bob => bob ?? (bob = new CameraBob(Tuning));

        private CameraBob bob;
        private PlayerController controller;
        private PlayerStamina stamina;
        private CharacterController character;
        private float lastYaw;
        private bool hasYaw;
        private Vector3 pullShown;

        private void Awake()
        {
            controller = GetComponent<PlayerController>();
            stamina = GetComponent<PlayerStamina>();
            character = GetComponent<CharacterController>();
        }

        public void ResetBob()
        {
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
                Pivot.localPosition = Vector3.zero;
                Pivot.localRotation = Quaternion.identity;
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
                Grounded = character == null || !character.enabled || character.isGrounded,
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
            pose.Roll *= scale;
            pose.Yaw = pose.Yaw * scale + (drift > 0f ? pullShown.x / drift * PullYawDegrees * scale : 0f);
            // Turn about the eyes, not the feet: the pivot sits at the feet and the camera above it.
            Quaternion turn = Quaternion.Euler(pose.Pitch, pose.Yaw, pose.Roll);
            Vector3 eyes = controller != null && controller.Cam != null ? controller.Cam.transform.localPosition : Vector3.zero;
            Pivot.localRotation = turn;
            Pivot.localPosition = new Vector3(pose.X, pose.Y, pullShown.z) + eyes - turn * eyes;
        }
    }
}
