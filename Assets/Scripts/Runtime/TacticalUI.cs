using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Reusable styling and drawing utilities for the tactical survival sci-fi UI.
    /// Provides procedural textures, high-contrast palette, and responsive component rendering.
    /// </summary>
    public static class TacticalUI
    {
        private static Font font;
        private static bool fontTried;

        /// <summary>Cubic 11 bitmap font (OFL 1.1). Null if it fails to load; the game then falls back to the default font.</summary>
        public static Font Font
        {
            get
            {
                if (!fontTried)
                {
                    fontTried = true;
                    font = Resources.Load<Font>("Fonts/Cubic11");
                    if (font == null)
                    {
                        Debug.LogWarning("TacticalUI: Fonts/Cubic11 not found; using the default font.");
                    }
                    else if (font.material != null && font.material.mainTexture != null)
                    {
                        font.material.mainTexture.filterMode = FilterMode.Point;
                    }
                }
                return font;
            }
        }

        /// <summary>The bitmap font's native size is 11 px; every text size is a whole multiple of it.</summary>
        public const int BaseFontSize = 11;

        /// <summary>Filled and empty cells of a character bar.</summary>
        public const string FilledCell = "■";
        public const string EmptyCell = "□";

        /// <summary>Maps a pre-terminal pixel size to a whole number of font units, then to the screen-scaled bitmap size.</summary>
        public static int LegacyFontSize(int legacyPixels)
        {
            int units = legacyPixels <= 14 ? 1 : legacyPixels <= 26 ? 2 : legacyPixels <= 40 ? 3 : 4;
            return UnitSize(units) * Scale;
        }

        public static int UnitSize(int units)
        {
            return BaseFontSize * Mathf.Max(1, units);
        }

        /// <summary>Whole-number screen scale (1 at 720p, 2 at 1440p) so the bitmap stays crisp.</summary>
        public static int Scale
        {
            get { return ScaleFor(Screen.height); }
        }

        /// <summary>The same whole-number scale for a given pixel height (a player's half has the screen's height).</summary>
        public static int ScaleFor(float pixelHeight)
        {
            return Mathf.Max(1, Mathf.RoundToInt(pixelHeight / 720f));
        }

        public static GUIStyle MakeStyle(int units, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var result = new GUIStyle()
            {
                font = Font,
                fontSize = UnitSize(units) * Scale,
                fontStyle = style,
                alignment = anchor,
                clipping = TextClipping.Overflow,
                wordWrap = false
            };
            result.normal.textColor = color;
            return result;
        }

        // 1965 P4 cold monochrome silver-gelatin CCTV monitor palette: crisp cold silver-white OSD,
        // cool slate ash for secondary labels, muted tungsten crimson for REC/danger, restrained amber for notices.
        public static readonly Color Phosphor = new Color(0.84f, 0.88f, 0.90f, 1.0f);
        public static readonly Color PhosphorDim = new Color(0.42f, 0.47f, 0.50f, 1.0f);
        public static readonly Color Danger = new Color(0.84f, 0.20f, 0.16f, 1.0f);
        public static readonly Color Notice = new Color(0.86f, 0.72f, 0.34f, 1.0f);

        public static readonly Color BgDark = new Color(0.014f, 0.018f, 0.022f, 0.72f);
        public static readonly Color BgCard = new Color(0.024f, 0.030f, 0.036f, 0.78f);
        public static readonly Color BgCardHover = new Color(0.07f, 0.09f, 0.11f, 0.88f);
        public static readonly Color BorderSubtle = PhosphorDim;
        public static readonly Color BorderActive = Phosphor;

        public static readonly Color CyanAccent = Phosphor;
        public static readonly Color GreenAccent = Phosphor;
        public static readonly Color AmberAccent = Notice;
        public static readonly Color RedAccent = Danger;
        public static readonly Color GoldAccent = Phosphor;
        public static readonly Color TextWhite = new Color(0.80f, 1.0f, 0.92f, 1.0f);
        public static readonly Color TextMuted = new Color(0.40f, 0.66f, 0.57f, 1.0f);

        private static Texture2D whiteTexture;
        private static Texture2D buttonNormalTex;
        private static Texture2D buttonHoverTex;
        private static Texture2D buttonActiveTex;

        public static Texture2D WhiteTexture
        {
            get
            {
                if (whiteTexture == null)
                {
                    whiteTexture = new Texture2D(1, 1);
                    whiteTexture.SetPixel(0, 0, Color.white);
                    whiteTexture.Apply();
                }
                return whiteTexture;
            }
        }

        private static Texture2D scanlineTexture;

        /// <summary>1×2 dark/clear rows, point-sampled and tiled; built once so OnGUI never allocates.</summary>
        public static Texture2D ScanlineTex
        {
            get
            {
                if (scanlineTexture == null)
                {
                    scanlineTexture = new Texture2D(1, 2, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Point,
                        wrapMode = TextureWrapMode.Repeat
                    };
                    scanlineTexture.SetPixel(0, 0, Color.black);
                    scanlineTexture.SetPixel(0, 1, new Color(0f, 0f, 0f, 0f));
                    scanlineTexture.Apply();
                }
                return scanlineTexture;
            }
        }

        public static readonly Color ChromeOuter = new Color(0.02f, 0.025f, 0.03f, 0.9f);
        public static readonly Color ChromeInner = new Color(0.30f, 0.38f, 0.44f, 0.55f);
        public static readonly Color ChromeText = new Color(0.62f, 0.86f, 0.80f, 0.85f);

        /// <summary>A faint dark line on every other row over <paramref name="rect"/>, so the HUD sits inside the tube.</summary>
        public static void DrawScanlines(Rect rect, float alpha = 0.035f)
        {
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTextureWithTexCoords(rect, ScanlineTex, new Rect(0f, 0f, 1f, rect.height * 0.5f));
            GUI.color = old;
        }

        /// <summary>
        /// The machine body around one screen: a dark outer line, a pale inner line, folded corners and a row of
        /// decorative keys along the bottom. Shared by each player's half and the full-screen menu.
        /// </summary>
        public static void DrawDeviceFrame(Rect rect)
        {
            Color old = GUI.color;
            Texture2D white = WhiteTexture;

            GUI.color = ChromeOuter;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), white);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), white);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), white);
            GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), white);

            GUI.color = ChromeInner;
            Rect inner = new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f);
            GUI.DrawTexture(new Rect(inner.x, inner.y, inner.width, 1f), white);
            GUI.DrawTexture(new Rect(inner.x, inner.yMax - 1f, inner.width, 1f), white);
            GUI.DrawTexture(new Rect(inner.x, inner.y, 1f, inner.height), white);
            GUI.DrawTexture(new Rect(inner.xMax - 1f, inner.y, 1f, inner.height), white);

            const float fold = 12f;
            GUI.DrawTexture(new Rect(inner.x, inner.y, fold, 3f), white);
            GUI.DrawTexture(new Rect(inner.x, inner.y, 3f, fold), white);
            GUI.DrawTexture(new Rect(inner.xMax - fold, inner.y, fold, 3f), white);
            GUI.DrawTexture(new Rect(inner.xMax - 3f, inner.y, 3f, fold), white);
            GUI.DrawTexture(new Rect(inner.x, inner.yMax - 3f, fold, 3f), white);
            GUI.DrawTexture(new Rect(inner.x, inner.yMax - fold, 3f, fold), white);
            GUI.DrawTexture(new Rect(inner.xMax - fold, inner.yMax - 3f, fold, 3f), white);
            GUI.DrawTexture(new Rect(inner.xMax - 3f, inner.yMax - fold, 3f, fold), white);

            const float keyW = 22f;
            const float keyGap = 10f;
            float keysW = keyW * 4f + keyGap * 3f;
            float keyX = rect.center.x - keysW * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                GUI.DrawTexture(new Rect(keyX + i * (keyW + keyGap), rect.yMax - 8f, keyW, 2f), white);
            }

            GUI.color = old;
        }

        /// <summary>A small red square standing in for the recording dot; lit or dark.</summary>
        public static void DrawRecDot(Rect rect, bool lit)
        {
            Color old = GUI.color;
            GUI.color = lit ? RedAccent : new Color(0.25f, 0.06f, 0.06f, 0.8f);
            GUI.DrawTexture(rect, WhiteTexture);
            GUI.color = old;
        }

        /// <summary>Rising signal bars, <paramref name="lit"/> of <paramref name="total"/> filled.</summary>
        public static void DrawSignalBars(Rect rect, int lit, int total)
        {
            Color old = GUI.color;
            float step = rect.width / total;
            float barW = step * 0.6f;
            for (int i = 0; i < total; i++)
            {
                float barH = rect.height * (i + 1f) / total;
                GUI.color = i < lit ? ChromeText : new Color(ChromeText.r, ChromeText.g, ChromeText.b, 0.2f);
                GUI.DrawTexture(new Rect(rect.x + i * step, rect.yMax - barH, barW, barH), WhiteTexture);
            }
            GUI.color = old;
        }

        public static Texture2D ButtonNormalTex
        {
            get
            {
                if (buttonNormalTex == null)
                {
                    buttonNormalTex = MakeButtonTexture(new Color(0.02f, 0.09f, 0.07f, 0.94f), BorderSubtle);
                }
                return buttonNormalTex;
            }
        }

        public static Texture2D ButtonHoverTex
        {
            get
            {
                if (buttonHoverTex == null)
                {
                    buttonHoverTex = MakeButtonTexture(new Color(0.05f, 0.18f, 0.14f, 0.98f), Phosphor);
                }
                return buttonHoverTex;
            }
        }

        public static Texture2D ButtonActiveTex
        {
            get
            {
                if (buttonActiveTex == null)
                {
                    buttonActiveTex = MakeButtonTexture(new Color(0.10f, 0.32f, 0.24f, 0.98f), Phosphor);
                }
                return buttonActiveTex;
            }
        }

        private static Texture2D MakeButtonTexture(Color fill, Color border)
        {
            int size = 16;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isBorder = (x <= 1 || x >= size - 2 || y <= 1 || y >= size - 2);
                    tex.SetPixel(x, y, isBorder ? border : fill);
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// A flat translucent panel with a one-pixel single-colour frame. <paramref name="borderWidth"/> is kept for
        /// existing callers and ignored: the terminal has one line weight.
        /// </summary>
        public static void DrawGlassPanel(Rect rect, Color bg, Color border, float borderWidth = 1f)
        {
            Color old = GUI.color;
            GUI.color = bg;
            GUI.DrawTexture(rect, WhiteTexture);

            GUI.color = border;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 1f), WhiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), WhiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 1f, rect.height), WhiteTexture);
            GUI.DrawTexture(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), WhiteTexture);
            GUI.color = old;
        }

        /// <summary>
        /// Draws a compact tactical badge with text and colored outline.
        /// </summary>
        public static void DrawBadge(Rect rect, string text, Color textColor, Color bgColor, Color borderColor, GUIStyle style)
        {
            DrawGlassPanel(rect, bgColor, borderColor, 1.5f);
            Color old = style.normal.textColor;
            style.normal.textColor = textColor;
            GUI.Label(rect, text, style);
            style.normal.textColor = old;
        }

        private static GUIStyle barStyle;

        /// <summary>A bar of cells drawn with the bitmap font: filled cells in <paramref name="color"/>, empty ones dim.</summary>
        public static void DrawBar(Rect rect, float ratio, Color color, int cells = 10)
        {
            if (cells <= 0) return;
            if (barStyle == null)
            {
                barStyle = new GUIStyle { richText = true, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow, wordWrap = false };
            }
            barStyle.font = Font;
            int units = Mathf.Max(1, Mathf.FloorToInt(rect.height / (BaseFontSize * Scale)));
            barStyle.fontSize = UnitSize(units) * Scale;

            int filledCount = float.IsNaN(ratio) ? 0 : Mathf.RoundToInt(Mathf.Clamp01(ratio) * cells);
            var sb = new System.Text.StringBuilder();
            sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(color)).Append('>');
            for (int i = 0; i < filledCount; i++) sb.Append(FilledCell);
            sb.Append("</color><color=#").Append(ColorUtility.ToHtmlStringRGB(PhosphorDim)).Append('>');
            for (int i = filledCount; i < cells; i++) sb.Append(EmptyCell);
            sb.Append("</color>");
            GUI.Label(rect, sb.ToString(), barStyle);
        }

        /// <summary>One cell per hit point.</summary>
        public static void DrawHealthPips(Rect rect, int currentHp, int maxHp, Color? filledColor = null, Color? filledBorder = null)
        {
            if (maxHp <= 0) return;
            DrawBar(rect, (float)currentHp / maxHp, filledColor ?? Phosphor, maxHp);
        }

        /// <summary>Phosphor normally, amber at half or below, a pulsing red in the critical zone.</summary>
        public static void DrawHealthBar(Rect rect, float ratio, bool critical, int cells = 10)
        {
            Color fill = Phosphor;
            if (critical)
            {
                float pulse = Mathf.Sin(Time.unscaledTime * 8f) * 0.5f + 0.5f;
                fill = Color.Lerp(new Color(Danger.r * 0.6f, Danger.g * 0.6f, Danger.b * 0.6f, 1f), Danger, pulse);
            }
            else if (ratio <= 0.5f)
            {
                fill = Notice;
            }

            DrawBar(rect, ratio, fill, cells);
        }

        public static void DrawProgressBar(Rect rect, float ratio, Color fillColor, Color? bgColor = null)
        {
            DrawBar(rect, ratio, fillColor);
        }
    }
}
