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

    /// <summary>
    /// Where a placeholder lies in the hand, in the frame the hand's own bones give (origin the wrist, x little to index knuckle, y wrist to middle
    /// knuckle, z toward the palm; the same in Blender and in the game). Written by <c>tools/blender/grip_poses.py</c> (<c>grips.json</c>), which puts the
    /// item there first and closes each finger on it until it touches (backlog B-034): copy the numbers again when the grips are authored again.
    /// </summary>
    public readonly struct GripPlace
    {
        public readonly Vector3 Center;

        /// <summary>A cylinder's long axis (toward its head), or a card's long edge.</summary>
        public readonly Vector3 Axis;

        public GripPlace(Vector3 center, Vector3 axis)
        {
            Center = center;
            Axis = axis.normalized;
        }

        public static GripPlace For(GripKind grip)
        {
            switch (grip)
            {
                case GripKind.Reverse: return new GripPlace(new Vector3(0f, 0.1143f, 0.029f), new Vector3(-0.9927f, -0.1203f, 0f));
                case GripKind.Canister: return new GripPlace(new Vector3(0f, 0.1143f, 0.0336f), new Vector3(0.9885f, 0.1513f, 0f));
                case GripKind.Syringe: return new GripPlace(new Vector3(0f, 0.1183f, 0.024f), new Vector3(-0.9885f, -0.1513f, 0f));
                case GripKind.Bar: return new GripPlace(new Vector3(0f, 0.1223f, 0.028f), new Vector3(-0.9927f, -0.1203f, 0f));
                case GripKind.Tool: return new GripPlace(new Vector3(0.0505f, 0.1847f, 0.0442f), new Vector3(0.1002f, 0.8216f, 0.5611f));
                case GripKind.Card: return new GripPlace(new Vector3(0.0423f, 0.1898f, 0.0562f), new Vector3(0f, 0.9536f, 0.3011f));
                default: return new GripPlace(Vector3.zero, Vector3.up);
            }
        }
    }

    /// <summary>A held item's model in <c>Resources/Items</c>: head along +Y, marked side along +Z, origin on the grip's axis.</summary>
    public readonly struct ItemModel
    {
        public readonly string Mesh;
        public readonly string Material;

        /// <summary>Which way the marked side faces, in the frame of <see cref="GripPlace"/>.</summary>
        public readonly Vector3 Front;

        public ItemModel(string mesh, string material, Vector3 front)
        {
            Mesh = mesh;
            Material = material;
            Front = front;
        }
    }

    /// <summary>The one table of item to grip to placeholder (user's choice, 2026-10-30).</summary>
    public static class ItemGrips
    {
        private static readonly Color Grey = new Color(0.45f, 0.46f, 0.48f);

        // Toward the wrist (-Y): between the fingertips and the heel of the hand, where no finger lies. Toward the palm (-Z): the can's lever is held down by it.
        private static readonly Vector3 ToWrist = Vector3.down;
        private static readonly Vector3 ToPalm = Vector3.back;

        /// <summary>The item's model, or null for a placeholder.</summary>
        public static ItemModel? Model(PickupType item)
        {
            switch (item)
            {
                case PickupType.TacticalFlashlight: return new ItemModel("Flashlight", "Flashlight", ToWrist);
                case PickupType.SmokeGrenade: return new ItemModel("Smoke", "Smoke", ToPalm);
                case PickupType.DecoyBeacon: return new ItemModel("Beacon", "Beacon", ToWrist);
                case PickupType.MedicalInjector: return new ItemModel("Injector", "InjectorMedical", ToWrist);
                case PickupType.AdrenalineShot: return new ItemModel("Injector", "Injector", ToWrist);
                case PickupType.BlueKeycard: return new ItemModel("Card", "Card", Vector3.left);
                case PickupType.RedKeycard: return new ItemModel("Card", "CardRed", Vector3.left);
                case PickupType.LockpickKit: return new ItemModel("Pick", "Pick", Vector3.back);
                case PickupType.FuseCell: return new ItemModel("Fuse", "Fuse", ToWrist);
                case PickupType.DoorJammer: return new ItemModel("Jammer", "Jammer", ToWrist);
                case PickupType.ManualCrank: return new ItemModel("Crank", "Crank", ToWrist);
                // The crowbar and the breach gel are held in the approved bar take (tools/blender/grip_poses.py `crowbar`, `gel`: the model laid at the bar's GripPlace, nothing solved again).
                case PickupType.Crowbar: return new ItemModel("Crowbar", "Crowbar", ToWrist);
                case PickupType.BreachGel: return new ItemModel("Gel", "Gel", ToWrist);
                case PickupType.LayoutScanner: return new ItemModel("Card", "Card", Vector3.left);
                default: return null;
            }
        }

        public static ItemLook For(PickupType item)
        {
            switch (item)
            {
                case PickupType.TacticalFlashlight:
                    // Reverse grip: the beam leaves the front of the fist.
                    return new ItemLook(GripKind.Reverse, PropShape.Cylinder, new Vector3(0.046f, 0.222f, 0.046f), new Color(0.2f, 0.2f, 0.22f));
                case PickupType.MedicalInjector:
                case PickupType.AdrenalineShot:
                    return new ItemLook(GripKind.Syringe, PropShape.Cylinder, new Vector3(0.036f, 0.18f, 0.036f),
                        item == PickupType.AdrenalineShot ? new Color(0.9f, 0.45f, 0.1f) : new Color(0.85f, 0.2f, 0.25f));
                case PickupType.DecoyBeacon:
                case PickupType.SmokeGrenade:
                    return new ItemLook(GripKind.Canister, PropShape.Cylinder, new Vector3(0.055f, 0.137f, 0.055f), Grey);
                case PickupType.BlueKeycard:
                    return new ItemLook(GripKind.Card, PropShape.Box, new Vector3(0.002f, 0.054f, 0.085f), new Color(0.2f, 0.4f, 0.95f));
                case PickupType.RedKeycard:
                    return new ItemLook(GripKind.Card, PropShape.Box, new Vector3(0.002f, 0.054f, 0.085f), new Color(0.9f, 0.2f, 0.2f));
                case PickupType.LockpickKit:
                    return new ItemLook(GripKind.Tool, PropShape.Cylinder, new Vector3(0.016f, 0.13f, 0.016f), Grey);
                case PickupType.FuseCell:
                case PickupType.DoorJammer:
                case PickupType.ManualCrank:
                    return new ItemLook(GripKind.Bar, PropShape.Cylinder, new Vector3(0.036f, 0.19f, 0.036f), Grey);
                case PickupType.Crowbar:
                    return new ItemLook(GripKind.Bar, PropShape.Cylinder, new Vector3(0.04f, 0.65f, 0.04f), Grey);
                case PickupType.BreachGel:
                    return new ItemLook(GripKind.Bar, PropShape.Cylinder, new Vector3(0.038f, 0.17f, 0.038f), new Color(0.3f, 0.35f, 0.2f));
                case PickupType.LayoutScanner:
                    return new ItemLook(GripKind.Card, PropShape.Box, new Vector3(0.012f, 0.085f, 0.125f), new Color(0.18f, 0.55f, 0.62f));
                default:
                    return new ItemLook(GripKind.None, PropShape.Box, Vector3.zero, Grey);
            }
        }
    }
}
