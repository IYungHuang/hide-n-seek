using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Batched procedural narrative decal layer per room using a single shared 2K 2x2 RGBA atlas
    /// (<c>Resources/Terrain/Textures/NarrativeDecalAtlas</c>): blood drag streaks, wall rust leaks,
    /// ash/oil scorch rings, and scratch grime. Zero colliders; parented to <see cref="Room"/> for B-029 moves.
    /// </summary>
    public sealed class RoomNarrativeDecals : MonoBehaviour
    {
        private static Material sharedDecalMaterial;
        private Mesh ownedMesh;
        private GameObject decalObj;

        public static RoomNarrativeDecals BuildFor(Room room, RoomArchetypeId archetype, int seed, float hexRadius = 7.5f, float wallThickness = 0.5f, int openEdgeMask = 0)
        {
            if (room == null)
            {
                return null;
            }

            RoomNarrativeDecals comp = room.GetComponent<RoomNarrativeDecals>() ?? room.gameObject.AddComponent<RoomNarrativeDecals>();
            comp.Rebuild(archetype, seed, hexRadius, wallThickness, openEdgeMask);
            return comp;
        }

        public void Rebuild(RoomArchetypeId archetype, int seed, float hexRadius, float wallThickness, int openEdgeMask = 0)
        {
            Clear();
            Material mat = GetMaterial();
            if (mat == null)
            {
                return;
            }

            uint state = (uint)(seed * 2654435761u + 1013904223u);
            var verts = new List<Vector3>(64);
            var norms = new List<Vector3>(64);
            var uvs = new List<Vector2>(64);
            var tris = new List<int>(96);

            float wallInnerInset = Mathf.Max(0.05f, wallThickness * 0.5f);

            // 1. Floor narrative decals (y = 0.015m, never z-fighting with hex floor)
            int floorCount = archetype == RoomArchetypeId.Utility ? 2 : 3;
            for (int i = 0; i < floorCount; i++)
            {
                float angle = Next01(ref state) * Mathf.PI * 2f;
                float dist = Mathf.Lerp(1.2f, hexRadius * 0.52f, Next01(ref state));
                Vector3 pos = new Vector3(Mathf.Cos(angle) * dist, 0.015f, Mathf.Sin(angle) * dist);
                float yaw = Next01(ref state) * 360f;
                float size = Mathf.Lerp(1.5f, 2.8f, Next01(ref state));

                // Quadrant selection by room narrative
                int qx, qy;
                if (archetype == RoomArchetypeId.QuarantineWard && i < 2)
                {
                    qx = 0; qy = 1; // Top-left in UV (y=1..0 flipped): dried blood streak
                }
                else if (archetype == RoomArchetypeId.SubterraneanChapel)
                {
                    qx = 0; qy = 0; // Ash/wax dark ring
                }
                else
                {
                    bool blood = (NextHash(ref state) & 3) == 0;
                    qx = 0; qy = blood ? 1 : 0;
                }

                AddDecalQuad(verts, norms, uvs, tris, pos, Quaternion.Euler(90f, yaw, 0f), size, size, qx, qy);
            }

            // 2. Wall rust leaks & scratch grime on fixed wall panels (avoiding doorway openings)
            int wallDecals = 3;
            int startEdge = (int)(NextHash(ref state) % 6);
            for (int i = 0; i < wallDecals; i++)
            {
                int e = (startEdge + i * 2) % 6;
                if ((openEdgeMask & (1 << e)) != 0)
                {
                    continue;
                }
                float aRad = Mathf.Deg2Rad * (30f + e * 60f);
                float bRad = Mathf.Deg2Rad * (30f + (e + 1) * 60f);
                Vector3 a = new Vector3(Mathf.Cos(aRad), 0f, Mathf.Sin(aRad)) * hexRadius;
                Vector3 b = new Vector3(Mathf.Cos(bRad), 0f, Mathf.Sin(bRad)) * hexRadius;
                Vector3 mid = (a + b) * 0.5f;
                Vector3 along = (b - a).normalized;
                Vector3 inward = (-mid).normalized;

                float side = (NextHash(ref state) & 1) == 0 ? -1f : 1f;
                float alongOffset = side * Mathf.Min(2.35f, hexRadius * 0.31f);
                bool isLeak = i != 2;
                float yPos = isLeak ? Mathf.Lerp(2.4f, 3.1f, Next01(ref state)) : Mathf.Lerp(1.1f, 1.8f, Next01(ref state));
                Vector3 pos = mid + along * alongOffset + inward * (wallInnerInset + 0.009f) + Vector3.up * yPos;
                Quaternion rot = Quaternion.LookRotation(-inward, Vector3.up);

                float w = isLeak ? Mathf.Lerp(1.1f, 1.6f, Next01(ref state)) : Mathf.Lerp(0.95f, 1.35f, Next01(ref state));
                float h = isLeak ? Mathf.Lerp(1.6f, 2.3f, Next01(ref state)) : Mathf.Lerp(0.85f, 1.25f, Next01(ref state));
                int qx = 1;
                int qy = isLeak ? 1 : 0; // (1,1)=rust leak, (1,0)=scratch grime
                AddDecalQuad(verts, norms, uvs, tris, pos, rot, w, h, qx, qy);
            }

            if (verts.Count == 0)
            {
                return;
            }

            ownedMesh = new Mesh { name = "RoomNarrativeDecals" };
            ownedMesh.SetVertices(verts);
            ownedMesh.SetNormals(norms);
            ownedMesh.SetUVs(0, uvs);
            ownedMesh.SetTriangles(tris, 0);
            ownedMesh.RecalculateBounds();

            decalObj = new GameObject("NarrativeDecals");
            decalObj.transform.SetParent(transform, false);
            decalObj.AddComponent<MeshFilter>().sharedMesh = ownedMesh;
            MeshRenderer mr = decalObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Clear()
        {
            if (decalObj != null)
            {
                DestroyImmediate(decalObj);
                decalObj = null;
            }
            if (ownedMesh != null)
            {
                DestroyImmediate(ownedMesh);
                ownedMesh = null;
            }
        }

        private void OnDestroy() => Clear();

        private static void AddDecalQuad(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            Vector3 center, Quaternion rot, float width, float height, int qx, int qy)
        {
            int idx = verts.Count;
            float hw = width * 0.5f;
            float hh = height * 0.5f;
            Vector3 n = rot * Vector3.back; // Unity Quad front faces -Z

            verts.Add(center + rot * new Vector3(-hw, -hh, 0f));
            verts.Add(center + rot * new Vector3(-hw, hh, 0f));
            verts.Add(center + rot * new Vector3(hw, hh, 0f));
            verts.Add(center + rot * new Vector3(hw, -hh, 0f));
            for (int i = 0; i < 4; i++) norms.Add(n);

            float u0 = qx * 0.5f + 0.01f;
            float u1 = (qx + 1) * 0.5f - 0.01f;
            float v0 = qy * 0.5f + 0.01f;
            float v1 = (qy + 1) * 0.5f - 0.01f;
            uvs.Add(new Vector2(u0, v0));
            uvs.Add(new Vector2(u0, v1));
            uvs.Add(new Vector2(u1, v1));
            uvs.Add(new Vector2(u1, v0));

            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }

        private static Material GetMaterial()
        {
            if (sharedDecalMaterial != null)
            {
                return sharedDecalMaterial;
            }

            Texture2D atlas = Resources.Load<Texture2D>("Terrain/Textures/NarrativeDecalAtlas");
            if (atlas == null)
            {
                return null;
            }

            var mat = new Material(Shader.Find("Standard")) { name = "Mat_NarrativeDecalAtlas" };
            mat.SetTexture("_MainTex", atlas);
            mat.color = new Color(0.92f, 0.90f, 0.88f, 0.90f);
            mat.SetFloat("_Metallic", 0.05f);
            mat.SetFloat("_Glossiness", 0.28f);
            // Fade transparency mode: depth-tested, lit, fogged, never writes depth
            mat.SetFloat("_Mode", 2f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
            mat.enableInstancing = true;

            sharedDecalMaterial = mat;
            return mat;
        }

        private static uint NextHash(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }

        private static float Next01(ref uint state) => (NextHash(ref state) & 0x00FFFFFFu) / 16777216f;
    }
}
