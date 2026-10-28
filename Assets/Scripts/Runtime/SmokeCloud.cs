using System.Collections.Generic;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Expanding tactical smoke cloud that physically obscures sight lines and breaks Oni vision cones.
    /// Dissipates after a set duration.
    /// </summary>
    public class SmokeCloud : MonoBehaviour
    {
        public static readonly List<SmokeCloud> ActiveClouds = new List<SmokeCloud>();

        public float Radius = 3.5f;
        public float Duration = 5.0f;

        private float spawnedAt;
        private Transform visualRoot;

        public static SmokeCloud Create(Vector3 position)
        {
            GameObject obj = new GameObject("TacticalSmokeCloud");
            obj.transform.position = position;

            SmokeCloud cloud = obj.AddComponent<SmokeCloud>();
            cloud.BuildVisuals();
            return cloud;
        }

        private void OnEnable()
        {
            ActiveClouds.Add(this);
        }

        private void OnDisable()
        {
            ActiveClouds.Remove(this);
        }

        private void Awake()
        {
            spawnedAt = Time.time;
        }

        private void BuildVisuals()
        {
            visualRoot = new GameObject("Visual").transform;
            visualRoot.SetParent(transform, false);

            Material smokeMat = new Material(Shader.Find("Standard"))
            {
                name = "SmokeCloudMat",
                color = new Color(0.85f, 0.88f, 0.92f, 0.65f)
            };
            smokeMat.SetFloat("_Glossiness", 0.05f);
            smokeMat.SetFloat("_Metallic", 0.0f);
            smokeMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            smokeMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            smokeMat.SetInt("_ZWrite", 0);
            smokeMat.DisableKeyword("_ALPHATEST_ON");
            smokeMat.EnableKeyword("_ALPHABLEND_ON");
            smokeMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            smokeMat.renderQueue = 3000;

            // Multi-sphere puffy cloud cluster
            System.Random rand = new System.Random(771);
            int puffs = 7;
            for (int i = 0; i < puffs; i++)
            {
                GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                puff.transform.SetParent(visualRoot, false);
                float angle = (float)(rand.NextDouble() * Mathf.PI * 2.0f);
                float dist = (float)(rand.NextDouble() * Radius * 0.55f);
                puff.transform.localPosition = new Vector3(Mathf.Cos(angle) * dist, 0.8f + (float)rand.NextDouble() * 0.8f, Mathf.Sin(angle) * dist);
                float scale = Radius * (0.8f + (float)rand.NextDouble() * 0.5f);
                puff.transform.localScale = new Vector3(scale, scale * 0.8f, scale);
                puff.GetComponent<MeshRenderer>().sharedMaterial = smokeMat;
                Destroy(puff.GetComponent<Collider>());
            }
        }

        private void Update()
        {
            float elapsed = Time.time - spawnedAt;
            if (elapsed >= Duration)
            {
                Destroy(gameObject);
                return;
            }

            if (visualRoot != null)
            {
                visualRoot.Rotate(Vector3.up, 12f * Time.deltaTime, Space.World);
                float expand = Mathf.Clamp01(elapsed / 0.8f);
                float fade = elapsed > (Duration - 1.2f) ? Mathf.Clamp01((Duration - elapsed) / 1.2f) : 1f;
                visualRoot.localScale = Vector3.one * (expand * fade);
            }
        }

        /// <summary>
        /// Returns true if the segment between eye and head is intercepted by any active smoke cloud,
        /// or if either end point sits inside a cloud.
        /// </summary>
        public static bool IsObscured(Vector3 eye, Vector3 target)
        {
            Vector3 seg = target - eye;
            float segLenSqr = seg.sqrMagnitude;
            if (segLenSqr < 0.0001f)
            {
                return false;
            }

            for (int i = 0; i < ActiveClouds.Count; i++)
            {
                SmokeCloud cloud = ActiveClouds[i];
                if (cloud == null) continue;

                Vector3 c = cloud.transform.position;
                float r = cloud.Radius;
                float rSqr = r * r;

                // Endpoints inside cloud
                if ((eye - c).sqrMagnitude <= rSqr || (target - c).sqrMagnitude <= rSqr)
                {
                    return true;
                }

                // Line segment closest point distance
                float t = Mathf.Clamp01(Vector3.Dot(c - eye, seg) / segLenSqr);
                Vector3 closest = eye + seg * t;
                if ((c - closest).sqrMagnitude <= rSqr)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
