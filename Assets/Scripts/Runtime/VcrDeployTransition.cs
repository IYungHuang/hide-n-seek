using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Diegetic 1965 VCR tape-load transition bridging MapPreview -> Playing (1.5-2.0s).
    /// Masks first-frame Oni NavGrid warm-up behind an authentic "▶ PLAY SP // AUTO TRACKING"
    /// CRT static lock ritual (Option A), and automatically supports a user-supplied 3s transition
    /// video at <c>StreamingAssets/Videos/v_transition_play.mp4</c> (Option B) interchangeably.
    /// </summary>
    public sealed class VcrDeployTransition : MonoBehaviour
    {
        public const string OptionalTransitionVideoFile = "v_transition_play.mp4";
        public const float OptionADurationSeconds = 1.65f;

        private static VcrDeployTransition instance;
        private static Texture2D snowTex;
        private static Color32[] snowPixels;
        private static uint snowRng = 0x19650412u;

        public static bool IsActive => instance != null && instance.playing;

        private bool playing;
        private float elapsed;
        private float totalDuration;
        private string tapeLabel = "TAPE-01  1965-04-12";
        private AudioSource vcrAudio;
        private AudioClip vcrClunkClip;
        private bool invokedMidpoint;

        /// <summary>
        /// Plays the VCR tape-load transition and executes <paramref name="onReadyToEnter"/> behind the static
        /// veil so the 1-2s first-frame NavGrid warm-up feels like authentic analog tape tracking.
        /// Skips immediately in batchmode/tests so automated test suites stay instantaneous.
        /// </summary>
        public static void Play(MonoBehaviour host, Action onReadyToEnter, bool skipImmediately = false)
        {
            if (skipImmediately || Application.isBatchMode || host == null)
            {
                onReadyToEnter?.Invoke();
                return;
            }

            if (instance == null)
            {
                var go = new GameObject("VcrDeployTransition");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<VcrDeployTransition>();
            }

            instance.Begin(onReadyToEnter);
        }

        private void Begin(Action onReadyToEnter)
        {
            if (playing)
            {
                return;
            }

            tapeLabel = ChapterVisualPreset.Current.TapeLabel;

            // Option B hook: if the user dropped a custom 2.5-3s transition video in StreamingAssets/Videos/,
            // play it via StoryVideoOverlay and seamlessly hand off to live 3D on completion!
            string videoPath = Path.Combine(Application.streamingAssetsPath, "Videos", OptionalTransitionVideoFile);
            if (File.Exists(videoPath) && !StoryVideoOverlay.IsPlaying)
            {
                playing = true;
                StartCoroutine(RunOptionBVideo(onReadyToEnter));
                return;
            }

            // Option A: Programmatic VCR tape-clunk + analog snow + horizontal tracking bars + V-Hold lock
            playing = true;
            elapsed = 0f;
            totalDuration = OptionADurationSeconds;
            invokedMidpoint = false;
            PlayVcrMechanicalClunk();
            StartCoroutine(RunOptionA(onReadyToEnter));
        }

        private IEnumerator RunOptionBVideo(Action onReadyToEnter)
        {
            bool started = StoryVideoOverlay.Play(OptionalTransitionVideoFile, "▶ PLAY SP");
            if (!started)
            {
                playing = false;
                Begin(onReadyToEnter); // Fallback cleanly to Option A
                yield break;
            }

            // Wait 1 frame so the video frame is visible, then warm up gameplay behind it
            yield return null;
            onReadyToEnter?.Invoke();

            float safety = 0f;
            while (StoryVideoOverlay.IsPlaying && safety < 5.0f)
            {
                StoryVideoOverlay.Tick();
                safety += Time.unscaledDeltaTime;
                yield return null;
            }

            playing = false;
        }

        private IEnumerator RunOptionA(Action onReadyToEnter)
        {
            // Phase 1 (0.0 - 0.25s): Immediate VCR clunk & dark static veil before heavy frame-1 work
            while (elapsed < 0.25f)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            // Phase 2: Run BeginPlay() & first-frame NavGrid warm-up cleanly behind the VCR tracking snow
            if (!invokedMidpoint)
            {
                invokedMidpoint = true;
                onReadyToEnter?.Invoke();
            }

            // Phase 3: Hold brief AUTO TRACKING lock so the reveal snaps crisply into 3D
            while (elapsed < totalDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            playing = false;
        }

        private void OnGUI()
        {
            if (!playing || StoryVideoOverlay.IsPlaying)
            {
                return;
            }

            EnsureSnowTexture();
            RefreshSnowTexture();

            float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, totalDuration));
            // Fade out cleanly in the final 0.28s as V-Hold locks into live 3D
            float masterAlpha = progress < 0.82f ? 1f : Mathf.SmoothStep(1f, 0f, (progress - 0.82f) / 0.18f);

            Rect full = new Rect(0f, 0f, Screen.width, Screen.height);
            Color prev = GUI.color;

            // 1. Deep archival blue-charcoal VCR no-signal background
            GUI.color = new Color(0.025f, 0.032f, 0.034f, masterAlpha);
            GUI.DrawTexture(full, TacticalUI.WhiteTexture);

            // 2. Animated analog VHS snow grain
            float snowAlpha = (progress < 0.20f ? 0.14f : 0.26f) * masterAlpha;
            GUI.color = new Color(0.84f, 0.88f, 0.82f, snowAlpha);
            GUI.DrawTexture(full, snowTex, ScaleMode.StretchToFill);

            // 3. Two scrolling white VHS horizontal tracking tear bands
            float bandY1 = ((elapsed * 0.72f) % 1.2f - 0.1f) * Screen.height;
            float bandY2 = ((elapsed * 0.43f + 0.55f) % 1.2f - 0.1f) * Screen.height;
            GUI.color = new Color(0.88f, 0.92f, 0.86f, 0.24f * masterAlpha);
            GUI.DrawTexture(new Rect(0f, bandY1, Screen.width, 18f), TacticalUI.WhiteTexture);
            GUI.color = new Color(0.88f, 0.92f, 0.86f, 0.15f * masterAlpha);
            GUI.DrawTexture(new Rect(0f, bandY2, Screen.width, 9f), TacticalUI.WhiteTexture);

            // 4. Crisp 1965 VCR monospace OSD matching v00_opening.mp4 / f05_reel8_reflection.mp4
            int s = TacticalUI.Scale;
            float pad = 42f * s;
            GUIStyle osdLarge = TacticalUI.MakeStyle(3, new Color(0.86f, 0.92f, 0.86f, masterAlpha), TextAnchor.UpperLeft);
            GUIStyle osdSmall = TacticalUI.MakeStyle(2, new Color(0.72f, 0.80f, 0.74f, masterAlpha * 0.88f), TextAnchor.UpperLeft);
            GUIStyle osdRight = TacticalUI.MakeStyle(2, new Color(0.76f, 0.84f, 0.78f, masterAlpha * 0.85f), TextAnchor.LowerRight);

            GUI.color = Color.white;
            GUI.Label(new Rect(pad, pad, 420f * s, 44f * s), "▶ PLAY   SP", osdLarge);

            bool blink = Mathf.FloorToInt(elapsed * 4.5f) % 2 == 0;
            string status = progress < 0.72f
                ? (blink ? "AUTO TRACKING..." : "AUTO TRACKING")
                : "SIGNAL LOCKED";
            GUI.Label(new Rect(pad, pad + 42f * s, 460f * s, 32f * s), status, osdSmall);
            GUI.Label(new Rect(Screen.width - pad - 420f * s, Screen.height - pad - 36f * s, 420f * s, 36f * s), tapeLabel, osdRight);

            GUI.color = prev;
        }

        private void PlayVcrMechanicalClunk()
        {
            if (GrayboxAudio.Instance != null && GrayboxAudio.Instance.Muted)
            {
                return;
            }

            if (vcrAudio == null)
            {
                vcrAudio = gameObject.AddComponent<AudioSource>();
                vcrAudio.playOnAwake = false;
                vcrAudio.spatialBlend = 0f;
            }

            if (vcrClunkClip == null)
            {
                vcrClunkClip = BuildVcrClunkClip();
            }

            vcrAudio.PlayOneShot(vcrClunkClip, 0.52f);
        }

        private static AudioClip BuildVcrClunkClip()
        {
            const int rate = 44100;
            const float secs = 1.45f;
            int n = Mathf.RoundToInt(rate * secs);
            float[] data = new float[n];
            uint rng = 0x91827364u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                float white = ((rng & 0xFFFF) / 32767.5f) - 1f;
                lp = lp * 0.85f + white * 0.15f;

                // 0.00-0.12s: Heavy mechanical cassette slot clunk
                float clunk = (t < 0.12f)
                    ? Mathf.Exp(-t * 36f) * (Mathf.Sin(2f * Mathf.PI * 115f * t) * 0.65f + lp * 0.55f)
                    : 0f;
                // 0.12-1.15s: VCR capstan servo motor whirring up to speed
                float whirEnv = Mathf.SmoothStep(0.08f, 0.25f, t) * (1f - Mathf.SmoothStep(0.95f, 1.35f, t));
                float whirFreq = Mathf.Lerp(145f, 220f, Mathf.Clamp01((t - 0.12f) / 0.45f));
                float whir = whirEnv * (Mathf.Sin(2f * Mathf.PI * whirFreq * t) * 0.16f + lp * 0.18f);
                // 1.25-1.42s: Tape head lock click + static snap
                float snap = (t > 1.24f && t < 1.40f)
                    ? Mathf.Exp(-(t - 1.24f) * 42f) * (white * 0.35f + Mathf.Sin(2f * Mathf.PI * 310f * t) * 0.25f)
                    : 0f;

                data[i] = Mathf.Clamp(clunk + whir + snap, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("VcrTapeLoadClunk", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void EnsureSnowTexture()
        {
            if (snowTex != null) return;
            const int w = 160;
            const int h = 90;
            snowTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };
            snowPixels = new Color32[w * h];
        }

        private static void RefreshSnowTexture()
        {
            for (int i = 0; i < snowPixels.Length; i++)
            {
                snowRng ^= snowRng << 13;
                snowRng ^= snowRng >> 17;
                snowRng ^= snowRng << 5;
                byte v = (byte)(snowRng & 0xFF);
                snowPixels[i] = new Color32(v, v, v, 255);
            }
            snowTex.SetPixels32(snowPixels);
            snowTex.Apply(false, false);
        }
    }
}
