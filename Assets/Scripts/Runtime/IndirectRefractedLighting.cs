using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Attaches shadowless Deferred indirect bounce lights, water-refracted shimmer lights,
    /// and architectural wall-grazing cove lights per room archetype.
    /// Zero extra shadow-map cost (respects ShadowLightPool <= 2) and parented to <see cref="Room"/> for B-029 moves.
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

            switch (archetype)
            {
                case RoomArchetypeId.SubterraneanChapel:
                    // Warm crimson carpet bounce illuminating pew flanks and column bases from below
                    AddBouncePoint(root.transform, "Chapel_CarpetBounce", new Vector3(0f, 0.45f, 0.3f),
                        range: 7.5f, intensity: 0.72f, color: new Color(0.92f, 0.24f, 0.14f), shimmerAmp: 0.08f, shimmerSpeed: 2.1f, seed: seed);
                    // Soft warm amber cove graze high along the nave walls to reveal vertical depth
                    AddGrazeSpot(root.transform, "Chapel_NaveGraze", new Vector3(0f, 1.4f, -3.2f),
                        new Vector3(0f, 4.8f, 3.2f), range: 11f, angle: 78f, intensity: 1.15f, color: new Color(1.0f, 0.56f, 0.24f));
                    break;

                case RoomArchetypeId.SubterraneanLavatory:
                    // Cool cyan-green water refraction bounce reflecting off wet puddles onto tiled walls & stall bottoms
                    AddBouncePoint(root.transform, "Lavatory_WaterRefract_A", new Vector3(-0.3f, 0.38f, 0.2f),
                        range: 7.8f, intensity: 0.95f, color: new Color(0.32f, 0.86f, 0.78f), shimmerAmp: 0.22f, shimmerSpeed: 3.4f, seed: seed);
                    AddBouncePoint(root.transform, "Lavatory_WaterRefract_B", new Vector3(1.4f, 1.35f, -0.6f),
                        range: 5.5f, intensity: 0.55f, color: new Color(0.54f, 0.92f, 0.84f), shimmerAmp: 0.14f, shimmerSpeed: 2.3f, seed: seed + 17);
                    // Hidden fluorescent cove graze along the tile upper frieze
                    AddGrazeSpot(root.transform, "Lavatory_TileCoveGraze", new Vector3(0f, 3.05f, -3.4f),
                        new Vector3(0f, 1.8f, 3.2f), range: 10.5f, angle: 88f, intensity: 1.35f, color: new Color(0.52f, 0.92f, 0.82f));
                    break;

                case RoomArchetypeId.QuarantineWard:
                    // Pale sickly green floor bounce lifting bed undercarriages & curtain hems out of pitch black
                    AddBouncePoint(root.transform, "Ward_FloorBounce", new Vector3(0f, 0.42f, 0f),
                        range: 7.2f, intensity: 0.65f, color: new Color(0.45f, 0.86f, 0.66f), shimmerAmp: 0.10f, shimmerSpeed: 1.8f, seed: seed);
                    break;

                case RoomArchetypeId.VentilationAtrium:
                    // Cool steel-blue indirect rim bounce along the perimeter walls so the 12.5m atrium silhouette reads clearly
                    AddBouncePoint(root.transform, "Atrium_PerimeterBounce", new Vector3(0f, 2.2f, 0f),
                        range: 9.5f, intensity: 0.75f, color: new Color(0.42f, 0.68f, 0.92f), shimmerAmp: 0.06f, shimmerSpeed: 1.2f, seed: seed);
                    break;

                case RoomArchetypeId.FloodedPump:
                    // Moving water caustic refraction on pump room walls
                    AddBouncePoint(root.transform, "Pump_WaterCausticBounce", new Vector3(0f, 0.40f, 0f),
                        range: 8.0f, intensity: 0.85f, color: new Color(0.28f, 0.72f, 0.88f), shimmerAmp: 0.25f, shimmerSpeed: 3.1f, seed: seed);
                    break;

                case RoomArchetypeId.BlackoutSubstation:
                    // Very faint crimson emergency floor spill near the breaker wall (preserves blackout dread)
                    AddBouncePoint(root.transform, "Blackout_RedSpill", new Vector3(0f, 1.1f, -4.6f),
                        range: 4.5f, intensity: 0.45f, color: new Color(0.90f, 0.14f, 0.10f), shimmerAmp: 0.12f, shimmerSpeed: 1.4f, seed: seed);
                    break;

                default:
                    // Industrial rooms: subtle cold-slate wall-grazing indirect bounce so normal maps and doorways stay readable
                    float angle = (seed % 6) * 60f * Mathf.Deg2Rad;
                    Vector3 offset = new Vector3(Mathf.Cos(angle) * 2.8f, 0.65f, Mathf.Sin(angle) * 2.8f);
                    AddBouncePoint(root.transform, "Industrial_IndirectBounce", offset,
                        range: 7.2f, intensity: 0.55f, color: new Color(0.48f, 0.62f, 0.74f), shimmerAmp: 0.04f, shimmerSpeed: 1.0f, seed: seed);
                    AddGrazeSpot(root.transform, "Industrial_CoveGraze",
                        new Vector3(-offset.x * 0.9f, Mathf.Min(ceilingHeight - 0.6f, 4.2f), -offset.z * 0.9f),
                        new Vector3(offset.x, 1.4f, offset.z),
                        range: 11f, angle: 82f, intensity: 0.95f, color: new Color(0.72f, 0.80f, 0.88f));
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

        private static void AddGrazeSpot(
            Transform parent,
            string name,
            Vector3 localPos,
            Vector3 targetLocalPos,
            float range,
            float angle,
            float intensity,
            Color color)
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
