using System.Collections.Generic;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Centralized runtime loader & cache for Plan A-E high-craft PBR terrain materials and 3D facility models
    /// stored under <c>Resources/Terrain/</c>. Gracefully falls back to procedural Standard materials when absent.
    /// </summary>
    public static class TerrainArtCatalog
    {
        private static readonly Dictionary<string, Material> materialCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, GameObject> modelCache = new Dictionary<string, GameObject>();

        public static Material GetPbrMaterial(
            string texturePrefix,
            Color fallbackTint,
            float fallbackMetallic = 0f,
            float fallbackGloss = 0.25f,
            bool cutout = false,
            float bumpScale = 1.0f)
        {
            if (materialCache.TryGetValue(texturePrefix, out Material cached) && cached != null)
            {
                return cached;
            }

            Shader standard = Shader.Find("Standard");
            var mat = new Material(standard) { name = $"Mat_Terrain_{texturePrefix}" };

            Texture2D albedo = Resources.Load<Texture2D>($"Terrain/Textures/{texturePrefix}_Albedo");
            Texture2D normal = Resources.Load<Texture2D>($"Terrain/Textures/{texturePrefix}_Normal");
            Texture2D metallic = Resources.Load<Texture2D>($"Terrain/Textures/{texturePrefix}_Metallic");

            if (albedo != null)
            {
                mat.SetTexture("_MainTex", albedo);
                mat.color = Color.white;
            }
            else
            {
                mat.color = fallbackTint;
            }

            if (normal != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", bumpScale);
            }

            if (metallic != null)
            {
                mat.EnableKeyword("_METALLICGLOSSMAP");
                mat.SetTexture("_MetallicGlossMap", metallic);
                mat.SetFloat("_Metallic", 1.0f);
                mat.SetFloat("_GlossMapScale", 1.0f);
            }
            else
            {
                mat.SetFloat("_Metallic", fallbackMetallic);
                mat.SetFloat("_Glossiness", fallbackGloss);
            }

            if (cutout)
            {
                if (albedo != null)
                {
                    mat.SetFloat("_Mode", 1f);
                    mat.SetFloat("_Cutoff", 0.42f);
                    mat.EnableKeyword("_ALPHATEST_ON");
                    mat.DisableKeyword("_ALPHABLEND_ON");
                    mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.renderQueue = 2450;
                }
                else
                {
                    mat.color = new Color(fallbackTint.r, fallbackTint.g, fallbackTint.b, 0.38f);
                    mat.SetFloat("_Mode", 3f);
                    mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.EnableKeyword("_ALPHABLEND_ON");
                    mat.renderQueue = 3000;
                }
            }

            materialCache[texturePrefix] = mat;
            return mat;
        }

        public static GameObject LoadModel(string modelName)
        {
            if (modelCache.TryGetValue(modelName, out GameObject cached))
            {
                return cached;
            }

            GameObject loaded = Resources.Load<GameObject>($"Terrain/Models/{modelName}");
            modelCache[modelName] = loaded;
            return loaded;
        }

        public static void ApplyMetricTiling(Renderer renderer, float sizeX, float sizeY, float metersPerTile = 2.0f)
        {
            if (renderer == null)
            {
                return;
            }

            float tileX = Mathf.Max(0.5f, sizeX / Mathf.Max(0.25f, metersPerTile));
            float tileY = Mathf.Max(0.5f, sizeY / Mathf.Max(0.25f, metersPerTile));
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetVector("_MainTex_ST", new Vector4(tileX, tileY, 0f, 0f));
            block.SetVector("_BumpMap_ST", new Vector4(tileX, tileY, 0f, 0f));
            block.SetVector("_MetallicGlossMap_ST", new Vector4(tileX, tileY, 0f, 0f));
            renderer.SetPropertyBlock(block);
        }
    }
}
