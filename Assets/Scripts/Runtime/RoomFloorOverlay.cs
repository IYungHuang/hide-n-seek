using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace HideNSeek
{
    public enum FloorOverlayKind
    {
        None = 0,
        ChapelFlagstone = 1,       // SubterraneanChapel: dark broken square stone flagstones
        ClinicalMoldyTile = 2,     // QuarantineWard / SubterraneanLavatory: damp mildewed square PVC/ceramic tiles + central drain
        IndustrialSteelDeck = 3,   // Observatory / Utility / CagedInspection / BlackoutSubstation: square anti-slip steel plates + cable trench
        DarkConcreteGrate = 4      // DrillingTunnel / FloodedPump: dark industrial concrete + central slatted drainage grate
    }

    /// <summary>
    /// Non-hexagonal architectural floor overlay mounted under <see cref="Room.transform"/> at y = +0.012m.
    /// Moves and rotates seamlessly with B-029 reconfiguration, carries zero colliders (relying on the room's
    /// underlying FloorCollider), and replaces the visual 3D hex honeycomb floor with grounded archetype-specific
    /// procedural PBR flooring. When <c>hasSpikes</c> is true, the overlay shrinks slightly and switches to a
    /// perforated grating cutout so rising floor spikes are never visually occluded.
    /// </summary>
    public static class RoomFloorOverlay
    {
        public const float OverlayHeightY = 0.032f;
        private const float StripOverlayY = 0.006f; // Relative to overlay root -> y = +0.038m

        private static readonly Dictionary<int, Material> materialCache = new Dictionary<int, Material>();
        private static Material drainChannelMat;
        private static Material cableTrenchMat;
        private static Material slattedGrateMat;
        private static Material thresholdPlateMat;

        public static FloorOverlayKind KindFor(RoomArchetypeId archetype)
        {
            switch (archetype)
            {
                case RoomArchetypeId.SubterraneanChapel:
                    return FloorOverlayKind.ChapelFlagstone;
                case RoomArchetypeId.QuarantineWard:
                case RoomArchetypeId.SubterraneanLavatory:
                    return FloorOverlayKind.ClinicalMoldyTile;
                case RoomArchetypeId.Observatory:
                case RoomArchetypeId.Utility:
                case RoomArchetypeId.CagedInspection:
                case RoomArchetypeId.BlackoutSubstation:
                    return FloorOverlayKind.IndustrialSteelDeck;
                case RoomArchetypeId.DrillingTunnel:
                case RoomArchetypeId.FloodedPump:
                    return FloorOverlayKind.DarkConcreteGrate;
                case RoomArchetypeId.VentilationAtrium:
                default:
                    return FloorOverlayKind.None;
            }
        }

        public static GameObject BuildFor(
            Room room,
            RoomArchetypeId archetype,
            float hexRadius,
            float axisYaw,
            bool hasSpikes)
        {
            if (room == null)
            {
                return null;
            }

            Transform existing = room.transform.Find("FloorOverlay");
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            FloorOverlayKind kind = KindFor(archetype);
            if (kind == FloorOverlayKind.None)
            {
                return null;
            }

            float radius = hexRadius > 0.5f ? hexRadius : (room.Size > 0.5f ? room.Size : 7.5f);
            // Inset slightly inside hex walls; shrink further if spikes are present so spike edge-slots stay clear
            float slabRadius = hasSpikes ? Mathf.Max(1.0f, radius * 0.88f) : Mathf.Max(1.0f, radius - 0.14f);

            var root = new GameObject("FloorOverlay");
            root.layer = 0;
            root.transform.SetParent(room.transform, false);
            root.transform.localPosition = new Vector3(0f, OverlayHeightY, 0f);
            root.transform.localRotation = Quaternion.identity;

            // Main non-hex tiled PBR floor slab (hex-trimmed to room walls, UVs aligned to axisYaw)
            var slabGo = new GameObject($"FloorSlab_{kind}");
            slabGo.layer = 0;
            slabGo.transform.SetParent(root.transform, false);
            slabGo.transform.localPosition = Vector3.zero;
            slabGo.transform.localRotation = Quaternion.identity;

            MeshFilter mf = slabGo.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildHexFloorMesh(slabRadius, axisYaw, TileMetersFor(kind));

            MeshRenderer mr = slabGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetFloorMaterial(kind, hasSpikes);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;

            // Archetype-specific linear floor accent strip + weathered RustedDiamondPlate doorway threshold plates
            // Skip solid strip when hasSpikes is true so spikes never clip through an opaque channel
            if (!hasSpikes)
            {
                BuildLinearAccentStrip(root.transform, kind, slabRadius, axisYaw);
                BuildDoorwayThresholdPlates(root.transform, slabRadius);
            }

            return root;
        }

        private static void BuildDoorwayThresholdPlates(Transform parent, float slabRadius)
        {
            EnsureAccentMaterials();
            if (thresholdPlateMat == null)
            {
                return;
            }

            // Place weathered RustedDiamondPlate industrial steel threshold plates across all 6 doorway seams
            float plateDist = Mathf.Max(2.5f, slabRadius * 0.866f - 0.42f);
            for (int e = 0; e < 6; e++)
            {
                float rad = Mathf.Deg2Rad * (e * 60f);
                Vector3 pos = new Vector3(Mathf.Cos(rad) * plateDist, 0.010f, Mathf.Sin(rad) * plateDist);
                Quaternion rot = Quaternion.LookRotation(new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)), Vector3.up);
                AddStripQuad(parent, $"DoorThresholdPlate_{e}", pos, rot, 2.05f, 0.96f, thresholdPlateMat, 1.0f, 0.65f);
            }
        }

        private static float TileMetersFor(FloorOverlayKind kind)
        {
            switch (kind)
            {
                case FloorOverlayKind.ChapelFlagstone: return 2.4f;
                case FloorOverlayKind.ClinicalMoldyTile: return 1.6f;
                case FloorOverlayKind.IndustrialSteelDeck: return 2.0f;
                case FloorOverlayKind.DarkConcreteGrate: return 2.6f;
                default: return 2.0f;
            }
        }

        private static void BuildLinearAccentStrip(Transform parent, FloorOverlayKind kind, float slabRadius, float axisYaw)
        {
            EnsureAccentMaterials();

            float stripLen = Mathf.Max(2.0f, slabRadius * 1.45f);
            Quaternion yawRot = Quaternion.Euler(0f, axisYaw, 0f);

            switch (kind)
            {
                case FloorOverlayKind.ClinicalMoldyTile:
                    // Central linear recessed steel floor drainage channel
                    AddStripQuad(parent, "ClinicalDrainChannel", Vector3.zero, yawRot, 0.34f, stripLen, drainChannelMat, 0.34f, 1.2f);
                    break;

                case FloorOverlayKind.IndustrialSteelDeck:
                    // Twin recessed straight cable trench channels flanking the center spine
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 offset = yawRot * new Vector3(side * 1.35f, 0f, 0f);
                        AddStripQuad(parent, $"CableTrench_{side}", offset, yawRot, 0.38f, stripLen * 0.92f, cableTrenchMat, 0.38f, 1.5f);
                    }
                    break;

                case FloorOverlayKind.DarkConcreteGrate:
                    // Wide central linear slatted steel drainage grate
                    AddStripQuad(parent, "TunnelDrainGrate", Vector3.zero, yawRot, 0.72f, stripLen, slattedGrateMat, 0.72f, 1.0f);
                    break;
            }
        }

        private static void AddStripQuad(
            Transform parent,
            string name,
            Vector3 localPos,
            Quaternion yawRot,
            float width,
            float length,
            Material mat,
            float tileW,
            float tileL)
        {
            GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Quad);
            strip.name = name;
            strip.layer = 0;
            Object.DestroyImmediate(strip.GetComponent<Collider>());
            strip.transform.SetParent(parent, false);
            strip.transform.localPosition = new Vector3(localPos.x, StripOverlayY, localPos.z);
            strip.transform.localRotation = yawRot * Quaternion.Euler(90f, 0f, 0f);
            strip.transform.localScale = new Vector3(width, length, 1f);

            Renderer r = strip.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                Vector4 st = new Vector4(Mathf.Max(1f, width / tileW), Mathf.Max(1f, length / tileL), 0f, 0f);
                block.SetVector("_MainTex_ST", st);
                block.SetVector("_BumpMap_ST", st);
                block.SetVector("_MetallicGlossMap_ST", st);
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// Builds a flat pointy-top hex polygon (vertices at 30 + k*60 deg matching RoomArchitecturalTrim)
        /// with planar UVs rotated by <paramref name="axisYaw"/> so square tiles/flagstones/steel plates
        /// align cleanly with the room's interior architectural axis.
        /// </summary>
        private static Mesh BuildHexFloorMesh(float radius, float axisYaw, float metersPerTile)
        {
            var mesh = new Mesh { name = "RoomFloorOverlayHex" };
            var verts = new Vector3[7];
            var normals = new Vector3[7];
            var tangents = new Vector4[7];
            var uvs = new Vector2[7];

            float yawRad = -axisYaw * Mathf.Deg2Rad;
            float cosY = Mathf.Cos(yawRad);
            float sinY = Mathf.Sin(yawRad);
            float invTile = 1f / Mathf.Max(0.25f, metersPerTile);
            var tangent = new Vector4(cosY, 0f, sinY, 1f);

            verts[0] = Vector3.zero;
            normals[0] = Vector3.up;
            tangents[0] = tangent;
            uvs[0] = Vector2.zero;

            for (int k = 0; k < 6; k++)
            {
                float rad = Mathf.Deg2Rad * (30f + k * 60f);
                float x = Mathf.Cos(rad) * radius;
                float z = Mathf.Sin(rad) * radius;
                verts[k + 1] = new Vector3(x, 0f, z);
                normals[k + 1] = Vector3.up;
                tangents[k + 1] = tangent;

                float ux = (x * cosY - z * sinY) * invTile;
                float uz = (x * sinY + z * cosY) * invTile;
                uvs[k + 1] = new Vector2(ux, uz);
            }

            // Counter-clockwise when viewed from +Y (Unity front-face up)
            var tris = new int[18];
            for (int k = 0; k < 6; k++)
            {
                int next = (k + 1) % 6;
                tris[k * 3 + 0] = 0;
                tris[k * 3 + 1] = next + 1;
                tris[k * 3 + 2] = k + 1;
            }

            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material GetFloorMaterial(FloorOverlayKind kind, bool perforatedForSpikes)
        {
            int key = ((int)kind << 1) | (perforatedForSpikes ? 1 : 0);
            if (materialCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            if (!perforatedForSpikes)
            {
                string pbrKey = null;
                Color tint = Color.white;
                float metal = 0.08f;
                float gloss = 0.42f;
                float bump = 1.0f;
                switch (kind)
                {
                    case FloorOverlayKind.IndustrialSteelDeck:
                        pbrKey = "TerrazzoInstitutionalFloor";
                        tint = new Color(0.64f, 0.66f, 0.62f);
                        metal = 0.08f;
                        gloss = 0.44f;
                        bump = 0.95f;
                        break;
                    case FloorOverlayKind.ChapelFlagstone:
                        pbrKey = "WeatheredCathedralStone";
                        tint = new Color(0.58f, 0.52f, 0.48f);
                        metal = 0.06f;
                        gloss = 0.26f;
                        bump = 1.15f;
                        break;
                    case FloorOverlayKind.ClinicalMoldyTile:
                        pbrKey = "StainedGlazedTile";
                        tint = new Color(0.62f, 0.68f, 0.64f);
                        metal = 0.06f;
                        gloss = 0.58f;
                        bump = 1.05f;
                        break;
                }

                if (pbrKey != null)
                {
                    Material pbr = TerrainArtCatalog.GetPbrMaterial(pbrKey, tint, metal, gloss, false, bump);
                    if (pbr != null && pbr.mainTexture != null)
                    {
                        Material inst = new Material(pbr) { name = $"Mat_FloorOverlay_{kind}_PBR" };
                        inst.DisableKeyword("_EMISSION");
                        materialCache[key] = inst;
                        return inst;
                    }
                }
            }

            Shader standard = Shader.Find("Standard");
            var mat = new Material(standard)
            {
                name = $"Mat_FloorOverlay_{kind}{(perforatedForSpikes ? "_Spikes" : "")}"
            };

            BuildProceduralTextures(kind, perforatedForSpikes, out Texture2D albedo, out Texture2D normal, out Texture2D metallicGloss);

            mat.SetTexture("_MainTex", albedo);
            mat.color = Color.white;
            mat.DisableKeyword("_EMISSION");

            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", kind == FloorOverlayKind.ChapelFlagstone ? 1.15f : 0.95f);

            mat.EnableKeyword("_METALLICGLOSSMAP");
            mat.SetTexture("_MetallicGlossMap", metallicGloss);
            mat.SetFloat("_Metallic", 1.0f);
            mat.SetFloat("_GlossMapScale", 1.0f);

            if (perforatedForSpikes)
            {
                mat.SetFloat("_Mode", 1f);
                mat.SetFloat("_Cutoff", 0.5f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.DisableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = 2450;
            }

            materialCache[key] = mat;
            return mat;
        }

        private static void EnsureAccentMaterials()
        {
            if (drainChannelMat != null)
            {
                return;
            }

            drainChannelMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "FloorMetalGrating", new Color(0.16f, 0.19f, 0.20f), 0.78f, 0.42f, false, 1.05f));

            cableTrenchMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "CorrugatedShutter", new Color(0.14f, 0.16f, 0.18f), 0.72f, 0.36f, false, 1.0f));

            slattedGrateMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "FloorMetalGrating", new Color(0.18f, 0.20f, 0.21f), 0.82f, 0.44f, false, 1.15f));

            thresholdPlateMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "RustedDiamondPlate", new Color(0.42f, 0.40f, 0.38f), 0.72f, 0.42f, false, 1.15f));
        }

        private static void BuildProceduralTextures(
            FloorOverlayKind kind,
            bool perforatedForSpikes,
            out Texture2D albedoTex,
            out Texture2D normalTex,
            out Texture2D metGlossTex)
        {
            const int sz = 256;
            albedoTex = new Texture2D(sz, sz, TextureFormat.RGBA32, true, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            normalTex = new Texture2D(sz, sz, TextureFormat.RGBA32, true, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            metGlossTex = new Texture2D(sz, sz, TextureFormat.RGBA32, true, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };

            var height = new float[sz * sz];
            var albedo = new Color32[sz * sz];
            var metGloss = new Color32[sz * sz];

            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    int idx = y * sz + x;
                    float nFine = ValueNoise(x, y, 7);
                    float nCoarse = ValueNoise(x >> 3, y >> 3, 19);
                    float nMacro = ValueNoise(x >> 5, y >> 5, 41);

                    // Perforated square spike-slot aperture when room has spikes
                    byte alpha = 255;
                    if (perforatedForSpikes)
                    {
                        int gx = x & 31;
                        int gy = y & 31;
                        if (gx >= 8 && gx < 24 && gy >= 8 && gy < 24)
                        {
                            alpha = 0;
                        }
                    }

                    float h = 0.5f;
                    float r = 0.20f, g = 0.20f, b = 0.20f;
                    float metallic = 0.05f;
                    float smooth = 0.20f;

                    switch (kind)
                    {
                        case FloorOverlayKind.ChapelFlagstone:
                        {
                            // Staggered large dark stone flagstones with deep mortar joints & subtle cracks
                            int row = y / 64;
                            int sx = (x + (row & 1) * 48) & 255;
                            int lx = sx % 96;
                            int ly = y % 64;
                            bool joint = lx < 3 || ly < 3;
                            float blockHash = Hash01(sx / 96, row, 103);
                            float crack = Mathf.Abs(Mathf.Sin((x * 0.09f + y * 0.07f) + nCoarse * 3.2f)) < 0.025f && nMacro > 0.52f ? 1f : 0f;

                            if (joint)
                            {
                                h = 0.12f;
                                r = 0.07f; g = 0.07f; b = 0.065f;
                                smooth = 0.08f;
                            }
                            else
                            {
                                h = 0.62f + (nFine - 0.5f) * 0.14f + (nCoarse - 0.5f) * 0.16f - crack * 0.30f;
                                float tone = 0.15f + blockHash * 0.07f + (nCoarse - 0.5f) * 0.04f - crack * 0.05f;
                                r = tone * 1.02f;
                                g = tone * 0.98f;
                                b = tone * 0.94f;
                                metallic = 0.04f;
                                smooth = 0.16f + nMacro * 0.10f;
                            }
                            break;
                        }

                        case FloorOverlayKind.ClinicalMoldyTile:
                        {
                            // Damp mildewed 1965 square clinical PVC / small ceramic tiles
                            const int tile = 32;
                            int lx = x % tile;
                            int ly = y % tile;
                            bool grout = lx < 2 || ly < 2;
                            float tileTint = Hash01(x / tile, y / tile, 211);
                            float mold = Mathf.Clamp01((nMacro - 0.54f) * 2.6f) * (0.5f + 0.5f * nCoarse);

                            if (grout)
                            {
                                h = 0.18f;
                                r = 0.09f; g = 0.11f; b = 0.09f;
                                smooth = 0.10f;
                            }
                            else
                            {
                                h = 0.68f + (nFine - 0.5f) * 0.04f;
                                float baseVal = 0.24f + tileTint * 0.05f - mold * 0.11f;
                                r = baseVal * 0.90f;
                                g = baseVal * 1.04f - mold * 0.02f;
                                b = baseVal * 0.95f - mold * 0.05f;
                                metallic = 0.03f;
                                // Damp clinical sheen on tiles, matte on mold patches
                                smooth = Mathf.Clamp(0.42f - mold * 0.26f + (nCoarse - 0.5f) * 0.08f, 0.12f, 0.48f);
                            }
                            break;
                        }

                        case FloorOverlayKind.IndustrialSteelDeck:
                        {
                            // Square bolted anti-slip diamond-tread steel deck plates
                            const int plate = 64;
                            int lx = x % plate;
                            int ly = y % plate;
                            bool seam = lx < 2 || ly < 2;
                            bool bolt = (lx == 6 || lx == plate - 6) && (ly == 6 || ly == plate - 6);
                            // Diamond tread pattern
                            int dx = (x & 15) - 8;
                            int dy = (y & 15) - 8;
                            bool tread = (((x >> 4) + (y >> 4)) & 1) == 0
                                ? (Mathf.Abs(dx) <= 1 && Mathf.Abs(dy) <= 4)
                                : (Mathf.Abs(dy) <= 1 && Mathf.Abs(dx) <= 4);

                            if (seam)
                            {
                                h = 0.15f;
                                r = 0.08f; g = 0.09f; b = 0.10f;
                                metallic = 0.55f;
                                smooth = 0.18f;
                            }
                            else
                            {
                                float plateVar = Hash01(x / plate, y / plate, 307);
                                h = 0.54f + (tread ? 0.24f : 0f) + (bolt ? 0.28f : 0f) + (nFine - 0.5f) * 0.05f;
                                float wear = 0.19f + plateVar * 0.04f + (tread ? 0.035f : 0f) - nMacro * 0.04f;
                                r = wear * 0.94f;
                                g = wear * 1.00f;
                                b = wear * 1.06f;
                                metallic = 0.72f - nMacro * 0.18f;
                                smooth = 0.34f + (tread ? 0.08f : 0f) - nMacro * 0.10f;
                            }
                            break;
                        }

                        case FloorOverlayKind.DarkConcreteGrate:
                        default:
                        {
                            // Dark poured industrial concrete with expansion joints & damp oil/water darkening
                            bool joint = (x % 128 < 2) || (y % 128 < 2);
                            float dampPatch = Mathf.Clamp01((nMacro - 0.52f) * 2.4f);

                            if (joint)
                            {
                                h = 0.16f;
                                r = 0.07f; g = 0.075f; b = 0.08f;
                                smooth = 0.12f;
                            }
                            else
                            {
                                h = 0.55f + (nFine - 0.5f) * 0.22f + (nCoarse - 0.5f) * 0.18f;
                                float baseVal = 0.17f + (nCoarse - 0.5f) * 0.045f - dampPatch * 0.055f;
                                r = baseVal * 0.96f;
                                g = baseVal * 0.98f;
                                b = baseVal * 1.02f;
                                metallic = 0.06f;
                                smooth = 0.15f + dampPatch * 0.28f;
                            }
                            break;
                        }
                    }

                    height[idx] = h;
                    albedo[idx] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                        alpha);
                    byte mByte = (byte)Mathf.Clamp(Mathf.RoundToInt(metallic * 255f), 0, 255);
                    byte sByte = (byte)Mathf.Clamp(Mathf.RoundToInt(smooth * 255f), 0, 255);
                    metGloss[idx] = new Color32(mByte, mByte, mByte, sByte);
                }
            }

            // Sobel height-to-tangent-space normal map (alpha=255 works with both RGB & DXT5nm Standard shader unpacking)
            var normals = new Color32[sz * sz];
            const float strength = 2.6f;
            for (int y = 0; y < sz; y++)
            {
                int ym = (y - 1 + sz) & (sz - 1);
                int yp = (y + 1) & (sz - 1);
                for (int x = 0; x < sz; x++)
                {
                    int xm = (x - 1 + sz) & (sz - 1);
                    int xp = (x + 1) & (sz - 1);

                    float dx = (height[y * sz + xp] - height[y * sz + xm]) * strength;
                    float dy = (height[yp * sz + x] - height[ym * sz + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;

                    normals[y * sz + x] = new Color32(
                        (byte)Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f),
                        (byte)Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f),
                        (byte)Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f),
                        255);
                }
            }

            albedoTex.SetPixels32(albedo);
            albedoTex.Apply(true, false);

            normalTex.SetPixels32(normals);
            normalTex.Apply(true, false);

            metGlossTex.SetPixels32(metGloss);
            metGlossTex.Apply(true, false);
        }

        private static float ValueNoise(int x, int y, int seed)
        {
            return Hash01(x, y, seed);
        }

        private static float Hash01(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFu) / 65535f;
        }
    }
}
