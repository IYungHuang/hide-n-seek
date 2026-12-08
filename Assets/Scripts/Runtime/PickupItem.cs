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

            // What lies on the floor is what will be in the hand: the same model at the same size, upright and a little tilted so it reads as it turns, its middle on the pickup's point.
            ItemModel? look = ItemGrips.Model(Type);
            Mesh mesh = look != null ? Resources.Load<Mesh>("Items/" + look.Value.Mesh) : null;
            Material material = look != null ? Resources.Load<Material>("Items/" + look.Value.Material) : null;
            if (mesh != null && material != null)
            {
                GameObject model = new GameObject("Model");
                model.transform.SetParent(visual.transform, false);
                model.transform.localRotation = Quaternion.Euler(0f, 0f, ShownTiltDegrees);
                model.transform.localPosition = model.transform.localRotation * -mesh.bounds.center;
                model.AddComponent<MeshFilter>().sharedMesh = mesh;
                model.AddComponent<MeshRenderer>().sharedMaterial = material;
            }

            Color themeColor = GlowOf(Type);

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

        /// <summary>The item's tilt as it turns on the floor (degrees).</summary>
        private const float ShownTiltDegrees = 20f;

        /// <summary>The colour of the glow it is seen by from across a room.</summary>
        private static Color GlowOf(PickupType type)
        {
            switch (type)
            {
                case PickupType.MedicalInjector: return new Color(0.15f, 0.95f, 0.35f);
                case PickupType.AdrenalineShot: return new Color(1f, 0.55f, 0.1f);
                case PickupType.DecoyBeacon: return new Color(0.2f, 0.8f, 1f);
                case PickupType.LockpickKit: return new Color(1f, 0.78f, 0.15f);
                case PickupType.DoorJammer: return new Color(0.95f, 0.52f, 0.12f);
                case PickupType.SmokeGrenade: return new Color(0.85f, 0.88f, 0.95f);
                case PickupType.TacticalFlashlight: return new Color(1.0f, 0.92f, 0.65f);
                case PickupType.BlueKeycard: return new Color(0.2f, 0.7f, 1f);
                case PickupType.RedKeycard: return new Color(1f, 0.2f, 0.25f);
                case PickupType.ManualCrank: return new Color(0.95f, 0.75f, 0.2f);
                case PickupType.FuseCell: return new Color(0.3f, 1.0f, 0.5f);
                case PickupType.Crowbar: return new Color(0.75f, 0.8f, 0.9f);
                case PickupType.BreachGel: return new Color(1f, 0.45f, 0.15f);
                case PickupType.LayoutScanner: return new Color(0.22f, 0.88f, 0.92f);
                default: return Color.white;
            }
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

            // Held, knocked down or getting up, the hands are not free to pick anything up: a body borne down now falls face first the way the
            // blow sent its item and lay on it, and took it back as it rose (2026-11-09).
            if (rig.Grab != null && rig.Grab.IsBusy)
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
