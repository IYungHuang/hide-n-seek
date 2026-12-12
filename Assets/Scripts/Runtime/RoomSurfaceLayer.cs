using System.Collections.Generic;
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
        private const float VisualThickness = 0.012f;
        private const float MapOverlayHeight = 0.04f;

        private static Material waterMat;
        private static Material gravelMat;
        private static Material oilMat;
        private static Material metalMat;
        private static Material mapWaterMat;
        private static Material mapGravelMat;
        private static Material mapOilMat;
        private static Material mapMetalMat;

        private readonly FloorSurfaceMap map = new FloorSurfaceMap();
        private readonly List<GameObject> visualObjects = new List<GameObject>();

        public FloorSurfaceMap Map => map;

        public void AddZone(FloorSurfaceZone zone, bool buildVisual = true)
        {
            map.Add(zone);
            if (buildVisual && zone.Kind != SurfaceKind.Concrete)
            {
                BuildVisual(zone);
            }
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
            for (int i = 0; i < visualObjects.Count; i++)
            {
                if (visualObjects[i] != null)
                {
                    DestroyImmediate(visualObjects[i]);
                }
            }
            visualObjects.Clear();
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

        private void BuildVisual(FloorSurfaceZone zone)
        {
            EnsureMaterials();
            float baseY = Mathf.Max(0f, zone.MinHeight);
            PrimitiveType primitive = zone.Shape == SurfaceZoneShape.Circle ? PrimitiveType.Cylinder : PrimitiveType.Cube;

            GameObject patch = GameObject.CreatePrimitive(primitive);
            patch.name = $"Surface_{zone.Kind}_{visualObjects.Count}";
            DestroyImmediate(patch.GetComponent<Collider>());
            patch.transform.SetParent(transform, false);
            patch.transform.localPosition = new Vector3(zone.LocalX, baseY + VisualThickness * 0.5f, zone.LocalZ);
            patch.transform.localRotation = Quaternion.Euler(0f, zone.YawDegrees, 0f);
            patch.transform.localScale = zone.Shape == SurfaceZoneShape.Circle
                ? new Vector3(zone.HalfLength * 2f, VisualThickness * 0.5f, zone.HalfLength * 2f)
                : new Vector3(zone.HalfLength * 2f, VisualThickness, zone.HalfWidth * 2f);

            Renderer rend = patch.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = MaterialFor(zone.Kind);
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            visualObjects.Add(patch);

            GameObject mapPatch = GameObject.CreatePrimitive(primitive);
            mapPatch.name = $"MapSurface_{zone.Kind}_{visualObjects.Count}";
            DestroyImmediate(mapPatch.GetComponent<Collider>());
            mapPatch.transform.SetParent(transform, false);
            mapPatch.transform.localPosition = new Vector3(zone.LocalX, baseY + MapOverlayHeight * 0.5f, zone.LocalZ);
            mapPatch.transform.localRotation = Quaternion.Euler(0f, zone.YawDegrees, 0f);
            mapPatch.transform.localScale = zone.Shape == SurfaceZoneShape.Circle
                ? new Vector3(zone.HalfLength * 2f, MapOverlayHeight * 0.5f, zone.HalfLength * 2f)
                : new Vector3(zone.HalfLength * 2f, MapOverlayHeight, zone.HalfWidth * 2f);
            mapPatch.layer = GrayboxLayers.MapWall;
            Renderer mapRend = mapPatch.GetComponent<Renderer>();
            if (mapRend != null)
            {
                mapRend.sharedMaterial = MapMaterialFor(zone.Kind);
                mapRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            visualObjects.Add(mapPatch);
        }

        private static Material MaterialFor(SurfaceKind kind)
        {
            switch (kind)
            {
                case SurfaceKind.Water:
                    return waterMat;
                case SurfaceKind.Gravel:
                    return gravelMat;
                case SurfaceKind.OilSlick:
                    return oilMat;
                case SurfaceKind.MetalGrating:
                    return metalMat;
                default:
                    return metalMat;
            }
        }

        private static Material MapMaterialFor(SurfaceKind kind)
        {
            switch (kind)
            {
                case SurfaceKind.Water:
                    return mapWaterMat;
                case SurfaceKind.Gravel:
                    return mapGravelMat;
                case SurfaceKind.OilSlick:
                    return mapOilMat;
                case SurfaceKind.MetalGrating:
                    return mapMetalMat;
                default:
                    return mapMetalMat;
            }
        }

        private static void EnsureMaterials()
        {
            if (waterMat != null)
            {
                return;
            }

            Shader standard = Shader.Find("Standard");

            waterMat = new Material(standard) { name = "SurfaceWater", color = new Color(0.18f, 0.30f, 0.36f, 1f) };
            waterMat.SetFloat("_Metallic", 0.25f);
            waterMat.SetFloat("_Glossiness", 0.85f);

            gravelMat = new Material(standard) { name = "SurfaceGravel", color = new Color(0.45f, 0.40f, 0.31f, 1f) };
            gravelMat.SetFloat("_Glossiness", 0.08f);

            oilMat = new Material(standard) { name = "SurfaceOilSlick", color = new Color(0.09f, 0.08f, 0.12f, 1f) };
            oilMat.SetFloat("_Metallic", 0.40f);
            oilMat.SetFloat("_Glossiness", 0.92f);

            metalMat = new Material(standard) { name = "SurfaceMetalGrating", color = new Color(0.36f, 0.39f, 0.40f, 1f) };
            metalMat.SetFloat("_Metallic", 0.65f);
            metalMat.SetFloat("_Glossiness", 0.45f);

            mapWaterMat = new Material(standard) { name = "MapSurfaceWater", color = new Color(0.30f, 0.50f, 0.62f, 1f) };
            mapGravelMat = new Material(standard) { name = "MapSurfaceGravel", color = new Color(0.62f, 0.55f, 0.40f, 1f) };
            mapOilMat = new Material(standard) { name = "MapSurfaceOil", color = new Color(0.24f, 0.19f, 0.28f, 1f) };
            mapMetalMat = new Material(standard) { name = "MapSurfaceMetal", color = new Color(0.60f, 0.64f, 0.65f, 1f) };
        }
    }
}
