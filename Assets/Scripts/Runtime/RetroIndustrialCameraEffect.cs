using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>How much of the CRT treatment a screen gets. The map channel is the clean one (B-024).</summary>
    public enum CrtProfile
    {
        Full,
        Degraded
    }

    /// <summary>
    /// Renders an authentic vintage color surveillance CRT monitor effect (B-018).
    /// Features spherical thick convex glass distortion, rounded bezel mask,
    /// Trinitron RGB phosphor triads, dynamic beam blooming scanlines,
    /// horizontal composite chroma smearing, glass specular glare, and
    /// intermittent analog static noise glitches & EMI tracking bursts.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class RetroIndustrialCameraEffect : MonoBehaviour
    {
        [Header("Convex Glass Optics")]
        [Tooltip("Spherical lens curvature of the thick front glass tube.")]
        [Range(0.0f, 0.25f)] public float Curvature = 0.055f;

        [Tooltip("Superellipse power controlling the rounded corners of the tube.")]
        [Range(10.0f, 60.0f)] public float CornerRoundness = 26.0f;

        [Tooltip("Anti-aliasing feathering around the outer bezel border.")]
        [Range(0.001f, 0.05f)] public float BezelSmoothness = 0.012f;

        [Tooltip("Subtle overhead specular reflection glare on the convex glass.")]
        [Range(0.0f, 0.25f)] public float GlassReflection = 0.014f;

        [Tooltip("Glass thickness darkening rim and edge fresnel highlight.")]
        [Range(0.0f, 0.06f)] public float GlassThickness = 0.016f;

        [Tooltip("Drift speed multiplier of the overhead specular glare.")]
        [Range(0.0f, 2.0f)] public float GlareDrift = 1.0f;

        [Tooltip("Secondary lower-left glass reflection intensity.")]
        [Range(0.0f, 1.0f)] public float SecondGlare = 0.18f;

        [Tooltip("Surface dust and fingerprint grime visibility near perimeter and glare.")]
        [Range(0.0f, 0.12f)] public float Grime = 0.020f;

        [Header("Phosphor & Electron Beam")]
        public float ScanlineCount = 420f;

        [Tooltip("Darkness of the black beam gap between scanlines in dark areas.")]
        [Range(0.0f, 0.85f)] public float ScanlineDarkness = 0.22f;

        [Tooltip("How much the electron beam expands and blooms into scanline gaps on bright highlights.")]
        [Range(0.0f, 1.0f)] public float BeamBloom = 0.65f;

        [Tooltip("Trinitron RGB vertical phosphor stripe triad visibility.")]
        [Range(0.0f, 1.0f)] public float PhosphorMask = 0.14f;

        [Tooltip("Horizontal composite video chroma smear and bleed.")]
        [Range(0.0f, 0.008f)] public float ChromaSmear = 0.0011f;

        [Header("CCTV Signal & Atmosphere")]
        [Tooltip("Occasional tracking roll line drifting vertically up the monitor.")]
        [Range(0.0f, 0.15f)] public float TapeRollNoise = 0.004f;

        [Tooltip("Faint 60Hz AC power hum electron beam flicker.")]
        [Range(0.0f, 0.05f)] public float Flicker60Hz = 0.014f;

        [Tooltip("Slow AC power line voltage drift / breathing.")]
        [Range(0.0f, 0.03f)] public float PowerBreath = 0.010f;

        [Tooltip("Alternating 30Hz interlace field line dimming (off by default to prevent eye strain).")]
        [Range(0.0f, 0.18f)] public float Interlace = 0.0f;

        [Tooltip("Periphery darkening from the physical tube shape.")]
        [Range(0.0f, 1.0f)] public float Vignette = 0.34f;

        [Tooltip("High-frequency analog sensor grain.")]
        [Range(0.0f, 0.1f)] public float FilmGrain = 0.022f;

        [Header("Intermittent Static Glitch")]
        [Tooltip("Frequency multiplier for occasional static burst glitches.")]
        [Range(0.0f, 2.0f)] public float GlitchFrequency = 0.6f;

        [Tooltip("Strength of periodic analog snow & horizontal tear bursts.")]
        [Range(0.0f, 1.0f)] public float GlitchIntensity = 0.45f;

        [Header("Surveillance Color Grading")]
        [Range(0.8f, 1.8f)] public float Contrast = 1.18f;
        [Range(0.4f, 1.4f)] public float Saturation = 0.58f;
        [Range(1.0f, 2.5f)] public float EmissiveBoost = 1.05f;
        public Color ColdTint = new Color(0.94f, 0.97f, 0.92f, 1.0f);

        [Header("HDR Bloom & Contact AO")]
        [Range(0f, 1.5f)] public float BloomIntensity = 0.40f;
        [Range(0.2f, 2.0f)] public float BloomThreshold = 0.98f;
        [Range(0f, 1.5f)] public float ContactAoStrength = 0.68f;

        [Header("Dynamic Feedback")]
        [Range(0f, 1f)] public float DamageFlash = 0f;
        public Color DamageColor = new Color(0.85f, 0.05f, 0.05f, 1.0f);

        public Shader Shader;

        /// <summary>
        /// A depth-only camera (the player's hands) painted into the frame just before the effect, so hands get the same CRT
        /// look as the world. It never renders on its own; null = nothing extra.
        /// </summary>
        public Camera Overlay;

        /// <summary>A second depth-only camera painted after <see cref="Overlay"/>: the player's own hands and held item with their own FOV.</summary>
        public Camera HandsOverlay;

        [Tooltip("How much of the CRT treatment this screen gets; the map channel is the clean one.")]
        public CrtProfile Profile = CrtProfile.Full;

        [Tooltip("Off for a second camera sharing another camera's tube (the spectate view), so it is not ticked twice.")]
        public bool TicksScreen = true;

        private CrtScreen screen;

        /// <summary>The tube this camera shows. Created on first use so a hand-placed camera still works.</summary>
        public CrtScreen Screen
        {
            get => screen ?? (screen = new CrtScreen());
            set => screen = value;
        }

        private Material material;
        private PlayerRig rig;
        private int lastHealth = -1;
        private float dynamicDamagePulse = 0f;

        private float glitchTimer = 0f;
        private float nextGlitchInterval = 5.0f;
        private bool isGlitching = false;
        private float glitchDuration = 0.16f;
        private float glitchProgress = 0f;
        private float currentGlitchY = 0.5f;
        private float currentGlitchHeight = 0.08f;
        private float currentGlitchShift = 0.025f;
        private float activeGlitchStrength = 0f;

        public void Setup(PlayerRig playerRig)
        {
            rig = playerRig;
            if (rig != null && rig.Health != null)
            {
                lastHealth = rig.Health.CurrentHealth;
            }
            nextGlitchInterval = GetNextGlitchInterval();
        }

        /// <summary>
        /// Turns this screen into the clean map channel: no scanlines, no phosphor mask, no grain, almost no curve, so a
        /// top-down map stays readable. Runs once, at creation.
        /// </summary>
        public void ApplyProfile()
        {
            if (Profile != CrtProfile.Degraded)
            {
                return;
            }

            Curvature = 0.02f;
            ScanlineDarkness = 0f;
            BeamBloom = 0f;
            PhosphorMask = 0f;
            ChromaSmear = 0f;
            TapeRollNoise = 0f;
            FilmGrain = 0f;
            Vignette = 0.2f;
            GlassReflection = 0.03f;
            GlassThickness = 0.005f;
            GlareDrift = 0f;
            SecondGlare = 0f;
            Grime = 0f;
            PowerBreath = 0f;
            Interlace = 0f;
            Flicker60Hz = 0.006f;
            GlitchFrequency = 0f;
            GlitchIntensity = 0f;
        }

        private void OnEnable()
        {
            ApplyChapterVisualPreset();
            EnsureMaterial();
            nextGlitchInterval = GetNextGlitchInterval();
        }

        /// <summary>Applies the active chapter's color grading, grain, halation, and CRT balance.</summary>
        public void ApplyChapterVisualPreset()
        {
            if (Profile == CrtProfile.Degraded)
            {
                return;
            }

            ChapterVisualProfile p = ChapterVisualPreset.Current;
            Saturation = p.Saturation;
            Contrast = p.Contrast;
            ColdTint = p.ColorTint;
            Vignette = p.Vignette;
            FilmGrain = p.FilmGrain;
            PhosphorMask = p.PhosphorMask;
            ScanlineDarkness = p.ScanlineDarkness;
            GlassReflection = p.GlassReflection;
            BloomThreshold = p.BloomThreshold;
            BloomIntensity = p.BloomIntensity;
            EmissiveBoost = p.EmissiveBoost;
        }

        private void OnDisable()
        {
            if (material != null)
            {
                DestroyImmediate(material);
                material = null;
            }
        }

        private void EnsureMaterial()
        {
            if (material == null)
            {
                Material resMat = Resources.Load<Material>("RetroIndustrialMaterial");
                if (resMat != null)
                {
                    material = new Material(resMat) { hideFlags = HideFlags.DontSave };
                    Shader = material.shader;
                }
                else
                {
                    if (Shader == null)
                    {
                        Shader = Shader.Find("HideNSeek/RetroIndustrialPostProcess");
                    }
                    if (Shader == null)
                    {
                        Shader = Shader.Find("Hidden/RetroIndustrialPostProcess");
                    }
                    if (Shader != null && Shader.isSupported)
                    {
                        material = new Material(Shader) { hideFlags = HideFlags.DontSave };
                    }
                }
            }
        }

        public void TriggerGlitchBurst(float strength = 0.8f, float duration = 0.18f)
        {
            isGlitching = true;
            glitchProgress = 0f;
            glitchDuration = duration;
            currentGlitchY = Random.Range(0.15f, 0.85f);
            currentGlitchHeight = Random.Range(0.04f, 0.12f);
            currentGlitchShift = Random.Range(-0.035f, 0.035f);
            activeGlitchStrength = strength;
        }

        private float GetNextGlitchInterval()
        {
            float baseInterval = Random.Range(4.0f, 7.5f);

            // Frequent EMI interference when escape purge alarm is active
            if (ExitGate.Instance != null && ExitGate.Instance.State.IsAlarmActive)
            {
                baseInterval = Random.Range(1.0f, 2.2f);
            }
            // EMI interference when an Oni is stalking nearby
            else if (rig != null && GrayboxGame.Instance != null && GrayboxGame.Instance.Onis != null)
            {
                foreach (var oni in GrayboxGame.Instance.Onis)
                {
                    if (oni != null && oni.enabled)
                    {
                        float dist = Vector3.Distance(rig.transform.position, oni.transform.position);
                        if (dist < 8.0f)
                        {
                            baseInterval = Mathf.Lerp(1.5f, 3.8f, dist / 8.0f);
                            break;
                        }
                    }
                }
            }

            return baseInterval / Mathf.Max(0.1f, GlitchFrequency);
        }

        /// <summary>True while the owning player is in the critical zone (heartbeat pulse on screen).</summary>
        public bool HeartbeatActive { get; private set; }

        private void Update()
        {
            if (TicksScreen && Screen != null)
            {
                Screen.Reduced = PlayerCameraBob.ReduceMotion;
                Screen.Simplified = CrtScreen.SimplifiedFx;
                float pitch = transform.eulerAngles.x;
                Screen.ViewPitch = pitch > 180f ? pitch - 360f : pitch;
                Screen.Tick(Time.deltaTime);
            }

            HeartbeatActive = rig != null && rig.Health != null && rig.Health.IsCritical && rig.IsActive;

            // Health drop detection triggers immediate violent glitch burst & red flash
            if (rig != null && rig.Health != null)
            {
                int hp = rig.Health.CurrentHealth;
                if (lastHealth >= 0 && hp < lastHealth)
                {
                    dynamicDamagePulse = 0.85f;
                    TriggerGlitchBurst(0.95f, 0.26f);
                }
                lastHealth = hp;
            }

            if (dynamicDamagePulse > 0f)
            {
                dynamicDamagePulse = Mathf.MoveTowards(dynamicDamagePulse, 0f, Time.deltaTime * 2.2f);
            }

            // Periodic intermittent glitch simulation
            if (GlitchFrequency > 0.01f)
            {
                glitchTimer += Time.deltaTime;
                if (!isGlitching && glitchTimer >= nextGlitchInterval)
                {
                    glitchTimer = 0f;
                    TriggerGlitchBurst(Random.Range(0.55f, 0.85f) * GlitchIntensity, Random.Range(0.12f, 0.22f));
                    nextGlitchInterval = GetNextGlitchInterval();
                }
            }

            if (isGlitching)
            {
                glitchProgress += Time.deltaTime;
                if (glitchProgress >= glitchDuration)
                {
                    isGlitching = false;
                    glitchProgress = 0f;
                    activeGlitchStrength = 0f;
                }
            }
        }

        private void OnRenderImage(RenderTexture src, RenderTexture dest)
        {
            if (Overlay != null)
            {
                Overlay.targetTexture = src;
                Overlay.Render();
                Overlay.targetTexture = null;
            }

            if (HandsOverlay != null)
            {
                HandsOverlay.targetTexture = src;
                HandsOverlay.Render();
                HandsOverlay.targetTexture = null;
            }

            EnsureMaterial();

            if (material == null)
            {
                Graphics.Blit(src, dest);
                return;
            }

            float activeFlash = Mathf.Clamp01(DamageFlash + dynamicDamagePulse);

            // Heartbeat pulse in the critical zone (HP at or below a quarter)
            if (HeartbeatActive)
            {
                float heartbeat = Mathf.Pow(Mathf.Sin(Time.time * 7f) * 0.5f + 0.5f, 3f);
                activeFlash = Mathf.Max(activeFlash, heartbeat * 0.40f);
            }

            // Extraction holdout emergency strobe
            float extraCurvature = 0f;
            if (ExitGate.Instance != null && ExitGate.Instance.State.IsAlarmActive)
            {
                float holdoutAlarm = (Mathf.Sin(Time.time * 8f) * 0.5f + 0.5f) * 0.28f;
                activeFlash = Mathf.Max(activeFlash, holdoutAlarm);
                extraCurvature = 0.015f;
            }

            // Glitch envelope (sine curve for smooth burst onset and decay)
            float glitchEnvelope = 0f;
            if (isGlitching && glitchDuration > 0f)
            {
                float t = glitchProgress / glitchDuration;
                glitchEnvelope = Mathf.Sin(t * Mathf.PI) * activeGlitchStrength;
            }

            CrtScreen tube = Screen;
            CrtPowerFrame power = tube != null ? tube.Frame : CrtPowerCurve.Steady;
            float syncLoss = tube != null ? tube.SyncLoss : 0f;
            float viewPitch = tube != null ? tube.ViewPitch : 0f;

            material.SetFloat("_PowerOn", power.Beam);
            material.SetFloat("_PowerCollapse", power.Collapse);
            material.SetFloat("_PowerLineY", power.LineY);
            material.SetFloat("_Afterglow", power.Afterglow);
            material.SetFloat("_SyncLoss", syncLoss);
            material.SetFloat("_ViewPitch", viewPitch);

            material.SetFloat("_Curvature", Curvature + extraCurvature);
            material.SetFloat("_CornerRoundness", CornerRoundness);
            material.SetFloat("_BezelSmoothness", BezelSmoothness);
            material.SetFloat("_GlassThickness", GlassThickness);
            material.SetFloat("_GlassReflection", GlassReflection);
            material.SetFloat("_GlareDrift", GlareDrift);
            material.SetFloat("_SecondGlare", SecondGlare);
            material.SetFloat("_Grime", (Profile == CrtProfile.Degraded || CrtScreen.SimplifiedFx) ? 0f : Grime);

            material.SetFloat("_ScanlineCount", ScanlineCount);
            material.SetFloat("_ScanlineDarkness", ScanlineDarkness);
            material.SetFloat("_BeamBloom", BeamBloom);
            material.SetFloat("_PhosphorMask", PhosphorMask);
            material.SetFloat("_ChromaSmear", ChromaSmear);

            material.SetFloat("_TapeRollNoise", TapeRollNoise);
            material.SetFloat("_Flicker60Hz", Flicker60Hz);
            material.SetFloat("_PowerBreath", CrtScreen.SimplifiedFx ? 0f : PlayerCameraBob.ReduceMotion ? PowerBreath * 0.5f : PowerBreath);
            material.SetFloat("_Interlace", (Profile == CrtProfile.Degraded || PlayerCameraBob.ReduceMotion || CrtScreen.SimplifiedFx) ? 0f : Interlace);
            material.SetFloat("_Vignette", Vignette);
            material.SetFloat("_FilmGrain", FilmGrain);

            material.SetFloat("_GlitchBurstIntensity", glitchEnvelope);
            material.SetFloat("_GlitchLineY", currentGlitchY);
            material.SetFloat("_GlitchLineHeight", currentGlitchHeight);
            material.SetFloat("_GlitchHorizontalShift", currentGlitchShift);

            material.SetFloat("_Contrast", Contrast);
            material.SetFloat("_Saturation", Saturation);
            material.SetFloat("_EmissiveBoost", EmissiveBoost);
            material.SetColor("_ColdTint", ColdTint);

            material.SetFloat("_DamageFlash", activeFlash);
            material.SetColor("_DamageColor", DamageColor);
            material.SetFloat("_BloomIntensity", CrtScreen.SimplifiedFx ? 0.25f : BloomIntensity);
            material.SetFloat("_BloomThreshold", BloomThreshold);
            material.SetFloat("_AoStrength", (Profile == CrtProfile.Degraded || CrtScreen.SimplifiedFx) ? 0f : ContactAoStrength);

            Camera cam = GetComponent<Camera>();
            if (cam != null && (cam.depthTextureMode & DepthTextureMode.Depth) == 0)
            {
                cam.depthTextureMode |= DepthTextureMode.Depth;
            }

            // Multi-pass HDR Kawase Bloom (1/2 -> 1/4 -> 1/8 -> upsample)
            int bw = Mathf.Max(16, src.width / 2);
            int bh = Mathf.Max(16, src.height / 2);
            RenderTextureFormat fmt = src.format;
            RenderTexture rtHalf = RenderTexture.GetTemporary(bw, bh, 0, fmt);
            RenderTexture rtQuarter = RenderTexture.GetTemporary(Mathf.Max(8, bw / 2), Mathf.Max(8, bh / 2), 0, fmt);
            RenderTexture rtEighth = RenderTexture.GetTemporary(Mathf.Max(4, bw / 4), Mathf.Max(4, bh / 4), 0, fmt);
            try
            {
                Graphics.Blit(src, rtHalf, material, 1); // Pass 1: HDR bright extract
                material.SetFloat("_BlurSpread", 1.25f);
                Graphics.Blit(rtHalf, rtQuarter, material, 2); // Pass 2: Blur downsample 1/4
                material.SetFloat("_BlurSpread", 2.25f);
                Graphics.Blit(rtQuarter, rtEighth, material, 2); // Pass 2: Blur downsample 1/8
                material.SetFloat("_BlurSpread", 1.75f);
                Graphics.Blit(rtEighth, rtQuarter, material, 2); // Pass 2: Smooth upsample 1/4
                material.SetTexture("_BloomTex", rtQuarter);
                Graphics.Blit(src, dest, material, 0); // Pass 0: Composite AO + Bloom + ACES + CRT
            }
            finally
            {
                RenderTexture.ReleaseTemporary(rtHalf);
                RenderTexture.ReleaseTemporary(rtQuarter);
                RenderTexture.ReleaseTemporary(rtEighth);
            }
        }
    }
}
