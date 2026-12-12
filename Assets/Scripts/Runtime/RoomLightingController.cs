using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Per-room Plan C lighting controller attached to a <see cref="Room"/>.
    /// Drives the room's fill point light, angled shadow-casting spotlight, emergency blackout LED,
    /// and exposes light/haze queries for <see cref="OniController"/> and <see cref="TacticalFlashlight"/>.
    /// </summary>
    public sealed class RoomLightingController : MonoBehaviour
    {
        public RoomLightingState State { get; private set; } = new RoomLightingState(RoomLightMode.Normal);
        public Light MainPointLight { get; private set; }
        public Light ShadowSpotLight { get; private set; }
        public Light EmergencyLed { get; private set; }
        public float CurrentLightLevel { get; private set; } = RoomLightingState.DefaultNormalAmbient;

        private float baseMainIntensity = 0.65f;
        private float baseSpotIntensity = 1.6f;

        public void Configure(
            RoomLightMode mode,
            ulong flickerSeed,
            Light mainLight,
            Light spotLight = null,
            Light emergencyLed = null)
        {
            State = new RoomLightingState(mode, flickerSeed);
            MainPointLight = mainLight;
            ShadowSpotLight = spotLight;
            EmergencyLed = emergencyLed;

            if (mainLight != null)
            {
                baseMainIntensity = mainLight.intensity > 0f ? mainLight.intensity : 0.65f;
            }
            if (spotLight != null)
            {
                baseSpotIntensity = spotLight.intensity > 0f ? spotLight.intensity : 1.6f;
            }

            ApplyVisuals(Time.time);
        }

        private void Update()
        {
            ApplyVisuals(Time.time);
        }

        public void ApplyVisuals(float nowSeconds)
        {
            if (State == null)
            {
                CurrentLightLevel = RoomLightingState.DefaultNormalAmbient;
                return;
            }

            CurrentLightLevel = State.CurrentLightLevel(nowSeconds);
            float ratio = Mathf.Clamp01(CurrentLightLevel / RoomLightingState.DefaultNormalAmbient);

            if (MainPointLight != null)
            {
                MainPointLight.intensity = baseMainIntensity * ratio;
                MainPointLight.enabled = MainPointLight.intensity > 0.01f;
            }

            if (ShadowSpotLight != null)
            {
                ShadowSpotLight.intensity = baseSpotIntensity * ratio;
                ShadowSpotLight.enabled = ShadowSpotLight.intensity > 0.02f;
            }

            if (EmergencyLed != null)
            {
                bool isDark = CurrentLightLevel <= 0.15f;
                EmergencyLed.enabled = isDark;
                EmergencyLed.intensity = isDark ? 0.35f : 0f;
            }
        }

        public static float SampleLightAt(RoomMap map, Vector3 worldPos, float nowSeconds)
        {
            if (map == null)
            {
                return RoomLightingState.DefaultNormalAmbient;
            }

            Room room = map.Nearest(worldPos);
            if (room == null || !room.TryGetComponent(out RoomLightingController ctrl) || ctrl.State == null)
            {
                return RoomLightingState.DefaultNormalAmbient;
            }

            return ctrl.State.CurrentLightLevel(nowSeconds);
        }

        public static float SampleHazeBetween(RoomMap map, Vector3 a, Vector3 b)
        {
            if (map == null)
            {
                return 0f;
            }

            float densityA = DensityAt(map.Nearest(a));
            float densityB = DensityAt(map.Nearest(b));
            float avg = (densityA + densityB) * 0.5f;
            if (avg <= 0f)
            {
                return 0f;
            }

            return avg * Vector3.Distance(a, b);
        }

        private static float DensityAt(Room room)
        {
            if (room == null || !room.TryGetComponent(out RoomLightingController ctrl) || ctrl.State == null)
            {
                return 0f;
            }

            return ctrl.State.HazeDensity;
        }
    }
}
