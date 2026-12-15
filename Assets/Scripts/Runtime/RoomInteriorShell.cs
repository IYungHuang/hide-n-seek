using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public enum InteriorShellKind
    {
        ExposedHex = 0,               // Deliberately exposes the 1965 subterranean hex mechanical chassis (Exit, VentilationAtrium)
        NarrowIndustrialCorridor = 1, // Legacy alias (mapped via ZBaffle for Utility/CagedInspection)
        OrthogonalBox = 2,            // Upper 90-degree orthogonal ceiling/fascia framing (SubterraneanLavatory)
        ArchedTunnelVault = 3,        // Legacy alias (mapped via SplitLevelCatwalk for DrillingTunnel/FloodedPump)
        ColonnadedCathedralNave = 4,  // Straight Gothic stone colonnade (solid piers) & pointed arches for 26m chapel
        SpawnElevatorVestibule = 5,   // 1965 freight elevator shaft portal, dual guardrails & reception partition
        CentralCore = 6,              // Solid central island (Observatory booth, Ward nursing partition, Substation HV cage)
        ZBaffle = 7,                  // Staggered 2.8m industrial bulkheads with observation slits (S-curve) + chamfered ribs
        SplitLevelCatwalk = 8         // Flanking y=+0.75m metal grating catwalks + 20-deg walkable ramps + arched tunnel ribs
    }

    /// <summary>
    /// Breaks rooms physically and visually out of the hexagonal grid chassis by constructing solid,
    /// navigable architectural interiors (Spawn freight elevator vestibule, Central Core islands,
    /// staggered Z-Baffle bulkheads, Split-Level walkable catwalks + ramps, and Gothic stone colonnades).
    /// All solid colliders stay strictly inside the room core (r &lt;= 3.6m, preserving the outer 2.2m
    /// doorway perimeter ring for DoorwayClearance.WidestOni()) and register with <see cref="RoomMap.AddFixedProp"/>
    /// so they travel and rotate intact with B-029 room reconfiguration.
    /// </summary>
    public static class RoomInteriorShell
    {
        private const float MapWallHeight = 0.42f;
        private const float RampThickness = 0.12f;

        private static Material bulkheadWallMat;
        private static Material chamferRibMat;
        private static Material tunnelArchMat;
        private static Material gothicStoneMat;
        private static Material clinicalWallMat;
        private static Material hazardRailMat;
        private static Material gratingDeckMat;
        private static Material wireMeshCageMat;
        private static Material armoredGlassMat;
        private static Material transformerCoreMat;
        private static Material ceramicInsulatorMat;
        private static Material olivePlasterMat;
        private static Material acousticCeilingMat;
        private static Material diamondPlateMat;
        private static Material mapSolidMat;
        private static Material mapPlatformMat;

        public static InteriorShellKind KindFor(RoomArchetypeId archetype, bool isSpawnOrExit)
        {
            return KindFor(archetype, isSpawn: false, isExit: isSpawnOrExit);
        }

        public static InteriorShellKind KindFor(RoomArchetypeId archetype, bool isSpawn, bool isExit)
        {
            if (isExit)
            {
                return InteriorShellKind.ExposedHex;
            }

            if (isSpawn)
            {
                return InteriorShellKind.SpawnElevatorVestibule;
            }

            switch (archetype)
            {
                case RoomArchetypeId.Observatory:
                case RoomArchetypeId.QuarantineWard:
                case RoomArchetypeId.BlackoutSubstation:
                    return InteriorShellKind.CentralCore;
                case RoomArchetypeId.Utility:
                case RoomArchetypeId.CagedInspection:
                    return InteriorShellKind.ZBaffle;
                case RoomArchetypeId.FloodedPump:
                case RoomArchetypeId.DrillingTunnel:
                    return InteriorShellKind.SplitLevelCatwalk;
                case RoomArchetypeId.SubterraneanChapel:
                    return InteriorShellKind.ColonnadedCathedralNave;
                case RoomArchetypeId.SubterraneanLavatory:
                    return InteriorShellKind.OrthogonalBox;
                case RoomArchetypeId.VentilationAtrium:
                default:
                    return InteriorShellKind.ExposedHex;
            }
        }

        /// <summary>
        /// Legacy overload preserved for existing callers and tests. Delegates to the full overload with <c>roomMap = null</c>.
        /// </summary>
        public static GameObject BuildFor(
            Room room,
            RoomArchetypeId archetype,
            float ceilingHeight,
            float axisYaw,
            int openEdgeMask,
            bool isSpawnOrExit)
        {
            return BuildFor(room, null, archetype, ceilingHeight, axisYaw, openEdgeMask, isSpawn: false, isExit: isSpawnOrExit);
        }

        /// <summary>
        /// Builds the solid architectural interior shell for <paramref name="room"/> and registers every
        /// blocking <see cref="BoxCollider"/> with <paramref name="roomMap"/> via <see cref="RoomMap.AddFixedProp"/>.
        /// </summary>
        public static GameObject BuildFor(
            Room room,
            RoomMap roomMap,
            RoomArchetypeId archetype,
            float ceilingHeight,
            float axisYaw,
            int openEdgeMask,
            bool isSpawn,
            bool isExit)
        {
            if (room == null)
            {
                return null;
            }

            InteriorShellKind kind = KindFor(archetype, isSpawn, isExit);
            Transform existing = room.transform.Find("InteriorShell");
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            if (kind == InteriorShellKind.ExposedHex)
            {
                return null;
            }

            EnsureMaterials();

            var root = new GameObject("InteriorShell");
            root.transform.SetParent(room.transform, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.Euler(0f, axisYaw, 0f);

            var navColliders = new List<Collider>(16);

            switch (kind)
            {
                case InteriorShellKind.SpawnElevatorVestibule:
                    BuildSpawnElevatorVestibule(root.transform, ceilingHeight, navColliders);
                    break;
                case InteriorShellKind.CentralCore:
                    BuildCentralCore(root.transform, archetype, ceilingHeight, navColliders);
                    BuildDroppedAcousticSoffit(root.transform, Mathf.Min(3.68f, ceilingHeight - 0.25f), 8.8f);
                    break;
                case InteriorShellKind.ZBaffle:
                case InteriorShellKind.NarrowIndustrialCorridor:
                    BuildZBaffle(root.transform, ceilingHeight, navColliders);
                    BuildDroppedAcousticSoffit(root.transform, Mathf.Min(3.18f, ceilingHeight - 0.25f), 8.6f);
                    break;
                case InteriorShellKind.SplitLevelCatwalk:
                case InteriorShellKind.ArchedTunnelVault:
                    BuildSplitLevelCatwalk(root.transform, ceilingHeight, navColliders);
                    break;
                case InteriorShellKind.ColonnadedCathedralNave:
                    BuildColonnadedCathedralNave(root.transform, ceilingHeight, navColliders);
                    break;
                case InteriorShellKind.OrthogonalBox:
                    BuildOrthogonalCeilingFrame(root.transform, archetype, ceilingHeight, openEdgeMask != 0);
                    BuildDroppedAcousticSoffit(root.transform, Mathf.Min(3.25f, ceilingHeight - 0.20f), 8.8f);
                    break;
            }

            // De-Hex Outer-Corner 90-degree Enclosures + Peekable Dead-Room WireMesh Dioramas:
            // Physically conceals the 120° hex corners behind 3-tier architectural walls and turns the
            // sealed triangular pockets behind them into peekable 1965 machinery/archive dioramas
            // (strictly clear of all 6 doorway passages, 100% B-029 safe).
            if (kind != InteriorShellKind.ColonnadedCathedralNave && !isSpawn)
            {
                BuildDeHexCornerEnclosuresAndDioramas(root.transform, archetype, ceilingHeight, axisYaw, openEdgeMask, navColliders);
            }

            RegisterFixedProps(room, roomMap, navColliders);
            return root;
        }

        /// <summary>
        /// Dropped orthogonal 1965 AcousticCeilingTile soffit hiding the upper 5.2m hex radial beams
        /// to create Dead Space / Alien: Isolation vertical ceiling compression (Ceiling layer, 0 collider).
        /// </summary>
        private static void BuildDroppedAcousticSoffit(Transform parent, float soffitY, float span)
        {
            if (acousticCeilingMat == null)
            {
                return;
            }

            AddVisualBox(parent, "DroppedAcousticSoffit",
                new Vector3(0f, soffitY, 0f),
                new Vector3(span, 0.14f, span),
                Quaternion.identity, acousticCeilingMat, GrayboxLayers.Ceiling);

            // Peripheral dark iron fascia skirt around the dropped soffit
            float half = span * 0.5f;
            AddVisualBox(parent, "SoffitTrim_N", new Vector3(0f, soffitY - 0.08f, half), new Vector3(span + 0.12f, 0.18f, 0.12f), Quaternion.identity, chamferRibMat, GrayboxLayers.Ceiling);
            AddVisualBox(parent, "SoffitTrim_S", new Vector3(0f, soffitY - 0.08f, -half), new Vector3(span + 0.12f, 0.18f, 0.12f), Quaternion.identity, chamferRibMat, GrayboxLayers.Ceiling);
            AddVisualBox(parent, "SoffitTrim_E", new Vector3(half, soffitY - 0.08f, 0f), new Vector3(0.12f, 0.18f, span + 0.12f), Quaternion.identity, chamferRibMat, GrayboxLayers.Ceiling);
            AddVisualBox(parent, "SoffitTrim_W", new Vector3(-half, soffitY - 0.08f, 0f), new Vector3(0.12f, 0.18f, span + 0.12f), Quaternion.identity, chamferRibMat, GrayboxLayers.Ceiling);
        }

        /// <summary>
        /// Replaces exposed 120° hexagonal corners with 3-tier architectural corner bulkheads (steel baseboard +
        /// wainscot + 1965 PeelingOlivePlaster/StainedGlazedTile upper wall) and punches 2 recessed WireMesh
        /// security observation windows into the sealed triangular pockets behind them to showcase zero-collider
        /// 1965 Dead-Room Dioramas (abandoned archive cabinets, seismograph consoles, toolboxes + dim backlight).
        /// Sits strictly at r = 5.45m along vertex radials (completely clear of all 6 doorway corridors).
        /// </summary>
        private static void BuildDeHexCornerEnclosuresAndDioramas(
            Transform parent,
            RoomArchetypeId archetype,
            float ceilingHeight,
            float axisYaw,
            int openEdgeMask,
            List<Collider> navColliders)
        {
            // Counter-rotate into room-local hex coordinates so vertex angles align cleanly to 30° + v*60°
            var cornerRoot = new GameObject("DeHexCornerEnclosures");
            cornerRoot.transform.SetParent(parent, false);
            cornerRoot.transform.localPosition = Vector3.zero;
            cornerRoot.transform.localRotation = Quaternion.Euler(0f, -axisYaw, 0f);

            Material upperMat = (archetype == RoomArchetypeId.QuarantineWard || archetype == RoomArchetypeId.SubterraneanLavatory)
                ? clinicalWallMat
                : olivePlasterMat;
            Material wainscotMat = (archetype == RoomArchetypeId.QuarantineWard || archetype == RoomArchetypeId.SubterraneanLavatory)
                ? clinicalWallMat
                : bulkheadWallMat;

            float wallH = Mathf.Min(ceilingHeight, 3.85f);
            const float chordRadius = 5.45f;
            const float chordWidth = 2.65f;
            const float wallThick = 0.22f;

            for (int v = 0; v < 6; v++)
            {
                // Skip vertices adjacent to a merged MegaChamber open edge so 26m halls stay wide open
                int edgeBefore = v;
                int edgeAfter = (v + 1) % 6;
                if ((openEdgeMask & (1 << edgeBefore)) != 0 || (openEdgeMask & (1 << edgeAfter)) != 0)
                {
                    continue;
                }

                float rad = Mathf.Deg2Rad * (30f + v * 60f);
                Vector3 outward = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                Vector3 pos = outward * chordRadius;
                Quaternion rot = Quaternion.LookRotation(-outward, Vector3.up);

                bool isPeekWindow = (v % 3 == 1);

                // 1. Dark RustedDiamondPlate steel baseboard (y = 0..0.18m)
                AddVisualBox(cornerRoot.transform, $"CornerBase_{v}",
                    pos + new Vector3(0f, 0.09f, 0f) - outward * 0.04f,
                    new Vector3(chordWidth + 0.04f, 0.18f, wallThick + 0.06f),
                    rot, diamondPlateMat, GrayboxLayers.TallWall);

                if (!isPeekWindow)
                {
                    // Solid 3-tier architectural bulkhead (visual parts carry zero colliders; ONE unified BoxCollider below)
                    AddVisualBox(cornerRoot.transform, $"CornerWainscot_{v}",
                        pos + new Vector3(0f, 0.60f, 0f),
                        new Vector3(chordWidth, 1.20f, wallThick),
                        rot, wainscotMat, GrayboxLayers.TallWall);
                    AddVisualBox(cornerRoot.transform, $"CornerChairRail_{v}",
                        pos + new Vector3(0f, 1.22f, 0f) - outward * 0.04f,
                        new Vector3(chordWidth + 0.04f, 0.08f, wallThick + 0.08f),
                        rot, chamferRibMat, GrayboxLayers.TallWall);
                    AddVisualBox(cornerRoot.transform, $"CornerUpper_{v}",
                        pos + new Vector3(0f, 1.20f + (wallH - 1.20f) * 0.5f, 0f),
                        new Vector3(chordWidth, wallH - 1.20f, wallThick),
                        rot, upperMat, GrayboxLayers.TallWall);

                    // Single unified collider for the entire corner bulkhead (3x fewer physics/nav boxes!)
                    GameObject colObj = new GameObject($"CornerBulkheadCol_{v}");
                    colObj.layer = GrayboxLayers.TallWall;
                    colObj.transform.SetParent(cornerRoot.transform, false);
                    colObj.transform.localPosition = pos + new Vector3(0f, wallH * 0.5f, 0f);
                    colObj.transform.localRotation = rot;
                    BoxCollider bc = colObj.AddComponent<BoxCollider>();
                    bc.size = new Vector3(chordWidth, wallH, wallThick);
                    navColliders.Add(bc);
                }
                else
                {
                    // Recessed WireMesh Peekable Dead-Room Diorama window (visual parts zero-collider; ONE unified SeeThroughBarrier collider)
                    AddVisualBox(cornerRoot.transform, $"DioramaKneeWall_{v}",
                        pos + new Vector3(0f, 0.60f, 0f),
                        new Vector3(chordWidth, 1.20f, wallThick),
                        rot, wainscotMat, GrayboxLayers.TallWall);
                    AddVisualBox(cornerRoot.transform, $"DioramaHeader_{v}",
                        pos + new Vector3(0f, 2.30f + (wallH - 2.30f) * 0.5f, 0f),
                        new Vector3(chordWidth, wallH - 2.30f, wallThick),
                        rot, upperMat, GrayboxLayers.TallWall);

                    // Left/right jamb pillars framing the WireMesh window
                    Vector3 right = Vector3.Cross(Vector3.up, -outward).normalized;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        AddVisualBox(cornerRoot.transform, $"DioramaJamb_{v}_{side}",
                            pos + right * (side * 1.05f) + new Vector3(0f, 1.75f, 0f),
                            new Vector3(0.56f, 1.12f, wallThick + 0.04f),
                            rot, chamferRibMat, GrayboxLayers.TallWall);
                    }

                    // Deferred-native 2K PBR WireMesh security grille window
                    AddVisualBox(cornerRoot.transform, $"DioramaWireMesh_{v}",
                        pos + new Vector3(0f, 1.75f, 0f),
                        new Vector3(1.56f, 1.10f, 0.06f),
                        rot, wireMeshCageMat, GrayboxLayers.SeeThroughBarrier);

                    // Single unified SeeThroughBarrier collider blocking passage while preserving vision
                    GameObject colObj = new GameObject($"DioramaCol_{v}");
                    colObj.layer = GrayboxLayers.SeeThroughBarrier;
                    colObj.transform.SetParent(cornerRoot.transform, false);
                    colObj.transform.localPosition = pos + new Vector3(0f, wallH * 0.5f, 0f);
                    colObj.transform.localRotation = rot;
                    BoxCollider bc = colObj.AddComponent<BoxCollider>();
                    bc.size = new Vector3(chordWidth, wallH, wallThick);
                    navColliders.Add(bc);

                    // Populate the sealed triangular pocket behind the WireMesh (r = 6.32m, zero colliders)
                    // with rich 1965 Dead-Room Dioramas using Batch 1 + Batch 2 2K PBR models!
                    Vector3 pocketPos = outward * 6.30f;
                    float pocketYaw = Mathf.Atan2(-outward.x, -outward.z) * Mathf.Rad2Deg + (v == 1 ? 10f : -14f);
                    string dioramaModel;
                    if (archetype == RoomArchetypeId.QuarantineWard || archetype == RoomArchetypeId.SubterraneanLavatory)
                    {
                        dioramaModel = (v == 1) ? "BioSpecimenTank" : "AutopsyExamTable";
                    }
                    else if (archetype == RoomArchetypeId.Observatory)
                    {
                        dioramaModel = (v == 1) ? "ReelToReelMainframe" : "SteelArchiveRack";
                    }
                    else if (archetype == RoomArchetypeId.BlackoutSubstation)
                    {
                        dioramaModel = (v == 1) ? "WheelBulkheadDoor" : "PipeValveManifold";
                    }
                    else if (archetype == RoomArchetypeId.FloodedPump || archetype == RoomArchetypeId.DrillingTunnel)
                    {
                        dioramaModel = (v == 1) ? "PipeValveManifold" : "WheelBulkheadDoor";
                    }
                    else
                    {
                        dioramaModel = (v == 1) ? "SteelArchiveRack" : "ReelToReelMainframe";
                    }
                    Vector3 dioramaScale = dioramaModel == "AutopsyExamTable" ? Vector3.one * 0.78f : Vector3.one * 0.90f;
                    SpawnGroundedProp(cornerRoot.transform, dioramaModel, $"DeadRoomDiorama_{v}",
                        pocketPos, pocketYaw, dioramaScale, Vector3.zero, navColliders, out _);

                    // Dim back-lit diorama accent lamp so the silhouette reads dramatically through the WireMesh
                    var lampGo = new GameObject($"DioramaBacklight_{v}");
                    lampGo.transform.SetParent(cornerRoot.transform, false);
                    lampGo.transform.localPosition = pocketPos + new Vector3(0f, 2.35f, 0f);
                    Light dl = lampGo.AddComponent<Light>();
                    dl.type = LightType.Point;
                    dl.color = (archetype == RoomArchetypeId.QuarantineWard || archetype == RoomArchetypeId.SubterraneanLavatory)
                        ? new Color(0.45f, 0.92f, 0.72f)
                        : new Color(1.00f, 0.56f, 0.22f);
                    dl.intensity = 1.65f;
                    dl.range = 4.2f;
                    dl.shadows = LightShadows.None;
                }
            }
        }

        /// <summary>
        /// 1965 Vertical Freight Elevator Vestibule for the Spawn room:
        /// Steel elevator shaft portal & closed corrugated gate at z = -2.85m, flanking safety guardrails,
        /// and a glass-topped check-in/toll reception partition on the opposite quadrant.
        /// Keeps central spawn pad (r &lt;= 1.6m) completely spacious and all colliders within r &lt;= 3.56m.
        /// </summary>
        private static void BuildSpawnElevatorVestibule(Transform parent, float ceilingHeight, List<Collider> navColliders)
        {
            // 1. Heavy 1965 riveted steel freight elevator shaft jambs at z = -2.85m (max corner r = 3.42m <= 3.6m)
            for (int side = -1; side <= 1; side += 2)
            {
                AddSolidBox(parent, $"ElevatorShaftJamb_{side}",
                    new Vector3(side * 1.35f, 1.62f, -2.85f),
                    new Vector3(0.34f, 3.24f, 0.42f),
                    Quaternion.identity, chamferRibMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: true);
            }

            // Closed corrugated steel freight elevator gate leaf recessed between jambs (max corner r = 3.27m)
            AddSolidBox(parent, "ElevatorGateLeaf",
                new Vector3(0f, 1.38f, -2.98f),
                new Vector3(2.36f, 2.76f, 0.14f),
                Quaternion.identity, bulkheadWallMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: true);

            // Overhead shaft header beam & counterweight housing (Ceiling layer, 0 collider)
            AddVisualBox(parent, "ElevatorHeaderLintel",
                new Vector3(0f, 3.08f, -2.85f),
                new Vector3(3.15f, 0.42f, 0.52f),
                Quaternion.identity, chamferRibMat, GrayboxLayers.Ceiling);
            AddVisualBox(parent, "ElevatorCounterweightTrack",
                new Vector3(0f, Mathf.Min(ceilingHeight - 0.35f, 4.15f), -2.85f),
                new Vector3(2.85f, 0.24f, 0.38f),
                Quaternion.identity, tunnelArchMat, GrayboxLayers.Ceiling);

            // 2. Dual flanking industrial safety guardrails (x = +/- 1.85m, z = -2.55m..-1.65m, max r = 3.22m <= 3.6m)
            for (int side = -1; side <= 1; side += 2)
            {
                // Solid rail volume for physics & navigation
                AddSolidBox(parent, $"VestibuleGuardrail_{side}",
                    new Vector3(side * 1.85f, 0.54f, -2.10f),
                    new Vector3(0.14f, 1.08f, 0.96f),
                    Quaternion.identity, hazardRailMat, GrayboxLayers.SeeThroughBarrier, navColliders, addMapSilhouette: true);

                // Vertical steel stanchions (visual crispness)
                AddVisualBox(parent, $"GuardrailPostA_{side}",
                    new Vector3(side * 1.85f, 0.56f, -2.52f),
                    new Vector3(0.12f, 1.12f, 0.12f),
                    Quaternion.identity, chamferRibMat, GrayboxLayers.TallWall);
                AddVisualBox(parent, $"GuardrailPostB_{side}",
                    new Vector3(side * 1.85f, 0.56f, -1.68f),
                    new Vector3(0.12f, 1.12f, 0.12f),
                    Quaternion.identity, chamferRibMat, GrayboxLayers.TallWall);
            }

            // 3. Real 1965 Security Checkpoint using Blender-forged 2K PBR props (SeismographConsole + SteelCabinet + CRTMonitor)
            // Every prop is mathematically grounded using its actual Renderer.bounds.min.y so nothing ever floats.
            SpawnGroundedProp(parent, "SeismographConsole", "SpawnCheckpointConsole",
                new Vector3(2.15f, 0f, 1.40f), -30f, Vector3.one,
                new Vector3(1.35f, 1.05f, 0.72f), navColliders, out _);
            SpawnGroundedProp(parent, "SteelCabinet", "SpawnCheckpointCabinet",
                new Vector3(2.55f, 0f, -0.35f), -90f, Vector3.one,
                new Vector3(0.88f, 1.82f, 0.56f), navColliders, out float cabinetTopLocalY);
            // Snap CRTMonitor's exact bottom flush onto the flat steel top of SteelCabinet (zero floating gap)
            float crtSurfaceY = cabinetTopLocalY > 0.4f ? cabinetTopLocalY - 0.01f : 0f;
            SpawnGroundedProp(parent, "CRTMonitor", "SpawnCheckpointCRT",
                new Vector3(2.55f, crtSurfaceY, -0.35f), -90f, Vector3.one * 0.78f,
                Vector3.zero, navColliders, out _);
            SpawnGroundedProp(parent, "EmergencyPAHorn", "SpawnElevatorPAHorn",
                new Vector3(-1.35f, 3.05f, -2.55f), 20f, Vector3.one * 0.9f,
                Vector3.zero, navColliders, out _, snapBottomToLocalY: false);

            // 4. Dedicated 1965 freight-elevator lobby overhead caged lamp (real ExplosionProofLamp.fbx)
            SpawnGroundedProp(parent, "ExplosionProofLamp", "SpawnElevatorLobbyLampMesh",
                new Vector3(0f, 3.12f, -1.65f), 0f, Vector3.one * 0.85f,
                Vector3.zero, navColliders, out _, snapBottomToLocalY: false);
            var lobbyLamp = new GameObject("ElevatorLobbyLamp");
            lobbyLamp.transform.SetParent(parent, false);
            lobbyLamp.transform.localPosition = new Vector3(0f, 2.82f, -1.45f);
            Light pt = lobbyLamp.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.80f, 0.54f);
            pt.range = 9.5f;
            pt.intensity = 2.8f;
            pt.shadows = LightShadows.None;
        }

        /// <summary>
        /// Spawns a Blender-forged 2K PBR FBX prop from TerrainArtCatalog under a neutral parent
        /// (preserving native FBX localRotation so props never lie flat on the floor) and snaps its
        /// exact Renderer bounds bottom flush onto <paramref name="localPos"/>.y.
        /// </summary>
        private static void SpawnGroundedProp(
            Transform parent,
            string modelName,
            string instanceName,
            Vector3 localPos,
            float yawDeg,
            Vector3 scale,
            Vector3 colliderSize,
            List<Collider> navColliders,
            out float topLocalY,
            bool snapBottomToLocalY = true)
        {
            topLocalY = localPos.y;
            GameObject prefab = TerrainArtCatalog.LoadModel(modelName);
            if (prefab == null)
            {
                return;
            }

            var holder = new GameObject(instanceName);
            holder.layer = GrayboxLayers.TallWall;
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;
            holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            GameObject inst = Object.Instantiate(prefab, holder.transform, false);
            inst.name = modelName;
            inst.transform.localScale = Vector3.Scale(inst.transform.localScale, scale);
            TerrainArtCatalog.ApplyPropMaterials(inst);

            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = GrayboxLayers.TallWall;
            }
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(c);
            }

            Renderer[] renderers = inst.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds combined = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    combined.Encapsulate(renderers[i].bounds);
                }

                if (snapBottomToLocalY)
                {
                    float targetWorldY = holder.transform.position.y;
                    float dy = targetWorldY - combined.min.y;
                    inst.transform.position += Vector3.up * dy;
                    combined.center += Vector3.up * dy;
                }

                topLocalY = combined.max.y - parent.position.y;
            }

            if (colliderSize.sqrMagnitude > 0.001f)
            {
                BoxCollider box = holder.AddComponent<BoxCollider>();
                box.size = colliderSize;
                box.center = new Vector3(0f, colliderSize.y * 0.5f, 0f);
                navColliders.Add(box);
            }
        }

        /// <summary>
        /// Central Core architectural islands (Observatory control booth, QuarantineWard nursing partition,
        /// BlackoutSubstation HV transformer steel cage). Breaks straight cross-room sightlines so players
        /// must flank and peek around the core. Strictly within r &lt;= 2.2m &lt; 3.6m.
        /// </summary>
        private static void BuildCentralCore(Transform parent, RoomArchetypeId archetype, float ceilingHeight, List<Collider> navColliders)
        {
            if (archetype == RoomArchetypeId.Observatory)
            {
                BuildObservatoryControlIsland(parent, ceilingHeight, navColliders);
            }
            else if (archetype == RoomArchetypeId.QuarantineWard)
            {
                BuildQuarantineNursingPartition(parent, ceilingHeight, navColliders);
            }
            else
            {
                BuildSubstationTransformerCage(parent, ceilingHeight, navColliders);
            }
        }

        private static void BuildObservatoryControlIsland(Transform parent, float ceilingHeight, List<Collider> navColliders)
        {
            const float halfW = 1.26f; // 2.52m wide
            const float halfL = 1.66f; // 3.32m long -> max corner r = 2.08m <= 3.6m
            const float coreH = 3.12f;

            // 4 corner steel mullions
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    AddSolidBox(parent, $"ObsCorePost_{sx}_{sz}",
                        new Vector3(sx * halfW, coreH * 0.5f, sz * halfL),
                        new Vector3(0.24f, coreH, 0.24f),
                        Quaternion.identity, chamferRibMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: true);
                }
            }

            // Solid front & back end bulkheads (blocks straight sightline along Z)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                AddSolidBox(parent, $"ObsCoreEndWall_{sz}",
                    new Vector3(0f, coreH * 0.5f, sz * halfL),
                    new Vector3(halfW * 2f - 0.12f, coreH, 0.22f),
                    Quaternion.identity, clinicalWallMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: true);
            }

            // Dual-sided glass-windowed observation walls on left & right flanks (x = +/- halfW)
            for (int sx = -1; sx <= 1; sx += 2)
            {
                // Solid lower console knee-wall (y = 0..1.18m)
                AddSolidBox(parent, $"ObsCoreKneeWall_{sx}",
                    new Vector3(sx * halfW, 0.59f, 0f),
                    new Vector3(0.24f, 1.18f, halfL * 2f - 0.16f),
                    Quaternion.identity, bulkheadWallMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: true);

                // Industrial 2K PBR steel security wire-mesh observation screen (Deferred-native cutout, true see-through)
                AddSolidBox(parent, $"ObsCoreWindow_{sx}",
                    new Vector3(sx * halfW, 1.70f, 0f),
                    new Vector3(0.08f, 1.04f, halfL * 2f - 0.24f),
                    Quaternion.identity, wireMeshCageMat, GrayboxLayers.SeeThroughBarrier, navColliders, addMapSilhouette: false);

                // Center vertical window mullion
                AddVisualBox(parent, $"ObsCoreMullion_{sx}",
                    new Vector3(sx * halfW, 1.70f, 0f),
                    new Vector3(0.14f, 1.06f, 0.12f),
                    Quaternion.identity, chamferRibMat, GrayboxLayers.TallWall);

                // Solid upper header fascia (y = 2.22..3.12m)
                AddSolidBox(parent, $"ObsCoreHeader_{sx}",
                    new Vector3(sx * halfW, 2.67f, 0f),
                    new Vector3(0.24f, 0.90f, halfL * 2f - 0.16f),
                    Quaternion.identity, clinicalWallMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: false);
            }

            // Central roof canopy & orthogonal ceiling beams (Ceiling layer, 0 collider)
            AddVisualBox(parent, "ObsCoreCanopy",
                new Vector3(0f, coreH + 0.12f, 0f),
                new Vector3(halfW * 2.25f, 0.24f, halfL * 2.15f),
                Quaternion.identity, chamferRibMat, GrayboxLayers.Ceiling);

            BuildOrthogonalCeilingFrame(parent, RoomArchetypeId.Observatory, ceilingHeight, isMega: false);
        }

        private static void BuildQuarantineNursingPartition(Transform parent, float ceilingHeight, List<Collider> navColliders)
        {
            // Sized cleanly inside x in [-0.95, +0.95], z in [-1.15, +1.15] (max r = 1.49m <= 3.6m)
            // so it never clips hospital beds (x = +/-2.05) or medical carts (z = +1.85, -1.35).
            const float wallLen = 2.26f;
            const float wallH = 3.05f;

            // Main central clinical spine partition along Z: lower solid half-wall + observation screen + upper header
            AddSolidBox(parent, "WardCoreLowerWall",
                new Vector3(0f, 0.60f, 0f),
                new Vector3(0.24f, 1.20f, wallLen),
                Quaternion.identity, clinicalWallMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: true);

            AddSolidBox(parent, "WardCoreWindowScreen",
                new Vector3(0f, 1.66f, 0f),
                new Vector3(0.08f, 0.92f, wallLen - 0.36f),
                Quaternion.identity, wireMeshCageMat, GrayboxLayers.SeeThroughBarrier, navColliders, addMapSilhouette: false);

            AddSolidBox(parent, "WardCoreUpperHeader",
                new Vector3(0f, 2.58f, 0f),
                new Vector3(0.24f, 0.94f, wallLen),
                Quaternion.identity, clinicalWallMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: false);

            // End steel pilasters capping the partition
            for (int sz = -1; sz <= 1; sz += 2)
            {
                AddSolidBox(parent, $"WardCorePilaster_{sz}",
                    new Vector3(0f, wallH * 0.5f, sz * (wallLen * 0.5f)),
                    new Vector3(0.30f, wallH, 0.24f),
                    Quaternion.identity, chamferRibMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: true);
            }

            // Cross T-wing nursing station desk counter (y = 0..1.05m, x in [-0.92, +0.92])
            AddSolidBox(parent, "WardNursingDeskWing",
                new Vector3(0f, 0.52f, 0f),
                new Vector3(1.84f, 1.04f, 0.44f),
                Quaternion.identity, bulkheadWallMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: true);

            // Overhead clinical drop-soffit beam
            AddVisualBox(parent, "WardCoreSoffit",
                new Vector3(0f, Mathf.Min(ceilingHeight - 0.20f, 3.25f), 0f),
                new Vector3(2.20f, 0.24f, wallLen + 0.45f),
                Quaternion.identity, clinicalWallMat, GrayboxLayers.Ceiling);

            BuildOrthogonalCeilingFrame(parent, RoomArchetypeId.QuarantineWard, ceilingHeight, isMega: false);
        }

        private static void BuildSubstationTransformerCage(Transform parent, float ceilingHeight, List<Collider> navColliders)
        {
            const float cageHalf = 1.35f; // 2.7m x 2.7m cage -> max corner r = 1.91m <= 3.6m
            const float cageH = 2.75f;

            // Central solid cast-iron HV transformer core (blocks sightline completely)
            AddSolidBox(parent, "SubstationHVCore",
                new Vector3(0f, 1.18f, 0f),
                new Vector3(1.56f, 2.36f, 1.46f),
                Quaternion.identity, transformerCoreMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: true);

            // 3 ceramic high-voltage insulator bushings rising from transformer top (visual)
            for (int i = -1; i <= 1; i++)
            {
                AddVisualBox(parent, $"HVBushing_{i}",
                    new Vector3(i * 0.46f, 2.66f, 0f),
                    new Vector3(0.16f, 0.62f, 0.16f),
                    Quaternion.identity, ceramicInsulatorMat, GrayboxLayers.TallWall);
            }

            // 4 corner I-beam cage posts (solid TallWall)
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    AddSolidBox(parent, $"CagePost_{sx}_{sz}",
                        new Vector3(sx * cageHalf, cageH * 0.5f, sz * cageHalf),
                        new Vector3(0.20f, cageH, 0.20f),
                        Quaternion.identity, chamferRibMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: true);
                }
            }

            // Wire-mesh security cage walls on all 4 sides (SeeThroughBarrier + BoxCollider)
            for (int side = -1; side <= 1; side += 2)
            {
                AddSolidBox(parent, $"CageMeshX_{side}",
                    new Vector3(side * cageHalf, cageH * 0.5f, 0f),
                    new Vector3(0.08f, cageH, cageHalf * 2f - 0.16f),
                    Quaternion.identity, wireMeshCageMat, GrayboxLayers.SeeThroughBarrier, navColliders, addMapSilhouette: false);

                AddSolidBox(parent, $"CageMeshZ_{side}",
                    new Vector3(0f, cageH * 0.5f, side * cageHalf),
                    new Vector3(cageHalf * 2f - 0.16f, cageH, 0.08f),
                    Quaternion.identity, wireMeshCageMat, GrayboxLayers.SeeThroughBarrier, navColliders, addMapSilhouette: false);
            }

            // Overhead busbar cable gantry (Ceiling layer, 0 collider)
            float gantryY = Mathf.Min(ceilingHeight - 0.55f, 3.45f);
            AddVisualBox(parent, "SubstationBusbarGantry",
                new Vector3(0f, gantryY, 0f),
                new Vector3(cageHalf * 2.6f, 0.22f, 0.55f),
                Quaternion.identity, chamferRibMat, GrayboxLayers.Ceiling);
            AddVisualBox(parent, "SubstationBusbarCross",
                new Vector3(0f, gantryY, 0f),
                new Vector3(0.55f, 0.22f, cageHalf * 2.6f),
                Quaternion.identity, chamferRibMat, GrayboxLayers.Ceiling);
        }

        /// <summary>
        /// Z-Baffle (Utility & CagedInspection):
        /// Two staggered 2.8m heavy industrial bulkhead walls with cutout/barred observation slits
        /// forming an S-curve traversal path (max corner r = 2.88m &lt;= 3.6m, 2.16m clear S-gap between baffles),
        /// topped by Dead Space-style chamfered overhead ribs & lowered soffit ceiling.
        /// </summary>
        private static void BuildZBaffle(Transform parent, float ceilingHeight, List<Collider> navColliders)
        {
            const float wallThickness = 0.34f;
            const float wallH = 3.16f;
            const float wingW = 0.75f;
            const float windowW = 1.30f; // Total baffle length = 0.75 + 1.30 + 0.75 = 2.80m

            // Two staggered baffles: (-1.10, -1.25) and (+1.10, +1.25) -> max corner r = sqrt(2.50^2 + 1.42^2) = 2.875m <= 3.6m
            Vector2[] centers =
            {
                new Vector2(-1.10f, -1.25f),
                new Vector2(+1.10f, +1.25f)
            };

            for (int b = 0; b < centers.Length; b++)
            {
                float cx = centers[b].x;
                float cz = centers[b].y;
                float wingOffset = (windowW + wingW) * 0.5f; // 1.025m

                // Left & right full-height armored bulkhead wing piers
                for (int side = -1; side <= 1; side += 2)
                {
                    AddSolidBox(parent, $"ZBafflePier_{b}_{side}",
                        new Vector3(cx + side * wingOffset, wallH * 0.5f, cz),
                        new Vector3(wingW, wallH, wallThickness),
                        Quaternion.identity, bulkheadWallMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: true);
                }

                // Center lower bulkhead (y = 0..1.24m)
                AddSolidBox(parent, $"ZBaffleLower_{b}",
                    new Vector3(cx, 0.62f, cz),
                    new Vector3(windowW, 1.24f, wallThickness),
                    Quaternion.identity, bulkheadWallMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: true);

                // Center observation slit barrier (y = 1.24..2.06m, SeeThroughBarrier with security bars)
                AddSolidBox(parent, $"ZBaffleWindow_{b}",
                    new Vector3(cx, 1.65f, cz),
                    new Vector3(windowW, 0.82f, 0.08f),
                    Quaternion.identity, wireMeshCageMat, GrayboxLayers.SeeThroughBarrier, navColliders, addMapSilhouette: false);

                for (int bar = -1; bar <= 1; bar++)
                {
                    AddVisualBox(parent, $"ZBaffleBar_{b}_{bar}",
                        new Vector3(cx + bar * 0.34f, 1.65f, cz),
                        new Vector3(0.06f, 0.84f, 0.14f),
                        Quaternion.identity, chamferRibMat, GrayboxLayers.TallWall);
                }

                // Center upper bulkhead lintel (y = 2.06..3.16m)
                AddSolidBox(parent, $"ZBaffleUpper_{b}",
                    new Vector3(cx, 2.61f, cz),
                    new Vector3(windowW, 1.10f, wallThickness),
                    Quaternion.identity, bulkheadWallMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: false);
            }

            // Overhead Dead Space chamfered ribs & lowered soffit deck (Ceiling layer, 0 collider)
            float soffitY = Mathf.Min(ceilingHeight - 0.18f, 3.48f);
            const float ribHalfW = 2.85f;
            float[] zStations = { -3.6f, -1.25f, 1.25f, 3.6f };

            AddVisualBox(parent, "ZBaffleSoffitDeck",
                new Vector3(0f, soffitY + 0.14f, 0f),
                new Vector3(ribHalfW * 2.05f, 0.22f, 8.8f),
                Quaternion.identity, bulkheadWallMat, GrayboxLayers.Ceiling);

            for (int i = 0; i < zStations.Length; i++)
            {
                float z = zStations[i];
                for (int side = -1; side <= 1; side += 2)
                {
                    AddVisualBox(parent, $"ZBaffleChamferRib_{i}_{side}",
                        new Vector3(side * (ribHalfW - 0.32f), soffitY - 0.42f, z),
                        new Vector3(0.28f, 1.12f, 0.34f),
                        Quaternion.Euler(0f, 0f, side * 42f),
                        chamferRibMat, GrayboxLayers.Ceiling);
                }

                AddVisualBox(parent, $"ZBaffleRibHeader_{i}",
                    new Vector3(0f, soffitY - 0.04f, z),
                    new Vector3(ribHalfW * 1.66f, 0.26f, 0.34f),
                    Quaternion.identity, chamferRibMat, GrayboxLayers.Ceiling);
            }
        }

        /// <summary>
        /// Split-Level Catwalk (FloodedPump & DrillingTunnel):
        /// Dual flanking y = +0.75m metal grating inspection walkways (x = +/-1.90m, width 1.10m, leaving a 2.70m central channel)
        /// with gentle 20-degree walkable industrial ramps at both ends (max corner r = 3.58m &lt;= 3.60m),
        /// solid under-deck girders & outer safety guardrails registered with RoomMap,
        /// plus the overhead semi-circular ribbed steel tunnel vault.
        /// </summary>
        private static void BuildSplitLevelCatwalk(Transform parent, float ceilingHeight, List<Collider> navColliders)
        {
            const float deckTopY = 0.75f;
            const float deckThick = 0.12f;
            const float catwalkX = 1.90f;    // x in [1.35, 2.45]
            const float catwalkW = 1.10f;
            const float deckHalfL = 0.55f;   // z in [-0.55, +0.55]
            const float rampRun = 2.06f;     // atan2(0.75, 2.06) = 20.0 deg; outer tip z = +/-2.61 -> r = 3.58m <= 3.60m

            float slopeLen = Mathf.Sqrt(rampRun * rampRun + deckTopY * deckTopY);
            float slopeRad = Mathf.Atan2(deckTopY, rampRun);
            float slopeDeg = slopeRad * Mathf.Rad2Deg;

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * catwalkX;

                // Elevated walkable metal grating deck (BoxCollider on TallWall; NOT blocked in navColliders so players walk smoothly)
                AddWalkableBox(parent, $"CatwalkDeck_{side}",
                    new Vector3(x, deckTopY - deckThick * 0.5f, 0f),
                    new Vector3(catwalkW, deckThick, deckHalfL * 2f),
                    Quaternion.identity, gratingDeckMat, addMapSilhouette: true);

                // Gentle 20-deg walkable industrial ramps at both north (+Z) and south (-Z) ends
                for (int end = -1; end <= 1; end += 2)
                {
                    float rampCenterZ = end * (deckHalfL + rampRun * 0.5f);
                    // Slope descends outward along end * +Z: rotate around X by end * +slopeDeg
                    float pitchX = end * slopeDeg;
                    float normalY = -Mathf.Cos(slopeRad) * (RampThickness * 0.5f);
                    float normalZ = -end * Mathf.Sin(slopeRad) * (RampThickness * 0.5f);

                    AddWalkableBox(parent, $"CatwalkRamp_{side}_{end}",
                        new Vector3(x, deckTopY * 0.5f + normalY, rampCenterZ + normalZ),
                        new Vector3(catwalkW, RampThickness, slopeLen),
                        Quaternion.Euler(pitchX, 0f, 0f),
                        gratingDeckMat, addMapSilhouette: true);
                }

                // Under-deck solid support piers (registered as fixed props so Onis steer around the side drop-offs cleanly)
                for (int end = -1; end <= 1; end += 2)
                {
                    AddSolidBox(parent, $"CatwalkSupportPier_{side}_{end}",
                        new Vector3(x, (deckTopY - deckThick) * 0.5f, end * (deckHalfL - 0.12f)),
                        new Vector3(catwalkW - 0.10f, deckTopY - deckThick, 0.22f),
                        Quaternion.identity, chamferRibMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: false);
                }

                // Outer edge safety guardrail along elevated deck (x = side * 2.40m, y = 0.75..1.72m)
                AddSolidBox(parent, $"CatwalkOuterRail_{side}",
                    new Vector3(side * (catwalkX + catwalkW * 0.5f - 0.06f), deckTopY + 0.48f, 0f),
                    new Vector3(0.10f, 0.96f, deckHalfL * 2f),
                    Quaternion.identity, hazardRailMat, GrayboxLayers.SeeThroughBarrier, navColliders, addMapSilhouette: false);
            }

            // Overhead semi-circular ribbed concrete/steel bored tunnel vault (Ceiling layer, 0 collider)
            BuildArchedTunnelVaultCeiling(parent, ceilingHeight);
        }

        private static void BuildArchedTunnelVaultCeiling(Transform parent, float ceilingHeight)
        {
            float archRadius = 4.35f;
            float springY = 1.15f;
            float maxApex = Mathf.Min(ceilingHeight - 0.15f, 4.95f);
            float scaleY = Mathf.Clamp((maxApex - springY) / archRadius, 0.55f, 1.0f);
            float[] zRibs = { -4.4f, -2.2f, 0f, 2.2f, 4.4f };
            const int arcSegs = 7;

            for (int r = 0; r < zRibs.Length; r++)
            {
                float z = zRibs[r];
                for (int s = 0; s < arcSegs; s++)
                {
                    float a0 = Mathf.Deg2Rad * Mathf.Lerp(22f, 158f, (float)s / arcSegs);
                    float a1 = Mathf.Deg2Rad * Mathf.Lerp(22f, 158f, (float)(s + 1) / arcSegs);
                    Vector3 p0 = new Vector3(Mathf.Cos(a0) * archRadius, springY + Mathf.Sin(a0) * archRadius * scaleY, z);
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * archRadius, springY + Mathf.Sin(a1) * archRadius * scaleY, z);
                    Vector3 mid = (p0 + p1) * 0.5f;
                    Vector3 dir = p1 - p0;
                    float len = dir.magnitude;
                    float angleZ = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

                    AddVisualBox(parent, $"TunnelRib_{r}_{s}", mid,
                        new Vector3(len + 0.08f, 0.28f, 0.34f),
                        Quaternion.Euler(0f, 0f, angleZ),
                        tunnelArchMat, GrayboxLayers.Ceiling);

                    if (r < zRibs.Length - 1 && s >= 1 && s <= arcSegs - 2)
                    {
                        Vector3 linerMid = mid + new Vector3(0f, 0.14f, 1.10f);
                        AddVisualBox(parent, $"TunnelLiner_{r}_{s}", linerMid,
                            new Vector3(len + 0.12f, 0.12f, 2.25f),
                            Quaternion.Euler(0f, 0f, angleZ),
                            bulkheadWallMat, GrayboxLayers.Ceiling);
                    }
                }
            }
        }

        /// <summary>
        /// Straight Gothic stone colonnade & pointed clerestory arches for the 26m SubterraneanChapel.
        /// Inner nave piers sit at x = +/-3.36m, z = +/-1.15m (outside pews at 3.13m, clearing every doorway by &gt; 2.65m)
        /// with real BoxColliders registered via RoomMap.AddFixedProp.
        /// </summary>
        private static void BuildColonnadedCathedralNave(Transform parent, float ceilingHeight, List<Collider> navColliders)
        {
            const float colonnadeX = 3.36f;
            float[] solidZPiers = { -1.15f, 1.15f };
            float[] archZStations = { -4.45f, -1.15f, 1.15f, 4.45f };
            float pierH = Mathf.Min(ceilingHeight - 0.35f, 7.8f);

            // Solid grounded Gothic stone piers (with BoxCollider + RoomMap.AddFixedProp)
            for (int i = 0; i < solidZPiers.Length; i++)
            {
                float z = solidZPiers[i];
                for (int side = -1; side <= 1; side += 2)
                {
                    AddSolidBox(parent, $"NavePier_{i}_{side}",
                        new Vector3(side * colonnadeX, pierH * 0.5f, z),
                        new Vector3(0.46f, pierH, 0.46f),
                        Quaternion.identity, gothicStoneMat, GrayboxLayers.TallWall, navColliders, addMapSilhouette: true);

                    AddVisualBox(parent, $"NavePlinth_{i}_{side}",
                        new Vector3(side * colonnadeX, 0.24f, z),
                        new Vector3(0.68f, 0.48f, 0.68f),
                        Quaternion.identity, gothicStoneMat, GrayboxLayers.TallWall);

                    AddVisualBox(parent, $"NaveCapital_{i}_{side}",
                        new Vector3(side * colonnadeX, pierH - 0.22f, z),
                        new Vector3(0.72f, 0.44f, 0.72f),
                        Quaternion.identity, gothicStoneMat, GrayboxLayers.Ceiling);
                }
            }

            // Overhead pointed Gothic clerestory walls, arch spandrels & transverse nave ribs (Ceiling layer, 0 collider)
            for (int i = 0; i < archZStations.Length; i++)
            {
                float z = archZStations[i];
                if (i < archZStations.Length - 1)
                {
                    float midZ = (z + archZStations[i + 1]) * 0.5f;
                    float span = archZStations[i + 1] - z;
                    float clBottom = 4.25f;
                    float clH = Mathf.Max(0.8f, ceilingHeight - clBottom);

                    for (int side = -1; side <= 1; side += 2)
                    {
                        AddVisualBox(parent, $"NaveClerestory_{i}_{side}",
                            new Vector3(side * colonnadeX, clBottom + clH * 0.5f, midZ),
                            new Vector3(0.36f, clH, span),
                            Quaternion.identity, gothicStoneMat, GrayboxLayers.Ceiling);

                        AddVisualBox(parent, $"NaveArchL_{i}_{side}",
                            new Vector3(side * colonnadeX, 3.78f, z + span * 0.26f),
                            new Vector3(0.40f, 0.26f, span * 0.62f),
                            Quaternion.Euler(-28f, 0f, 0f),
                            gothicStoneMat, GrayboxLayers.Ceiling);

                        AddVisualBox(parent, $"NaveArchR_{i}_{side}",
                            new Vector3(side * colonnadeX, 3.78f, z + span * 0.74f),
                            new Vector3(0.40f, 0.26f, span * 0.62f),
                            Quaternion.Euler(28f, 0f, 0f),
                            gothicStoneMat, GrayboxLayers.Ceiling);
                    }
                }

                AddVisualBox(parent, $"NaveTransverseRib_{i}",
                    new Vector3(0f, pierH - 0.28f, z),
                    new Vector3(colonnadeX * 2f + 0.4f, 0.42f, 0.44f),
                    Quaternion.identity, gothicStoneMat, GrayboxLayers.Ceiling);
            }
        }

        /// <summary>
        /// Overhead 90-degree orthogonal fascia & coffered ceiling frame (y &gt;= 2.68m, Ceiling layer, 0 collider).
        /// Visually squares off rooms at right angles while keeping all doorways and floor space unobstructed.
        /// </summary>
        private static void BuildOrthogonalCeilingFrame(Transform parent, RoomArchetypeId archetype, float ceilingHeight, bool isMega)
        {
            float halfW = archetype == RoomArchetypeId.SubterraneanLavatory ? 4.45f : 4.55f;
            float halfL = isMega ? 6.10f : 4.75f;
            float soffitY = Mathf.Min(ceilingHeight - 0.12f, archetype == RoomArchetypeId.Observatory ? 4.25f : 3.58f);
            Material wallMat = archetype == RoomArchetypeId.Observatory || archetype == RoomArchetypeId.QuarantineWard
                ? clinicalWallMat
                : bulkheadWallMat;

            float fasciaBottom = 2.72f;
            float fasciaH = Mathf.Max(0.42f, ceilingHeight - fasciaBottom);
            float fasciaCenterY = fasciaBottom + fasciaH * 0.5f;

            for (int side = -1; side <= 1; side += 2)
            {
                AddVisualBox(parent, $"OrthoFasciaX_{side}",
                    new Vector3(side * halfW, fasciaCenterY, 0f),
                    new Vector3(0.30f, fasciaH, halfL * 2f + 0.4f),
                    Quaternion.identity, wallMat, GrayboxLayers.Ceiling);

                if (!isMega || side > 0)
                {
                    AddVisualBox(parent, $"OrthoFasciaZ_{side}",
                        new Vector3(0f, fasciaCenterY, side * halfL),
                        new Vector3(halfW * 2f + 0.4f, fasciaH, 0.30f),
                        Quaternion.identity, wallMat, GrayboxLayers.Ceiling);
                }
            }

            AddVisualBox(parent, "OrthoCeilingFrameL", new Vector3(-halfW + 0.45f, soffitY, 0f),
                new Vector3(0.92f, 0.22f, halfL * 2f), Quaternion.identity, chamferRibMat, GrayboxLayers.Ceiling);
            AddVisualBox(parent, "OrthoCeilingFrameR", new Vector3(halfW - 0.45f, soffitY, 0f),
                new Vector3(0.92f, 0.22f, halfL * 2f), Quaternion.identity, chamferRibMat, GrayboxLayers.Ceiling);
        }

        private static void RegisterFixedProps(Room room, RoomMap roomMap, List<Collider> navColliders)
        {
            if (roomMap == null || navColliders == null || navColliders.Count == 0)
            {
                return;
            }

            Physics.SyncTransforms();
            RoomId roomId = RoomMap.ToId(room);
            for (int i = 0; i < navColliders.Count; i++)
            {
                Collider col = navColliders[i];
                if (col == null)
                {
                    continue;
                }

                Bounds b = col.bounds;
                var box = new PropBox(b.center.x, b.center.z, b.extents.x, b.extents.z, b.min.y, b.max.y);
                roomMap.AddFixedProp(roomId, box, col, isTower: false);
            }
        }

        private static BoxCollider AddSolidBox(
            Transform parent,
            string name,
            Vector3 pos,
            Vector3 scale,
            Quaternion rot,
            Material mat,
            int layer,
            List<Collider> navColliders,
            bool addMapSilhouette)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = layer == GrayboxLayers.SeeThroughBarrier
                    ? UnityEngine.Rendering.ShadowCastingMode.Off
                    : UnityEngine.Rendering.ShadowCastingMode.On;
                TerrainArtCatalog.ApplyMetricTiling(r, Mathf.Max(scale.x, scale.z), scale.y, 2.0f);
            }

            BoxCollider col = go.GetComponent<BoxCollider>();
            if (col != null && navColliders != null)
            {
                navColliders.Add(col);
            }

            if (addMapSilhouette)
            {
                AddMapSilhouette(parent, name, pos, scale, rot, mapSolidMat);
            }

            return col;
        }

        private static void AddWalkableBox(
            Transform parent,
            string name,
            Vector3 pos,
            Vector3 scale,
            Quaternion rot,
            Material mat,
            bool addMapSilhouette)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = GrayboxLayers.TallWall;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                TerrainArtCatalog.ApplyMetricTiling(r, scale.x, scale.z, 1.5f);
            }

            if (addMapSilhouette)
            {
                AddMapSilhouette(parent, name, new Vector3(pos.x, MapWallHeight * 0.5f, pos.z),
                    new Vector3(scale.x, MapWallHeight, scale.z), Quaternion.Euler(0f, rot.eulerAngles.y, 0f), mapPlatformMat);
            }
        }

        private static void AddVisualBox(
            Transform parent,
            string name,
            Vector3 pos,
            Vector3 scale,
            Quaternion rot,
            Material mat,
            int layer)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = layer;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = layer == GrayboxLayers.Ceiling
                    ? UnityEngine.Rendering.ShadowCastingMode.Off
                    : UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        private static void AddMapSilhouette(Transform parent, string baseName, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject mapGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mapGo.name = $"Map_{baseName}";
            mapGo.layer = GrayboxLayers.MapWall;
            Object.DestroyImmediate(mapGo.GetComponent<Collider>());
            mapGo.transform.SetParent(parent, false);
            mapGo.transform.localPosition = new Vector3(pos.x, MapWallHeight * 0.5f, pos.z);
            mapGo.transform.localRotation = rot;
            mapGo.transform.localScale = new Vector3(scale.x, MapWallHeight, scale.z);

            Renderer r = mapGo.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void EnsureMaterials()
        {
            if (bulkheadWallMat != null)
            {
                return;
            }

            Shader standard = Shader.Find("Standard");

            bulkheadWallMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "CorrugatedShutter", new Color(0.28f, 0.31f, 0.35f), 0.42f, 0.36f, false, 0.85f));

            chamferRibMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "CorrugatedShutter", new Color(0.18f, 0.20f, 0.23f), 0.72f, 0.44f, false, 0.90f));

            tunnelArchMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "ConcretePartition", new Color(0.24f, 0.22f, 0.20f), 0.58f, 0.34f, false, 0.95f));

            gothicStoneMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "WeatheredCathedralStone", new Color(0.52f, 0.48f, 0.44f), 0.08f, 0.22f, false, 1.15f));

            clinicalWallMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "StainedGlazedTile", new Color(0.68f, 0.74f, 0.70f), 0.08f, 0.58f, false, 1.05f));

            olivePlasterMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "PeelingOlivePlaster", new Color(0.68f, 0.70f, 0.64f), 0.06f, 0.26f, false, 1.05f));

            acousticCeilingMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "AcousticCeilingTile", new Color(0.66f, 0.64f, 0.56f), 0.06f, 0.22f, false, 0.95f));

            diamondPlateMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "RustedDiamondPlate", new Color(0.46f, 0.44f, 0.42f), 0.74f, 0.42f, false, 1.15f));

            hazardRailMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "CorrugatedShutter", new Color(0.54f, 0.40f, 0.12f), 0.55f, 0.38f, false, 0.75f));

            gratingDeckMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "RustedDiamondPlate", new Color(0.48f, 0.50f, 0.52f), 0.78f, 0.44f, false, 1.10f));

            wireMeshCageMat = TerrainArtCatalog.GetPbrMaterial(
                "WireMesh", new Color(0.45f, 0.52f, 0.55f), 0.80f, 0.48f, cutout: true);

            transformerCoreMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "Props/Prop_CastIron", new Color(0.16f, 0.18f, 0.20f), 0.82f, 0.42f, false, 1.10f));

            ceramicInsulatorMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                "ConcretePartition", new Color(0.46f, 0.42f, 0.36f), 0.12f, 0.58f, false, 0.85f));

            // Keep armoredGlassMat aliased to Deferred-native 2K PBR WireMesh (never opaque flat cyan Standard Transparent)
            armoredGlassMat = wireMeshCageMat;

            mapSolidMat = new Material(standard)
            {
                name = "InteriorShell_MapSolid",
                color = new Color(0.54f, 0.56f, 0.58f, 1f)
            };

            mapPlatformMat = new Material(standard)
            {
                name = "InteriorShell_MapPlatform",
                color = new Color(0.62f, 0.66f, 0.64f, 1f)
            };
        }
    }
}
