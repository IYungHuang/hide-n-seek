using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Legacy Input Manager keyboard and mouse: WASD run, Ctrl walk, Shift sprint, mouse look, Space jump, C crouch (slide while sprinting), Q/E lean.</summary>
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
                Walk = Input.GetKey(KeyCode.LeftControl),
                Peek = Input.GetKey(KeyCode.E),
                Sprint = Input.GetKey(KeyCode.LeftShift),
                Jump = Input.GetKeyDown(KeyCode.Space),
                Crouch = Input.GetKeyDown(KeyCode.C),
                LeanLeft = Input.GetKey(KeyCode.Q),
                LeanRight = Input.GetKey(KeyCode.E),
                Interact = Input.GetKey(KeyCode.E),
                UseItem = Input.GetKeyDown(KeyCode.F)
            };
        }
    }
}
