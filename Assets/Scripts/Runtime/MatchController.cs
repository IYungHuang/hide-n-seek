using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>The screens around a match: choose one or two players, look over the map and ready up, and the coop result. Rules live in <see cref="MatchFlow"/>.</summary>
    public class MatchController : MonoBehaviour
    {
        public GrayboxGame Game;

        /// <summary>Something the players should know right now, e.g. that player two needs a gamepad.</summary>
        public string Hint { get; private set; } = "";

        private GUIStyle titleStyle;
        private GUIStyle textStyle;
        private GUIStyle intelStyle;

        private void Update()
        {
            if (Game == null)
            {
                return;
            }

            MatchPhase phase = Game.Flow.Phase;
            Hint = "";
            if (phase != MatchPhase.Playing && !Game.IsPaused)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (Input.GetKeyDown(KeyCode.Escape) && (phase == MatchPhase.MapPreview || phase == MatchPhase.Over))
            {
                Game.BackToMenu();
                return;
            }

            switch (phase)
            {
                case MatchPhase.ModeSelect:
                    if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
                    {
                        Game.SelectPlayers(1);
                    }
                    else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
                    {
                        Game.SelectPlayers(2);
                    }

                    break;
                case MatchPhase.MapPreview:
                    UpdatePreview();
                    break;
                case MatchPhase.Over:
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || PadPressedReady())
                    {
                        Game.ResetRound();
                    }

                    break;
            }
        }

        private PadSlotInput SecondPad => Game.Players.Count > 1 ? Game.Players[1].Controller.InputSource as PadSlotInput : null;

        private bool PadPressedReady()
        {
            PadSlotInput pad = SecondPad;
            return pad != null && pad.ReadyPressed();
        }

        private void UpdatePreview()
        {
            MapView map = Game.Preview;
            if (Input.GetMouseButton(0))
            {
                map.Rotate(Input.GetAxis("Mouse X") * 3f);
            }

            float arrows = (Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            map.Rotate(arrows * 60f * Time.unscaledDeltaTime);
            map.Zoom(Input.mouseScrollDelta.y * 0.1f);

            PadSlotInput pad = SecondPad;
            if (pad != null && pad.Pad != null)
            {
                PlayerInputFrame look = pad.Read();
                map.Rotate(look.LookX * 2f);
                map.Zoom(look.LookY * 0.02f);
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                Game.SetReady(0, !Game.Flow.ReadyOf(0));
            }

            if (Game.Flow.PlayerCount > 1)
            {
                if (pad != null && pad.ReadyPressed())
                {
                    Game.SetReady(1, !Game.Flow.ReadyOf(1));
                }

                if (pad == null || pad.Pad == null)
                {
                    Hint = "Connect a gamepad for player 2 (PS DualSense).";
                }
            }
        }

        private void EnsureStyles()
        {
            if (titleStyle != null)
            {
                return;
            }

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 32,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                normal = { textColor = Color.white }
            };
            textStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.85f, 0.9f, 1f) }
            };

            intelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.35f, 0.85f, 0.95f) },
                richText = true
            };
        }

        private void OnGUI()
        {
            if (Game == null)
            {
                return;
            }

            EnsureStyles();
            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

            switch (Game.Flow.Phase)
            {
                case MatchPhase.ModeSelect:
                    GUI.Label(new Rect(cx - 300f, 24f, 600f, 60f), "HIDE-N-SEEK", titleStyle);

                    // The menu sits in a strip along the bottom so the maze behind it stays visible.
                    float strip = Screen.height - 150f;
                    GUI.Box(new Rect(0f, strip, Screen.width, 150f), GUIContent.none);
                    if (GUI.Button(new Rect(cx - 180f, strip + 20f, 170f, 56f), "1 Player (1)"))
                    {
                        Game.SelectPlayers(1);
                    }

                    if (GUI.Button(new Rect(cx + 10f, strip + 20f, 170f, 56f), "2 Players (2)"))
                    {
                        Game.SelectPlayers(2);
                    }

                    GUI.Label(new Rect(cx - 300f, strip + 90f, 600f, 30f), "2 players: keyboard + mouse, and a gamepad", textStyle);
                    break;
                case MatchPhase.MapPreview:
                    DrawPreview(cx);
                    break;
                case MatchPhase.Over:
                    GUI.Label(new Rect(cx - 360f, cy - 40f, 720f, 60f), Game.Message, titleStyle);
                    if (GUI.Button(new Rect(cx - 100f, cy + 40f, 200f, 44f), "Play again (Enter / X)"))
                    {
                        Game.ResetRound();
                    }

                    break;
            }
        }

        private void DrawPreview(float cx)
        {
            GUI.Label(new Rect(cx - 400f, 16f, 800f, 50f), "The maze — look around, then get ready", titleStyle);
            GUI.Label(new Rect(cx - 400f, 65f, 800f, 26f), "Drag mouse: turn · scroll: zoom · Esc: back", textStyle);

            var intel = Game.Run?.Intel;
            string exitTag = (intel != null && intel.RevealExit) ? "<color=#55ff88>[出口: 已定位]</color>" : "<color=#888888>[出口: 未知]</color>";
            string pickupTag = (intel != null && intel.RevealPickups) ? "<color=#ffdd44>[物資: 已標記]</color>" : "<color=#888888>[物資: 未知]</color>";
            string oniTag = (intel != null && intel.RevealOnis) ? "<color=#ff5555>[魔王熱源: 已掌握]</color>" : "<color=#888888>[魔王熱源: 未知]</color>";
            GUI.Label(new Rect(cx - 450f, 95f, 900f, 26f), $"戰術情報 (Tactical Recon):  {exitTag}    {pickupTag}    {oniTag}", intelStyle);

            float y = Screen.height - 150f;
            for (int i = 0; i < Game.Flow.PlayerCount; i++)
            {
                bool ready = Game.Flow.ReadyOf(i);
                string label = "P" + (i + 1) + (ready ? "  READY" : "  not ready") + (i == 0 ? "  (Enter)" : "  (X)");
                GUI.Label(new Rect(cx - 400f, y + i * 30f, 800f, 28f), label, textStyle);
            }

            if (GUI.Button(new Rect(cx - 100f, Screen.height - 80f, 200f, 44f), Game.Flow.ReadyOf(0) ? "Not ready" : "Ready (Enter)"))
            {
                Game.SetReady(0, !Game.Flow.ReadyOf(0));
            }

            if (!string.IsNullOrEmpty(Hint))
            {
                GUI.Label(new Rect(cx - 400f, Screen.height - 110f, 800f, 28f), Hint, textStyle);
            }
        }
    }
}
