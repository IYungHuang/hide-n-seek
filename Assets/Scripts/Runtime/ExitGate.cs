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

        public static ExitGate Create(Vector3 position, Room room, Transform parent, Material wallMat, Material exitMat)
        {
            GameObject root = new GameObject("ExitGate");
            root.transform.position = position;
            root.transform.SetParent(parent, true);

            ExitGate gate = root.AddComponent<ExitGate>();
            gate.ExitRoom = room;
            gate.BuildStructure(wallMat, exitMat);
            return gate;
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

            // Left Post
            GameObject postL = GameObject.CreatePrimitive(PrimitiveType.Cube);
            postL.name = "Post_Left";
            postL.transform.SetParent(transform, false);
            postL.transform.localPosition = new Vector3(-1.45f, 1.75f, 0f);
            postL.transform.localScale = new Vector3(0.5f, 3.5f, 0.6f);
            postL.GetComponent<Renderer>().sharedMaterial = frameMat;
            postL.layer = GrayboxLayers.TallWall;

            // Right Post
            GameObject postR = GameObject.CreatePrimitive(PrimitiveType.Cube);
            postR.name = "Post_Right";
            postR.transform.SetParent(transform, false);
            postR.transform.localPosition = new Vector3(1.45f, 1.75f, 0f);
            postR.transform.localScale = new Vector3(0.5f, 3.5f, 0.6f);
            postR.GetComponent<Renderer>().sharedMaterial = frameMat;
            postR.layer = GrayboxLayers.TallWall;

            // Lintel Beam
            GameObject lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lintel.name = "Lintel";
            lintel.transform.SetParent(transform, false);
            lintel.transform.localPosition = new Vector3(0f, 3.65f, 0f);
            lintel.transform.localScale = new Vector3(3.4f, 0.5f, 0.7f);
            lintel.GetComponent<Renderer>().sharedMaterial = frameMat;
            lintel.layer = GrayboxLayers.TallWall;

            // Sliding Blast Gate
            GameObject gateObj = new GameObject("SlidingBlastGate");
            gateObj.transform.SetParent(transform, false);
            gateClosedPos = new Vector3(0f, 1.6f, 0f);
            gateOpenPos = new Vector3(0f, 4.7f, 0f);
            gateObj.transform.localPosition = gateClosedPos;
            slidingGateTransform = gateObj.transform;

            GameObject doorMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            doorMesh.name = "DoorMesh";
            doorMesh.transform.SetParent(gateObj.transform, false);
            doorMesh.transform.localScale = new Vector3(2.45f, 3.2f, 0.2f);
            doorMesh.GetComponent<Renderer>().sharedMaterial = metalMat;
            doorMesh.layer = GrayboxLayers.TallWall;

            // Physical collider blocking passage while gate is down
            gateCollider = doorMesh.GetComponent<BoxCollider>();

            // Hazard stripes on bottom of sliding gate
            GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stripe.transform.SetParent(gateObj.transform, false);
            stripe.transform.localPosition = new Vector3(0f, -1.45f, 0f);
            stripe.transform.localScale = new Vector3(2.45f, 0.25f, 0.22f);
            Material stripeMat = MakeMaterial("HazardStripeMat", new Color(0.95f, 0.75f, 0.1f));
            stripe.GetComponent<Renderer>().sharedMaterial = stripeMat;
            Destroy(stripe.GetComponent<Collider>());

            // Electronic Lockbox Console on right post
            GameObject consoleObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            consoleObj.name = "Console";
            consoleObj.transform.SetParent(transform, false);
            consoleObj.transform.localPosition = new Vector3(1.15f, 1.3f, -0.32f);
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
            alarmLight.range = 16f;
            alarmLight.color = new Color(1f, 0.08f, 0.05f);
            alarmLight.intensity = 0f;

            // Escape Trigger & Floor Pad behind gate
            GameObject triggerObj = new GameObject("ExitTriggerZone");
            triggerObj.transform.SetParent(transform, false);
            triggerObj.transform.localPosition = new Vector3(0f, 0f, 1.4f);

            GameObject floorPad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floorPad.name = "FloorPad";
            floorPad.transform.SetParent(triggerObj.transform, false);
            floorPad.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            floorPad.transform.localScale = new Vector3(2.2f, 0.06f, 2.2f);
            floorPad.GetComponent<Renderer>().sharedMaterial = exitMat;
            floorPad.layer = GrayboxLayers.MapExit;
            Destroy(floorPad.GetComponent<Collider>());

            BoxCollider boxTrigger = triggerObj.AddComponent<BoxCollider>();
            boxTrigger.isTrigger = true;
            boxTrigger.size = new Vector3(2.5f, 3.2f, 2.5f);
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
                if (rig == null || !rig.IsActive) continue;
                float d = Vector3.Distance(transform.position, rig.transform.position);
                if (d < closestDist)
                {
                    closestDist = d;
                    closestRig = rig;
                }
            }

            bool inRange = closestRig != null && closestDist <= InteractionDistance;
            bool isInteracting = false;

            if (inRange && (State.Stage == ExtractionStage.Locked || State.Stage == ExtractionStage.Lockpicking))
            {
                isInteracting = Input.GetKey(KeyCode.E) || (closestRig.Controller != null && closestRig.Controller.CurrentFrame.Interact);

                int pins = closestRig.HairpinCount;
                bool hasToolkit = closestRig.HasLockpickKit;

                State.UpdateLockpicking(Time.deltaTime, isInteracting, hasToolkit, ref pins, out bool justUnlocked);
                closestRig.HairpinCount = pins;

                if (isInteracting && State.Stage == ExtractionStage.Lockpicking)
                {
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
            }
        }

        private void OnLockSuccess()
        {
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayLockSuccess();
                GrayboxAudio.Instance.PlayAlarmSiren();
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
