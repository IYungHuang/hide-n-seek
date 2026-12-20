using System.Diagnostics;
using UnityEngine;
using UnityEngine.Video;

namespace HideNSeek
{
    /// <summary>
    /// Diegetic 1965 P4 CRT reel-change / elevator-descent transition overlay.
    /// Masks synchronous floor rebuilds with an authentic archival tape swap card (or an optional
    /// <see cref="OptionalTransitionVideo"/> clip) and records exact load latency.
    /// </summary>
    public class TapeSwapTransition : MonoBehaviour
    {
        private enum TransitionPhase
        {
            Hidden,
            Loading,
            Holding,
            FadingOut
        }

        private const float HeavyLoadThresholdSeconds = 1.2f;
        private const float FadeOutDurationSeconds = 0.28f;
        private const float ChromeInset = 14f;

        private static TapeSwapTransition instance;

        /// <summary>
        /// Optional short transition video clip. When assigned, plays inside the CRT frame during
        /// floor transitions; when null, falls back to the procedural 1965 reel-change overlay.
        /// </summary>
        public VideoClip OptionalTransitionVideo;

        private TransitionPhase phase = TransitionPhase.Hidden;
        private float alpha;
        private float holdRemaining;
        private float transitionElapsed;
        private int completeFrame = -1;
        private int fromFloorNumber = 1;
        private int toFloorNumber = 1;
        private ChapterVisualProfile targetProfile;
        private readonly Stopwatch loadStopwatch = new Stopwatch();

        private AudioSource clickSource;
        private AudioClip clickClip;
        private bool ownsClickClip;

        private VideoPlayer videoPlayer;
        private RenderTexture videoTarget;
        private bool videoPrepared;

        private GUIStyle headerStyle;
        private GUIStyle tapeStyle;
        private GUIStyle eraStyle;
        private GUIStyle statusStyle;
        private int cachedStyleScale = -1;

        public static TapeSwapTransition CurrentInstance => instance;

        public static TapeSwapTransition Ensure()
        {
            if (instance != null)
            {
                return instance;
            }

            instance = FindObjectOfType<TapeSwapTransition>();
            if (instance != null)
            {
                return instance;
            }

            GameObject go = new GameObject("TapeSwapTransition");
            instance = go.AddComponent<TapeSwapTransition>();
            return instance;
        }

        public bool IsVisible => phase != TransitionPhase.Hidden && alpha > 0.001f;

        public float LastLoadDurationSeconds { get; private set; }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
        }

        private void OnDestroy()
        {
            StopOptionalVideo();

            if (videoTarget != null)
            {
                videoTarget.Release();
                Destroy(videoTarget);
                videoTarget = null;
            }

            if (ownsClickClip && clickClip != null)
            {
                Destroy(clickClip);
                clickClip = null;
                ownsClickClip = false;
            }

            if (instance == this)
            {
                instance = null;
            }
        }

        /// <summary>
        /// Immediately displays the diegetic 1965 reel-change overlay and begins timing the floor load.
        /// </summary>
        public void BeginTransition(int fromFloor, int toFloor)
        {
            fromFloorNumber = Mathf.Max(0, fromFloor);
            toFloorNumber = Mathf.Max(0, toFloor);
            targetProfile = ChapterVisualPreset.For(ChapterVisualPreset.ForFloor(toFloorNumber));

            phase = TransitionPhase.Loading;
            alpha = 1f;
            holdRemaining = 0f;
            transitionElapsed = 0f;
            completeFrame = -1;

            loadStopwatch.Restart();
            PlayMechanicalClick(0.32f, 0.96f);
            TryStartOptionalVideo();
        }

        /// <summary>
        /// Stops the load timer, records <see cref="LastLoadDurationSeconds"/>, holds briefly so fast loads
        /// feel deliberate, or fades out smoothly over 0.28s once a heavy (&gt; 1.2s) load completes.
        /// </summary>
        public void CompleteTransition(float minHoldSeconds = 0.55f)
        {
            if (loadStopwatch.IsRunning)
            {
                loadStopwatch.Stop();
                LastLoadDurationSeconds = (float)loadStopwatch.Elapsed.TotalSeconds;
            }

            if (phase == TransitionPhase.Hidden)
            {
                return;
            }

            completeFrame = Time.frameCount;
            if (LastLoadDurationSeconds > HeavyLoadThresholdSeconds)
            {
                holdRemaining = 0f;
                phase = TransitionPhase.FadingOut;
            }
            else
            {
                holdRemaining = Mathf.Max(0f, minHoldSeconds - LastLoadDurationSeconds);
                phase = holdRemaining > 0.001f ? TransitionPhase.Holding : TransitionPhase.FadingOut;
            }

            PlayMechanicalClick(0.22f, 1.08f);
        }

        /// <summary>
        /// Immediately clears the transition overlay (used by tests and scene/menu resets).
        /// </summary>
        public void HideImmediate()
        {
            if (loadStopwatch.IsRunning)
            {
                loadStopwatch.Stop();
            }

            phase = TransitionPhase.Hidden;
            alpha = 0f;
            holdRemaining = 0f;
            completeFrame = -1;
            StopOptionalVideo();
        }

        private void Update()
        {
            if (phase == TransitionPhase.Hidden)
            {
                return;
            }

            // Clamp dt on the frame right after a heavy synchronous floor rebuild so one spike
            // does not skip the entire hold/fade animation.
            float dt = Time.frameCount == completeFrame
                ? 0f
                : Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            transitionElapsed += dt;

            switch (phase)
            {
                case TransitionPhase.Holding:
                    holdRemaining -= dt;
                    if (holdRemaining <= 0f)
                    {
                        holdRemaining = 0f;
                        phase = TransitionPhase.FadingOut;
                    }
                    break;

                case TransitionPhase.FadingOut:
                    alpha = Mathf.MoveTowards(alpha, 0f, dt / FadeOutDurationSeconds);
                    if (alpha <= 0.001f)
                    {
                        alpha = 0f;
                        phase = TransitionPhase.Hidden;
                        StopOptionalVideo();
                    }
                    break;
            }
        }

        private void EnsureStyles()
        {
            int s = TacticalUI.Scale;
            if (headerStyle != null && cachedStyleScale == s)
            {
                return;
            }

            cachedStyleScale = s;
            headerStyle = TacticalUI.MakeStyle(3, TacticalUI.Phosphor, TextAnchor.MiddleCenter);
            tapeStyle = TacticalUI.MakeStyle(2, TacticalUI.ChromeText, TextAnchor.MiddleCenter);
            eraStyle = TacticalUI.MakeStyle(1, TacticalUI.PhosphorDim, TextAnchor.MiddleCenter);
            statusStyle = TacticalUI.MakeStyle(1, TacticalUI.PhosphorDim, TextAnchor.MiddleLeft);
        }

        private void OnGUI()
        {
            if (!IsVisible)
            {
                return;
            }

            EnsureStyles();

            int prevDepth = GUI.depth;
            Color prevColor = GUI.color;
            GUI.depth = -50;

            float w = Screen.width;
            float h = Screen.height;
            int s = TacticalUI.Scale;
            Rect full = new Rect(0f, 0f, w, h);
            Rect body = new Rect(ChromeInset, ChromeInset, w - ChromeInset * 2f, h - ChromeInset * 2f);

            // Cold silver-halide charcoal CRT backdrop
            GUI.color = new Color(0.012f, 0.015f, 0.018f, 0.96f * alpha);
            GUI.DrawTexture(full, TacticalUI.WhiteTexture);

            // Optional user-assigned transition video clip inside the CRT frame
            if (videoPlayer != null && videoPrepared && videoTarget != null)
            {
                GUI.color = new Color(0.88f, 0.91f, 0.92f, 0.85f * alpha);
                GUI.DrawTexture(body, videoTarget, ScaleMode.ScaleAndCrop, false);
            }

            // Subtle 1965 analog tracking-roll band (kept restrained for Linear space)
            float rollY = ((transitionElapsed * 135f * s) % Mathf.Max(64f, body.height)) + body.y;
            float rollH = Mathf.Max(4f, 6f * s);
            GUI.color = new Color(TacticalUI.Phosphor.r, TacticalUI.Phosphor.g, TacticalUI.Phosphor.b, 0.08f * alpha);
            GUI.DrawTexture(new Rect(body.x + 3f, rollY, body.width - 6f, rollH), TacticalUI.WhiteTexture);
            GUI.color = new Color(TacticalUI.Phosphor.r, TacticalUI.Phosphor.g, TacticalUI.Phosphor.b, 0.035f * alpha);
            GUI.DrawTexture(new Rect(body.x + 3f, Mathf.Max(body.y + 3f, rollY - rollH * 2f), body.width - 6f, rollH * 2f), TacticalUI.WhiteTexture);

            TacticalUI.DrawScanlines(full, 0.045f * alpha);

            GUI.color = new Color(1f, 1f, 1f, alpha);
            TacticalUI.DrawDeviceFrame(body);

            // Top-left archival recording stamp
            float topY = body.y + 10f * s;
            float rowH = 18f * s;
            TacticalUI.DrawRecDot(new Rect(body.x + 12f * s, topY + 5f * s, 8f * s, 8f * s), ((int)(transitionElapsed * 4f) % 2) == 0);
            GUI.Label(new Rect(body.x + 26f * s, topY, 260f * s, rowH), "VT-1965  //  REEL TRANSPORT", statusStyle);

            // Centered diegetic reel-change card
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float cardW = Mathf.Min(540f * s, body.width - 48f * s);
            float cardH = 136f * s;
            Rect card = new Rect(cx - cardW * 0.5f, cy - cardH * 0.5f, cardW, cardH);

            TacticalUI.DrawGlassPanel(
                card,
                new Color(0.016f, 0.020f, 0.024f, 0.86f * alpha),
                new Color(TacticalUI.PhosphorDim.r, TacticalUI.PhosphorDim.g, TacticalUI.PhosphorDim.b, 0.75f * alpha));

            // Thin cold silver-white top accent rule
            GUI.color = new Color(TacticalUI.Phosphor.r, TacticalUI.Phosphor.g, TacticalUI.Phosphor.b, 0.65f * alpha);
            GUI.DrawTexture(new Rect(card.x + 12f * s, card.y + 10f * s, card.width - 24f * s, 1f * s), TacticalUI.WhiteTexture);

            GUI.color = new Color(1f, 1f, 1f, alpha);
            string reelHeading = "REEL CHANGE // FLOOR " + fromFloorNumber.ToString("00") + " -> " + toFloorNumber.ToString("00");
            string tapeLabel = string.IsNullOrEmpty(targetProfile.TapeLabel) ? "TAPE-01  1965-04-12" : targetProfile.TapeLabel;
            string eraSubtitle = string.IsNullOrEmpty(targetProfile.EraSubtitle) ? "1965 ARCHIVAL TAPE" : targetProfile.EraSubtitle;
            string lockText = phase == TransitionPhase.Loading ? "TRACKING LOCK..." : "SIGNAL LOCKED";

            GUI.Label(new Rect(card.x + 12f * s, card.y + 20f * s, card.width - 24f * s, 38f * s), reelHeading, headerStyle);
            GUI.Label(new Rect(card.x + 12f * s, card.y + 62f * s, card.width - 24f * s, 26f * s), tapeLabel, tapeStyle);
            GUI.Label(new Rect(card.x + 12f * s, card.y + 90f * s, card.width - 24f * s, 20f * s), eraSubtitle + "  ·  " + lockText, eraStyle);

            GUI.color = prevColor;
            GUI.depth = prevDepth;
        }

        private void PlayMechanicalClick(float volume, float pitch)
        {
            if (Application.isBatchMode)
            {
                return;
            }

            if (clickSource == null)
            {
                clickSource = gameObject.AddComponent<AudioSource>();
                clickSource.playOnAwake = false;
                clickSource.loop = false;
                clickSource.spatialBlend = 0f;
            }

            if (clickClip == null)
            {
                clickClip = Resources.Load<AudioClip>("Audio/sfx_flashlight_click");
                if (clickClip == null)
                {
                    clickClip = CreateProceduralReelClick();
                    ownsClickClip = true;
                }
            }

            if (clickClip != null)
            {
                clickSource.pitch = pitch;
                clickSource.PlayOneShot(clickClip, volume);
            }
        }

        private static AudioClip CreateProceduralReelClick()
        {
            const int sampleRate = 22050;
            int samples = Mathf.RoundToInt(sampleRate * 0.045f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(19650412);
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * 95f);
                float body = Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.5f;
                float transient = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.5f;
                data[i] = Mathf.Clamp((body + transient) * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("TapeReelClick", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void TryStartOptionalVideo()
        {
            videoPrepared = false;
            if (OptionalTransitionVideo == null || Application.isBatchMode)
            {
                return;
            }

            if (videoPlayer == null)
            {
                videoPlayer = gameObject.AddComponent<VideoPlayer>();
                videoPlayer.playOnAwake = false;
                videoPlayer.isLooping = false;
                videoPlayer.renderMode = VideoRenderMode.RenderTexture;
                videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
                videoPlayer.prepareCompleted += OnVideoPrepared;
            }

            if (videoTarget == null)
            {
                videoTarget = new RenderTexture(640, 360, 0, RenderTextureFormat.ARGB32);
                videoTarget.Create();
            }

            videoPlayer.targetTexture = videoTarget;
            videoPlayer.clip = OptionalTransitionVideo;
            videoPlayer.Prepare();
        }

        private void OnVideoPrepared(VideoPlayer source)
        {
            if (phase == TransitionPhase.Hidden || source == null)
            {
                return;
            }

            videoPrepared = true;
            source.Play();
        }

        private void StopOptionalVideo()
        {
            videoPrepared = false;
            if (videoPlayer != null && videoPlayer.isPlaying)
            {
                videoPlayer.Stop();
            }
        }
    }
}
