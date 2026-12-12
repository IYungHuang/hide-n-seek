using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Builds Plan A fixed in-room structures as children of a <see cref="Room"/> so they travel and rotate
    /// intact with B-029 moving-room reconfiguration. Also builds matching knee-high <see cref="GrayboxLayers.MapWall"/>
    /// silhouettes for the overhead map view.
    /// </summary>
    public static class GrayboxInteriorStructures
    {
        private const float MapWallHeight = 0.4f;
        private const float RampThickness = 0.12f;

        private static Material concreteMaterial;
        private static Material darkSteelMaterial;
        private static Material platformSteelMaterial;
        private static Material wireMeshMaterial;
        private static Material mapSolidMaterial;
        private static Material mapMeshMaterial;
        private static Material mapPlatformMaterial;

        /// <summary>Spawns all blocks of <paramref name="preset"/> inside <paramref name="room"/> at an optional 60-degree step rotation.</summary>
        public static GameObject SpawnPreset(Room room, RoomStructurePreset preset, int rotationStep = 0)
        {
            if (room == null || preset == null || preset.Blocks == null || preset.Blocks.Count == 0)
            {
                return null;
            }

            EnsureMaterials();

            var root = new GameObject($"Interior_{preset.Id}");
            root.transform.SetParent(room.transform, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.Euler(0f, rotationStep * 60f, 0f);

            IReadOnlyList<InteriorBlockSpec> blocks = preset.Blocks;
            RoomSurfaceLayer surfaceLayer = null;
            for (int i = 0; i < blocks.Count; i++)
            {
                InteriorBlockSpec spec = blocks[i];
                BuildBlock(root.transform, spec, i);

                // Plan B integration: A-4 InspectionPlatform deck and ramp automatically register MetalGrating surface.
                bool isNavOnly = spec.BlocksMovement && !spec.BlocksSight && !spec.BlocksGrab;
                if (spec.Kind == InteriorStructureKind.InspectionPlatform && !isNavOnly)
                {
                    if (surfaceLayer == null)
                    {
                        surfaceLayer = room.GetComponent<RoomSurfaceLayer>() ?? room.gameObject.AddComponent<RoomSurfaceLayer>();
                    }

                    float minH = spec.WalkableRamp ? 0.05f : 0.55f;
                    var zone = FloorSurfaceZone.OrientedBox(
                        SurfaceKind.MetalGrating,
                        spec.LocalX, spec.LocalZ, spec.YawDegrees,
                        spec.HalfLength, spec.HalfWidth,
                        minHeight: minH, maxHeight: 1.25f).RotatedBySteps(rotationStep);
                    surfaceLayer.AddZone(zone, buildVisual: false);
                }
            }

            return root;
        }

        private static void BuildBlock(Transform parent, InteriorBlockSpec spec, int index)
        {
            float length = spec.HalfLength * 2f;
            float width = spec.HalfWidth * 2f;
            float height = spec.Top - spec.Bottom;
            float centerY = (spec.Bottom + spec.Top) * 0.5f;

            // Nav-only guard strips (e.g., vertical drop-off edges of A-4 platform) exist only for RoomNavGrid.
            if (spec.BlocksMovement && !spec.BlocksSight && !spec.BlocksGrab)
            {
                var navOnly = new GameObject($"Interior_{spec.Kind}_NavOnly_{index}");
                navOnly.transform.SetParent(parent, false);
                navOnly.transform.localPosition = new Vector3(spec.LocalX, centerY, spec.LocalZ);
                navOnly.transform.localRotation = Quaternion.Euler(0f, spec.YawDegrees, 0f);
                navOnly.AddComponent<InteriorStructureBlock>().Configure(spec);
                return;
            }

            if (spec.WalkableRamp)
            {
                float slopeLen = Mathf.Sqrt(length * length + height * height);
                float slopeRad = Mathf.Atan2(height, length);
                float slopeDeg = slopeRad * Mathf.Rad2Deg;
                float offsetX = (RampThickness * 0.5f) * Mathf.Sin(slopeRad);
                float offsetY = -(RampThickness * 0.5f) * Mathf.Cos(slopeRad);

                var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ramp.name = $"Interior_{spec.Kind}_Ramp_{index}";
                ramp.transform.SetParent(parent, false);
                Quaternion yawRot = Quaternion.Euler(0f, spec.YawDegrees, 0f);
                ramp.transform.localPosition = new Vector3(spec.LocalX, centerY + offsetY, spec.LocalZ) + yawRot * new Vector3(offsetX, 0f, 0f);
                ramp.transform.localRotation = yawRot * Quaternion.Euler(0f, 0f, slopeDeg);
                ramp.transform.localScale = new Vector3(slopeLen, RampThickness, width);
                ramp.layer = GrayboxLayers.TallWall;

                ramp.AddComponent<InteriorStructureBlock>().Configure(spec);
                Renderer rampRenderer = ramp.GetComponent<Renderer>();
                if (rampRenderer != null)
                {
                    rampRenderer.sharedMaterial = platformSteelMaterial;
                }

                CreateMapSilhouette(parent, spec, index, length, width, mapPlatformMaterial);
                return;
            }

            string suffix = spec.BlocksSight ? "Solid" : "SeeThrough";
            var node = GameObject.CreatePrimitive(PrimitiveType.Cube);
            node.name = $"Interior_{spec.Kind}_{suffix}_{index}";
            node.transform.SetParent(parent, false);
            node.transform.localPosition = new Vector3(spec.LocalX, centerY, spec.LocalZ);
            node.transform.localRotation = Quaternion.Euler(0f, spec.YawDegrees, 0f);
            node.transform.localScale = new Vector3(length, height, width);

            // Wire mesh upper panel lives on SeeThroughBarrier (layer 25); all solid panels live on TallWall (layer 10).
            node.layer = spec.BlocksSight ? GrayboxLayers.TallWall : GrayboxLayers.SeeThroughBarrier;

            var blockComp = node.AddComponent<InteriorStructureBlock>();
            blockComp.Configure(spec);

            Renderer renderer = node.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = MaterialFor(spec);
            }

            // Knee-high map silhouette (layer 11, collider-less) for the base segment of each structure.
            if (spec.Bottom <= 0.05f)
            {
                Material mapMat = spec.Kind == InteriorStructureKind.WireMesh
                    ? mapMeshMaterial
                    : (spec.Kind == InteriorStructureKind.InspectionPlatform ? mapPlatformMaterial : mapSolidMaterial);
                CreateMapSilhouette(parent, spec, index, length, width, mapMat);
            }
        }

        private static void CreateMapSilhouette(Transform parent, InteriorBlockSpec spec, int index, float length, float width, Material mat)
        {
            var mapCopy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mapCopy.name = $"Map_{spec.Kind}_{index}";
            Object.DestroyImmediate(mapCopy.GetComponent<Collider>());
            mapCopy.transform.SetParent(parent, false);
            mapCopy.transform.localPosition = new Vector3(spec.LocalX, MapWallHeight * 0.5f, spec.LocalZ);
            mapCopy.transform.localRotation = Quaternion.Euler(0f, spec.YawDegrees, 0f);
            mapCopy.transform.localScale = new Vector3(length, MapWallHeight, width);
            mapCopy.layer = GrayboxLayers.MapWall;
            Renderer mapRenderer = mapCopy.GetComponent<Renderer>();
            if (mapRenderer != null)
            {
                mapRenderer.sharedMaterial = mat;
            }
        }

        private static Material MaterialFor(InteriorBlockSpec spec)
        {
            if (!spec.BlocksSight && spec.Kind == InteriorStructureKind.WireMesh)
            {
                return wireMeshMaterial;
            }

            switch (spec.Kind)
            {
                case InteriorStructureKind.HalfPartition:
                case InteriorStructureKind.WireMesh:
                case InteriorStructureKind.HalfShutterWall:
                    return darkSteelMaterial;
                case InteriorStructureKind.InspectionPlatform:
                    return platformSteelMaterial;
                default:
                    return concreteMaterial;
            }
        }

        private static void EnsureMaterials()
        {
            if (concreteMaterial != null)
            {
                return;
            }

            Shader standard = Shader.Find("Standard");
            concreteMaterial = new Material(standard)
            {
                name = "InteriorConcrete",
                color = new Color(0.46f, 0.45f, 0.42f, 1f)
            };
            concreteMaterial.SetFloat("_Glossiness", 0.15f);

            darkSteelMaterial = new Material(standard)
            {
                name = "InteriorDarkSteel",
                color = new Color(0.28f, 0.31f, 0.33f, 1f)
            };
            darkSteelMaterial.SetFloat("_Metallic", 0.45f);
            darkSteelMaterial.SetFloat("_Glossiness", 0.35f);

            platformSteelMaterial = new Material(standard)
            {
                name = "InteriorPlatformSteel",
                color = new Color(0.36f, 0.39f, 0.40f, 1f)
            };
            platformSteelMaterial.SetFloat("_Metallic", 0.50f);
            platformSteelMaterial.SetFloat("_Glossiness", 0.25f);

            wireMeshMaterial = new Material(standard)
            {
                name = "InteriorWireMesh",
                color = new Color(0.55f, 0.62f, 0.65f, 0.38f)
            };
            // Built-in Standard Transparent mode for graybox see-through mesh readability.
            wireMeshMaterial.SetFloat("_Mode", 3f);
            wireMeshMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            wireMeshMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            wireMeshMaterial.SetInt("_ZWrite", 0);
            wireMeshMaterial.DisableKeyword("_ALPHATEST_ON");
            wireMeshMaterial.EnableKeyword("_ALPHABLEND_ON");
            wireMeshMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            wireMeshMaterial.renderQueue = 3000;

            mapSolidMaterial = new Material(standard)
            {
                name = "InteriorMapSolid",
                color = new Color(0.58f, 0.56f, 0.52f, 1f)
            };

            mapMeshMaterial = new Material(standard)
            {
                name = "InteriorMapMesh",
                color = new Color(0.42f, 0.68f, 0.72f, 1f)
            };

            mapPlatformMaterial = new Material(standard)
            {
                name = "InteriorMapPlatform",
                color = new Color(0.64f, 0.68f, 0.66f, 1f)
            };
        }
    }
}
