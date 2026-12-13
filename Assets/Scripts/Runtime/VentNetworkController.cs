using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Global Plan E-2 inter-room vent network manager attached to <c>mazeRoot</c>.
    /// Tracks each room's 6-edge vent sockets and opens/closes overhead fire dampers after B-029 moves/rotations.
    /// </summary>
    public sealed class VentNetworkController : MonoBehaviour
    {
        public static VentNetworkController Instance { get; private set; }

        private readonly Dictionary<RoomId, VentSocketKind[]> roomSockets = new Dictionary<RoomId, VentSocketKind[]>();
        private readonly Dictionary<(RoomId, int), GameObject> damperObjects = new Dictionary<(RoomId, int), GameObject>();

        private static Material damperClosedMat;

        public VentNetworkGraph Graph { get; private set; } = new VentNetworkGraph();

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void RegisterRoom(Room room, VentSocketKind[] sockets)
        {
            if (room == null || sockets == null)
            {
                return;
            }

            EnsureMaterials();
            RoomId id = RoomMap.ToId(room);
            roomSockets[id] = sockets;

            float apothem = HexGeometry.Radius * Mathf.Sqrt(3f) * 0.5f - 0.15f;
            for (int e = 0; e < Mathf.Min(6, sockets.Length); e++)
            {
                if (sockets[e] == VentSocketKind.None)
                {
                    continue;
                }

                float angleRad = Mathf.Deg2Rad * (60f + 60f * e);
                Vector3 localPos = new Vector3(Mathf.Cos(angleRad) * apothem, VentCrawlRules.OverheadBottomY + 0.5f, Mathf.Sin(angleRad) * apothem);
                Quaternion localRot = Quaternion.Euler(0f, -(60f + 60f * e) + 90f, 0f);

                var damper = GameObject.CreatePrimitive(PrimitiveType.Cube);
                damper.name = $"VentFireDamper_{e}";
                DestroyImmediate(damper.GetComponent<Collider>());
                damper.transform.SetParent(room.transform, false);
                damper.transform.localPosition = localPos;
                damper.transform.localRotation = localRot;
                damper.transform.localScale = new Vector3(VentCrawlRules.DuctWidth, VentCrawlRules.DuctHeight, 0.10f);
                Renderer r = damper.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = damperClosedMat;

                damperObjects[(id, e)] = damper;
            }
        }

        public void RebuildAndApply(FloorArrangement arrangement)
        {
            Graph = VentNetworkGraph.Rebuild(arrangement, roomSockets);
            foreach (KeyValuePair<(RoomId, int), GameObject> kv in damperObjects)
            {
                if (kv.Value == null)
                {
                    continue;
                }

                bool open = Graph.IsOpen(kv.Key.Item1, kv.Key.Item2);
                kv.Value.SetActive(!open);
            }
        }

        public bool IsDamperOpen(RoomId room, int localEdge) => Graph != null && Graph.IsOpen(room, localEdge);

        private static void EnsureMaterials()
        {
            if (damperClosedMat != null)
            {
                return;
            }

            Shader standard = Shader.Find("Standard");
            damperClosedMat = new Material(standard) { name = "VentFireDamperClosed", color = new Color(0.55f, 0.22f, 0.18f, 1f) };
            damperClosedMat.SetFloat("_Metallic", 0.5f);
        }
    }
}
