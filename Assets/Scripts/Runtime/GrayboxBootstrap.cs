using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public class GrayboxBootstrap : MonoBehaviour
    {
        private int gridWidth = 4;
        private int gridHeight = 4;
        private const float HexRadius = 7.5f;
        private const float HexTileRadius = 1.25f;
        private const float WallHeight = 4f;
        private const float CeilingHeight = 5.4f;
        private const float WallThickness = 0.5f;
        private const float DoorWidth = 1.8f;
        /// <summary>Thickness of a door post along the wall. Its inner face is the clear opening's edge (D-061 draft: the opening between the posts is <see cref="DoorWidth"/>, the posts stand outside it).</summary>
        private const float DoorPostWidth = 0.25f;
        private int oniCount = 2;
        private const int FirstBodyLayer = GrayboxLayers.FirstBody;
        private const float MapWallHeight = 0.4f;
        private const float SpawnSpread = 1.5f;
        // Room corner 1 (90 degrees) is straight ahead of the spawn, along +Z.
        private const int CoolingTowerCorner = 1;
        private const float CoolingTowerDistance = 3.5f;
        private const float CoolingTowerHalfX = PropShapes.CoolingTowerHalfX;
        private const float CoolingTowerHalfZ = PropShapes.CoolingTowerHalfZ;
        private const float CoolingTowerHeight = PropShapes.CoolingTowerHeight;
        // Room corner 0 (30 degrees) is to the right-front of the spawn.
        private const int SpawnGasCylinderCorner = 0;

        /// <summary>How many players the next match builds (1 or 2). Set before the scene loads.</summary>
        public static int PlayerCount = 1;

        /// <summary>Skip the start menu and map preview and begin at once. Tests set this.</summary>
        public static bool SkipMenu;

        /// <summary>Put crates, pillars and low passages in the rooms. PlayMode tests turn this off and spawn their own.</summary>
        public static bool PropsEnabled = true;

        /// <summary>Spawn Plan A fixed in-room structures (partitions, wire mesh, pillars, platforms, shutters, windows).</summary>
        public static bool InteriorStructuresEnabled = true;

        /// <summary>Spawn Plan B floor surface zones (water, gravel, oil slick, metal grating).</summary>
        public static bool FloorSurfacesEnabled = true;

        /// <summary>Spawn Plan C per-room lighting zones, shadow spotlight pool and wall breaker switches.</summary>
        public static bool LightingZonesEnabled = true;

        /// <summary>Bundle Plan A/B/C via Plan D room archetypes, 1-12 floor curve, stencil signs and seismographs.</summary>
        public static bool RoomArchetypesEnabled = true;

        /// <summary>Spawn Plan E vertical ladders, overhead vent ducts and dynamic fire dampers.</summary>
        public static bool VentsAndLaddersEnabled = true;

        /// <summary>Spawn procedural architectural oppression trim (corner columns, baseboards, wall conduits, ceiling I-beams and hanging cables).</summary>
        public static bool ArchitecturalTrimEnabled = true;

        /// <summary>Merge 1-2 pairs of adjacent rooms on still floors into 26m wall-less Mega Chambers (Cathedral / Quarantine Ward).</summary>
        public static bool MegaChambersEnabled = true;

        /// <summary>Debug floor vision cone under onis (off by default to preserve horror immersion).</summary>
        public static bool ShowOniVisionFan = false;

        /// <summary>Spawn 12-floor faction ecology NPCs (DivineDegraded / DegradedPatient) via EcologyFloorDirector.</summary>
        public static bool EcologyEnabled = true;

        /// <summary>Spawn an autonomous third-person AI Companion Survivor in single-player mode so the user can observe third-person survivor &amp; Oni animations without split-screen.</summary>
        public static bool AiCompanionEnabled = true;

        private struct MegaChamberRoomInfo
        {
            public MegaChamberRole Role;
            public int OpenEdgeMask;
            public float AxisYaw;
        }

        private readonly Dictionary<RoomId, MegaChamberRoomInfo> megaChambers = new Dictionary<RoomId, MegaChamberRoomInfo>();
        private Vector3? ventilationAtriumCentroid;

        /// <summary>Difficulty the run starts on (the menu can still change it). Tests set this before the scene loads.</summary>
        public static DifficultyDefinition StartDifficulty = DifficultyCatalog.Default;

        /// <summary>The floor every run starts on (floors 3 and up reconfigure): 1 in play; playtest builds take it from <c>-startFloor N</c> on the command line (<see cref="StartFloorArgument"/>), tests set it and reset it to 1.</summary>
        public static int StartFloor = 1;

        /// <summary>Spawn heterogeneous oni archetypes (Breaker / Stalker). PlayMode regression tests can turn this off to test baseline oni.</summary>
        public static bool ArchetypesEnabled = true;

        /// <summary>The cooling tower model the scene builder assigns; without it the spawn room has no centrepiece.</summary>
        public GameObject CoolingTowerModel;

        /// <summary>The gas cylinder array model the scene builder assigns for procedural prop banks.</summary>
        public GameObject GasCylinderArrayModel;

        /// <summary>Tests turn this off to run with the capsule look instead of the full body (as when no model is assigned).</summary>
        public static bool BodiesEnabled = true;

        /// <summary>The rigged survivor (Mixamo Humanoid; meshes Body and Body_Head) every player is shown as; null = the capsule look.</summary>
        public GameObject PlayerBodyModel;

        /// <summary>Animator controller the body is played with (Speed, Crouched, Sliding, KnockedDown, Held).</summary>
        public RuntimeAnimatorController PlayerBodyController;

        /// <summary>Player 1's clothes.</summary>
        public Material PlayerBodyMaterialP1;

        /// <summary>Player 2's clothes (blue-grey), so the two are told apart.</summary>
        public Material PlayerBodyMaterialP2;

        /// <summary>The robotic arm model the scene builder assigns for procedural props.</summary>
        public GameObject RoboticArmModel;

        /// <summary>The hexagonal floor texture.</summary>
        public Texture2D FloorTexture;

        /// <summary>The hexagonal floor texture for safe doorway and border tiles (no spikes).</summary>
        public Texture2D FloorSafeTexture;

        /// <summary>The hazard spike model the scene builder assigns.</summary>
        public GameObject HazardSpikeModel;

        /// <summary>The 3D modular hazard floor tile model.</summary>
        public GameObject FloorHazardTileModel;

        /// <summary>The 3D modular safe floor tile model.</summary>
        public GameObject FloorSafeTileModel;

        /// <summary>PBR wall materials assigned by GrayboxSceneBuilder (Concrete_A, Concrete_B, IronArmor_A, IronArmor_B, Perforated).</summary>
        public Material[] WallMaterials;

        /// <summary>Sector decal materials (4x4 = 16) assigned by GrayboxSceneBuilder.</summary>
        public Material[] SectorDecalMaterials;

        /// <summary>Modular sci-fi bunker doorway frame model asset assigned by GrayboxSceneBuilder.</summary>
        public GameObject BunkerDoorFrameModel;

        /// <summary>PBR material for the bunker doorway frame assigned by GrayboxSceneBuilder.</summary>
        public Material BunkerDoorFrameMaterial;

        /// <summary>3D breached wall opening model featuring octagonal void and sheared sockets.</summary>
        public GameObject BreachedWallOpeningModel;

        /// <summary>Rigged 3D model prefab for the Heavy Oni character (Rustbound Juggernaut).</summary>
        public GameObject HeavyOniPrefab;

        /// <summary>Rigged 3D model prefab for the Stalker Oni character (The Wasteland Biochemist).</summary>
        public GameObject StalkerOniPrefab;

        private readonly IMazeGenerator mazeGenerator = new ProceduralHoneycombGenerator();
        private MazeTopology mazeTopology;
        private IMapLayout layout;
        private ArrangedLayout arranged;
        private FloorArrangement arrangement;
        private RoomDoors roomDoors;
        private int floorNumber = 1;
        private FloorDescentProfile currentDescentProfile = FloorDescentProfile.ForFloor(1);
        private List<PlannedInteriorStructure> plannedInteriorStructures = new List<PlannedInteriorStructure>();
        private Dictionary<RoomId, RoomArchetypeAssignment> plannedArchetypes = new Dictionary<RoomId, RoomArchetypeAssignment>();

        /// <summary>The floor moves its rooms (D-080): every edge may come to meet a room, so every edge is built to be a door and kept clear.</summary>
        private bool Reconfigures => ReconfigRules.CountFor(floorNumber) > 0;

        private Vector2Int SpawnCoord => mazeTopology != null ? new Vector2Int(mazeTopology.SpawnCoord.Q, mazeTopology.SpawnCoord.R) : new Vector2Int(0, 0);
        private Vector2Int ExitCoord => mazeTopology != null ? new Vector2Int(mazeTopology.ExitCoord.Q, mazeTopology.ExitCoord.R) : new Vector2Int(gridWidth - 1, gridHeight - 1);

        private Vector2Int[] GetOniStartCoords()
        {
            List<RoomId> candidates = new List<RoomId>();
            if (mazeTopology != null)
            {
                Dictionary<RoomId, int> dist = ComputeDistances(layout, mazeTopology.SpawnCoord);
                foreach (RoomId r in mazeTopology.Rooms)
                {
                    if (r != mazeTopology.SpawnCoord && rooms.ContainsKey(new Vector2Int(r.Q, r.R)))
                    {
                        int d = dist.TryGetValue(r, out int val) ? val : 0;
                        if (d >= 2)
                        {
                            candidates.Add(r);
                        }
                    }
                }

                if (candidates.Count < oniCount)
                {
                    foreach (RoomId r in mazeTopology.Rooms)
                    {
                        if (r != mazeTopology.SpawnCoord && !candidates.Contains(r) && rooms.ContainsKey(new Vector2Int(r.Q, r.R)))
                        {
                            candidates.Add(r);
                        }
                    }
                }
            }

            IRandom rng = new SeededRandom(runSeed ^ 0x07157A7UL);
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }

            int count = Mathf.Min(oniCount, candidates.Count);
            Vector2Int[] result = new Vector2Int[count];
            for (int i = 0; i < count; i++)
            {
                result[i] = new Vector2Int(candidates[i].Q, candidates[i].R);
            }
            return result;
        }

        private static Dictionary<RoomId, int> ComputeDistances(IMapLayout mapLayout, RoomId start)
        {
            Dictionary<RoomId, int> dist = new Dictionary<RoomId, int>();
            Queue<RoomId> queue = new Queue<RoomId>();
            dist[start] = 0;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                RoomId curr = queue.Dequeue();
                int d = dist[curr];
                foreach (RoomId next in mapLayout.Neighbors(curr))
                {
                    if (!dist.ContainsKey(next))
                    {
                        dist[next] = d + 1;
                        queue.Enqueue(next);
                    }
                }
            }
            return dist;
        }
        private readonly Dictionary<Vector2Int, Room> rooms = new Dictionary<Vector2Int, Room>();
        private readonly List<Collider> floorColliders = new List<Collider>();
        private RoomMap roomMap;
        private readonly DoorDefinition doorDefinition = new DoorDefinition { OpeningWidth = DoorWidth };
        private Transform mazeRoot;
        private Bounds mazeBounds;
        private Mesh hexFloorMesh;
        private Mesh hexCeilingMesh;
        private Mesh globalTiledFloorMesh;
        private Mesh hexTriggerMesh;
        private Material floorMaterial;
        private Material floorSafeMaterial;
        private Material floorBaseMaterial;
        private Material propMaterial;
        private ulong runSeed;
        private Material wallMaterial;
        private Material doorMaterial;
        private Material spikeMaterial;
        private Material oniMaterial;
        private Material oniMaterialAlt;
        private Material exitMaterial;
        private Material doorLeafMaterial;
        private Material oniEyeMaterial;
        private Material visionFanMaterial;

        /// <summary>Test hook: build the maze from this seed instead of the clock (reproduces a run from its logged seed).</summary>
        public static ulong? SeedOverride;

        private void Start()
        {
            if (StartFloorArgument.TryRead(System.Environment.GetCommandLineArgs(), out int startFloor))
            {
                StartFloor = startFloor;
                StoryStore.ReadOnly = true;
                Debug.Log("Starting on floor " + startFloor + " (-startFloor)");
            }

            Build();
        }

        private static ChapterThemeId ChapterThemeForIndex(int visualChapterIndex)
        {
            switch (visualChapterIndex)
            {
                case 1: return ChapterThemeId.Chapter2_ColdWar1978;
                case 2: return ChapterThemeId.Chapter3_ModernContainment;
                case 3: return ChapterThemeId.Chapter4_InfernalAbyss;
                default: return ChapterThemeId.Chapter1_Archival1965;
            }
        }

        private void ApplyFloorDescentVisuals(FloorDescentProfile profile)
        {
            currentDescentProfile = profile;
            ChapterVisualPreset.ActiveChapter = ChapterThemeForIndex(profile.VisualChapterIndex);
            ChapterVisualProfile chVis = ChapterVisualPreset.Current;
            RenderSettings.ambientLight = chVis.AmbientLight;
            RenderSettings.fog = true;
            RenderSettings.fogColor = chVis.FogColor;
            RenderSettings.fogDensity = chVis.FogDensity;

            RetroIndustrialCameraEffect[] effects = FindObjectsOfType<RetroIndustrialCameraEffect>();
            for (int i = 0; i < effects.Length; i++)
            {
                if (effects[i] != null)
                {
                    effects[i].ApplyChapterVisualPreset();
                }
            }
        }

        private void Build()
        {
            Application.targetFrameRate = 60;
            runSeed = SeedOverride ?? (ulong)System.DateTime.UtcNow.Ticks;
            Debug.Log("Run seed: " + runSeed);
            // Data-driven 12-floor descent atmosphere (F1-3: Ch1 1965 archival -> F4-5: Ch2 -> F6-8: Ch3 -> F9-12: Ch4 Infernal)
            ApplyFloorDescentVisuals(FloorDescentProfile.ForFloor(Mathf.Max(1, StartFloor)));

            floorMaterial = MakeMaterial("FloorHazard", new Color(0.42f, 0.44f, 0.46f));
            if (FloorTexture != null)
            {
                floorMaterial.mainTexture = FloorTexture;
                floorMaterial.SetFloat("_Glossiness", 0.42f);
                floorMaterial.SetFloat("_Metallic", 0.35f);
            }
            else
            {
                floorMaterial.color = new Color(0.11f, 0.12f, 0.14f);
            }

            floorSafeMaterial = MakeMaterial("FloorSafe", new Color(0.42f, 0.46f, 0.44f));
            if (FloorSafeTexture != null)
            {
                floorSafeMaterial.mainTexture = FloorSafeTexture;
                floorSafeMaterial.SetFloat("_Glossiness", 0.42f);
                floorSafeMaterial.SetFloat("_Metallic", 0.35f);
            }
            else
            {
                floorSafeMaterial.color = new Color(0.16f, 0.26f, 0.22f);
            }

            floorBaseMaterial = MakeMaterial("FloorBase", new Color(0.10f, 0.11f, 0.13f));
            floorBaseMaterial.SetFloat("_Glossiness", 0.15f);
            floorBaseMaterial.SetFloat("_Metallic", 0.6f);
            wallMaterial = MakeMaterial("Wall", new Color(0.42f, 0.44f, 0.5f));
            propMaterial = MakeMaterial("Prop", new Color(0.33f, 0.3f, 0.27f));
            doorMaterial = MakeMaterial("DoorFrame", new Color(0.95f, 0.72f, 0.15f));
            spikeMaterial = MakeMaterial("Spike", new Color(0.75f, 0.1f, 0.08f));
            oniMaterial = MakeMaterial("Oni", new Color(0.85f, 0.08f, 0.06f));
            oniMaterialAlt = MakeMaterial("OniAlt", new Color(0.15f, 0.75f, 0.7f));
            exitMaterial = MakeMaterial("Exit", new Color(0.1f, 0.95f, 0.45f));
            Material shutterBase = TerrainArtCatalog.GetPbrMaterial(
                "CorrugatedShutter", new Color(0.36f, 0.28f, 0.22f), 0.72f, 0.36f, false, 1.15f);
            doorLeafMaterial = new Material(shutterBase)
            {
                name = "DoorLeaf",
                color = new Color(0.58f, 0.48f, 0.40f, 1f)
            };
            oniEyeMaterial = MakeMaterial("OniEye", new Color(1f, 0.92f, 0.2f));
            visionFanMaterial = new Material(Shader.Find("Sprites/Default")) { name = "VisionFan" };

            hexFloorMesh = BuildHexPrismMesh(HexRadius, 0.5f);
            hexCeilingMesh = BuildHexPrismMesh(HexRadius, 0.3f);
            hexTriggerMesh = BuildHexPrismMesh(HexRadius + 0.35f, WallHeight);

            FloorState initialFloor = new FloorState(Mathf.Max(1, StartFloor), runSeed);
            gridWidth = initialFloor.GridWidth;
            gridHeight = initialFloor.GridHeight;
            oniCount = initialFloor.OniCount;
            mazeTopology = (MazeTopology)mazeGenerator.Generate(new MazeGenParams
            {
                GridWidth = gridWidth,
                GridHeight = gridHeight,
                Seed = initialFloor.FloorSeed,
                CarveRatio = initialFloor.CarveRatio,
                LoopRatio = initialFloor.LoopRatio
            });
            floorNumber = initialFloor.FloorNumber;
            PlanArrangement();
            mazeRoot = new GameObject("Maze").transform;
            floorColliders.Clear();
            CreateRooms();
            ConnectRooms();
            BuildGlobalTiledFloor();
            roomMap = new RoomMap(layout, rooms.Values, arrangement, roomDoors);
            roomMap.FloorColliders.AddRange(floorColliders);
            mazeBounds = new Bounds(rooms[SpawnCoord].Center, Vector3.zero);
            foreach (Room room in rooms.Values)
            {
                mazeBounds.Encapsulate(new Bounds(room.Center, new Vector3(HexRadius * 2f, WallHeight, HexRadius * 2f)));
            }

            PlanFloorArchetypes();
            BuildWalls();
            PlanAndCreateInteriorStructures();
            PlanAndCreateVentsAndLadders();
            PlanAndCreateFloorSurfaces();
            PlanAndCreateArchitecturalTrim();
            if (PropsEnabled)
            {
                CreateProps();
                // The spawn showcase first: the towers are placed around everything already standing (PlaceCoolingTower).
                CreateSpawnGasCylinder();
                CreateCoolingTowers();
            }

            GrayboxGame game = CreateGame();
            CreateExit();
            CreateLighting();
            DistantHorrorCueDirector.BuildForFloor(mazeRoot, currentDescentProfile, roomMap, rooms.Values, runSeed ^ 0x5F3759DFUL);
            PositionMenuCctvCamera(game.MenuCamera);
            CreateFloorPickups(initialFloor);
            AttachPlatforms(initialFloor.FloorNumber);

            if (SkipMenu)
            {
                // Tests and quick starts: build the players now and begin playing without the menu and map preview.
                int count = Mathf.Clamp(PlayerCount, 1, 2);
                game.SkipPreview = true;
                game.SelectPlayers(count);
                for (int i = 0; i < count; i++)
                {
                    game.SetReady(i, true);
                }
            }
            else
            {
                game.ShowPreview();
            }

            Debug.Log("Hide-n-Seek graybox built: " + gridWidth + "x" + gridHeight + " rooms.");
            Debug.Log("Maze layout: " + (gridWidth * gridHeight) + " hexagonal cells.");
        }

        /// <summary>
        /// Decides where every room stands (the cell it was built on, unturned) and which of its edges have doors. A floor that stays
        /// still takes the maze's doors; a floor that moves rooms lets every room roll its own six edges, then opens what it takes for
        /// every room to reach the exit (ArrangementConnectivity). The layout the rules read is the arrangement over those doors.
        /// </summary>
        private void PlanArrangement()
        {
            arrangement = new FloorArrangement(mazeTopology.Rooms, gridWidth, gridHeight);
            if (Reconfigures)
            {
                roomDoors = RoomDoorPlanner.Plan(mazeTopology.Rooms, SeededRandom.Derive(runSeed, 0xD00D0001UL));
            }
            else
            {
                roomDoors = RoomDoorPlanner.FromTopology(mazeTopology);
                if (PropsEnabled)
                {
                    // Like the special doors, these are the furnished floor's; tests on the bare map set their own doors up.
                    RoomDoorPlanner.AddRimDoors(roomDoors, mazeTopology, SeededRandom.Derive(runSeed, 0xD00D0003UL));
                }
            }

            arranged = new ArrangedLayout(arrangement, roomDoors);
            if (Reconfigures)
            {
                ArrangementConnectivity.Repair(arranged, roomDoors, mazeTopology.ExitCoord, SeededRandom.Derive(runSeed, 0xD00D0002UL));
            }

            layout = arranged;
        }

        private void CreateRooms()
        {
            foreach (RoomId id in layout.Rooms)
            {
                int q = id.Q;
                int r = id.R;
                Vector2Int coord = new Vector2Int(q, r);
                Vector3 center = HexToWorld(coord);

                GameObject roomObject = new GameObject("Room_" + q + "_" + r);
                roomObject.transform.SetParent(mazeRoot, false);
                roomObject.transform.position = center;

                Room room = roomObject.AddComponent<Room>();
                room.Coord = coord;
                room.Cell = HexCell.Of(id);
                room.Turn = 0;
                room.Center = center;
                room.Size = HexRadius;
                rooms.Add(coord, room);

                CreateHexFloor(roomObject.transform);
                CreateHexCeiling(roomObject.transform);
                CreateHexTrigger(roomObject.transform, room);

                GameObject hazardObject = new GameObject("Hazard");
                hazardObject.transform.SetParent(roomObject.transform, false);
                RoomHazard hazard = hazardObject.AddComponent<RoomHazard>();
                room.Hazard = hazard;

                List<Vector2> hazardOffsets = GetRoomHazardTileOffsets(id);
                List<Transform> spikes = new List<Transform>();
                foreach (Vector2 tileCenter in hazardOffsets)
                {
                    Vector3 spikePos = center + new Vector3(tileCenter.x, hazard.HiddenY, tileCenter.y);
                    GameObject spike;
                    if (HazardSpikeModel != null)
                    {
                        spike = Instantiate(HazardSpikeModel, spikePos, HazardSpikeModel.transform.localRotation, hazardObject.transform);
                        spike.name = "Spike";
                        foreach (Transform part in spike.GetComponentsInChildren<Transform>())
                        {
                            part.gameObject.layer = 0;
                        }
                    }
                    else
                    {
                        spike = CreateCube(
                            "Spike",
                            spikePos,
                            new Vector3(0.35f, 0.8f, 0.35f),
                            spikeMaterial,
                            hazardObject.transform
                        );
                    }

                    Collider spikeCollider = spike.GetComponent<Collider>();
                    if (spikeCollider != null)
                    {
                        Destroy(spikeCollider);
                    }

                    spikes.Add(spike.transform);
                }

                hazard.Setup(spikes.ToArray());
            }
        }

        private void CreateHexFloor(Transform roomTransform)
        {
            if (FloorHazardTileModel != null && FloorSafeTileModel != null)
            {
                // Subfloor visible through 3D tile grooves
                GameObject floorBase = new GameObject("FloorBase");
                floorBase.transform.SetParent(roomTransform, false);
                floorBase.transform.localPosition = new Vector3(0f, -0.58f, 0f);

                MeshFilter baseFilter = floorBase.AddComponent<MeshFilter>();
                baseFilter.sharedMesh = hexFloorMesh;

                MeshRenderer baseRenderer = floorBase.AddComponent<MeshRenderer>();
                baseRenderer.sharedMaterial = floorBaseMaterial;

                // Convex collider at y = 0 so players and onis glide smoothly over tile grooves and wells
                GameObject floorCollider = new GameObject("FloorCollider");
                floorCollider.transform.SetParent(roomTransform, false);
                floorCollider.transform.localPosition = new Vector3(0f, -0.5f, 0f);

                MeshCollider collider = floorCollider.AddComponent<MeshCollider>();
                collider.sharedMesh = hexFloorMesh;
                collider.convex = true;
                floorColliders.Add(collider);
            }
            else
            {
                GameObject floorBase = new GameObject("FloorBase");
                floorBase.transform.SetParent(roomTransform, false);
                floorBase.transform.localPosition = new Vector3(0f, -0.5f, 0f);

                MeshFilter baseFilter = floorBase.AddComponent<MeshFilter>();
                baseFilter.sharedMesh = hexFloorMesh;

                MeshRenderer baseRenderer = floorBase.AddComponent<MeshRenderer>();
                baseRenderer.sharedMaterial = floorBaseMaterial;

                MeshCollider collider = floorBase.AddComponent<MeshCollider>();
                collider.sharedMesh = hexFloorMesh;
                collider.convex = true;
                floorColliders.Add(collider);
            }
        }

        /// <summary>
        /// The simplest ceiling, a slab over the room at the walls' top (the user, 2026-11-09: the rooms have ceilings; smoke rises to it and
        /// spreads along it). It belongs to the room, so it moves with it; it stops what is thrown high; it casts no shadow, so the sun still
        /// lights the room as before (a graybox stand-in, not a lit model); map, god and observe cameras skip its layer.
        /// </summary>
        private void CreateHexCeiling(Transform roomTransform)
        {
            GameObject ceiling = new GameObject("Ceiling");
            ceiling.layer = GrayboxLayers.Ceiling;
            ceiling.transform.SetParent(roomTransform, false);
            ceiling.transform.localPosition = new Vector3(0f, CeilingHeight, 0f);
            ceiling.AddComponent<MeshFilter>().sharedMesh = hexCeilingMesh;
            MeshRenderer renderer = ceiling.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = floorBaseMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            MeshCollider collider = ceiling.AddComponent<MeshCollider>();
            collider.sharedMesh = hexCeilingMesh;
            collider.convex = true;
        }

        private void CreateHexTrigger(Transform roomTransform, Room room)
        {
            GameObject triggerObject = new GameObject("RoomTrigger");
            triggerObject.transform.SetParent(roomTransform, false);

            MeshCollider trigger = triggerObject.AddComponent<MeshCollider>();
            trigger.sharedMesh = hexTriggerMesh;
            trigger.convex = true;
            trigger.isTrigger = true;

            RoomTrigger roomTrigger = triggerObject.AddComponent<RoomTrigger>();
            roomTrigger.Room = room;
        }

        private void ConnectRooms()
        {
            foreach (Room room in rooms.Values)
            {
                foreach (RoomId neighborId in layout.Neighbors(new RoomId(room.Coord.x, room.Coord.y)))
                {
                    if (rooms.TryGetValue(new Vector2Int(neighborId.Q, neighborId.R), out Room neighbor))
                    {
                        room.Connect(neighbor);
                    }
                }
            }
        }

        private static readonly Vector2Int[] AxialEdgeOffsets =
        {
            new Vector2Int(0, 1),
            new Vector2Int(-1, 1),
            new Vector2Int(-1, 0),
            new Vector2Int(0, -1),
            new Vector2Int(1, -1),
            new Vector2Int(1, 0)
        };

        private bool FindExitPerimeterEdge(out Vector3 midpoint, out Vector3 direction, out Vector3 normal, out Vector2Int edgeKey, out int edgeNumber)
        {
            midpoint = Vector3.zero;
            direction = Vector3.forward;
            normal = Vector3.back;
            edgeKey = new Vector2Int(int.MinValue, int.MinValue);
            edgeNumber = -1;

            if (!rooms.TryGetValue(ExitCoord, out Room exitRoom))
            {
                return false;
            }

            int bestEdge = -1;
            float maxScore = float.MinValue;
            Vector3 mazeCenter = mazeBounds.center;

            for (int edgeIndex = 0; edgeIndex < 6; edgeIndex++)
            {
                bool hasDoor = layout.TryGetNeighbor(new RoomId(exitRoom.Coord.x, exitRoom.Coord.y), edgeIndex, out _);
                Vector2Int adjacentCoord = exitRoom.Coord + AxialEdgeOffsets[edgeIndex];
                bool hasAdjacentRoom = rooms.ContainsKey(adjacentCoord);
                if (!hasDoor && !hasAdjacentRoom)
                {
                    GetHexEdge(exitRoom.Center, edgeIndex, out Vector3 a, out Vector3 b, out Vector3 n);
                    Vector3 mid = (a + b) * 0.5f;
                    float awayScore = Vector3.Dot(n, (mid - mazeCenter).normalized);
                    float posScore = (n.x + n.z) * 0.5f;
                    float totalScore = awayScore + posScore;
                    if (totalScore > maxScore)
                    {
                        maxScore = totalScore;
                        bestEdge = edgeIndex;
                    }
                }
            }

            if (bestEdge >= 0)
            {
                edgeNumber = bestEdge;
                GetHexEdge(exitRoom.Center, bestEdge, out Vector3 a, out Vector3 b, out normal);
                midpoint = (a + b) * 0.5f;
                direction = (b - a).normalized;
                edgeKey = new Vector2Int(
                    Mathf.RoundToInt(midpoint.x * 10f),
                    Mathf.RoundToInt(midpoint.z * 10f)
                );
                return true;
            }

            return false;
        }

        private bool IsMazeSafeAndTraversable(
            IMapLayout layout,
            RoomId spawn,
            RoomId exit,
            HashSet<Vector2Int> turnstileKeys,
            Dictionary<Vector2Int, (RoomId from, RoomId to)> turnstileOrientations,
            HashSet<Vector2Int> bulkheadKeys,
            Dictionary<Vector2Int, (RoomId a, RoomId b)> allDoorEdges)
        {
            Dictionary<RoomId, List<RoomId>> graph = new Dictionary<RoomId, List<RoomId>>();
            foreach (RoomId r in layout.Rooms)
            {
                graph[r] = new List<RoomId>();
            }

            foreach (var kvp in allDoorEdges)
            {
                Vector2Int key = kvp.Key;
                RoomId a = kvp.Value.a;
                RoomId b = kvp.Value.b;

                if (bulkheadKeys.Contains(key))
                {
                    // Locked bulkhead: not traversable in base solvability check
                    continue;
                }

                if (turnstileKeys.Contains(key))
                {
                    if (turnstileOrientations.TryGetValue(key, out var ori))
                    {
                        graph[ori.from].Add(ori.to);
                    }
                }
                else
                {
                    graph[a].Add(b);
                    graph[b].Add(a);
                }
            }

            // 1. Check if Exit is reachable from Spawn
            HashSet<RoomId> reachableFromSpawn = new HashSet<RoomId>();
            Queue<RoomId> q = new Queue<RoomId>();
            q.Enqueue(spawn);
            reachableFromSpawn.Add(spawn);

            while (q.Count > 0)
            {
                RoomId curr = q.Dequeue();
                if (graph.TryGetValue(curr, out var neighbors))
                {
                    foreach (RoomId next in neighbors)
                    {
                        if (reachableFromSpawn.Add(next))
                        {
                            q.Enqueue(next);
                        }
                    }
                }
            }

            if (!reachableFromSpawn.Contains(exit))
            {
                return false;
            }

            // 2. Check that EVERY room reachable from Spawn can reach Exit (no softlock traps)
            foreach (RoomId fromRoom in reachableFromSpawn)
            {
                if (fromRoom == exit) continue;

                HashSet<RoomId> visited = new HashSet<RoomId>();
                Queue<RoomId> qCheck = new Queue<RoomId>();
                qCheck.Enqueue(fromRoom);
                visited.Add(fromRoom);
                bool canReachExit = false;

                while (qCheck.Count > 0)
                {
                    RoomId curr = qCheck.Dequeue();
                    if (curr == exit)
                    {
                        canReachExit = true;
                        break;
                    }

                    if (graph.TryGetValue(curr, out var neighbors))
                    {
                        foreach (RoomId next in neighbors)
                        {
                            if (visited.Add(next))
                            {
                                qCheck.Enqueue(next);
                            }
                        }
                    }
                }

                if (!canReachExit)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Builds every room's six edges and picks the special doors. A room owns all of its own edges (RoomEdge): a wall in three pieces
        /// and, where <see cref="roomDoors"/> gives the room a door, the door and its frame; which of them is in use is the layout's
        /// answer (<see cref="ApplyEdgeStates"/>). Floors that never reconfigure get the same structure.
        /// </summary>
        private void BuildWalls()
        {
            HashSet<Vector2Int> builtEdges = new HashSet<Vector2Int>();
            HashSet<Vector2Int> breachedDoorEdges = new HashSet<Vector2Int>();
            HashSet<Vector2Int> turnstileDoorEdges = new HashSet<Vector2Int>();
            HashSet<Vector2Int> rollupGrateDoorEdges = new HashSet<Vector2Int>();
            HashSet<Vector2Int> bulkheadDoorEdges = new HashSet<Vector2Int>();
            Dictionary<Vector2Int, (RoomId a, RoomId b)> edgeToRooms = new Dictionary<Vector2Int, (RoomId a, RoomId b)>();
            Dictionary<Vector2Int, (RoomId from, RoomId to)> turnstileOrientations = new Dictionary<Vector2Int, (RoomId from, RoomId to)>();

            bool hasExitEdge = FindExitPerimeterEdge(out Vector3 exitMidpoint, out Vector3 exitDir, out Vector3 exitNormal, out Vector2Int exitEdgeKey, out int exitEdgeIndex);
            if (hasExitEdge)
            {
                // The gate takes the edge: whatever door the room had planned there (it faced the abyss) gives way to it.
                roomDoors[ToRoomId(ExitCoord), exitEdgeIndex] = EdgeDoorKind.Exit;
                arranged.Refresh();
            }

            IRandom rng = new SeededRandom(runSeed ^ 0x0D00F4A1UL);
            if (PropsEnabled)
            {
                RoomId spawnId = mazeTopology != null ? mazeTopology.SpawnCoord : new RoomId(0, 0);
                RoomId exitId = mazeTopology != null ? mazeTopology.ExitCoord : new RoomId(0, 0);
                Dictionary<RoomId, int> distFromSpawn = mazeTopology != null ? ComputeDistances(layout, spawnId) : new Dictionary<RoomId, int>();
                Dictionary<RoomId, int> distFromExit = mazeTopology != null ? ComputeDistances(layout, exitId) : new Dictionary<RoomId, int>();

                List<Vector2Int> allDoorCandidates = new List<Vector2Int>();
                List<Vector2Int> turnstileCandidates = new List<Vector2Int>();
                List<Vector2Int> generalSpecialCandidates = new List<Vector2Int>();

                foreach (Room room in rooms.Values)
                {
                    RoomId rId = new RoomId(room.Coord.x, room.Coord.y);
                    for (int edgeIndex = 0; edgeIndex < 6; edgeIndex++)
                    {
                        if (layout.TryGetNeighbor(rId, edgeIndex, out RoomId neighborId))
                        {
                            Vector2Int adjacentCoord = room.Coord + AxialEdgeOffsets[edgeIndex];
                            if (rooms.ContainsKey(adjacentCoord))
                            {
                                GetHexEdge(room.Center, edgeIndex, out Vector3 a, out Vector3 b, out _);
                                Vector3 midpoint = (a + b) * 0.5f;
                                Vector2Int edgeKey = new Vector2Int(
                                    Mathf.RoundToInt(midpoint.x * 10f),
                                    Mathf.RoundToInt(midpoint.z * 10f)
                                );

                                if (!edgeToRooms.ContainsKey(edgeKey))
                                {
                                    edgeToRooms[edgeKey] = (rId, neighborId);
                                    allDoorCandidates.Add(edgeKey);

                                    int dSpawnA = distFromSpawn.TryGetValue(rId, out int sa) ? sa : 0;
                                    int dSpawnB = distFromSpawn.TryGetValue(neighborId, out int sb) ? sb : 0;
                                    bool touchesSpawn = (rId == spawnId || neighborId == spawnId);
                                    bool spawnZone = touchesSpawn || (dSpawnA <= 1 && dSpawnB <= 1);
                                    bool touchesExit = (rId == exitId || neighborId == exitId);

                                    // Spawn zone is protected: standard or breached swing doors only
                                    if (!spawnZone)
                                    {
                                        if (!touchesExit)
                                        {
                                            generalSpecialCandidates.Add(edgeKey);
                                        }

                                        // Turnstile eligibility: forward progression, not touching exit, to-room has exits
                                        if (!touchesExit && dSpawnA != dSpawnB)
                                        {
                                            RoomId fromId = (dSpawnA < dSpawnB) ? rId : neighborId;
                                            RoomId toId = (fromId == rId) ? neighborId : rId;
                                            int dExitFrom = distFromExit.TryGetValue(fromId, out int ef) ? ef : 0;
                                            int dExitTo = distFromExit.TryGetValue(toId, out int et) ? et : 0;

                                            // Count neighbors of to-room to ensure it's not a dead-end
                                            int toNeighborCount = 0;
                                            foreach (RoomId _ in layout.Neighbors(toId))
                                            {
                                                toNeighborCount++;
                                            }

                                            if (toNeighborCount >= 2 && dExitTo <= dExitFrom)
                                            {
                                                turnstileCandidates.Add(edgeKey);
                                                turnstileOrientations[edgeKey] = (fromId, toId);
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }

                int currentFloor = floorNumber;

                // 1. Breached doors (1 on Floor 1, 1-2 on Floor 2+). Floors that reconfigure have none: a 3.6 m hole cannot meet the
                // 2.3 m opening of whatever room is moved against it (D-080).
                if (allDoorCandidates.Count > 0)
                {
                    for (int i = allDoorCandidates.Count - 1; i > 0; i--)
                    {
                        int j = rng.NextInt(i + 1);
                        (allDoorCandidates[i], allDoorCandidates[j]) = (allDoorCandidates[j], allDoorCandidates[i]);
                    }
                    int countBreached = (currentFloor >= 2) ? Mathf.Min(rng.NextInt(2) + 1, allDoorCandidates.Count) : 1;
                    for (int i = 0; i < countBreached && i < allDoorCandidates.Count && !Reconfigures; i++)
                    {
                        breachedDoorEdges.Add(allDoorCandidates[i]);
                    }
                }

                // 2. Turnstiles (at most 1 on Floor 1, 1-2 on Floor 2+)
                List<Vector2Int> validTurnstileCandidates = new List<Vector2Int>();
                foreach (Vector2Int k in turnstileCandidates)
                {
                    if (!breachedDoorEdges.Contains(k))
                    {
                        validTurnstileCandidates.Add(k);
                    }
                }
                if (validTurnstileCandidates.Count > 0)
                {
                    for (int i = validTurnstileCandidates.Count - 1; i > 0; i--)
                    {
                        int j = rng.NextInt(i + 1);
                        (validTurnstileCandidates[i], validTurnstileCandidates[j]) = (validTurnstileCandidates[j], validTurnstileCandidates[i]);
                    }
                    int countTurnstiles = (currentFloor >= 2) ? Mathf.Min(rng.NextInt(2) + 1, validTurnstileCandidates.Count) : Mathf.Min(1, validTurnstileCandidates.Count);
                    for (int i = 0; i < countTurnstiles && i < validTurnstileCandidates.Count; i++)
                    {
                        turnstileDoorEdges.Add(validTurnstileCandidates[i]);
                    }
                }

                // 3. Rollup grates (at most 1 on Floor 1, 1-2 on Floor 2+)
                List<Vector2Int> validGeneralCandidates = new List<Vector2Int>();
                foreach (Vector2Int k in generalSpecialCandidates)
                {
                    if (!breachedDoorEdges.Contains(k) && !turnstileDoorEdges.Contains(k))
                    {
                        validGeneralCandidates.Add(k);
                    }
                }
                if (validGeneralCandidates.Count > 0)
                {
                    for (int i = validGeneralCandidates.Count - 1; i > 0; i--)
                    {
                        int j = rng.NextInt(i + 1);
                        (validGeneralCandidates[i], validGeneralCandidates[j]) = (validGeneralCandidates[j], validGeneralCandidates[i]);
                    }
                    int countRollup = (currentFloor >= 2) ? Mathf.Min(rng.NextInt(2) + 1, validGeneralCandidates.Count) : Mathf.Min(1, validGeneralCandidates.Count);
                    for (int i = 0; i < countRollup && i < validGeneralCandidates.Count; i++)
                    {
                        rollupGrateDoorEdges.Add(validGeneralCandidates[i]);
                    }
                }

                // 4. Bulkhead blast doors (at most 1 on Floor 1, 1-2 on Floor 2+)
                List<Vector2Int> validBulkheadCandidates = new List<Vector2Int>();
                foreach (Vector2Int k in validGeneralCandidates)
                {
                    if (!rollupGrateDoorEdges.Contains(k))
                    {
                        validBulkheadCandidates.Add(k);
                    }
                }
                if (validBulkheadCandidates.Count > 0)
                {
                    int countBulkhead = (currentFloor >= 2) ? Mathf.Min(rng.NextInt(2) + 1, validBulkheadCandidates.Count) : Mathf.Min(1, validBulkheadCandidates.Count);
                    for (int i = 0; i < countBulkhead && i < validBulkheadCandidates.Count; i++)
                    {
                        bulkheadDoorEdges.Add(validBulkheadCandidates[i]);
                    }
                }

                // 5. Rigorous Solvability & Anti-Softlock Verification
                // Ensure the exit is always reachable from spawn, and NO room is an inescapable trap.
                while (!IsMazeSafeAndTraversable(layout, spawnId, exitId, turnstileDoorEdges, turnstileOrientations, bulkheadDoorEdges, edgeToRooms))
                {
                    // Fall back blocking bulkheads first so paths stay open
                    if (bulkheadDoorEdges.Count > 0)
                    {
                        var it = bulkheadDoorEdges.GetEnumerator();
                        it.MoveNext();
                        bulkheadDoorEdges.Remove(it.Current);
                    }
                    // Then fall back turnstiles if any trap still remains
                    else if (turnstileDoorEdges.Count > 0)
                    {
                        var it = turnstileDoorEdges.GetEnumerator();
                        it.MoveNext();
                        turnstileDoorEdges.Remove(it.Current);
                    }
                    else
                    {
                        break;
                    }
                }
            }

            // The chosen kinds go to the rooms that carry them. A turnstile belongs to its entry room (its door's RoomA); the others
            // to whichever side's door the edge uses. A special door outranks a swing door on the other side (RoomDoors / ArrangedLayout).
            foreach (var pair in edgeToRooms)
            {
                Vector2Int key = pair.Key;
                RoomId first = pair.Value.a;
                RoomId second = pair.Value.b;
                EdgeDoorKind kind;
                RoomId carrier;
                if (turnstileDoorEdges.Contains(key) && turnstileOrientations.TryGetValue(key, out var ori))
                {
                    kind = EdgeDoorKind.Turnstile;
                    carrier = ori.from;
                }
                else if (rollupGrateDoorEdges.Contains(key))
                {
                    kind = EdgeDoorKind.Rollup;
                    carrier = HostOfEdge(first, second);
                }
                else if (bulkheadDoorEdges.Contains(key))
                {
                    kind = EdgeDoorKind.Bulkhead;
                    carrier = HostOfEdge(first, second);
                }
                else
                {
                    continue;
                }

                RoomId other = carrier == first ? second : first;
                int carrierEdge = HexCell.Of(carrier).EdgeToward(HexCell.Of(other));
                int otherEdge = HexCell.Of(other).EdgeToward(HexCell.Of(carrier));
                roomDoors[carrier, carrierEdge] = kind;
                if (!Reconfigures)
                {
                    // Nothing will ever move this floor: one door per edge, as the maze has it.
                    roomDoors[other, otherEdge] = EdgeDoorKind.None;
                }

                roomDoors.SetLocked(carrier, carrierEdge, kind == EdgeDoorKind.Bulkhead);
            }

            arranged.Refresh();

            // The oni must have a way to every room (D-081). A floor that moves rooms begins with the door that cuts it off already
            // broken (a grate or bulkhead door jammed open, else a turnstile lying down); a floor that stays still has an ordinary door there.
            // Both before any door or prop is built, so what a replaced door needs (crank, card, fuse) is not made.
            if (Reconfigures)
            {
                DoorFates.AtFloorStart(arranged, roomDoors, runSeed);
            }
            else
            {
                DoorFates.OpenWaysOnAStillFloor(arranged, roomDoors, runSeed);
            }

            foreach (Room room in rooms.Values)
            {
                RoomId id = ToRoomId(room.Coord);
                for (int edgeIndex = 0; edgeIndex < 6; edgeIndex++)
                {
                    GetHexEdge(room.Center, edgeIndex, out Vector3 a, out Vector3 b, out Vector3 normal);
                    Vector3 midpoint = (a + b) * 0.5f;
                    Vector2Int edgeKey = new Vector2Int(
                        Mathf.RoundToInt(midpoint.x * 10f),
                        Mathf.RoundToInt(midpoint.z * 10f)
                    );

                    RoomEdge roomEdge = new RoomEdge();
                    room.Edges[edgeIndex] = roomEdge;

                    if (roomDoors[id, edgeIndex] == EdgeDoorKind.Exit)
                    {
                        roomEdge.IsExit = true;
                        Quaternion exitRot = Quaternion.LookRotation(normal, Vector3.up);
                        Material wallMatToUse = (WallMaterials != null && WallMaterials.Length > 0) ? WallMaterials[0] : wallMaterial;
                        ExitGate.Create(midpoint, exitRot, room, room.transform, wallMatToUse, exitMaterial);
                        CreateMapWall(midpoint, new Vector3(DoorWidth, MapWallHeight, WallThickness), exitMaterial, exitRot, room.transform);
                        CreateDoorHeaderLightBar(midpoint, normal, exitRot, ArchetypeOf(id), ArchetypeOf(id), false, room.transform);
                        continue;
                    }

                    if (megaChambers.TryGetValue(id, out MegaChamberRoomInfo megaInfo)
                        && (megaInfo.OpenEdgeMask & (1 << edgeIndex)) != 0)
                    {
                        // Merged Mega Chamber open edge: remove wall, plug, and door frame completely so both hex rooms form one 26m hall.
                        continue;
                    }

                    ResolvedEdge resolved = arranged.Edges(id)[edgeIndex];
                    bool isBreached = breachedDoorEdges.Contains(edgeKey) && resolved.State == EdgeState.Open;
                    bool hasRoomAcross = resolved.Across.HasValue;
                    Vector3 direction = (b - a).normalized;

                    // Where two rooms meet each owns a half-thickness wall on its own side. With nothing across, a floor that stays still
                    // keeps one whole wall; a floor that moves uses halves too, since the edge may come to face a room.
                    bool halves = hasRoomAcross || Reconfigures;
                    float thickness = halves ? WallThickness * 0.5f : WallThickness;
                    float inset = halves ? WallThickness * 0.25f : 0f;
                    bool isPerimeter = !hasRoomAcross;
                    float gap = isBreached
                        // Breached doorway: the door frame has been ripped out of the wall and fell to the ground.
                        // The wall has an octagonal void matching the outer profile of the frame (outer width 3.6m).
                        ? 1.8f
                        // Normal doorway with bunker doorway frame and door leaves. The clear opening is DoorWidth between the post faces,
                        // so the wall stops at the posts' outer faces.
                        : DoorWidth * 0.5f + DoorPostWidth;

                    roomEdge.WallLeft = BuildOwnedWall(a, midpoint - direction * gap, normal, room, thickness, inset, isPerimeter, false, out _);
                    roomEdge.WallRight = BuildOwnedWall(midpoint + direction * gap, b, normal, room, thickness, inset, isPerimeter, false, out _);
                    if (!isBreached && Reconfigures)
                    {
                        // Two halves that slide into the walls beside the opening and back (D-081), a centimetre thinner than the wall
                        // pieces they hide in.
                        GameObject plugRoot = new GameObject("Plug");
                        plugRoot.transform.SetParent(room.transform, false);
                        // The room's sign is on the left one, as it is on the whole plug of a floor that stays (the only walls that carry one); RoomEdgePanels shows it only while shut.
                        GameObject leftHalf = BuildOwnedWall(midpoint - direction * gap, midpoint, normal, room, thickness - 0.01f, inset, isPerimeter, true, out GameObject leftMap);
                        GameObject rightHalf = BuildOwnedWall(midpoint, midpoint + direction * gap, normal, room, thickness - 0.01f, inset, isPerimeter, false, out GameObject rightMap);
                        leftMap.transform.SetParent(leftHalf.transform, true);
                        rightMap.transform.SetParent(rightHalf.transform, true);
                        roomEdge.Plug = plugRoot;
                        roomEdge.Panels = RoomEdgePanels.Create(plugRoot, leftHalf, rightHalf, direction, gap);
                    }
                    else if (!isBreached)
                    {
                        roomEdge.Plug = BuildOwnedWall(midpoint - direction * gap, midpoint + direction * gap, normal, room, thickness, inset, isPerimeter, true, out GameObject plugMap);
                        roomEdge.PlugMap = plugMap;
                    }

                    EdgeDoorKind kind = roomDoors[id, edgeIndex];
                    if (isBreached)
                    {
                        // The two rooms share this edge, and there is one frame to fall: the first of them builds it.
                        if (!builtEdges.Contains(edgeKey))
                        {
                            BuildBreachedOctagonalOpening(midpoint, direction, normal, room.transform);
                            CreateFallenDoorFrame(midpoint, direction, normal, room.transform);
                            RoomArchetypeId myArch = ArchetypeOf(id);
                            RoomArchetypeId acrossArch = resolved.Across.HasValue ? ArchetypeOf(resolved.Across.Value) : myArch;
                            CreateDoorHeaderLightBar(midpoint, normal, Quaternion.LookRotation(normal, Vector3.up), myArch, acrossArch, hasRoomAcross, room.transform);
                        }
                    }
                    else if (kind != EdgeDoorKind.None)
                    {
                        RoomId across = resolved.Across ?? id;
                        RoomArchetypeId myArch = ArchetypeOf(id);
                        RoomArchetypeId acrossArch = resolved.Across.HasValue ? ArchetypeOf(resolved.Across.Value) : myArch;
                        roomEdge.FrameParts.AddRange(BuildHexDoorFrame(midpoint, direction, normal, room.transform, myArch, acrossArch, hasRoomAcross));
                        roomEdge.Door = CreateEdgeDoor(kind, id, across, midpoint, direction, normal, room.transform, rng);
                        roomEdge.Door.Edge = roomEdge;
                        if (roomDoors.StuckOpen(id, edgeIndex))
                        {
                            roomEdge.Door.SetStuckOpenNow();
                        }
                    }

                    builtEdges.Add(edgeKey);
                }
            }

            ApplyEdgeStates();

            // A turnstile that is down from the start of the floor lies where it fell, before props and navigation are made.
            foreach (Room room in rooms.Values)
            {
                RoomId id = ToRoomId(room.Coord);
                for (int edgeIndex = 0; edgeIndex < 6; edgeIndex++)
                {
                    RoomEdge edge = room.Edges[edgeIndex];
                    if (edge != null && edge.DoorShown && roomDoors[id, edgeIndex] == EdgeDoorKind.Hole)
                    {
                        edge.Door.LayDown();
                    }
                }
            }
        }

        /// <summary>Of two neighbouring rooms the one whose door the edge between them uses now.</summary>
        private RoomId HostOfEdge(RoomId a, RoomId b)
        {
            int edge = HexCell.Of(a).EdgeToward(HexCell.Of(b));
            return arranged.Edges(a)[edge].HostsDoor ? a : b;
        }

        /// <summary>Sets every edge to what the layout says, a floor being built: walls on, openings open, doors facing nothing locked (see <see cref="RoomEdgeApplier"/>).</summary>
        private void ApplyEdgeStates()
        {
            roomMap.EdgeDoorBuilder = BuildDoorOnEdge;
            RoomEdgeApplier.Refresh(roomMap, true);
        }

        /// <summary>
        /// Builds a door of <paramref name="kind"/> on a room's own edge as the room stands now (it may be turned): the frame too if the
        /// edge has none, and a door already there is replaced. Used when a repair has to open a way.
        /// </summary>
        private RoomEdge BuildDoorOnEdge(Room room, int e, EdgeDoorKind kind)
        {
            RoomEdge edge = room.Edges[e];
            GetHexEdge(Vector3.zero, e, out Vector3 a, out Vector3 b, out Vector3 localNormal);
            Transform t = room.transform;
            Vector3 midpoint = t.TransformPoint((a + b) * 0.5f);
            Vector3 direction = t.TransformDirection((b - a).normalized);
            Vector3 normal = t.TransformDirection(localNormal);
            RoomId id = ToRoomId(room.Coord);
            // A repair builds only on an edge with no door, so there is none to replace; the frame is new too.
            RoomArchetypeId myArch = ArchetypeOf(id);
            edge.FrameParts.AddRange(BuildHexDoorFrame(midpoint, direction, normal, t, myArch, myArch, true));

            if (roomDoors[id, e] != kind)
            {
                roomDoors[id, e] = kind;
            }

            edge.Door = CreateEdgeDoor(kind, id, id, midpoint, direction, normal, t, new SeededRandom(runSeed));
            edge.Door.Edge = edge;
            edge.DoorBuiltLater = true;
            if (room.Platform != null)
            {
                edge.Door.RideOn(room.Platform.Body);
            }

            return edge;
        }

        private Door CreateEdgeDoor(EdgeDoorKind kind, RoomId a, RoomId b, Vector3 midpoint, Vector3 direction, Vector3 normal, Transform parent, IRandom rng)
        {
            GameObject doorObject;
            Door door;
            switch (kind)
            {
                case EdgeDoorKind.Turnstile:
                case EdgeDoorKind.Hole:
                    // A hole is a turnstile that has fallen: it is built whole and laid down once the edges are set (LayDown).
                    doorObject = new GameObject("Turnstile_" + a + "_" + b);
                    doorObject.transform.SetParent(parent, true);
                    door = doorObject.AddComponent<Door>();
                    // The turnstile's frame has the entry side (room A) at local -Z and its own tangent: forward is the way in.
                    door.Floors = roomMap.FloorColliders;
                    // A floor that moves rooms drops its turnstiles: the frame lies on its back, so its header is shallow enough to step over (D-081).
                    door.BuildTurnstile(doorDefinition, a, b, midpoint, Vector3.Cross(Vector3.up, normal), normal, WallHeight, roomMap.NoiseLog,
                        Reconfigures ? 0.3f : 0.6f);
                    break;
                case EdgeDoorKind.Rollup:
                    doorObject = new GameObject("RollupGrate_" + a + "_" + b);
                    doorObject.transform.SetParent(parent, true);
                    door = doorObject.AddComponent<Door>();
                    door.BuildRollupGrate(doorDefinition, a, b, midpoint, direction, normal, WallHeight, roomMap.NoiseLog);
                    break;
                case EdgeDoorKind.Bulkhead:
                {
                    int currentFloor = floorNumber;
                    bool requiresFuse = (currentFloor >= 2) && (rng.NextInt(2) == 1);
                    PickupType keyType = (currentFloor >= 2 && rng.NextInt(2) == 1) ? PickupType.RedKeycard : PickupType.BlueKeycard;
                    doorObject = new GameObject("Bulkhead_" + a + "_" + b);
                    doorObject.transform.SetParent(parent, true);
                    door = doorObject.AddComponent<Door>();
                    door.BuildBulkheadDoor(doorDefinition, a, b, midpoint, direction, normal, WallHeight, roomMap.NoiseLog, keyType, requiresFuse);
                    break;
                }
                default:
                    doorObject = new GameObject("Door_" + a + "_" + b);
                    doorObject.transform.SetParent(parent, true);
                    door = doorObject.AddComponent<Door>();
                    door.Floors = roomMap.FloorColliders;
                    door.Build(doorDefinition, a, b, midpoint, direction, normal, WallHeight, doorLeafMaterial, roomMap.NoiseLog);
                    break;
            }

            door.Map = roomMap;
            door.gameObject.AddComponent<AbyssDraft>();
            return door;
        }

        private void RegisterAllDoorBodies()
        {
            List<IDoorBody> bodies = new List<IDoorBody>();
            GrayboxGame current = FindObjectOfType<GrayboxGame>();
            if (current != null)
            {
                foreach (PlayerRig rig in current.Players)
                {
                    if (rig != null && rig.Controller != null)
                    {
                        bodies.Add(rig.Controller);
                    }
                }

                if (current.AiCompanion != null && current.AiCompanion.Controller != null
                    && (current.CompanionBrain == null || current.CompanionBrain.CompanionActive))
                {
                    bodies.Add(current.AiCompanion.Controller);
                }

                if (current.Onis != null && current.Onis.Count > 0)
                {
                    foreach (OniController oni in current.Onis)
                    {
                        if (oni != null)
                        {
                            bodies.Add(oni);
                        }
                    }
                }
                else
                {
                    foreach (OniController oni in FindObjectsOfType<OniController>())
                    {
                        if (oni != null)
                        {
                            bodies.Add(oni);
                        }
                    }
                }
            }

            RegisterDoorBodies(bodies);
        }

        private void RegisterDoorBodies(IEnumerable<IDoorBody> bodies)
        {
            List<IDoorBody> list = new List<IDoorBody>(bodies);
            roomMap.SetDoorBodies(list);
        }

        /// <summary>
        /// One piece of wall along an edge from <paramref name="a"/> to <paramref name="b"/>, owned by <paramref name="owner"/>.
        /// <paramref name="outward"/> points out of the owner's room; the piece is <paramref name="thickness"/> thick and pulled
        /// <paramref name="inset"/> back into its room (the two halves of a shared wall meet on the edge line).
        /// </summary>
        private GameObject BuildOwnedWall(Vector3 a, Vector3 b, Vector3 outward, Room owner, float thickness, float inset, bool isPerimeter, bool spawnDecal, out GameObject mapCopy)
        {
            GameObject wall = BuildHexWallSegment(a, b, outward, owner, thickness, inset, out mapCopy);
            if (wall == null)
            {
                return null;
            }

            // outward points out of the owner's room, so -outward points inward into it.
            WallVisualApplier.ApplyWallMaterialAndDecal(
                wall,
                isPerimeter,
                owner.Coord.y,
                owner.Coord.x,
                -outward,
                spawnDecal,
                WallMaterials,
                SectorDecalMaterials);
            return wall;
        }

        private GameObject BuildHexWallSegment(Vector3 a, Vector3 b, Vector3 outward, Room owner, float thickness, float inset, out GameObject mapCopy)
        {
            mapCopy = null;
            float length = Vector3.Distance(a, b);
            if (length <= 0.05f)
            {
                return null;
            }

            Vector3 centre = (a + b) * 0.5f - outward * inset;
            GameObject wall = CreateCube(
                "Wall",
                centre + Vector3.up * (WallHeight * 0.5f),
                new Vector3(length, WallHeight, thickness),
                wallMaterial,
                owner.transform
            );
            wall.transform.rotation = Quaternion.LookRotation(outward, Vector3.up);
            wall.layer = GrayboxLayers.TallWall;
            wall.AddComponent<SoftObstacleCollider>();
            mapCopy = CreateMapWall(centre, new Vector3(length, MapWallHeight, thickness), wallMaterial, wall.transform.rotation, owner.transform);
            return wall;
        }

        /// <summary>A knee-high copy of a wall with no collider: the map camera draws this instead of the tall wall.</summary>
        private GameObject CreateMapWall(Vector3 groundPosition, Vector3 size, Material material, Quaternion rotation, Transform parent)
        {
            GameObject low = CreateCube("MapWall", groundPosition + Vector3.up * (size.y * 0.5f), size, material, parent);
            low.transform.rotation = rotation;
            low.layer = GrayboxLayers.MapWall;
            Destroy(low.GetComponent<Collider>());
            return low;
        }

        /// <summary>The frame of a doorway: model, two posts, the beam and their map copies, all directly under <paramref name="parent"/>. Returns them so a room's edge can switch them.</summary>
        private RoomArchetypeId ArchetypeOf(RoomId id)
        {
            return plannedArchetypes.TryGetValue(id, out RoomArchetypeAssignment a) ? a.Archetype : RoomArchetypeId.Utility;
        }

        private List<GameObject> BuildHexDoorFrame(
            Vector3 midpoint,
            Vector3 direction,
            Vector3 normal,
            Transform parent,
            RoomArchetypeId myArchetype = RoomArchetypeId.Utility,
            RoomArchetypeId acrossArchetype = RoomArchetypeId.Utility,
            bool doubleSided = true)
        {
            List<GameObject> parts = new List<GameObject>();
            Quaternion rotation = Quaternion.LookRotation(normal, Vector3.up);
            // Post centres: the inner face is at DoorWidth / 2 from the midpoint, the outer face one post thickness further.
            float gapHalf = DoorWidth * 0.5f + DoorPostWidth * 0.5f;

            if (BunkerDoorFrameModel != null)
            {
                GameObject visualFrame = Instantiate(BunkerDoorFrameModel, midpoint, rotation, parent);
                visualFrame.name = "BunkerDoorFrame";
                parts.Add(visualFrame);
                visualFrame.layer = GrayboxLayers.TallWall;
                foreach (Transform t in visualFrame.GetComponentsInChildren<Transform>(true))
                {
                    t.gameObject.layer = GrayboxLayers.TallWall;
                }
                foreach (Renderer r in visualFrame.GetComponentsInChildren<Renderer>(true))
                {
                    if (BunkerDoorFrameMaterial != null)
                    {
                        r.sharedMaterial = BunkerDoorFrameMaterial;
                    }
                }

                // The frame mesh is for the eye only (D-061): the posts and the beam below are what stop bodies and rays.
                foreach (Collider c in visualFrame.GetComponentsInChildren<Collider>(true))
                {
                    Destroy(c);
                }
            }

            GameObject leftPost = CreateCube(
                "DoorPost",
                midpoint - direction * gapHalf + Vector3.up * (WallHeight * 0.5f),
                new Vector3(DoorPostWidth, WallHeight, 0.75f),
                doorMaterial,
                parent
            );
            parts.Add(leftPost);
            leftPost.transform.rotation = rotation;
            leftPost.layer = GrayboxLayers.TallWall;
            if (BunkerDoorFrameModel != null)
            {
                Renderer r = leftPost.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
            }
            parts.Add(CreateMapWall(midpoint - direction * gapHalf, new Vector3(DoorPostWidth, MapWallHeight, 0.75f), doorMaterial, rotation, parent));

            GameObject rightPost = CreateCube(
                "DoorPost",
                midpoint + direction * gapHalf + Vector3.up * (WallHeight * 0.5f),
                new Vector3(DoorPostWidth, WallHeight, 0.75f),
                doorMaterial,
                parent
            );
            parts.Add(rightPost);
            rightPost.transform.rotation = rotation;
            rightPost.layer = GrayboxLayers.TallWall;
            if (BunkerDoorFrameModel != null)
            {
                Renderer r = rightPost.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
            }
            parts.Add(CreateMapWall(midpoint + direction * gapHalf, new Vector3(DoorPostWidth, MapWallHeight, 0.75f), doorMaterial, rotation, parent));

            GameObject beam = CreateCube(
                "DoorBeam",
                midpoint + Vector3.up * (WallHeight - 0.15f),
                new Vector3(DoorWidth + 2f * DoorPostWidth, 0.3f, 0.75f),
                doorMaterial,
                parent
            );
            parts.Add(beam);
            beam.transform.rotation = rotation;
            beam.layer = GrayboxLayers.TallWall;
            if (BunkerDoorFrameModel != null)
            {
                Renderer r = beam.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
            }

            // Double-sided themed overhead door-frame light bar (faces both rooms in each room's own archetype color)
            GameObject headerLight = CreateDoorHeaderLightBar(midpoint, normal, rotation, myArchetype, acrossArchetype, doubleSided, parent);
            if (headerLight != null)
            {
                parts.Add(headerLight);
            }

            return parts;
        }

        private static readonly Dictionary<RoomArchetypeId, Material> doorHeaderLightMats = new Dictionary<RoomArchetypeId, Material>();
        private static Material doorHeaderHoodMat;

        private static Color DoorLightColorFor(RoomArchetypeId archetype)
        {
            switch (archetype)
            {
                case RoomArchetypeId.SubterraneanChapel:
                    return new Color(1.00f, 0.42f, 0.14f); // Warm candle-amber / crimson-gold
                case RoomArchetypeId.QuarantineWard:
                    return new Color(0.38f, 0.96f, 0.56f); // Bio-clinical pale mint-green
                case RoomArchetypeId.SubterraneanLavatory:
                    return new Color(0.24f, 0.94f, 0.86f); // Damp fluorescent cyan-teal
                case RoomArchetypeId.Observatory:
                    return new Color(0.22f, 0.98f, 0.66f); // 1965 CRT phosphor emerald
                case RoomArchetypeId.BlackoutSubstation:
                    return new Color(1.00f, 0.18f, 0.12f); // High-voltage emergency crimson
                case RoomArchetypeId.FloodedPump:
                    return new Color(0.22f, 0.68f, 1.00f); // Deep marine steel-blue
                case RoomArchetypeId.DrillingTunnel:
                    return new Color(1.00f, 0.60f, 0.16f); // Mining sodium-orange worklight
                case RoomArchetypeId.VentilationAtrium:
                    return new Color(0.60f, 0.84f, 1.00f); // Cold skylight ice-blue
                case RoomArchetypeId.CagedInspection:
                    return new Color(1.00f, 0.78f, 0.22f); // Caution amber-yellow
                default:
                    return new Color(0.48f, 0.82f, 0.98f); // Cold tungsten-cyan industrial corridor
            }
        }

        private static GameObject CreateDoorHeaderLightBar(
            Vector3 midpoint,
            Vector3 normal,
            Quaternion rotation,
            RoomArchetypeId myArchetype,
            RoomArchetypeId acrossArchetype,
            bool doubleSided,
            Transform parent)
        {
            Vector3 inward = parent != null ? (parent.position - midpoint) : -normal;
            inward.y = 0f;
            inward = inward.sqrMagnitude > 0.001f ? inward.normalized : -normal;

            var holder = new GameObject("DoorwayVestibules");
            holder.layer = GrayboxLayers.TallWall;
            holder.transform.SetParent(parent, false);
            holder.transform.position = midpoint;
            holder.transform.rotation = Quaternion.identity;

            // Each doorway lamp previews the DESTINATION room's archetype color (acrossArchetype) so standing
            // in any room immediately reveals what kind of room lies behind each door (critical with no overhead map).
            RoomArchetypeId sideAColor = doubleSided ? acrossArchetype : myArchetype;
            RoomArchetypeId sideBColor = myArchetype;
            DoorwayVestibule.Attach(holder.transform, midpoint, inward, sideAColor, isLockedOrClosed: false);
            if (doubleSided)
            {
                DoorwayVestibule.Attach(holder.transform, midpoint, -inward, sideBColor, isLockedOrClosed: false);
            }

            return holder;
        }

        private void BuildBreachedOctagonalOpening(Vector3 midpoint, Vector3 direction, Vector3 normal, Transform parent)
        {
            Quaternion rotation = Quaternion.LookRotation(normal, Vector3.up);

            if (BreachedWallOpeningModel != null)
            {
                GameObject opening = Instantiate(BreachedWallOpeningModel, midpoint, rotation, parent);
                opening.name = "BreachedWallOpening";
                opening.layer = GrayboxLayers.TallWall;
                foreach (Transform t in opening.GetComponentsInChildren<Transform>(true))
                {
                    t.gameObject.layer = GrayboxLayers.TallWall;
                }
                foreach (Renderer r in opening.GetComponentsInChildren<Renderer>(true))
                {
                    if (BunkerDoorFrameMaterial != null)
                    {
                        r.sharedMaterial = BunkerDoorFrameMaterial;
                    }
                    if (r.GetComponent<Collider>() == null)
                    {
                        r.gameObject.AddComponent<MeshCollider>();
                    }
                }
            }

            // Colliders for the 4 corner chamfers of the octagonal void
            float cornerSize = 0.55f;
            float cornerX = 1.8f - cornerSize * 0.5f;
            float topY = WallHeight - cornerSize * 0.5f;
            float botY = cornerSize * 0.5f;

            CreateChamferCollider("BreachedCorner_TL", midpoint - direction * cornerX + Vector3.up * topY, new Vector3(cornerSize, cornerSize, WallThickness), rotation, parent);
            CreateChamferCollider("BreachedCorner_TR", midpoint + direction * cornerX + Vector3.up * topY, new Vector3(cornerSize, cornerSize, WallThickness), rotation, parent);
            CreateChamferCollider("BreachedCorner_BL", midpoint - direction * cornerX + Vector3.up * botY, new Vector3(cornerSize, cornerSize, WallThickness), rotation, parent);
            CreateChamferCollider("BreachedCorner_BR", midpoint + direction * cornerX + Vector3.up * botY, new Vector3(cornerSize, cornerSize, WallThickness), rotation, parent);

            // Minimap indication: show breach opening on the map camera
            CreateMapWall(midpoint - direction * 1.525f, new Vector3(cornerSize, MapWallHeight, WallThickness), doorMaterial, rotation, parent);
            CreateMapWall(midpoint + direction * 1.525f, new Vector3(cornerSize, MapWallHeight, WallThickness), doorMaterial, rotation, parent);
        }

        private void CreateChamferCollider(string name, Vector3 worldPosition, Vector3 size, Quaternion rotation, Transform parent)
        {
            GameObject colObj = CreateCube(name, worldPosition, size, doorMaterial, parent);
            colObj.transform.rotation = rotation;
            colObj.layer = GrayboxLayers.TallWall;
            Renderer r = colObj.GetComponent<Renderer>();
            if (r != null) r.enabled = false;
        }

        private void CreateFallenDoorFrame(Vector3 midpoint, Vector3 direction, Vector3 normal, Transform parent)
        {
            if (BunkerDoorFrameModel == null)
            {
                return;
            }

            // Fallen door frame lies flat on the floor in front of the breached doorway,
            // shifted slightly along direction so the center walking path remains unobstructed for navigation.
            Vector3 fallenPos = midpoint + normal * 1.8f + direction * 1.3f + Vector3.up * 0.16f;
            Quaternion fallenRot = Quaternion.LookRotation(normal, Vector3.up) * Quaternion.Euler(90f, 15f, 0f);

            GameObject fallen = Instantiate(BunkerDoorFrameModel, fallenPos, fallenRot, parent);
            fallen.name = "FallenDoorFrame";
            fallen.layer = GrayboxLayers.TallWall;
            // Scale local Z (the 0.8m thickness) so the frame lies low on the ground (0.336m thick)
            fallen.transform.localScale = new Vector3(1f, 1f, 0.42f);
            foreach (Transform t in fallen.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = GrayboxLayers.TallWall;
            }
            foreach (Renderer r in fallen.GetComponentsInChildren<Renderer>(true))
            {
                if (BunkerDoorFrameMaterial != null)
                {
                    r.sharedMaterial = BunkerDoorFrameMaterial;
                }
            }

            // The frame's own shape is what bodies stand and step on (D-061): a mesh collider (static, so it may be
            // concave), so the hollow of the frame is floor and the bars are 0.33 m kerbs a stride steps onto. One box over
            // the whole frame had people walk on air over the hollow.
            foreach (Renderer r in fallen.GetComponentsInChildren<Renderer>(true))
            {
                if (r.GetComponent<Collider>() == null)
                {
                    r.gameObject.AddComponent<MeshCollider>();
                }
            }
        }

        private GrayboxGame CreateGame()
        {
            GameObject gameObject = new GameObject("Game");
            GrayboxGame game = gameObject.AddComponent<GrayboxGame>();
            game.Bootstrap = this;
            game.Run = new RunState(runSeed);
            game.Run.StartAtFloor(StartFloor);
            game.Run.SetDifficulty(StartDifficulty);
            game.Map = roomMap;
            game.Air = gameObject.AddComponent<SmokeAir>();
            game.Air.Build(roomMap);
            game.SpawnPosition = rooms[SpawnCoord].Center + Vector3.up * 0.1f;
            game.MazeBounds = mazeBounds;
            game.Preview = MapView.Create("PreviewMap", new Rect(0f, 0f, 1f, 1f), mazeBounds, false);
            game.Preview.ApplyIntel(game.Run != null ? game.Run.Intel : default);
            var mapFx = game.Preview.gameObject.AddComponent<RetroIndustrialCameraEffect>();
            mapFx.Profile = CrtProfile.Degraded;
            mapFx.ApplyProfile();

            GameObject menuCamObj = new GameObject("MenuCamera");
            Camera menuCam = menuCamObj.AddComponent<Camera>();
            menuCam.clearFlags = CameraClearFlags.SolidColor;
            menuCam.backgroundColor = RenderSettings.fogColor;
            menuCam.cullingMask = ~(1 << GrayboxLayers.MapWall);
            menuCam.allowHDR = true;
            menuCam.fieldOfView = 64f;
            menuCam.nearClipPlane = 0.08f;
            menuCam.farClipPlane = 120f;
            menuCam.depth = -10;
            menuCam.enabled = false;
            var menuFx = menuCamObj.AddComponent<RetroIndustrialCameraEffect>();
            menuFx.Profile = CrtProfile.Full;
            game.MenuCamera = menuCam;

            CrtScreenDirector director = gameObject.AddComponent<CrtScreenDirector>();
            director.Game = game;
            director.MenuCamera = menuCam;
            director.Preview = game.Preview;

            gameObject.AddComponent<CharacterContacts>();

            game.BuildMatch = CreateMatch;

            GrayboxHUD hud = gameObject.AddComponent<GrayboxHUD>();
            hud.Game = game;
            MatchController match = gameObject.AddComponent<MatchController>();
            match.Game = game;
            return game;
        }

        /// <summary>Builds the players and onis once the player count is known.</summary>
        private void CreateMatch(int count)
        {
            GrayboxGame game = FindObjectOfType<GrayboxGame>();
            Vector3 center = game.SpawnPosition;

            for (int i = 0; i < count; i++)
            {
                Vector3 spawn = count == 1 ? center : center + Vector3.right * ((i == 0 ? -1f : 1f) * SpawnSpread);
                game.Players.Add(CreatePlayer(i, count, spawn));
            }

            PlayerRig first = game.Players[0];
            game.Player = first.Controller;
            game.Health = first.Health;
            game.Pressure = first.Pressure;
            game.Stamina = first.Stamina;

            if (count == 1 && AiCompanionEnabled)
            {
                game.AiCompanion = CreateAiCompanion(game, center);
                game.CompanionBrain = game.AiCompanion != null ? game.AiCompanion.GetComponent<AiSurvivorCompanion>() : null;
            }

            game.SyncOniTargets();
            CreateOnis();
            BuildEcologyDirector(game);
            RegisterAllDoorBodies();
        }

        private void BuildEcologyDirector(GrayboxGame game)
        {
            if (game == null)
            {
                return;
            }

            EcologyFloorDirector director = game.GetComponent<EcologyFloorDirector>();
            if (!EcologyEnabled)
            {
                if (director != null)
                {
                    director.ClearAgents();
                }
                return;
            }

            if (director == null)
            {
                director = game.gameObject.AddComponent<EcologyFloorDirector>();
            }

            RoomId spawnRoom = ToRoomId(SpawnCoord);
            RoomId chapelRoom = spawnRoom;
            RoomId quarantineRoom = spawnRoom;
            foreach (KeyValuePair<RoomId, RoomArchetypeAssignment> kvp in plannedArchetypes)
            {
                if (kvp.Value.Archetype == RoomArchetypeId.SubterraneanChapel)
                {
                    chapelRoom = kvp.Key;
                }
                else if (kvp.Value.Archetype == RoomArchetypeId.QuarantineWard)
                {
                    quarantineRoom = kvp.Key;
                }
            }

            director.BuildForFloor(floorNumber, roomMap, spawnRoom, chapelRoom, quarantineRoom, game, runSeed);
        }

        private PlayerRig CreatePlayer(int index, int count, Vector3 spawn)
        {
            GameObject player = new GameObject(index == 0 ? "Player" : "Player" + (index + 1));
            player.tag = "Player";
            player.transform.position = spawn;

            if (index == 0)
            {
                player.AddComponent<GrayboxAudio>();
            }

            PlayerPeek peek = player.AddComponent<PlayerPeek>();
            peek.Map = roomMap;
            player.AddComponent<PlayerLean>();
            PlayerRig rig = player.AddComponent<PlayerRig>();
            GrayboxGame gameInstance = GrayboxGame.Instance ?? FindObjectOfType<GrayboxGame>();
            if (rig.Inventory != null)
            {
                rig.Inventory.HasBackpack = (gameInstance != null && gameInstance.Run != null && gameInstance.Run.HasTacticalBackpack);
            }
            PlayerController controller = player.AddComponent<PlayerController>();
            PlayerHealth health = player.AddComponent<PlayerHealth>();
            PlayerPressure pressure = player.AddComponent<PlayerPressure>();
            if (index > 0)
            {
                controller.InputSource = new PadSlotInput();
            }
            else if (count == 1)
            {
                controller.InputSource = new KeyboardMouseInput { AllowGamepad = true };
            }

            // The camera sits under a pivot at the feet: the controller owns the camera's local pose, the head bob owns the pivot's.
            GameObject cameraPivot = new GameObject("PlayerCameraPivot");
            cameraPivot.transform.SetParent(player.transform, false);
            GameObject cameraObject = new GameObject("PlayerCamera");
            cameraObject.transform.SetParent(cameraPivot.transform, false);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 72f;
            camera.allowHDR = true;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 200f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.015f, 0.018f, 0.03f);
            camera.depth = index;
            camera.rect = SplitScreen.ViewportFor(index, count);
            if (index == 0)
            {
                cameraObject.AddComponent<AudioListener>();
            }

            camera.cullingMask &= ~(1 << GrayboxLayers.MapWall);
            // Hands and the throw arc sit on per-player viewmodel layers that only their own near camera draws.
            camera.cullingMask &= ~((1 << GrayboxLayers.FirstViewmodel) | (1 << (GrayboxLayers.FirstViewmodel + 1)));
            bool useBody = BodiesEnabled && PlayerBodyModel != null && PlayerBodyController != null;
            if (useBody)
            {
                // Each camera draws only its own player's headless body; the whole bodies on the marker layers are for the others.
                camera.cullingMask &= ~((1 << GrayboxLayers.SelfBody) | (1 << (GrayboxLayers.SelfBody + 1)));
                camera.cullingMask |= 1 << (GrayboxLayers.SelfBody + index);
                // Own forearms and held items belong to the hands camera; the arms others see are drawn from their own layer.
                camera.cullingMask &= ~((1 << GrayboxLayers.SelfHands) | (1 << (GrayboxLayers.SelfHands + 1)) | (1 << (GrayboxLayers.OthersArms + index)));
            }

            controller.Cam = camera;
            controller.ApplyBody();
            PlayerCameraBob bob = player.AddComponent<PlayerCameraBob>();
            bob.Pivot = cameraPivot.transform;

            rig.Id = index;
            rig.Controller = controller;
            rig.Health = health;
            rig.Pressure = pressure;
            rig.Stamina = player.GetComponent<PlayerStamina>();
            rig.Peek = peek;
            rig.Grab = player.AddComponent<PlayerGrab>();
            rig.Readout = player.AddComponent<StatusDisplay>();
            rig.Camera = camera;
            rig.Viewmodel = ViewmodelCamera.Create(camera, index);
            if (useBody)
            {
                GameObject bodyModel = PlayerBodyModel;
                Material clothes = index == 0 ? PlayerBodyMaterialP1 : PlayerBodyMaterialP2;
                if (index == 1)
                {
                    EcologyCharacterCatalog charCat = EcologyCharacterCatalog.Load();
                    if (charCat != null && charCat.FemaleSurvivor_v1 != null)
                    {
                        bodyModel = charCat.FemaleSurvivor_v1;
                        clothes = null;
                    }
                }
                rig.BodyView = PlayerBodyView.Create(rig, bodyModel, PlayerBodyController, clothes, count > 1);
            }

            CrtScreen tube = new CrtScreen();
            RetroIndustrialCameraEffect postProcess = cameraObject.AddComponent<RetroIndustrialCameraEffect>();
            postProcess.Screen = tube;
            postProcess.TicksScreen = true;
            postProcess.Setup(rig);
            rig.PostProcess = postProcess;
            // The hands are painted into the main camera's frame before the effect, so they get the same CRT look.
            postProcess.Overlay = rig.Viewmodel.Camera;
            postProcess.HandsOverlay = rig.Viewmodel.HandsCamera;
            rig.Screen = tube;
            rig.Map = roomMap;
            rig.Spawn = spawn;

            if (count > 1)
            {
                rig.Body = useBody ? rig.BodyView.gameObject : CreatePlayerBody(controller, index);
                camera.cullingMask &= ~(1 << (FirstBodyLayer + index));

                // Out or escaped players get the map (or the teammate's eyes) in their own half of the screen.
                Rect half = SplitScreen.ViewportFor(index, count);
                rig.GodView = MapView.Create("GodView" + (index + 1), half, mazeBounds, true);
                GameObject spectate = new GameObject("SpectateCamera" + (index + 1));
                Camera spectateCamera = spectate.AddComponent<Camera>();
                spectateCamera.nearClipPlane = 0.05f;
                spectateCamera.farClipPlane = 200f;
                spectateCamera.clearFlags = CameraClearFlags.SolidColor;
                spectateCamera.backgroundColor = camera.backgroundColor;
                spectateCamera.cullingMask = camera.cullingMask;
                if (useBody)
                {
                    // Through the teammate's eyes: the headless body they see, not their own head around the lens, and not this player's own.
                    int mate = 1 - index;
                    spectateCamera.cullingMask &= ~((1 << (GrayboxLayers.SelfBody + index)) | (1 << (FirstBodyLayer + mate)));
                    spectateCamera.cullingMask |= 1 << (GrayboxLayers.SelfBody + mate);
                }
                spectateCamera.depth = 6;
                spectateCamera.rect = half;
                spectateCamera.enabled = false;
                rig.SpectateCamera = spectateCamera;
                var spectatePost = spectate.AddComponent<RetroIndustrialCameraEffect>();
                spectatePost.Screen = tube;
                spectatePost.TicksScreen = false;
                spectatePost.Setup(rig);
            }

            return rig;
        }

        /// <summary>
        /// Spawns a real <see cref="PlayerRig"/> driven by <see cref="AiSurvivorCompanion"/> + <see cref="AiSurvivorInputSource"/>
        /// for third-person observation in single-player mode. Uses Id=1 so <see cref="PlayerBodyView"/> puts third-person body/head/arms
        /// on layers visible to Player 1's camera while keeping the companion's own camera, AudioListener, viewmodel, and post-process disabled.
        /// </summary>
        private PlayerRig CreateAiCompanion(GrayboxGame game, Vector3 playerSpawn)
        {
            // Spawn front-left of P1 inside the hex spawn room (clear of cooling tower at corner 1 and gas cylinder at corner 0).
            Vector3 spawn = playerSpawn + new Vector3(-2.6f, 0f, 1.6f);
            GameObject companionObj = new GameObject("AiCompanion");
            companionObj.tag = "Player";
            companionObj.transform.position = spawn;

            PlayerPeek peek = companionObj.AddComponent<PlayerPeek>();
            peek.Map = roomMap;
            companionObj.AddComponent<PlayerLean>();
            PlayerRig rig = companionObj.AddComponent<PlayerRig>();
            rig.IsAiCompanion = true;
            rig.Id = 1;

            PlayerController controller = companionObj.AddComponent<PlayerController>();
            PlayerHealth health = companionObj.AddComponent<PlayerHealth>();
            PlayerPressure pressure = companionObj.AddComponent<PlayerPressure>();
            AiSurvivorInputSource aiInput = new AiSurvivorInputSource();
            controller.InputSource = aiInput;

            // Keep a disabled Camera under PlayerCameraPivot so PlayerController and PlayerBodyView head/pitch alignment work identically to a human player.
            GameObject cameraPivot = new GameObject("PlayerCameraPivot");
            cameraPivot.transform.SetParent(companionObj.transform, false);
            GameObject cameraObject = new GameObject("PlayerCamera");
            cameraObject.transform.SetParent(cameraPivot.transform, false);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 72f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 200f;
            camera.enabled = false;

            controller.Cam = camera;
            controller.ApplyBody();

            rig.Controller = controller;
            rig.Health = health;
            rig.Pressure = pressure;
            rig.Stamina = companionObj.GetComponent<PlayerStamina>();
            rig.Peek = peek;
            rig.Grab = companionObj.AddComponent<PlayerGrab>();
            rig.Readout = companionObj.AddComponent<StatusDisplay>();
            rig.Camera = camera;
            rig.Map = roomMap;
            rig.Spawn = spawn;

            bool useBody = BodiesEnabled && PlayerBodyModel != null && PlayerBodyController != null;
            if (useBody)
            {
                EcologyCharacterCatalog charCat = EcologyCharacterCatalog.Load();
                bool useFemale4K = charCat != null && charCat.FemaleSurvivor_v1 != null;
                GameObject bodyModel = useFemale4K ? charCat.FemaleSurvivor_v1 : PlayerBodyModel;
                Material clothes = useFemale4K ? null : (PlayerBodyMaterialP2 != null ? PlayerBodyMaterialP2 : PlayerBodyMaterialP1);
                rig.BodyView = PlayerBodyView.Create(rig, bodyModel, PlayerBodyController, clothes, showToOthers: true);
                rig.Body = rig.BodyView != null ? rig.BodyView.gameObject : null;
            }
            else
            {
                rig.Body = CreatePlayerBody(controller, 1);
            }

            AiSurvivorCompanion brain = companionObj.AddComponent<AiSurvivorCompanion>();
            brain.Setup(rig, aiInput, unchecked((int)(runSeed ^ 0xA1C0UL)));
            return rig;
        }

        /// <summary>A coloured capsule other players see; it sits on its own layer so the owner's camera skips it.</summary>
        private GameObject CreatePlayerBody(PlayerController player, int index)
        {
            GrayboxCharacterView view = player.gameObject.AddComponent<GrayboxCharacterView>();
            Material material = MakeMaterial(
                "PlayerBody" + index, index == 0 ? new Color(0.2f, 0.45f, 0.95f) : new Color(0.2f, 0.85f, 0.4f));
            view.Build(GrayboxCharacterView.Kind.PlayerMarker, player.Body, material, null, FirstBodyLayer + index);
            return view.Shape;
        }

        private void CreateOnis()
        {
            GrayboxGame game = FindObjectOfType<GrayboxGame>();
            Vector2Int[] oniStarts = GetOniStartCoords();
            int count = Mathf.Min(oniCount, oniStarts.Length);

            game.SyncOniTargets();
            for (int i = 0; i < count; i++)
            {
                Room startRoom = rooms[oniStarts[i]];

                GameObject oni = new GameObject("Oni_" + (i + 1));
                oni.transform.position = startRoom.Center + Vector3.up * 1f;

                OniController controller = oni.AddComponent<OniController>();
                controller.Setup(
                    game.OniTargets, roomMap, startRoom, SeededRandom.Derive(runSeed, (ulong)i),
                    null, i);
                controller.StaggerClock(i, count);
                if (ArchetypesEnabled)
                {
                    OniArchetype archetype = (i % 2 == 0) ? OniArchetype.Breaker : OniArchetype.Stalker;
                    controller.ApplyArchetype(archetype);
                }
                GrayboxCharacterView grayboxView = oni.AddComponent<GrayboxCharacterView>();
                grayboxView.Build(
                    GrayboxCharacterView.Kind.Oni, controller.Body,
                    i % 2 == 0 ? oniMaterial : oniMaterialAlt, oniEyeMaterial, GrayboxLayers.Oni);

                OniLook look = OniLooks.For(controller.Archetype);
                AudioOcclusion.AttachTo(oni);
                EcologyCharacterCatalog charCatalog = EcologyCharacterCatalog.Load();
                GameObject resolvedStalkerPrefab = (charCatalog != null && charCatalog.ContainmentStalker_v1 != null)
                    ? charCatalog.ContainmentStalker_v1
                    : StalkerOniPrefab;
                GameObject resolvedHeavyPrefab = (charCatalog != null && charCatalog.LeadSuitDriller_v1 != null)
                    ? charCatalog.LeadSuitDriller_v1
                    : HeavyOniPrefab;
                bool wantsStalker = look.Prefab == OniLooks.StalkerModel && resolvedStalkerPrefab != null;
                bool hasCustomModel = wantsStalker || resolvedHeavyPrefab != null;
                if (hasCustomModel)
                {
                    if (grayboxView.Shape != null)
                    {
                        var mr = grayboxView.Shape.GetComponent<MeshRenderer>();
                        if (mr != null) mr.enabled = false;
                    }
                    if (grayboxView.Eyes != null)
                    {
                        var mr = grayboxView.Eyes.GetComponent<MeshRenderer>();
                        if (mr != null) mr.enabled = false;
                    }

                    if (wantsStalker)
                    {
                        GameObject visual = Instantiate(resolvedStalkerPrefab, oni.transform);
                        visual.name = "StalkerOniVisual";
                        visual.transform.localPosition = new Vector3(0f, -controller.Body.Height * 0.5f, 0f);
                        visual.transform.localRotation = Quaternion.identity;
                        visual.transform.localScale = Vector3.one * look.Scale;
                        visual.AddComponent<StalkerOniCharacterView>().Setup(controller);
                        BodyParts.Attach(visual, BodyParts.RadiiFor(look.Prefab));
                    }
                    else
                    {
                        GameObject visual = Instantiate(resolvedHeavyPrefab, oni.transform);
                        visual.name = "HeavyOniVisual";
                        visual.transform.localPosition = new Vector3(0f, -controller.Body.Height * 0.5f, 0f);
                        visual.transform.localRotation = Quaternion.identity;
                        visual.AddComponent<HeavyOniCharacterView>().Setup(controller);
                        BodyParts.Attach(visual, BodyParts.RadiiFor(look.Prefab));
                    }
                    controller.RefreshViews();
                }

                oni.AddComponent<OniBreath>();
                oni.AddComponent<OniFootsteps>();
                // Shins and feet that meet movable props (the clips swing the feet outside the body's colliders).
                oni.AddComponent<OniFeet>();
                if (ShowOniVisionFan)
                {
                    oni.AddComponent<OniVisionFan>().Setup(controller, visionFanMaterial);
                }
                foreach (Transform part in oni.GetComponentsInChildren<Transform>())
                {
                    part.gameObject.layer = GrayboxLayers.Oni;
                }

                if (game != null)
                {
                    game.RegisterOni(controller);
                }

                Debug.Log("Spawned oni " + (i + 1) + " in room " +
                          startRoom.Coord.x + "," + startRoom.Coord.y + ".");
            }
        }

        private readonly List<(Vector2Int Room, int Corner, float Yaw, float Distance)> plannedCoolingTowers = new List<(Vector2Int, int, float, float)>();

        private void PlanCoolingTowers()
        {
            plannedCoolingTowers.Clear();
            if (CoolingTowerModel == null)
            {
                return;
            }

            // Spawn room tower straight ahead
            plannedCoolingTowers.Add((SpawnCoord, CoolingTowerCorner, 180f, CoolingTowerDistance));

            // Seeded random cooling towers in other rooms as heavy industrial props
            IRandom random = SeededRandom.Derive(runSeed, 99UL);
            Vector2Int[] oniStarts = GetOniStartCoords();
            List<Vector2Int> candidates = new List<Vector2Int>();
            foreach (Vector2Int coord in rooms.Keys)
            {
                if (coord == SpawnCoord || coord == ExitCoord)
                {
                    continue;
                }

                if (megaChambers.ContainsKey(ToRoomId(coord)))
                {
                    // Large themed Mega-Chambers never receive random cooling towers.
                    continue;
                }

                if (RoomArchetypesEnabled && plannedArchetypes.TryGetValue(ToRoomId(coord), out RoomArchetypeAssignment archAssign)
                    && archAssign.Archetype != RoomArchetypeId.FloodedPump)
                {
                    // Cooling towers only belong in FloodedPump rooms (plus SpawnCoord) so other themed rooms stay coherent.
                    continue;
                }

                bool isStart = false;
                for (int i = 0; i < Mathf.Min(oniCount, oniStarts.Length); i++)
                {
                    if (oniStarts[i] == coord)
                    {
                        isStart = true;
                        break;
                    }
                }

                if (!isStart)
                {
                    candidates.Add(coord);
                }
            }

            int extraTowers = 1 + random.NextInt(2); // 1-2 extra cooling towers across the maze
            for (int i = 0; i < extraTowers && candidates.Count > 0; i++)
            {
                int pick = random.NextInt(candidates.Count);
                Vector2Int coord = candidates[pick];
                candidates.RemoveAt(pick);
                int corner = random.NextInt(6);
                float yaw = corner * 60f + 180f;
                plannedCoolingTowers.Add((coord, corner, yaw, CoolingTowerDistance));
            }
        }

        private void PlanFloorArchetypes()
        {
            plannedArchetypes.Clear();
            if (!RoomArchetypesEnabled || layout == null)
            {
                return;
            }

            var oniStarts = new List<RoomId>();
            Vector2Int[] coords = GetOniStartCoords();
            for (int i = 0; i < Mathf.Min(oniCount, coords.Length); i++)
            {
                oniStarts.Add(ToRoomId(coords[i]));
            }

            plannedArchetypes = FloorArchetypePlanner.Plan(
                layout,
                floorNumber,
                ToRoomId(SpawnCoord),
                ToRoomId(ExitCoord),
                SeededRandom.Derive(runSeed, 0xD101UL),
                oniStarts);

            PlanMegaChambers(oniStarts);
        }

        private static bool IsHeroNarrativeArchetype(RoomArchetypeId arch)
        {
            return arch == RoomArchetypeId.SubterraneanChapel
                || arch == RoomArchetypeId.QuarantineWard
                || arch == RoomArchetypeId.VentilationAtrium
                || arch == RoomArchetypeId.SubterraneanLavatory;
        }

        private void PlanMegaChambers(List<RoomId> oniStarts)
        {
            megaChambers.Clear();
            ventilationAtriumCentroid = null;
            if (!MegaChambersEnabled || Reconfigures || layout == null || arranged == null || plannedArchetypes.Count == 0)
            {
                return;
            }

            var excluded = new HashSet<RoomId> { ToRoomId(SpawnCoord), ToRoomId(ExitCoord) };
            for (int i = 0; i < oniStarts.Count; i++)
            {
                excluded.Add(oniStarts[i]);
            }

            var used = new HashSet<RoomId>();

            // 1. Try to form ONE 3-hex triangular Central Ventilation Atrium (12.5m tall + 11m rotating fan)
            bool atriumBuilt = false;
            foreach (Room roomA in rooms.Values)
            {
                RoomId idA = ToRoomId(roomA.Coord);
                if (excluded.Contains(idA) || used.Contains(idA)) continue;
                var edgesA = arranged.Edges(idA);

                for (int eA1 = 0; eA1 < 6 && !atriumBuilt; eA1++)
                {
                    if (!edgesA[eA1].Across.HasValue) continue;
                    RoomId idB = edgesA[eA1].Across.Value;
                    if (excluded.Contains(idB) || used.Contains(idB)) continue;

                    int eA2 = (eA1 + 1) % 6;
                    if (!edgesA[eA2].Across.HasValue) continue;
                    RoomId idC = edgesA[eA2].Across.Value;
                    if (excluded.Contains(idC) || used.Contains(idC) || idC == idB) continue;

                    if (!rooms.TryGetValue(new Vector2Int(idB.Q, idB.R), out Room roomB)) continue;
                    if (!rooms.TryGetValue(new Vector2Int(idC.Q, idC.R), out Room roomC)) continue;

                    int eBA = FindEdgeAcross(idB, idA);
                    int eBC = FindEdgeAcross(idB, idC);
                    int eCA = FindEdgeAcross(idC, idA);
                    int eCB = FindEdgeAcross(idC, idB);
                    if (eBA < 0 || eBC < 0 || eCA < 0 || eCB < 0) continue;

                    megaChambers[idA] = new MegaChamberRoomInfo { Role = MegaChamberRole.Primary, OpenEdgeMask = (1 << eA1) | (1 << eA2), AxisYaw = 0f };
                    megaChambers[idB] = new MegaChamberRoomInfo { Role = MegaChamberRole.Secondary, OpenEdgeMask = (1 << eBA) | (1 << eBC), AxisYaw = 0f };
                    megaChambers[idC] = new MegaChamberRoomInfo { Role = MegaChamberRole.Secondary, OpenEdgeMask = (1 << eCA) | (1 << eCB), AxisYaw = 0f };

                    // Ensure logical graph edges between merged Atrium hexes are open so Oni pathfinding never hits an invisible wall!
                    EnsureLogicalEdgeOpen(idA, eA1, idB, eBA);
                    EnsureLogicalEdgeOpen(idA, eA2, idC, eCA);
                    EnsureLogicalEdgeOpen(idB, eBC, idC, eCB);

                    UpgradeRoomToMegaArchetype(idA, RoomArchetypeId.VentilationAtrium);
                    UpgradeRoomToMegaArchetype(idB, RoomArchetypeId.VentilationAtrium);
                    UpgradeRoomToMegaArchetype(idC, RoomArchetypeId.VentilationAtrium);

                    used.Add(idA); used.Add(idB); used.Add(idC);
                    ventilationAtriumCentroid = (roomA.Center + roomB.Center + roomC.Center) / 3f;
                    atriumBuilt = true;
                    Debug.Log($"[MegaChamber] Merged 3-hex triangle {idA}+{idB}+{idC} into 12.5m VentilationAtrium");
                }
                if (atriumBuilt) break;
            }

            // 2. Pair 2-hex halls: 26m Mega-Cathedral (8.5m) + QuarantineWard + SubterraneanLavatory + Observatory Command Hall
            // Large rooms (2-3 hex) are strictly thematic and isolated from random clutter, while keeping enough
            // 1-hex small Utility & Specialist rooms for balanced floor pacing.
            RoomArchetypeId[] desired =
            {
                RoomArchetypeId.SubterraneanChapel,
                RoomArchetypeId.QuarantineWard,
                RoomArchetypeId.SubterraneanLavatory,
                RoomArchetypeId.Observatory
            };
            int maxPairs = rooms.Count >= 18 ? 3 : 2;
            int created = 0;

            // Preserve at least 2 small cluttered Utility/CagedInspection rooms so every floor keeps its large-vs-small contrast
            int remainingUtility = 0;
            foreach (Room r in rooms.Values)
            {
                RoomId rid = ToRoomId(r.Coord);
                if (excluded.Contains(rid) || used.Contains(rid)) continue;
                RoomArchetypeId ra = ArchetypeOf(rid);
                if (ra == RoomArchetypeId.Utility || ra == RoomArchetypeId.CagedInspection) remainingUtility++;
            }

            for (int targetIdx = 0; targetIdx < desired.Length && created < maxPairs; targetIdx++)
            {
                RoomArchetypeId targetArch = desired[targetIdx];
                bool paired = false;

                foreach (Room roomA in rooms.Values)
                {
                    RoomId idA = ToRoomId(roomA.Coord);
                    if (excluded.Contains(idA) || used.Contains(idA)) continue;
                    RoomArchetypeId archA = ArchetypeOf(idA);
                    if (archA == RoomArchetypeId.FloodedPump || archA == RoomArchetypeId.DrillingTunnel) continue;
                    bool aIsUtil = archA == RoomArchetypeId.Utility || archA == RoomArchetypeId.CagedInspection;

                    var edgesA = arranged.Edges(idA);
                    for (int eA = 0; eA < 6; eA++)
                    {
                        ResolvedEdge re = edgesA[eA];
                        if (re.State != EdgeState.Open || !re.Across.HasValue) continue;
                        RoomId idB = re.Across.Value;
                        if (excluded.Contains(idB) || used.Contains(idB)) continue;
                        RoomArchetypeId archB = ArchetypeOf(idB);
                        if (archB == RoomArchetypeId.FloodedPump || archB == RoomArchetypeId.DrillingTunnel) continue;
                        bool bIsUtil = archB == RoomArchetypeId.Utility || archB == RoomArchetypeId.CagedInspection;
                        int utilUsed = (aIsUtil ? 1 : 0) + (bIsUtil ? 1 : 0);
                        if (utilUsed > 0 && remainingUtility - utilUsed < 2) continue;
                        if (!rooms.TryGetValue(new Vector2Int(idB.Q, idB.R), out Room roomB)) continue;

                        int eB = FindEdgeAcross(idB, idA);
                        if (eB < 0) continue;

                        Vector3 dirAB = roomB.Center - roomA.Center;
                        dirAB.y = 0f;
                        float axisYaw = Mathf.Atan2(dirAB.x, dirAB.z) * Mathf.Rad2Deg;

                        megaChambers[idA] = new MegaChamberRoomInfo { Role = MegaChamberRole.Secondary, OpenEdgeMask = 1 << eA, AxisYaw = axisYaw };
                        megaChambers[idB] = new MegaChamberRoomInfo { Role = MegaChamberRole.Primary, OpenEdgeMask = 1 << eB, AxisYaw = axisYaw };

                        UpgradeRoomToMegaArchetype(idA, targetArch);
                        UpgradeRoomToMegaArchetype(idB, targetArch);

                        used.Add(idA);
                        used.Add(idB);
                        remainingUtility -= utilUsed;
                        created++;
                        paired = true;
                        Debug.Log($"[MegaChamber] Merged {idA} + {idB} into 26m {targetArch} (axisYaw={axisYaw:F0} deg)");
                        break;
                    }

                    if (paired) break;
                }
            }

            // Refresh arranged layout after opening merged MegaChamber edges so Oni RoomGraph sees them as passable
            if (megaChambers.Count > 0)
            {
                arranged = new ArrangedLayout(arrangement, roomDoors);
                roomMap = new RoomMap(layout, rooms.Values, arrangement, roomDoors);
                roomMap.FloorColliders.AddRange(floorColliders);
            }
        }

        private void EnsureLogicalEdgeOpen(RoomId a, int edgeA, RoomId b, int edgeB)
        {
            if (roomDoors[a, edgeA] == EdgeDoorKind.None)
            {
                roomDoors[a, edgeA] = EdgeDoorKind.Hole;
            }
            if (roomDoors[b, edgeB] == EdgeDoorKind.None)
            {
                roomDoors[b, edgeB] = EdgeDoorKind.Hole;
            }
        }

        private int FindEdgeAcross(RoomId from, RoomId target)
        {
            var edges = arranged.Edges(from);
            for (int k = 0; k < 6; k++)
            {
                if (edges[k].Across.HasValue && edges[k].Across.Value == target)
                {
                    return k;
                }
            }
            return -1;
        }

        private void UpgradeRoomToMegaArchetype(RoomId id, RoomArchetypeId arch)
        {
            if (!plannedArchetypes.TryGetValue(id, out RoomArchetypeAssignment existing))
            {
                return;
            }

            RoomArchetypeSpec spec = RoomArchetypeCatalog.For(arch);
            RoomSurfacePreset surface = spec.Surfaces.Count > 0 ? spec.Surfaces[0] : null;
            RoomLightMode lightMode = RoomArchetypeCatalog.LightModeFor(arch, floorNumber);
            string code = $"{spec.StencilPrefix}-M{Mathf.Abs(id.Q * 3 + id.R * 5) % 90 + 10:D2}";
            plannedArchetypes[id] = new RoomArchetypeAssignment(
                id,
                arch,
                RoomStructurePreset.Empty,
                surface,
                lightMode,
                code,
                existing.LayoutRotationStep,
                hasSeismograph: false,
                existing.FlickerSeed);
        }

        private void PlanAndCreateInteriorStructures()
        {
            plannedInteriorStructures.Clear();
            if (RoomArchetypesEnabled && plannedArchetypes.Count > 0)
            {
                foreach (RoomArchetypeAssignment assignment in plannedArchetypes.Values)
                {
                    if (!rooms.TryGetValue(new Vector2Int(assignment.Room.Q, assignment.Room.R), out Room room))
                    {
                        continue;
                    }

                    RoomArchetypeTag tag = room.GetComponent<RoomArchetypeTag>() ?? room.gameObject.AddComponent<RoomArchetypeTag>();
                    tag.Configure(assignment);

                    bool isSpawnRoom = room.Coord == SpawnCoord;
                    bool isExitRoom = room.Coord == ExitCoord;
                    InteriorShellKind shellKind = RoomInteriorShell.KindFor(assignment.Archetype, isSpawnRoom, isExitRoom);
                    bool shellReplacesLegacyStructures = shellKind == InteriorShellKind.SpawnElevatorVestibule
                        || shellKind == InteriorShellKind.CentralCore
                        || shellKind == InteriorShellKind.ZBaffle
                        || shellKind == InteriorShellKind.SplitLevelCatwalk;

                    if (!shellReplacesLegacyStructures && InteriorStructuresEnabled && assignment.StructurePreset != null && assignment.StructurePreset.Blocks.Count > 0)
                    {
                        GrayboxInteriorStructures.SpawnPreset(room, assignment.StructurePreset, assignment.LayoutRotationStep);
                        int[] rotatedCorners = null;
                        if (assignment.StructurePreset.OccupiedCorners != null && assignment.StructurePreset.OccupiedCorners.Count > 0)
                        {
                            rotatedCorners = new int[assignment.StructurePreset.OccupiedCorners.Count];
                            for (int c = 0; c < rotatedCorners.Length; c++)
                            {
                                rotatedCorners[c] = ((assignment.StructurePreset.OccupiedCorners[c] + assignment.LayoutRotationStep) % 6 + 6) % 6;
                            }
                        }
                        plannedInteriorStructures.Add(new PlannedInteriorStructure(
                            assignment.Room, assignment.StructurePreset, assignment.LayoutRotationStep, rotatedCorners));
                    }

                    if (assignment.HasSeismograph)
                    {
                        SeismographMonitor.AttachTo(room, new Vector3(0f, 1.25f, -5.85f), Quaternion.identity);
                    }

                    float roomCeilingH = RoomArchitecturalTrim.CeilingHeightFor(assignment.Archetype);
                    MegaChamberRole megaRole = MegaChamberRole.None;
                    float megaYaw = 0f;
                    if (megaChambers.TryGetValue(assignment.Room, out MegaChamberRoomInfo megaInfo))
                    {
                        megaRole = megaInfo.Role;
                        megaYaw = megaInfo.AxisYaw;
                    }
                    RoomHeroSetpieces.SpawnForRoom(room, assignment, roomCeilingH, megaRole, megaYaw, floorNumber);
                }

                if (ventilationAtriumCentroid.HasValue)
                {
                    RoomHeroSetpieces.SpawnVentilationAtriumCenterpiece(
                        mazeRoot,
                        ventilationAtriumCentroid.Value,
                        RoomArchitecturalTrim.CeilingHeightFor(RoomArchetypeId.VentilationAtrium));
                }

                Physics.SyncTransforms();
                return;
            }

            if (!InteriorStructuresEnabled || layout == null)
            {
                return;
            }

            var keepEmpty = new HashSet<RoomId>
            {
                ToRoomId(SpawnCoord),
                ToRoomId(ExitCoord)
            };
            Vector2Int[] oniStarts = GetOniStartCoords();
            for (int i = 0; i < Mathf.Min(oniCount, oniStarts.Length); i++)
            {
                keepEmpty.Add(ToRoomId(oniStarts[i]));
            }

            if (RoomArchetypesEnabled && plannedArchetypes.Count > 0)
            {
                foreach (RoomArchetypeAssignment assignment in plannedArchetypes.Values)
                {
                    if (IsHeroNarrativeArchetype(assignment.Archetype) || megaChambers.ContainsKey(assignment.Room))
                    {
                        // Large themed Mega-Chambers and hero narrative rooms are 100% exempt from random PropPlanner clutter.
                        keepEmpty.Add(assignment.Room);
                    }
                }
            }

            plannedInteriorStructures = InteriorStructurePlanner.Plan(
                layout,
                keepEmpty,
                SeededRandom.Derive(runSeed, 0xA301UL));

            for (int i = 0; i < plannedInteriorStructures.Count; i++)
            {
                PlannedInteriorStructure planned = plannedInteriorStructures[i];
                if (rooms.TryGetValue(new Vector2Int(planned.Room.Q, planned.Room.R), out Room room))
                {
                    GrayboxInteriorStructures.SpawnPreset(room, planned.Preset, planned.RotationStep);
                }
            }

            Physics.SyncTransforms();
        }

        private void PlanAndCreateVentsAndLadders()
        {
            if (!VentsAndLaddersEnabled || layout == null)
            {
                return;
            }

            VentNetworkController ventNet = mazeRoot.gameObject.GetComponent<VentNetworkController>() ?? mazeRoot.gameObject.AddComponent<VentNetworkController>();
            IRandom rng = SeededRandom.Derive(runSeed, 0xE201UL);
            RoomId spawnId = ToRoomId(SpawnCoord);
            RoomId exitId = ToRoomId(ExitCoord);

            foreach (Room room in rooms.Values)
            {
                RoomId rid = ToRoomId(room.Coord);
                if (rid == spawnId || rid == exitId)
                {
                    continue;
                }

                bool spawnHere = false;
                int rotStep = 0;
                if (RoomArchetypesEnabled && plannedArchetypes.TryGetValue(rid, out RoomArchetypeAssignment arch))
                {
                    spawnHere = arch.Archetype == RoomArchetypeId.CagedInspection
                             || arch.Archetype == RoomArchetypeId.DrillingTunnel
                             || arch.Archetype == RoomArchetypeId.FloodedPump
                             || arch.Archetype == RoomArchetypeId.Observatory;
                    rotStep = arch.LayoutRotationStep;
                }
                else
                {
                    spawnHere = rng.NextFloat() < 0.45f;
                    rotStep = rng.NextInt(6);
                }

                if (!spawnHere)
                {
                    continue;
                }

                GrayboxVentsAndLadders.SpawnRoomVentAndLadder(room, rotStep);
                var sockets = new VentSocketKind[6];
                sockets[rotStep % 6] = VentSocketKind.HighEdgeVent;
                sockets[(rotStep + 3) % 6] = VentSocketKind.HighEdgeVent;
                ventNet.RegisterRoom(room, sockets);
            }

            ventNet.RebuildAndApply(arrangement);
        }

        private void PlanAndCreateFloorSurfaces()
        {
            if (!FloorSurfacesEnabled || layout == null)
            {
                return;
            }

            if (RoomArchetypesEnabled && plannedArchetypes.Count > 0)
            {
                foreach (RoomArchetypeAssignment assignment in plannedArchetypes.Values)
                {
                    if (assignment.SurfacePreset == null)
                    {
                        continue;
                    }

                    if (rooms.TryGetValue(new Vector2Int(assignment.Room.Q, assignment.Room.R), out Room room))
                    {
                        RoomSurfaceLayer layer = room.GetComponent<RoomSurfaceLayer>() ?? room.gameObject.AddComponent<RoomSurfaceLayer>();
                        layer.AddPreset(assignment.SurfacePreset, assignment.LayoutRotationStep, buildVisual: true);
                    }
                }
                return;
            }

            var keepEmpty = new HashSet<RoomId>
            {
                ToRoomId(SpawnCoord),
                ToRoomId(ExitCoord)
            };
            Vector2Int[] oniStarts = GetOniStartCoords();
            for (int i = 0; i < Mathf.Min(oniCount, oniStarts.Length); i++)
            {
                keepEmpty.Add(ToRoomId(oniStarts[i]));
            }

            if (RoomArchetypesEnabled && plannedArchetypes.Count > 0)
            {
                foreach (RoomArchetypeAssignment assignment in plannedArchetypes.Values)
                {
                    if (IsHeroNarrativeArchetype(assignment.Archetype) || megaChambers.ContainsKey(assignment.Room))
                    {
                        // Large themed Mega-Chambers and hero narrative rooms are 100% exempt from random PropPlanner clutter.
                        keepEmpty.Add(assignment.Room);
                    }
                }
            }

            List<PlannedFloorSurface> planned = FloorSurfacePlanner.Plan(
                layout,
                keepEmpty,
                SeededRandom.Derive(runSeed, 0xB201UL));

            for (int i = 0; i < planned.Count; i++)
            {
                PlannedFloorSurface item = planned[i];
                if (rooms.TryGetValue(new Vector2Int(item.Room.Q, item.Room.R), out Room room))
                {
                    RoomSurfaceLayer layer = room.GetComponent<RoomSurfaceLayer>() ?? room.gameObject.AddComponent<RoomSurfaceLayer>();
                    layer.AddPreset(item.Preset, item.RotationStep, buildVisual: true);
                }
            }
        }

        private void PlanAndCreateArchitecturalTrim()
        {
            if (!ArchitecturalTrimEnabled || rooms == null)
            {
                return;
            }

            float normalGap = DoorWidth * 0.5f + DoorPostWidth;
            foreach (Room room in rooms.Values)
            {
                if (room == null)
                {
                    continue;
                }

                var edgeHalfGaps = new float[6];
                for (int edgeIndex = 0; edgeIndex < 6; edgeIndex++)
                {
                    RoomEdge edge = room.Edges[edgeIndex];
                    if (edge != null && edge.IsExit)
                    {
                        edgeHalfGaps[edgeIndex] = normalGap + 0.25f;
                    }
                    else if (edge != null && edge.Plug == null)
                    {
                        edgeHalfGaps[edgeIndex] = 1.8f;
                    }
                    else
                    {
                        edgeHalfGaps[edgeIndex] = normalGap;
                    }
                }

                RoomArchetypeId roomArch = room.TryGetComponent(out RoomArchetypeTag tag)
                    ? tag.Archetype
                    : RoomArchetypeId.Utility;
                RoomTrimStyle style = RoomArchitecturalTrim.StyleForArchetype(roomArch);
                float roomCeilingH = RoomArchitecturalTrim.CeilingHeightFor(roomArch);
                int openMask = megaChambers.TryGetValue(ToRoomId(room.Coord), out MegaChamberRoomInfo megaInfo)
                    ? megaInfo.OpenEdgeMask
                    : 0;

                // Match this room's physical ceiling slab to its archetype height (4.0m oppressive ward <-> 5.2m industrial <-> 8.5m vaulted cathedral)
                Transform ceilingSlab = room.transform.Find("Ceiling");
                if (ceilingSlab != null)
                {
                    ceilingSlab.localPosition = new Vector3(0f, roomCeilingH, 0f);
                }

                int trimSeed = unchecked((int)(runSeed ^ (ulong)(room.Coord.x * 73856093 ^ room.Coord.y * 19349663)));
                RoomTrimSpec spec = RoomTrimSpec.DefaultFor(room, style, trimSeed, WallHeight, WallThickness, edgeHalfGaps, roomCeilingH, openMask);
                RoomArchitecturalTrim.BuildFor(room, spec);

                // Phase A1 + A2: Solid B-029-safe interior topology (Central Core, Z-Baffle, Split-Level Catwalk,
                // Spawn Freight Elevator Lobby, Colonnaded Cathedral) + Non-Hexagonal Floor Overlays + 3D Room Ambience.
                float shellYaw = openMask != 0
                    ? megaInfo.AxisYaw
                    : (plannedArchetypes.TryGetValue(ToRoomId(room.Coord), out RoomArchetypeAssignment archForShell)
                        ? archForShell.LayoutRotationStep * 60f
                        : 0f);
                bool isSpawn = room.Coord == SpawnCoord;
                bool isExit = room.Coord == ExitCoord;
                bool isOniStart = false;
                Vector2Int[] oniStartsForShell = GetOniStartCoords();
                for (int o = 0; o < Mathf.Min(oniCount, oniStartsForShell.Length); o++)
                {
                    if (oniStartsForShell[o] == room.Coord)
                    {
                        isOniStart = true;
                        break;
                    }
                }
                if (InteriorStructuresEnabled)
                {
                    RoomInteriorShell.BuildFor(room, roomMap, roomArch, roomCeilingH, shellYaw, openMask, isSpawn, isExit || isOniStart);
                }

                bool hasSpikes = !isSpawn && !isExit
                    && roomArch != RoomArchetypeId.SubterraneanChapel
                    && roomArch != RoomArchetypeId.SubterraneanLavatory
                    && roomArch != RoomArchetypeId.QuarantineWard
                    && room.transform.Find("Hazard") != null;
                RoomFloorOverlay.BuildFor(room, roomArch, room.Size > 0.5f ? room.Size : HexRadius, shellYaw, hasSpikes);
                RoomAmbienceController.Attach(room, roomArch);

                RoomNarrativeDecals.BuildFor(room, roomArch, trimSeed, room.Size > 0.5f ? room.Size : HexRadius, WallThickness, openMask);
                RoomAtmosphereParticles.SpawnForRoom(room, roomArch, room.Size > 0.5f ? room.Size : HexRadius, roomCeilingH, currentDescentProfile);
            }
        }

        /// <summary>
        /// Crates, pillars, low passages and gas cylinders from this run's seed; the exit and oni start rooms stay empty,
        /// and in rooms with cooling towers they keep out of the tower's corner.
        /// </summary>
        private void CreateProps()
        {
            Vector2Int[] oniStarts = GetOniStartCoords();
            List<RoomId> keepEmpty = new List<RoomId> { ToRoomId(ExitCoord) };
            for (int i = 0; i < Mathf.Min(oniCount, oniStarts.Length); i++)
            {
                keepEmpty.Add(ToRoomId(oniStarts[i]));
            }

            if (RoomArchetypesEnabled && plannedArchetypes.Count > 0)
            {
                foreach (RoomArchetypeAssignment assignment in plannedArchetypes.Values)
                {
                    if (IsHeroNarrativeArchetype(assignment.Archetype) || megaChambers.ContainsKey(assignment.Room))
                    {
                        // Large themed Mega-Chambers and hero narrative rooms are 100% exempt from random PropPlanner clutter.
                        keepEmpty.Add(assignment.Room);
                    }
                }
            }

            PlanCoolingTowers();
            List<(RoomId, int)> taken = new List<(RoomId, int)>();
            foreach (var tower in plannedCoolingTowers)
            {
                taken.Add((ToRoomId(tower.Room), tower.Corner));
            }

            if (GasCylinderArrayModel != null)
            {
                taken.Add((ToRoomId(SpawnCoord), SpawnGasCylinderCorner));
            }

            taken.AddRange(InteriorStructurePlanner.TakenCorners(plannedInteriorStructures));

            List<PlannedProp> plan = PropPlanner.Plan(layout, keepEmpty, SeededRandom.Derive(runSeed, 77UL),
                PropPlanner.DefaultSpotRadius, taken);
            Transform propRoot = new GameObject("Props").transform;
            propRoot.SetParent(mazeRoot, false);
            foreach (PlannedProp prop in plan)
            {
                if (RoomArchetypesEnabled && plannedArchetypes.Count > 0)
                {
                    if (prop.Kind == PropKind.LowPassage)
                    {
                        // Plan D §5 / §7.2: standalone LowPassage is retired in favour of A-5a HalfShutterWall in D-2.
                        continue;
                    }

                    if (plannedArchetypes.TryGetValue(prop.Room, out RoomArchetypeAssignment arch))
                    {
                        if (!IsPropAllowedInArchetype(prop.Kind, arch.Archetype))
                        {
                            continue;
                        }
                    }
                }

                Room room = rooms[new Vector2Int(prop.Room.Q, prop.Room.R)];
                Vector3 position = room.Center + new Vector3(prop.OffsetX, 0f, prop.OffsetZ);
                PhysicalPropSpec spec = PropCatalog.For(prop.Kind);
                // Turned any way: its corner reaches the half diagonal.
                float reach = Mathf.Sqrt(spec.HalfX * spec.HalfX + spec.HalfZ * spec.HalfZ);
                if (!ClearOfFallenFrames(position, reach))
                {
                    // Beside a fallen door frame a prop leaves a body nowhere to land stepping off its bars (the user's recording,
                    // 2026-11-03: a Breaker penned in the frame's hollow by a gas cylinder array): it is not set down.
                    continue;
                }

                GameObject spawned = GrayboxProps.Spawn(prop.Kind, position, prop.AlongX, roomMap, propMaterial, GasCylinderArrayModel, RoboticArmModel);
                // Fixed furniture belongs to its room; a piece that can move is a body of its own and stands on whichever floor it is on.
                spawned.transform.SetParent(spawned.GetComponent<PhysicalProp>() != null ? propRoot : room.transform, true);
            }
        }

        /// <summary>
        /// Scale-tiered spatial coherence filter:
        /// - Large Mega-Chambers are already excluded via keepEmpty (100% bespoke themed setpieces only).
        /// - Small Utility/Storage rooms are allowed rich, messy industrial clutter (real 2K PBR cabinets, toolboxes, cylinders)
        ///   for believable back-of-house storage and stealth cover.
        /// - Small Specialist rooms only receive strictly role-accurate props.
        /// </summary>
        private static bool IsPropAllowedInArchetype(PropKind kind, RoomArchetypeId archetype)
        {
            switch (archetype)
            {
                case RoomArchetypeId.Utility:
                    // Small cluttered utility/storage rooms: messy back-of-house cover is believable & fun
                    return kind == PropKind.SmallCrate
                        || kind == PropKind.Crate
                        || kind == PropKind.GasCylinder
                        || kind == PropKind.SingleCylinder;
                case RoomArchetypeId.Observatory:
                    return kind == PropKind.RoboticArm;
                case RoomArchetypeId.FloodedPump:
                    return kind == PropKind.GasCylinder || kind == PropKind.SingleCylinder;
                case RoomArchetypeId.BlackoutSubstation:
                    // Substation setpiece handles HV transformer + breaker; avoid unrelated crates
                    return false;
                case RoomArchetypeId.DrillingTunnel:
                    return kind == PropKind.SmallCrate || kind == PropKind.SingleCylinder;
                case RoomArchetypeId.CagedInspection:
                    return kind == PropKind.SmallCrate || kind == PropKind.Crate;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Creates the cooling towers: one in the spawn room plus procedural ones in the maze.
        /// Scaled 2.0x (doubled in size) as heavy industrial cover.
        /// </summary>
        private void CreateCoolingTowers()
        {
            if (CoolingTowerModel == null)
            {
                return;
            }

            foreach (var planned in plannedCoolingTowers)
            {
                if (!PlaceCoolingTower(planned.Room, planned.Corner, planned.Yaw, out Vector3 position))
                {
                    Debug.LogWarning($"No place for the cooling tower in room {planned.Room} that leaves every door usable; left out.");
                    continue;
                }

                var towerInfo = planned;

                GameObject tower = Instantiate(CoolingTowerModel, position, Quaternion.Euler(0f, towerInfo.Yaw, 0f), rooms[planned.Room].transform);
                tower.transform.localScale = new Vector3(2f, 2f, 2f); // Doubled in size as requested
                tower.name = "Prop_CoolingTower";
                foreach (Transform part in tower.GetComponentsInChildren<Transform>())
                {
                    part.gameObject.layer = GrayboxLayers.TallWall;
                }

                // The collider is in local space of tower (scaled by 2x), so local size is the unscaled mesh size
                BoxCollider collider = tower.AddComponent<BoxCollider>();
                collider.center = new Vector3(0f, 2.6f * 0.5f, 0f);
                collider.size = new Vector3(0.93f * 2f, 2.6f, 0.92f * 2f);
                // The tower stands turned by its corner (multiples of 60 degrees). The nav grid takes its collider as turned (a wall
                // block, NavBlocks.WallsAround); the axis-aligned block registered here is the largest one inside the turned
                // footprint, so it never claims floor the tower does not stand on (the unturned box missed the turned corners and a
                // heavy oni was wedged there; its world bounds closed the way past the tower; the user's recording, 2026-11-02).
                roomMap.AddFixedProp(ToRoomId(towerInfo.Room), GrayboxProps.InscribedTowerBox(position, towerInfo.Yaw), collider, true);
                AnchoredProp.Attach(tower, PropCatalog.CoolingTower);

                // The map camera does not draw tall walls; a knee-high copy shows the footprint from above.
                GameObject low = CreateCube("MapProp",
                    new Vector3(position.x, position.y + MapWallHeight * 0.5f, position.z),
                    new Vector3(CoolingTowerHalfX * 2f, MapWallHeight, CoolingTowerHalfZ * 2f),
                    propMaterial, rooms[planned.Room].transform);
                low.transform.rotation = Quaternion.Euler(0f, towerInfo.Yaw, 0f);
                Destroy(low.GetComponent<Collider>());
                low.layer = GrayboxLayers.MapWall;
            }

            Physics.SyncTransforms();
        }

        /// <summary>Metres a cooling tower keeps clear of the spawn point: a player standing there and a step to move off.</summary>
        private const float TowerSpawnClearance = 1.0f;

        private static readonly Collider[] towerOverlaps = new Collider[32];

        /// <summary>
        /// Where a cooling tower stands in <paramref name="coord"/> so that every door of the room stays usable by every oni (the user's
        /// pick, 2026-11-02): toward its planned corner first, from <see cref="CoolingTowerDistance"/> in toward the room's middle 0.25 m
        /// at a time, then toward the other corners the same way. A place counts when the widest oni can walk up to every door of the
        /// room by the same rule its brain routes by (<see cref="NavBlocks.SideFits"/> on the room's grid with the tower in it), the tower
        /// stands in no other prop, and in the spawn room it keeps <see cref="TowerSpawnClearance"/> off the spawn point. A tower toward
        /// a corner stood in front of the doors beside it and the Breaker could not reach them (the user's recording). False when no
        /// place counts: the tower is left out.
        /// </summary>
        private bool PlaceCoolingTower(Vector2Int coord, int plannedCorner, float yaw, out Vector3 position)
        {
            Room room = rooms[coord];
            BodySpec widest = DoorwayClearance.WidestOni();
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 axis = turn * Vector3.right;
            var halfExtents = new Vector3(CoolingTowerHalfX, CoolingTowerHeight * 0.5f, CoolingTowerHalfZ);
            List<WallBlock> walls = NavBlocks.WallsAround(room);
            for (int c = 0; c < 6; c++)
            {
                int corner = (plannedCorner + c) % 6;
                float angleRad = (30f + 60f * corner) * Mathf.Deg2Rad;
                Vector3 toward = new Vector3(Mathf.Cos(angleRad), 0f, Mathf.Sin(angleRad));
                for (float distance = CoolingTowerDistance; distance >= 1f - 1e-4f; distance -= 0.25f)
                {
                    position = room.Center + toward * distance;
                    var footprint = new WallBlock(position.x, position.z, axis.x, axis.z, CoolingTowerHalfX, CoolingTowerHalfZ) { KeptInLanes = true };
                    if (coord == SpawnCoord && footprint.DistanceTo(room.Center.x, room.Center.z) < TowerSpawnClearance)
                    {
                        continue;
                    }

                    if (!ClearOfFallenFrames(position, Mathf.Sqrt(CoolingTowerHalfX * CoolingTowerHalfX + CoolingTowerHalfZ * CoolingTowerHalfZ)))
                    {
                        continue;
                    }

                    int hits = Physics.OverlapBoxNonAlloc(position + Vector3.up * halfExtents.y, halfExtents, towerOverlaps, turn, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
                    bool inProp = false;
                    for (int h = 0; h < hits; h++)
                    {
                        inProp |= towerOverlaps[h].GetComponentInParent<PhysicalProp>() != null || towerOverlaps[h].GetComponentInParent<AnchoredProp>() != null
                                  || towerOverlaps[h].name.StartsWith("Prop_");
                    }

                    if (inProp)
                    {
                        continue;
                    }

                    if (!ClearOfTheWaysIn(room, footprint, widest))
                    {
                        continue;
                    }

                    var props = new List<PropBox>(roomMap.PropsIn(ToRoomId(coord))) { GrayboxProps.InscribedTowerBox(position, yaw) };
                    var withTower = new List<WallBlock>(walls) { footprint };
                    RoomNavGrid grid = NavBlocks.Grid(roomMap, room, widest, 1f, props, withTower, Reconfigures);
                    bool fits = true;
                    if (Reconfigures)
                    {
                        // Any edge may come to have a door, so the widest oni must be able to line up at all six, not just the doors there are.
                        for (int e = 0; e < 6; e++)
                        {
                            fits &= NavBlocks.EdgeFits(grid, room, e, widest, true);
                        }
                    }
                    else
                    {
                        foreach (Room other in room.Neighbors)
                        {
                            fits &= NavBlocks.SideFits(roomMap, grid, room, other, widest, true);
                        }
                    }

                    if (fits)
                    {
                        return true;
                    }
                }
            }

            position = room.Center;
            return false;
        }

        /// <summary>
        /// The tower <paramref name="footprint"/> keeps off every way in to the room: the widest oni walks straight along a door's axis to its
        /// line-up point, clear of the leaves, with <see cref="NavBlocks.TowerMargin"/> to spare (every edge on a floor that moves, any of which
        /// may come to have a door). Lining up anywhere from 0.25 m in was let pass, and towers stood on doors' axes 1.65-2.8 m in: a Breaker
        /// coming through met the tower before it was clear of the leaves and stood wedged between it, the wall and an open leaf (2026-11-22).
        /// </summary>
        private bool ClearOfTheWaysIn(Room room, WallBlock footprint, BodySpec widest)
        {
            float needed = widest.ClearanceRadius(0f, float.MaxValue) + NavBlocks.TowerMargin;
            if (Reconfigures)
            {
                NavBlocks.DoorLane(null, widest, out _, out float approach, out _);
                for (int e = 0; e < 6; e++)
                {
                    NavBlocks.EdgeAxis(room, e, out Vector3 mid, out Vector3 axis);
                    if (NavBlocks.AxisGap(footprint, mid, -axis, approach) < needed)
                    {
                        return false;
                    }
                }

                return true;
            }

            RoomId id = RoomMap.ToId(room);
            foreach (Door door in roomMap.Doors)
            {
                if (door == null || (!door.RoomA.Equals(id) && !door.RoomB.Equals(id)))
                {
                    continue;
                }

                NavBlocks.DoorLane(door, widest, out _, out float approach, out _);
                Vector3 inward = room.Center - door.Midpoint;
                inward.y = 0f;
                if (NavBlocks.AxisGap(footprint, door.Midpoint, inward.normalized, approach) < needed)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Stands a showcase gas cylinder array in the spawn room's right-front corner (corner 0),
        /// with its valves and gauges facing the player.
        /// </summary>
        private void CreateSpawnGasCylinder()
        {
            if (GasCylinderArrayModel == null || PropPlanner.IsDeadEnd(layout, ToRoomId(SpawnCoord)))
            {
                return;
            }

            float angleRad = (30f + 60f * SpawnGasCylinderCorner) * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Cos(angleRad), 0f, Mathf.Sin(angleRad)) * (PropPlanner.DefaultSpotRadius + 0.35f);
            Vector3 position = rooms[SpawnCoord].Center + offset;
            PhysicalPropSpec spec = PropCatalog.For(PropKind.GasCylinder);
            if (!ClearOfFallenFrames(position, Mathf.Sqrt(spec.HalfX * spec.HalfX + spec.HalfZ * spec.HalfZ)))
            {
                return;
            }

            // Turn valves and gauges towards the center of the spawn room
            float yaw = SpawnGasCylinderCorner * 60f + 30f + 180f;
            GameObject array = GrayboxProps.Spawn(PropKind.GasCylinder, position, false, yaw, roomMap, propMaterial, GasCylinderArrayModel, null);
            array.transform.SetParent(array.GetComponent<PhysicalProp>() != null ? mazeRoot : rooms[SpawnCoord].transform, true);
        }

        /// <summary>
        /// Nothing <paramref name="reach"/> m round <paramref name="center"/> stands within the widest oni's clearance of a fallen door
        /// frame: a body stepping off the frame's 0.33 m bars needs room for itself on the far side (<see cref="RigidCharacter.StepUp"/>),
        /// or it is penned in the hollow.
        /// </summary>
        private bool ClearOfFallenFrames(Vector3 center, float reach)
        {
            if (mazeRoot == null)
            {
                return true;
            }

            float margin = DoorwayClearance.WidestOni().ClearanceRadius(0f, float.MaxValue) + 0.1f + reach;
            foreach (Transform t in mazeRoot.GetComponentsInChildren<Transform>())
            {
                if (t.name != "FallenDoorFrame")
                {
                    continue;
                }

                Bounds frame = new Bounds(t.position, Vector3.zero);
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
                {
                    frame.Encapsulate(r.bounds);
                }

                if (Mathf.Abs(center.x - frame.center.x) < frame.extents.x + margin && Mathf.Abs(center.z - frame.center.z) < frame.extents.z + margin)
                {
                    return false;
                }
            }

            return true;
        }

        private static RoomId ToRoomId(Vector2Int coord) => new RoomId(coord.x, coord.y);

        private void CreateExit()
        {
            if (ExitGate.Instance != null)
            {
                return;
            }

            Room exitRoom = rooms[ExitCoord];
            Material wallMatToUse = (WallMaterials != null && WallMaterials.Length > 0) ? WallMaterials[0] : wallMaterial;
            ExitGate.Create(exitRoom.Center, exitRoom, exitRoom.transform, wallMatToUse, exitMaterial);
        }

        private void CreateLighting()
        {
            GameObject lightObject = new GameObject("Directional Light");
            lightObject.transform.SetParent(mazeRoot, false);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = LightingZonesEnabled ? 0.03f : 1.15f;
            light.color = new Color(1f, 0.95f, 0.88f);
            light.shadows = LightingZonesEnabled ? LightShadows.None : LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(55f, -35f, 0f);

            if (!LightingZonesEnabled)
            {
                foreach (Room room in rooms.Values)
                {
                    GameObject roomLightObject = new GameObject("RoomLight");
                    roomLightObject.transform.SetParent(room.transform, false);
                    roomLightObject.transform.localPosition = new Vector3(0f, 3.4f, 0f);

                    Light roomLight = roomLightObject.AddComponent<Light>();
                    roomLight.type = LightType.Point;
                    roomLight.range = 14f;
                    roomLight.intensity = 0.65f;
                    roomLight.color = new Color(1f, 0.82f, 0.62f);
                    roomLight.shadows = LightShadows.None;
                }
                return;
            }

            ShadowLightPool shadowPool = mazeRoot.gameObject.GetComponent<ShadowLightPool>() ?? mazeRoot.gameObject.AddComponent<ShadowLightPool>();
            var modeLookup = new Dictionary<RoomId, PlannedRoomLighting>();
            if (RoomArchetypesEnabled && plannedArchetypes.Count > 0)
            {
                foreach (RoomArchetypeAssignment assignment in plannedArchetypes.Values)
                {
                    modeLookup[assignment.Room] = new PlannedRoomLighting(assignment.Room, assignment.LightMode, assignment.FlickerSeed);
                }
            }
            else
            {
                var keepNormal = new HashSet<RoomId> { ToRoomId(SpawnCoord), ToRoomId(ExitCoord) };
                List<PlannedRoomLighting> planned = RoomLightingPlanner.Plan(
                    layout, keepNormal, SeededRandom.Derive(runSeed, 0xC201UL));
                for (int i = 0; i < planned.Count; i++)
                {
                    modeLookup[planned[i].Room] = planned[i];
                }
            }

            foreach (Room room in rooms.Values)
            {
                RoomId rid = ToRoomId(room.Coord);
                PlannedRoomLighting plan = modeLookup.TryGetValue(rid, out PlannedRoomLighting found)
                    ? found
                    : new PlannedRoomLighting(rid, RoomLightMode.Normal, 1UL);

                RoomArchetypeId roomArch = room.TryGetComponent(out RoomArchetypeTag archTag)
                    ? archTag.Archetype
                    : RoomArchetypeId.Utility;
                float roomCeilingH = RoomArchitecturalTrim.CeilingHeightFor(roomArch);

                GameObject roomLightObject = new GameObject("RoomLight");
                roomLightObject.transform.SetParent(room.transform, false);
                Light roomLight = roomLightObject.AddComponent<Light>();
                roomLight.type = LightType.Point;
                roomLight.shadows = LightShadows.None;

                if (roomArch == RoomArchetypeId.SubterraneanChapel)
                {
                    // Warm candlelit focal pool centered over the altar
                    roomLightObject.transform.localPosition = new Vector3(0f, 2.15f, 0.45f);
                    roomLight.range = 8.0f;
                    roomLight.intensity = 1.45f;
                    roomLight.color = new Color(1.0f, 0.58f, 0.26f);
                }
                else if (roomArch == RoomArchetypeId.QuarantineWard || roomArch == RoomArchetypeId.SubterraneanLavatory)
                {
                    // Keep shadowless fill subtle so the shadow-casting spotlight carves real stalls & bed shadows
                    roomLightObject.transform.localPosition = new Vector3(0f, roomCeilingH - 0.55f, 0f);
                    roomLight.range = 6.2f;
                    roomLight.intensity = 0.72f;
                    roomLight.color = roomArch == RoomArchetypeId.SubterraneanLavatory
                        ? new Color(0.76f, 0.94f, 0.88f)
                        : new Color(0.68f, 0.96f, 0.78f);
                }
                else if (roomArch == RoomArchetypeId.VentilationAtrium)
                {
                    roomLightObject.transform.localPosition = new Vector3(0f, 3.8f, 0f);
                    roomLight.range = 8.0f;
                    roomLight.intensity = 0.55f;
                    roomLight.color = new Color(0.68f, 0.82f, 0.96f);
                }
                else
                {
                    roomLightObject.transform.localPosition = new Vector3(0f, roomCeilingH - 0.70f, 0f);
                    roomLight.range = 6.2f;
                    roomLight.intensity = 0.65f;
                    roomLight.color = plan.Mode == RoomLightMode.SteamHaze
                        ? new Color(0.74f, 0.88f, 0.96f)
                        : new Color(1f, 0.82f, 0.62f);
                }

                // Primary shadow-casting spotlight (up to 4 active via ShadowLightPool) drives grounded, realistic shadows & readable brightness.
                GameObject spotObj = new GameObject("RoomShadowSpot");
                spotObj.transform.SetParent(room.transform, false);
                Light spotLight = spotObj.AddComponent<Light>();
                spotLight.type = LightType.Spot;
                spotLight.shadows = LightShadows.None;
                spotLight.shadowBias = 0.02f;
                spotLight.shadowNormalBias = 0.25f;
                if (roomArch == RoomArchetypeId.SubterraneanChapel)
                {
                    spotObj.transform.localPosition = new Vector3(0f, Mathf.Min(roomCeilingH - 0.5f, 6.2f), 0.35f);
                    spotObj.transform.localRotation = Quaternion.Euler(82f, 0f, 0f);
                    spotLight.range = 18f;
                    spotLight.spotAngle = 72f;
                    spotLight.innerSpotAngle = 24f;
                    spotLight.intensity = 4.2f;
                    spotLight.color = new Color(1.0f, 0.62f, 0.26f);
                    VolumetricLightShaft.AttachToSpotlight(spotObj.transform, 6.0f, 0.22f, 2.5f, new Color(1.0f, 0.58f, 0.24f), peakAlpha: 0.075f);
                }
                else
                {
                    spotObj.transform.localPosition = new Vector3(-3.0f, roomCeilingH - 0.45f, -3.0f);
                    spotObj.transform.localRotation = Quaternion.LookRotation(new Vector3(3.0f, -(roomCeilingH - 0.45f), 3.0f).normalized, Vector3.up);
                    spotLight.range = 18f;
                    spotLight.spotAngle = 82f;
                    spotLight.innerSpotAngle = 28f;
                    spotLight.intensity = 3.8f;
                    // Dead Space / Prey complementary contrast: warm sodium amber spotlights slicing through cool steel-blue haze
                    bool isClinical = roomArch == RoomArchetypeId.QuarantineWard || roomArch == RoomArchetypeId.SubterraneanLavatory;
                    spotLight.color = isClinical
                        ? new Color(0.72f, 0.96f, 0.88f)
                        : new Color(1.0f, 0.74f, 0.42f);

                    if (plan.Mode != RoomLightMode.Blackout && roomArch != RoomArchetypeId.VentilationAtrium)
                    {
                        float shaftLen = Mathf.Min(roomCeilingH * 1.15f, 6.2f);
                        VolumetricLightShaft.AttachToSpotlight(spotObj.transform, shaftLen, 0.18f, 2.35f, spotLight.color, peakAlpha: 0.068f);
                    }
                }

                GameObject lampPrefab = TerrainArtCatalog.LoadModel("ExplosionProofLamp");
                if (lampPrefab != null)
                {
                    GameObject lampFixture = Instantiate(lampPrefab, room.transform, false);
                    lampFixture.name = "ExplosionProofLampFixture";
                    lampFixture.layer = GrayboxLayers.Ceiling;
                    lampFixture.transform.localPosition = new Vector3(-3.0f, roomCeilingH - 0.14f, -3.0f);
                    TerrainArtCatalog.ApplyPropMaterials(lampFixture);
                    foreach (Collider c in lampFixture.GetComponentsInChildren<Collider>(true))
                    {
                        DestroyImmediate(c);
                    }
                    float swayPhase = (room.Coord.x * 1.7f + room.Coord.y * 2.3f);
                    lampFixture.AddComponent<HangingLampSway>().Configure(0.95f, 0.36f, swayPhase);
                    spotObj.AddComponent<HangingLampSway>().Configure(0.65f, 0.36f, swayPhase);
                }

                // Faint emergency red LED for Blackout orientation.
                GameObject ledObj = new GameObject("RoomEmergencyLed");
                ledObj.transform.SetParent(room.transform, false);
                ledObj.transform.localPosition = new Vector3(0f, 2.5f, -5.8f);
                Light ledLight = ledObj.AddComponent<Light>();
                ledLight.type = LightType.Point;
                ledLight.range = 3.0f;
                ledLight.intensity = 0.35f;
                ledLight.color = new Color(0.95f, 0.18f, 0.14f);
                ledLight.shadows = LightShadows.None;

                // Attach shadowless Deferred indirect bounce, water refraction shimmer & wall-grazing cove lights.
                int lightSeed = unchecked((int)(runSeed ^ (ulong)(room.Coord.x * 19349663 ^ room.Coord.y * 83492791)));
                IndirectRefractedLighting.AttachForRoom(room, roomArch, roomCeilingH, lightSeed);

                RoomLightingController ctrl = room.GetComponent<RoomLightingController>() ?? room.gameObject.AddComponent<RoomLightingController>();
                ctrl.Configure(plan.Mode, plan.FlickerSeed, roomLight, spotLight, ledLight);
                shadowPool.Register(ctrl);

                float faultChance = currentDescentProfile.LampFaultChance;
                if (faultChance > 0.001f
                    && plan.Mode != RoomLightMode.Blackout
                    && roomArch != RoomArchetypeId.VentilationAtrium
                    && room.Coord != SpawnCoord)
                {
                    uint fh = (uint)(runSeed ^ (ulong)(room.Coord.x * 73856093 ^ room.Coord.y * 19349663 ^ floorNumber * 83492791));
                    fh ^= fh >> 16;
                    fh *= 0x7feb352du;
                    fh ^= fh >> 15;
                    float roll = (fh & 0xFFFFu) / 65535f;
                    if (roll < faultChance)
                    {
                        int faultSeed = unchecked((int)fh);
                        spotObj.AddComponent<RoomLampFaultFlicker>().Configure(spotLight, faultChance, faultSeed);
                        roomLightObject.AddComponent<RoomLampFaultFlicker>().Configure(roomLight, faultChance, faultSeed);
                    }
                }

                // Mount wall breaker switch at 1.35m height beside edge 0 wall corner (zero floor footprint).
                if (ctrl.State.HasBreakerSwitch)
                {
                    WallBreakerSwitch.AttachTo(room, ctrl, new Vector3(1.55f, 1.35f, -5.95f), Quaternion.identity);
                }
            }

            // Cold industrial reflection probe so metallic columns, door frames and iron props catch specular edge highlights instead of turning pitch black.
            GameObject probeObj = new GameObject("MazeReflectionProbe");
            probeObj.transform.SetParent(mazeRoot, false);
            probeObj.transform.position = mazeBounds.center + Vector3.up * 2.0f;
            ReflectionProbe probe = probeObj.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = mazeBounds.size + new Vector3(24f, 16f, 24f);
            probe.boxProjection = true;
            probe.intensity = 1.25f;
            probe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.08f, 0.11f, 0.14f, 1f);
            probe.cullingMask = ~(1 << GrayboxLayers.MapWall);
            probe.resolution = 256;
            probe.RenderProbe();

            shadowPool.RefreshNow();
        }

        private static Vector3 HexToWorld(Vector2Int coord)
        {
            return new Vector3(
                HexRadius * Mathf.Sqrt(3f) * (coord.x + coord.y * 0.5f),
                0f,
                HexRadius * 1.5f * coord.y
            );
        }

        private static void GetHexEdge(
            Vector3 center,
            int edgeIndex,
            out Vector3 a,
            out Vector3 b,
            out Vector3 normal)
        {
            float angleA = Mathf.Deg2Rad * (30f + edgeIndex * 60f);
            float angleB = Mathf.Deg2Rad * (30f + (edgeIndex + 1) * 60f);
            a = center + new Vector3(Mathf.Cos(angleA), 0f, Mathf.Sin(angleA)) * HexRadius;
            b = center + new Vector3(Mathf.Cos(angleB), 0f, Mathf.Sin(angleB)) * HexRadius;
            normal = ((a + b) * 0.5f - center).normalized;
        }

        private static bool IsInsideHex(float x, float z, float radius)
        {
            float absX = Mathf.Abs(x);
            float absZ = Mathf.Abs(z);
            float apothem = radius * Mathf.Sqrt(3f) * 0.5f;
            if (absX > apothem)
            {
                return false;
            }

            return absZ <= radius - absX / Mathf.Sqrt(3f);
        }

        private static Mesh BuildHexPrismMesh(float radius, float height)
        {
            Vector3[] vertices = new Vector3[14];
            Vector2[] uvs = new Vector2[14];
            float invWidth = 1f / (Mathf.Sqrt(3f) * radius);
            float invHeight = 1f / (2f * radius);

            for (int i = 0; i < 6; i++)
            {
                float angle = Mathf.Deg2Rad * (30f + i * 60f);
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                vertices[i] = new Vector3(x, 0f, z);
                vertices[i + 6] = new Vector3(x, height, z);

                Vector2 topUv = new Vector2(0.5f + x * invWidth, 0.5f + z * invHeight);
                uvs[i] = topUv;
                uvs[i + 6] = topUv;
            }

            vertices[12] = Vector3.zero;
            vertices[13] = new Vector3(0f, height, 0f);
            uvs[12] = new Vector2(0.5f, 0.5f);
            uvs[13] = new Vector2(0.5f, 0.5f);

            List<int> triangles = new List<int>(72);
            for (int i = 0; i < 6; i++)
            {
                int next = (i + 1) % 6;

                // Top cap (facing up) and bottom cap (facing down).
                triangles.Add(13);
                triangles.Add(6 + next);
                triangles.Add(6 + i);
                triangles.Add(12);
                triangles.Add(i);
                triangles.Add(next);

                // Two triangles per outer wall.
                triangles.Add(i);
                triangles.Add(6 + i);
                triangles.Add(6 + next);
                triangles.Add(i);
                triangles.Add(6 + next);
                triangles.Add(next);
            }

            Mesh mesh = new Mesh { name = "HexPrism" };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private List<Vector2> GetRoomHazardTileOffsets(RoomId roomId)
        {
            List<Vector2> hazardOffsets = new List<Vector2>();
            float w = HexTileRadius * Mathf.Sqrt(3f);
            float hStep = HexTileRadius * 1.5f;
            float halfW = w * 0.5f;
            float apothem = HexRadius * Mathf.Sqrt(3f) * 0.5f;

            Vector2[] doorMidpoints = new Vector2[6];
            for (int k = 0; k < 6; k++)
            {
                float angle = Mathf.Deg2Rad * (k * 60f);
                doorMidpoints[k] = new Vector2(apothem * Mathf.Cos(angle), apothem * Mathf.Sin(angle));
            }

            for (int j = -6; j <= 6; j++)
            {
                float z = j * hStep;
                float xOff = (Mathf.Abs(j) % 2 == 1) ? halfW : 0f;
                for (int i = -6; i <= 6; i++)
                {
                    float x = i * w + xOff;
                    if (!IsInsideHex(x, z, HexRadius))
                    {
                        continue;
                    }

                    float absX = Mathf.Abs(x);
                    float absZ = Mathf.Abs(z);
                    float d1 = apothem - absX;
                    float d2 = (HexRadius - (absZ + absX / Mathf.Sqrt(3f))) * (Mathf.Sqrt(3f) * 0.5f);
                    float dBound = Mathf.Min(d1, d2);

                    float minDoorDist = float.MaxValue;
                    for (int k = 0; k < 6; k++)
                    {
                        // A floor that moves rooms may put a door on any edge, so all six are kept free of spikes.
                        if (!Reconfigures && layout != null && !layout.TryGetNeighbor(roomId, k, out _) && roomDoors[roomId, k] == EdgeDoorKind.None)
                        {
                            continue;
                        }
                        float dx = x - doorMidpoints[k].x;
                        float dz = z - doorMidpoints[k].y;
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d < minDoorDist) minDoorDist = d;
                    }

                    if (dBound >= 1.0f && minDoorDist >= 2.2f)
                    {
                        hazardOffsets.Add(new Vector2(x, z));
                    }
                }
            }

            return hazardOffsets;
        }

        private void BuildGlobalTiledFloor()
        {
            Dictionary<Vector2Int, (Vector2 Center, bool IsSafe)> globalTiles = GetGlobalTiles();

            // Every tile hangs on the room whose middle is nearest, so the floor moves with its room.
            Dictionary<Room, Dictionary<Vector2Int, (Vector2 Center, bool IsSafe)>> byRoom =
                new Dictionary<Room, Dictionary<Vector2Int, (Vector2 Center, bool IsSafe)>>();
            foreach (var kvp in globalTiles)
            {
                Room owner = NearestRoom(new Vector3(kvp.Value.Center.x, 0f, kvp.Value.Center.y));
                if (!byRoom.TryGetValue(owner, out var group))
                {
                    group = new Dictionary<Vector2Int, (Vector2 Center, bool IsSafe)>();
                    byRoom.Add(owner, group);
                }

                group.Add(kvp.Key, kvp.Value);
            }

            foreach (var entry in byRoom)
            {
                GameObject tiledFloor = new GameObject("TiledFloor");
                tiledFloor.transform.SetParent(entry.Key.transform, false);

                if (FloorHazardTileModel != null && FloorSafeTileModel != null)
                {
                    // 3D tiles are 0.08m thick; y = -0.08 aligns top plate flush with y = 0
                    tiledFloor.transform.position = new Vector3(0f, -0.08f, 0f);
                    var darkenedMats = new Dictionary<Material, Material>();

                    foreach (var kvp in entry.Value)
                    {
                        Vector2 center = kvp.Value.Center;
                        bool isSafe = kvp.Value.IsSafe;
                        GameObject prefab = isSafe ? FloorSafeTileModel : FloorHazardTileModel;

                        GameObject tile = Instantiate(prefab, tiledFloor.transform);
                        tile.name = isSafe ? "Tile_Safe" : "Tile_Hazard";
                        tile.transform.position = new Vector3(center.x, -0.08f, center.y);
                        tile.transform.localRotation = prefab.transform.localRotation;

                        // Keep the floor grounded as the darkest value anchor so props, doorways and silhouettes pop.
                        foreach (Renderer rend in tile.GetComponentsInChildren<Renderer>(true))
                        {
                            Material[] mats = rend.sharedMaterials;
                            bool changed = false;
                            for (int mi = 0; mi < mats.Length; mi++)
                            {
                                Material orig = mats[mi];
                                if (orig == null) continue;
                                if (!darkenedMats.TryGetValue(orig, out Material dark))
                                {
                                    dark = new Material(orig) { name = orig.name + "_Darkened" };
                                    dark.color = orig.color * new Color(0.24f, 0.26f, 0.28f, 1f);
                                    dark.DisableKeyword("_EMISSION");
                                    dark.SetColor("_EmissionColor", Color.black);
                                    if (dark.HasProperty("_Glossiness"))
                                    {
                                        dark.SetFloat("_Glossiness", Mathf.Min(dark.GetFloat("_Glossiness"), 0.34f));
                                    }
                                    darkenedMats[orig] = dark;
                                }
                                mats[mi] = dark;
                                changed = true;
                            }
                            if (changed) rend.sharedMaterials = mats;
                        }
                    }
                }
                else
                {
                    tiledFloor.transform.position = new Vector3(0f, 0.002f, 0f);

                    MeshFilter filter = tiledFloor.AddComponent<MeshFilter>();
                    globalTiledFloorMesh = BuildGlobalTiledFloorMesh(entry.Value);
                    filter.sharedMesh = globalTiledFloorMesh;

                    MeshRenderer renderer = tiledFloor.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = new Material[] { floorMaterial, floorSafeMaterial };
                }
            }
        }

        /// <summary>The room whose middle is nearest to <paramref name="position"/> on the floor plane.</summary>
        private Room NearestRoom(Vector3 position)
        {
            Room best = null;
            float bestDistance = float.MaxValue;
            foreach (Room room in rooms.Values)
            {
                Vector3 d = room.Center - position;
                d.y = 0f;
                if (d.sqrMagnitude < bestDistance)
                {
                    bestDistance = d.sqrMagnitude;
                    best = room;
                }
            }

            return best;
        }

        private Dictionary<Vector2Int, (Vector2 Center, bool IsSafe)> GetGlobalTiles()
        {
            Dictionary<Vector2Int, (Vector2 Center, bool IsSafe)> globalTiles =
                new Dictionary<Vector2Int, (Vector2 Center, bool IsSafe)>();

            float w = HexTileRadius * Mathf.Sqrt(3f);
            float hStep = HexTileRadius * 1.5f;
            float halfW = w * 0.5f;
            float apothem = HexRadius * Mathf.Sqrt(3f) * 0.5f;

            Vector2[] doorMidpoints = new Vector2[6];
            for (int k = 0; k < 6; k++)
            {
                float angle = Mathf.Deg2Rad * (k * 60f);
                doorMidpoints[k] = new Vector2(apothem * Mathf.Cos(angle), apothem * Mathf.Sin(angle));
            }

            foreach (Room room in rooms.Values)
            {
                int q = room.Coord.x;
                int r = room.Coord.y;
                int roomI = 6 * q + 3 * r;
                int roomJ = 6 * r;

                for (int j = -6; j <= 6; j++)
                {
                    float z = j * hStep;
                    float xOff = (Mathf.Abs(j) % 2 == 1) ? halfW : 0f;
                    for (int i = -6; i <= 6; i++)
                    {
                        float x = i * w + xOff;
                        if (!IsInsideHex(x, z, HexRadius))
                        {
                            continue;
                        }

                        int gI = roomI + i;
                        int gJ = roomJ + j;
                        Vector2Int key = new Vector2Int(gI, gJ);
                        Vector2 worldPos = new Vector2(room.Center.x + x, room.Center.z + z);

                        float absX = Mathf.Abs(x);
                        float absZ = Mathf.Abs(z);
                        float d1 = apothem - absX;
                        float d2 = (HexRadius - (absZ + absX / Mathf.Sqrt(3f))) * (Mathf.Sqrt(3f) * 0.5f);
                        float dBound = Mathf.Min(d1, d2);

                        float minDoorDist = float.MaxValue;
                        for (int k = 0; k < 6; k++)
                        {
                            if (layout != null && !layout.TryGetNeighbor(new RoomId(q, r), k, out _))
                            {
                                continue;
                            }
                            float dx = x - doorMidpoints[k].x;
                            float dz = z - doorMidpoints[k].y;
                            float d = Mathf.Sqrt(dx * dx + dz * dz);
                            if (d < minDoorDist) minDoorDist = d;
                        }

                        bool isSafe = (dBound < 1.0f || minDoorDist < 2.2f);

                        if (globalTiles.TryGetValue(key, out var existing))
                        {
                            if (isSafe && !existing.IsSafe)
                            {
                                globalTiles[key] = (worldPos, true);
                            }
                        }
                        else
                        {
                            globalTiles.Add(key, (worldPos, isSafe));
                        }
                    }
                }
            }

            return globalTiles;
        }

        private Mesh BuildGlobalTiledFloorMesh(Dictionary<Vector2Int, (Vector2 Center, bool IsSafe)> globalTiles)
        {

            List<Vector3> vertices = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> hazardTriangles = new List<int>();
            List<int> safeTriangles = new List<int>();

            float invSqrt3 = 1f / Mathf.Sqrt(3f);

            foreach (var kvp in globalTiles)
            {
                Vector2 center = kvp.Value.Center;
                bool isSafe = kvp.Value.IsSafe;
                List<int> targetTriangles = isSafe ? safeTriangles : hazardTriangles;

                int baseIndex = vertices.Count;

                for (int k = 0; k < 6; k++)
                {
                    float angle = Mathf.Deg2Rad * (30f + k * 60f);
                    float cos = Mathf.Cos(angle);
                    float sin = Mathf.Sin(angle);

                    float vx = center.x + cos * HexTileRadius;
                    float vz = center.y + sin * HexTileRadius;
                    vertices.Add(new Vector3(vx, 0f, vz));

                    float u = 0.5f + cos * invSqrt3;
                    float v = 0.5f + sin * 0.5f;
                    uvs.Add(new Vector2(u, v));
                }

                // Center vertex of this tile (aligns with round vent/hole in texture)
                vertices.Add(new Vector3(center.x, 0f, center.y));
                uvs.Add(new Vector2(0.5f, 0.5f));

                int centerIndex = baseIndex + 6;

                for (int k = 0; k < 6; k++)
                {
                    int next = (k + 1) % 6;
                    targetTriangles.Add(centerIndex);
                    targetTriangles.Add(baseIndex + next);
                    targetTriangles.Add(baseIndex + k);
                }
            }

            Mesh mesh = new Mesh { name = "GlobalTiledHexFloor" };
            mesh.vertices = vertices.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.subMeshCount = 2;
            mesh.SetTriangles(hazardTriangles.ToArray(), 0);
            mesh.SetTriangles(safeTriangles.ToArray(), 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Material MakeMaterial(string name, Color color)
        {
            Material material = new Material(Shader.Find("Standard"))
            {
                name = name,
                color = color
            };
            material.SetFloat("_Glossiness", 0.15f);
            return material;
        }

        private GameObject CreateCube(string name, Vector3 worldPosition, Vector3 scale, Material material, Transform parent)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, true);
            cube.transform.position = worldPosition;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().sharedMaterial = material;
            return cube;
        }

        /// <summary>
        /// Replaces the maze with <paramref name="floor"/>'s. With <paramref name="forMenu"/> nobody is in the match: only
        /// the maze and its pickups are built (players and onis come with the next match) and the flow is left alone.
        /// </summary>
        public void RebuildFloor(FloorState floor, bool forMenu = false)
        {
            if (floor == null)
            {
                return;
            }

            if (mazeRoot != null)
            {
                Destroy(mazeRoot.gameObject);
            }

            GrayboxGame game = GrayboxGame.Instance;
            if (game != null)
            {
                foreach (OniController oni in game.Onis)
                {
                    if (oni != null)
                    {
                        Destroy(oni.gameObject);
                    }
                }
                game.Onis.Clear();
                EcologyFloorDirector existingEcology = game.GetComponent<EcologyFloorDirector>();
                if (existingEcology != null)
                {
                    existingEcology.ClearAgents();
                }
            }

            gridWidth = floor.GridWidth;
            gridHeight = floor.GridHeight;
            oniCount = floor.OniCount;
            runSeed = floor.FloorSeed;
            mazeTopology = (MazeTopology)mazeGenerator.Generate(new MazeGenParams
            {
                GridWidth = gridWidth,
                GridHeight = gridHeight,
                Seed = floor.FloorSeed,
                CarveRatio = floor.CarveRatio,
                LoopRatio = floor.LoopRatio
            });
            floorNumber = floor.FloorNumber;
            ApplyFloorDescentVisuals(FloorDescentProfile.ForFloor(floorNumber));
            PlanArrangement();
            rooms.Clear();

            mazeRoot = new GameObject("Maze").transform;
            floorColliders.Clear();
            CreateRooms();
            ConnectRooms();
            BuildGlobalTiledFloor();
            roomMap = new RoomMap(layout, rooms.Values, arrangement, roomDoors);
            roomMap.FloorColliders.AddRange(floorColliders);

            mazeBounds = new Bounds(rooms[SpawnCoord].Center, Vector3.zero);
            foreach (Room room in rooms.Values)
            {
                mazeBounds.Encapsulate(new Bounds(room.Center, new Vector3(HexRadius * 2f, WallHeight, HexRadius * 2f)));
            }

            PlanFloorArchetypes();
            BuildWalls();
            PlanAndCreateInteriorStructures();
            PlanAndCreateVentsAndLadders();
            PlanAndCreateFloorSurfaces();
            PlanAndCreateArchitecturalTrim();
            if (PropsEnabled)
            {
                CreateProps();
                // The spawn showcase first: the towers are placed around everything already standing (PlaceCoolingTower).
                CreateSpawnGasCylinder();
                CreateCoolingTowers();
            }

            CreateExit();
            CreateLighting();
            DistantHorrorCueDirector.BuildForFloor(mazeRoot, currentDescentProfile, roomMap, rooms.Values, runSeed ^ 0x5F3759DFUL);
            CreateFloorPickups(floor);
            AttachPlatforms(floor.FloorNumber);

            if (game != null)
            {
                game.Map = roomMap;
                if (game.Air != null)
                {
                    game.Air.Build(roomMap);
                }

                game.SpawnPosition = rooms[SpawnCoord].Center + Vector3.up * 0.1f;
                game.MazeBounds = mazeBounds;
                if (game.Preview != null)
                {
                    game.Preview.Frame(mazeBounds);
                    game.Preview.ApplyIntel(game.Run != null ? game.Run.Intel : default);
                }

                if (forMenu)
                {
                    return;
                }

                CreateOnis();
                BuildEcologyDirector(game);
                RegisterAllDoorBodies();

                // Apply floor oni speed multiplier
                foreach (OniController oni in game.Onis)
                {
                    if (oni != null)
                    {
                        oni.PatrolSpeed *= floor.OniSpeedMultiplier;
                        oni.ChaseSpeed *= floor.OniSpeedMultiplier;
                    }
                }

                // Update players
                foreach (PlayerRig rig in game.Players)
                {
                    rig.Map = roomMap;
                    if (rig.Inventory != null)
                    {
                        rig.Inventory.HasBackpack = (game.Run != null && game.Run.HasTacticalBackpack);
                    }
                    if (rig.Peek != null)
                    {
                        rig.Peek.Map = roomMap;
                    }

                    if (rig.Pressure != null)
                    {
                        rig.Pressure.ResetAll();
                        rig.Pressure.SetSafeSeconds(floor.SpikeSafeSeconds);
                        rig.Pressure.Disabled = !floor.SpikesEnabled;
                    }

                    rig.Spawn = game.SpawnPosition;
                    rig.ResetForRound();
                    // The reset cleared every modifier: perks come back, and so do carried injuries on Harsh.
                    game.ApplyFloorStart(rig);
                }

                if (game.AiCompanion != null)
                {
                    PlayerRig companion = game.AiCompanion;
                    companion.Map = roomMap;
                    if (companion.Peek != null)
                    {
                        companion.Peek.Map = roomMap;
                    }

                    if (companion.Pressure != null)
                    {
                        companion.Pressure.ResetAll();
                        companion.Pressure.SetSafeSeconds(floor.SpikeSafeSeconds);
                        companion.Pressure.Disabled = !floor.SpikesEnabled;
                    }

                    companion.Spawn = game.SpawnPosition + new Vector3(-2.6f, 0f, 1.6f);
                    companion.ResetForRound();
                    game.CompanionBrain?.ResetBrain();
                    if (game.CompanionBrain != null && !game.CompanionBrain.CompanionActive)
                    {
                        game.CompanionBrain.SetCompanionActive(false);
                    }
                    game.SyncOniTargets();
                }

                game.PrepareFloorPreview();
            }
        }

        /// <summary>
        /// On a floor that reconfigures every room becomes a platform (a kinematic body of its own, carrying all it owns) and the
        /// door leaves hang on the platform of the room that owns their door. Floors 1 and 2 keep static rooms.
        /// </summary>
        private void AttachPlatforms(int floorNumber)
        {
            GrayboxGame current = GrayboxGame.Instance;
            if (current != null)
            {
                current.Reconfig = null;
            }

            if (ReconfigRules.CountFor(floorNumber) <= 0)
            {
                return;
            }

            foreach (Room room in rooms.Values)
            {
                room.Platform = RoomPlatform.Attach(room);
            }

            // Every door the rooms have, in play or not: a hidden one may be shown by a later move.
            foreach (Room room in rooms.Values)
            {
                foreach (RoomEdge edge in room.Edges)
                {
                    if (edge != null && edge.Door != null)
                    {
                        edge.Door.RideOn(room.Platform.Body);
                    }
                }
            }

            if (current != null)
            {
                current.Reconfig = ReconfigDirector.Create(mazeRoot, floorNumber, roomMap, runSeed);
            }
        }

        private void CreateFloorPickups(FloorState floor)
        {
            List<Room> candidates = new List<Room>();
            Vector2Int spawn = SpawnCoord;
            Vector2Int exit = ExitCoord;

            foreach (Room r in rooms.Values)
            {
                if (r.Coord != spawn && r.Coord != exit)
                {
                    candidates.Add(r);
                }
            }

            if (candidates.Count == 0)
            {
                return;
            }

            IRandom rng = new SeededRandom(floor.FloorSeed ^ 0xFEEDFACEUL);

            // 1. Spawn Collectible Lockpick Hairpins across rooms (guaranteed 2 to 3 per floor)
            List<Room> pinCandidates = new List<Room>(candidates);
            int hairpinCount = Mathf.Min(3, pinCandidates.Count);
            for (int p = 0; p < hairpinCount && pinCandidates.Count > 0; p++)
            {
                int pIdx = rng.NextInt(pinCandidates.Count);
                Room room = pinCandidates[pIdx];
                pinCandidates.RemoveAt(pIdx);

                float angle = (float)rng.NextInt(360) * Mathf.Deg2Rad;
                float dist = 1.6f + (float)rng.NextInt(80) * 0.01f;
                Vector3 pos = room.Center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                HairpinPickup.Create(pos, room.transform);
            }

            // 2. Spawn Tactical Items (varied across jammers, smoke grenades, flashlights, decoys, injectors, adrenaline, toolkit, manual crank)
            bool hasRollupGrate = roomMap != null && roomMap.Doors != null && roomMap.Doors.Exists(d => d.Kind == DoorKind.RollupGrate && !d.IsStuckOpen);
            if (hasRollupGrate && candidates.Count > 0)
            {
                int crankIdx = rng.NextInt(candidates.Count);
                Room crankRoom = candidates[crankIdx];
                candidates.RemoveAt(crankIdx);
                PickupItem.Create(crankRoom.Center + Vector3.right * 1.5f, PickupType.ManualCrank, crankRoom.transform);
            }

            Door bulkhead = roomMap?.Doors?.Find(d => d.Kind == DoorKind.BulkheadDoor && !d.IsStuckOpen);
            if (bulkhead != null && candidates.Count > 0)
            {
                int cardIdx = rng.NextInt(candidates.Count);
                Room cardRoom = candidates[cardIdx];
                candidates.RemoveAt(cardIdx);
                PickupItem.Create(cardRoom.Center + Vector3.left * 1.5f, bulkhead.RequiredKeycard, cardRoom.transform);

                if (bulkhead.RequiresFuse && candidates.Count > 0)
                {
                    int fuseIdx = rng.NextInt(candidates.Count);
                    Room fuseRoom = candidates[fuseIdx];
                    candidates.RemoveAt(fuseIdx);
                    PickupItem.Create(fuseRoom.Center + Vector3.forward * 1.5f, PickupType.FuseCell, fuseRoom.transform);
                }
            }

            int count = Mathf.Min(Mathf.Max(3, floor.PickupCount + 1), candidates.Count);
            List<PickupType> availableTypes = new List<PickupType>
            {
                PickupType.DoorJammer,
                PickupType.SmokeGrenade,
                PickupType.TacticalFlashlight,
                PickupType.DecoyBeacon,
                PickupType.MedicalInjector,
                PickupType.AdrenalineShot
            };
            if (hasRollupGrate)
            {
                // A crank is only worth finding where a grate is left to lift.
                availableTypes.Add(PickupType.ManualCrank);
            }

            if (ReconfigRules.CountFor(floor.FloorNumber) > 0)
            {
                // Cracked walls come only with moving rooms (D-082), so only those floors have anything to use a crowbar or a charge on.
                availableTypes.Add(PickupType.Crowbar);
                availableTypes.Add(PickupType.BreachGel);
            }

            // B-029 Plan 4: Floor 6+ (floors with a 2nd reconfiguration) spawn one LayoutScanner unless a player already carries one.
            bool anyPlayerHasScanner = false;
            GrayboxGame activeGame = GrayboxGame.Instance;
            if (activeGame != null && activeGame.Players != null)
            {
                for (int p = 0; p < activeGame.Players.Count; p++)
                {
                    PlayerInventory inv = activeGame.Players[p]?.Inventory;
                    if (inv != null && inv.IndexOf(PickupType.LayoutScanner) >= 0)
                    {
                        anyPlayerHasScanner = true;
                        break;
                    }
                }
            }

            if (ReconfigRules.ShouldSpawnLayoutScanner(floor.FloorNumber, anyPlayerHasScanner) && candidates.Count > 0)
            {
                int scanIdx = rng.NextInt(candidates.Count);
                Room scanRoom = candidates[scanIdx];
                candidates.RemoveAt(scanIdx);
                PickupItem.Create(scanRoom.Center + Vector3.back * 1.5f, PickupType.LayoutScanner, scanRoom.transform);
            }

            for (int i = 0; i < count && candidates.Count > 0; i++)
            {
                int rIdx = rng.NextInt(candidates.Count);
                Room room = candidates[rIdx];
                candidates.RemoveAt(rIdx);

                PickupType type;
                int roll = rng.NextInt(100);
                if (i == 0 && roll < 35)
                {
                    type = PickupType.LockpickKit;
                }
                else
                {
                    int typeIdx = rng.NextInt(availableTypes.Count);
                    type = availableTypes[typeIdx];
                }

                float angle = (float)rng.NextInt(360) * Mathf.Deg2Rad;
                float dist = 2.0f;
                Vector3 pos = room.Center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);

                PickupItem.Create(pos, type, room.transform);
            }
        }

        /// <summary>
        /// Places the Title Screen MenuCamera at a high 1965 CCTV vantage inside a signature MegaChamber
        /// (SubterraneanChapel nave preferred, then VentilationAtrium, then SpawnCoord) with a gentle pan.
        /// </summary>
        private void PositionMenuCctvCamera(Camera menuCam)
        {
            if (menuCam == null)
            {
                return;
            }

            Vector3 camPos = rooms[SpawnCoord].Center + new Vector3(-HexRadius * 0.45f, 2.7f, -HexRadius * 0.45f);
            Vector3 lookTarget = rooms[SpawnCoord].Center + Vector3.up * 1.4f;

            if (plannedArchetypes != null && plannedArchetypes.Count > 0)
            {
                Room chapelPrimary = null;
                Room chapelSecondary = null;
                Room atriumRoom = null;

                foreach (var assignment in plannedArchetypes.Values)
                {
                    Vector2Int coord = new Vector2Int(assignment.Room.Q, assignment.Room.R);
                    if (!rooms.TryGetValue(coord, out Room room)) continue;

                    if (assignment.Archetype == RoomArchetypeId.SubterraneanChapel)
                    {
                        if (megaChambers.TryGetValue(assignment.Room, out MegaChamberRoomInfo info))
                        {
                            if (info.Role == MegaChamberRole.Primary) chapelPrimary = room;
                            else if (info.Role == MegaChamberRole.Secondary) chapelSecondary = room;
                        }
                        else if (chapelPrimary == null)
                        {
                            chapelPrimary = room;
                        }
                    }
                    else if (assignment.Archetype == RoomArchetypeId.VentilationAtrium && atriumRoom == null)
                    {
                        atriumRoom = room;
                    }
                }

                if (chapelPrimary != null && chapelSecondary != null)
                {
                    // High security-camera angle in the 26m Mega-Cathedral nave looking toward the glowing altar & shafts
                    Vector3 toAltar = (chapelPrimary.Center - chapelSecondary.Center).normalized;
                    Vector3 side = Vector3.Cross(Vector3.up, toAltar);
                    camPos = chapelSecondary.Center - toAltar * 2.2f + side * 2.4f + Vector3.up * 3.6f;
                    lookTarget = chapelPrimary.Center + toAltar * 1.6f + Vector3.up * 2.2f;
                }
                else if (chapelPrimary != null)
                {
                    camPos = chapelPrimary.Center + new Vector3(-HexRadius * 0.50f, 3.2f, -HexRadius * 0.40f);
                    lookTarget = chapelPrimary.Center + Vector3.up * 1.8f;
                }
                else if (atriumRoom != null)
                {
                    camPos = atriumRoom.Center + new Vector3(-HexRadius * 0.55f, 3.8f, -HexRadius * 0.40f);
                    lookTarget = atriumRoom.Center + Vector3.up * 5.2f;
                }
            }

            menuCam.transform.position = camPos;
            menuCam.transform.LookAt(lookTarget, Vector3.up);

            MenuCctvPan pan = menuCam.GetComponent<MenuCctvPan>();
            if (pan == null)
            {
                pan = menuCam.gameObject.AddComponent<MenuCctvPan>();
            }
            pan.BaseRotation = menuCam.transform.rotation;
        }
    }

    /// <summary>Gentle security-camera sweep for the Title Screen live 3D CCTV feed.</summary>
    internal sealed class MenuCctvPan : MonoBehaviour
    {
        public Quaternion BaseRotation = Quaternion.identity;

        private void LateUpdate()
        {
            float yawOffset = Mathf.Sin(Time.unscaledTime * 0.16f) * 7.5f;
            float pitchOffset = Mathf.Sin(Time.unscaledTime * 0.09f) * 1.2f;
            transform.rotation = BaseRotation * Quaternion.Euler(pitchOffset, yawOffset, 0f);
        }
    }
}
