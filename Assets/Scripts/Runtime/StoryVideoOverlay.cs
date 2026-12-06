using System;
using System.IO;
using HideNSeek.Core;
using UnityEngine;
using UnityEngine.Video;

namespace HideNSeek
{
    /// <summary>
    /// Fullscreen CRT-framed video overlay backed by <see cref="VideoPlayer"/> streaming
    /// from <c>StreamingAssets/Videos/</c>. Ends with a brief analog static hand-off so the
    /// transition back into the CRT terminal feels continuous.
    /// </summary>
    public static class StoryVideoOverlay
    {
        enum State
        {
            Idle,
            Playing,
            HandoffStatic,
        }

        const float HandoffSeconds = 0.26f;

        public static bool IsPlaying => state != State.Idle;
        public static bool BlocksInput => state != State.Idle || closedFrame == Time.frameCount;

        public static event Action OnPlaybackEnded;

        static State state;
        static int closedFrame = -1;
        static float startedAt = -10f;
        static float handoffTimer;
        static string activeTitle = "";
        static GameObject host;
        static VideoPlayer player;
        static RenderTexture target;
        static AudioSource fxSource;
        static AudioClip staticClip;
        static Texture2D staticTex;

        public static void ResetForScene()
        {
            if (player != null)
            {
                player.prepareCompleted -= OnPrepared;
                player.loopPointReached -= OnLoopPointReached;
                player.errorReceived -= OnErrorReceived;
                if (player.isPlaying)
                {
                    player.Stop();
                }
            }

            if (host != null)
            {
                UnityEngine.Object.Destroy(host);
                host = null;
                player = null;
                fxSource = null;
            }

            if (target != null)
            {
                target.Release();
                UnityEngine.Object.Destroy(target);
                target = null;
            }

            if (staticClip != null)
            {
                UnityEngine.Object.Destroy(staticClip);
                staticClip = null;
            }

            if (staticTex != null)
            {
                UnityEngine.Object.Destroy(staticTex);
                staticTex = null;
            }

            state = State.Idle;
            closedFrame = -1;
            startedAt = -10f;
            handoffTimer = 0f;
            activeTitle = "";
        }

        public static bool Play(string fileName, string title = "")
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return false;
            }

            string fullPath = Path.Combine(Application.streamingAssetsPath, "Videos", fileName);
            if (!File.Exists(fullPath))
            {
                Debug.LogWarning("StoryVideoOverlay: missing video file at " + fullPath);
                return false;
            }

            EnsurePlayer();
            if (player.isPlaying)
            {
                player.Stop();
            }

            activeTitle = title ?? "";
            startedAt = Time.unscaledTime;
            handoffTimer = 0f;
            state = State.Playing;
            player.url = new Uri(fullPath).AbsoluteUri;
            player.Prepare();
            return true;
        }

        public static void Stop()
        {
            if (player != null && player.isPlaying)
            {
                player.Stop();
            }

            if (state == State.Playing)
            {
                BeginHandoff();
            }
            else if (state == State.HandoffStatic)
            {
                FinishHandoff();
            }
        }

        public static void Tick()
        {
            if (state == State.Idle)
            {
                return;
            }

            if (state == State.HandoffStatic)
            {
                handoffTimer += Time.unscaledDeltaTime;
                if (handoffTimer >= HandoffSeconds)
                {
                    FinishHandoff();
                }

                return;
            }

            if (Time.unscaledTime - startedAt < 0.35f)
            {
                return;
            }

            GamepadMenuInput.MenuNav nav = GamepadMenuInput.Read();
            if (Input.GetKeyDown(KeyCode.Escape)
                || Input.GetKeyDown(KeyCode.Space)
                || Input.GetKeyDown(KeyCode.Return)
                || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetMouseButtonDown(0)
                || nav.Cancel
                || nav.Confirm)
            {
                Stop();
            }
        }

        public static void Draw()
        {
            if (state == State.Idle)
            {
                return;
            }

            Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
            int s = TacticalUI.ScaleFor(screen.height);

            Color old = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(screen, TacticalUI.WhiteTexture);
            GUI.color = old;

            Rect frame = new Rect(14f, 14f, screen.width - 28f, screen.height - 28f);
            float pad = 16f * s;
            Rect videoRect = new Rect(frame.x + pad, frame.y + pad, frame.width - 2f * pad, frame.height - 2f * pad);

            if (state == State.HandoffStatic)
            {
                DrawStaticBurst(screen, videoRect);
                TacticalUI.DrawDeviceFrame(frame);
                return;
            }

            if (target != null && player != null && player.isPrepared)
            {
                GUI.DrawTexture(videoRect, target, ScaleMode.ScaleToFit, false);
            }

            if (!CrtScreen.SimplifiedFx)
            {
                TacticalUI.DrawScanlines(screen);
            }

            TacticalUI.DrawDeviceFrame(frame);

            float labelH = 24f * s;
            if (!string.IsNullOrEmpty(activeTitle))
            {
                Color c = TacticalUI.Phosphor;
                c.a = 0.72f;
                GUI.Label(
                    new Rect(frame.x + 20f * s, frame.y + 12f * s, frame.width * 0.6f, labelH),
                    activeTitle,
                    TacticalUI.MakeStyle(1, c, TextAnchor.MiddleLeft));
            }

            float elapsed = Time.unscaledTime - startedAt;
            float hintAlpha = Mathf.Clamp01((elapsed - 2.0f) / 0.8f) * 0.55f;
            if (hintAlpha > 0.01f)
            {
                Color hc = TacticalUI.TextMuted;
                hc.a = hintAlpha;
                GUI.Label(
                    new Rect(frame.xMax - 240f * s, frame.yMax - labelH - 12f * s, 220f * s, labelH),
                    "[ESC / 空白鍵] 跳過",
                    TacticalUI.MakeStyle(1, hc, TextAnchor.MiddleRight));
            }
        }

        static void BeginHandoff()
        {
            state = State.HandoffStatic;
            handoffTimer = 0f;
            if (fxSource != null && staticClip != null)
            {
                fxSource.PlayOneShot(staticClip, 0.22f);
            }
        }

        static void FinishHandoff()
        {
            state = State.Idle;
            closedFrame = Time.frameCount;
            OnPlaybackEnded?.Invoke();
        }

        static void DrawStaticBurst(Rect screen, Rect videoRect)
        {
            if (staticTex == null)
            {
                return;
            }

            float u = Mathf.Repeat(Time.unscaledTime * 11.7f, 1f);
            float v = Mathf.Repeat(Time.unscaledTime * 23.3f, 1f);
            Color old = GUI.color;
            GUI.color = new Color(0.85f, 0.92f, 0.88f, 0.9f);
            GUI.DrawTextureWithTexCoords(videoRect, staticTex, new Rect(u, v, 1f, 1f));
            GUI.color = old;
            if (!CrtScreen.SimplifiedFx)
            {
                TacticalUI.DrawScanlines(screen);
            }
        }

        static void EnsurePlayer()
        {
            if (target == null)
            {
                target = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
                target.Create();
            }

            if (staticTex == null)
            {
                staticTex = BuildStaticTexture();
            }

            if (staticClip == null)
            {
                staticClip = BuildStaticClip();
            }

            if (host == null)
            {
                host = new GameObject("StoryVideoPlayerHost");
                host.hideFlags = HideFlags.HideAndDontSave;
                player = host.AddComponent<VideoPlayer>();
                player.playOnAwake = false;
                player.isLooping = false;
                player.source = VideoSource.Url;
                player.renderMode = VideoRenderMode.RenderTexture;
                player.targetTexture = target;
                player.audioOutputMode = VideoAudioOutputMode.Direct;
                player.prepareCompleted += OnPrepared;
                player.loopPointReached += OnLoopPointReached;
                player.errorReceived += OnErrorReceived;

                fxSource = host.AddComponent<AudioSource>();
                fxSource.playOnAwake = false;
                fxSource.spatialBlend = 0f;
            }
        }

        static Texture2D BuildStaticTexture()
        {
            const int w = 256;
            const int h = 144;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Point;
            Color32[] px = new Color32[w * h];
            System.Random rng = new System.Random(19650412);
            for (int y = 0; y < h; y++)
            {
                bool band = (y % 19) < 3 || (y % 47) == 0;
                for (int x = 0; x < w; x++)
                {
                    int v = rng.Next(10, band ? 225 : 130);
                    byte b = (byte)v;
                    px[y * w + x] = new Color32(b, b, b, 255);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static AudioClip BuildStaticClip()
        {
            const int rate = 44100;
            int samples = Mathf.RoundToInt(rate * HandoffSeconds);
            float[] data = new float[samples];
            System.Random rng = new System.Random(19650413);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = i < 900 ? 1f : (1f - t);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.72f + white * 0.28f;
                float click = i < 650 ? Mathf.Sin(i * 0.22f) * (1f - i / 650f) * 0.8f : 0f;
                data[i] = Mathf.Clamp((lp * 0.55f + click) * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("TapeSwitchStatic", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static void OnPrepared(VideoPlayer vp)
        {
            if (state == State.Playing && vp != null)
            {
                vp.Play();
            }
        }

        static void OnLoopPointReached(VideoPlayer vp)
        {
            Stop();
        }

        static void OnErrorReceived(VideoPlayer vp, string message)
        {
            Debug.LogWarning("StoryVideoOverlay error: " + message);
            FinishHandoff();
        }
    }
}
