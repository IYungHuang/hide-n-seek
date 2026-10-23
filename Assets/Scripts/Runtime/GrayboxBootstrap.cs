using System.Collections.Generic;
using UnityEngine;

namespace HideNSeek
{
    public class GrayboxBootstrap : MonoBehaviour
    {
        private const int GridWidth = 4;
        private const int GridHeight = 4;
        private const float RoomSize = 14f;
        private const float WallHeight = 4f;
        private const float WallThickness = 0.5f;
        private const float DoorWidth = 4f;

        private readonly Dictionary<Vector2Int, Room> rooms = new Dictionary<Vector2Int, Room>();
        private Transform mazeRoot;
        private Material floorMaterial;
        private Material wallMaterial;
        private Material doorMaterial;
        private Material spikeMaterial;
        private Material oniMaterial;
        private Material exitMaterial;

        private void Start()
        {
            Build();
        }

        private void Build()
        {
            Application.targetFrameRate = 60;
            RenderSettings.ambientLight = new Color(0.22f, 0.24f, 0.3f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.02f, 0.02f, 0.04f);
            RenderSettings.fogDensity = 0.012f;

            floorMaterial = MakeMaterial("Floor", new Color(0.13f, 0.14f, 0.17f));
            wallMaterial = MakeMaterial("Wall", new Color(0.42f, 0.44f, 0.5f));
            doorMaterial = MakeMaterial("DoorFrame", new Color(0.95f, 0.72f, 0.15f));
            spikeMaterial = MakeMaterial("Spike", new Color(0.75f, 0.1f, 0.08f));
            oniMaterial = MakeMaterial("Oni", new Color(0.85f, 0.08f, 0.06f));
            exitMaterial = MakeMaterial("Exit", new Color(0.1f, 0.95f, 0.45f));

            mazeRoot = new GameObject("Maze").transform;
            CreateRooms();
            ConnectRooms();
            BuildWalls();
            CreatePlayerAndGame();
            CreateOni();
            CreateExit();
            CreateLighting();

            Debug.Log("Hide-n-Seek graybox built: " + GridWidth + "x" + GridHeight + " rooms.");
        }

        private void CreateRooms()
        {
            for (int row = 0; row < GridHeight; row++)
            {
                for (int col = 0; col < GridWidth; col++)
                {
                    Vector2Int coord = new Vector2Int(col, row);
                    Vector3 center = new Vector3(
                        col * RoomSize + RoomSize * 0.5f,
                        0f,
                        row * RoomSize + RoomSize * 0.5f
                    );

                    GameObject roomObject = new GameObject("Room_" + col + "_" + row);
                    roomObject.transform.SetParent(mazeRoot, false);
                    roomObject.transform.position = center;

                    Room room = roomObject.AddComponent<Room>();
                    room.Coord = coord;
                    room.Center = center;
                    room.Size = RoomSize;
                    rooms.Add(coord, room);

                    CreateCube(
                        "Floor",
                        center + Vector3.down * 0.25f,
                        new Vector3(RoomSize, 0.5f, RoomSize),
                        floorMaterial,
                        roomObject.transform
                    );

                    GameObject triggerObject = new GameObject("RoomTrigger");
                    triggerObject.transform.SetParent(roomObject.transform, false);
                    triggerObject.transform.localPosition = new Vector3(0f, 2f, 0f);
                    BoxCollider trigger = triggerObject.AddComponent<BoxCollider>();
                    trigger.isTrigger = true;
                    trigger.size = new Vector3(RoomSize + 1f, 4f, RoomSize + 1f);
                    RoomTrigger roomTrigger = triggerObject.AddComponent<RoomTrigger>();
                    roomTrigger.Room = room;

                    GameObject hazardObject = new GameObject("Hazard");
                    hazardObject.transform.SetParent(roomObject.transform, false);
                    RoomHazard hazard = hazardObject.AddComponent<RoomHazard>();
                    room.Hazard = hazard;

                    List<Transform> spikes = new List<Transform>();
                    for (int x = -2; x <= 2; x++)
                    {
                        for (int z = -2; z <= 2; z++)
                        {
                            GameObject spike = CreateCube(
                                "Spike",
                                center + new Vector3(x * 2f, -0.45f, z * 2f),
                                new Vector3(0.35f, 0.8f, 0.35f),
                                spikeMaterial,
                                hazardObject.transform
                            );

                            Collider spikeCollider = spike.GetComponent<Collider>();
                            if (spikeCollider != null)
                            {
                                Destroy(spikeCollider);
                            }

                            spikes.Add(spike.transform);
                        }
                    }

                    hazard.Setup(spikes.ToArray());
                }
            }
        }

        private void ConnectRooms()
        {
            for (int row = 0; row < GridHeight; row++)
            {
                for (int col = 0; col < GridWidth; col++)
                {
                    Room room = rooms[new Vector2Int(col, row)];

                    if (col + 1 < GridWidth)
                    {
                        room.Connect(rooms[new Vector2Int(col + 1, row)]);
                    }

                    if (row + 1 < GridHeight)
                    {
                        room.Connect(rooms[new Vector2Int(col, row + 1)]);
                    }
                }
            }
        }

        private void BuildWalls()
        {
            for (int row = 0; row <= GridHeight; row++)
            {
                for (int col = 0; col < GridWidth; col++)
                {
                    float xStart = col * RoomSize;
                    float xEnd = (col + 1) * RoomSize;
                    float z = row * RoomSize;
                    bool outer = row == 0 || row == GridHeight;
                    bool hasDoor = !outer && rooms[new Vector2Int(col, row - 1)]
                        .Neighbors.Contains(rooms[new Vector2Int(col, row)]);

                    BuildHorizontalWall(xStart, xEnd, z, hasDoor);
                }
            }

            for (int col = 0; col <= GridWidth; col++)
            {
                for (int row = 0; row < GridHeight; row++)
                {
                    float zStart = row * RoomSize;
                    float zEnd = (row + 1) * RoomSize;
                    float x = col * RoomSize;
                    bool outer = col == 0 || col == GridWidth;
                    bool hasDoor = !outer && rooms[new Vector2Int(col - 1, row)]
                        .Neighbors.Contains(rooms[new Vector2Int(col, row)]);

                    BuildVerticalWall(zStart, zEnd, x, hasDoor);
                }
            }
        }

        private void BuildHorizontalWall(float xStart, float xEnd, float z, bool hasDoor)
        {
            if (!hasDoor)
            {
                CreateHorizontalWallSegment(xStart, xEnd, z);
                return;
            }

            float middle = (xStart + xEnd) * 0.5f;
            float gapHalf = DoorWidth * 0.5f;
            CreateHorizontalWallSegment(xStart, middle - gapHalf, z);
            CreateHorizontalWallSegment(middle + gapHalf, xEnd, z);
            CreateHorizontalDoorFrame(middle, z);
        }

        private void BuildVerticalWall(float zStart, float zEnd, float x, bool hasDoor)
        {
            if (!hasDoor)
            {
                CreateVerticalWallSegment(zStart, zEnd, x);
                return;
            }

            float middle = (zStart + zEnd) * 0.5f;
            float gapHalf = DoorWidth * 0.5f;
            CreateVerticalWallSegment(zStart, middle - gapHalf, x);
            CreateVerticalWallSegment(middle + gapHalf, zEnd, x);
            CreateVerticalDoorFrame(x, middle);
        }

        private void CreateHorizontalWallSegment(float xStart, float xEnd, float z)
        {
            if (xEnd - xStart <= 0.05f)
            {
                return;
            }

            CreateCube(
                "Wall",
                new Vector3((xStart + xEnd) * 0.5f, WallHeight * 0.5f, z),
                new Vector3(xEnd - xStart, WallHeight, WallThickness),
                wallMaterial,
                mazeRoot
            );
        }

        private void CreateVerticalWallSegment(float zStart, float zEnd, float x)
        {
            if (zEnd - zStart <= 0.05f)
            {
                return;
            }

            CreateCube(
                "Wall",
                new Vector3(x, WallHeight * 0.5f, (zStart + zEnd) * 0.5f),
                new Vector3(WallThickness, WallHeight, zEnd - zStart),
                wallMaterial,
                mazeRoot
            );
        }

        private void CreateHorizontalDoorFrame(float x, float z)
        {
            float half = DoorWidth * 0.5f;
            CreateCube(
                "DoorPost",
                new Vector3(x - half, WallHeight * 0.5f, z),
                new Vector3(0.25f, WallHeight, 0.75f),
                doorMaterial,
                mazeRoot
            );
            CreateCube(
                "DoorPost",
                new Vector3(x + half, WallHeight * 0.5f, z),
                new Vector3(0.25f, WallHeight, 0.75f),
                doorMaterial,
                mazeRoot
            );
            CreateCube(
                "DoorBeam",
                new Vector3(x, WallHeight - 0.15f, z),
                new Vector3(DoorWidth + 0.5f, 0.3f, 0.75f),
                doorMaterial,
                mazeRoot
            );
        }

        private void CreateVerticalDoorFrame(float x, float z)
        {
            float half = DoorWidth * 0.5f;
            CreateCube(
                "DoorPost",
                new Vector3(x, WallHeight * 0.5f, z - half),
                new Vector3(0.75f, WallHeight, 0.25f),
                doorMaterial,
                mazeRoot
            );
            CreateCube(
                "DoorPost",
                new Vector3(x, WallHeight * 0.5f, z + half),
                new Vector3(0.75f, WallHeight, 0.25f),
                doorMaterial,
                mazeRoot
            );
            CreateCube(
                "DoorBeam",
                new Vector3(x, WallHeight - 0.15f, z),
                new Vector3(0.75f, 0.3f, DoorWidth + 0.5f),
                doorMaterial,
                mazeRoot
            );
        }

        private void CreatePlayerAndGame()
        {
            Vector3 spawn = rooms[new Vector2Int(0, 0)].Center + Vector3.up * 0.1f;

            GameObject player = new GameObject("Player");
            player.tag = "Player";
            player.transform.position = spawn;

            CharacterController character = player.AddComponent<CharacterController>();
            character.height = 1.8f;
            character.radius = 0.35f;
            character.center = new Vector3(0f, 0.9f, 0f);

            player.AddComponent<GrayboxAudio>();
            PlayerController controller = player.AddComponent<PlayerController>();
            PlayerHealth health = player.AddComponent<PlayerHealth>();
            PlayerPressure pressure = player.AddComponent<PlayerPressure>();

            GameObject cameraObject = new GameObject("PlayerCamera");
            cameraObject.transform.SetParent(player.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 200f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.015f, 0.018f, 0.03f);
            cameraObject.AddComponent<AudioListener>();
            controller.Cam = camera;

            GameObject gameObject = new GameObject("Game");
            GrayboxGame game = gameObject.AddComponent<GrayboxGame>();
            game.Player = controller;
            game.Health = health;
            game.Pressure = pressure;
            game.SpawnPosition = spawn;

            GrayboxHUD hud = gameObject.AddComponent<GrayboxHUD>();
            hud.Health = health;
            hud.Pressure = pressure;
            hud.Game = game;
        }

        private void CreateOni()
        {
            Room startRoom = rooms[new Vector2Int(GridWidth - 1, 0)];

            GameObject oni = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            oni.name = "Oni";
            oni.transform.position = startRoom.Center + Vector3.up * 1f;
            oni.transform.localScale = new Vector3(0.9f, 1.1f, 0.9f);
            oni.GetComponent<Renderer>().sharedMaterial = oniMaterial;

            Collider oniCollider = oni.GetComponent<Collider>();
            if (oniCollider != null)
            {
                Destroy(oniCollider);
            }

            OniController controller = oni.AddComponent<OniController>();
            controller.Setup(
                FindObjectOfType<PlayerController>(),
                FindObjectOfType<PlayerHealth>(),
                FindObjectOfType<PlayerPressure>(),
                startRoom
            );

            GrayboxGame game = FindObjectOfType<GrayboxGame>();
            if (game != null)
            {
                game.Oni = controller;
            }
        }

        private void CreateExit()
        {
            Room exitRoom = rooms[new Vector2Int(GridWidth - 1, GridHeight - 1)];

            GameObject exitRoot = new GameObject("Exit");
            exitRoot.transform.position = exitRoom.Center;

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visual.name = "ExitMarker";
            visual.transform.SetParent(exitRoot.transform, false);
            visual.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            visual.transform.localScale = new Vector3(2f, 0.08f, 2f);
            visual.GetComponent<Renderer>().sharedMaterial = exitMaterial;

            Collider visualCollider = visual.GetComponent<Collider>();
            if (visualCollider != null)
            {
                Destroy(visualCollider);
            }

            BoxCollider trigger = exitRoot.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(3f, 3f, 3f);
            trigger.center = new Vector3(0f, 1.5f, 0f);
            exitRoot.AddComponent<ExitTrigger>();
        }

        private void CreateLighting()
        {
            GameObject lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.95f, 0.88f);
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(55f, -35f, 0f);

            foreach (Room room in rooms.Values)
            {
                GameObject roomLightObject = new GameObject("RoomLight");
                roomLightObject.transform.SetParent(room.transform, false);
                roomLightObject.transform.localPosition = new Vector3(0f, 3.4f, 0f);

                Light roomLight = roomLightObject.AddComponent<Light>();
                roomLight.type = LightType.Point;
                roomLight.range = 12f;
                roomLight.intensity = 0.65f;
                roomLight.color = new Color(1f, 0.82f, 0.62f);
                roomLight.shadows = LightShadows.None;
            }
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
    }
}
