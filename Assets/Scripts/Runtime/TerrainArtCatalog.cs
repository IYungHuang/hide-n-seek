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
                mat.SetFloat("_GlossMapScale", ResolveGlossMapScale(texturePrefix));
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

        /// <summary>
        /// Five-tier PBR roughness separation so wet puddles/glazed tile, brushed steel, aged enamel,
        /// dry concrete, and matte peeling plaster read as distinct physical materials under Deferred lighting.
        /// </summary>
        private static float ResolveGlossMapScale(string prefix)
        {
            if (string.IsNullOrEmpty(prefix))
            {
                return 0.55f;
            }

            // Tier 1: Wet puddles, oil slicks, damp glazed tile (high specular anchors in dark rooms)
            if (prefix.Contains("Water") || prefix.Contains("OilSlick") || prefix.Contains("StainedGlazedTile") || prefix.Contains("Glass"))
            {
                return 0.90f;
            }

            // Tier 2: Brushed steel, diamond plate, metal grating, corrugated steel doors, pipes
            if (prefix.Contains("DiamondPlate") || prefix.Contains("MetalGrating") || prefix.Contains("Corrugated")
                || prefix.Contains("Steel") || prefix.Contains("DoorFrame") || prefix.Contains("Pipe") || prefix.Contains("Grate"))
            {
                return 0.78f;
            }

            // Tier 5: Matte peeling plaster, dry gravel, heavy rust (chalky zero-glare contrast)
            if (prefix.Contains("PeelingOlivePlaster") || prefix.Contains("Gravel") || prefix.Contains("Debris") || prefix.Contains("Rust"))
            {
                return 0.16f;
            }

            // Tier 4: Dry concrete, weathered stone, acoustic ceiling tiles
            if (prefix.Contains("Concrete") || prefix.Contains("CathedralStone") || prefix.Contains("AcousticCeiling") || prefix.Contains("Wall"))
            {
                return 0.28f;
            }

            // Tier 3: Aged institutional terrazzo, painted enamel, weathered wood & props
            if (prefix.Contains("Terrazzo"))
            {
                return 0.64f;
            }

            return 0.56f;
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

        public static void ApplyPropMaterials(GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null)
                {
                    continue;
                }

                string objName = renderer.gameObject.name;
                if (objName == "LedLens" || objName == "AlertLamp")
                {
                    continue;
                }

                Material[] mats = renderer.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    continue;
                }

                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    string matName = mats[i] != null ? mats[i].name : string.Empty;
                    Material resolved = ResolvePropMaterial(matName);
                    if (resolved != null && resolved != mats[i])
                    {
                        mats[i] = resolved;
                        changed = true;
                    }
                }

                if (changed)
                {
                    renderer.sharedMaterials = mats;
                }
            }
        }

        private static Material ResolvePropMaterial(string matName)
        {
            if (string.IsNullOrEmpty(matName))
            {
                return null;
            }

            if (matName.Contains("WallBreakerAtlas"))
            {
                return GetPbrMaterial("Props/Prop_WallBreakerAtlas", new Color(0.22f, 0.24f, 0.25f), 0.50f, 0.42f, false, 1.15f);
            }

            if (matName.Contains("SeismographAtlas"))
            {
                return GetPbrMaterial("Props/Prop_SeismographAtlas", new Color(0.24f, 0.28f, 0.20f), 0.22f, 0.42f, false, 1.05f);
            }

            if (matName.Contains("LampMetalAtlas"))
            {
                return GetPbrMaterial("Props/Prop_LampMetalAtlas", new Color(0.56f, 0.58f, 0.59f), 0.80f, 0.48f, false, 1.10f);
            }

            if (matName.Contains("RustedToolboxHunyuan"))
            {
                return GetPbrMaterial("Props/Prop_RustedToolbox", new Color(0.24f, 0.30f, 0.28f), 0.40f, 0.40f, false, 1.0f);
            }

            if (matName.Contains("EmergencyPAHornHunyuan"))
            {
                return GetPbrMaterial("Props/Prop_EmergencyPAHorn", new Color(0.26f, 0.34f, 0.32f), 0.55f, 0.42f, false, 1.0f);
            }

            if (matName.Contains("CRTMonitorHunyuan"))
            {
                return GetPbrMaterial("Props/Prop_CRTMonitor", new Color(0.24f, 0.30f, 0.28f), 0.45f, 0.44f, false, 1.0f);
            }

            if (matName.Contains("PipeValveManifoldHunyuan"))
            {
                return GetPbrMaterial("Props/Prop_PipeValveManifold", new Color(0.76f, 0.74f, 0.72f), 0.72f, 0.42f, false, 1.05f);
            }

            if (matName.Contains("IronBunkBedHunyuan"))
            {
                return GetPbrMaterial("Props/Prop_IronBunkBed", new Color(0.74f, 0.76f, 0.72f), 0.36f, 0.30f, false, 1.0f);
            }

            if (matName.Contains("MessHallTableBenchHunyuan"))
            {
                return GetPbrMaterial("Props/Prop_MessHallTableBench", new Color(0.76f, 0.78f, 0.72f), 0.52f, 0.38f, false, 1.0f);
            }

            if (matName.Contains("InstitutionalSinkUnitHunyuan"))
            {
                return GetPbrMaterial("Props/Prop_InstitutionalSinkUnit", new Color(0.78f, 0.80f, 0.78f), 0.22f, 0.58f, false, 1.0f);
            }

            if (matName.Contains("ConcreteDebrisPileHunyuan"))
            {
                return GetPbrMaterial("Props/Prop_ConcreteDebrisPile", new Color(0.66f, 0.68f, 0.64f), 0.08f, 0.22f, false, 1.15f);
            }

            if (matName.Contains("ReelToReelMainframeHunyuan"))
            {
                return GetPbrMaterial("Props/Prop_ReelToReelMainframe", new Color(0.76f, 0.78f, 0.74f), 0.58f, 0.42f, false, 1.05f);
            }

            if (matName.Contains("SteelArchiveRackHunyuan"))
            {
                return GetPbrMaterial("Props/Prop_SteelArchiveRack", new Color(0.76f, 0.75f, 0.70f), 0.34f, 0.28f, false, 1.05f);
            }

            if (matName.Contains("AutopsyExamTableHunyuan"))
            {
                return GetPbrMaterial("Props/Prop_AutopsyExamTable", new Color(0.80f, 0.82f, 0.82f), 0.78f, 0.62f, false, 1.0f);
            }

            if (matName.Contains("BioSpecimenTankHunyuan"))
            {
                return GetPbrMaterial("Props/Prop_BioSpecimenTank", new Color(0.74f, 0.80f, 0.70f), 0.52f, 0.56f, false, 1.05f);
            }

            if (matName.Contains("WheelBulkheadDoorHunyuan"))
            {
                return GetPbrMaterial("Props/Prop_WheelBulkheadDoor", new Color(0.72f, 0.74f, 0.72f), 0.74f, 0.42f, false, 1.10f);
            }

            if (matName.Contains("WallBreakerBody"))
            {
                return GetPbrMaterial("Props/Prop_WallBreakerBody", new Color(0.22f, 0.24f, 0.25f), 0.75f, 0.45f, false, 1.1f);
            }

            if (matName.Contains("SeismographBody"))
            {
                return GetPbrMaterial("Props/Prop_SeismographBody", new Color(0.22f, 0.27f, 0.21f), 0.35f, 0.48f, false, 1.0f);
            }

            if (matName.Contains("LampBody"))
            {
                return GetPbrMaterial("Props/Prop_LampBody", new Color(0.56f, 0.58f, 0.59f), 0.85f, 0.52f, false, 1.1f);
            }

            if (matName.Contains("SeismicHeader"))
            {
                return GetPbrMaterial("Props/Prop_SeismicHeader", new Color(0.24f, 0.29f, 0.20f), 0.20f, 0.45f, false, 0.6f);
            }

            if (matName.Contains("LampTag"))
            {
                return GetPbrMaterial("Props/Prop_LampTag", new Color(0.66f, 0.67f, 0.69f), 0.75f, 0.50f, false, 0.6f);
            }

            if (matName.Contains("SteelCabinetAtlas"))
            {
                return GetPbrMaterial("Props/Prop_SteelCabinetAtlas", new Color(0.18f, 0.24f, 0.22f), 0.45f, 0.38f, false, 1.15f);
            }

            if (matName.Contains("SteelCabinetBody"))
            {
                return GetPbrMaterial("Props/Prop_SteelCabinetBody", new Color(0.16f, 0.20f, 0.19f), 0.25f, 0.46f, false, 1.0f);
            }

            if (matName.Contains("CabinetTag"))
            {
                return GetPbrMaterial("Props/Prop_CabinetTag", new Color(0.18f, 0.21f, 0.20f), 0.25f, 0.45f, false, 0.6f);
            }

            if (matName.Contains("InnerFilament"))
            {
                return GetPropFilamentMaterial();
            }

            if (matName.Contains("BreakerPlaque"))
            {
                return GetPbrMaterial("Props/Prop_BreakerPlaque", new Color(0.78f, 0.58f, 0.12f), 0.15f, 0.45f, false, 1.1f);
            }

            if (matName.Contains("SeismicPaper"))
            {
                return GetPbrMaterial("Props/Prop_SeismicPaper", new Color(0.86f, 0.84f, 0.76f), 0.0f, 0.15f, false, 0.6f);
            }

            if (matName.Contains("SeismicDial"))
            {
                return GetPbrMaterial("Props/Prop_SeismicDial", new Color(0.88f, 0.88f, 0.80f), 0.20f, 0.42f, false, 1.0f);
            }

            if (matName.Contains("CastIron"))
            {
                return GetPbrMaterial("Props/Prop_CastIron", new Color(0.16f, 0.18f, 0.19f), 0.78f, 0.42f, false, 1.2f);
            }

            if (matName.Contains("OliveSteel"))
            {
                return GetPbrMaterial("Props/Prop_OliveSteel", new Color(0.22f, 0.27f, 0.21f), 0.25f, 0.45f, false, 1.0f);
            }

            if (matName.Contains("CastAluminum") || matName.Contains("BrushedSteel") || matName.Contains("CageSteel"))
            {
                return GetPbrMaterial("Props/Prop_CastAluminum", new Color(0.55f, 0.57f, 0.59f), 0.85f, 0.50f, false, 1.1f);
            }

            if (matName.Contains("BulbGlass"))
            {
                return GetPropEmissiveGlassMaterial();
            }

            if (matName.Contains("DarkPanel"))
            {
                return GetSolidPropMaterial("DarkPanel", new Color(0.08f, 0.09f, 0.10f), 0.25f, 0.40f);
            }

            if (matName.Contains("Brass"))
            {
                return GetSolidPropMaterial("Brass", new Color(0.72f, 0.56f, 0.22f), 0.88f, 0.65f);
            }

            if (matName.Contains("RedBakelite"))
            {
                return GetSolidPropMaterial("RedBakelite", new Color(0.48f, 0.07f, 0.06f), 0.05f, 0.62f);
            }

            return null;
        }

        private static Material GetPropEmissiveGlassMaterial()
        {
            const string key = "Props/Prop_RibbedGlass_Translucent";
            if (materialCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Material baseMat = GetPbrMaterial("Props/Prop_RibbedGlass", new Color(0.98f, 0.92f, 0.80f), 0.04f, 0.92f, false, 1.35f);
            var mat = new Material(baseMat) { name = "Mat_Terrain_Prop_RibbedGlass_Translucent" };
            mat.color = new Color(0.98f, 0.92f, 0.80f, 0.34f);
            mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
            mat.SetFloat("_Glossiness", 0.92f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(1.0f, 0.74f, 0.38f) * 0.35f);
            materialCache[key] = mat;
            return mat;
        }

        private static Material GetPropFilamentMaterial()
        {
            const string key = "Props/Solid_InnerFilament";
            if (materialCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            var mat = new Material(Shader.Find("Standard")) { name = "Mat_Terrain_Prop_InnerFilament" };
            mat.color = new Color(1.0f, 0.82f, 0.45f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(1.0f, 0.72f, 0.30f) * 3.0f);
            materialCache[key] = mat;
            return mat;
        }

        private static Material GetSolidPropMaterial(string keySuffix, Color color, float metallic, float gloss)
        {
            string key = $"Props/Solid_{keySuffix}";
            if (materialCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            var mat = new Material(Shader.Find("Standard")) { name = $"Mat_Terrain_Prop_{keySuffix}" };
            mat.color = color;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Glossiness", gloss);
            materialCache[key] = mat;
            return mat;
        }
    }
}
