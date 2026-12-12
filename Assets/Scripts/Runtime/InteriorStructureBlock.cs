using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Marks a collider belonging to a Plan A fixed in-room structure so <see cref="NavBlocks.WallsAround"/>
    /// includes it in <see cref="RoomNavGrid"/> regardless of layer (<see cref="GrayboxLayers.TallWall"/> or
    /// <see cref="GrayboxLayers.SeeThroughBarrier"/>) and preserves its vertical bounds across B-029 room rotations.
    /// </summary>
    public sealed class InteriorStructureBlock : MonoBehaviour
    {
        public InteriorStructureKind Kind;
        public bool BlocksMovement = true;
        public bool BlocksSight = true;
        public bool BlocksGrab = true;
        public bool ClimbableTop;
        public bool WalkableRamp;
        public float HalfLength;
        public float HalfWidth;
        public float Bottom;
        public float Top;

        public bool IsNavOnly => BlocksMovement && !BlocksSight && !BlocksGrab;
        public bool HasFloorSpikes => Kind == InteriorStructureKind.InspectionPlatform && !IsNavOnly;

        public void Configure(InteriorBlockSpec spec)
        {
            Kind = spec.Kind;
            BlocksMovement = spec.BlocksMovement;
            BlocksSight = spec.BlocksSight;
            BlocksGrab = spec.BlocksGrab;
            ClimbableTop = spec.ClimbableTop;
            WalkableRamp = spec.WalkableRamp;
            HalfLength = spec.HalfLength;
            HalfWidth = spec.HalfWidth;
            Bottom = spec.Bottom;
            Top = spec.Top;
        }
    }
}
