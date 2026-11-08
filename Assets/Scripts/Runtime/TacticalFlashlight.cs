using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Handheld tactical flashlight with ambient flickers and high-beam strobe burst.
    /// Can momentarily dazzle/stun Onis who are facing the player, but has limited battery charges.
    /// </summary>
    public class TacticalFlashlight : MonoBehaviour
    {
        public int BatteryCharges { get; private set; } = 3;
        public int MaxCharges => 3;
        public bool IsEquipped => playerRig != null && playerRig.Inventory != null && playerRig.Inventory.Slot == PickupType.TacticalFlashlight;

        private Light spotLight;
        private PlayerRig playerRig;
        private Camera playerCamera;
        private float strobeEndTime;
        private bool isStrobing;

        private const float NormalIntensity = 1.35f;
        private const float StrobeIntensity = 6.0f;
        private const float StrobeDuration = 0.45f;
        private const float StrobeRange = 11.0f;
        private const float StrobeAngle = 55.0f;

        public void Setup(PlayerRig rig, Camera cam)
        {
            playerRig = rig;
            playerCamera = cam;

            GameObject lightObj = new GameObject("TacticalFlashlightSpot");
            lightObj.transform.SetParent(cam != null ? cam.transform : transform, false);
            lightObj.transform.localPosition = new Vector3(0.22f, -0.15f, 0.35f);
            lightObj.transform.localRotation = Quaternion.identity;

            spotLight = lightObj.AddComponent<Light>();
            spotLight.type = LightType.Spot;
            spotLight.range = 16f;
            spotLight.spotAngle = StrobeAngle;
            spotLight.color = new Color(1.0f, 0.96f, 0.88f);
            spotLight.intensity = 0f;
            spotLight.shadows = LightShadows.None;
        }

        public void ResetCharges()
        {
            BatteryCharges = MaxCharges;
        }

        public bool TryStrobe()
        {
            if (!IsEquipped)
            {
                return false;
            }

            if (BatteryCharges <= 0)
            {
                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayFlashlightClick();
                }
                return false;
            }

            BatteryCharges--;
            isStrobing = true;
            strobeEndTime = Time.time + StrobeDuration;

            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayFlashlightPop();
            }

            // Dazzle check against Onis in front
            Vector3 camPos = playerCamera != null ? playerCamera.transform.position : transform.position;
            Vector3 camForward = playerCamera != null ? playerCamera.transform.forward : transform.forward;

            if (GrayboxGame.Instance != null)
            {
                foreach (OniController oni in GrayboxGame.Instance.Onis)
                {
                    if (oni == null || !oni.isActiveAndEnabled) continue;

                    Vector3 toOni = oni.transform.position - camPos;
                    float dist = toOni.magnitude;
                    if (dist > StrobeRange) continue;

                    toOni.Normalize();
                    float angle = Vector3.Angle(camForward, toOni);
                    if (angle > (StrobeAngle * 0.5f)) continue;

                    // Oni must be facing the light (not turned away)
                    float facingDot = Vector3.Dot(oni.transform.forward, -camForward);
                    if (facingDot < 0.2f) continue;

                    // Unobstructed line of sight
                    if (Physics.Linecast(camPos, oni.EyePosition, out RaycastHit hit, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.collider.GetComponentInParent<OniController>() != oni)
                        {
                            continue;
                        }
                    }

                    if (oni.Body != null && oni.Body.VulnerableToFlashlightStun)
                    {
                        oni.ApplyStun(oni.Body.FlashlightStunDuration);
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Kicking a wall down, both fists guard and the torch is put away, so its light is off until the kicking stops (the user's pick,
        /// 2026-11-08: "護胸，燈關掉").
        /// </summary>
        public bool IsStowedForKick => PlayerBodyView.KickGuardOverItem && playerRig != null && playerRig.Kick.IsKicking;

        private void Update()
        {
            if (spotLight == null) return;

            bool active = IsEquipped && BatteryCharges > 0 && !IsStowedForKick;
            if (!active)
            {
                spotLight.enabled = false;
                return;
            }

            spotLight.enabled = true;

            if (isStrobing)
            {
                spotLight.intensity = StrobeIntensity;
                spotLight.range = 22f;
                if (Time.time >= strobeEndTime)
                {
                    isStrobing = false;
                }
            }
            else
            {
                spotLight.range = 16f;
                // Subtle atmospheric flickering bulb
                float flicker = (Mathf.PerlinNoise(Time.time * 26f, 0f) - 0.5f) * 0.42f;
                spotLight.intensity = Mathf.Max(0.2f, NormalIntensity + flicker);
            }
        }
    }
}
