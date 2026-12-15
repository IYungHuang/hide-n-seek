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
        public const float CeilingBeamDepth = 0.56f;
        public const float MinCableClearanceY = 2.75f;

        private static readonly Dictionary<string, Material> trimMaterials = new Dictionary<string, Material>();

        private readonly List<Mesh> ownedMeshes = new List<Mesh>(5);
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
            var emissiveStripMesh = new TrimMeshBuilder();

            BuildCornerColumns(steelWallMesh, innerVerts, ceilingHeight, spec.Style);
            BuildWallBaseboardsAndConduits(steelWallMesh, baseboardMesh, outerVerts, wallInnerInset, wallHeight, spec.EdgeHalfGaps, spec.OpenEdgeMask);
            BuildDiegeticLightStrips(emissiveStripMesh, steelWallMesh, innerVerts, wallHeight, spec.Style, spec.Seed);
            if (ceilingHeight > wallHeight + 0.05f)
            {
                BuildUpperVaultBand(ceilingBeamMesh, outerVerts, wallInnerInset, wallHeight, ceilingHeight, spec.OpenEdgeMask);
            }
            BuildCeilingBeams(ceilingBeamMesh, emissiveStripMesh, innerVerts, ceilingHeight, wallHeight, spec.Style, spec.Seed, spec.OpenEdgeMask);
            BuildCatenaryCables(cableMesh, innerVerts, ceilingHeight, spec.Style, spec.Seed);

            CreatePart("Trim_StructuralSteel", steelWallMesh, GetSteelMaterial(spec.Style), gameObject.layer, castShadows: true);
            CreatePart("Trim_Baseboards", baseboardMesh, GetBaseboardMaterial(spec.Style), gameObject.layer, castShadows: false);
            CreatePart("Trim_CeilingBeams", ceilingBeamMesh, GetCeilingBeamMaterial(spec.Style), GrayboxLayers.Ceiling, castShadows: false);
            CreatePart("Trim_CatenaryCables", cableMesh, GetCableMaterial(spec.Style), GrayboxLayers.Ceiling, castShadows: false);
            CreatePart("Trim_EmissiveStrips", emissiveStripMesh, GetEmissiveStripMaterial(spec.Style), gameObject.layer, castShadows: false);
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

        /// <summary>
        /// Restrained, asymmetric architectural micro-lights: recessed low-luminance indicator slits
        /// mounted on only 2 primary structural columns per room (no full-perimeter hex neon outline).
        /// Real overhead fixture glow is emitted separately by <see cref="BuildCeilingBeams"/>.
        /// </summary>
        private static void BuildDiegeticLightStrips(
            TrimMeshBuilder builder,
            TrimMeshBuilder bezelBuilder,
            Vector3[] innerVerts,
            float wallHeight,
            RoomTrimStyle style,
            int seed)
        {
            float colW = style == RoomTrimStyle.Chapel ? ColumnWidth * 1.18f : ColumnWidth;
            float pullIn = colW * 0.42f;
            float stripOffset = colW * 0.5f + 0.008f;
            float mountY = Mathf.Min(2.25f, wallHeight * 0.58f);

            // Pick 2 non-hex-symmetric primary columns (offset by 2 vertices, never 3-fold or 6-fold symmetric)
            int firstCol = ((seed % 6) + 6) % 6;
            int secondCol = (firstCol + 2) % 6;

            int[] accentedColumns = { firstCol, secondCol };
            for (int i = 0; i < accentedColumns.Length; i++)
            {
                int k = accentedColumns[i];
                Vector3 radialOut = innerVerts[k].normalized;
                Vector3 colCenter = innerVerts[k] - radialOut * pullIn;
                Quaternion rot = Quaternion.LookRotation(-radialOut, Vector3.up);

                // Subtle recessed dark-steel bezel housing
                if (bezelBuilder != null)
                {
                    Vector3 bezelPos = colCenter - radialOut * (colW * 0.5f + 0.006f) + Vector3.up * mountY;
                    bezelBuilder.AddBox(bezelPos, new Vector3(0.056f, 0.36f, 0.014f), rot);
                }

                // Slim low-luminance embedded indicator slit inside the bezel
                Vector3 pos = colCenter - radialOut * stripOffset + Vector3.up * mountY;
                builder.AddBox(pos, new Vector3(0.022f, 0.28f, 0.010f), rot);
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
            TrimMeshBuilder emissiveBuilder,
            Vector3[] innerVerts,
            float ceilingHeight,
            float wallHeight,
            RoomTrimStyle style,
            int seed,
            int openEdgeMask)
        {
            float beamH = 0.28f;
            float beamTopY = ceilingHeight - 0.005f;
            float beamCenterY = beamTopY - beamH * 0.5f;
            float flangeW = 0.26f;
            float flangeH = 0.036f;
            float webW = 0.09f;
            bool isVaulted = ceilingHeight > wallHeight + 0.25f;
            // Lowest Y allowed by CeilingBeamDepth on standard 4m rooms; vaulted rooms (5.2m/8.5m) can drop fixtures further
            float minSafeY = isVaulted ? (ceilingHeight - 1.35f) : (ceilingHeight - CeilingBeamDepth + 0.04f);

            // 1. Heavy Hex perimeter ring girders linking all 6 corner columns
            for (int k = 0; k < 6; k++)
            {
                Vector3 p0 = innerVerts[k] * 0.96f;
                Vector3 p1 = innerVerts[(k + 1) % 6] * 0.96f;
                AddIBeam(builder, p0, p1, beamCenterY, beamH, flangeW * 0.88f, flangeH, webW);
            }

            int axis = ((seed % 3) + 3) % 3;
            Vector3 vA0 = innerVerts[axis] * 0.96f;
            Vector3 vA1 = innerVerts[(axis + 3) % 6] * 0.96f;
            Vector3 spanDir = (vA1 - vA0).normalized;
            Vector3 perp = Vector3.Cross(Vector3.up, spanDir).normalized;
            float halfRadius = vA0.magnitude;

            if (style == RoomTrimStyle.Chapel)
            {
                // Gothic Hexagonal Vault Ribs: 6 radial ribs meeting a central hexagonal lantern ring
                float lanternR = Mathf.Min(1.65f, halfRadius * 0.24f);
                for (int k = 0; k < 6; k++)
                {
                    Vector3 outerPt = innerVerts[k] * 0.94f;
                    Vector3 innerPt = innerVerts[k].normalized * lanternR;
                    AddIBeam(builder, outerPt, innerPt, beamCenterY, beamH * 1.15f, flangeW * 1.05f, flangeH, webW);

                    // Stepped vault haunch brackets near each corner column on tall cathedral vaults
                    if (isVaulted)
                    {
                        Vector3 haunchPos = Vector3.Lerp(outerPt, innerPt, 0.22f);
                        Quaternion hRot = Quaternion.LookRotation((innerPt - outerPt).normalized, Vector3.up);
                        builder.AddBox(
                            new Vector3(haunchPos.x, ceilingHeight - 0.62f, haunchPos.z),
                            new Vector3(0.24f, 0.56f, 1.35f),
                            hRot);
                    }

                    // Hexagonal central lantern ring segment
                    Vector3 l0 = innerVerts[k].normalized * lanternR;
                    Vector3 l1 = innerVerts[(k + 1) % 6].normalized * lanternR;
                    AddIBeam(builder, l0, l1, beamCenterY - 0.04f, beamH * 0.9f, 0.18f, 0.03f, 0.07f);
                }

                // Hanging wrought-iron cathedral chandelier ring with 6 glowing lantern nodes
                float chandY = Mathf.Max(minSafeY, isVaulted ? ceilingHeight - 1.20f : ceilingHeight - 0.44f);
                float chandR = Mathf.Min(1.95f, halfRadius * 0.28f);
                for (int k = 0; k < 6; k++)
                {
                    Vector3 c0 = innerVerts[k].normalized * chandR;
                    Vector3 c1 = innerVerts[(k + 1) % 6].normalized * chandR;
                    AddIBeam(builder, c0, c1, chandY, 0.10f, 0.09f, 0.02f, 0.04f);

                    // Vertical suspension rod up to the lantern ring
                    float rodH = (beamCenterY - chandY);
                    if (rodH > 0.08f)
                    {
                        builder.AddBox(new Vector3(c0.x, chandY + rodH * 0.5f, c0.z), new Vector3(0.035f, rodH, 0.035f), Quaternion.identity);
                    }

                    // Glowing warm lantern bulb on each ring vertex
                    if (emissiveBuilder != null)
                    {
                        emissiveBuilder.AddBox(new Vector3(c0.x, chandY + 0.09f, c0.z), new Vector3(0.08f, 0.14f, 0.08f), Quaternion.identity);
                    }
                }
                return;
            }

            if (style == RoomTrimStyle.Clinical)
            {
                // Coffered suspended acoustic/metal ceiling grid + recessed fluorescent light troffers
                float gridY = Mathf.Max(minSafeY + 0.08f, ceilingHeight - 0.34f);
                float chordHalfLen = halfRadius * 0.80f;

                // 2 longitudinal main runners
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 mid = perp * (side * halfRadius * 0.32f);
                    AddIBeam(builder, mid - spanDir * chordHalfLen, mid + spanDir * chordHalfLen, gridY, 0.14f, 0.16f, 0.024f, 0.055f);

                    // Vertical drop hanger rods to the ceiling slab
                    for (int h = -1; h <= 1; h++)
                    {
                        Vector3 hp = mid + spanDir * (h * chordHalfLen * 0.65f);
                        float rodH = beamTopY - gridY;
                        builder.AddBox(new Vector3(hp.x, gridY + rodH * 0.5f, hp.z), new Vector3(0.04f, rodH, 0.04f), Quaternion.identity);
                    }
                }

                // 3 transverse cross-T ribs creating coffered bays
                for (int t = -1; t <= 1; t++)
                {
                    Vector3 mid = spanDir * (t * halfRadius * 0.44f);
                    float w = halfRadius * (t == 0 ? 0.78f : 0.62f);
                    AddIBeam(builder, mid - perp * w, mid + perp * w, gridY + 0.03f, 0.10f, 0.12f, 0.02f, 0.045f);
                }

                // Overhead utility plumbing pipe running above the grid
                Vector3 pipeOffset = perp * (halfRadius * 0.52f);
                Quaternion pipeRot = Quaternion.LookRotation(spanDir, Vector3.up);
                builder.AddBox(new Vector3(pipeOffset.x, beamCenterY + 0.02f, pipeOffset.z), new Vector3(0.16f, 0.16f, chordHalfLen * 1.75f), pipeRot);

                // 2x2 Recessed fluorescent light troffer housings + glowing diffuser panels
                for (int tx = -1; tx <= 1; tx += 2)
                {
                    for (int tz = -1; tz <= 1; tz += 2)
                    {
                        Vector3 trofPos = spanDir * (tz * halfRadius * 0.24f) + perp * (tx * halfRadius * 0.22f);
                        Quaternion tRot = Quaternion.LookRotation(spanDir, Vector3.up);
                        builder.AddBox(new Vector3(trofPos.x, gridY + 0.04f, trofPos.z), new Vector3(0.56f, 0.09f, 1.45f), tRot);
                        if (emissiveBuilder != null)
                        {
                            emissiveBuilder.AddBox(new Vector3(trofPos.x, gridY - 0.015f, trofPos.z), new Vector3(0.42f, 0.025f, 1.30f), tRot);
                        }
                    }
                }
                return;
            }

            // Industrial style: Deep coffered roof trusses + 3D galvanized HVAC air trunk duct + triple pipe bundle + caged pendant lamps
            float offset = halfRadius * 0.34f;
            float indChordHalf = halfRadius * 0.80f;
            Quaternion spanRot = Quaternion.LookRotation(spanDir, Vector3.up);
            Quaternion perpRot = Quaternion.LookRotation(perp, Vector3.up);

            // 2 heavy parallel structural girders
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 mid = perp * (side * offset);
                AddIBeam(builder, mid - spanDir * indChordHalf, mid + spanDir * indChordHalf, beamCenterY, beamH, flangeW, flangeH, webW);
            }

            // 3 transverse cross-purlins creating deep coffered industrial roof bays
            for (int t = -1; t <= 1; t++)
            {
                Vector3 mid = spanDir * (t * halfRadius * 0.42f);
                float w = halfRadius * (t == 0 ? 0.82f : 0.66f);
                AddIBeam(builder, mid - perp * w, mid + perp * w, beamCenterY + 0.04f, beamH * 0.68f, flangeW * 0.72f, flangeH * 0.8f, webW * 0.8f);
            }

            // Large 3D galvanized HVAC trunk duct running off-center with flange collars every 1.6m
            float ductY = Mathf.Max(minSafeY + 0.16f, ceilingHeight - 0.34f);
            Vector3 ductBase = perp * (offset * 0.88f);
            float ductLen = indChordHalf * 1.72f;
            builder.AddBox(new Vector3(ductBase.x, ductY, ductBase.z), new Vector3(0.62f, 0.28f, ductLen), spanRot);
            int flangeCount = Mathf.Max(3, Mathf.FloorToInt(ductLen / 1.6f));
            for (int f = 0; f < flangeCount; f++)
            {
                float u = flangeCount == 1 ? 0.5f : (float)f / (flangeCount - 1);
                float along = Mathf.Lerp(-ductLen * 0.45f, ductLen * 0.45f, u);
                Vector3 fp = ductBase + spanDir * along;
                builder.AddBox(new Vector3(fp.x, ductY, fp.z), new Vector3(0.70f, 0.34f, 0.06f), spanRot);
            }

            // Parallel triple steel pipe bundle on the opposite side with drop-hanger brackets
            Vector3 pipeCenter = -perp * (offset * 0.92f);
            float pipeY = Mathf.Max(minSafeY + 0.14f, ceilingHeight - 0.36f);
            for (int p = -1; p <= 1; p++)
            {
                Vector3 pp = pipeCenter + perp * (p * 0.16f);
                builder.AddBox(new Vector3(pp.x, pipeY, pp.z), new Vector3(0.09f, 0.09f, ductLen), spanRot);
            }
            for (int b = -1; b <= 1; b++)
            {
                Vector3 bp = pipeCenter + spanDir * (b * ductLen * 0.32f);
                builder.AddBox(new Vector3(bp.x, pipeY - 0.02f, bp.z), new Vector3(0.52f, 0.05f, 0.07f), spanRot);
                float rodH = beamTopY - pipeY;
                builder.AddBox(new Vector3(bp.x, pipeY + rodH * 0.5f, bp.z), new Vector3(0.045f, rodH, 0.045f), spanRot);
            }

            // 3 physical caged industrial light fixtures suspended along the center nave + glowing HDR Bloom tubes
            float lampY = Mathf.Max(minSafeY + 0.06f, isVaulted ? ceilingHeight - 0.62f : ceilingHeight - 0.44f);
            for (int l = -1; l <= 1; l++)
            {
                Vector3 lp = spanDir * (l * halfRadius * 0.36f);
                // Metal reflector hood
                builder.AddBox(new Vector3(lp.x, lampY + 0.04f, lp.z), new Vector3(0.36f, 0.08f, 1.15f), spanRot);
                // Dual suspension rods up to the ceiling
                float rodH = beamTopY - (lampY + 0.06f);
                if (rodH > 0.05f)
                {
                    for (int r = -1; r <= 1; r += 2)
                    {
                        Vector3 rp = lp + spanDir * (r * 0.44f);
                        builder.AddBox(new Vector3(rp.x, lampY + 0.06f + rodH * 0.5f, rp.z), new Vector3(0.03f, rodH, 0.03f), perpRot);
                    }
                }
                // Glowing emissive fluorescent tube inside the reflector
                if (emissiveBuilder != null)
                {
                    emissiveBuilder.AddBox(new Vector3(lp.x, lampY - 0.01f, lp.z), new Vector3(0.14f, 0.035f, 1.02f), spanRot);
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


        private static Material GetEmissiveStripMaterial(RoomTrimStyle style)
        {
            string key = $"TrimEmissiveStrip_{style}";
            if (trimMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Color baseCol;
            Color emissive;
            switch (style)
            {
                case RoomTrimStyle.Chapel:
                    baseCol = new Color(1.00f, 0.62f, 0.28f, 1f);
                    emissive = new Color(1.00f, 0.52f, 0.20f).linear * 1.95f;
                    break;
                case RoomTrimStyle.Clinical:
                    baseCol = new Color(0.72f, 0.94f, 0.86f, 1f);
                    emissive = new Color(0.56f, 0.92f, 0.78f).linear * 1.85f;
                    break;
                default:
                    // Genuine 1965 warm tungsten fluorescent troffer glow (balanced HDR, zero blocky Kawase halo)
                    baseCol = new Color(1.00f, 0.82f, 0.56f, 1f);
                    emissive = new Color(1.00f, 0.74f, 0.42f).linear * 1.85f;
                    break;
            }

            var mat = new Material(Shader.Find("Standard")) { name = key, color = baseCol };
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissive);
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Glossiness", 0.65f);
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
