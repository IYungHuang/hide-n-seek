using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Lightweight per-room atmospheric particle layer (floating dust motes + chapel incense smoke)
    /// giving static underground rooms subtle breathing life at minimal GPU cost.
    /// </summary>
    public sealed class RoomAtmosphereParticles : MonoBehaviour
    {
        private static Material dustMaterial;

        public static GameObject SpawnForRoom(Room room, RoomArchetypeId archetype, float hexRadius = 7.5f, float ceilingHeight = 5.4f)
        {
            return SpawnForRoom(room, archetype, hexRadius, ceilingHeight, FloorDescentProfile.ForFloor(1));
        }

        public static GameObject SpawnForRoom(
            Room room,
            RoomArchetypeId archetype,
            float hexRadius,
            float ceilingHeight,
            FloorDescentProfile profile)
        {
            if (room == null)
            {
                return null;
            }

            Transform existing = room.transform.Find("AtmosphereParticles");
            if (existing != null)
            {
                DestroyImmediate(existing.gameObject);
            }

            var root = new GameObject("AtmosphereParticles");
            root.transform.SetParent(room.transform, false);
            root.transform.localPosition = Vector3.zero;

            BuildDustMotes(root.transform, archetype, hexRadius, ceilingHeight);

            if (archetype == RoomArchetypeId.SubterraneanChapel)
            {
                BuildChapelIncense(root.transform);

                if (profile.ChapelHasColdMist || profile.ChapelStage >= ChapelMutationStage.Stage2_5_MistyAnomalous)
                {
                    BuildChapelColdMist(root.transform, hexRadius, profile.ChapelStage);
                }
            }

            if (archetype == RoomArchetypeId.FloodedPump
                || archetype == RoomArchetypeId.SubterraneanLavatory
                || archetype == RoomArchetypeId.DrillingTunnel
                || archetype == RoomArchetypeId.SubterraneanChapel)
            {
                BuildPipeDrips(root.transform, archetype, ceilingHeight);
            }

            bool steamArchetype = archetype == RoomArchetypeId.FloodedPump
                || archetype == RoomArchetypeId.DrillingTunnel
                || archetype == RoomArchetypeId.BlackoutSubstation;
            if (steamArchetype || (profile.Floor >= 6 && archetype != RoomArchetypeId.VentilationAtrium))
            {
                BuildPipeSteam(root.transform, ceilingHeight, Mathf.Max(0.25f, profile.SteamBurstIntensity));
            }

            return root;
        }

        private static void BuildDustMotes(Transform parent, RoomArchetypeId archetype, float hexRadius, float ceilingHeight)
        {
            var go = new GameObject("DustMotes");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, ceilingHeight * 0.45f, 0f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.078f);
            main.maxParticles = 28;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            Color tint = archetype == RoomArchetypeId.SubterraneanChapel
                ? new Color(1.0f, 0.80f, 0.54f, 0.36f)
                : archetype == RoomArchetypeId.QuarantineWard
                    ? new Color(0.76f, 0.96f, 0.86f, 0.32f)
                    : new Color(0.86f, 0.90f, 0.94f, 0.30f);
            main.startColor = tint;

            var emission = ps.emission;
            emission.rateOverTime = 3.2f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            float span = Mathf.Max(2.5f, hexRadius * 1.1f);
            shape.scale = new Vector3(span, Mathf.Max(1.8f, ceilingHeight * 0.65f), span);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.05f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GetDustMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        private static void BuildPipeSteam(Transform parent, float ceilingHeight, float steamIntensity)
        {
            var go = new GameObject("PipeSteamBursts");
            go.transform.SetParent(parent, false);
            float ventY = Mathf.Clamp(ceilingHeight - 1.35f, 2.2f, 3.8f);
            go.transform.localPosition = new Vector3(2.35f, ventY, -1.75f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = false; // Zero startup cost
            main.duration = Mathf.Lerp(5.6f, 3.4f, Mathf.Clamp01(steamIntensity));
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.56f);
            main.maxParticles = 10;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            float alpha = Mathf.Lerp(0.11f, 0.20f, Mathf.Clamp01(steamIntensity));
            main.startColor = new Color(0.76f, 0.84f, 0.88f, alpha);

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            short burstCount = (short)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(3f, 5f, Mathf.Clamp01(steamIntensity))), 2, 5);
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.6f, burstCount, burstCount, 1, 0.12f)
            });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 16f;
            shape.radius = 0.06f;
            shape.rotation = new Vector3(28f, -135f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.45f, 1f, 2.2f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.65f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GetDustMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        private static void BuildChapelColdMist(Transform parent, float hexRadius, ChapelMutationStage stage)
        {
            var go = new GameObject("ChapelColdMist");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.42f, 0f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = false; // Zero startup cost
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.0f, 9.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.10f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.25f, 2.20f);
            main.maxParticles = 12;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startColor = stage >= ChapelMutationStage.Stage3_CollapsedAbyss
                ? new Color(0.66f, 0.50f, 0.54f, 0.13f)
                : new Color(0.62f, 0.78f, 0.86f, 0.11f);

            var emission = ps.emission;
            emission.rateOverTime = 1.6f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            float span = Mathf.Max(3.0f, hexRadius * 0.90f);
            shape.scale = new Vector3(span, 0.42f, span);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.01f, 0.02f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.72f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GetDustMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        private static void BuildPipeDrips(Transform parent, RoomArchetypeId archetype, float ceilingHeight)
        {
            var go = new GameObject("PipeWaterDrips");
            go.transform.SetParent(parent, false);
            float dripY = Mathf.Clamp(ceilingHeight - 0.85f, 2.6f, 4.6f);
            Vector3 offset = archetype == RoomArchetypeId.SubterraneanChapel
                ? new Vector3(-2.1f, dripY, 1.4f)
                : new Vector3(-1.35f, dripY, -1.25f);
            go.transform.localPosition = offset;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = false; // Zero startup cost
            main.startLifetime = Mathf.Sqrt(2f * dripY / 9.81f);
            main.startSpeed = 0.05f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.024f, 0.038f);
            main.gravityModifier = 1.0f;
            main.maxParticles = 6;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startColor = new Color(0.74f, 0.86f, 0.92f, 0.52f);

            var emission = ps.emission;
            emission.rateOverTime = archetype == RoomArchetypeId.FloodedPump ? 1.4f : 0.75f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.4f, 0.05f, 1.4f);

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GetDustMaterial();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.045f;
            r.lengthScale = 1.6f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        private static void BuildChapelIncense(Transform parent)
        {
            var go = new GameObject("ChapelIncenseSmoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0.15f, 2.55f, 0.10f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.maxParticles = 16;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startColor = new Color(0.88f, 0.76f, 0.64f, 0.14f);

            var emission = ps.emission;
            emission.rateOverTime = 3.0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.08f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 1.8f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GetDustMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        private static Material GetDustMaterial()
        {
            if (dustMaterial != null)
            {
                return dustMaterial;
            }

            // Soft radial glow dot generated procedurally (zero external texture dependency)
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            var px = new Color32[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x + 0.5f) / sz * 2f - 1f;
                    float dy = (y + 0.5f) / sz * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    px[y * sz + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);

            Shader shader = Shader.Find("Sprites/Default");
            dustMaterial = new Material(shader) { name = "Mat_AtmosphereDust" };
            dustMaterial.mainTexture = tex;
            return dustMaterial;
        }
    }

    /// <summary>
    /// Ultra-lightweight micro-pendulum sway (±0.7°..1.1°) for suspended overhead fixtures and spotlights,
    /// giving static underground rooms subtle breathing motion at near-zero CPU cost.
    /// </summary>
    public sealed class HangingLampSway : MonoBehaviour
    {
        public float AmplitudeDeg = 0.85f;
        public float FrequencyHz = 0.38f;
        public float PhaseOffset;

        private Quaternion baseLocalRotation;
        private bool initialized;

        public void Configure(float amplitudeDeg, float frequencyHz, float phaseOffset)
        {
            AmplitudeDeg = amplitudeDeg;
            FrequencyHz = frequencyHz;
            PhaseOffset = phaseOffset;
            baseLocalRotation = transform.localRotation;
            initialized = true;
        }

        private void OnEnable()
        {
            if (!initialized)
            {
                baseLocalRotation = transform.localRotation;
                initialized = true;
            }
        }

        private void Update()
        {
            float t = Time.time * FrequencyHz * 6.2831853f + PhaseOffset;
            float rx = Mathf.Sin(t) * AmplitudeDeg;
            float rz = Mathf.Cos(t * 0.73f) * (AmplitudeDeg * 0.65f);
            transform.localRotation = baseLocalRotation * Quaternion.Euler(rx, 0f, rz);
        }
    }

    /// <summary>
    /// Dead Space ballast stutter for room lamps: mostly steady illumination punctuated by occasional
    /// eerie 0.08–0.18s dips and brief buzz recovery (never painful strobing; respects <see cref="PlayerCameraBob.ReduceMotion"/>).
    /// Runs in <see cref="LateUpdate"/> so it layers cleanly over <see cref="RoomLightingController"/>.
    /// </summary>
    public sealed class RoomLampFaultFlicker : MonoBehaviour
    {
        private Light targetLight;
        private float faultChance = 0.25f;
        private uint rngState = 0x6D2B79F5u;
        private float nextEventTime;
        private float dipStartTime = -10f;
        private float dipDuration = 0.12f;
        private float dipFloor = 0.34f;
        private float recoveryEndTime = -10f;
        private bool configured;

        public float CurrentMultiplier { get; private set; } = 1f;

        public void Configure(Light light, float chance, int seed)
        {
            targetLight = light;
            faultChance = Mathf.Clamp01(chance);
            rngState = unchecked((uint)(seed == 0 ? 0x517CC1B7 : seed));
            configured = true;
            ScheduleNext(Time.time + NextRange(1.2f, 5.5f));
        }

        private void Awake()
        {
            if (targetLight == null)
            {
                targetLight = GetComponent<Light>();
            }
        }

        private void LateUpdate()
        {
            if (!configured || targetLight == null || !targetLight.enabled || targetLight.intensity <= 0.001f)
            {
                CurrentMultiplier = 1f;
                return;
            }

            float now = Time.time;
            if (now >= nextEventTime)
            {
                dipStartTime = now;
                dipDuration = NextRange(0.08f, 0.18f);
                dipFloor = NextRange(0.26f, 0.46f);
                recoveryEndTime = dipStartTime + dipDuration + NextRange(0.06f, 0.12f);

                float baseInterval = Mathf.Lerp(11.5f, 4.8f, faultChance);
                ScheduleNext(recoveryEndTime + NextRange(baseInterval * 0.65f, baseInterval * 1.35f));
            }

            float mult = 1f;
            if (now >= dipStartTime && now < dipStartTime + dipDuration)
            {
                mult = PlayerCameraBob.ReduceMotion ? 0.85f : dipFloor;
            }
            else if (now >= dipStartTime + dipDuration && now < recoveryEndTime)
            {
                if (PlayerCameraBob.ReduceMotion)
                {
                    mult = 0.92f;
                }
                else
                {
                    float u = (now - (dipStartTime + dipDuration)) / Mathf.Max(0.01f, recoveryEndTime - (dipStartTime + dipDuration));
                    // Subtle single buzz-backstep on recovery rather than high-frequency strobe
                    mult = u < 0.45f ? Mathf.Lerp(0.88f, 0.58f, u / 0.45f) : Mathf.Lerp(0.58f, 1.0f, (u - 0.45f) / 0.55f);
                }
            }

            CurrentMultiplier = mult;
            if (mult < 0.999f)
            {
                targetLight.intensity *= mult;
            }
        }

        private void ScheduleNext(float time)
        {
            nextEventTime = time;
        }

        private float NextRange(float min, float max)
        {
            rngState ^= rngState << 13;
            rngState ^= rngState >> 17;
            rngState ^= rngState << 5;
            float u = (rngState & 0xFFFFu) / 65535f;
            return min + (max - min) * u;
        }
    }
}
