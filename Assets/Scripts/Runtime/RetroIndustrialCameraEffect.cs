using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Renders a retro-industrial CRT monitor & stylized tactical visual filter (B-018).
    /// Features pronounced barrel curvature, chromatic aberration, scanlines, vignette,
    /// dynamic damage heartbeat pulses, and extraction alarm feedback.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class RetroIndustrialCameraEffect : MonoBehaviour
    {
        [Header("CRT & Optics")]
        [Range(-0.1f, 0.1f)] public float Distortion = 0.045f;
        [Range(0f, 0.02f)] public float ChromaticAberration = 0.007f;
        [Range(0f, 0.5f)] public float ScanlineIntensity = 0.18f;
        public float ScanlineCount = 360f;

        [Header("Atmosphere & Vignette")]
        [Range(0f, 1f)] public float VignetteIntensity = 0.50f;
        public Color VignetteColor = new Color(0.01f, 0.012f, 0.018f, 1f);
        [Range(0f, 0.15f)] public float FilmGrain = 0.045f;

        [Header("Industrial Color Grading")]
        [Range(0.8f, 1.6f)] public float Contrast = 1.18f;
        [Range(0.5f, 1.5f)] public float Saturation = 0.82f;
        [Range(1.0f, 2.5f)] public float EmissiveBoost = 1.50f;

        [Header("Dynamic Feedback")]
        [Range(0f, 1f)] public float DamageFlash = 0f;
        public Color DamageColor = new Color(0.75f, 0.05f, 0.05f, 1f);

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
            // Health drop detection and critical health heartbeat pulse
            if (rig != null && rig.Health != null)
            {
                int hp = rig.Health.CurrentHealth;
                if (lastHealth >= 0 && hp < lastHealth)
                {
                    dynamicDamagePulse = 0.85f;
                }
                lastHealth = hp;
            }

            // Decay damage flash smoothly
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

            // Compute dynamic feedback overlays
            float activeFlash = Mathf.Clamp01(DamageFlash + dynamicDamagePulse);

            // Critical health heartbeat pulse (at 1 HP)
            if (rig != null && rig.Health != null && rig.Health.CurrentHealth == 1 && rig.IsActive)
            {
                float heartbeat = Mathf.Pow(Mathf.Sin(Time.time * 7f) * 0.5f + 0.5f, 3f);
                activeFlash = Mathf.Max(activeFlash, heartbeat * 0.35f);
            }

            // Extraction holdout emergency strobe enhancement
            float extraCa = 0f;
            if (ExitGate.Instance != null && ExitGate.Instance.State.IsAlarmActive)
            {
                float holdoutAlarm = (Mathf.Sin(Time.time * 8f) * 0.5f + 0.5f) * 0.25f;
                activeFlash = Mathf.Max(activeFlash, holdoutAlarm);
                extraCa = 0.0035f;
            }

            material.SetFloat("_Distortion", Distortion);
            material.SetFloat("_ChromaticAberration", ChromaticAberration + extraCa);
            material.SetFloat("_ScanlineIntensity", ScanlineIntensity);
            material.SetFloat("_ScanlineCount", ScanlineCount);
            material.SetFloat("_VignetteIntensity", VignetteIntensity);
            material.SetColor("_VignetteColor", VignetteColor);
            material.SetFloat("_FilmGrain", FilmGrain);
            material.SetFloat("_Contrast", Contrast);
            material.SetFloat("_Saturation", Saturation);
            material.SetFloat("_EmissiveBoost", EmissiveBoost);
            material.SetFloat("_DamageFlash", activeFlash);
            material.SetColor("_DamageColor", DamageColor);

            Graphics.Blit(src, dest, material);
        }
    }
}
