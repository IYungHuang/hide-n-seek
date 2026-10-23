using UnityEngine;

namespace HideNSeek
{
    /// <summary>Where each player's half of the screen is: everything alone, left and right for two.</summary>
    public static class SplitScreen
    {
        /// <summary>Camera viewport (0..1, origin bottom-left) for a player.</summary>
        public static Rect ViewportFor(int playerIndex, int playerCount)
        {
            return playerCount <= 1 ? new Rect(0f, 0f, 1f, 1f) : new Rect(playerIndex * 0.5f, 0f, 0.5f, 1f);
        }

        /// <summary>The same area in screen pixels, for drawing a player's HUD (full height, so the y origin does not matter).</summary>
        public static Rect PixelRect(int playerIndex, int playerCount, float screenWidth, float screenHeight)
        {
            Rect view = ViewportFor(playerIndex, playerCount);
            return new Rect(view.x * screenWidth, view.y * screenHeight, view.width * screenWidth, view.height * screenHeight);
        }
    }
}
