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

            // Trigger collider
            SphereCollider trigger = gameObject.AddComponent<SphereCollider>();
            trigger.radius = 1.4f;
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

        private void OnTriggerStay(Collider other)
        {
            PlayerRig rig = other.GetComponentInParent<PlayerRig>();
            if (rig == null || !rig.IsActive)
            {
                return;
            }

            // If player's inventory slot is empty, auto-pickup or hint
            if (rig.Inventory != null && !rig.Inventory.HasItem)
            {
                rig.Inventory.TryEquip(Type);
                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayWin();
                }

                Destroy(gameObject);
            }
        }
    }
}
