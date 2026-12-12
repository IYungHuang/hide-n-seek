using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The flashlight (B-037, the user's picks 2026-11-09). The light leaves the head of the torch in the hand and follows it, with shadows. It
    /// starts off: a tap of the use button switches it, a hold flashes the strobe (one battery charge, dazzles an oni that sees the lamp). Put
    /// away or busy hands (kicking, pushing, carrying, grabbed, ...) darken it. What an oni sees of it, and whether a strobe dazzles, is read
    /// from the same light the rules in <see cref="FlashlightRules"/> describe: distance, the beam, a wall or door in the way, smoke.
    /// </summary>
    public class TacticalFlashlight : MonoBehaviour
    {
        public int BatteryCharges { get; private set; } = 3;
        public int MaxCharges => 3;
        public bool IsEquipped => playerRig != null && playerRig.Inventory != null && playerRig.Inventory.Slot == PickupType.TacticalFlashlight;

        /// <summary>The lamp is switched on. It starts off, and is off whenever another item is chosen (the user's pick: a torch picked up or swapped to is dark).</summary>
        public bool IsOn { get; private set; }

        /// <summary>The strobe is flashing (about half a second after the hold).</summary>
        public bool IsStrobing => isStrobing;

        /// <summary>Light is coming out: switched on, the battery has a charge and the hand is free to hold it up.</summary>
        public bool IsLit => IsOn && IsEquipped && BatteryCharges > 0 && HandIsFree;

        /// <summary>Lit or flashing: what an oni can see.</summary>
        public bool IsShining => playerRig != null && playerRig.IsInPlay && (IsLit || isStrobing);

        private Light spotLight;
        private PlayerRig playerRig;
        private Camera playerCamera;
        private float strobeEndTime;
        private bool isStrobing;

        // The use button's press in progress (the rules decide what it means).
        private bool down;
        private float downSeconds;
        private bool strobedThisPress;

        /// <summary>Visual intensity of the Unity light (looks only: the rules' numbers are <see cref="FlashlightRules"/>).</summary>
        private const float NormalLook = 1.35f;
        private const float StrobeLook = 6.0f;
        private const float StrobeDuration = 0.45f;
        private const float NormalRange = 16f;
        private const float StrobeRange = 22f;

        /// <summary>Where the lamp sits when no torch is in a hand (no body model): the old place on the camera.</summary>
        private static readonly Vector3 CameraMount = new Vector3(0.22f, -0.15f, 0.35f);

        public void Setup(PlayerRig rig, Camera cam)
        {
            playerRig = rig;
            playerCamera = cam;

            GameObject lightObj = new GameObject("TacticalFlashlightSpot");
            lightObj.transform.SetParent(cam != null ? cam.transform : transform, false);
            lightObj.transform.localPosition = CameraMount;
            lightObj.transform.localRotation = Quaternion.identity;

            spotLight = lightObj.AddComponent<Light>();
            spotLight.type = LightType.Spot;
            spotLight.range = NormalRange;
            spotLight.spotAngle = FlashlightRules.BeamAngle;
            spotLight.color = new Color(1.0f, 0.96f, 0.88f);
            spotLight.intensity = 0f;
            // The torch's own model casts no shadow (its renderer has shadows off), so the lamp is not shaded by the thing it sits in.
            spotLight.shadows = LightShadows.Soft;
            spotLight.enabled = false;
        }

        public void ResetCharges()
        {
            BatteryCharges = MaxCharges;
            IsOn = false;
            isStrobing = false;
            down = false;
        }

        // ---- where the light is ----

        private PlayerBodyView BodyView => playerRig != null ? playerRig.BodyView : null;

        private bool TorchShown => BodyView != null && BodyView.ShowsTorch && BodyView.TorchHead != null;

        /// <summary>
        /// The right hand holds the torch up: the body's hand mode says so, which is every case where something else has the hand or the
        /// torch is put away (kicking, pushing, carrying, a pry, a gel, a climb, a grab, a fall). With no body model the same cases are read
        /// from the rules.
        /// </summary>
        public bool HandIsFree
        {
            get
            {
                if (playerRig == null || !playerRig.IsInPlay)
                {
                    return false;
                }

                // Both readings must agree: the rules (not held, knocked or thrown down, not kicking, no prop gripped) and, with a body model,
                // the hand mode that says the torch is up.
                bool rules = (playerRig.Grab == null || !playerRig.Grab.IsBusy) && !IsStowedForKick && playerRig.Grip.Mode == GripMode.None;
                return rules && (BodyView == null || BodyView.Mode == PlayerBodyView.HandMode.Flashlight);
            }
        }

        /// <summary>The lamp's lens: the torch's head, else (no torch in the hand) the camera.</summary>
        public Vector3 LampPosition => TorchShown ? BodyView.TorchHead.position : (playerCamera != null ? playerCamera.transform.position : transform.position);

        /// <summary>The way the beam points.</summary>
        public Vector3 LampDirection => TorchShown ? BodyView.TorchHead.forward : (playerCamera != null ? playerCamera.transform.forward : transform.forward);

        private float Intensity => isStrobing ? FlashlightRules.StrobeIntensity : FlashlightRules.NormalIntensity;

        private float BeamAngle => isStrobing ? FlashlightRules.StrobeAngle : FlashlightRules.BeamAngle;

        private float Reach => isStrobing ? StrobeRange : NormalRange;

        private static float SmokeDepth(Vector3 from, Vector3 to)
        {
            SmokeAir air = SmokeAir.Current;
            return air != null ? air.OpticalDepth(from, to) : 0f;
        }

        // ---- the button ----

        /// <summary>One frame of the use button while the flashlight is the item in hand.</summary>
        public void TickButton(bool pressed, bool held, float deltaTime)
        {
            if (playerRig == null || !playerRig.IsInPlay || !IsEquipped)
            {
                down = false;
                return;
            }

            // A press begins on the button's edge only: a key still down from before (a grip broken with this item, a slot chosen with F held)
            // is not a new press and never strobes.
            if (pressed)
            {
                down = true;
                downSeconds = 0f;
                strobedThisPress = false;
            }

            if (!down)
            {
                return;
            }

            if (held)
            {
                downSeconds += deltaTime;
            }

            FlashlightAction action = FlashlightRules.Press(held, true, downSeconds, strobedThisPress);
            if (!held)
            {
                down = false;
            }

            if (action == FlashlightAction.Toggle)
            {
                Toggle();
            }
            else if (action == FlashlightAction.Strobe)
            {
                strobedThisPress = true;
                if (HandIsFree)
                {
                    playerRig.StrobeFlashlight();
                }
            }
        }

        /// <summary>Switches the lamp. Nothing happens while the hand is not holding the torch up.</summary>
        public void Toggle()
        {
            if (!IsEquipped || !HandIsFree || BatteryCharges <= 0)
            {
                return;
            }

            IsOn = !IsOn;
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayFlashlightClick();
            }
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

            if (GrayboxGame.Instance != null)
            {
                foreach (OniController oni in GrayboxGame.Instance.Onis)
                {
                    if (oni == null || !oni.isActiveAndEnabled || oni.Body == null || !oni.Body.VulnerableToFlashlightStun)
                    {
                        continue;
                    }

                    if (IsSeenBy(oni, FlashlightRules.DazzleLux, out _))
                    {
                        float roomLight = RoomLightingController.SampleLightAt(GrayboxGame.Instance.Map, oni.PhysicalPosition, Time.time);
                        float bonus = LightVisibilityRules.DarkStrobeBonusMultiplier(roomLight);
                        oni.ApplyStun(oni.Body.FlashlightStunDuration * bonus);
                    }
                }
            }

            return true;
        }

        // ---- what an oni makes of the light ----

        /// <summary>
        /// The oni's eyes take in the lamp: the lens is inside its cone of sight, nothing solid (but the lamp's own holder) is between, and the
        /// light that reaches its eye is at least <paramref name="minLux"/> (distance, the beam, smoke). <paramref name="lux"/> is what reached it.
        /// </summary>
        public bool IsSeenBy(OniController oni, float minLux, out float lux)
        {
            lux = 0f;
            Vector3 eye = oni.EyePosition;
            Vector3 lens = LampPosition;
            Vector3 facing = oni.SightDirection;
            if (!VisionCone.Contains(eye.x, eye.z, facing.x, facing.z, lens.x, lens.z, oni.VisionHalfAngle, oni.Tuning.VisionRange) || SmokeAir.Obscured(eye, lens))
            {
                return false;
            }

            if (OniController.LinecastIgnoringSelf(oni.transform, eye, lens, out RaycastHit hit, GrayboxLayers.SightQueries) && hit.collider.GetComponentInParent<PlayerRig>() != playerRig)
            {
                return false;
            }

            Vector3 toEye = eye - lens;
            lux = FlashlightRules.Illuminance(Intensity, toEye.magnitude, Vector3.Angle(LampDirection, toEye), BeamAngle, SmokeDepth(lens, eye));
            return lux >= minLux;
        }

        /// <summary>
        /// Where the middle of the beam lands: the first surface along it within its reach, a few centimetres off the face (so a line to it
        /// does not end inside the wall). False when it runs out into the open (the abyss, nothing in range).
        /// </summary>
        public bool TryGetSpot(out Vector3 spot)
        {
            Vector3 lens = LampPosition;
            Vector3 dir = LampDirection;
            if (OniController.LinecastIgnoringSelf(playerRig.transform, lens, lens + dir * Reach, out RaycastHit hit, GrayboxLayers.SightQueries))
            {
                spot = hit.point + hit.normal * 0.05f;
                return true;
            }

            spot = default;
            return false;
        }

        /// <summary>
        /// The oni sees the lit spot: it is inside its cone of sight, nothing solid is between its eye and the spot, and the light that lands there
        /// and comes back to the eye (smoke counted on both legs, <paramref name="spot"/> reflecting what it gets) is at least <see cref="FlashlightRules.SpotNoticeLux"/>.
        /// </summary>
        public bool SpotNoticedBy(OniController oni, out Vector3 spot)
        {
            if (!TryGetSpot(out spot))
            {
                return false;
            }

            Vector3 eye = oni.EyePosition;
            Vector3 facing = oni.SightDirection;
            if (!VisionCone.Contains(eye.x, eye.z, facing.x, facing.z, spot.x, spot.z, oni.VisionHalfAngle, oni.Tuning.VisionRange) || SmokeAir.Obscured(eye, spot))
            {
                return false;
            }

            if (OniController.LinecastIgnoringSelf(oni.transform, eye, spot, out _, GrayboxLayers.SightQueries))
            {
                return false;
            }

            Vector3 lens = LampPosition;
            float depth = SmokeDepth(lens, spot) + SmokeDepth(spot, eye);
            float lux = FlashlightRules.Illuminance(Intensity, (spot - lens).magnitude, 0f, BeamAngle, depth);
            return lux >= FlashlightRules.SpotNoticeLux;
        }

        /// <summary>
        /// Kicking a wall down, both fists guard and the torch is put away, so its light is off until the kicking stops (the user's pick,
        /// 2026-11-08: "護胸，燈關掉").
        /// </summary>
        public bool IsStowedForKick => PlayerBodyView.KickGuardOverItem && playerRig != null && playerRig.Kick.IsKicking;

        private void Mount()
        {
            if (spotLight == null)
            {
                return;
            }

            Transform head = BodyView != null ? BodyView.TorchHead : null;
            Transform want = head != null ? head : (playerCamera != null ? playerCamera.transform : transform);
            if (spotLight.transform.parent != want)
            {
                spotLight.transform.SetParent(want, false);
                if (head != null)
                {
                    spotLight.transform.localPosition = Vector3.zero;
                    spotLight.transform.localRotation = Quaternion.identity;
                }
                else
                {
                    spotLight.transform.localPosition = CameraMount;
                    spotLight.transform.localRotation = Quaternion.identity;
                }
            }
        }

        private void Update()
        {
            if (spotLight == null) return;

            if (!IsEquipped)
            {
                IsOn = false;
                isStrobing = false;
                down = false;
            }
            else if (BatteryCharges <= 0)
            {
                IsOn = false;
            }

            if (isStrobing && Time.time >= strobeEndTime)
            {
                isStrobing = false;
            }

            Mount();
            bool shows = IsEquipped && playerRig != null && playerRig.IsInPlay && (IsLit || isStrobing);
            if (!shows)
            {
                spotLight.enabled = false;
                return;
            }

            spotLight.enabled = true;
            spotLight.spotAngle = BeamAngle;
            if (isStrobing)
            {
                spotLight.intensity = StrobeLook;
                spotLight.range = StrobeRange;
            }
            else
            {
                spotLight.range = NormalRange;
                // Subtle atmospheric flickering bulb
                float flicker = (Mathf.PerlinNoise(Time.time * 26f, 0f) - 0.5f) * 0.42f;
                spotLight.intensity = Mathf.Max(0.2f, NormalLook + flicker);
            }
        }
    }
}
