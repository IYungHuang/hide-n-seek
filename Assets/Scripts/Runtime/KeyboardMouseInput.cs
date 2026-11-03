using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Legacy Input Manager keyboard and mouse: WASD run, Ctrl walk, Shift sprint, mouse look, Space jump, C crouch (slide while sprinting), Q/E lean.</summary>
    public sealed class KeyboardMouseInput : IPlayerInput
    {
        public PlayerInputFrame Read()
        {
            int select = 0;
            if (Input.GetKeyDown(KeyCode.Alpha1)) select = 1;
            else if (Input.GetKeyDown(KeyCode.Alpha2)) select = 2;
            else if (Input.GetKeyDown(KeyCode.Alpha3)) select = 3;
            else if (Input.GetKeyDown(KeyCode.Alpha4)) select = 4;

            int cycle = 0;
            float scroll = Input.mouseScrollDelta.y;
            if (scroll > 0.1f) cycle = -1;
            else if (scroll < -0.1f) cycle = 1;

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
                ViewStatus = Input.GetKey(KeyCode.Tab),
                UseItem = Input.GetKeyDown(KeyCode.F),
                UseItemHeld = Input.GetKey(KeyCode.F),
                GripHeld = Input.GetMouseButton(1) || Input.GetKey(KeyCode.G),
                SelectSlot = select,
                CycleSlot = cycle
            };
        }
    }
}
