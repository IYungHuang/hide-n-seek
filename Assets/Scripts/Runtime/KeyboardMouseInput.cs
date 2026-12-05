using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Legacy Input Manager keyboard and mouse: WASD run, Ctrl walk, Shift sprint, mouse look, Space jump, C crouch (slide while sprinting), Q/E lean.</summary>
    public sealed class KeyboardMouseInput : IPlayerInput
    {
        public bool AllowGamepad;
        private PadSlotInput pad;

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

            PlayerInputFrame kb = new PlayerInputFrame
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
                WallHug = Input.GetKeyDown(KeyCode.V),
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

            if (!AllowGamepad)
            {
                return kb;
            }

            pad ??= new PadSlotInput();
            PlayerInputFrame g = pad.Read();
            return new PlayerInputFrame
            {
                MoveX = Mathf.Clamp(kb.MoveX + g.MoveX, -1f, 1f),
                MoveY = Mathf.Clamp(kb.MoveY + g.MoveY, -1f, 1f),
                LookX = kb.LookX + g.LookX,
                LookY = kb.LookY + g.LookY,
                Walk = kb.Walk || g.Walk,
                Peek = kb.Peek || g.Peek,
                Sprint = kb.Sprint || g.Sprint,
                Jump = kb.Jump || g.Jump,
                Crouch = kb.Crouch || g.Crouch,
                WallHug = kb.WallHug || g.WallHug,
                LeanLeft = kb.LeanLeft || g.LeanLeft,
                LeanRight = kb.LeanRight || g.LeanRight,
                Interact = kb.Interact || g.Interact,
                ViewStatus = kb.ViewStatus || g.ViewStatus,
                UseItem = kb.UseItem || g.UseItem,
                UseItemHeld = kb.UseItemHeld || g.UseItemHeld,
                GripHeld = kb.GripHeld || g.GripHeld,
                SelectSlot = kb.SelectSlot != 0 ? kb.SelectSlot : g.SelectSlot,
                CycleSlot = kb.CycleSlot != 0 ? kb.CycleSlot : g.CycleSlot
            };
        }
    }
}
