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
            float megaAxisYaw = 0f)
        {
            if (room == null)
            {
                return null;
            }

            bool supported = assignment.Archetype == RoomArchetypeId.SubterraneanChapel
                          || assignment.Archetype == RoomArchetypeId.QuarantineWard
                          || assignment.Archetype == RoomArchetypeId.SubterraneanLavatory;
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

            if (assignment.Archetype == RoomArchetypeId.SubterraneanChapel && catalog != null)
            {
                BuildSubterraneanChapel(root.transform, catalog, ceilingHeight, megaRole);
            }
            else if (assignment.Archetype == RoomArchetypeId.QuarantineWard && catalog != null)
            {
                BuildQuarantineWard(root.transform, catalog, ceilingHeight, megaRole);
            }
            else if (assignment.Archetype == RoomArchetypeId.SubterraneanLavatory)
            {
                BuildSubterraneanLavatory(root.transform, ceilingHeight, megaRole);
            }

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

        private static void BuildSubterraneanChapel(Transform parent, HeroPropCatalog catalog, float ceilingHeight, MegaChamberRole megaRole)
        {
            EnsureMaterials();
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
                    SpawnVisualProp(catalog.GothicChalice, "Chapel_GothicChalice", parent,
                        new Vector3(0.05f, 1.03f, altarZ - 0.03f), 25f);
                }

                // Tall tattered crimson tapestry + slightly crooked giant iron cross framing the sanctuary backdrop
                float backZ = altarZ + 2.35f;
                GameObject tapestry = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tapestry.name = "Chapel_AltarTapestry";
                Object.DestroyImmediate(tapestry.GetComponent<Collider>());
                tapestry.transform.SetParent(parent, false);
                tapestry.transform.localPosition = new Vector3(0f, 3.05f, backZ);
                tapestry.transform.localScale = new Vector3(2.85f, 4.35f, 0.04f);
                Renderer tr = tapestry.GetComponent<Renderer>();
                if (tr != null) tr.sharedMaterial = tapestryMat;

                var crossRoot = new GameObject("Chapel_GiantIronCross");
                crossRoot.transform.SetParent(parent, false);
                crossRoot.transform.localPosition = new Vector3(0f, 3.35f, backZ - 0.10f);
                crossRoot.transform.localRotation = Quaternion.Euler(0f, 0f, -3.5f);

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
            }

            // 1b. Subtle warm architectural uplights revealing the 8.5m cathedral vault ribs and hanging censer chains
            if (ceilingHeight > 6.5f)
            {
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
                    upLight.intensity = 1.65f;
                    upLight.color = new Color(0.95f, 0.56f, 0.26f);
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

                pivot.AddComponent<HangingCenserSway>();
            }

            // 3. Pew rows flanking the grand central red runner (+Z faces altar)
            if (catalog.BrokenChurchPew != null)
            {
                if (megaRole == MegaChamberRole.Secondary)
                {
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_L1", parent,
                        new Vector3(-2.30f, 0f, 1.45f), 0f, new Vector3(1.66f, 0.92f, 0.58f));
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_R1", parent,
                        new Vector3(2.30f, 0f, 1.45f), 3f, new Vector3(1.66f, 0.92f, 0.58f));
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_L2", parent,
                        new Vector3(-2.30f, 0f, -0.55f), -5f, new Vector3(1.66f, 0.92f, 0.58f));
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_R2", parent,
                        new Vector3(2.30f, 0f, -0.55f), 8f, new Vector3(1.66f, 0.92f, 0.58f));
                }
                else if (megaRole == MegaChamberRole.Primary)
                {
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_L1", parent,
                        new Vector3(-2.30f, 0f, -1.10f), 0f, new Vector3(1.66f, 0.92f, 0.58f));
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_R1", parent,
                        new Vector3(2.30f, 0f, -1.10f), -4f, new Vector3(1.66f, 0.92f, 0.58f));
                }
                else
                {
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_L1", parent,
                        new Vector3(-2.10f, 0f, -0.35f), 0f, new Vector3(1.66f, 0.92f, 0.58f));
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_R1", parent,
                        new Vector3(2.10f, 0f, -0.35f), 4f, new Vector3(1.66f, 0.92f, 0.58f));
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_L2", parent,
                        new Vector3(-2.15f, 0f, -1.95f), -6f, new Vector3(1.66f, 0.92f, 0.58f));
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_R2", parent,
                        new Vector3(2.10f, 0f, -1.95f), 9f, new Vector3(1.66f, 0.92f, 0.58f));
                }
            }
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
                soffit.GetComponent<Renderer>().sharedMaterial = tileWallMat;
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
                sinkWall.transform.SetParent(parent, false);
                sinkWall.transform.localPosition = new Vector3(3.15f, 1.65f, -0.4f);
                sinkWall.transform.localScale = new Vector3(0.14f, 3.30f, 4.8f);
                sinkWall.GetComponent<Renderer>().sharedMaterial = tileWallMat;

                GameObject counter = GameObject.CreatePrimitive(PrimitiveType.Cube);
                counter.name = "Lavatory_SinkCounter";
                counter.transform.SetParent(parent, false);
                counter.transform.localPosition = new Vector3(2.72f, 0.84f, -0.4f);
                counter.transform.localScale = new Vector3(0.72f, 0.14f, 4.2f);
                counter.GetComponent<Renderer>().sharedMaterial = porcelainMat;

                for (int s = -1; s <= 1; s++)
                {
                    float sz = -0.4f + s * 1.35f;
                    GameObject mirror = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    mirror.name = $"Lavatory_Mirror_{s + 1}";
                    Object.DestroyImmediate(mirror.GetComponent<Collider>());
                    mirror.transform.SetParent(parent, false);
                    mirror.transform.localPosition = new Vector3(3.04f, 1.68f, sz);
                    mirror.transform.localRotation = Quaternion.Euler(0f, 0f, s == 0 ? 4.5f : 0f); // center mirror slightly crooked
                    mirror.transform.localScale = new Vector3(0.03f, 0.95f, 0.82f);
                    mirror.GetComponent<Renderer>().sharedMaterial = mirrorMat;
                }
            }
            else
            {
                // Primary half: Open decontamination shower gallery (chrome pipe racks + showerheads + glossy puddles)
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject tilePanel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tilePanel.name = side < 0 ? "Shower_TileWall_L" : "Shower_TileWall_R";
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
                puddle.transform.localPosition = new Vector3(0f, 0.022f, 0.2f);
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
            Vector3 colliderSize)
        {
            var root = new GameObject(instanceName);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            GameObject visual = Object.Instantiate(prefab, root.transform, false);
            visual.name = "Model";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = prefab.transform.localRotation;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, colliderSize.y * 0.5f, 0f);
            col.size = colliderSize;
            return root;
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
            tileWallMat.mainTextureScale = new Vector2(3f, 2f);
            tileWallMat.SetFloat("_Metallic", 0.05f);
            tileWallMat.SetFloat("_Glossiness", 0.45f);

            stallMetalMat = new Material(standard) { name = "Mat_LavatoryStallMetal", color = new Color(0.24f, 0.30f, 0.28f, 1f) };
            stallMetalMat.SetFloat("_Metallic", 0.62f);
            stallMetalMat.SetFloat("_Glossiness", 0.30f);

            porcelainMat = new Material(standard) { name = "Mat_LavatoryPorcelain", color = new Color(0.58f, 0.59f, 0.54f, 1f) };
            porcelainMat.SetFloat("_Metallic", 0.02f);
            porcelainMat.SetFloat("_Glossiness", 0.62f);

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
}
