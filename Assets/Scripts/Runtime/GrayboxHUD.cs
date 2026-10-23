using UnityEngine;

namespace HideNSeek
{
    public class GrayboxHUD : MonoBehaviour
    {
        public PlayerHealth Health;
        public PlayerPressure Pressure;
        public PlayerStamina Stamina;
        public GrayboxGame Game;

        private GUIStyle labelStyle;
        private GUIStyle smallStyle;
        private GUIStyle warningStyle;
        private GUIStyle messageStyle;
        private GUIStyle pauseTitleStyle;
        private GUIStyle pauseTextStyle;

        private void EnsureStyles()
        {
            if (labelStyle != null)
            {
                return;
            }

            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                normal = { textColor = Color.white }
            };

            smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                normal = { textColor = new Color(0.75f, 0.8f, 0.9f) }
            };

            warningStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 0.3f, 0.2f) }
            };

            messageStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };

            pauseTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 48,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };

            pauseTextStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.8f, 0.85f, 0.95f) }
            };
        }

        private void OnGUI()
        {
            if (Health == null || Pressure == null || Game == null)
            {
                return;
            }

            EnsureStyles();

            if (Time.time - Health.LastDamageTime < 0.25f)
            {
                Color oldColor = GUI.color;
                GUI.color = new Color(1f, 0.1f, 0.1f, 0.18f);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = oldColor;
            }

            GUI.Box(new Rect(16f, 16f, 360f, 214f), GUIContent.none);

            string hearts = new string('■', Health.CurrentHealth) +
                            new string('□', Mathf.Max(0, Health.MaxHealth - Health.CurrentHealth));
            GUI.Label(new Rect(28f, 24f, 330f, 28f), "HP  " + hearts, labelStyle);

            Room room = Pressure.CurrentRoom;
            string roomLabel = room != null ? "Room " + room.Coord.x + "," + room.Coord.y : "Doorway / threshold";
            float time = Pressure.CurrentRoomTime;
            GUI.Label(
                new Rect(28f, 56f, 330f, 28f),
                roomLabel + "   " + time.ToString("0.0") + "s / " + Pressure.SafeSeconds.ToString("0") + "s",
                labelStyle
            );

            float ratio = Mathf.Clamp01(time / Mathf.Max(0.01f, Pressure.SafeSeconds));
            Color oldBarColor = GUI.color;
            if (ratio < 0.6f)
            {
                GUI.color = new Color(0.2f, 0.9f, 0.45f);
            }
            else if (ratio < 1f)
            {
                GUI.color = new Color(1f, 0.8f, 0.2f);
            }
            else
            {
                GUI.color = new Color(1f, 0.2f, 0.15f);
            }

            GUI.DrawTexture(new Rect(28f, 96f, 320f * ratio, 18f), Texture2D.whiteTexture);
            GUI.color = oldBarColor;

            DrawStamina();

            GUI.Label(new Rect(28f, 156f, 330f, 22f), "WASD run · Ctrl walk · Shift sprint · Space jump", smallStyle);
            GUI.Label(new Rect(28f, 174f, 330f, 22f), "E peek at door · Esc pause · R reset", smallStyle);
            int oniCount = Game.Onis != null ? Game.Onis.Count : 0;
            if (oniCount == 0 && Game.Oni != null)
            {
                oniCount = 1;
            }

            string soundLabel = "Oni x" + oniCount + " · " +
                (GrayboxAudio.Instance != null && GrayboxAudio.Instance.Muted
                    ? "M sound OFF"
                    : "M sound ON");
            GUI.Label(new Rect(28f, 192f, 330f, 22f), soundLabel, smallStyle);

            if (Pressure.IsOverstay)
            {
                GUI.Label(
                    new Rect(Screen.width * 0.5f - 220f, Screen.height - 130f, 440f, 44f),
                    "MOVE — SPIKES ACTIVE",
                    warningStyle
                );
            }

            if (!string.IsNullOrEmpty(Game.Message))
            {
                GUI.Label(
                    new Rect(Screen.width * 0.5f - 320f, 40f, 640f, 50f),
                    Game.Message,
                    messageStyle
                );
            }

            if (Game.IsPaused)
            {
                DrawPauseOverlay();
                return;
            }

            Color oldCrosshair = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.7f);
            GUI.DrawTexture(new Rect(Screen.width * 0.5f - 1f, Screen.height * 0.5f - 1f, 2f, 2f), Texture2D.whiteTexture);
            GUI.color = oldCrosshair;
        }

        private void DrawStamina()
        {
            if (Stamina == null || Stamina.Pool == null)
            {
                return;
            }

            float ratio = Mathf.Clamp01(Stamina.Pool.Ratio);
            int injuries = Stamina.InjuryCount;
            string label = "STA  " + Mathf.CeilToInt(Stamina.Pool.Current);
            if (injuries > 0)
            {
                label += "   Injury x" + injuries;
            }

            GUI.Label(new Rect(28f, 114f, 330f, 22f), label, smallStyle);

            Color oldColor = GUI.color;
            GUI.color = new Color(0.1f, 0.1f, 0.12f, 0.9f);
            GUI.DrawTexture(new Rect(28f, 136f, 320f, 12f), Texture2D.whiteTexture);
            GUI.color = injuries > 0 ? new Color(0.9f, 0.45f, 0.25f) : new Color(0.3f, 0.65f, 1f);
            GUI.DrawTexture(new Rect(28f, 136f, 320f * ratio, 12f), Texture2D.whiteTexture);
            GUI.color = oldColor;
        }

        private void DrawPauseOverlay()
        {
            Color oldColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = oldColor;

            float centerX = Screen.width * 0.5f;
            float centerY = Screen.height * 0.5f;

            GUI.Label(new Rect(centerX - 250f, centerY - 150f, 500f, 64f), "PAUSED", pauseTitleStyle);
            GUI.Label(
                new Rect(centerX - 300f, centerY - 78f, 600f, 30f),
                "Mouse unlocked. The game is paused.",
                pauseTextStyle
            );

            if (GUI.Button(new Rect(centerX - 160f, centerY - 20f, 140f, 42f), "Resume (Esc)"))
            {
                Game.TogglePause();
            }

            if (GUI.Button(new Rect(centerX + 20f, centerY - 20f, 140f, 42f), "Quit (Q)"))
            {
                Game.QuitGame();
            }

            GUI.Label(
                new Rect(centerX - 300f, centerY + 40f, 600f, 30f),
                "Esc resume · Q quit · R restart",
                pauseTextStyle
            );
        }
    }
}
