using System;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Interactive Exit Bunker Gate with physical sliding blast door,
    /// electronic lockbox, lockpicking progress, emergency alarm beacon, and holdout sequence.
    /// </summary>
    public class ExitGate : MonoBehaviour
    {
        public static ExitGate Instance { get; private set; }

        public ExtractionState State { get; } = new ExtractionState();
        public Room ExitRoom { get; set; }

        private Transform slidingGateTransform;
        private BoxCollider gateCollider;
        private Light consoleLed;
        private Light alarmLight;
        private Transform alarmBeaconVisual;
        private ExitTrigger exitTrigger;

        private Vector3 gateClosedPos;
        private Vector3 gateOpenPos;
        private float lastNoiseBroadcastTime = -999f;
        private float nextTickSoundTime = 0f;
        private Material consoleMat;

        private const float InteractionDistance = 3.2f;

        public static ExitGate Create(Vector3 position, Quaternion rotation, Room room, Transform parent, Material wallMat, Material exitMat)
        {
            GameObject root = new GameObject("ExitGate");
            root.transform.position = position;
            root.transform.rotation = rotation;
            root.transform.SetParent(parent, true);

            ExitGate gate = root.AddComponent<ExitGate>();
            gate.ExitRoom = room;
            gate.BuildStructure(wallMat, exitMat);
            return gate;
        }

        public static ExitGate Create(Vector3 position, Room room, Transform parent, Material wallMat, Material exitMat)
        {
            return Create(position, Quaternion.identity, room, parent, wallMat, exitMat);
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void BuildStructure(Material wallMat, Material exitMat)
        {
            Material frameMat = wallMat != null ? wallMat : MakeMaterial("GateFrameMat", new Color(0.22f, 0.24f, 0.28f));
            Material metalMat = MakeMaterial("GateBlastDoorMat", new Color(0.18f, 0.19f, 0.21f), 0.7f, 0.5f);
            Material tunnelMat = MakeMaterial("TunnelWallMat", new Color(0.20f, 0.22f, 0.25f), 0.3f, 0.4f);
            Material archMat = MakeMaterial("TunnelArchMat", new Color(0.14f, 0.15f, 0.17f), 0.6f, 0.7f);

            // --- 1. Fortified Perimeter Blast Bulkhead (Spanning 7.5m Hexagon Wall Edge) ---
            // Left Bulkhead Wall (from x = -1.45 to x = -3.75)
            GameObject wallL = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wallL.name = "Wall_ExitBulkhead_Left";
            wallL.transform.SetParent(transform, false);
            wallL.transform.localPosition = new Vector3(-2.60f, 1.8f, 0f);
            wallL.transform.localScale = new Vector3(2.30f, 3.6f, 0.6f);
            wallL.GetComponent<Renderer>().sharedMaterial = frameMat;
            wallL.layer = GrayboxLayers.TallWall;

            // Right Bulkhead Wall (from x = 1.45 to x = 3.75)
            GameObject wallR = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wallR.name = "Wall_ExitBulkhead_Right";
            wallR.transform.SetParent(transform, false);
            wallR.transform.localPosition = new Vector3(2.60f, 1.8f, 0f);
            wallR.transform.localScale = new Vector3(2.30f, 3.6f, 0.6f);
            wallR.GetComponent<Renderer>().sharedMaterial = frameMat;
            wallR.layer = GrayboxLayers.TallWall;

            // Transom Header (top to ceiling across full 7.5m edge)
            GameObject header = GameObject.CreatePrimitive(PrimitiveType.Cube);
            header.name = "Wall_ExitBulkhead_Header";
            header.transform.SetParent(transform, false);
            header.transform.localPosition = new Vector3(0f, 3.7f, 0f);
            header.transform.localScale = new Vector3(7.5f, 0.4f, 0.65f);
            header.GetComponent<Renderer>().sharedMaterial = frameMat;
            header.layer = GrayboxLayers.TallWall;

            // --- 2. Fortified Blast Gate Posts & Lintel ---
            // Left Post
            GameObject postL = GameObject.CreatePrimitive(PrimitiveType.Cube);
            postL.name = "DoorPost_Left";
            postL.transform.SetParent(transform, false);
            postL.transform.localPosition = new Vector3(-1.45f, 1.75f, 0f);
            postL.transform.localScale = new Vector3(0.5f, 3.5f, 0.8f);
            postL.GetComponent<Renderer>().sharedMaterial = archMat;
            postL.layer = GrayboxLayers.TallWall;

            // Right Post
            GameObject postR = GameObject.CreatePrimitive(PrimitiveType.Cube);
            postR.name = "DoorPost_Right";
            postR.transform.SetParent(transform, false);
            postR.transform.localPosition = new Vector3(1.45f, 1.75f, 0f);
            postR.transform.localScale = new Vector3(0.5f, 3.5f, 0.8f);
            postR.GetComponent<Renderer>().sharedMaterial = archMat;
            postR.layer = GrayboxLayers.TallWall;

            // Lintel Beam
            GameObject lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lintel.name = "DoorPost_Lintel";
            lintel.transform.SetParent(transform, false);
            lintel.transform.localPosition = new Vector3(0f, 3.55f, 0f);
            lintel.transform.localScale = new Vector3(3.4f, 0.45f, 0.85f);
            lintel.GetComponent<Renderer>().sharedMaterial = archMat;
            lintel.layer = GrayboxLayers.TallWall;

            // Sliding Blast Gate
            GameObject gateObj = new GameObject("SlidingBlastGate");
            gateObj.transform.SetParent(transform, false);
            gateClosedPos = new Vector3(0f, 1.6f, 0f);
            gateOpenPos = new Vector3(0f, 4.6f, 0f);
            gateObj.transform.localPosition = gateClosedPos;
            slidingGateTransform = gateObj.transform;

            GameObject doorMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            doorMesh.name = "Wall_ExitBlastDoorMesh";
            doorMesh.transform.SetParent(gateObj.transform, false);
            doorMesh.transform.localScale = new Vector3(2.45f, 3.2f, 0.22f);
            doorMesh.GetComponent<Renderer>().sharedMaterial = metalMat;
            doorMesh.layer = GrayboxLayers.TallWall;

            // Physical collider blocking passage while gate is down
            gateCollider = doorMesh.GetComponent<BoxCollider>();

            // Hazard stripes on bottom of sliding gate
            GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stripe.transform.SetParent(gateObj.transform, false);
            stripe.transform.localPosition = new Vector3(0f, -1.45f, 0f);
            stripe.transform.localScale = new Vector3(2.45f, 0.25f, 0.24f);
            Material stripeMat = MakeMaterial("HazardStripeMat", new Color(0.95f, 0.75f, 0.1f));
            stripe.GetComponent<Renderer>().sharedMaterial = stripeMat;
            Destroy(stripe.GetComponent<Collider>());

            // --- 3. Fortified Escape Airlock Tunnel Behind Gate ---
            // Tunnel Left Wall
            GameObject tunL = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tunL.name = "Wall_Tunnel_Left";
            tunL.transform.SetParent(transform, false);
            tunL.transform.localPosition = new Vector3(-1.65f, 1.75f, 4.0f);
            tunL.transform.localScale = new Vector3(0.4f, 3.5f, 8.0f);
            tunL.GetComponent<Renderer>().sharedMaterial = tunnelMat;
            tunL.layer = GrayboxLayers.TallWall;

            // Tunnel Right Wall
            GameObject tunR = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tunR.name = "Wall_Tunnel_Right";
            tunR.transform.SetParent(transform, false);
            tunR.transform.localPosition = new Vector3(1.65f, 1.75f, 4.0f);
            tunR.transform.localScale = new Vector3(0.4f, 3.5f, 8.0f);
            tunR.GetComponent<Renderer>().sharedMaterial = tunnelMat;
            tunR.layer = GrayboxLayers.TallWall;

            // Tunnel Ceiling
            GameObject tunCeil = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tunCeil.name = "Wall_Tunnel_Ceiling";
            tunCeil.transform.SetParent(transform, false);
            tunCeil.transform.localPosition = new Vector3(0f, 3.55f, 4.0f);
            tunCeil.transform.localScale = new Vector3(3.6f, 0.4f, 8.0f);
            tunCeil.GetComponent<Renderer>().sharedMaterial = tunnelMat;
            tunCeil.layer = GrayboxLayers.TallWall;

            // Tunnel Floor (solid walkway extending outside the bunker)
            GameObject tunFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tunFloor.name = "Tunnel_Floor";
            tunFloor.transform.SetParent(transform, false);
            tunFloor.transform.localPosition = new Vector3(0f, -0.05f, 4.0f);
            tunFloor.transform.localScale = new Vector3(3.6f, 0.1f, 8.0f);
            tunFloor.GetComponent<Renderer>().sharedMaterial = tunnelMat;
            tunFloor.layer = 0;

            // Tunnel End Blast Hatch (Escape Elevator / Extraction Airlock)
            GameObject tunEnd = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tunEnd.name = "Tunnel_EndHatch";
            tunEnd.transform.SetParent(transform, false);
            tunEnd.transform.localPosition = new Vector3(0f, 1.75f, 8.0f);
            tunEnd.transform.localScale = new Vector3(3.6f, 3.5f, 0.4f);
            tunEnd.GetComponent<Renderer>().sharedMaterial = metalMat;
            tunEnd.layer = GrayboxLayers.TallWall;

            // 3 Industrial Arch Ribs inside tunnel
            for (int r = 1; r <= 3; r++)
            {
                float z = r * 2.2f;
                GameObject ribL = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ribL.transform.SetParent(transform, false);
                ribL.transform.localPosition = new Vector3(-1.48f, 1.75f, z);
                ribL.transform.localScale = new Vector3(0.18f, 3.4f, 0.35f);
                ribL.GetComponent<Renderer>().sharedMaterial = archMat;
                Destroy(ribL.GetComponent<Collider>());

                GameObject ribR = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ribR.transform.SetParent(transform, false);
                ribR.transform.localPosition = new Vector3(1.48f, 1.75f, z);
                ribR.transform.localScale = new Vector3(0.18f, 3.4f, 0.35f);
                ribR.GetComponent<Renderer>().sharedMaterial = archMat;
                Destroy(ribR.GetComponent<Collider>());

                GameObject ribTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ribTop.transform.SetParent(transform, false);
                ribTop.transform.localPosition = new Vector3(0f, 3.38f, z);
                ribTop.transform.localScale = new Vector3(3.14f, 0.18f, 0.35f);
                ribTop.GetComponent<Renderer>().sharedMaterial = archMat;
                Destroy(ribTop.GetComponent<Collider>());
            }

            // --- 4. Tunnel Interior Safe Lighting (Golden Extraction Lamps) ---
            GameObject safeLightObj1 = new GameObject("TunnelSafeLight_Mid");
            safeLightObj1.transform.SetParent(transform, false);
            safeLightObj1.transform.localPosition = new Vector3(0f, 3.0f, 3.0f);
            Light safeLight1 = safeLightObj1.AddComponent<Light>();
            safeLight1.type = LightType.Point;
            safeLight1.range = 8f;
            safeLight1.color = new Color(1.0f, 0.88f, 0.55f);
            safeLight1.intensity = 2.4f;

            GameObject safeLightObj2 = new GameObject("TunnelSafeLight_Deep");
            safeLightObj2.transform.SetParent(transform, false);
            safeLightObj2.transform.localPosition = new Vector3(0f, 3.0f, 6.5f);
            Light safeLight2 = safeLightObj2.AddComponent<Light>();
            safeLight2.type = LightType.Point;
            safeLight2.range = 8f;
            safeLight2.color = new Color(0.7f, 1.0f, 0.65f); // Green safety beacon at extraction end
            safeLight2.intensity = 2.2f;

            // --- 5. Electronic Lockbox Console on right post ---
            GameObject consoleObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            consoleObj.name = "Console";
            consoleObj.transform.SetParent(transform, false);
            consoleObj.transform.localPosition = new Vector3(1.15f, 1.3f, -0.42f);
            consoleObj.transform.localScale = new Vector3(0.26f, 0.38f, 0.16f);
            consoleMat = MakeMaterial("ConsoleMat", new Color(0.12f, 0.12f, 0.14f));
            consoleObj.GetComponent<Renderer>().sharedMaterial = consoleMat;
            Destroy(consoleObj.GetComponent<Collider>());

            // LED Status Light on console
            GameObject ledObj = new GameObject("ConsoleLED");
            ledObj.transform.SetParent(consoleObj.transform, false);
            ledObj.transform.localPosition = new Vector3(0f, 0.25f, -0.55f);
            consoleLed = ledObj.AddComponent<Light>();
            consoleLed.type = LightType.Point;
            consoleLed.range = 2.2f;
            consoleLed.color = Color.red;
            consoleLed.intensity = 1.6f;

            // Alarm Siren Beacon on top of lintel
            GameObject beaconRoot = new GameObject("AlarmBeacon");
            beaconRoot.transform.SetParent(transform, false);
            beaconRoot.transform.localPosition = new Vector3(0f, 4.05f, 0f);
            alarmBeaconVisual = beaconRoot.transform;

            GameObject beaconHousing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beaconHousing.transform.SetParent(beaconRoot.transform, false);
            beaconHousing.transform.localScale = new Vector3(0.35f, 0.2f, 0.35f);
            Material beaconMat = MakeMaterial("BeaconHousingMat", new Color(0.85f, 0.1f, 0.08f), 0.3f, 0.8f);
            beaconHousing.GetComponent<Renderer>().sharedMaterial = beaconMat;
            Destroy(beaconHousing.GetComponent<Collider>());

            GameObject alarmLightObj = new GameObject("AlarmLight");
            alarmLightObj.transform.SetParent(beaconRoot.transform, false);
            alarmLight = alarmLightObj.AddComponent<Light>();
            alarmLight.type = LightType.Point;
            alarmLight.range = 20f;
            alarmLight.color = new Color(1f, 0.08f, 0.05f);
            alarmLight.intensity = 0f;

            // --- 6. Escape Trigger Zone Deep Inside the Tunnel ---
            GameObject triggerObj = new GameObject("ExitTriggerZone");
            triggerObj.transform.SetParent(transform, false);
            triggerObj.transform.localPosition = new Vector3(0f, 0f, 3.8f);

            GameObject floorPad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floorPad.name = "FloorPad";
            floorPad.transform.SetParent(triggerObj.transform, false);
            floorPad.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            floorPad.transform.localScale = new Vector3(2.6f, 0.06f, 5.5f);
            floorPad.GetComponent<Renderer>().sharedMaterial = exitMat;
            floorPad.layer = GrayboxLayers.MapExit;
            Destroy(floorPad.GetComponent<Collider>());

            BoxCollider boxTrigger = triggerObj.AddComponent<BoxCollider>();
            boxTrigger.isTrigger = true;
            boxTrigger.size = new Vector3(2.8f, 3.2f, 6.0f);
            boxTrigger.center = new Vector3(0f, 1.6f, 0f);
            exitTrigger = triggerObj.AddComponent<ExitTrigger>();
        }

        private Material MakeMaterial(string name, Color color, float gloss = 0.4f, float metallic = 0.5f)
        {
            Material mat = new Material(Shader.Find("Standard"))
            {
                name = name,
                color = color
            };
            mat.SetFloat("_Glossiness", gloss);
            mat.SetFloat("_Metallic", metallic);
            return mat;
        }

        private void Update()
        {
            if (GrayboxGame.Instance == null || !GrayboxGame.Instance.IsSimulationRunning)
            {
                return;
            }

            // Find closest active player
            PlayerRig closestRig = null;
            float closestDist = float.MaxValue;
            foreach (PlayerRig rig in GrayboxGame.Instance.Players)
            {
                if (rig == null || !rig.IsInPlay) continue;
                float d = Vector3.Distance(transform.position, rig.transform.position);
                if (d < closestDist)
                {
                    closestDist = d;
                    closestRig = rig;
                }
            }

            bool inRange = closestRig != null && closestDist <= InteractionDistance;
            bool isInteracting = false;
            IsActivelyLockpicking = false;
            ActiveLockpicker = null;

            if (inRange && (State.Stage == ExtractionStage.Locked || State.Stage == ExtractionStage.Lockpicking))
            {
                isInteracting = Input.GetKey(KeyCode.E) || (closestRig.Controller != null && closestRig.Controller.CurrentFrame.Interact);

                int pins = closestRig.HairpinCount;
                bool hasToolkit = closestRig.HasLockpickKit;

                State.UpdateLockpicking(Time.deltaTime, isInteracting, hasToolkit, ref pins, out bool justUnlocked);
                closestRig.HairpinCount = pins;

                if (isInteracting && State.Stage == ExtractionStage.Lockpicking)
                {
                    IsActivelyLockpicking = true;
                    ActiveLockpicker = closestRig;
                    consoleLed.color = new Color(1f, 0.65f, 0.1f);
                    consoleLed.intensity = 2.2f;

                    if (Time.time >= nextTickSoundTime)
                    {
                        if (GrayboxAudio.Instance != null)
                        {
                            GrayboxAudio.Instance.PlayLockpickTick();
                        }
                        nextTickSoundTime = Time.time + (hasToolkit ? 0.15f : 0.28f);
                    }
                }
                else
                {
                    consoleLed.color = Color.red;
                    consoleLed.intensity = 1.4f;
                }

                if (justUnlocked)
                {
                    OnLockSuccess();
                }
            }

            if (State.Stage == ExtractionStage.Opening)
            {
                State.UpdateGate(Time.deltaTime, out bool justOpened);

                if (slidingGateTransform != null)
                {
                    slidingGateTransform.localPosition = Vector3.Lerp(gateClosedPos, gateOpenPos, State.GateOpenRatio);
                }

                if (alarmLight != null)
                {
                    alarmLight.intensity = Mathf.PingPong(Time.time * 7f, 1f) * 3.5f;
                }
                if (alarmBeaconVisual != null)
                {
                    alarmBeaconVisual.Rotate(Vector3.up, 360f * Time.deltaTime, Space.World);
                }

                // Dramatic emergency red strobe lighting across the exit room
                if (ExitRoom != null)
                {
                    Light[] roomLights = ExitRoom.GetComponentsInChildren<Light>();
                    float pulse = Mathf.PingPong(Time.time * 6f, 1f);
                    for (int i = 0; i < roomLights.Length; i++)
                    {
                        if (roomLights[i] != null && roomLights[i] != consoleLed && roomLights[i] != alarmLight)
                        {
                            roomLights[i].color = Color.Lerp(new Color(1f, 0.15f, 0.1f), new Color(0.35f, 0.05f, 0.05f), pulse);
                            roomLights[i].intensity = Mathf.Lerp(1.2f, 2.8f, pulse);
                        }
                    }
                }

                // Periodically alert onis during holdout countdown
                if (Time.time - lastNoiseBroadcastTime >= 1.4f)
                {
                    BroadcastAlarmNoise();
                }

                if (justOpened)
                {
                    OnGateOpened();
                }
            }
            else if (State.Stage == ExtractionStage.Escaping)
            {
                if (slidingGateTransform != null)
                {
                    slidingGateTransform.localPosition = gateOpenPos;
                }
                if (gateCollider != null && gateCollider.enabled)
                {
                    gateCollider.enabled = false;
                }
                if (consoleLed != null)
                {
                    consoleLed.color = new Color(0.1f, 1f, 0.4f);
                    consoleLed.intensity = 2.5f;
                }
                if (alarmLight != null)
                {
                    alarmLight.color = new Color(0.2f, 1f, 0.4f);
                    alarmLight.intensity = 1.8f;
                }

                // Safe green illumination in the exit room when escaped
                if (ExitRoom != null)
                {
                    Light[] roomLights = ExitRoom.GetComponentsInChildren<Light>();
                    for (int i = 0; i < roomLights.Length; i++)
                    {
                        if (roomLights[i] != null && roomLights[i] != consoleLed && roomLights[i] != alarmLight)
                        {
                            roomLights[i].color = new Color(0.6f, 1.0f, 0.7f);
                            roomLights[i].intensity = 2.0f;
                        }
                    }
                }
            }
        }

        private void OnLockSuccess()
        {
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayLockSuccess();
                GrayboxAudio.Instance.PlayAlarmSiren();
            }

            if (GrayboxGame.Instance != null && GrayboxGame.Instance.Onis != null)
            {
                foreach (var oni in GrayboxGame.Instance.Onis)
                {
                    if (oni != null)
                    {
                        oni.TriggerRoar();
                    }
                }
            }

            BroadcastAlarmNoise();
        }

        private void BroadcastAlarmNoise()
        {
            lastNoiseBroadcastTime = Time.time;
            if (GrayboxGame.Instance != null && GrayboxGame.Instance.Map != null && ExitRoom != null)
            {
                RoomId id = RoomMap.ToId(ExitRoom);
                GrayboxGame.Instance.Map.NoiseLog.Add(id, id, 100f, transform.position, null);
            }
        }

        private void OnGateOpened()
        {
            if (gateCollider != null)
            {
                gateCollider.enabled = false;
            }

            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.StopAlarmSiren();
                GrayboxAudio.Instance.PlayGateOpened();
            }
        }

        public bool IsActivelyLockpicking { get; private set; }
        public PlayerRig ActiveLockpicker { get; private set; }

        public bool IsPlayerInRange(PlayerRig rig)
        {
            if (rig == null) return false;
            return Vector3.Distance(transform.position, rig.transform.position) <= InteractionDistance;
        }

        public void ResetGate()
        {
            State.Reset();
            if (slidingGateTransform != null)
            {
                slidingGateTransform.localPosition = gateClosedPos;
            }
            if (gateCollider != null)
            {
                gateCollider.enabled = true;
            }
            if (consoleLed != null)
            {
                consoleLed.color = Color.red;
                consoleLed.intensity = 1.4f;
            }
            if (alarmLight != null)
            {
                alarmLight.intensity = 0f;
                alarmLight.color = new Color(1f, 0.08f, 0.05f);
            }
        }
    }
}
