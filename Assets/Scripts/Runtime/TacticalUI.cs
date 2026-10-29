using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Reusable styling and drawing utilities for the tactical survival sci-fi UI.
    /// Provides procedural textures, high-contrast palette, and responsive component rendering.
    /// </summary>
    public static class TacticalUI
    {
        // Tactical Sci-Fi Color Palette
        public static readonly Color BgDark = new Color(0.04f, 0.06f, 0.09f, 0.94f);
        public static readonly Color BgCard = new Color(0.08f, 0.11f, 0.16f, 0.95f);
        public static readonly Color BgCardHover = new Color(0.13f, 0.18f, 0.26f, 0.98f);
        public static readonly Color BorderSubtle = new Color(0.24f, 0.34f, 0.46f, 0.75f);
        public static readonly Color BorderActive = new Color(0.0f, 0.88f, 1.0f, 0.95f);

        public static readonly Color CyanAccent = new Color(0.0f, 0.92f, 1.0f, 1.0f);
        public static readonly Color GreenAccent = new Color(0.2f, 0.96f, 0.48f, 1.0f);
        public static readonly Color AmberAccent = new Color(1.0f, 0.78f, 0.18f, 1.0f);
        public static readonly Color RedAccent = new Color(1.0f, 0.28f, 0.24f, 1.0f);
        public static readonly Color GoldAccent = new Color(1.0f, 0.88f, 0.38f, 1.0f);
        public static readonly Color TextWhite = new Color(0.96f, 0.98f, 1.0f, 1.0f);
        public static readonly Color TextMuted = new Color(0.72f, 0.78f, 0.86f, 1.0f);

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

        public static Texture2D ButtonNormalTex
        {
            get
            {
                if (buttonNormalTex == null)
                {
                    buttonNormalTex = MakeButtonTexture(new Color(0.10f, 0.14f, 0.20f, 0.94f), BorderSubtle);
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
                    buttonHoverTex = MakeButtonTexture(new Color(0.15f, 0.24f, 0.35f, 0.98f), CyanAccent);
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
                    buttonActiveTex = MakeButtonTexture(new Color(0.04f, 0.35f, 0.45f, 0.98f), GreenAccent);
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
        /// Draws a styled high-tech semi-transparent glass panel with border.
        /// </summary>
        public static void DrawGlassPanel(Rect rect, Color bg, Color border, float borderWidth = 1.5f)
        {
            Color old = GUI.color;

            // Background Fill
            GUI.color = bg;
            GUI.DrawTexture(rect, WhiteTexture);

            // Border Lines (Top, Bottom, Left, Right)
            GUI.color = border;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, borderWidth), WhiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - borderWidth, rect.width, borderWidth), WhiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, borderWidth, rect.height), WhiteTexture);
            GUI.DrawTexture(new Rect(rect.xMax - borderWidth, rect.y, borderWidth, rect.height), WhiteTexture);

            // Corner Accents
            float cornerLen = Mathf.Min(12f, rect.height * 0.25f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, cornerLen, borderWidth * 2.5f), WhiteTexture);
            GUI.DrawTexture(new Rect(rect.xMax - cornerLen, rect.y, cornerLen, borderWidth * 2.5f), WhiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - borderWidth * 2.5f, cornerLen, borderWidth * 2.5f), WhiteTexture);
            GUI.DrawTexture(new Rect(rect.xMax - cornerLen, rect.yMax - borderWidth * 2.5f, cornerLen, borderWidth * 2.5f), WhiteTexture);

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

        /// <summary>
        /// Draws a high-contrast segmented health display.
        /// </summary>
        public static void DrawHealthPips(Rect rect, int currentHp, int maxHp, Color? filledColor = null, Color? filledBorder = null)
        {
            if (maxHp <= 0) return;

            float spacing = 6f;
            float totalSpacing = spacing * (maxHp - 1);
            float pipWidth = (rect.width - totalSpacing) / maxHp;

            Color activeFill = filledColor ?? GreenAccent;
            Color activeBorder = filledBorder ?? new Color(0.4f, 1f, 0.6f, 0.95f);

            for (int i = 0; i < maxHp; i++)
            {
                Rect pipRect = new Rect(rect.x + i * (pipWidth + spacing), rect.y, pipWidth, rect.height);
                bool filled = i < currentHp;

                Color fill = filled ? activeFill : new Color(0.10f, 0.12f, 0.16f, 0.85f);
                Color border = filled ? activeBorder : new Color(0.24f, 0.28f, 0.36f, 0.65f);

                DrawGlassPanel(pipRect, fill, border, 1.5f);
            }
        }

        /// <summary>
        /// Continuous health bar: green, amber at half or below, pulsing red in the critical zone.
        /// </summary>
        public static void DrawHealthBar(Rect rect, float ratio, bool critical)
        {
            Color fill = GreenAccent;
            if (critical)
            {
                float pulse = Mathf.Sin(Time.unscaledTime * 8f) * 0.5f + 0.5f;
                fill = Color.Lerp(new Color(RedAccent.r * 0.6f, RedAccent.g * 0.6f, RedAccent.b * 0.6f, 1f), RedAccent, pulse);
            }
            else if (ratio <= 0.5f)
            {
                fill = AmberAccent;
            }

            DrawProgressBar(rect, ratio, fill);
        }

        /// <summary>
        /// Draws a smooth horizontal progress bar with subtle background and glow fill.
        /// </summary>
        public static void DrawProgressBar(Rect rect, float ratio, Color fillColor, Color? bgColor = null)
        {
            ratio = Mathf.Clamp01(ratio);
            Color bg = bgColor ?? new Color(0.08f, 0.10f, 0.14f, 0.88f);
            DrawGlassPanel(rect, bg, BorderSubtle, 1.2f);

            if (ratio > 0.001f)
            {
                Rect fillRect = new Rect(rect.x + 2f, rect.y + 2f, (rect.width - 4f) * ratio, rect.height - 4f);
                Color old = GUI.color;
                GUI.color = fillColor;
                GUI.DrawTexture(fillRect, WhiteTexture);
                GUI.color = old;
            }
        }
    }
}
