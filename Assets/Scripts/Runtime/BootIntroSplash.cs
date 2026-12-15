using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Standalone 3.4-second 1965 Cold War archival boot intro splash (Half-Life Valve homage)
    /// played once on standalone app launch before the Title Screen.
    /// Features a slow unsettling Ken Burns push-in on <c>Resources/UI/IntroSplash_NTAPE</c>,
    /// a procedural low-frequency industrial metallic resonance drone, subtle CRT scanlines,
    /// and a crisp VCR static cut into the Title Screen. Skippable via any key/click after 0.35s,
    /// and automatically bypassed in batchmode / automated tests.
    /// </summary>
    public sealed class BootIntroSplash : MonoBehaviour
    {
        private const float TotalDuration = 3.55f;
        private const float FadeInEnd = 0.55f;
        private const float HoldEnd = 2.95f;
        private const float StaticCutStart = 3.22f;
        private const float MinSkipTime = 0.35f;

        private static bool hasPlayedThisSession;
        private static BootIntroSplash activeInstance;

        public static bool IsPlaying => activeInstance != null;

        private Texture2D splashTex;
        private Texture2D staticTex;
        private AudioSource audioSource;
        private AudioClip droneClip;
        private float elapsed;
        private float lastStaticSeedTime;
        private GUIStyle stampStyle;

        public static void TryStart(bool skipIfTests = true)
        {
            if (hasPlayedThisSession || activeInstance != null)
            {
                return;
            }

            if (skipIfTests && Application.isBatchMode)
            {
                hasPlayedThisSession = true;
                return;
            }

            Texture2D tex = Resources.Load<Texture2D>("UI/IntroSplash_NTAPE");
            if (tex == null)
            {
                hasPlayedThisSession = true;
                return;
            }

            hasPlayedThisSession = true;
            var go = new GameObject("BootIntroSplash");
            DontDestroyOnLoad(go);
            BootIntroSplash splash = go.AddComponent<BootIntroSplash>();
            splash.splashTex = tex;
            activeInstance = splash;
        }

        private void Awake()
        {
            BuildStaticTexture();
            PlayIndustrialDrone();
        }

        private void Update()
        {
            elapsed += Time.unscaledDeltaTime;

            if (elapsed >= MinSkipTime &&
                (Input.GetKeyDown(KeyCode.Space) ||
                 Input.GetKeyDown(KeyCode.Return) ||
                 Input.GetKeyDown(KeyCode.Escape) ||
                 Input.GetMouseButtonDown(0)))
            {
                Finish();
                return;
            }

            if (elapsed >= TotalDuration)
            {
                Finish();
            }
        }

        private void OnGUI()
        {
            if (splashTex == null)
            {
                return;
            }

            GUI.depth = -900;
            Rect full = new Rect(0f, 0f, Screen.width, Screen.height);

            // Pitch-black CRT backdrop
            Color old = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(full, TacticalUI.WhiteTexture);

            if (elapsed < StaticCutStart)
            {
                float alpha;
                if (elapsed < FadeInEnd)
                {
                    alpha = Mathf.SmoothStep(0f, 1f, elapsed / FadeInEnd);
                }
                else if (elapsed <= HoldEnd)
                {
                    // Subtle 16mm projector gate luminance flicker
                    float flicker = 0.96f + 0.04f * Mathf.Sin(elapsed * 29.0f) * Mathf.Cos(elapsed * 13.7f);
                    alpha = flicker;
                }
                else
                {
                    float t = (elapsed - HoldEnd) / Mathf.Max(0.01f, StaticCutStart - HoldEnd);
                    alpha = Mathf.Lerp(1f, 0.15f, t);
                }

                // Completely static, uncropped 16:9 archival framing (no Ken Burns zoom, generous black negative space)
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(full, splashTex, ScaleMode.ScaleToFit);

                // Subtle CRT scanlines over the archival portrait
                if (Core.CrtScreen.Enabled && !Core.CrtScreen.SimplifiedFx)
                {
                    TacticalUI.DrawScanlines(full);
                }

                // Restrained cold P4 silver archival reel stamp fading in during hold
                if (elapsed > 0.75f && elapsed < HoldEnd + 0.15f)
                {
                    if (stampStyle == null)
                    {
                        stampStyle = TacticalUI.MakeStyle(1, TacticalUI.Phosphor, TextAnchor.MiddleRight);
                    }

                    float stampAlpha = Mathf.Clamp01((elapsed - 0.75f) / 0.45f) * 0.62f * alpha;
                    int s = TacticalUI.Scale;
                    float pad = 26f * s;
                    GUI.color = new Color(TacticalUI.Phosphor.r, TacticalUI.Phosphor.g, TacticalUI.Phosphor.b, stampAlpha);
                    GUI.Label(new Rect(Screen.width - 360f * s - pad, Screen.height - 28f * s - pad, 360f * s, 24f * s),
                        "N-TAP-E  //  ARCHIVE REEL 00", stampStyle);
                }
            }
            else
            {
                // Brief 0.25s 1965 VCR tape-switch static snow cut into Title Screen
                RefreshStaticIfNeeded();
                float cutT = (elapsed - StaticCutStart) / Mathf.Max(0.01f, TotalDuration - StaticCutStart);
                float snowAlpha = Mathf.Lerp(0.85f, 0f, cutT);
                if (staticTex != null)
                {
                    GUI.color = new Color(0.82f, 0.86f, 0.88f, snowAlpha);
                    GUI.DrawTexture(full, staticTex, ScaleMode.StretchToFill);
                }
            }

            GUI.color = old;
        }

        private void Finish()
        {
            if (activeInstance == this)
            {
                activeInstance = null;
            }
            if (audioSource != null)
            {
                audioSource.Stop();
            }
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (activeInstance == this)
            {
                activeInstance = null;
            }
            if (staticTex != null)
            {
                Destroy(staticTex);
                staticTex = null;
            }
            if (droneClip != null)
            {
                Destroy(droneClip);
                droneClip = null;
            }
        }

        private void BuildStaticTexture()
        {
            staticTex = new Texture2D(160, 90, TextureFormat.RGB24, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };
            RefreshStaticIfNeeded();
        }

        private void RefreshStaticIfNeeded()
        {
            if (staticTex == null || Time.unscaledTime - lastStaticSeedTime < 0.04f)
            {
                return;
            }
            lastStaticSeedTime = Time.unscaledTime;
            Color32[] pixels = new Color32[staticTex.width * staticTex.height];
            int seed = (int)(Time.unscaledTime * 9973f);
            for (int i = 0; i < pixels.Length; i++)
            {
                seed = seed * 1664525 + 1013904223;
                byte v = (byte)((seed >> 24) & 0xFF);
                pixels[i] = new Color32(v, v, v, 255);
            }
            staticTex.SetPixels32(pixels);
            staticTex.Apply(false, false);
        }

        private void PlayIndustrialDrone()
        {
            // Synthesize a haunting Half-Life-inspired low industrial metallic swell + VCR clunk
            const int sampleRate = 44100;
            int totalSamples = Mathf.RoundToInt(sampleRate * TotalDuration);
            float[] data = new float[totalSamples];
            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Clamp01(t / 0.35f) * Mathf.Clamp01((TotalDuration - t) / 0.35f);
                // Deep 52Hz + 78Hz (fifth) + eerie 110.8Hz detuned metallic overtone
                float sub = Mathf.Sin(2f * Mathf.PI * 52f * t) * 0.42f;
                float fifth = Mathf.Sin(2f * Mathf.PI * 78.2f * t) * 0.24f;
                float metal = Mathf.Sin(2f * Mathf.PI * 156.7f * t + Mathf.Sin(2f * Mathf.PI * 3.1f * t) * 1.4f) * 0.14f;
                float hiss = (Mathf.PerlinNoise(t * 240f, 1.3f) - 0.5f) * 0.06f;
                // Brief VCR static burst on the cut at StaticCutStart
                float cutBurst = (t >= StaticCutStart && t < StaticCutStart + 0.18f)
                    ? (Mathf.Sin(i * 12.9898f) * 0.22f)
                    : 0f;
                data[i] = Mathf.Clamp((sub + fifth + metal + hiss) * env * 0.55f + cutBurst, -0.85f, 0.85f);
            }

            droneClip = AudioClip.Create("BootIntroDrone", totalSamples, 1, sampleRate, false);
            droneClip.SetData(data, 0);

            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.clip = droneClip;
            audioSource.spatialBlend = 0f;
            audioSource.volume = 0.68f;
            audioSource.Play();
        }
    }
}
