using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>How a hand holds something; each kind is one authored arm pose. A look only (D-039): no rule reads it, and the game's own effects ignore it.</summary>
    public enum GripKind { None, Reverse, Syringe, Canister, Card, Tool, Bar }

    public enum PropShape { Box, Cylinder }

    /// <summary>The placeholder in the hand for one item. Where it sits is worked out from the finger bones (<see cref="PlayerBodyView"/>).</summary>
    public readonly struct ItemLook
    {
        public readonly GripKind Grip;
        public readonly PropShape Shape;

        /// <summary>Box: its three sides (x thickness, y height, z depth: a card is 0.054 tall and 0.085 deep, its face turned to the side). Cylinder: diameter, length, diameter (a penknife's length follows the finger).</summary>
        public readonly Vector3 Size;
        public readonly Color Tint;

        public ItemLook(GripKind grip, PropShape shape, Vector3 size, Color tint)
        {
            Grip = grip;
            Shape = shape;
            Size = size;
            Tint = tint;
        }
    }

    /// <summary>The one table of item to grip to placeholder (user's choice, 2026-10-30).</summary>
    public static class ItemGrips
    {
        private static readonly Color Grey = new Color(0.45f, 0.46f, 0.48f);

        public static ItemLook For(PickupType item)
        {
            switch (item)
            {
                case PickupType.TacticalFlashlight:
                    // Reverse grip: the beam leaves the front of the fist.
                    return new ItemLook(GripKind.Reverse, PropShape.Cylinder, new Vector3(0.034f, 0.24f, 0.034f), new Color(0.2f, 0.2f, 0.22f));
                case PickupType.MedicalInjector:
                case PickupType.AdrenalineShot:
                    return new ItemLook(GripKind.Syringe, PropShape.Cylinder, new Vector3(0.022f, 0.15f, 0.022f),
                        item == PickupType.AdrenalineShot ? new Color(0.9f, 0.45f, 0.1f) : new Color(0.85f, 0.2f, 0.25f));
                case PickupType.DecoyBeacon:
                case PickupType.SmokeGrenade:
                    return new ItemLook(GripKind.Canister, PropShape.Cylinder, new Vector3(0.06f, 0.11f, 0.06f), Grey);
                case PickupType.BlueKeycard:
                    return new ItemLook(GripKind.Card, PropShape.Box, new Vector3(0.002f, 0.054f, 0.085f), new Color(0.2f, 0.4f, 0.95f));
                case PickupType.RedKeycard:
                    return new ItemLook(GripKind.Card, PropShape.Box, new Vector3(0.002f, 0.054f, 0.085f), new Color(0.9f, 0.2f, 0.2f));
                case PickupType.LockpickKit:
                    return new ItemLook(GripKind.Tool, PropShape.Cylinder, new Vector3(0.016f, 0.1f, 0.016f), Grey);
                case PickupType.FuseCell:
                case PickupType.DoorJammer:
                case PickupType.ManualCrank:
                    return new ItemLook(GripKind.Bar, PropShape.Cylinder, new Vector3(0.03f, 0.16f, 0.03f), Grey);
                default:
                    return new ItemLook(GripKind.None, PropShape.Box, Vector3.zero, Grey);
            }
        }
    }
}
