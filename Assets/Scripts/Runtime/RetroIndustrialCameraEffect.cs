using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Renders an authentic vintage color surveillance CRT monitor effect (B-018).
    /// Features spherical thick convex glass distortion, rounded bezel mask,
    /// Trinitron RGB phosphor triads, dynamic beam blooming scanlines,
    /// horizontal composite chroma smearing, and glass specular glare.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class RetroIndustrialCameraEffect : MonoBehaviour
    {
        [Header("Convex Glass Optics")]
        [Tooltip("Spherical lens curvature of the thick front glass tube.")]
        [Range(0.0f, 0.25f)] public float Curvature = 0.09f;

        [Tooltip("Superellipse power controlling the rounded corners of the tube.")]
        [Range(10.0f, 60.0f)] public float CornerRoundness = 24.0f;

        [Tooltip("Anti-aliasing feathering around the outer bezel border.")]
        [Range(0.001f, 0.05f)] public float BezelSmoothness = 0.012f;

        [Tooltip("Subtle overhead specular reflection glare on the convex glass.")]
        [Range(0.0f, 0.25f)] public float GlassReflection = 0.05f;

        [Header("Phosphor & Electron Beam")]
        public float ScanlineCount = 360f;

        [Tooltip("Darkness of the black beam gap between scanlines in dark areas.")]
        [Range(0.0f, 0.85f)] public float ScanlineDarkness = 0.42f;

        [Tooltip("How much the electron beam expands and blooms into scanline gaps on bright highlights.")]
        [Range(0.0f, 1.0f)] public float BeamBloom = 0.65f;

        [Tooltip("Trinitron RGB vertical phosphor stripe triad visibility.")]
        [Range(0.0f, 1.0f)] public float PhosphorMask = 0.38f;

        [Tooltip("Horizontal composite video chroma smear and bleed.")]
        [Range(0.0f, 0.008f)] public float ChromaSmear = 0.0022f;

        [Header("CCTV Signal & Atmosphere")]
        [Tooltip("Occasional tracking roll line drifting vertically up the monitor.")]
        [Range(0.0f, 0.15f)] public float TapeRollNoise = 0.035f;

        [Tooltip("Faint 60Hz AC power hum electron beam flicker.")]
        [Range(0.0f, 0.05f)] public float Flicker60Hz = 0.018f;

        [Tooltip("Periphery darkening from the physical tube shape.")]
        [Range(0.0f, 1.0f)] public float Vignette = 0.45f;

        [Tooltip("High-frequency analog sensor grain.")]
        [Range(0.0f, 0.1f)] public float FilmGrain = 0.032f;

        [Header("Surveillance Color Grading")]
        [Range(0.8f, 1.8f)] public float Contrast = 1.15f;
        [Range(0.4f, 1.4f)] public float Saturation = 0.86f;
        [Range(1.0f, 2.5f)] public float EmissiveBoost = 1.45f;
        public Color ColdTint = new Color(0.92f, 1.03f, 1.02f, 1.0f);

        [Header("Dynamic Feedback")]
        [Range(0f, 1f)] public float DamageFlash = 0f;
        public Color DamageColor = new Color(0.85f, 0.05f, 0.05f, 1.0f);

        public Shader Shader;
        private Material material;
        private PlayerRig rig;
        private int lastHealth = -1;
        private float dynamicDamagePulse = 0f;

        public void Setup(PlayerRig playerRig)
        {
            rig = playerRig;
            if (rig != null && rig.Health != null)
            {
                lastHealth = rig.Health.CurrentHealth;
            }
        }

        private void OnEnable()
        {
            EnsureMaterial();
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

        private void Update()
        {
            if (rig != null && rig.Health != null)
            {
                int hp = rig.Health.CurrentHealth;
                if (lastHealth >= 0 && hp < lastHealth)
                {
                    dynamicDamagePulse = 0.85f;
                }
                lastHealth = hp;
            }

            if (dynamicDamagePulse > 0f)
            {
                dynamicDamagePulse = Mathf.MoveTowards(dynamicDamagePulse, 0f, Time.deltaTime * 2.2f);
            }
        }

        private void OnRenderImage(RenderTexture src, RenderTexture dest)
        {
            EnsureMaterial();

            if (material == null)
            {
                Graphics.Blit(src, dest);
                return;
            }

            float activeFlash = Mathf.Clamp01(DamageFlash + dynamicDamagePulse);

            // Heartbeat pulse at 1 HP
            if (rig != null && rig.Health != null && rig.Health.CurrentHealth == 1 && rig.IsActive)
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

            material.SetFloat("_Curvature", Curvature + extraCurvature);
            material.SetFloat("_CornerRoundness", CornerRoundness);
            material.SetFloat("_BezelSmoothness", BezelSmoothness);
            material.SetFloat("_GlassReflection", GlassReflection);

            material.SetFloat("_ScanlineCount", ScanlineCount);
            material.SetFloat("_ScanlineDarkness", ScanlineDarkness);
            material.SetFloat("_BeamBloom", BeamBloom);
            material.SetFloat("_PhosphorMask", PhosphorMask);
            material.SetFloat("_ChromaSmear", ChromaSmear);

            material.SetFloat("_TapeRollNoise", TapeRollNoise);
            material.SetFloat("_Flicker60Hz", Flicker60Hz);
            material.SetFloat("_Vignette", Vignette);
            material.SetFloat("_FilmGrain", FilmGrain);

            material.SetFloat("_Contrast", Contrast);
            material.SetFloat("_Saturation", Saturation);
            material.SetFloat("_EmissiveBoost", EmissiveBoost);
            material.SetColor("_ColdTint", ColdTint);

            material.SetFloat("_DamageFlash", activeFlash);
            material.SetColor("_DamageColor", DamageColor);

            Graphics.Blit(src, dest, material);
        }
    }
}
