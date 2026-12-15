using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Attaches a Plan D room archetype assignment and depth-tested wall stencil sign (e.g. D-04, P-03, R-01, W-02)
    /// flush on an interior fixed wall panel as a child of <see cref="Room"/> so landmarks travel and rotate intact
    /// with B-029 reconfiguration without ever floating or bleeding through walls.
    /// </summary>
    public sealed class RoomArchetypeTag : MonoBehaviour
    {
        public RoomArchetypeAssignment Assignment { get; private set; }
        public string StencilCode => Assignment.StencilCode;
        public RoomArchetypeId Archetype => Assignment.Archetype;

        private static readonly Dictionary<string, Material> stencilMaterialCache = new Dictionary<string, Material>();
        private static readonly Dictionary<char, string[]> GlyphMap = new Dictionary<char, string[]>
        {
            ['A'] = new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" },
            ['B'] = new[] { "11110", "10001", "10001", "11110", "10001", "10001", "11110" },
            ['C'] = new[] { "01111", "10000", "10000", "10000", "10000", "10000", "01111" },
            ['D'] = new[] { "11110", "10001", "10001", "10001", "10001", "10001", "11110" },
            ['E'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" },
            ['F'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "10000" },
            ['G'] = new[] { "01111", "10000", "10000", "10111", "10001", "10001", "01110" },
            ['H'] = new[] { "10001", "10001", "10001", "11111", "10001", "10001", "10001" },
            ['I'] = new[] { "01110", "00100", "00100", "00100", "00100", "00100", "01110" },
            ['J'] = new[] { "00111", "00010", "00010", "00010", "10010", "10010", "01100" },
            ['K'] = new[] { "10001", "10010", "10100", "11000", "10100", "10010", "10001" },
            ['L'] = new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" },
            ['M'] = new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" },
            ['N'] = new[] { "10001", "11001", "10101", "10011", "10001", "10001", "10001" },
            ['O'] = new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" },
            ['P'] = new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" },
            ['Q'] = new[] { "01110", "10001", "10001", "10001", "10101", "10010", "01101" },
            ['R'] = new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" },
            ['S'] = new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" },
            ['T'] = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" },
            ['U'] = new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" },
            ['V'] = new[] { "10001", "10001", "10001", "10001", "10001", "01010", "00100" },
            ['W'] = new[] { "10001", "10001", "10001", "10101", "10101", "11011", "10001" },
            ['X'] = new[] { "10001", "10001", "01010", "00100", "01010", "10001", "10001" },
            ['Y'] = new[] { "10001", "10001", "01010", "00100", "00100", "00100", "00100" },
            ['Z'] = new[] { "11111", "00001", "00010", "00100", "01000", "10000", "11111" },
            ['-'] = new[] { "00000", "00000", "00000", "11111", "00000", "00000", "00000" },
            ['0'] = new[] { "01110", "10001", "10011", "10101", "11001", "10001", "01110" },
            ['1'] = new[] { "00100", "01100", "00100", "00100", "00100", "00100", "01110" },
            ['2'] = new[] { "01110", "10001", "00001", "00110", "01000", "10000", "11111" },
            ['3'] = new[] { "11110", "00001", "00001", "01110", "00001", "00001", "11110" },
            ['4'] = new[] { "00010", "00110", "01010", "10010", "11111", "00010", "00010" },
            ['5'] = new[] { "11111", "10000", "11110", "00001", "00001", "10001", "01110" },
            ['6'] = new[] { "01110", "10000", "11110", "10001", "10001", "10001", "01110" },
            ['7'] = new[] { "11111", "00001", "00010", "00100", "01000", "01000", "01000" },
            ['8'] = new[] { "01110", "10001", "10001", "01110", "10001", "10001", "01110" },
            ['9'] = new[] { "01110", "10001", "10001", "01111", "00001", "00001", "01110" }
        };

        private GameObject stencilSign;

        public void Configure(RoomArchetypeAssignment assignment)
        {
            Assignment = assignment;
            BuildStencilSign();
        }

        private void BuildStencilSign()
        {
            if (stencilSign != null)
            {
                DestroyImmediate(stencilSign);
            }

            if (string.IsNullOrEmpty(Assignment.StencilCode))
            {
                return;
            }

            // Mount flush onto an actual physical fixed wall panel on this room (skips merged MegaChamber open edges and exit edges).
            Room room = GetComponent<Room>();
            const float surfaceOffset = 0.008f;
            Vector3 localPos;
            Vector3 inward;
            float signWidth = 1.15f;
            float signHeight = 0.42f;

            if (TryFindSolidWallPanel(room, out Transform wallPanel))
            {
                Vector3 wallPos = wallPanel.localPosition;
                Vector3 outward = wallPanel.localRotation * Vector3.forward;
                outward.y = 0f;
                if (outward.sqrMagnitude < 1e-4f)
                {
                    outward = new Vector3(wallPos.x, 0f, wallPos.z);
                }
                outward.Normalize();
                // Ensure outward points away from room center so inward always faces into the room.
                if (Vector3.Dot(new Vector3(wallPos.x, 0f, wallPos.z), outward) < 0f)
                {
                    outward = -outward;
                }

                inward = -outward;
                float halfThickness = wallPanel.localScale.z * 0.5f;
                float wallHeight = wallPanel.localScale.y > 0.5f ? wallPanel.localScale.y : 4.0f;
                float mountY = Mathf.Clamp(2.02f, 0.7f, Mathf.Max(1.2f, wallHeight - 0.5f));
                localPos = new Vector3(wallPos.x, mountY, wallPos.z) + inward * (halfThickness + surfaceOffset);

                float maxWidth = Mathf.Max(0.6f, wallPanel.localScale.x - 0.20f);
                if (signWidth > maxWidth)
                {
                    float scale = maxWidth / signWidth;
                    signWidth = maxWidth;
                    signHeight *= scale;
                }
            }
            else if (HasAnyBuiltEdges(room))
            {
                // Every edge on this built room is open/exit (no solid wall segment exists); never spawn a floating sign.
                return;
            }
            else
            {
                // Fallback for synthetic/unbuilt test rooms without RoomEdge geometry.
                float hexRadius = (room != null && room.Size > 0.5f) ? room.Size : 7.5f;
                const float wallInnerInset = 0.25f;
                int edgeIndex = 4;
                float aRad = Mathf.Deg2Rad * (30f + edgeIndex * 60f);
                float bRad = Mathf.Deg2Rad * (30f + (edgeIndex + 1) * 60f);
                Vector3 a = new Vector3(Mathf.Cos(aRad), 0f, Mathf.Sin(aRad)) * hexRadius;
                Vector3 b = new Vector3(Mathf.Cos(bRad), 0f, Mathf.Sin(bRad)) * hexRadius;
                Vector3 mid = (a + b) * 0.5f;
                Vector3 along = (b - a).normalized;
                inward = (-mid).normalized;
                float alongOffset = Mathf.Min(2.25f, hexRadius * 0.30f);
                localPos = mid - along * alongOffset + inward * (wallInnerInset + surfaceOffset) + Vector3.up * 2.02f;
            }

            // Unity Quad front face points along -Z, so LookRotation(-inward) faces into the room and back-face culls from behind.
            stencilSign = GameObject.CreatePrimitive(PrimitiveType.Quad);
            stencilSign.name = $"Stencil_{Assignment.StencilCode}";
            Collider col = stencilSign.GetComponent<Collider>();
            if (col != null)
            {
                DestroyImmediate(col);
            }

            stencilSign.transform.SetParent(transform, false);
            stencilSign.transform.localPosition = localPos;
            stencilSign.transform.localRotation = Quaternion.LookRotation(-inward, Vector3.up);
            stencilSign.transform.localScale = new Vector3(signWidth, signHeight, 1f);

            Renderer rend = stencilSign.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = GetStencilMaterial(Assignment.StencilCode);
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static bool TryFindSolidWallPanel(Room room, out Transform wallTransform)
        {
            wallTransform = null;
            if (room == null || room.Edges == null)
            {
                return false;
            }

            // Prefer edge 4 (legacy convention), then scan remaining hex edges for an active fixed wall segment.
            int[] order = { 4, 5, 3, 2, 1, 0 };
            const float minPanelWidth = 1.05f;
            for (int i = 0; i < order.Length; i++)
            {
                int idx = order[i];
                if (idx < 0 || idx >= room.Edges.Length)
                {
                    continue;
                }

                RoomEdge edge = room.Edges[idx];
                if (edge == null || edge.IsExit)
                {
                    continue;
                }

                if (IsUsableWallPanel(edge.WallLeft, minPanelWidth))
                {
                    wallTransform = edge.WallLeft.transform;
                    return true;
                }

                if (IsUsableWallPanel(edge.WallRight, minPanelWidth))
                {
                    wallTransform = edge.WallRight.transform;
                    return true;
                }
            }

            return false;
        }

        private static bool HasAnyBuiltEdges(Room room)
        {
            if (room == null || room.Edges == null)
            {
                return false;
            }

            for (int i = 0; i < room.Edges.Length; i++)
            {
                if (room.Edges[i] != null)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsUsableWallPanel(GameObject wall, float minWidth)
        {
            return wall != null && wall.activeInHierarchy && wall.transform.localScale.x >= minWidth;
        }

        private static Material GetStencilMaterial(string code)
        {
            if (stencilMaterialCache.TryGetValue(code, out Material cached) && cached != null)
            {
                return cached;
            }

            Texture2D tex = RenderStencilTexture(code);
            var mat = new Material(Shader.Find("Standard")) { name = $"Mat_Stencil_{code}" };
            mat.SetTexture("_MainTex", tex);
            mat.color = new Color(0.84f, 0.80f, 0.68f, 1f);
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Glossiness", 0.14f);
            // Cutout mode: writes depth, depth-tested (never bleeds through walls), fully lit and fogged like real wall paint.
            mat.SetFloat("_Mode", 1f);
            mat.SetFloat("_Cutoff", 0.45f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 2450;

            stencilMaterialCache[code] = mat;
            return mat;
        }

        private static Texture2D RenderStencilTexture(string code)
        {
            const int texW = 256;
            const int texH = 96;
            var tex = new Texture2D(texW, texH, TextureFormat.RGBA32, mipChain: true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            var pixels = new Color32[texW * texH];
            string text = code.ToUpperInvariant();
            int charW = 5;
            int charH = 7;
            int gap = 2;
            int totalCols = text.Length * (charW + gap) - gap;
            int cell = Mathf.Max(2, Mathf.Min((texW - 24) / Mathf.Max(1, totalCols), (texH - 20) / charH));
            int startX = (texW - totalCols * cell) / 2;
            int startY = (texH - charH * cell) / 2;

            uint hash = (uint)code.GetHashCode() ^ 0x9E3779B9u;
            for (int ci = 0; ci < text.Length; ci++)
            {
                if (!GlyphMap.TryGetValue(text[ci], out string[] rows))
                {
                    continue;
                }

                int gx0 = startX + ci * (charW + gap) * cell;
                for (int r = 0; r < charH; r++)
                {
                    for (int c = 0; c < charW; c++)
                    {
                        if (rows[r][c] != '1')
                        {
                            continue;
                        }

                        int px0 = gx0 + c * cell;
                        int py0 = startY + (charH - 1 - r) * cell;
                        for (int dy = 0; dy < cell; dy++)
                        {
                            for (int dx = 0; dx < cell; dx++)
                            {
                                int x = px0 + dx;
                                int y = py0 + dy;
                                if (x < 0 || x >= texW || y < 0 || y >= texH) continue;
                                // Subtle weathered paint grain
                                hash ^= hash << 13; hash ^= hash >> 17; hash ^= hash << 5;
                                byte shade = (byte)(215 + (hash & 31));
                                byte alpha = (hash & 15) == 0 ? (byte)90 : (byte)240;
                                pixels[y * texW + x] = new Color32(shade, (byte)(shade - 6), (byte)(shade - 18), alpha);
                            }
                        }
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: false);
            return tex;
        }
    }
}
