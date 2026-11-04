using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public class PickupItem : MonoBehaviour
    {
        public PickupType Type = PickupType.None;

        /// <summary>Ignored by pickups until this time (set by whoever drops it, e.g. a knockdown).</summary>
        public float LockedUntil;

        private Transform visualRoot;
        private Light itemLight;
        private Vector3 basePosition;
        private float rotationSpeed = 60f;
        private float bobFrequency = 2.5f;
        private float bobAmplitude = 0.08f;

        public static PickupItem Create(Vector3 position, PickupType type, Transform parent)
        {
            GameObject obj = new GameObject("Pickup_" + type);
            obj.transform.position = position + Vector3.up * 0.4f;
            obj.transform.SetParent(parent, true);

            PickupItem pickup = obj.AddComponent<PickupItem>();
            pickup.Type = type;
            pickup.BuildVisuals();
            return pickup;
        }

        private void BuildVisuals()
        {
            basePosition = transform.localPosition;

            if (visualRoot != null)
            {
                Destroy(visualRoot.gameObject);
                visualRoot = null;
            }

            // Ensure Kinematic Rigidbody exists so the trigger reliably sees PhysX events
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
            }

            // Trigger collider with comfortable reach radius
            SphereCollider trigger = GetComponent<SphereCollider>();
            if (trigger == null)
            {
                trigger = gameObject.AddComponent<SphereCollider>();
            }
            trigger.radius = 1.8f;
            trigger.isTrigger = true;

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(transform, false);
            visualRoot = visual.transform;

            Color themeColor;
            switch (Type)
            {
                case PickupType.MedicalInjector:
                    themeColor = new Color(0.15f, 0.95f, 0.35f); // Green
                    CreateInjectorVisual(visual.transform, themeColor);
                    break;
                case PickupType.AdrenalineShot:
                    themeColor = new Color(1f, 0.55f, 0.1f); // Orange
                    CreateAdrenalineVisual(visual.transform, themeColor);
                    break;
                case PickupType.DecoyBeacon:
                    themeColor = new Color(0.2f, 0.8f, 1f); // Cyan
                    CreateBeaconVisual(visual.transform, themeColor);
                    break;
                case PickupType.LockpickKit:
                    themeColor = new Color(1f, 0.78f, 0.15f); // Amber / Brass
                    CreateLockpickKitVisual(visual.transform, themeColor);
                    break;
                case PickupType.DoorJammer:
                    themeColor = new Color(0.95f, 0.52f, 0.12f); // Industrial Orange
                    CreateDoorJammerVisual(visual.transform, themeColor);
                    break;
                case PickupType.SmokeGrenade:
                    themeColor = new Color(0.85f, 0.88f, 0.95f); // Smoke Silver
                    CreateSmokeGrenadeVisual(visual.transform, themeColor);
                    break;
                case PickupType.TacticalFlashlight:
                    themeColor = new Color(1.0f, 0.92f, 0.65f); // Warm Flashlight
                    CreateFlashlightVisual(visual.transform, themeColor);
                    break;
                case PickupType.BlueKeycard:
                    themeColor = new Color(0.2f, 0.7f, 1f); // Cyan blue
                    CreateKeycardVisual(visual.transform, themeColor);
                    break;
                case PickupType.RedKeycard:
                    themeColor = new Color(1f, 0.2f, 0.25f); // Crimson red
                    CreateKeycardVisual(visual.transform, themeColor);
                    break;
                case PickupType.ManualCrank:
                    themeColor = new Color(0.95f, 0.75f, 0.2f); // Brass gold
                    CreateCrankVisual(visual.transform, themeColor);
                    break;
                case PickupType.FuseCell:
                    themeColor = new Color(0.3f, 1.0f, 0.5f); // High-voltage cell
                    CreateFuseVisual(visual.transform, themeColor);
                    break;
                default:
                    themeColor = Color.white;
                    break;
            }

            // Glow point light
            GameObject lightObj = new GameObject("Light");
            lightObj.transform.SetParent(visual.transform, false);
            lightObj.transform.localPosition = Vector3.up * 0.2f;
            itemLight = lightObj.AddComponent<Light>();
            itemLight.type = LightType.Point;
            itemLight.color = themeColor;
            itemLight.range = 3.5f;
            itemLight.intensity = 1.8f;

            SetLayerRecursively(gameObject, GrayboxLayers.MapPickup);
        }

        private static void SetLayerRecursively(GameObject obj, int layer)
        {
            if (obj == null) return;
            obj.layer = layer;
            foreach (Transform child in obj.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        private void CreateInjectorVisual(Transform parent, Color color)
        {
            Material mat = MakeGlowMaterial("InjectorMat", color);
            GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.transform.SetParent(parent, false);
            cyl.transform.localScale = new Vector3(0.12f, 0.25f, 0.12f);
            cyl.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Destroy(cyl.GetComponent<Collider>());

            // Cross wings
            GameObject wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wing.transform.SetParent(parent, false);
            wing.transform.localScale = new Vector3(0.25f, 0.06f, 0.06f);
            wing.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Destroy(wing.GetComponent<Collider>());
        }

        private void CreateAdrenalineVisual(Transform parent, Color color)
        {
            Material mat = MakeGlowMaterial("AdrenalineMat", color);
            GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.transform.SetParent(parent, false);
            capsule.transform.localScale = new Vector3(0.14f, 0.20f, 0.14f);
            capsule.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Destroy(capsule.GetComponent<Collider>());
        }

        private void CreateBeaconVisual(Transform parent, Color color)
        {
            Material mat = MakeGlowMaterial("BeaconMat", color);
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(parent, false);
            cube.transform.localScale = new Vector3(0.18f, 0.18f, 0.18f);
            cube.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Destroy(cube.GetComponent<Collider>());

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(parent, false);
            ring.transform.localScale = new Vector3(0.28f, 0.02f, 0.28f);
            ring.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Destroy(ring.GetComponent<Collider>());
        }

        private void CreateLockpickKitVisual(Transform parent, Color color)
        {
            Material mat = MakeGlowMaterial("LockpickKitMat", color);
            Material metalMat = MakeGlowMaterial("LockpickMetalMat", new Color(0.9f, 0.92f, 0.95f));

            // Tool pouch/case
            GameObject pouch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pouch.transform.SetParent(parent, false);
            pouch.transform.localScale = new Vector3(0.25f, 0.05f, 0.18f);
            pouch.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Destroy(pouch.GetComponent<Collider>());

            // Metallic pick handles protruding
            GameObject pick1 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pick1.transform.SetParent(parent, false);
            pick1.transform.localPosition = new Vector3(-0.06f, 0.03f, 0f);
            pick1.transform.localScale = new Vector3(0.015f, 0.14f, 0.015f);
            pick1.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            pick1.GetComponent<MeshRenderer>().sharedMaterial = metalMat;
            Destroy(pick1.GetComponent<Collider>());

            GameObject pick2 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pick2.transform.SetParent(parent, false);
            pick2.transform.localPosition = new Vector3(0.06f, 0.03f, 0f);
            pick2.transform.localScale = new Vector3(0.015f, 0.14f, 0.015f);
            pick2.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            pick2.GetComponent<MeshRenderer>().sharedMaterial = metalMat;
            Destroy(pick2.GetComponent<Collider>());
        }

        private void CreateDoorJammerVisual(Transform parent, Color color)
        {
            Material mat = MakeGlowMaterial("JammerMat", color);
            Material darkMat = MakeGlowMaterial("JammerDarkMat", new Color(0.2f, 0.22f, 0.25f));

            // Telescoping brace bar
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bar.transform.SetParent(parent, false);
            bar.transform.localScale = new Vector3(0.045f, 0.24f, 0.045f);
            bar.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
            bar.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Destroy(bar.GetComponent<Collider>());

            // Base rubber foot
            GameObject foot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            foot.transform.SetParent(parent, false);
            foot.transform.localPosition = new Vector3(0f, -0.1f, -0.1f);
            foot.transform.localScale = new Vector3(0.08f, 0.04f, 0.08f);
            foot.GetComponent<MeshRenderer>().sharedMaterial = darkMat;
            Destroy(foot.GetComponent<Collider>());
        }

        private void CreateSmokeGrenadeVisual(Transform parent, Color color)
        {
            Material mat = MakeGlowMaterial("SmokeGrenadeMat", color);
            Material capMat = MakeGlowMaterial("SmokeCapMat", new Color(0.18f, 0.55f, 0.25f));

            GameObject canister = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            canister.transform.SetParent(parent, false);
            canister.transform.localScale = new Vector3(0.11f, 0.18f, 0.11f);
            canister.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Destroy(canister.GetComponent<Collider>());

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.transform.SetParent(parent, false);
            cap.transform.localPosition = Vector3.up * 0.19f;
            cap.transform.localScale = new Vector3(0.06f, 0.04f, 0.06f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = capMat;
            Destroy(cap.GetComponent<Collider>());
        }

        private void CreateFlashlightVisual(Transform parent, Color color)
        {
            Material bodyMat = MakeGlowMaterial("FlashlightBodyMat", new Color(0.2f, 0.22f, 0.25f));
            Material lensMat = MakeGlowMaterial("FlashlightLensMat", color);

            // Flashlight barrel
            GameObject barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.transform.SetParent(parent, false);
            barrel.transform.localScale = new Vector3(0.05f, 0.22f, 0.05f);
            barrel.transform.localRotation = Quaternion.Euler(75f, 0f, 0f);
            barrel.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;
            Destroy(barrel.GetComponent<Collider>());

            // Front reflector head
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            head.transform.SetParent(parent, false);
            head.transform.localPosition = new Vector3(0f, 0.06f, 0.2f);
            head.transform.localScale = new Vector3(0.09f, 0.04f, 0.09f);
            head.transform.localRotation = Quaternion.Euler(75f, 0f, 0f);
            head.GetComponent<MeshRenderer>().sharedMaterial = lensMat;
            Destroy(head.GetComponent<Collider>());
        }

        private void CreateKeycardVisual(Transform parent, Color color)
        {
            Material baseMat = MakeGlowMaterial("KeycardBaseMat", new Color(0.12f, 0.15f, 0.18f));
            Material chipMat = MakeGlowMaterial("KeycardChipMat", color);

            GameObject card = GameObject.CreatePrimitive(PrimitiveType.Cube);
            card.transform.SetParent(parent, false);
            card.transform.localScale = new Vector3(0.20f, 0.015f, 0.30f);
            card.GetComponent<MeshRenderer>().sharedMaterial = baseMat;
            Destroy(card.GetComponent<Collider>());

            GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stripe.transform.SetParent(parent, false);
            stripe.transform.localPosition = new Vector3(0f, 0.01f, 0.06f);
            stripe.transform.localScale = new Vector3(0.16f, 0.01f, 0.08f);
            stripe.GetComponent<MeshRenderer>().sharedMaterial = chipMat;
            Destroy(stripe.GetComponent<Collider>());
        }

        private void CreateCrankVisual(Transform parent, Color color)
        {
            Material mat = MakeGlowMaterial("CrankMat", color);
            Material shaftMat = MakeGlowMaterial("CrankShaftMat", new Color(0.3f, 0.35f, 0.4f));

            GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shaft.transform.SetParent(parent, false);
            shaft.transform.localScale = new Vector3(0.04f, 0.15f, 0.04f);
            shaft.GetComponent<MeshRenderer>().sharedMaterial = shaftMat;
            Destroy(shaft.GetComponent<Collider>());

            GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arm.transform.SetParent(parent, false);
            arm.transform.localPosition = new Vector3(0.08f, 0.14f, 0f);
            arm.transform.localScale = new Vector3(0.18f, 0.03f, 0.04f);
            arm.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Destroy(arm.GetComponent<Collider>());

            GameObject knob = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            knob.transform.SetParent(parent, false);
            knob.transform.localPosition = new Vector3(0.16f, 0.20f, 0f);
            knob.transform.localScale = new Vector3(0.04f, 0.08f, 0.04f);
            knob.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Destroy(knob.GetComponent<Collider>());
        }

        private void CreateFuseVisual(Transform parent, Color color)
        {
            Material glassMat = MakeGlowMaterial("FuseGlassMat", color);
            Material capMat = MakeGlowMaterial("FuseCapMat", new Color(0.85f, 0.85f, 0.9f));

            GameObject tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tube.transform.SetParent(parent, false);
            tube.transform.localScale = new Vector3(0.07f, 0.16f, 0.07f);
            tube.GetComponent<MeshRenderer>().sharedMaterial = glassMat;
            Destroy(tube.GetComponent<Collider>());

            GameObject cap1 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap1.transform.SetParent(parent, false);
            cap1.transform.localPosition = Vector3.up * 0.16f;
            cap1.transform.localScale = new Vector3(0.08f, 0.03f, 0.08f);
            cap1.GetComponent<MeshRenderer>().sharedMaterial = capMat;
            Destroy(cap1.GetComponent<Collider>());

            GameObject cap2 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap2.transform.SetParent(parent, false);
            cap2.transform.localPosition = Vector3.down * 0.16f;
            cap2.transform.localScale = new Vector3(0.08f, 0.03f, 0.08f);
            cap2.GetComponent<MeshRenderer>().sharedMaterial = capMat;
            Destroy(cap2.GetComponent<Collider>());
        }

        private Material MakeGlowMaterial(string name, Color color)
        {
            Material mat = new Material(Shader.Find("Standard"))
            {
                name = name,
                color = color
            };
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 0.7f);
            return mat;
        }

        private void Update()
        {
            if (visualRoot == null)
            {
                return;
            }

            visualRoot.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);
            float bob = Mathf.Sin(Time.time * bobFrequency) * bobAmplitude;
            // In the parent's frame: the room it lies in may be moving.
            transform.localPosition = basePosition + Vector3.up * bob;
        }

        private void OnTriggerEnter(Collider other)
        {
            PlayerRig rig = other.GetComponentInParent<PlayerRig>();
            if (rig != null && rig.IsActive)
            {
                rig.NearbyPickup = this;
            }

            HandleInteraction(other);
        }

        private void OnTriggerStay(Collider other)
        {
            PlayerRig rig = other.GetComponentInParent<PlayerRig>();
            if (rig != null && rig.IsActive)
            {
                rig.NearbyPickup = this;
            }

            HandleInteraction(other);
        }

        private void OnTriggerExit(Collider other)
        {
            PlayerRig rig = other.GetComponentInParent<PlayerRig>();
            if (rig != null && rig.NearbyPickup == this)
            {
                rig.NearbyPickup = null;
            }
        }

        private void HandleInteraction(Collider other)
        {
            if (Time.time < LockedUntil)
            {
                return;
            }

            PlayerRig rig = other.GetComponentInParent<PlayerRig>();
            if (rig == null || !rig.IsInPlay || rig.Inventory == null)
            {
                return;
            }

            // 1. Special Mission/Key Items always go directly into the Key Pouch
            if (TacticalItemInfo.IsKeyItem(Type))
            {
                rig.Inventory.AddKeyItem(Type);
                rig.LastAcquiredItem = Type;
                rig.LastAcquiredTime = Time.time;
                if (GrayboxGame.Instance != null)
                {
                    GrayboxGame.Instance.Stats.AddItem();
                }

                if (rig.NearbyPickup == this)
                {
                    rig.NearbyPickup = null;
                }

                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayItemPickup();
                }

                Destroy(gameObject);
                return;
            }

            // 2. Tactical Gear: If backpack has any free slot (in hands or pocket), auto-pickup immediately
            if (rig.Inventory.TryAutoStore(Type, out _))
            {
                rig.LastAcquiredItem = Type;
                rig.LastAcquiredTime = Time.time;
                if (GrayboxGame.Instance != null)
                {
                    GrayboxGame.Instance.Stats.AddItem();
                }

                if (rig.NearbyPickup == this)
                {
                    rig.NearbyPickup = null;
                }

                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayItemPickup();
                }

                Destroy(gameObject);
                return;
            }

            // 3. If all 4 slots are full, allow pressing E (or Gamepad Interact) to swap with currently selected slot
            bool swapPressed = Input.GetKeyDown(KeyCode.E) || (rig.Controller != null && rig.Controller.CurrentFrame.Interact);
            if (swapPressed)
            {
                PickupType oldType = rig.Inventory.SwapCurrent(Type);
                rig.LastAcquiredItem = Type;
                rig.LastAcquiredTime = Time.time;
                if (GrayboxGame.Instance != null)
                {
                    GrayboxGame.Instance.Stats.AddItem();
                }

                Type = oldType;
                BuildVisuals();
                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayItemPickup();
                }
            }
        }
    }
}
