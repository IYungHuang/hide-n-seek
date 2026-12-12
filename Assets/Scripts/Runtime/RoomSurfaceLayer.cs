using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Per-room Plan B floor surface registry attached to a <see cref="Room"/>.
    /// Queries convert world coordinates into room-local space so surfaces automatically follow B-029 moves and rotations.
    /// </summary>
    public sealed class RoomSurfaceLayer : MonoBehaviour
    {
        private readonly FloorSurfaceMap map = new FloorSurfaceMap();

        public FloorSurfaceMap Map => map;

        public void AddZone(FloorSurfaceZone zone, bool buildVisual = true)
        {
            map.Add(zone);
        }

        public void AddPreset(RoomSurfacePreset preset, int rotationStep = 0, bool buildVisual = true)
        {
            if (preset == null || preset.Zones == null)
            {
                return;
            }

            for (int i = 0; i < preset.Zones.Count; i++)
            {
                AddZone(preset.Zones[i].RotatedBySteps(rotationStep), buildVisual);
            }
        }

        public void ClearZones()
        {
            map.Clear();
        }

        public SurfaceKind SampleWorld(Vector3 worldPos)
        {
            Vector3 local = transform.InverseTransformPoint(worldPos);
            return map.Sample(local.x, local.z, local.y);
        }

        public static SurfaceKind SampleAt(RoomMap roomMap, Vector3 worldPos)
        {
            if (roomMap == null)
            {
                return SurfaceKind.Concrete;
            }

            Room room = roomMap.Nearest(worldPos);
            if (room == null || !room.TryGetComponent(out RoomSurfaceLayer layer))
            {
                return SurfaceKind.Concrete;
            }

            return layer.SampleWorld(worldPos);
        }
    }
}
