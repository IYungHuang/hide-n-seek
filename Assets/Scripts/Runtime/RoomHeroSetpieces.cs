using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public enum MegaChamberRole
    {
        None = 0,
        Primary = 1,   // Focal end (e.g. Cathedral Altar end / Shower end)
        Secondary = 2  // Nave / Approach end facing Primary across the merged open edge
    }

    /// <summary>
    /// Spawns narrative, sightline-breaking hero setpieces for D-6 Subterranean Chapel, D-7 Quarantine Ward,
    /// D-8 Central Ventilation Atrium (3-hex 12.5m shaft), and D-9 Subterranean Lavatory & Showers
    /// as children of <see cref="Room"/> so they rotate and move intact with B-029 reconfiguration.
    /// </summary>
    public static class RoomHeroSetpieces
    {
        private static Material chainMat;
        private static Material curtainMat;
        private static Material curtainRailMat;
        private static Material redRunnerMat;
        private static Material tapestryMat;
        private static Material darkIronMat;
        private static Material tileWallMat;
        private static Material stallMetalMat;
        private static Material porcelainMat;
        private static Material chromeMat;
        private static Material mirrorMat;
        private static Material wetPuddleMat;

        public static GameObject SpawnForRoom(
            Room room,
            RoomArchetypeAssignment assignment,
            float ceilingHeight = 5.4f,
            MegaChamberRole megaRole = MegaChamberRole.None,
            float megaAxisYaw = 0f,
            int floor = 1)
        {
            if (room == null)
            {
                return null;
            }

            bool supported = assignment.Archetype == RoomArchetypeId.SubterraneanChapel
                          || assignment.Archetype == RoomArchetypeId.QuarantineWard
                          || assignment.Archetype == RoomArchetypeId.SubterraneanLavatory
                          || assignment.Archetype == RoomArchetypeId.Observatory
                          || assignment.Archetype == RoomArchetypeId.BlackoutSubstation
                          || assignment.Archetype == RoomArchetypeId.FloodedPump
                          || assignment.Archetype == RoomArchetypeId.DrillingTunnel
                          || assignment.Archetype == RoomArchetypeId.CagedInspection
                          || assignment.Archetype == RoomArchetypeId.Utility;
            if (!supported)
            {
                return null;
            }

            HeroPropCatalog catalog = HeroPropCatalog.Load();

            Transform existing = room.transform.Find("HeroSetpiece");
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            var root = new GameObject("HeroSetpiece");
            root.transform.SetParent(room.transform, false);
            root.transform.localPosition = Vector3.zero;
            float yaw = megaRole != MegaChamberRole.None ? megaAxisYaw : assignment.LayoutRotationStep * 60f;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            Physics.SyncTransforms();

            if (assignment.Archetype == RoomArchetypeId.SubterraneanChapel)
            {
                FloorDescentProfile descentProfile = FloorDescentProfile.ForFloor(floor);
                ChapelStageMarker marker = root.AddComponent<ChapelStageMarker>();
                marker.Configure(descentProfile);
                if (catalog != null)
                {
                    BuildSubterraneanChapel(root.transform, catalog, ceilingHeight, megaRole, descentProfile);
                }
            }
            else if (assignment.Archetype == RoomArchetypeId.QuarantineWard && catalog != null)
            {
                BuildQuarantineWard(root.transform, catalog, ceilingHeight, megaRole);
            }
            else if (assignment.Archetype == RoomArchetypeId.SubterraneanLavatory)
            {
                BuildSubterraneanLavatory(root.transform, ceilingHeight, megaRole);
            }
            else if (assignment.Archetype == RoomArchetypeId.Observatory)
            {
                BuildObservatorySetpiece(root.transform, ceilingHeight);
            }
            else if (assignment.Archetype == RoomArchetypeId.BlackoutSubstation)
            {
                BuildBlackoutSubstationSetpiece(root.transform, ceilingHeight);
            }
            else if (assignment.Archetype == RoomArchetypeId.FloodedPump)
            {
                BuildFloodedPumpSetpiece(root.transform, ceilingHeight);
            }
            else if (assignment.Archetype == RoomArchetypeId.DrillingTunnel)
            {
                BuildDrillingTunnelSetpiece(root.transform, ceilingHeight);
            }
            else if (assignment.Archetype == RoomArchetypeId.CagedInspection)
            {
                BuildCagedInspectionSetpiece(root.transform, ceilingHeight);
            }
            else if (assignment.Archetype == RoomArchetypeId.Utility)
            {
                BuildUtilitySetpiece(root.transform, ceilingHeight);
            }

            Physics.SyncTransforms();
            HeroSetpieceClearanceResolver resolver = root.AddComponent<HeroSetpieceClearanceResolver>();
            resolver.Configure(room);
            return root;
        }

        /// <summary>
        /// Spawns the monumental 12.5m Central Ventilation Abyss centerpiece (11m rotating 6-blade industrial fan
        /// cutting dramatic moving light beams from a cold overhead shadow-casting spotlight + central shaft grate).
        /// </summary>
        public static GameObject SpawnVentilationAtriumCenterpiece(Transform parent, Vector3 worldCentroid, float ceilingHeight = 12.5f)
        {
            EnsureMaterials();

            var root = new GameObject("VentilationAtriumCenterpiece");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(worldCentroid.x, 0f, worldCentroid.z);

            // 1. Central floor exhaust pit grate + low industrial safety ring (walkable/visual compass)
            GameObject grate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            grate.name = "AtriumExhaustGrate";
            Object.DestroyImmediate(grate.GetComponent<Collider>());
            grate.transform.SetParent(root.transform, false);
            grate.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            grate.transform.localScale = new Vector3(4.2f, 0.025f, 4.2f);
            Renderer gr = grate.GetComponent<Renderer>();
            if (gr != null) gr.sharedMaterial = darkIronMat;

            // 6 low hazard bollards around the central grate
            for (int i = 0; i < 6; i++)
            {
                float rad = Mathf.Deg2Rad * (i * 60f);
                Vector3 pos = new Vector3(Mathf.Cos(rad) * 2.4f, 0.45f, Mathf.Sin(rad) * 2.4f);
                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = $"AtriumBollard_{i}";
                Object.DestroyImmediate(post.GetComponent<Collider>());
                post.transform.SetParent(root.transform, false);
                post.transform.localPosition = pos;
                post.transform.localScale = new Vector3(0.11f, 0.45f, 0.11f);
                Renderer pr = post.GetComponent<Renderer>();
                if (pr != null) pr.sharedMaterial = stallMetalMat;
            }

            // 2. Monumental 11m diameter 6-blade industrial exhaust fan suspended at y = ceilingHeight - 1.6m
            float fanY = Mathf.Max(7.5f, ceilingHeight - 1.6f);
            var fanPivot = new GameObject("GiantVentFanPivot");
            fanPivot.layer = GrayboxLayers.Ceiling;
            fanPivot.transform.SetParent(root.transform, false);
            fanPivot.transform.localPosition = new Vector3(0f, fanY, 0f);

            // Heavy central hub + drive shaft to ceiling
            GameObject hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hub.name = "FanHub";
            hub.layer = GrayboxLayers.Ceiling;
            Object.DestroyImmediate(hub.GetComponent<Collider>());
            hub.transform.SetParent(fanPivot.transform, false);
            hub.transform.localPosition = Vector3.zero;
            hub.transform.localScale = new Vector3(1.6f, 0.45f, 1.6f);
            Renderer hr = hub.GetComponent<Renderer>();
            if (hr != null) hr.sharedMaterial = darkIronMat;

            // 6 pitched steel blades (5.4m long each -> 10.8m total diameter) casting sweeping shadows across the 3-hex floor
            for (int b = 0; b < 6; b++)
            {
                var bladeHolder = new GameObject($"FanBladeHolder_{b}");
                bladeHolder.layer = GrayboxLayers.Ceiling;
                bladeHolder.transform.SetParent(fanPivot.transform, false);
                bladeHolder.transform.localRotation = Quaternion.Euler(0f, b * 60f, 0f);

                GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blade.name = $"FanBlade_{b}";
                blade.layer = GrayboxLayers.Ceiling;
                Object.DestroyImmediate(blade.GetComponent<Collider>());
                blade.transform.SetParent(bladeHolder.transform, false);
                blade.transform.localPosition = new Vector3(0f, 0f, 3.2f);
                blade.transform.localRotation = Quaternion.Euler(0f, 0f, 18f);
                blade.transform.localScale = new Vector3(1.15f, 0.08f, 5.2f);
                Renderer br = blade.GetComponent<Renderer>();
                if (br != null)
                {
                    br.sharedMaterial = darkIronMat;
                    br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                }
            }

            fanPivot.AddComponent<RotatingVentFan>();

            // 2b. Backlit cold-white ventilation skylight disc above the fan blades so the 11m rotating fan reads as a dramatic silhouette!
            GameObject skylight = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            skylight.name = "AtriumSkylightBacklight";
            skylight.layer = GrayboxLayers.Ceiling;
            Object.DestroyImmediate(skylight.GetComponent<Collider>());
            skylight.transform.SetParent(root.transform, false);
            skylight.transform.localPosition = new Vector3(0f, ceilingHeight - 0.12f, 0f);
            skylight.transform.localScale = new Vector3(11.6f, 0.05f, 11.6f);
            var skyMat = new Material(Shader.Find("Standard")) { name = "Mat_AtriumSkylight", color = new Color(0.65f, 0.80f, 0.92f) };
            skyMat.EnableKeyword("_EMISSION");
            skyMat.SetColor("_EmissionColor", new Color(0.55f, 0.72f, 0.88f) * 1.6f);
            Renderer skyR = skylight.GetComponent<Renderer>();
            if (skyR != null)
            {
                skyR.sharedMaterial = skyMat;
                skyR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 2c. Structural shaft wall rings at 7.2m and 9.4m so the upper 12.5m abyss reads as industrial architecture
            float[] ringHeights = { 7.2f, 9.4f };
            for (int rIdx = 0; rIdx < ringHeights.Length; rIdx++)
            {
                float ry = ringHeights[rIdx];
                for (int s = 0; s < 6; s++)
                {
                    float ang = Mathf.Deg2Rad * (s * 60f + 30f);
                    Vector3 rPos = new Vector3(Mathf.Cos(ang) * 6.4f, ry, Mathf.Sin(ang) * 6.4f);
                    GameObject rib = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rib.name = $"AtriumShaftRib_{rIdx}_{s}";
                    rib.layer = GrayboxLayers.Ceiling;
                    Object.DestroyImmediate(rib.GetComponent<Collider>());
                    rib.transform.SetParent(root.transform, false);
                    rib.transform.localPosition = rPos;
                    rib.transform.localRotation = Quaternion.LookRotation(-rPos.normalized, Vector3.up);
                    rib.transform.localScale = new Vector3(7.4f, 0.32f, 0.45f);
                    Renderer rbr = rib.GetComponent<Renderer>();
                    if (rbr != null) rbr.sharedMaterial = darkIronMat;
                }
            }

            // 3. Overhead cold-white shaft spotlight above the fan blades projecting sweeping rotating shadow bands!
            var spotObj = new GameObject("AtriumShaftSpotlight");
            spotObj.transform.SetParent(root.transform, false);
            spotObj.transform.localPosition = new Vector3(0f, ceilingHeight - 0.35f, 0f);
            spotObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Light spot = spotObj.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = 28f;
            spot.spotAngle = 126f;
            spot.intensity = 10.5f;
            spot.color = new Color(0.76f, 0.90f, 1.0f);
            spot.shadows = LightShadows.Soft;
            spot.shadowStrength = 0.90f;
            VolumetricLightShaft.AttachToSpotlight(spotObj.transform, ceilingHeight * 0.95f, 2.8f, 6.8f, new Color(0.55f, 0.82f, 1.0f), peakAlpha: 0.055f);

            // Subtle red warning beacon glow near the hub
            var beaconObj = new GameObject("AtriumWarningBeacon");
            beaconObj.transform.SetParent(root.transform, false);
            beaconObj.transform.localPosition = new Vector3(0f, fanY - 0.6f, 0f);
            Light beacon = beaconObj.AddComponent<Light>();
            beacon.type = LightType.Point;
            beacon.range = 10f;
            beacon.intensity = 1.6f;
            beacon.color = new Color(0.95f, 0.20f, 0.12f);
            beacon.shadows = LightShadows.None;

            // Indirect cold-cyan uplight refracting upward out of the central floor exhaust grate
            var pitGlowObj = new GameObject("AtriumPitIndirectUplight");
            pitGlowObj.transform.SetParent(root.transform, false);
            pitGlowObj.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            pitGlowObj.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            Light pitUp = pitGlowObj.AddComponent<Light>();
            pitUp.type = LightType.Spot;
            pitUp.range = 13f;
            pitUp.spotAngle = 110f;
            pitUp.intensity = 2.4f;
            pitUp.color = new Color(0.30f, 0.74f, 0.88f);
            pitUp.shadows = LightShadows.None;
            RefractedLightShimmer pitShimmer = pitGlowObj.AddComponent<RefractedLightShimmer>();
            pitShimmer.BaseIntensity = 2.4f;
            pitShimmer.AmplitudeRatio = 0.14f;
            pitShimmer.Speed = 1.6f;

            return root;
        }

        private static void BuildSubterraneanChapel(
            Transform parent,
            HeroPropCatalog catalog,
            float ceilingHeight,
            MegaChamberRole megaRole,
            FloorDescentProfile descentProfile)
        {
            EnsureMaterials();
            ChapelMutationStage stage = descentProfile.ChapelStage;
            bool hasAltar = megaRole != MegaChamberRole.Secondary;

            // 0. Faded stained red runner carpet leading straight down the central axis (0 collider)
            float runnerLen = megaRole == MegaChamberRole.Secondary ? 12.2f : (megaRole == MegaChamberRole.Primary ? 9.6f : 8.6f);
            float runnerZ = megaRole == MegaChamberRole.Secondary ? 0.5f : (megaRole == MegaChamberRole.Primary ? -1.4f : -0.8f);
            GameObject runner = GameObject.CreatePrimitive(PrimitiveType.Quad);
            runner.name = "Chapel_RedRunner";
            Object.DestroyImmediate(runner.GetComponent<Collider>());
            runner.transform.SetParent(parent, false);
            runner.transform.localPosition = new Vector3(0f, 0.018f, runnerZ);
            runner.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            runner.transform.localScale = new Vector3(2.05f, runnerLen, 1f);
            Renderer rr = runner.GetComponent<Renderer>();
            if (rr != null)
            {
                rr.sharedMaterial = redRunnerMat;
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 1. Focal point: Stone/iron altar table + bronze chalice + backdrop tapestry & giant iron cross (hides SEC-xx sign)
            if (hasAltar)
            {
                float altarZ = megaRole == MegaChamberRole.Primary ? 2.45f : 1.85f;
                if (catalog.ChapelAltarTable != null)
                {
                    SpawnGroundedProp(catalog.ChapelAltarTable, "Chapel_AltarTable", parent,
                        new Vector3(0f, 0f, altarZ), 180f, new Vector3(1.62f, 1.02f, 0.88f));
                }

                if (catalog.GothicChalice != null)
                {
                    float chaliceYaw = stage >= ChapelMutationStage.Stage2_DampTilted ? 68f : 25f;
                    SpawnVisualProp(catalog.GothicChalice, "Chapel_GothicChalice", parent,
                        new Vector3(0.05f, 1.03f, altarZ - 0.03f), chaliceYaw);
                }

                // Tall tattered crimson tapestry + giant iron cross framing the sanctuary backdrop (progressively tilts deeper underground)
                float backZ = altarZ + 2.35f;
                GameObject tapestry = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tapestry.name = "Chapel_AltarTapestry";
                Object.DestroyImmediate(tapestry.GetComponent<Collider>());
                tapestry.transform.SetParent(parent, false);
                tapestry.transform.localPosition = new Vector3(0f, 3.05f, backZ);
                tapestry.transform.localScale = new Vector3(2.85f, 4.35f, 0.04f);
                Renderer tr = tapestry.GetComponent<Renderer>();
                if (tr != null) tr.sharedMaterial = tapestryMat;

                float crossTiltZ = stage == ChapelMutationStage.Stage3_CollapsedAbyss
                    ? -16.5f
                    : stage == ChapelMutationStage.Stage2_5_MistyAnomalous
                        ? -10.5f
                        : stage == ChapelMutationStage.Stage2_DampTilted
                            ? -6.5f
                            : -3.5f;
                var crossRoot = new GameObject("Chapel_GiantIronCross");
                crossRoot.transform.SetParent(parent, false);
                crossRoot.transform.localPosition = new Vector3(0f, 3.35f, backZ - 0.10f);
                crossRoot.transform.localRotation = Quaternion.Euler(0f, 0f, crossTiltZ);

                GameObject crossV = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(crossV.GetComponent<Collider>());
                crossV.transform.SetParent(crossRoot.transform, false);
                crossV.transform.localScale = new Vector3(0.22f, 3.10f, 0.12f);
                crossV.GetComponent<Renderer>().sharedMaterial = darkIronMat;

                GameObject crossH = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(crossH.GetComponent<Collider>());
                crossH.transform.SetParent(crossRoot.transform, false);
                crossH.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                crossH.transform.localScale = new Vector3(1.75f, 0.22f, 0.12f);
                crossH.GetComponent<Renderer>().sharedMaterial = darkIronMat;

                // Stage 2.5 / Stage 3 anomalous & abyssal altar accent light
                if (stage >= ChapelMutationStage.Stage2_5_MistyAnomalous)
                {
                    bool isAbyss = stage >= ChapelMutationStage.Stage3_CollapsedAbyss;
                    var accentObj = new GameObject(isAbyss ? "Chapel_AbyssAltarAccent" : "Chapel_AnomalousAltarAccent");
                    accentObj.transform.SetParent(parent, false);
                    accentObj.transform.localPosition = new Vector3(0f, 1.85f, altarZ + 0.15f);
                    Light accentLight = accentObj.AddComponent<Light>();
                    accentLight.type = LightType.Point;
                    accentLight.range = isAbyss ? 7.5f : 6.5f;
                    accentLight.intensity = isAbyss ? 2.15f : 1.35f;
                    accentLight.color = isAbyss
                        ? new Color(0.96f, 0.14f, 0.08f)
                        : new Color(0.68f, 0.28f, 0.42f);
                    accentLight.shadows = LightShadows.None;
                }
            }

            // 1b. Architectural uplights revealing the 8.5m cathedral vault ribs and hanging censer chains
            if (ceilingHeight > 6.5f)
            {
                Color vaultColor = stage == ChapelMutationStage.Stage3_CollapsedAbyss
                    ? new Color(0.92f, 0.18f, 0.12f)
                    : stage == ChapelMutationStage.Stage2_5_MistyAnomalous
                        ? new Color(0.56f, 0.72f, 0.82f)
                        : stage == ChapelMutationStage.Stage2_DampTilted
                            ? new Color(0.84f, 0.56f, 0.34f)
                            : new Color(0.95f, 0.56f, 0.26f);

                for (int side = -1; side <= 1; side += 2)
                {
                    var upObj = new GameObject(side < 0 ? "Chapel_VaultUplight_L" : "Chapel_VaultUplight_R");
                    upObj.transform.SetParent(parent, false);
                    upObj.transform.localPosition = new Vector3(side * 4.4f, 4.4f, 0.5f);
                    upObj.transform.localRotation = Quaternion.LookRotation(new Vector3(-side * 0.45f, 1.0f, 0.1f).normalized, Vector3.up);
                    Light upLight = upObj.AddComponent<Light>();
                    upLight.type = LightType.Spot;
                    upLight.range = 10f;
                    upLight.spotAngle = 86f;
                    upLight.intensity = stage == ChapelMutationStage.Stage3_CollapsedAbyss ? 1.95f : 1.65f;
                    upLight.color = vaultColor;
                    upLight.shadows = LightShadows.None;
                }
            }

            // 2. Monumental overhead censer suspended from vaulted ceiling (up to 8.5m!)
            if (catalog.GothicCenser != null)
            {
                float anchorY = Mathf.Max(3.6f, ceilingHeight - 0.16f);
                float censerTopY = ceilingHeight > 6.5f ? 3.35f : 2.95f;
                float chainLen = Mathf.Max(0.25f, anchorY - censerTopY);

                var pivot = new GameObject("Chapel_HangingCenserPivot");
                pivot.transform.SetParent(parent, false);
                pivot.transform.localPosition = new Vector3(0.10f, anchorY, megaRole == MegaChamberRole.Secondary ? 0.8f : 0.10f);

                GameObject chain = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                chain.name = "CenserChain";
                Object.DestroyImmediate(chain.GetComponent<Collider>());
                chain.transform.SetParent(pivot.transform, false);
                chain.transform.localPosition = new Vector3(0f, -chainLen * 0.5f, 0f);
                chain.transform.localScale = new Vector3(0.028f, chainLen * 0.5f, 0.028f);
                Renderer cr = chain.GetComponent<Renderer>();
                if (cr != null) cr.sharedMaterial = chainMat;

                GameObject censer = Object.Instantiate(catalog.GothicCenser, pivot.transform, false);
                censer.name = "Chapel_GothicCenser";
                censer.transform.localPosition = new Vector3(0f, -chainLen, 0f);
                censer.transform.localRotation = Quaternion.identity;

                HangingCenserSway sway = pivot.AddComponent<HangingCenserSway>();
                if (stage >= ChapelMutationStage.Stage2_5_MistyAnomalous)
                {
                    sway.AmplitudeDegrees = stage == ChapelMutationStage.Stage3_CollapsedAbyss ? 7.0f : 5.6f;
                }
            }

            // 3. Pew rows flanking the grand central red runner (+Z faces altar)
            //    Mutates deterministically across F1-3 (Intact) -> F4-5 (DampTilted) -> F6-8 (MistyAnomalous) -> F9-12 (CollapsedAbyss)
            //    while keeping every BoxCollider grounded at y = 0 and cleanly clear of NavePier at x = +/-3.13m.
            if (catalog.BrokenChurchPew != null)
            {
                Vector3 pewCol = new Vector3(1.66f, 0.92f, 0.58f);
                float pewX = stage == ChapelMutationStage.Stage1_Intact
                    ? 2.05f
                    : stage == ChapelMutationStage.Stage2_DampTilted
                        ? 1.92f
                        : stage == ChapelMutationStage.Stage2_5_MistyAnomalous
                            ? 1.88f
                            : 1.82f;

                if (megaRole == MegaChamberRole.Secondary)
                {
                    SpawnMutatedChapelPew(catalog.BrokenChurchPew, "Chapel_Pew_L1", parent,
                        new Vector3(-pewX, 0f, 1.45f), 0f, pewCol, stage, 0);
                    SpawnMutatedChapelPew(catalog.BrokenChurchPew, "Chapel_Pew_R1", parent,
                        new Vector3(pewX, 0f, 1.45f), 3f, pewCol, stage, 1);
                    SpawnMutatedChapelPew(catalog.BrokenChurchPew, "Chapel_Pew_L2", parent,
                        new Vector3(-pewX, 0f, -0.55f), -4f, pewCol, stage, 2);
                    SpawnMutatedChapelPew(catalog.BrokenChurchPew, "Chapel_Pew_R2", parent,
                        new Vector3(pewX, 0f, -0.55f), 4f, pewCol, stage, 3);
                }
                else if (megaRole == MegaChamberRole.Primary)
                {
                    SpawnMutatedChapelPew(catalog.BrokenChurchPew, "Chapel_Pew_L1", parent,
                        new Vector3(-pewX, 0f, -1.10f), 0f, pewCol, stage, 0);
                    SpawnMutatedChapelPew(catalog.BrokenChurchPew, "Chapel_Pew_R1", parent,
                        new Vector3(pewX, 0f, -1.10f), -4f, pewCol, stage, 1);
                }
                else
                {
                    SpawnMutatedChapelPew(catalog.BrokenChurchPew, "Chapel_Pew_L1", parent,
                        new Vector3(-pewX, 0f, -0.35f), 0f, pewCol, stage, 0);
                    SpawnMutatedChapelPew(catalog.BrokenChurchPew, "Chapel_Pew_R1", parent,
                        new Vector3(pewX, 0f, -0.35f), 4f, pewCol, stage, 1);
                    SpawnMutatedChapelPew(catalog.BrokenChurchPew, "Chapel_Pew_L2", parent,
                        new Vector3(-pewX, 0f, -1.95f), -4f, pewCol, stage, 2);
                    SpawnMutatedChapelPew(catalog.BrokenChurchPew, "Chapel_Pew_R2", parent,
                        new Vector3(pewX, 0f, -1.95f), 4f, pewCol, stage, 3);
                }
            }

            // 4. Stage 3 (F9-12): Grounded ConcreteDebrisPile rubble chunks clear of doorways, altar, pews, and NavePier
            if (descentProfile.ChapelHasCollapsedRubble || stage >= ChapelMutationStage.Stage3_CollapsedAbyss)
            {
                if (megaRole == MegaChamberRole.Secondary)
                {
                    SpawnChapelCollapsedRubble(parent, "Chapel_CollapsedRubble_0", new Vector3(-0.42f, 0f, 0.45f), 22f, 0.54f);
                    SpawnChapelCollapsedRubble(parent, "Chapel_CollapsedRubble_1", new Vector3(0.48f, 0f, -1.65f), -34f, 0.52f);
                }
                else
                {
                    SpawnChapelCollapsedRubble(parent, "Chapel_CollapsedRubble_0", new Vector3(-1.02f, 0f, 0.62f), 18f, 0.54f);
                    SpawnChapelCollapsedRubble(parent, "Chapel_CollapsedRubble_1", new Vector3(1.04f, 0f, 0.54f), -27f, 0.50f);
                }
            }
        }

        private static void SpawnMutatedChapelPew(
            GameObject prefab,
            string instanceName,
            Transform parent,
            Vector3 localPos,
            float baseYawDeg,
            Vector3 colliderSize,
            ChapelMutationStage stage,
            int pewSlotIndex)
        {
            if (stage == ChapelMutationStage.Stage1_Intact)
            {
                SpawnGroundedProp(prefab, instanceName, parent, localPos, baseYawDeg, colliderSize);
                return;
            }

            float yawDelta = 0f;
            float rollDeg = 0f;
            switch (stage)
            {
                case ChapelMutationStage.Stage2_DampTilted:
                    // Deterministic ±6..12 deg yaw, 1-2 pews tilted 14..22 deg roll
                    yawDelta = (pewSlotIndex % 2 == 0 ? 1f : -1f) * (7.5f + pewSlotIndex * 1.4f);
                    if (pewSlotIndex == 1) rollDeg = 16.5f;
                    else if (pewSlotIndex == 2) rollDeg = -19.5f;
                    break;

                case ChapelMutationStage.Stage2_5_MistyAnomalous:
                    yawDelta = (pewSlotIndex % 2 == 0 ? -1f : 1f) * (10.5f + pewSlotIndex * 1.8f);
                    if (pewSlotIndex == 0) rollDeg = -18.0f;
                    else if (pewSlotIndex == 1 || pewSlotIndex == 3) rollDeg = 22.0f;
                    break;

                case ChapelMutationStage.Stage3_CollapsedAbyss:
                    yawDelta = (pewSlotIndex % 2 == 0 ? 1f : -1f) * (14.5f + pewSlotIndex * 2.2f);
                    if (pewSlotIndex == 0) rollDeg = 26.0f;
                    else if (pewSlotIndex == 1) rollDeg = -31.0f;
                    else if (pewSlotIndex == 2) rollDeg = 22.5f;
                    break;
            }

            SpawnGroundedProp(prefab, instanceName, parent, localPos, baseYawDeg + yawDelta, colliderSize, rollDeg);
        }

        private static void SpawnChapelCollapsedRubble(
            Transform parent,
            string instanceName,
            Vector3 localPos,
            float yawDeg,
            float uniformScale)
        {
            Vector3 scale = Vector3.one * uniformScale;
            GameObject prefab = TerrainArtCatalog.LoadModel("ConcreteDebrisPile");
            if (prefab != null)
            {
                SpawnCatalogProp(parent, "ConcreteDebrisPile", instanceName, localPos, yawDeg, scale);
                if (parent.Find(instanceName) != null)
                {
                    return;
                }
            }

            // Deterministic grounded fallback rubble chunk if catalog model is unavailable or nudged out
            EnsureMaterials();
            Vector3 colSize = Vector3.Scale(ColliderSizeForModel("ConcreteDebrisPile"), scale);
            var holder = new GameObject(instanceName);
            holder.layer = GrayboxLayers.TallWall;
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;
            holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            BoxCollider box = holder.AddComponent<BoxCollider>();
            box.isTrigger = false;
            box.size = colSize;
            box.center = new Vector3(0f, colSize.y * 0.5f, 0f);

            GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chunk.name = "ConcreteDebrisPile_Fallback";
            chunk.layer = GrayboxLayers.TallWall;
            Object.DestroyImmediate(chunk.GetComponent<Collider>());
            chunk.transform.SetParent(holder.transform, false);
            chunk.transform.localPosition = new Vector3(0f, colSize.y * 0.5f, 0f);
            chunk.transform.localScale = new Vector3(colSize.x * 0.92f, colSize.y, colSize.z * 0.88f);
            Renderer r = chunk.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = darkIronMat;
        }

        private static void BuildQuarantineWard(Transform parent, HeroPropCatalog catalog, float ceilingHeight, MegaChamberRole megaRole)
        {
            if (catalog.RustyHospitalBed != null)
            {
                SpawnGroundedProp(catalog.RustyHospitalBed, "Ward_Bed_A", parent,
                    new Vector3(-2.05f, 0f, 1.35f), 90f, new Vector3(2.00f, 0.95f, 0.92f));
                SpawnGroundedProp(catalog.RustyHospitalBed, "Ward_Bed_B", parent,
                    new Vector3(2.05f, 0f, -0.25f), -90f, new Vector3(2.00f, 0.95f, 0.92f));
                SpawnGroundedProp(catalog.RustyHospitalBed, "Ward_Bed_C", parent,
                    new Vector3(-1.95f, 0f, -1.85f), 84f, new Vector3(2.00f, 0.95f, 0.92f));
            }

            if (catalog.MedicalCart != null)
            {
                SpawnGroundedProp(catalog.MedicalCart, "Ward_Cart_A", parent,
                    new Vector3(-0.75f, 0f, 1.85f), 18f, new Vector3(0.90f, 0.95f, 0.56f));
                SpawnGroundedProp(catalog.MedicalCart, "Ward_Cart_B", parent,
                    new Vector3(0.80f, 0f, -1.35f), -140f, new Vector3(0.90f, 0.95f, 0.56f));
            }

            EnsureMaterials();
            BuildCurtainDivider(parent, "Ward_Curtain_1", new Vector3(-1.35f, 0f, 0.40f), 8f, 1.55f, ceilingHeight);
            BuildCurtainDivider(parent, "Ward_Curtain_2", new Vector3(1.45f, 0f, -1.25f), -12f, 1.50f, ceilingHeight);

            // Cold Morgue & Specimen Containment focal bay in QuarantineWard
            if (megaRole == MegaChamberRole.Primary || megaRole == MegaChamberRole.None)
            {
                SpawnCatalogProp(parent, "AutopsyExamTable", "Ward_AutopsyTable", new Vector3(1.95f, 0f, 1.85f), -18f, Vector3.one);
                SpawnCatalogProp(parent, "BioSpecimenTank", "Ward_SpecimenTank", new Vector3(2.35f, 0f, -2.05f), -35f, Vector3.one);
            }
        }

        /// <summary>
        /// D-9 Subterranean Lavatory & Decontamination Showers (3.25m oppressive low ceiling):
        /// - Secondary half: 3 stalls with 35cm bottom gap (classic horror peek-under-door hiding) + porcelain sink/cracked mirror bank.
        /// - Primary half: open tiled decontamination shower gallery with chrome pipe racks and glossy standing puddles.
        /// </summary>
        private static void BuildSubterraneanLavatory(Transform parent, float ceilingHeight, MegaChamberRole megaRole)
        {
            EnsureMaterials();

            // Low-slung tiled/industrial drop ceiling baffle framing at y = 3.25m for damp claustrophobia
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject soffit = GameObject.CreatePrimitive(PrimitiveType.Cube);
                soffit.name = side < 0 ? "Lavatory_Soffit_L" : "Lavatory_Soffit_R";
                soffit.layer = GrayboxLayers.Ceiling;
                Object.DestroyImmediate(soffit.GetComponent<Collider>());
                soffit.transform.SetParent(parent, false);
                soffit.transform.localPosition = new Vector3(side * 2.55f, 3.28f, 0f);
                soffit.transform.localScale = new Vector3(2.2f, 0.14f, 8.5f);
                soffit.GetComponent<Renderer>().sharedMaterial = darkIronMat;
            }

            if (megaRole != MegaChamberRole.Primary)
            {
                // Left side: 3 toilet stalls with 35cm bottom gap (players can hide inside and watch Oni feet walk past!)
                const float stallBottomY = 0.35f;
                const float stallTopY = 2.15f;
                const float stallH = stallTopY - stallBottomY;
                float[] stallZs = { -2.2f, -0.6f, 1.0f };
                float[] doorOpenAngles = { 32f, 5f, 62f };

                // Shared tiled backing wall behind stalls
                GameObject backTile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                backTile.name = "Lavatory_StallBackTileWall";
                backTile.layer = GrayboxLayers.TallWall;
                backTile.transform.SetParent(parent, false);
                backTile.transform.localPosition = new Vector3(-3.35f, 1.65f, -0.6f);
                backTile.transform.localScale = new Vector3(0.14f, 3.30f, 5.2f);
                backTile.GetComponent<Renderer>().sharedMaterial = tileWallMat;

                for (int i = 0; i < stallZs.Length; i++)
                {
                    float z = stallZs[i];
                    // Side divider panel (raised 35cm off the floor)
                    GameObject divider = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    divider.name = $"Lavatory_StallDivider_{i}";
                    divider.layer = GrayboxLayers.TallWall;
                    divider.transform.SetParent(parent, false);
                    divider.transform.localPosition = new Vector3(-2.45f, stallBottomY + stallH * 0.5f, z - 0.80f);
                    divider.transform.localScale = new Vector3(1.70f, stallH, 0.05f);
                    divider.GetComponent<Renderer>().sharedMaterial = stallMetalMat;

                    // Hinged stall door (also raised 35cm off the floor, ajar at varied horror angles; no collider so player can slip inside)
                    var doorPivot = new GameObject($"Lavatory_StallDoorPivot_{i}");
                    doorPivot.transform.SetParent(parent, false);
                    doorPivot.transform.localPosition = new Vector3(-1.60f, stallBottomY + stallH * 0.5f, z - 0.72f);
                    doorPivot.transform.localRotation = Quaternion.Euler(0f, doorOpenAngles[i], 0f);

                    GameObject door = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(door.GetComponent<Collider>());
                    door.transform.SetParent(doorPivot.transform, false);
                    door.transform.localPosition = new Vector3(0f, 0f, 0.65f);
                    door.transform.localScale = new Vector3(0.045f, stallH, 1.28f);
                    door.GetComponent<Renderer>().sharedMaterial = stallMetalMat;

                    // Simple porcelain toilet block inside each stall
                    GameObject bowl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    bowl.name = $"Lavatory_Toilet_{i}";
                    Object.DestroyImmediate(bowl.GetComponent<Collider>());
                    bowl.transform.SetParent(parent, false);
                    bowl.transform.localPosition = new Vector3(-2.90f, 0.24f, z);
                    bowl.transform.localScale = new Vector3(0.42f, 0.24f, 0.52f);
                    bowl.GetComponent<Renderer>().sharedMaterial = porcelainMat;
                }

                // Right side: Tiled sink counter + 3 porcelain basins + grimy steel mirrors
                GameObject sinkWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sinkWall.name = "Lavatory_SinkTileWall";
                sinkWall.layer = GrayboxLayers.TallWall;
                sinkWall.transform.SetParent(parent, false);
                sinkWall.transform.localPosition = new Vector3(3.15f, 1.65f, -0.4f);
                sinkWall.transform.localScale = new Vector3(0.14f, 3.30f, 4.8f);
                sinkWall.GetComponent<Renderer>().sharedMaterial = tileWallMat;

                // Real 2K PBR InstitutionalSinkUnit double-basin sinks + rusted mirror cabinets (replaces crude cube counter & flat mirrors)
                SpawnCatalogProp(parent, "InstitutionalSinkUnit", "Lavatory_SinkUnit_0", new Vector3(2.58f, 0f, -1.25f), -90f, Vector3.one);
                SpawnCatalogProp(parent, "InstitutionalSinkUnit", "Lavatory_SinkUnit_1", new Vector3(2.58f, 0f, 0.75f), -90f, Vector3.one);
            }
            else
            {
                // Primary half: Open decontamination shower gallery (chrome pipe racks + showerheads + glossy puddles)
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject tilePanel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tilePanel.name = side < 0 ? "Shower_TileWall_L" : "Shower_TileWall_R";
                    tilePanel.layer = GrayboxLayers.TallWall;
                    tilePanel.transform.SetParent(parent, false);
                    tilePanel.transform.localPosition = new Vector3(side * 3.15f, 1.65f, 0.2f);
                    tilePanel.transform.localScale = new Vector3(0.16f, 3.30f, 5.4f);
                    tilePanel.GetComponent<Renderer>().sharedMaterial = tileWallMat;

                    // Horizontal chrome supply pipe
                    GameObject pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    pipe.name = side < 0 ? "Shower_Pipe_L" : "Shower_Pipe_R";
                    Object.DestroyImmediate(pipe.GetComponent<Collider>());
                    pipe.transform.SetParent(parent, false);
                    pipe.transform.localPosition = new Vector3(side * 2.98f, 2.35f, 0.2f);
                    pipe.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    pipe.transform.localScale = new Vector3(0.055f, 2.5f, 0.055f);
                    pipe.GetComponent<Renderer>().sharedMaterial = chromeMat;

                    // 3 shower heads per side
                    for (int h = -1; h <= 1; h++)
                    {
                        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        Object.DestroyImmediate(head.GetComponent<Collider>());
                        head.transform.SetParent(parent, false);
                        head.transform.localPosition = new Vector3(side * 2.75f, 2.22f, 0.2f + h * 1.55f);
                        head.transform.localRotation = Quaternion.Euler(0f, 0f, side * 35f);
                        head.transform.localScale = new Vector3(0.12f, 0.06f, 0.12f);
                        head.GetComponent<Renderer>().sharedMaterial = chromeMat;
                    }
                }

                // Glossy standing shower water reflection patch in center
                GameObject puddle = GameObject.CreatePrimitive(PrimitiveType.Quad);
                puddle.name = "Shower_StandingWater";
                Object.DestroyImmediate(puddle.GetComponent<Collider>());
                puddle.transform.SetParent(parent, false);
                puddle.transform.localPosition = new Vector3(0f, 0.048f, 0.2f);
                puddle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                puddle.transform.localScale = new Vector3(4.2f, 5.2f, 1f);
                Renderer pr = puddle.GetComponent<Renderer>();
                if (pr != null)
                {
                    pr.sharedMaterial = wetPuddleMat;
                    pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        private static void BuildCurtainDivider(Transform parent, string name, Vector3 localPos, float yawDeg, float width, float ceilingHeight)
        {
            const float railY = 2.65f;
            const float bottomY = 0.28f;
            float curtainH = railY - bottomY;

            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = "CurtainRail";
            Object.DestroyImmediate(rail.GetComponent<Collider>());
            rail.transform.SetParent(root.transform, false);
            rail.transform.localPosition = new Vector3(0f, railY, 0f);
            rail.transform.localScale = new Vector3(width + 0.1f, 0.04f, 0.04f);
            Renderer rr = rail.GetComponent<Renderer>();
            if (rr != null) rr.sharedMaterial = curtainRailMat;

            float rodH = Mathf.Max(0.2f, ceilingHeight - railY);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rod.name = side < 0 ? "RailDropRod_L" : "RailDropRod_R";
                Object.DestroyImmediate(rod.GetComponent<Collider>());
                rod.layer = GrayboxLayers.Ceiling;
                rod.transform.SetParent(root.transform, false);
                rod.transform.localPosition = new Vector3(side * (width * 0.45f), railY + rodH * 0.5f, 0f);
                rod.transform.localScale = new Vector3(0.02f, rodH * 0.5f, 0.02f);
                Renderer dr = rod.GetComponent<Renderer>();
                if (dr != null) dr.sharedMaterial = curtainRailMat;
            }

            GameObject sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sheet.name = "CurtainSheet";
            Object.DestroyImmediate(sheet.GetComponent<Collider>());
            sheet.transform.SetParent(root.transform, false);
            sheet.transform.localPosition = new Vector3(0f, bottomY + curtainH * 0.5f, 0f);
            sheet.transform.localScale = new Vector3(width, curtainH, 0.012f);
            Renderer sr = sheet.GetComponent<Renderer>();
            if (sr != null) sr.sharedMaterial = curtainMat;
        }

        private static GameObject SpawnGroundedProp(
            GameObject prefab,
            string instanceName,
            Transform parent,
            Vector3 localPos,
            float yawDeg,
            Vector3 colliderSize,
            float visualRollDeg = 0f)
        {
            var root = new GameObject(instanceName);
            root.layer = GrayboxLayers.TallWall;
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            Transform visualParent = root.transform;
            if (Mathf.Abs(visualRollDeg) > 0.01f)
            {
                var tiltPivot = new GameObject("TiltPivot");
                tiltPivot.layer = GrayboxLayers.TallWall;
                tiltPivot.transform.SetParent(root.transform, false);
                tiltPivot.transform.localPosition = Vector3.zero;
                tiltPivot.transform.localRotation = Quaternion.Euler(0f, 0f, visualRollDeg);
                visualParent = tiltPivot.transform;
            }

            GameObject visual = Object.Instantiate(prefab, visualParent, false);
            visual.name = "Model";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = prefab.transform.localRotation;

            foreach (Transform t in visual.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = GrayboxLayers.TallWall;
            }
            foreach (Collider c in visual.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(c);
            }

            SnapVisualBottomToY(visual, root.transform.position.y);

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.isTrigger = false;
            col.center = new Vector3(0f, colliderSize.y * 0.5f, 0f);
            col.size = colliderSize;
            return root;
        }

        private static void SnapVisualBottomToY(GameObject visual, float targetWorldY)
        {
            if (visual == null)
            {
                return;
            }

            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return;
            }

            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                combined.Encapsulate(renderers[i].bounds);
            }

            float dy = targetWorldY - combined.min.y;
            if (Mathf.Abs(dy) > 0.001f && Mathf.Abs(dy) < 5f)
            {
                visual.transform.position += Vector3.up * dy;
            }
        }

        private static GameObject SpawnVisualProp(
            GameObject prefab,
            string instanceName,
            Transform parent,
            Vector3 localPos,
            float yawDeg)
        {
            var root = new GameObject(instanceName);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            GameObject visual = Object.Instantiate(prefab, root.transform, false);
            visual.name = "Model";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = prefab.transform.localRotation;
            return root;
        }

        private static void EnsureMaterials()
        {
            if (chainMat != null)
            {
                return;
            }

            Shader standard = Shader.Find("Standard");
            chainMat = new Material(standard) { name = "Mat_CenserChain", color = new Color(0.24f, 0.19f, 0.14f, 1f) };
            chainMat.SetFloat("_Metallic", 0.80f);
            chainMat.SetFloat("_Glossiness", 0.42f);

            darkIronMat = new Material(standard) { name = "Mat_SetpieceDarkIron", color = new Color(0.14f, 0.14f, 0.15f, 1f) };
            darkIronMat.SetFloat("_Metallic", 0.78f);
            darkIronMat.SetFloat("_Glossiness", 0.34f);

            curtainRailMat = new Material(standard) { name = "Mat_CurtainRail", color = new Color(0.45f, 0.48f, 0.47f, 1f) };
            curtainRailMat.SetFloat("_Metallic", 0.75f);
            curtainRailMat.SetFloat("_Glossiness", 0.50f);

            curtainMat = new Material(standard) { name = "Mat_QuarantineCurtain", color = Color.white };
            curtainMat.SetTexture("_MainTex", CreatePleatedCurtainTexture());
            curtainMat.SetFloat("_Metallic", 0.0f);
            curtainMat.SetFloat("_Glossiness", 0.08f);

            redRunnerMat = new Material(standard) { name = "Mat_ChapelRedRunner", color = Color.white };
            redRunnerMat.SetTexture("_MainTex", CreateRedRunnerTexture());
            redRunnerMat.SetFloat("_Metallic", 0.0f);
            redRunnerMat.SetFloat("_Glossiness", 0.10f);

            tapestryMat = new Material(standard) { name = "Mat_ChapelTapestry", color = new Color(0.28f, 0.06f, 0.06f, 1f) };
            tapestryMat.SetFloat("_Metallic", 0.0f);
            tapestryMat.SetFloat("_Glossiness", 0.10f);

            tileWallMat = new Material(standard) { name = "Mat_LavatoryMoldyTile", color = Color.white };
            tileWallMat.SetTexture("_MainTex", CreateMoldyTileTexture());
            tileWallMat.SetTexture("_BumpMap", CreateMoldyTileNormalTexture());
            tileWallMat.SetFloat("_BumpScale", 1.35f);
            tileWallMat.EnableKeyword("_NORMALMAP");
            tileWallMat.SetTexture("_MetallicGlossMap", CreateMoldyTileMetallicGlossTexture());
            tileWallMat.SetFloat("_SmoothnessTextureChannel", 0f);
            tileWallMat.SetFloat("_GlossMapScale", 1.0f);
            tileWallMat.EnableKeyword("_METALLICGLOSSMAP");
            tileWallMat.mainTextureScale = new Vector2(3f, 2f);
            tileWallMat.SetTextureScale("_BumpMap", new Vector2(3f, 2f));
            tileWallMat.SetTextureScale("_MetallicGlossMap", new Vector2(3f, 2f));

            stallMetalMat = new Material(TerrainArtCatalog.GetPbrMaterial("CorrugatedShutter", new Color(0.24f, 0.30f, 0.28f), 0.55f, 0.28f, false, 0.85f))
            {
                name = "Mat_LavatoryStallMetal",
                color = new Color(0.38f, 0.46f, 0.43f, 1f)
            };

            porcelainMat = new Material(TerrainArtCatalog.GetPbrMaterial("ConcretePartition", new Color(0.58f, 0.59f, 0.54f), 0.04f, 0.48f, false, 0.45f))
            {
                name = "Mat_LavatoryPorcelain",
                color = new Color(0.68f, 0.70f, 0.65f, 1f)
            };

            chromeMat = new Material(standard) { name = "Mat_LavatoryChrome", color = new Color(0.65f, 0.68f, 0.68f, 1f) };
            chromeMat.SetFloat("_Metallic", 0.88f);
            chromeMat.SetFloat("_Glossiness", 0.72f);

            mirrorMat = new Material(standard) { name = "Mat_LavatoryMirror", color = new Color(0.42f, 0.48f, 0.46f, 1f) };
            mirrorMat.SetFloat("_Metallic", 0.92f);
            mirrorMat.SetFloat("_Glossiness", 0.82f);

            wetPuddleMat = new Material(standard) { name = "Mat_ShowerWetPuddle", color = new Color(0.10f, 0.16f, 0.17f, 0.68f) };
            wetPuddleMat.SetFloat("_Metallic", 0.20f);
            wetPuddleMat.SetFloat("_Glossiness", 0.92f);
            wetPuddleMat.SetFloat("_Mode", 3f);
            wetPuddleMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            wetPuddleMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            wetPuddleMat.SetInt("_ZWrite", 0);
            wetPuddleMat.EnableKeyword("_ALPHABLEND_ON");
            wetPuddleMat.renderQueue = 3000;
        }

        private static Texture2D CreateRedRunnerTexture()
        {
            const int w = 128;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, true);
            var px = new Color32[w * h];
            uint hash = 0x1A2B3C4Du;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    bool goldTrim = (nx > 0.07f && nx < 0.12f) || (nx > 0.88f && nx < 0.93f);
                    bool darkEdge = nx <= 0.07f || nx >= 0.93f;
                    hash ^= hash << 13; hash ^= hash >> 17; hash ^= hash << 5;
                    float grime = 0.72f + ((hash & 63) / 63f) * 0.30f;
                    float wear = 0.82f + 0.18f * Mathf.Sin(y * 0.09f) * Mathf.Cos(x * 0.15f);
                    float s = grime * wear;
                    if (goldTrim)
                        px[y * w + x] = new Color32((byte)(130 * s), (byte)(95 * s), (byte)(36 * s), 255);
                    else if (darkEdge)
                        px[y * w + x] = new Color32((byte)(38 * s), (byte)(12 * s), (byte)(12 * s), 255);
                    else
                        px[y * w + x] = new Color32((byte)(96 * s), (byte)(18 * s), (byte)(16 * s), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D CreateMoldyTileNormalTexture()
        {
            const int sz = 256;
            const int tilePx = 32;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true, true);
            var px = new Color32[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                int ly = y % tilePx;
                for (int x = 0; x < sz; x++)
                {
                    int lx = x % tilePx;
                    float nx = 0f;
                    float ny = 0f;
                    // Beveled ceramic tile edges recessing sharply into grout lines
                    if (lx == 2) nx = 0.65f;
                    else if (lx == tilePx - 1) nx = -0.65f;
                    if (ly == 2) ny = 0.65f;
                    else if (ly == tilePx - 1) ny = -0.65f;
                    float nz = Mathf.Sqrt(Mathf.Max(0.01f, 1f - nx * nx - ny * ny));
                    byte r = (byte)Mathf.RoundToInt((nx * 0.5f + 0.5f) * 255f);
                    byte g = (byte)Mathf.RoundToInt((ny * 0.5f + 0.5f) * 255f);
                    byte b = (byte)Mathf.RoundToInt((nz * 0.5f + 0.5f) * 255f);
                    px[y * sz + x] = new Color32(r, g, b, 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D CreateMoldyTileMetallicGlossTexture()
        {
            const int sz = 256;
            const int tilePx = 32;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, true, true);
            var px = new Color32[sz * sz];
            uint hash = 0x3391B7C5u;
            for (int y = 0; y < sz; y++)
            {
                float ny = (float)y / (sz - 1);
                for (int x = 0; x < sz; x++)
                {
                    bool grout = (x % tilePx < 2) || (y % tilePx < 2);
                    hash ^= hash << 13; hash ^= hash >> 17; hash ^= hash << 5;
                    float grime = ((hash & 63) / 63f);
                    // Wet glossy glaze on tile faces (0.68-0.84) vs matte rough moldy grout (0.10)
                    float smooth = grout ? 0.10f : Mathf.Lerp(0.45f, 0.80f, ny * 0.6f + grime * 0.4f);
                    byte s = (byte)Mathf.Clamp(Mathf.RoundToInt(smooth * 255f), 0, 255);
                    px[y * sz + x] = new Color32(12, 12, 12, s);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return px.Length > 0 ? tex : tex;
        }

        private static Texture2D CreateMoldyTileTexture()
        {
            const int sz = 256;
            var tex = new Texture2D(sz, sz, TextureFormat.RGB24, true);
            var px = new Color32[sz * sz];
            uint hash = 0x7712A453u;
            const int tilePx = 32;
            for (int y = 0; y < sz; y++)
            {
                float ny = (float)y / (sz - 1);
                // Damp mold heavier near bottom
                float damp = Mathf.Lerp(0.62f, 1.0f, Mathf.SmoothStep(0f, 0.55f, ny));
                for (int x = 0; x < sz; x++)
                {
                    bool grout = (x % tilePx < 2) || (y % tilePx < 2);
                    hash ^= hash << 13; hash ^= hash >> 17; hash ^= hash << 5;
                    float n = 0.88f + ((hash & 31) / 31f) * 0.16f;
                    float shade = damp * n;
                    if (grout)
                        px[y * sz + x] = new Color32((byte)(32 * shade), (byte)(40 * shade), (byte)(36 * shade), 255);
                    else
                        px[y * sz + x] = new Color32((byte)(108 * shade), (byte)(128 * shade), (byte)(118 * shade), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D CreatePleatedCurtainTexture()
        {
            const int w = 256;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, true);
            var pixels = new Color32[w * h];
            uint hash = 0x517CC1B7u;
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                float grime = Mathf.Lerp(0.58f, 1.0f, Mathf.SmoothStep(0f, 0.45f, ny));
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float pleat = 0.78f + 0.22f * Mathf.Sin(nx * Mathf.PI * 16f);
                    hash ^= hash << 13; hash ^= hash >> 17; hash ^= hash << 5;
                    float weave = 0.95f + ((hash & 31) / 31f) * 0.10f;
                    float shade = pleat * grime * weave;
                    byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(118f * shade), 0, 255);
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(124f * shade), 0, 255);
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(104f * shade), 0, 255);
                    pixels[y * w + x] = new Color32(r, g, b, 255);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static Material phosphorScreenMat;
        private static Material amberBeaconMat;
        private static Material hazardYellowMat;
        private static Material valveRedMat;
        private static Material copperBusMat;

        private static void EnsureThemedMaterials()
        {
            EnsureMaterials();
            if (phosphorScreenMat == null)
            {
                phosphorScreenMat = new Material(Shader.Find("Standard"));
                phosphorScreenMat.color = new Color(0.06f, 0.20f, 0.14f);
                phosphorScreenMat.SetFloat("_Glossiness", 0.78f);
                phosphorScreenMat.EnableKeyword("_EMISSION");
                phosphorScreenMat.SetColor("_EmissionColor", new Color(0.18f, 1.35f, 0.85f));
            }
            if (amberBeaconMat == null)
            {
                amberBeaconMat = new Material(Shader.Find("Standard"));
                amberBeaconMat.color = new Color(0.32f, 0.16f, 0.04f);
                amberBeaconMat.EnableKeyword("_EMISSION");
                amberBeaconMat.SetColor("_EmissionColor", new Color(1.9f, 0.95f, 0.22f));
            }
            if (hazardYellowMat == null)
            {
                hazardYellowMat = new Material(Shader.Find("Standard"));
                hazardYellowMat.color = new Color(0.68f, 0.50f, 0.08f);
                hazardYellowMat.SetFloat("_Metallic", 0.35f);
                hazardYellowMat.SetFloat("_Glossiness", 0.38f);
            }
            if (valveRedMat == null)
            {
                valveRedMat = new Material(Shader.Find("Standard"));
                valveRedMat.color = new Color(0.56f, 0.09f, 0.07f);
                valveRedMat.SetFloat("_Metallic", 0.45f);
                valveRedMat.SetFloat("_Glossiness", 0.46f);
            }
            if (copperBusMat == null)
            {
                copperBusMat = new Material(Shader.Find("Standard"));
                copperBusMat.color = new Color(0.42f, 0.22f, 0.12f);
                copperBusMat.SetFloat("_Metallic", 0.85f);
                copperBusMat.SetFloat("_Glossiness", 0.58f);
            }
        }

        private static GameObject AddPart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static Transform CreateCornerStation(Transform parent, string name, int cornerIdx, float radius)
        {
            float rad = Mathf.Deg2Rad * (30f + cornerIdx * 60f);
            Vector3 outward = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
            var station = new GameObject(name).transform;
            station.SetParent(parent, false);
            station.localPosition = outward * radius;
            station.localRotation = Quaternion.LookRotation(-outward, Vector3.up);
            return station;
        }

        /// <summary>D-3 Observatory (S-xx): Real 1965 Cold War Archive & Tape Vault (ReelToReelMainframe + SteelArchiveRack).</summary>
        private static void BuildObservatorySetpiece(Transform parent, float ceilingHeight)
        {
            EnsureThemedMaterials();
            Transform tapeStation = CreateCornerStation(parent, "ObsTapeMainframeBay", 0, 4.35f);
            SpawnCatalogProp(tapeStation, "ReelToReelMainframe", "ObsTapeMainframe_0", new Vector3(-0.62f, 0f, 0f), 4f, Vector3.one);
            SpawnCatalogProp(tapeStation, "ReelToReelMainframe", "ObsTapeMainframe_1", new Vector3(0.62f, 0f, 0f), -6f, Vector3.one);

            Transform archiveBay = CreateCornerStation(parent, "ObsArchiveRackBay", 3, 4.35f);
            SpawnCatalogProp(archiveBay, "SteelArchiveRack", "ObsArchiveRack_0", new Vector3(-0.68f, 0f, 0f), 0f, Vector3.one);
            SpawnCatalogProp(archiveBay, "SteelArchiveRack", "ObsArchiveRack_1", new Vector3(0.68f, 0f, 0.08f), -10f, Vector3.one);
        }

        /// <summary>D-5 BlackoutSubstation (E-xx): Twin High-Voltage Transformer Banks with ceramic insulators & ceiling busbars.</summary>
        private static void BuildBlackoutSubstationSetpiece(Transform parent, float ceilingHeight)
        {
            EnsureThemedMaterials();
            int[] corners = { 1, 4 };
            for (int c = 0; c < corners.Length; c++)
            {
                // r = 4.25m keeps outer face (4.25 + 0.575 = 4.825m) clear of DeHexCornerEnclosures (5.34m)
                // and inner face (3.675m) cleanly outside SubstationTransformerCage (1.91m).
                Transform st = CreateCornerStation(parent, $"HVTransformer_{c}", corners[c], 4.25f);
                st.gameObject.layer = GrayboxLayers.TallWall;

                // Solid upright BoxCollider on neutral parent so players/Oni cannot walk through transformer banks.
                BoxCollider col = st.gameObject.AddComponent<BoxCollider>();
                col.isTrigger = false;
                col.center = new Vector3(0f, 1.175f, 0f);
                col.size = new Vector3(2.20f, 2.35f, 1.15f);

                // Concrete plinth + ribbed steel transformer tank
                AddPart(st, "Plinth", PrimitiveType.Cube, new Vector3(0f, 0.10f, 0f), new Vector3(2.2f, 0.20f, 1.15f), Quaternion.identity, darkIronMat);
                AddPart(st, "TankBody", PrimitiveType.Cube, new Vector3(0f, 1.05f, 0f), new Vector3(1.85f, 1.70f, 0.92f), Quaternion.identity, stallMetalMat);
                // Cooling radiator fins along front
                for (int f = -3; f <= 3; f++)
                {
                    AddPart(st, $"Fin_{f}", PrimitiveType.Cube, new Vector3(f * 0.22f, 1.05f, 0.48f), new Vector3(0.04f, 1.35f, 0.10f), Quaternion.identity, darkIronMat);
                }
                // 3 Ceramic high-voltage insulator bushings + copper busbars rising straight into ceiling
                float busH = Mathf.Max(1.0f, ceilingHeight - 2.35f);
                for (int b = -1; b <= 1; b++)
                {
                    AddPart(st, $"Insulator_{b}", PrimitiveType.Cylinder, new Vector3(b * 0.55f, 2.15f, 0f), new Vector3(0.20f, 0.25f, 0.20f), Quaternion.identity, porcelainMat);
                    AddPart(st, $"Busbar_{b}", PrimitiveType.Cylinder, new Vector3(b * 0.55f, 2.35f + busH * 0.5f, 0f), new Vector3(0.06f, busH * 0.5f, 0.06f), Quaternion.identity, copperBusMat);
                }
                // Hazard stripe + glowing amber HV status beacon
                AddPart(st, "HazardBar", PrimitiveType.Cube, new Vector3(0f, 0.22f, 0.58f), new Vector3(2.2f, 0.08f, 0.06f), Quaternion.identity, hazardYellowMat);
                AddPart(st, "HvBeacon", PrimitiveType.Sphere, new Vector3(0.75f, 1.98f, 0.36f), new Vector3(0.14f, 0.14f, 0.14f), Quaternion.identity, amberBeaconMat);
            }
        }

        /// <summary>D-4 FloodedPump (P-xx): Real 2K PBR PipeValveManifold boiler/pipe racks + collapsed ConcreteDebrisPile.</summary>
        private static void BuildFloodedPumpSetpiece(Transform parent, float ceilingHeight)
        {
            EnsureThemedMaterials();
            int[] corners = { 0, 2 };
            for (int c = 0; c < corners.Length; c++)
            {
                Transform st = CreateCornerStation(parent, $"PumpManifold_{c}", corners[c], 4.45f);
                SpawnCatalogProp(st, "PipeValveManifold", $"BoilerPipeManifold_{c}", Vector3.zero, 0f, Vector3.one);
            }

            Transform rubbleBay = CreateCornerStation(parent, "FloodedDebrisCorner", 4, 4.35f);
            SpawnCatalogProp(rubbleBay, "ConcreteDebrisPile", "BoilerConcreteDebris", Vector3.zero, 25f, Vector3.one * 0.95f);
        }

        /// <summary>D-1 DrillingTunnel (D-xx): Real 2K PBR PipeValveManifold + ConcreteDebrisPile collapsed masonry.</summary>
        private static void BuildDrillingTunnelSetpiece(Transform parent, float ceilingHeight)
        {
            EnsureThemedMaterials();
            Transform pipeBay = CreateCornerStation(parent, "TunnelPipeStation", 1, 4.45f);
            SpawnCatalogProp(pipeBay, "PipeValveManifold", "TunnelPipeManifold", Vector3.zero, 0f, Vector3.one);

            Transform debrisBay = CreateCornerStation(parent, "TunnelCollapseBay", 5, 4.30f);
            SpawnCatalogProp(debrisBay, "ConcreteDebrisPile", "TunnelConcreteDebris", Vector3.zero, -18f, Vector3.one * 1.05f);
        }

        /// <summary>D-2 CagedInspection (C-xx): Real 2K PBR SeismographConsole + CRTMonitor security check-in booth.</summary>
        private static void BuildCagedInspectionSetpiece(Transform parent, float ceilingHeight)
        {
            EnsureThemedMaterials();
            Transform booth = CreateCornerStation(parent, "InspectionBooth", 0, 4.35f);
            SpawnCatalogProp(booth, "SeismographConsole", "InspectionConsole", Vector3.zero, 0f, Vector3.one);
            SpawnCatalogProp(booth, "SteelCabinet", "InspectionCabinet", new Vector3(1.05f, 0f, -0.10f), -8f, Vector3.one);
        }

        /// <summary>
        /// D-0 Utility (A-xx): Alternates between 1965 Abandoned Staff Dormitory (IronBunkBed + InstitutionalSinkUnit)
        /// and 1965 Underground Mess Hall (MessHallTableBench dining units) — bringing Upper Floors C+D to life
        /// with 100% 2K PBR Blender-forged models and zero crude graybox cubes.
        /// </summary>
        private static void BuildUtilitySetpiece(Transform parent, float ceilingHeight)
        {
            EnsureThemedMaterials();
            Vector3 wp = parent != null ? parent.position : Vector3.zero;
            bool isMessHall = (Mathf.Abs(Mathf.RoundToInt(wp.x + wp.z)) % 2) == 0;

            if (isMessHall)
            {
                Transform diningA = CreateCornerStation(parent, "MessHallBay_A", 2, 4.10f);
                SpawnCatalogProp(diningA, "MessHallTableBench", "MessHallTable_0", Vector3.zero, 5f, Vector3.one);

                Transform diningB = CreateCornerStation(parent, "MessHallBay_B", 5, 4.10f);
                SpawnCatalogProp(diningB, "MessHallTableBench", "MessHallTable_1", Vector3.zero, -6f, Vector3.one);
            }
            else
            {
                Transform bunkA = CreateCornerStation(parent, "DormBunkBay_A", 2, 4.10f);
                SpawnCatalogProp(bunkA, "IronBunkBed", "DormBunkBed_0", Vector3.zero, 4f, Vector3.one);

                Transform washBay = CreateCornerStation(parent, "DormWashBay_B", 5, 4.35f);
                SpawnCatalogProp(washBay, "InstitutionalSinkUnit", "DormSinkUnit", Vector3.zero, 0f, Vector3.one);
            }
        }

        /// <summary>
        /// Exact metric BoxCollider dimensions for every Resources/Terrain/Models prop so players cannot walk
        /// through furniture and CAN jump onto climbable surfaces (e.g. 0.83m MessHallTableBench, 0.68m rubble).
        /// </summary>
        private static Vector3 ColliderSizeForModel(string modelName)
        {
            switch (modelName)
            {
                case "MessHallTableBench": return new Vector3(1.62f, 0.83f, 2.06f);
                case "IronBunkBed": return new Vector3(2.34f, 1.92f, 1.18f);
                case "InstitutionalSinkUnit": return new Vector3(1.28f, 1.84f, 0.58f);
                case "PipeValveManifold": return new Vector3(1.58f, 1.82f, 0.88f);
                case "ConcreteDebrisPile": return new Vector3(1.72f, 0.68f, 1.72f);
                case "SeismographConsole": return new Vector3(1.32f, 1.04f, 0.70f);
                case "SteelCabinet": return new Vector3(0.86f, 1.80f, 0.54f);
                case "ReelToReelMainframe": return new Vector3(1.02f, 2.10f, 0.72f);
                case "SteelArchiveRack": return new Vector3(1.20f, 2.14f, 0.65f);
                case "AutopsyExamTable": return new Vector3(2.14f, 0.92f, 1.38f);
                case "BioSpecimenTank": return new Vector3(1.20f, 2.12f, 1.08f);
                case "WheelBulkheadDoor": return new Vector3(1.48f, 2.44f, 0.42f);
                default: return new Vector3(1.0f, 1.0f, 1.0f);
            }
        }

        private static void SpawnCatalogProp(Transform parent, string modelName, string instanceName, Vector3 localPos, float yawDeg, Vector3 scale)
        {
            GameObject prefab = TerrainArtCatalog.LoadModel(modelName);
            if (prefab == null)
            {
                return;
            }

            Physics.SyncTransforms();

            Vector3 colSize = Vector3.Scale(ColliderSizeForModel(modelName), scale);
            Vector3 worldPos = parent.TransformPoint(localPos);
            Quaternion worldRot = parent.rotation * Quaternion.Euler(0f, yawDeg, 0f);
            Room ownerRoom = parent.GetComponentInParent<Room>();
            Vector3 roomCenter = ownerRoom != null ? ownerRoom.Center : parent.position;

            // Unified spatial non-overlap guard: never spawn furniture clipping through an existing pillar,
            // baffle wall, or corner bulkhead. Check slightly above floor (y + 0.20m) against TallWall/SeeThroughBarrier.
            int obstacleMask = (1 << GrayboxLayers.TallWall) | (1 << GrayboxLayers.SeeThroughBarrier);
            Vector3 checkHalf = new Vector3(
                Mathf.Max(0.15f, colSize.x * 0.5f - 0.06f),
                Mathf.Max(0.15f, (colSize.y - 0.24f) * 0.5f),
                Mathf.Max(0.15f, colSize.z * 0.5f - 0.06f));
            Vector3 checkCenter = worldPos + Vector3.up * (0.20f + checkHalf.y);
            if (Physics.CheckBox(checkCenter, checkHalf, worldRot, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                // Nudge inward toward the owning Room center (not the corner station origin, which equals worldPos).
                Vector3 inward = roomCenter - worldPos;
                inward.y = 0f;
                bool placed = false;
                if (inward.sqrMagnitude > 0.04f)
                {
                    Vector3 dir = inward.normalized;
                    float[] steps = { 0.40f, 0.70f, 1.00f };
                    for (int s = 0; s < steps.Length; s++)
                    {
                        Vector3 nudgedWorld = worldPos + dir * steps[s];
                        Vector3 nudgedCenter = nudgedWorld + Vector3.up * (0.20f + checkHalf.y);
                        if (!Physics.CheckBox(nudgedCenter, checkHalf, worldRot, obstacleMask, QueryTriggerInteraction.Ignore))
                        {
                            localPos = parent.InverseTransformPoint(nudgedWorld);
                            placed = true;
                            break;
                        }
                    }
                }

                if (!placed)
                {
                    return; // Skip prop cleanly rather than clipping through a pillar/wall
                }
            }

            var holder = new GameObject(instanceName);
            holder.layer = GrayboxLayers.TallWall;
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;
            holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Solid upright BoxCollider: prevents walking through furniture & enables jumping/standing on tables
            BoxCollider box = holder.AddComponent<BoxCollider>();
            box.isTrigger = false;
            box.size = colSize;
            box.center = new Vector3(0f, colSize.y * 0.5f, 0f);

            GameObject inst = Object.Instantiate(prefab, holder.transform, false);
            inst.name = modelName;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = prefab.transform.localRotation;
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

            // Ground the FBX visual's exact Renderer bounds bottom flush onto the floor (holder.position.y).
            SnapVisualBottomToY(inst, holder.transform.position.y);
        }
    }

    /// <summary>
    /// Post-bootstrap safety resolver attached to every <c>HeroSetpiece</c>.
    /// Because <see cref="RoomInteriorShell"/> builds pillars, Z-baffles, catwalks, and De-Hex corner bulkheads
    /// after <see cref="RoomHeroSetpieces.SpawnForRoom"/>, this component runs in <see cref="Start"/> (or via
    /// <see cref="ResolveNow"/>) to guarantee zero pillar/bulkhead-through-prop intersections while respecting
    /// <see cref="DoorwayClearance"/>.
    /// </summary>
    public sealed class HeroSetpieceClearanceResolver : MonoBehaviour
    {
        private Room ownerRoom;
        private bool resolved;

        public void Configure(Room room)
        {
            ownerRoom = room;
            resolved = false;
        }

        private void Start()
        {
            ResolveNow();
        }

        public void ResolveNow()
        {
            if (resolved)
            {
                return;
            }

            resolved = true;
            if (ownerRoom == null)
            {
                ownerRoom = GetComponentInParent<Room>();
            }

            Physics.SyncTransforms();

            int obstacleMask = (1 << GrayboxLayers.TallWall) | (1 << GrayboxLayers.SeeThroughBarrier);
            BoxCollider[] propCols = GetComponentsInChildren<BoxCollider>(false);
            for (int i = 0; i < propCols.Length; i++)
            {
                BoxCollider col = propCols[i];
                if (col == null || !col.enabled || col.isTrigger)
                {
                    continue;
                }

                // Lavatory partition walls are architectural dividers, not furniture props.
                string n = col.gameObject.name;
                if (n.StartsWith("Lavatory_Stall") || n.StartsWith("Lavatory_SinkTileWall") || n.StartsWith("Shower_TileWall"))
                {
                    continue;
                }

                if (!OverlapsStructuralObstacle(col, Vector3.zero, obstacleMask))
                {
                    continue;
                }

                Vector3 worldPos = col.transform.position;
                Vector3 roomCenter = ownerRoom != null ? ownerRoom.Center : transform.position;
                Vector3 inward = roomCenter - worldPos;
                inward.y = 0f;
                Vector3 inDir = inward.sqrMagnitude > 0.01f ? inward.normalized : Vector3.zero;
                Vector3 tangent = new Vector3(-inDir.z, 0f, inDir.x);

                Vector3[] candidateOffsets =
                {
                    inDir * 0.25f,
                    inDir * 0.50f,
                    inDir * 0.75f,
                    inDir * 1.00f,
                    inDir * 0.45f + tangent * 0.35f,
                    inDir * 0.45f - tangent * 0.35f,
                    inDir * 0.80f + tangent * 0.40f,
                    inDir * 0.80f - tangent * 0.40f,
                    -inDir * 0.25f,
                    tangent * 0.45f,
                    -tangent * 0.45f
                };

                bool placed = false;
                float roomRadius = (ownerRoom != null && ownerRoom.Size > 0.5f) ? ownerRoom.Size : HexGeometry.Radius;
                for (int c = 0; c < candidateOffsets.Length; c++)
                {
                    Vector3 offset = candidateOffsets[c];
                    if (offset.sqrMagnitude < 1e-4f)
                    {
                        continue;
                    }

                    if (!IsClearOfRoomDoorways(col, offset, roomCenter, roomRadius))
                    {
                        continue;
                    }

                    if (!OverlapsStructuralObstacle(col, offset, obstacleMask))
                    {
                        col.transform.position += offset;
                        Physics.SyncTransforms();
                        placed = true;
                        break;
                    }
                }

                if (!placed)
                {
                    col.gameObject.SetActive(false);
                    Physics.SyncTransforms();
                }
            }
        }

        private bool OverlapsStructuralObstacle(BoxCollider col, Vector3 worldOffset, int obstacleMask)
        {
            Transform tr = col.transform;
            Vector3 worldCenter = tr.TransformPoint(col.center) + worldOffset;
            Vector3 lossy = tr.lossyScale;
            Vector3 halfExtents = new Vector3(
                Mathf.Max(0.05f, Mathf.Abs(col.size.x * lossy.x) * 0.5f - 0.03f),
                Mathf.Max(0.05f, Mathf.Abs(col.size.y * lossy.y) * 0.5f - 0.05f),
                Mathf.Max(0.05f, Mathf.Abs(col.size.z * lossy.z) * 0.5f - 0.03f));

            Collider[] hits = Physics.OverlapBox(worldCenter, halfExtents, tr.rotation, obstacleMask, QueryTriggerInteraction.Ignore);
            for (int h = 0; h < hits.Length; h++)
            {
                Collider hit = hits[h];
                if (hit == null || hit == col || hit.transform.IsChildOf(col.transform))
                {
                    continue;
                }

                if (IsStructuralObstacle(hit.transform))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsStructuralObstacle(Transform t)
        {
            while (t != null)
            {
                string name = t.name;
                if (name == "InteriorShell"
                    || name.StartsWith("Interior_")
                    || name.StartsWith("CoolingTower")
                    || name.StartsWith("DeHexCornerEnclosures")
                    || name.StartsWith("Wall")
                    || name.StartsWith("NavePier")
                    || name.StartsWith("ZBaffle")
                    || name.StartsWith("Catwalk")
                    || name.StartsWith("ObsCore")
                    || name.StartsWith("WardCore")
                    || name.StartsWith("CagePost")
                    || name.StartsWith("SubstationHVCore"))
                {
                    return true;
                }

                t = t.parent;
            }

            return false;
        }

        private static bool IsClearOfRoomDoorways(BoxCollider col, Vector3 worldOffset, Vector3 roomCenter, float roomRadius)
        {
            Vector3 worldCenter = col.transform.TransformPoint(col.center) + worldOffset;
            Vector3 lossy = col.transform.lossyScale;
            float hx = Mathf.Abs(col.size.x * lossy.x) * 0.5f;
            float hz = Mathf.Abs(col.size.z * lossy.z) * 0.5f;
            float maxHalf = Mathf.Max(hx, hz);
            float bottom = Mathf.Max(0f, worldCenter.y - Mathf.Abs(col.size.y * lossy.y) * 0.5f);
            float top = worldCenter.y + Mathf.Abs(col.size.y * lossy.y) * 0.5f;
            var box = new PropBox(worldCenter.x - roomCenter.x, worldCenter.z - roomCenter.z, maxHalf, maxHalf, bottom, top);
            return InteriorPlacementValidator.ValidatePropAgainstDoorways(box, roomRadius, 0.05f).IsValid;
        }
    }

    /// <summary>Subtle pendulum sway for hanging chapel censers.</summary>
    public sealed class HangingCenserSway : MonoBehaviour
    {
        public float AmplitudeDegrees = 4.2f;
        public float PeriodSeconds = 4.4f;
        private float phase;

        private void Awake()
        {
            phase = (transform.position.x * 0.7f + transform.position.z * 1.1f);
        }

        private void Update()
        {
            float t = Time.time * (Mathf.PI * 2f / Mathf.Max(0.5f, PeriodSeconds)) + phase;
            float pitch = Mathf.Sin(t) * AmplitudeDegrees;
            float roll = Mathf.Cos(t * 0.73f) * (AmplitudeDegrees * 0.45f);
            transform.localRotation = Quaternion.Euler(pitch, 0f, roll);
        }
    }

    /// <summary>Slow, ominous rotation for the 11m central ventilation shaft exhaust fan.</summary>
    public sealed class RotatingVentFan : MonoBehaviour
    {
        public float DegreesPerSecond = 16f;

        private void Update()
        {
            transform.Rotate(0f, DegreesPerSecond * Time.deltaTime, 0f, Space.Self);
        }
    }

    /// <summary>
    /// Records the active 12-floor <see cref="ChapelMutationStage"/> and floor metadata on a
    /// <c>SubterraneanChapel</c> <c>HeroSetpiece</c> so atmospheric systems and PlayMode tests can query it.
    /// </summary>
    public sealed class ChapelStageMarker : MonoBehaviour
    {
        public ChapelMutationStage Stage { get; private set; }
        public int Floor { get; private set; }
        public bool HasColdMist { get; private set; }
        public bool HasCollapsedRubble { get; private set; }

        public void Configure(FloorDescentProfile profile)
        {
            Stage = profile.ChapelStage;
            Floor = profile.Floor;
            HasColdMist = profile.ChapelHasColdMist;
            HasCollapsedRubble = profile.ChapelHasCollapsedRubble;
        }
    }
}
