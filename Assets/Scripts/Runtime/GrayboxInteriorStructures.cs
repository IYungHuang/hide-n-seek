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

        private static Material concreteMaterial;
        private static Material darkSteelMaterial;
        private static Material wireMeshMaterial;
        private static Material mapSolidMaterial;
        private static Material mapMeshMaterial;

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
            for (int i = 0; i < blocks.Count; i++)
            {
                BuildBlock(root.transform, blocks[i], i);
            }

            return root;
        }

        private static void BuildBlock(Transform parent, InteriorBlockSpec spec, int index)
        {
            float length = spec.HalfLength * 2f;
            float width = spec.HalfWidth * 2f;
            float height = spec.Top - spec.Bottom;
            float centerY = (spec.Bottom + spec.Top) * 0.5f;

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
                    mapRenderer.sharedMaterial = spec.Kind == InteriorStructureKind.WireMesh ? mapMeshMaterial : mapSolidMaterial;
                }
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
                    return darkSteelMaterial;
                case InteriorStructureKind.WireMesh:
                    return darkSteelMaterial;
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
        }
    }
}
