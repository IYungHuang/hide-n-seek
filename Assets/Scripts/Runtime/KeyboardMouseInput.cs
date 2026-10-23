using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Legacy Input Manager keyboard and mouse: WASD, mouse look, Shift sprint, Space jump.</summary>
    public sealed class KeyboardMouseInput : IPlayerInput
    {
        public PlayerInputFrame Read()
        {
            return new PlayerInputFrame
            {
                MoveX = Input.GetAxisRaw("Horizontal"),
                MoveY = Input.GetAxisRaw("Vertical"),
                LookX = Input.GetAxis("Mouse X"),
                LookY = Input.GetAxis("Mouse Y"),
                Sprint = Input.GetKey(KeyCode.LeftShift),
                Jump = Input.GetKeyDown(KeyCode.Space)
            };
        }
    }
}
