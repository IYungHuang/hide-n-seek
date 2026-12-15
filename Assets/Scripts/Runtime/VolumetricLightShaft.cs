using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Ultra-lightweight fake volumetric light cone (Dead Space / Prey style dust-filled light shaft)
    /// attached directly to a spotlight. Uses Unity's built-in Sprites/Default shader with additive blending
    /// and smooth vertex-alpha falloff so it works reliably in StandaloneOSX builds with zero shadow cost.
    /// </summary>
    public static class VolumetricLightShaft
    {
        private static Material additiveBeamMaterial;

        public static GameObject AttachToSpotlight(
            Transform spotlightTransform,
            float length,
            float topRadius,
            float bottomRadius,
            Color color,
            float peakAlpha = 0.085f)
        {
            if (spotlightTransform == null || length <= 0.1f)
            {
                return null;
            }

            var go = new GameObject("VolumetricLightShaft");
            go.layer = GrayboxLayers.Ceiling; // Hidden from top-down map/god cameras
            go.transform.SetParent(spotlightTransform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;

            Mesh mesh = BuildFrustumConeMesh(length, topRadius, bottomRadius, color, peakAlpha, radialSegments: 16);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetAdditiveBeamMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            go.AddComponent<OwnedMeshCleaner>().Mesh = mesh;
            return go;
        }

        private static Mesh BuildFrustumConeMesh(
            float length,
            float topRadius,
            float bottomRadius,
            Color color,
            float peakAlpha,
            int radialSegments)
        {
            // 3 longitudinal rings: top (0), upper-mid (0.18, peak glow), bottom (1.0, fade to 0)
            float[] zFracs = { 0.0f, 0.16f, 0.58f, 1.0f };
            float[] aFracs = { 0.35f, 1.0f, 0.42f, 0.0f };
            int rings = zFracs.Length;
            int vertsPerRing = radialSegments + 1;

            var verts = new Vector3[rings * vertsPerRing];
            var colors = new Color[rings * vertsPerRing];
            var uvs = new Vector2[rings * vertsPerRing];
            var tris = new int[(rings - 1) * radialSegments * 6];

            for (int r = 0; r < rings; r++)
            {
                float z = zFracs[r] * length;
                float radius = Mathf.Lerp(topRadius, bottomRadius, zFracs[r]);
                Color c = new Color(color.r, color.g, color.b, peakAlpha * aFracs[r]);

                for (int s = 0; s <= radialSegments; s++)
                {
                    float u = (float)s / radialSegments;
                    float ang = u * Mathf.PI * 2f;
                    int idx = r * vertsPerRing + s;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * radius, Mathf.Sin(ang) * radius, z);
                    colors[idx] = c;
                    uvs[idx] = new Vector2(u, zFracs[r]);
                }
            }

            int ti = 0;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < radialSegments; s++)
                {
                    int a = r * vertsPerRing + s;
                    int b = a + 1;
                    int c = a + vertsPerRing;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = "VolumetricShaftCone" };
            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material GetAdditiveBeamMaterial()
        {
            if (additiveBeamMaterial != null)
            {
                return additiveBeamMaterial;
            }

            Shader shader = Shader.Find("HideNSeek/VolumetricLightShaft");
            if (shader != null)
            {
                var mat = new Material(shader) { name = "Mat_VolumetricLightShaft" };
                mat.SetColor("_Color", Color.white);
                mat.SetFloat("_Intensity", 1.0f);
                mat.SetFloat("_EdgePower", 2.3f);
                mat.SetFloat("_SoftFade", 1.5f);
                mat.SetFloat("_NearFade", 2.2f);
                mat.SetFloat("_DustStrength", 0.45f);
                additiveBeamMaterial = mat;
                return mat;
            }

            // Fallback if shader missing
            Shader fallback = Shader.Find("Sprites/Default");
            var fmat = new Material(fallback) { name = "Mat_VolumetricLightShaft_Fallback" };
            fmat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            fmat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            fmat.SetInt("_ZWrite", 0);
            fmat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Back);
            fmat.renderQueue = 3100;
            additiveBeamMaterial = fmat;
            return fmat;
        }

        private sealed class OwnedMeshCleaner : MonoBehaviour
        {
            public Mesh Mesh;
            private void OnDestroy()
            {
                if (Mesh != null) DestroyImmediate(Mesh);
            }
        }
    }
}
