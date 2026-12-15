using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public enum RoomTrimStyle
    {
        Industrial = 0,
        Clinical = 1,
        Chapel = 2
    }

    public struct RoomTrimSpec
    {
        public float HexRadius;
        public float WallHeight;
        /// <summary>Total ceiling height (>= WallHeight). When higher than WallHeight, an upper clerestory/vault band seamlessly closes the gap above 4m door frames.</summary>
        public float CeilingHeight;
        public float WallThickness;
        /// <summary>Per-edge half-opening width along the edge from midpoint (length 6, optional).</summary>
        public float[] EdgeHalfGaps;
        /// <summary>6-bit mask of edges completely opened to merge adjacent rooms into a multi-hex Mega Chamber.</summary>
        public int OpenEdgeMask;
        public RoomTrimStyle Style;
        public int Seed;

        public float EffectiveCeilingHeight => Mathf.Max(WallHeight, CeilingHeight);

        public static RoomTrimSpec DefaultFor(Room room, RoomTrimStyle style, int seed, float wallHeight = 4.0f, float wallThickness = 0.5f, float[] edgeHalfGaps = null, float ceilingHeight = 0f, int openEdgeMask = 0)
        {
            float radius = (room != null && room.Size > 0.5f) ? room.Size : 7.5f;
            float wh = Mathf.Max(2.4f, wallHeight);
            float ch = ceilingHeight > wh ? ceilingHeight : wh;
            return new RoomTrimSpec
            {
                HexRadius = radius,
                WallHeight = wh,
                CeilingHeight = ch,
                WallThickness = Mathf.Max(0.1f, wallThickness),
                EdgeHalfGaps = edgeHalfGaps,
                OpenEdgeMask = openEdgeMask,
                Style = style,
                Seed = seed
            };
        }
    }

    /// <summary>
    /// Procedural architectural oppression trim attached as a child of a <see cref="Room"/>:
    /// hexagonal corner columns, moisture baseboards, upper wall conduits, ceiling I-beams,
    /// and hanging catenary cable bundles. Zero colliders; batched into 4 static meshes per room;
    /// ceiling beams and cables live on <see cref="GrayboxLayers.Ceiling"/> so top-down map/god cameras stay unobstructed.
    /// Automatically scales to any room radius and wall height, and follows <see cref="RoomPlatform"/> moves/rotations.
    /// </summary>
    public sealed class RoomArchitecturalTrim : MonoBehaviour
    {
        public const float DefaultDoorHalfGap = 1.15f;
        public const float BaseboardHeight = 0.18f;
        public const float BaseboardDepth = 0.045f;
        public const float ColumnWidth = 0.24f;
        public const float CeilingBeamDepth = 0.16f;
        public const float MinCableClearanceY = 2.75f;

        private static readonly Dictionary<string, Material> trimMaterials = new Dictionary<string, Material>();

        private readonly List<Mesh> ownedMeshes = new List<Mesh>(4);
        private GameObject trimRoot;

        public RoomTrimSpec Spec { get; private set; }
        public GameObject TrimRoot => trimRoot;

        public static float CeilingHeightFor(RoomArchetypeId archetype)
        {
            switch (archetype)
            {
                case RoomArchetypeId.VentilationAtrium:
                    return 12.5f; // Monumental 3-hex central ventilation shaft with rotating fan blades
                case RoomArchetypeId.SubterraneanChapel:
                    return 8.5f; // Monumental vaulted cathedral ceiling (megalophobia release)
                case RoomArchetypeId.SubterraneanLavatory:
                case RoomArchetypeId.QuarantineWard:
                case RoomArchetypeId.DrillingTunnel:
                    return 4.0f; // Oppressive low ceiling (with suspended racks/pipes at 3.25-3.58m)
                default:
                    return 5.2f; // Standard industrial facility vault
            }
        }

        public static RoomTrimStyle StyleForArchetype(RoomArchetypeId archetype)
        {
            switch (archetype)
            {
                case RoomArchetypeId.Observatory:
                case RoomArchetypeId.QuarantineWard:
                case RoomArchetypeId.SubterraneanLavatory:
                    return RoomTrimStyle.Clinical;
                case RoomArchetypeId.SubterraneanChapel:
                    return RoomTrimStyle.Chapel;
                default:
                    return RoomTrimStyle.Industrial;
            }
        }

        public static RoomArchitecturalTrim BuildFor(Room room, RoomTrimSpec spec)
        {
            if (room == null)
            {
                return null;
            }

            RoomArchitecturalTrim trim = room.GetComponent<RoomArchitecturalTrim>() ?? room.gameObject.AddComponent<RoomArchitecturalTrim>();
            trim.Rebuild(spec);
            return trim;
        }

        public void Rebuild(RoomTrimSpec spec)
        {
            Clear();
            Spec = spec;

            float radius = Mathf.Max(1.5f, spec.HexRadius);
            float wallHeight = Mathf.Max(2.4f, spec.WallHeight);
            float ceilingHeight = Mathf.Max(wallHeight, spec.CeilingHeight);
            float wallInnerInset = Mathf.Max(0.05f, spec.WallThickness * 0.5f);

            // Pointy-top hex vertices: angle(k) = 30 + k * 60 deg.
            // Inner wall corner radius accounts for wallInnerInset along each edge normal (cos 30 = sqrt(3)/2).
            float innerCornerRadius = Mathf.Max(0.8f, radius - wallInnerInset * (2f / Mathf.Sqrt(3f)));
            var outerVerts = new Vector3[6];
            var innerVerts = new Vector3[6];
            for (int k = 0; k < 6; k++)
            {
                float rad = Mathf.Deg2Rad * (30f + k * 60f);
                Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                outerVerts[k] = dir * radius;
                innerVerts[k] = dir * innerCornerRadius;
            }

            trimRoot = new GameObject("ArchitecturalTrim");
            trimRoot.transform.SetParent(transform, false);
            trimRoot.transform.localPosition = Vector3.zero;
            trimRoot.transform.localRotation = Quaternion.identity;

            var steelWallMesh = new TrimMeshBuilder();
            var baseboardMesh = new TrimMeshBuilder();
            var ceilingBeamMesh = new TrimMeshBuilder();
            var cableMesh = new TrimMeshBuilder();

            BuildCornerColumns(steelWallMesh, innerVerts, ceilingHeight, spec.Style);
            BuildWallBaseboardsAndConduits(steelWallMesh, baseboardMesh, outerVerts, wallInnerInset, wallHeight, spec.EdgeHalfGaps, spec.OpenEdgeMask);
            if (ceilingHeight > wallHeight + 0.05f)
            {
                BuildUpperVaultBand(ceilingBeamMesh, outerVerts, wallInnerInset, wallHeight, ceilingHeight, spec.OpenEdgeMask);
            }
            BuildCeilingBeams(ceilingBeamMesh, innerVerts, ceilingHeight, spec.Style, spec.Seed, spec.OpenEdgeMask);
            BuildCatenaryCables(cableMesh, innerVerts, ceilingHeight, spec.Style, spec.Seed);

            CreatePart("Trim_StructuralSteel", steelWallMesh, GetSteelMaterial(spec.Style), gameObject.layer, castShadows: true);
            CreatePart("Trim_Baseboards", baseboardMesh, GetBaseboardMaterial(spec.Style), gameObject.layer, castShadows: false);
            CreatePart("Trim_CeilingBeams", ceilingBeamMesh, GetCeilingBeamMaterial(spec.Style), GrayboxLayers.Ceiling, castShadows: false);
            CreatePart("Trim_CatenaryCables", cableMesh, GetCableMaterial(spec.Style), GrayboxLayers.Ceiling, castShadows: false);
        }

        public void Clear()
        {
            if (trimRoot != null)
            {
                DestroyImmediate(trimRoot);
                trimRoot = null;
            }

            for (int i = 0; i < ownedMeshes.Count; i++)
            {
                if (ownedMeshes[i] != null)
                {
                    DestroyImmediate(ownedMeshes[i]);
                }
            }
            ownedMeshes.Clear();
        }

        private void OnDestroy()
        {
            Clear();
        }

        private void CreatePart(string partName, TrimMeshBuilder builder, Material mat, int layer, bool castShadows)
        {
            if (builder.IsEmpty)
            {
                return;
            }

            Mesh mesh = builder.ToMesh(partName);
            ownedMeshes.Add(mesh);

            var go = new GameObject(partName);
            go.layer = layer;
            go.transform.SetParent(trimRoot.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = castShadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void BuildCornerColumns(TrimMeshBuilder builder, Vector3[] innerVerts, float wallHeight, RoomTrimStyle style)
        {
            float colW = style == RoomTrimStyle.Chapel ? ColumnWidth * 1.18f : ColumnWidth;
            float baseH = 0.28f;
            float capH = style == RoomTrimStyle.Chapel ? 0.34f : 0.24f;
            float pullIn = colW * 0.42f;

            for (int k = 0; k < 6; k++)
            {
                Vector3 radialOut = innerVerts[k].normalized;
                Vector3 pos = innerVerts[k] - radialOut * pullIn;
                Quaternion rot = Quaternion.LookRotation(-radialOut, Vector3.up);

                // Main vertical shaft
                builder.AddBox(
                    new Vector3(pos.x, wallHeight * 0.5f, pos.z),
                    new Vector3(colW, wallHeight, colW),
                    rot);

                // Base steel plinth / shoe
                builder.AddBox(
                    new Vector3(pos.x, baseH * 0.5f, pos.z),
                    new Vector3(colW * 1.32f, baseH, colW * 1.32f),
                    rot);

                // Top beam bracket / capital
                builder.AddBox(
                    new Vector3(pos.x, wallHeight - capH * 0.5f, pos.z),
                    new Vector3(colW * 1.38f, capH, colW * 1.38f),
                    rot);
            }
        }

        private static void BuildWallBaseboardsAndConduits(
            TrimMeshBuilder steelBuilder,
            TrimMeshBuilder baseboardBuilder,
            Vector3[] outerVerts,
            float wallInnerInset,
            float wallHeight,
            float[] edgeHalfGaps,
            int openEdgeMask)
        {
            float conduitLowY = Mathf.Min(2.42f, wallHeight * 0.62f);
            float conduitHighY = conduitLowY + 0.10f;
            float conduitRadius = 0.018f;
            float cornerClearance = ColumnWidth * 0.95f;
            float doorClearanceMargin = 0.04f;

            for (int e = 0; e < 6; e++)
            {
                if ((openEdgeMask & (1 << e)) != 0)
                {
                    continue;
                }
                Vector3 a = outerVerts[e];
                Vector3 b = outerVerts[(e + 1) % 6];
                Vector3 edgeVec = b - a;
                float edgeLen = edgeVec.magnitude;
                if (edgeLen < 1.0f)
                {
                    continue;
                }

                Vector3 along = edgeVec / edgeLen;
                Vector3 mid = (a + b) * 0.5f;
                Vector3 inward = (-mid).normalized;
                Quaternion wallRot = Quaternion.LookRotation(inward, Vector3.up);

                float halfGap = (edgeHalfGaps != null && e < edgeHalfGaps.Length && edgeHalfGaps[e] > 0f)
                    ? edgeHalfGaps[e]
                    : DefaultDoorHalfGap;
                halfGap += doorClearanceMargin;

                float halfLen = edgeLen * 0.5f;
                float usableSpan = halfLen - halfGap - cornerClearance;
                if (usableSpan <= 0.15f)
                {
                    continue;
                }

                // Left fixed wall segment (-along) and right fixed wall segment (+along)
                for (int side = -1; side <= 1; side += 2)
                {
                    float segCenterOffset = side * (halfGap + usableSpan * 0.5f);
                    Vector3 segWallFace = mid + along * segCenterOffset + inward * wallInnerInset;

                    // 1. Moisture baseboard
                    Vector3 baseboardCenter = segWallFace + inward * (BaseboardDepth * 0.5f) + Vector3.up * (BaseboardHeight * 0.5f);
                    baseboardBuilder.AddBox(baseboardCenter, new Vector3(usableSpan, BaseboardHeight, BaseboardDepth), wallRot);

                    // 2. Dual horizontal wall conduits + mounting clamps
                    Vector3 conduitBase = segWallFace + inward * (conduitRadius + 0.012f);
                    steelBuilder.AddBox(
                        conduitBase + Vector3.up * conduitLowY,
                        new Vector3(usableSpan, conduitRadius * 2f, conduitRadius * 2f),
                        wallRot);
                    steelBuilder.AddBox(
                        conduitBase + Vector3.up * conduitHighY,
                        new Vector3(usableSpan, conduitRadius * 2f, conduitRadius * 2f),
                        wallRot);

                    int clampCount = Mathf.Max(2, Mathf.FloorToInt(usableSpan / 1.15f) + 1);
                    for (int c = 0; c < clampCount; c++)
                    {
                        float t = clampCount == 1 ? 0.5f : (float)c / (clampCount - 1);
                        float alongOffset = Mathf.Lerp(-usableSpan * 0.42f, usableSpan * 0.42f, t);
                        Vector3 clampPos = segWallFace + along * alongOffset + inward * 0.024f + Vector3.up * ((conduitLowY + conduitHighY) * 0.5f);
                        steelBuilder.AddBox(clampPos, new Vector3(0.045f, 0.17f, 0.048f), wallRot);
                    }
                }
            }
        }

        private static void BuildUpperVaultBand(
            TrimMeshBuilder builder,
            Vector3[] outerVerts,
            float wallInnerInset,
            float wallHeight,
            float ceilingHeight,
            int openEdgeMask)
        {
            float bandBottom = wallHeight - 0.04f;
            float bandHeight = (ceilingHeight - bandBottom) + 0.04f;
            float bandCenterY = bandBottom + bandHeight * 0.5f;
            float bandThickness = 0.24f;

            for (int e = 0; e < 6; e++)
            {
                Vector3 a = outerVerts[e];
                Vector3 b = outerVerts[(e + 1) % 6];
                Vector3 edgeVec = b - a;
                float edgeLen = edgeVec.magnitude;
                if (edgeLen < 0.5f)
                {
                    continue;
                }

                Vector3 mid = (a + b) * 0.5f;
                Vector3 inward = (-mid).normalized;
                Quaternion wallRot = Quaternion.LookRotation(inward, Vector3.up);

                if ((openEdgeMask & (1 << e)) != 0)
                {
                    // Merged Mega Chamber open edge: leave entire 8.5m height open, add only a grand overhead arch header beam
                    float headerH = 0.42f;
                    Vector3 headerPos = mid + Vector3.up * (ceilingHeight - headerH * 0.5f);
                    builder.AddBox(headerPos, new Vector3(edgeLen + 0.1f, headerH, 0.36f), wallRot);
                    continue;
                }

                // Sits flush with the inner wall face so 4m doorways transition seamlessly into the upper vault.
                Vector3 pos = mid + inward * (wallInnerInset - bandThickness * 0.5f) + Vector3.up * bandCenterY;
                builder.AddBox(pos, new Vector3(edgeLen + 0.1f, bandHeight, bandThickness), wallRot);
            }
        }

        private static void BuildCeilingBeams(
            TrimMeshBuilder builder,
            Vector3[] innerVerts,
            float wallHeight,
            RoomTrimStyle style,
            int seed,
            int openEdgeMask)
        {
            float beamH = CeilingBeamDepth;
            float beamTopY = wallHeight - 0.005f;
            float beamCenterY = beamTopY - beamH * 0.5f;
            float flangeW = 0.22f;
            float flangeH = 0.032f;
            float webW = 0.075f;

            // Oppressive low suspended pipe/light rack in low-ceiling clinical wards (effective visual clearance ~3.55m)
            if (style == RoomTrimStyle.Clinical && wallHeight <= 4.15f)
            {
                float rackY = 3.58f;
                Vector3 pA = innerVerts[0] * 0.85f;
                Vector3 pB = innerVerts[3] * 0.85f;
                Vector3 dir = (pB - pA).normalized;
                Vector3 perp = Vector3.Cross(Vector3.up, dir).normalized;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 mid = perp * (side * 2.1f);
                    AddIBeam(builder, mid - dir * 4.8f, mid + dir * 4.8f, rackY, 0.12f, 0.16f, 0.025f, 0.055f);
                }
            }

            // 1. Hex perimeter ring beams linking the 6 corner columns
            for (int k = 0; k < 6; k++)
            {
                Vector3 p0 = innerVerts[k] * 0.96f;
                Vector3 p1 = innerVerts[(k + 1) % 6] * 0.96f;
                AddIBeam(builder, p0, p1, beamCenterY, beamH, flangeW * 0.85f, flangeH, webW);
            }

            // 2. Primary cross-ceiling I-beams (variant driven by style + room seed)
            int axis = ((seed % 3) + 3) % 3;
            Vector3 vA0 = innerVerts[axis] * 0.96f;
            Vector3 vA1 = innerVerts[(axis + 3) % 6] * 0.96f;

            if (style == RoomTrimStyle.Chapel)
            {
                // Cross-ribbed ceiling beams (two diagonals + central boss)
                Vector3 vB0 = innerVerts[(axis + 1) % 6] * 0.96f;
                Vector3 vB1 = innerVerts[(axis + 4) % 6] * 0.96f;
                AddIBeam(builder, vA0, vA1, beamCenterY, beamH, flangeW, flangeH, webW);
                AddIBeam(builder, vB0, vB1, beamCenterY, beamH, flangeW, flangeH, webW);
                builder.AddBox(new Vector3(0f, beamCenterY, 0f), new Vector3(0.55f, beamH * 1.05f, 0.55f), Quaternion.identity);
            }
            else
            {
                // Two parallel span beams framing the ceiling symmetrically off-center
                // (leaves central overhead corridor cleaner for lights and Plan E ducts)
                Vector3 spanDir = (vA1 - vA0).normalized;
                Vector3 perp = Vector3.Cross(Vector3.up, spanDir).normalized;
                float halfRadius = vA0.magnitude;
                float offset = halfRadius * 0.34f;
                float chordHalfLen = halfRadius * 0.78f;

                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 mid = perp * (side * offset);
                    AddIBeam(
                        builder,
                        mid - spanDir * chordHalfLen,
                        mid + spanDir * chordHalfLen,
                        beamCenterY,
                        beamH,
                        flangeW,
                        flangeH,
                        webW);
                }

                if (style == RoomTrimStyle.Industrial)
                {
                    // One center tie-beam at top flush height
                    AddIBeam(builder, vA0, vA1, beamCenterY + 0.02f, beamH * 0.75f, flangeW * 0.8f, flangeH * 0.85f, webW * 0.85f);
                }
            }
        }

        private static void AddIBeam(
            TrimMeshBuilder builder,
            Vector3 startXZ,
            Vector3 endXZ,
            float centerY,
            float totalH,
            float flangeW,
            float flangeH,
            float webW)
        {
            Vector3 delta = endXZ - startXZ;
            delta.y = 0f;
            float length = delta.magnitude;
            if (length < 0.25f)
            {
                return;
            }

            Vector3 mid = (startXZ + endXZ) * 0.5f;
            Quaternion rot = Quaternion.LookRotation(delta / length, Vector3.up);
            float webH = Mathf.Max(0.02f, totalH - flangeH * 2f);

            // Bottom flange
            builder.AddBox(
                new Vector3(mid.x, centerY - totalH * 0.5f + flangeH * 0.5f, mid.z),
                new Vector3(flangeW, flangeH, length),
                rot);

            // Top flange
            builder.AddBox(
                new Vector3(mid.x, centerY + totalH * 0.5f - flangeH * 0.5f, mid.z),
                new Vector3(flangeW, flangeH, length),
                rot);

            // Center web
            builder.AddBox(
                new Vector3(mid.x, centerY, mid.z),
                new Vector3(webW, webH, length),
                rot);
        }

        private static void BuildCatenaryCables(
            TrimMeshBuilder builder,
            Vector3[] innerVerts,
            float wallHeight,
            RoomTrimStyle style,
            int seed)
        {
            uint state = (uint)(seed * 747796405 + 2891336453);
            int cableCount = style == RoomTrimStyle.Industrial ? 4 : 2;
            float anchorY = wallHeight - CeilingBeamDepth - 0.04f;
            float maxSafeSag = Mathf.Max(0.12f, anchorY - MinCableClearanceY);

            int startCorner = (int)(NextHash(ref state) % 6);
            for (int i = 0; i < cableCount; i++)
            {
                int k0 = (startCorner + i * 2) % 6;
                int k1 = (k0 + 1) % 6;

                // Slight inward pull so cables hang naturally off the perimeter ring beam
                float rScale0 = 0.90f - 0.05f * NextFloat01(ref state);
                float rScale1 = 0.90f - 0.05f * NextFloat01(ref state);
                Vector3 p0 = new Vector3(innerVerts[k0].x * rScale0, anchorY, innerVerts[k0].z * rScale0);
                Vector3 p1 = new Vector3(innerVerts[k1].x * rScale1, anchorY, innerVerts[k1].z * rScale1);

                float desiredSag = Mathf.Lerp(0.32f, 0.72f, NextFloat01(ref state));
                float sag = Mathf.Min(desiredSag, maxSafeSag);
                float radius = Mathf.Lerp(0.018f, 0.030f, NextFloat01(ref state));

                builder.AddCatenaryTube(p0, p1, sag, radius, segments: 10, radialSides: 6);
            }
        }

        private static uint NextHash(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }

        private static float NextFloat01(ref uint state)
        {
            return (NextHash(ref state) & 0x00FFFFFFu) / 16777216f;
        }

        private static Material GetSteelMaterial(RoomTrimStyle style)
        {
            string key = $"TrimSteel_{style}";
            if (trimMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Color tint;
            float metallic;
            float gloss;
            switch (style)
            {
                case RoomTrimStyle.Clinical:
                    tint = new Color(0.24f, 0.30f, 0.28f, 1f);
                    metallic = 0.55f;
                    gloss = 0.42f;
                    break;
                case RoomTrimStyle.Chapel:
                    tint = new Color(0.18f, 0.16f, 0.15f, 1f);
                    metallic = 0.65f;
                    gloss = 0.30f;
                    break;
                default:
                    tint = new Color(0.22f, 0.24f, 0.25f, 1f);
                    metallic = 0.72f;
                    gloss = 0.38f;
                    break;
            }

            Material baseMat = TerrainArtCatalog.GetPbrMaterial("Props/Prop_CastIron", tint, metallic, gloss, false, 1.1f);
            var mat = new Material(baseMat) { name = key };
            mat.color = tint;
            mat.enableInstancing = true;
            trimMaterials[key] = mat;
            return mat;
        }

        private static Material GetBaseboardMaterial(RoomTrimStyle style)
        {
            string key = $"TrimBaseboard_{style}";
            if (trimMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Color tint = style == RoomTrimStyle.Clinical
                ? new Color(0.13f, 0.17f, 0.16f, 1f)
                : new Color(0.12f, 0.12f, 0.13f, 1f);

            var mat = new Material(Shader.Find("Standard")) { name = key, color = tint };
            mat.SetFloat("_Metallic", 0.18f);
            mat.SetFloat("_Glossiness", 0.26f);
            mat.enableInstancing = true;
            trimMaterials[key] = mat;
            return mat;
        }

        private static Material GetCeilingBeamMaterial(RoomTrimStyle style)
        {
            string key = $"TrimCeilingBeam_{style}";
            if (trimMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Color tint = style == RoomTrimStyle.Chapel
                ? new Color(0.14f, 0.13f, 0.12f, 1f)
                : new Color(0.17f, 0.18f, 0.19f, 1f);

            Material baseMat = TerrainArtCatalog.GetPbrMaterial("Props/Prop_CastIron", tint, 0.78f, 0.34f, false, 1.0f);
            var mat = new Material(baseMat) { name = key };
            mat.color = tint;
            mat.enableInstancing = true;
            trimMaterials[key] = mat;
            return mat;
        }

        private static Material GetCableMaterial(RoomTrimStyle style)
        {
            string key = $"TrimCable_{style}";
            if (trimMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            var mat = new Material(Shader.Find("Standard"))
            {
                name = key,
                color = new Color(0.09f, 0.09f, 0.10f, 1f)
            };
            mat.SetFloat("_Metallic", 0.10f);
            mat.SetFloat("_Glossiness", 0.32f);
            mat.enableInstancing = true;
            trimMaterials[key] = mat;
            return mat;
        }

        /// <summary>Lightweight procedural mesh combiner for boxes and catenary tubes.</summary>
        private sealed class TrimMeshBuilder
        {
            private readonly List<Vector3> vertices = new List<Vector3>(512);
            private readonly List<Vector3> normals = new List<Vector3>(512);
            private readonly List<Vector2> uvs = new List<Vector2>(512);
            private readonly List<int> triangles = new List<int>(1024);

            public bool IsEmpty => vertices.Count == 0;

            public void AddBox(Vector3 center, Vector3 size, Quaternion rotation)
            {
                Vector3 h = size * 0.5f;
                // 6 faces: +X, -X, +Y, -Y, +Z, -Z
                AddQuad(center, rotation,
                    new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, h.y, -h.z),
                    new Vector3(h.x, h.y, h.z), new Vector3(h.x, -h.y, h.z),
                    Vector3.right, size.z, size.y);
                AddQuad(center, rotation,
                    new Vector3(-h.x, -h.y, h.z), new Vector3(-h.x, h.y, h.z),
                    new Vector3(-h.x, h.y, -h.z), new Vector3(-h.x, -h.y, -h.z),
                    Vector3.left, size.z, size.y);
                AddQuad(center, rotation,
                    new Vector3(-h.x, h.y, -h.z), new Vector3(-h.x, h.y, h.z),
                    new Vector3(h.x, h.y, h.z), new Vector3(h.x, h.y, -h.z),
                    Vector3.up, size.x, size.z);
                AddQuad(center, rotation,
                    new Vector3(-h.x, -h.y, h.z), new Vector3(-h.x, -h.y, -h.z),
                    new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, -h.y, h.z),
                    Vector3.down, size.x, size.z);
                AddQuad(center, rotation,
                    new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z),
                    new Vector3(-h.x, h.y, h.z), new Vector3(-h.x, -h.y, h.z),
                    Vector3.forward, size.x, size.y);
                AddQuad(center, rotation,
                    new Vector3(-h.x, -h.y, -h.z), new Vector3(-h.x, h.y, -h.z),
                    new Vector3(h.x, h.y, -h.z), new Vector3(h.x, -h.y, -h.z),
                    Vector3.back, size.x, size.y);
            }

            public void AddCatenaryTube(Vector3 start, Vector3 end, float sag, float radius, int segments, int radialSides)
            {
                if (segments < 2 || radialSides < 3)
                {
                    return;
                }

                int ringCount = segments + 1;
                var pts = new Vector3[ringCount];
                for (int i = 0; i < ringCount; i++)
                {
                    float t = (float)i / segments;
                    Vector3 p = Vector3.Lerp(start, end, t);
                    p.y -= 4f * sag * t * (1f - t);
                    pts[i] = p;
                }

                int baseIndex = vertices.Count;
                for (int i = 0; i < ringCount; i++)
                {
                    Vector3 tangent;
                    if (i == 0) tangent = (pts[1] - pts[0]).normalized;
                    else if (i == ringCount - 1) tangent = (pts[i] - pts[i - 1]).normalized;
                    else tangent = (pts[i + 1] - pts[i - 1]).normalized;

                    Vector3 upRef = Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) > 0.95f ? Vector3.right : Vector3.up;
                    Vector3 right = Vector3.Cross(upRef, tangent).normalized;
                    Vector3 up = Vector3.Cross(tangent, right).normalized;

                    float vCoord = (float)i / segments * 4f;
                    for (int s = 0; s < radialSides; s++)
                    {
                        float angle = (s / (float)radialSides) * Mathf.PI * 2f;
                        Vector3 radial = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                        vertices.Add(pts[i] + radial * radius);
                        normals.Add(radial);
                        uvs.Add(new Vector2((float)s / radialSides, vCoord));
                    }
                }

                for (int i = 0; i < segments; i++)
                {
                    int r0 = baseIndex + i * radialSides;
                    int r1 = baseIndex + (i + 1) * radialSides;
                    for (int s = 0; s < radialSides; s++)
                    {
                        int sNext = (s + 1) % radialSides;
                        int a = r0 + s;
                        int b = r0 + sNext;
                        int c = r1 + sNext;
                        int d = r1 + s;
                        triangles.Add(a);
                        triangles.Add(b);
                        triangles.Add(c);
                        triangles.Add(a);
                        triangles.Add(c);
                        triangles.Add(d);
                    }
                }
            }

            private void AddQuad(
                Vector3 center,
                Quaternion rotation,
                Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
                Vector3 localNormal,
                float uSize,
                float vSize)
            {
                int idx = vertices.Count;
                Vector3 n = rotation * localNormal;
                vertices.Add(center + rotation * p0);
                vertices.Add(center + rotation * p1);
                vertices.Add(center + rotation * p2);
                vertices.Add(center + rotation * p3);
                normals.Add(n);
                normals.Add(n);
                normals.Add(n);
                normals.Add(n);
                float u = Mathf.Max(0.25f, uSize * 0.5f);
                float v = Mathf.Max(0.25f, vSize * 0.5f);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(0f, v));
                uvs.Add(new Vector2(u, v));
                uvs.Add(new Vector2(u, 0f));

                triangles.Add(idx);
                triangles.Add(idx + 1);
                triangles.Add(idx + 2);
                triangles.Add(idx);
                triangles.Add(idx + 2);
                triangles.Add(idx + 3);
            }

            public Mesh ToMesh(string meshName)
            {
                var mesh = new Mesh { name = meshName };
                if (vertices.Count > 65535)
                {
                    mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                }
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
