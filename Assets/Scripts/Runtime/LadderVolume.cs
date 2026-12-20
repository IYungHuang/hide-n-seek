using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Runtime vertical ladder mounted on a <see cref="Room"/> (Plan E-1).
    /// </summary>
    public sealed class LadderVolume : MonoBehaviour
    {
        public static readonly List<LadderVolume> All = new List<LadderVolume>();

        public LadderSpec Spec { get; private set; }
        public Room Room { get; private set; }

        public Vector3 BottomWorld => transform.position;
        public Vector3 TopWorld => transform.position + Vector3.up * (Spec.TopY - Spec.BottomY);
        public Vector3 FacingForward => transform.forward;
        public Vector3 ClimbOutPosition => TopWorld + transform.forward * 0.55f;

        private void OnEnable()
        {
            if (!All.Contains(this))
            {
                All.Add(this);
            }
        }

        private void OnDisable()
        {
            All.Remove(this);
        }

        public void Configure(Room room, LadderSpec spec)
        {
            Room = room;
            Spec = spec;
        }
    }
}
