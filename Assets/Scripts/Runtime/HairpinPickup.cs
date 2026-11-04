using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Collectible bobby pin / lockpick pin scattered across the maze.
    /// Collected by walking over or into its trigger area. Does not occupy the player's tactical item slot.
    /// </summary>
    public class HairpinPickup : MonoBehaviour
    {
        private Transform visualRoot;
        private Light itemLight;
        private Vector3 basePosition;
        private float rotationSpeed = 75f;
        private float bobFrequency = 2.8f;
        private float bobAmplitude = 0.06f;

        public static HairpinPickup Create(Vector3 position, Transform parent)
        {
            GameObject obj = new GameObject("Pickup_Hairpin");
            obj.transform.position = position + Vector3.up * 0.35f;
            obj.transform.SetParent(parent, true);

            HairpinPickup pickup = obj.AddComponent<HairpinPickup>();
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

            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
            }

            SphereCollider trigger = GetComponent<SphereCollider>();
            if (trigger == null)
            {
                trigger = gameObject.AddComponent<SphereCollider>();
            }
            trigger.radius = 1.3f;
            trigger.isTrigger = true;

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(transform, false);
            visualRoot = visual.transform;

            Color goldColor = new Color(1.0f, 0.85f, 0.3f);
            Material pinMat = MakeGlowMaterial("HairpinMat", goldColor);

            // Slender straight leg
            GameObject leg1 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            leg1.transform.SetParent(visual.transform, false);
            leg1.transform.localPosition = new Vector3(-0.02f, 0f, 0f);
            leg1.transform.localScale = new Vector3(0.018f, 0.16f, 0.018f);
            leg1.GetComponent<MeshRenderer>().sharedMaterial = pinMat;
            Destroy(leg1.GetComponent<Collider>());

            // Wavy leg / second prong
            GameObject leg2 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            leg2.transform.SetParent(visual.transform, false);
            leg2.transform.localPosition = new Vector3(0.02f, 0f, 0f);
            leg2.transform.localScale = new Vector3(0.018f, 0.16f, 0.018f);
            leg2.GetComponent<MeshRenderer>().sharedMaterial = pinMat;
            Destroy(leg2.GetComponent<Collider>());

            // Loop head
            GameObject loop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            loop.transform.SetParent(visual.transform, false);
            loop.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            loop.transform.localScale = new Vector3(0.055f, 0.035f, 0.055f);
            loop.GetComponent<MeshRenderer>().sharedMaterial = pinMat;
            Destroy(loop.GetComponent<Collider>());

            // Gentle point light
            GameObject lightObj = new GameObject("Light");
            lightObj.transform.SetParent(visual.transform, false);
            lightObj.transform.localPosition = Vector3.up * 0.1f;
            itemLight = lightObj.AddComponent<Light>();
            itemLight.type = LightType.Point;
            itemLight.color = goldColor;
            itemLight.range = 2.6f;
            itemLight.intensity = 1.4f;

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

        private Material MakeGlowMaterial(string name, Color color)
        {
            Material mat = new Material(Shader.Find("Standard"))
            {
                name = name,
                color = color
            };
            mat.SetFloat("_Metallic", 0.85f);
            mat.SetFloat("_Glossiness", 0.85f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 0.35f);
            return mat;
        }

        private void Update()
        {
            if (visualRoot == null) return;

            visualRoot.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);
            float bob = Mathf.Sin(Time.time * bobFrequency) * bobAmplitude;
            transform.localPosition = basePosition + Vector3.up * bob;
        }

        private void OnTriggerEnter(Collider other)
        {
            PlayerRig rig = other.GetComponentInParent<PlayerRig>();
            if (rig != null && rig.IsActive)
            {
                rig.HairpinCount++;
                rig.LastAcquiredTime = Time.time;

                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayLockpickTick();
                }

                Destroy(gameObject);
            }
        }
    }
}
