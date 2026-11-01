using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Draws what the oni can see as a translucent fan on the floor: the vision cone, cut short by anything that blocks
    /// sight (walls, closed door leaves). The fan only shows the nearest part of the real range so it stays readable.
    /// </summary>
    public class OniVisionFan : MonoBehaviour
    {
        public int RayCount = 24;
        public float VisualRange = 14f;
        public float FloorHeight = 0.06f;

        private static readonly Color PatrolColor = new Color(1f, 0.85f, 0.2f);
        private static readonly Color InvestigateColor = new Color(1f, 0.5f, 0.1f);
        private static readonly Color ChaseColor = new Color(1f, 0.1f, 0.1f);
        private static readonly Color AmbushColor = new Color(0.3f, 0.55f, 1f);

        private OniController oni;
        private GameObject fanObject;
        private Vector3[] vertices;
        private Color[] colors;
        private Mesh mesh;

        public int FanLayer => fanObject != null ? fanObject.layer : -1;

        public Mesh Mesh => mesh ?? (mesh = new Mesh { name = "OniVisionFan" });

        public void Setup(OniController controller, Material material)
        {
            oni = controller;
            vertices = new Vector3[RayCount + 2];
            colors = new Color[RayCount + 2];

            int[] triangles = new int[RayCount * 3];
            for (int i = 0; i < RayCount; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 2;
                triangles[i * 3 + 2] = i + 1;
            }

            Mesh.MarkDynamic();
            Mesh.vertices = vertices;
            Mesh.triangles = triangles;

            // World-space mesh on its own object so it does not turn or tilt with the oni.
            fanObject = new GameObject("VisionFan_" + name);
            fanObject.layer = GrayboxLayers.Oni;
            fanObject.AddComponent<MeshFilter>().sharedMesh = Mesh;
            MeshRenderer meshRenderer = fanObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        private void LateUpdate()
        {
            if (oni == null || fanObject == null)
            {
                return;
            }

            Vector3 eye = oni.EyePosition;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward.Normalize();
            float half = oni.Tuning.VisionHalfAngleDegrees;

            Color tint;
            switch (oni.State)
            {
                case HideNSeek.Core.OniState.Chase:
                    tint = ChaseColor;
                    break;
                case HideNSeek.Core.OniState.Investigate:
                    tint = InvestigateColor;
                    break;
                case HideNSeek.Core.OniState.Ambush:
                    tint = AmbushColor;
                    break;
                default:
                    tint = PatrolColor;
                    break;
            }

            vertices[0] = new Vector3(eye.x, FloorHeight, eye.z);
            float strength = oni.Stamina.IsExhausted ? 0.4f : 1f;
            colors[0] = new Color(tint.r, tint.g, tint.b, 0.38f * strength);

            for (int i = 0; i <= RayCount; i++)
            {
                float angle = -half + 2f * half * i / RayCount;
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;
                float distance = VisualRange;
                if (OniController.LinecastIgnoringSelf(oni.transform, eye, eye + direction * VisualRange, out RaycastHit hit))
                {
                    distance = hit.distance;
                }

                // Clip vision fan against smoke clouds so visual projection respects vision occlusion
                Vector3 rayEnd = eye + direction * distance;
                if (SmokeCloud.IsObscured(eye, rayEnd))
                {
                    for (float step = 0.8f; step < distance; step += 0.8f)
                    {
                        if (SmokeCloud.IsObscured(eye, eye + direction * step))
                        {
                            distance = step;
                            break;
                        }
                    }
                }

                vertices[i + 1] = new Vector3(eye.x + direction.x * distance, FloorHeight, eye.z + direction.z * distance);
                colors[i + 1] = new Color(tint.r, tint.g, tint.b, 0.07f * strength);
            }

            Mesh.vertices = vertices;
            Mesh.colors = colors;
            Mesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (fanObject != null)
            {
                Destroy(fanObject);
            }
        }
    }
}
