using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Runtime overhead vent duct volume with hinged see-through drop grate (Plan E-2).
    /// </summary>
    public sealed class VentDuctVolume : MonoBehaviour
    {
        public static readonly List<VentDuctVolume> All = new List<VentDuctVolume>();

        public VentSegmentSpec Spec { get; private set; }
        public Room Room { get; private set; }
        public bool IsGrateOpen { get; private set; }
        public GameObject GrateObject { get; private set; }

        public float BottomWorldY => Room != null ? Room.Center.y + Spec.BottomY : transform.position.y - Spec.Height * 0.5f;
        public Vector3 EntryWorld => Room != null
            ? Room.transform.TransformPoint(new Vector3(Spec.LocalStartX, Spec.BottomY + 0.05f, Spec.LocalStartZ))
            : transform.position;
        public Vector3 GrateWorld => Room != null
            ? Room.transform.TransformPoint(new Vector3(Spec.LocalEndX, Spec.BottomY + 0.05f, Spec.LocalEndZ))
            : transform.position;
        public Vector3 DuctDirection
        {
            get
            {
                Vector3 d = GrateWorld - EntryWorld;
                d.y = 0f;
                return d.sqrMagnitude > 1e-4f ? d.normalized : transform.forward;
            }
        }
        public float LastGrateNoise { get; private set; }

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

        public void Configure(Room room, VentSegmentSpec spec, GameObject grateObject)
        {
            Room = room;
            Spec = spec;
            GrateObject = grateObject;
            IsGrateOpen = false;
        }

        public bool TryToggleGrate(PlayerRig actor) => TryToggleGrate(actor, quiet: false);

        public bool TryToggleGrate(PlayerRig actor, bool quiet)
        {
            if (!Spec.HasDropGrate)
            {
                return false;
            }

            IsGrateOpen = !IsGrateOpen;
            if (GrateObject != null)
            {
                GrateObject.SetActive(!IsGrateOpen);
            }

            float noise = quiet ? VentCrawlRules.QuietGrateOpenNoise : VentCrawlRules.KickGrateOpenNoise;
            LastGrateNoise = noise;

            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayVentGrateOpen();
            }

            GrayboxGame game = GrayboxGame.Instance;
            if (game != null && game.Map != null && Room != null)
            {
                RoomId id = RoomMap.ToId(Room);
                game.Map.NoiseLog.Add(id, id, noise, GrateWorld, actor != null ? actor.Controller : null);
            }

            return true;
        }

        public static VentDuctVolume FindNearestTo(Vector3 worldPos, float maxDistance = 2.0f)
        {
            VentDuctVolume best = null;
            float bestDistSq = maxDistance * maxDistance;
            for (int i = 0; i < All.Count; i++)
            {
                VentDuctVolume v = All[i];
                if (v == null || !v.isActiveAndEnabled)
                {
                    continue;
                }

                float dSq = (v.EntryWorld - worldPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = v;
                }
            }

            return best;
        }
    }
}
