using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Keeps one coherent picture on screen at a time and hands the CRT tube between the menu, the map, and the players (B-024).
    /// The image effect itself lives on each camera; this only decides which camera is active and when the picture re-locks.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class CrtScreenDirector : MonoBehaviour
    {
        public GrayboxGame Game;
        public Camera MenuCamera;
        public MapView Preview;

        private MatchPhase phase;
        private bool started;

        private void Start()
        {
            if (Game == null)
            {
                Game = GrayboxGame.Instance;
            }
            if (Game != null && Preview == null)
            {
                Preview = Game.Preview;
            }
            if (Game != null && MenuCamera == null)
            {
                MenuCamera = Game.MenuCamera;
            }

            phase = Game != null ? Game.Flow.Phase : MatchPhase.ModeSelect;
            started = true;
            Apply(phase, true);
        }

        private void Update()
        {
            if (!started || Game == null)
            {
                return;
            }

            MatchPhase next = Game.Flow.Phase;
            if (next == phase)
            {
                return;
            }

            Apply(next, false);
            phase = next;
        }

        private void Apply(MatchPhase next, bool initial)
        {
            bool showMenuCctv = next == MatchPhase.ModeSelect
                || (next == MatchPhase.MapPreview && !GrayboxGame.RevealMapInPreview);
            if (MenuCamera != null)
            {
                MenuCamera.enabled = showMenuCctv;
            }

            if (showMenuCctv)
            {
                if (Preview != null && Preview.Camera != null)
                {
                    Preview.Camera.enabled = false;
                }
                CrtScreen screen = ScreenOf(MenuCamera);
                if (screen != null && next == MatchPhase.ModeSelect)
                {
                    screen.WarmUp();
                }
                return;
            }

            if (next == MatchPhase.MapPreview)
            {
                if (Preview != null && Preview.Camera != null)
                {
                    Preview.Camera.enabled = true;
                }
                CrtScreen screen = Preview != null && Preview.Camera != null ? ScreenOf(Preview.Camera) : null;
                if (screen != null)
                {
                    screen.SwitchIn();
                }
            }
        }

        private static CrtScreen ScreenOf(Camera camera)
        {
            if (camera == null)
            {
                return null;
            }

            RetroIndustrialCameraEffect effect = camera.GetComponent<RetroIndustrialCameraEffect>();
            return effect != null ? effect.Screen : null;
        }
    }
}
