using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Attaches a single restrained, directional focal indirect bounce light per room archetype
    /// (shadowless Deferred, zero extra shadow-map cost, parented to <see cref="Room"/> for B-029 moves).
    /// Leaves outer room perimeter corners in deep Dead Space-style shadow pockets so players
    /// genuinely rely on their flashlight (LGT) to cut through the darkness.
    /// </summary>
    public static class IndirectRefractedLighting
    {
        public static GameObject AttachForRoom(Room room, RoomArchetypeId archetype, float ceilingHeight, int seed)
        {
            if (room == null)
            {
                return null;
            }

            Transform existing = room.transform.Find("IndirectRefractedLights");
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            var root = new GameObject("IndirectRefractedLights");
            root.transform.SetParent(room.transform, false);
            root.transform.localPosition = Vector3.zero;

            float safeCeiling = Mathf.Max(3.2f, ceilingHeight);

            switch (archetype)
            {
                case RoomArchetypeId.SubterraneanChapel:
                    // 1 focal warm crimson-amber altar/carpet bounce; perimeter pews and corners stay in deep shadow
                    AddFocalSpot(root.transform, "Chapel_AltarCarpetBounce",
                        localPos: new Vector3(0f, 1.35f, -1.2f),
                        targetLocalPos: new Vector3(0f, 0.25f, 2.2f),
                        range: 5.4f, angle: 54f, intensity: 0.56f,
                        color: new Color(0.96f, 0.34f, 0.14f),
                        shimmerAmp: 0.10f, shimmerSpeed: 2.2f, seed: seed);
                    break;

                case RoomArchetypeId.SubterraneanLavatory:
                    // 1 tight cool cyan-teal water-puddle refraction bounce localized to center puddles
                    AddBouncePoint(root.transform, "Lavatory_WaterPuddleRefract",
                        localPos: new Vector3(0f, 0.32f, 0.15f),
                        range: 4.1f, intensity: 0.46f,
                        color: new Color(0.28f, 0.84f, 0.78f),
                        shimmerAmp: 0.22f, shimmerSpeed: 3.3f, seed: seed);
                    break;

                case RoomArchetypeId.QuarantineWard:
                    // 1 directional sickly bio-clinical mint bounce focused on the central ward focal zone
                    AddFocalSpot(root.transform, "Ward_ClinicalFocalBounce",
                        localPos: new Vector3(0.4f, Mathf.Min(safeCeiling - 0.55f, 3.25f), -0.6f),
                        targetLocalPos: new Vector3(0f, 0.35f, 0.3f),
                        range: 5.2f, angle: 56f, intensity: 0.50f,
                        color: new Color(0.42f, 0.84f, 0.62f),
                        shimmerAmp: 0.08f, shimmerSpeed: 1.7f, seed: seed);
                    break;

                case RoomArchetypeId.Observatory:
                    // 1 localized 1965 CRT phosphor emerald micro-glow around the central console
                    AddBouncePoint(root.transform, "Observatory_CRTPhosphorGlow",
                        localPos: new Vector3(0f, 1.15f, 0.25f),
                        range: 4.0f, intensity: 0.48f,
                        color: new Color(0.24f, 0.90f, 0.58f),
                        shimmerAmp: 0.14f, shimmerSpeed: 4.6f, seed: seed);
                    break;

                case RoomArchetypeId.BlackoutSubstation:
                    // 1 localized faulty high-voltage crimson spill; rest of room stays pitch dark
                    AddBouncePoint(root.transform, "Blackout_FaultRedPoint",
                        localPos: new Vector3(0f, 1.20f, -3.4f),
                        range: 3.8f, intensity: 0.52f,
                        color: new Color(0.92f, 0.15f, 0.10f),
                        shimmerAmp: 0.18f, shimmerSpeed: 1.9f, seed: seed);
                    break;

                case RoomArchetypeId.FloodedPump:
                    // 1 localized deep marine-cyan water caustic bounce over central sump
                    AddBouncePoint(root.transform, "Pump_WaterCausticBounce",
                        localPos: new Vector3(0f, 0.36f, 0f),
                        range: 4.6f, intensity: 0.48f,
                        color: new Color(0.24f, 0.68f, 0.86f),
                        shimmerAmp: 0.24f, shimmerSpeed: 3.0f, seed: seed);
                    break;

                case RoomArchetypeId.DrillingTunnel:
                    // 1 directional warm mining sodium-amber bounce cutting across central bore
                    AddFocalSpot(root.transform, "Tunnel_SodiumWorkBounce",
                        localPos: new Vector3(-0.8f, Mathf.Min(safeCeiling - 0.50f, 3.30f), -1.4f),
                        targetLocalPos: new Vector3(0.4f, 0.40f, 1.2f),
                        range: 5.8f, angle: 54f, intensity: 0.50f,
                        color: new Color(0.96f, 0.56f, 0.18f),
                        shimmerAmp: 0.06f, shimmerSpeed: 1.4f, seed: seed);
                    break;

                case RoomArchetypeId.VentilationAtrium:
                    // 1 tight cold skylight ice-blue shaft beam focused on the center; outer alcoves stay dark
                    AddFocalSpot(root.transform, "Atrium_ShaftFocalBeam",
                        localPos: new Vector3(0f, Mathf.Min(safeCeiling - 1.2f, 9.5f), 0f),
                        targetLocalPos: new Vector3(0f, 0.2f, 0f),
                        range: Mathf.Min(safeCeiling + 1.0f, 11.5f), angle: 50f, intensity: 0.58f,
                        color: new Color(0.46f, 0.72f, 0.94f),
                        shimmerAmp: 0.06f, shimmerSpeed: 1.1f, seed: seed);
                    break;

                case RoomArchetypeId.CagedInspection:
                    // 1 directional warm caution-amber inspection spotlight bounce
                    AddFocalSpot(root.transform, "Inspection_AmberFocalBounce",
                        localPos: new Vector3(0.9f, Mathf.Min(safeCeiling - 0.55f, 3.65f), -0.9f),
                        targetLocalPos: new Vector3(-0.3f, 0.45f, 0.4f),
                        range: 5.5f, angle: 52f, intensity: 0.48f,
                        color: new Color(0.92f, 0.68f, 0.24f),
                        shimmerAmp: 0.05f, shimmerSpeed: 1.2f, seed: seed);
                    break;

                default:
                    // 1 directional off-center cool tungsten-steel focal bounce; outer hex corners remain deep shadow pockets
                    float angle = (((seed % 6) + 6) % 6) * 60f * Mathf.Deg2Rad;
                    Vector3 focalTarget = new Vector3(Mathf.Cos(angle) * 1.15f, 0.40f, Mathf.Sin(angle) * 1.15f);
                    Vector3 lampOrigin = new Vector3(-focalTarget.x * 0.95f, Mathf.Min(safeCeiling - 0.60f, 3.85f), -focalTarget.z * 0.95f);
                    AddFocalSpot(root.transform, "Industrial_DirectionalFocalBounce",
                        localPos: lampOrigin,
                        targetLocalPos: focalTarget,
                        range: 5.6f, angle: 52f, intensity: 0.44f,
                        color: new Color(0.56f, 0.70f, 0.84f),
                        shimmerAmp: 0.04f, shimmerSpeed: 1.0f, seed: seed);
                    break;
            }

            return root;
        }

        private static void AddBouncePoint(
            Transform parent,
            string name,
            Vector3 localPos,
            float range,
            float intensity,
            Color color,
            float shimmerAmp,
            float shimmerSpeed,
            int seed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.intensity = intensity;
            l.color = color;
            l.shadows = LightShadows.None;

            if (shimmerAmp > 0.001f)
            {
                RefractedLightShimmer shimmer = go.AddComponent<RefractedLightShimmer>();
                shimmer.BaseIntensity = intensity;
                shimmer.AmplitudeRatio = shimmerAmp;
                shimmer.Speed = shimmerSpeed;
                shimmer.Phase = (seed & 255) * 0.13f;
            }
        }

        private static void AddFocalSpot(
            Transform parent,
            string name,
            Vector3 localPos,
            Vector3 targetLocalPos,
            float range,
            float angle,
            float intensity,
            Color color,
            float shimmerAmp,
            float shimmerSpeed,
            int seed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Vector3 dir = targetLocalPos - localPos;
            if (dir.sqrMagnitude > 0.001f)
            {
                go.transform.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }

            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = range;
            l.spotAngle = angle;
            l.intensity = intensity;
            l.color = color;
            l.shadows = LightShadows.None;

            if (shimmerAmp > 0.001f)
            {
                RefractedLightShimmer shimmer = go.AddComponent<RefractedLightShimmer>();
                shimmer.BaseIntensity = intensity;
                shimmer.AmplitudeRatio = shimmerAmp;
                shimmer.Speed = shimmerSpeed;
                shimmer.Phase = (seed & 255) * 0.13f;
            }
        }
    }

    /// <summary>
    /// Gentle organic shimmer simulating light refracted through moving water puddles or flickering indirect bounce.
    /// </summary>
    public sealed class RefractedLightShimmer : MonoBehaviour
    {
        public float BaseIntensity = 0.8f;
        public float AmplitudeRatio = 0.18f;
        public float Speed = 2.8f;
        public float Phase;

        private Light targetLight;

        private void Awake()
        {
            targetLight = GetComponent<Light>();
        }

        private void Update()
        {
            if (targetLight == null)
            {
                return;
            }

            float t = Time.time * Speed + Phase;
            float wave = 0.65f * Mathf.Sin(t) + 0.35f * Mathf.Sin(t * 1.73f + 0.9f);
            targetLight.intensity = Mathf.Max(0.05f, BaseIntensity * (1f + wave * AmplitudeRatio));
        }
    }
}
