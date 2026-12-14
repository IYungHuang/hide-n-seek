using UnityEngine;

namespace HideNSeek.Runtime
{
    /// <summary>
    /// Drives independent 3D eyeballs (<c>Eye_L</c>, <c>Eye_R</c>) to smoothly track a target
    /// (defaulting to <see cref="Camera.main"/>) with anatomical yaw/pitch clamps, subtle micro-saccades,
    /// and optional periodic blinking via <c>Blink_L</c> / <c>Blink_R</c> BlendShapes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EyeLookAtController : MonoBehaviour
    {
        [Header("References (auto-discovered if empty)")]
        public Transform EyeLeft;
        public Transform EyeRight;
        public SkinnedMeshRenderer FaceRenderer;
        public Transform Target;

        [Header("Look-At Limits")]
        [Range(5f, 35f)] public float MaxYawDeg = 22f;
        [Range(3f, 20f)] public float MaxPitchDeg = 12f;
        [Range(1f, 30f)] public float TrackingSpeed = 10f;
        [Range(0.5f, 25f)] public float MaxTrackDistance = 12f;
        [Range(0f, 3f)] public float MicroSaccadeDeg = 0.8f;

        [Header("Automatic Blinking")]
        public bool EnableAutoBlink = true;
        public float MinBlinkInterval = 2.6f;
        public float MaxBlinkInterval = 5.8f;
        public float BlinkDuration = 0.14f;

        private Quaternion _restLocalL;
        private Quaternion _restLocalR;
        private bool _initialized;
        private int _blinkLeftIndex = -1;
        private int _blinkRightIndex = -1;
        private float _nextBlinkTime;
        private float _blinkTimer = -1f;
        private float _saccadeSeed;

        private void Awake()
        {
            AutoBindReferences();
            CacheRestPose();
            _saccadeSeed = Random.Range(0f, 100f);
            _nextBlinkTime = Time.time + Random.Range(MinBlinkInterval, MaxBlinkInterval);
        }

        public void AutoBindReferences()
        {
            if (EyeLeft == null) EyeLeft = FindDeepChild(transform, "Eye_L");
            if (EyeRight == null) EyeRight = FindDeepChild(transform, "Eye_R");
            if (FaceRenderer == null) FaceRenderer = GetComponentInChildren<SkinnedMeshRenderer>();

            if (FaceRenderer != null && FaceRenderer.sharedMesh != null)
            {
                _blinkLeftIndex = FaceRenderer.sharedMesh.GetBlendShapeIndex("Blink_L");
                _blinkRightIndex = FaceRenderer.sharedMesh.GetBlendShapeIndex("Blink_R");
            }
        }

        private void CacheRestPose()
        {
            if (EyeLeft != null) _restLocalL = EyeLeft.localRotation;
            if (EyeRight != null) _restLocalR = EyeRight.localRotation;
            _initialized = true;
        }

        private void LateUpdate()
        {
            if (!_initialized) CacheRestPose();
            UpdateEyeTracking();
            if (EnableAutoBlink) UpdateAutoBlink();
        }

        private void UpdateEyeTracking()
        {
            if (EyeLeft == null && EyeRight == null) return;

            Transform target = Target;
            if (target == null && Camera.main != null) target = Camera.main.transform;

            float dt = Time.deltaTime;
            float blend = 1f - Mathf.Exp(-TrackingSpeed * dt);

            float sacYaw = (Mathf.PerlinNoise(_saccadeSeed, Time.time * 1.3f) - 0.5f) * 2f * MicroSaccadeDeg;
            float sacPitch = (Mathf.PerlinNoise(_saccadeSeed + 17.3f, Time.time * 1.1f) - 0.5f) * 2f * (MicroSaccadeDeg * 0.6f);

            UpdateSingleEye(EyeLeft, _restLocalL, target, blend, sacYaw, sacPitch);
            UpdateSingleEye(EyeRight, _restLocalR, target, blend, sacYaw, sacPitch);
        }

        private void UpdateSingleEye(Transform eye, Quaternion restLocal, Transform target, float blend, float sacYaw, float sacPitch)
        {
            if (eye == null || eye.parent == null) return;

            Quaternion desired = restLocal;
            if (target != null)
            {
                Vector3 toTargetW = target.position - eye.position;
                float dist = toTargetW.magnitude;
                if (dist > 0.08f && dist <= MaxTrackDistance)
                {
                    // Convert world direction into the eye's rest local frame (where +Z is forward in Unity FBX)
                    Quaternion restWorld = eye.parent.rotation * restLocal;
                    Vector3 localDir = Quaternion.Inverse(restWorld) * (toTargetW / dist);
                    if (localDir.z > 0.15f)
                    {
                        float yaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg + sacYaw;
                        float pitch = -Mathf.Atan2(localDir.y, Mathf.Sqrt(localDir.x * localDir.x + localDir.z * localDir.z)) * Mathf.Rad2Deg + sacPitch;
                        yaw = Mathf.Clamp(yaw, -MaxYawDeg, MaxYawDeg);
                        pitch = Mathf.Clamp(pitch, -MaxPitchDeg, MaxPitchDeg);
                        desired = restLocal * Quaternion.Euler(pitch, yaw, 0f);
                    }
                }
            }

            eye.localRotation = Quaternion.Slerp(eye.localRotation, desired, blend);
        }

        private void UpdateAutoBlink()
        {
            if (FaceRenderer == null || (_blinkLeftIndex < 0 && _blinkRightIndex < 0)) return;

            if (_blinkTimer < 0f && Time.time >= _nextBlinkTime)
            {
                _blinkTimer = 0f;
            }

            float weight = 0f;
            if (_blinkTimer >= 0f)
            {
                _blinkTimer += Time.deltaTime;
                float half = Mathf.Max(0.02f, BlinkDuration * 0.5f);
                if (_blinkTimer < half)
                {
                    weight = (_blinkTimer / half) * 100f;
                }
                else if (_blinkTimer < BlinkDuration)
                {
                    weight = (1f - (_blinkTimer - half) / half) * 100f;
                }
                else
                {
                    _blinkTimer = -1f;
                    _nextBlinkTime = Time.time + Random.Range(MinBlinkInterval, MaxBlinkInterval);
                    weight = 0f;
                }
            }

            if (_blinkLeftIndex >= 0) FaceRenderer.SetBlendShapeWeight(_blinkLeftIndex, weight);
            if (_blinkRightIndex >= 0) FaceRenderer.SetBlendShapeWeight(_blinkRightIndex, weight);
        }

        private static Transform FindDeepChild(Transform parent, string targetName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == targetName) return c;
                Transform found = FindDeepChild(c, targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
