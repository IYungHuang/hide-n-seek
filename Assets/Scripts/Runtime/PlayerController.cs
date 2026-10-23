using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public float WalkSpeed = 4.6f;
        public float SprintSpeed = 7.2f;
        public float MouseSensitivity = 2f;
        public float Gravity = -20f;
        public float JumpHeight = 0.9f;
        public float LandingNoiseSeconds = 0.45f;
        public Camera Cam;

        /// <summary>Where intent comes from. Defaults to keyboard and mouse; swap for touch, bots, or network input.</summary>
        public IPlayerInput InputSource;

        public bool IsSprinting { get; private set; }
        public bool IsLandingNoisy => Time.time - lastLandingTime <= LandingNoiseSeconds;
        public bool WasMovingRecently => Time.time - lastMoveTime <= 0.8f;

        public float NoiseLevel
        {
            get
            {
                if (IsSprinting || IsLandingNoisy)
                {
                    return 1f;
                }

                if (controller != null && !controller.isGrounded)
                {
                    return 0.65f;
                }

                return IsMoving ? 0.35f : 0.05f;
            }
        }

        public bool IsMoving { get; private set; }

        private CharacterController controller;
        private GrayboxAudio audio;
        private float pitch;
        private float verticalVelocity;
        private float lastLandingTime = -10f;
        private float lastMoveTime = -10f;
        private bool wasGrounded = true;

        private void Awake()
        {
            if (InputSource == null)
            {
                InputSource = new KeyboardMouseInput();
            }

            controller = GetComponent<CharacterController>();
            audio = GetComponent<GrayboxAudio>();
            if (Cam == null)
            {
                Cam = GetComponentInChildren<Camera>();
            }
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            wasGrounded = true;
        }

        private void Update()
        {
            if (GrayboxGame.Instance != null &&
                (GrayboxGame.Instance.RoundOver || GrayboxGame.Instance.IsPaused))
            {
                IsMoving = false;
                IsSprinting = false;
                return;
            }

            if (Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            PlayerInputFrame frame = InputSource.Read();
            HandleLook(frame);
            HandleMove(frame);
        }

        private void HandleLook(PlayerInputFrame frame)
        {
            if (Cursor.lockState != CursorLockMode.Locked || Cam == null)
            {
                return;
            }

            float mouseX = frame.LookX * MouseSensitivity;
            float mouseY = frame.LookY * MouseSensitivity;

            transform.Rotate(Vector3.up * mouseX);
            pitch = Mathf.Clamp(pitch - mouseY, -80f, 80f);
            Cam.transform.localEulerAngles = new Vector3(pitch, 0f, 0f);
        }

        private void HandleMove(PlayerInputFrame frame)
        {
            float x = frame.MoveX;
            float z = frame.MoveY;

            Vector3 input = new Vector3(x, 0f, z);
            if (input.sqrMagnitude > 1f)
            {
                input.Normalize();
            }

            IsMoving = input.sqrMagnitude > 0.01f;
            if (IsMoving)
            {
                lastMoveTime = Time.time;
            }

            IsSprinting = IsMoving && z > 0.1f && frame.Sprint;

            if (frame.Jump && controller.isGrounded)
            {
                verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(Gravity) * JumpHeight);
                if (audio != null)
                {
                    audio.PlayJump();
                }
            }

            float speed = IsSprinting ? SprintSpeed : WalkSpeed;
            Vector3 move = (transform.right * input.x + transform.forward * input.z) * speed;
            controller.Move(move * Time.deltaTime);

            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }

            verticalVelocity += Gravity * Time.deltaTime;
            controller.Move(Vector3.up * (verticalVelocity * Time.deltaTime));

            bool groundedAfterMove = controller.isGrounded;
            bool justLanded = !wasGrounded && groundedAfterMove && verticalVelocity <= 0f;
            if (justLanded)
            {
                lastLandingTime = Time.time;
                if (audio != null)
                {
                    audio.PlayLand();
                }
            }
            else if (groundedAfterMove && IsMoving && audio != null)
            {
                audio.PlayFootstep(IsSprinting);
            }

            wasGrounded = groundedAfterMove;
        }

        public void Teleport(Vector3 position)
        {
            controller.enabled = false;
            transform.position = position;
            controller.enabled = true;
            verticalVelocity = 0f;
            lastMoveTime = -10f;
            wasGrounded = true;
            pitch = 0f;
            if (Cam != null)
            {
                Cam.transform.localEulerAngles = Vector3.zero;
            }
        }
    }
}
