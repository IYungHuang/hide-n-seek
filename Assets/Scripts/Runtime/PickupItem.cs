using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public class PickupItem : MonoBehaviour
    {
        public PickupType Type = PickupType.None;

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
            basePosition = transform.position;

            if (visualRoot != null)
            {
                Destroy(visualRoot.gameObject);
                visualRoot = null;
            }

            // Ensure Kinematic Rigidbody exists so CharacterController reliably triggers PhysX events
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
            transform.position = basePosition + Vector3.up * bob;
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
            PlayerRig rig = other.GetComponentInParent<PlayerRig>();
            if (rig == null || !rig.IsActive || rig.Inventory == null)
            {
                return;
            }

            // If player's inventory slot is empty, auto-pickup immediately
            if (!rig.Inventory.HasItem)
            {
                rig.Inventory.TryEquip(Type);
                rig.LastAcquiredItem = Type;
                rig.LastAcquiredTime = Time.time;
                if (rig.NearbyPickup == this)
                {
                    rig.NearbyPickup = null;
                }

                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayWin();
                }

                Destroy(gameObject);
                return;
            }

            // If player already has an item, allow pressing E to swap!
            if (Input.GetKeyDown(KeyCode.E))
            {
                PickupType oldType = rig.Inventory.Slot;
                rig.Inventory.TryEquip(Type);
                rig.LastAcquiredItem = Type;
                rig.LastAcquiredTime = Time.time;
                Type = oldType;
                BuildVisuals();
                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayWin();
                }
            }
        }
    }
}
