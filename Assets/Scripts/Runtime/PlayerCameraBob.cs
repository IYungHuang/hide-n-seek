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
            // Turn about the eyes, not the feet: the pivot sits at the feet and the camera above it.
            Quaternion turn = Quaternion.Euler(pose.Pitch, pose.Yaw, pose.Roll);
            Vector3 eyes = controller != null && controller.Cam != null ? controller.Cam.transform.localPosition : Vector3.zero;
            Pivot.localRotation = turn;
            Pivot.localPosition = new Vector3(pose.X, pose.Y, 0f) + eyes - turn * eyes;
        }
    }
}
