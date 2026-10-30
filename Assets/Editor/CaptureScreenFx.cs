using System.IO;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>
    /// Saves the Game view (image effect and HUD together) while playing, for comparing the menu, the map preview and
    /// the game by eye. Writes under <c>Logs/ScreenFx</c>, which is git-ignored, never into <c>Assets/</c>.
    /// </summary>
    public static class CaptureScreenFx
    {
        private const string Folder = "Logs/ScreenFx";

        [MenuItem("Hide-N-Seek/Capture Screen FX (Play Mode)")]
        public static void Capture()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[CaptureScreenFx] Enter Play Mode first, then pick the menu, map preview or game and capture.");
                return;
            }

            GrayboxGame game = GrayboxGame.Instance;
            string phase = game != null ? game.Flow.Phase.ToString() : "Unknown";
            string fx = Core.CrtScreen.SimplifiedFx ? "simple" : "full";
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, phase + "-" + fx + "-" + System.DateTime.Now.ToString("HHmmss") + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[CaptureScreenFx] Saved " + Path.GetFullPath(path));
        }
    }
}
