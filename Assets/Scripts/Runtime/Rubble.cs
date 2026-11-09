using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// What a broken wall leaves (D-082, the user's pick 2026-11-09): each wall panel becomes 10 to 15 pieces of concrete, real
    /// <see cref="PhysicalProp"/>s of at most <see cref="RubbleRules.MaxPieceSize"/> (a convex prism of the cut cell, mass from
    /// <see cref="RubbleRules.ConcreteDensity"/>) that fall, can be kicked and pushed and make noise by the same rules as any prop. They
    /// lie low enough to step over (<see cref="PhysicalPropSpec.StepOver"/>), so the oni's navigation does not count them, and stay until
    /// the round is reset. The rest of the panel is dust and grit (<see cref="RubbleDust"/>), drawn and not rigid.
    /// </summary>
    public static class Rubble
    {
        private static readonly List<PhysicalProp> pieces = new List<PhysicalProp>();

        /// <summary>The pieces standing about now (one that fell into the abyss is gone).</summary>
        public static IReadOnlyList<PhysicalProp> All
        {
            get
            {
                pieces.RemoveAll(p => p == null);
                return pieces;
            }
        }

        /// <summary>
        /// Breaks the closed plug of <paramref name="panels"/> into pieces where it stands, falling and pushed off the wall's face into the
        /// room it belongs to at <see cref="RubbleRules.PushSpeed"/> (a set value). Returns how many.
        /// </summary>
        public static int Spawn(RoomEdgePanels panels, RoomMap map, IRandom random)
        {
            Transform frame = panels.transform;
            float width = panels.Width;
            float height = panels.Height;
            // A crushed wall splits through its depth too (the user's pick, 2026-11-09): every piece is the room's side layer of the panel,
            // RubbleRules.LayerShare of its thickness, so pieces pile low enough to step over; the rest of the depth is dust.
            float thickness = panels.Thickness * RubbleRules.LayerShare;
            float layerAt = (panels.Thickness - thickness) * 0.5f;
            Vector3 middle = frame.TransformPoint(panels.ClosedMidLocal);
            Vector3 outward = frame.TransformDirection(panels.OutwardLocal);
            outward.y = 0f;
            outward.Normalize();
            // The wall piece is a cube centred on its pivot, so its middle is half a height up.
            Vector3 foot = middle - Vector3.up * (height * 0.5f);
            Quaternion turn = Quaternion.LookRotation(outward, Vector3.up);
            Vector3 along = turn * Vector3.right;
            Material material = FaceMaterial(panels);
            // Each panel's pieces fall into its own room: both rooms' halves of the wall come down, each on its side (a set rule; pushed all one
            // way, two panels' pieces piled 0.37-0.48 m high in a band beside the wall and stopped bodies in the doorway).

            IReadOnlyList<RubblePiece> cells = RubbleCut.Cells(width, height, random);
            IReadOnlyList<RubblePiece> chosen = RubbleCut.Choose(cells, random);
            int index = 0;
            foreach (RubblePiece piece in chosen)
            {
                GameObject root = new GameObject("Rubble_" + index++);
                root.layer = GrayboxLayers.TallWall;
                root.transform.SetPositionAndRotation(foot + along * piece.Centroid.X + Vector3.up * piece.Centroid.Y - outward * layerAt, turn);
                Mesh mesh = Prism(piece, thickness, out Vector3 half);
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = root.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                MeshCollider collider = root.AddComponent<MeshCollider>();
                collider.convex = true;
                collider.sharedMesh = mesh;

                float mass = RubbleRules.Mass(piece, thickness);
                PhysicalProp prop = PhysicalProp.Attach(root, PropCatalog.Rubble(mass, half.x, half.z, half.y * 2f), map);
                prop.Body.linearVelocity = -outward * RubbleRules.PushSpeed;
                prop.Body.angularVelocity = new Vector3(Signed(random), Signed(random), Signed(random)) * RubbleRules.MaxSpin;
                pieces.Add(prop);
            }

            // The rest of the panel lies as grit on its room's floor (RubbleDust, the user's pick of option B, 2026-11-09).
            RubbleDust.Grit(panels.GetComponentInParent<Room>(), foot - outward * (panels.Thickness * 0.5f), -outward, width);
            return chosen.Count;
        }

        private static float Signed(IRandom random) => random.NextFloat() * 2f - 1f;

        /// <summary>The look of the wall the piece came from (a plug's half is a plain cube with a renderer).</summary>
        private static Material FaceMaterial(RoomEdgePanels panels)
        {
            foreach (BoxCollider box in panels.Colliders)
            {
                Renderer renderer = box != null ? box.GetComponent<Renderer>() : null;
                if (renderer != null)
                {
                    return renderer.sharedMaterial;
                }
            }

            return null;
        }

        /// <summary>
        /// A prism of the cell's outline (x along the wall, y up, z out of it), <paramref name="thickness"/> thick, about the cell's centre
        /// (the centre of mass of a uniform slab). <paramref name="half"/> is the half extents of its box.
        /// </summary>
        private static Mesh Prism(RubblePiece piece, float thickness, out Vector3 half)
        {
            (float cx, float cy) = piece.Centroid;
            int n = piece.Outline.Count;
            Vector3[] ring = new Vector3[n];
            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, -thickness * 0.5f);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, thickness * 0.5f);
            for (int i = 0; i < n; i++)
            {
                ring[i] = new Vector3(piece.Outline[i].X - cx, piece.Outline[i].Y - cy, 0f);
                min = Vector3.Min(min, ring[i] + new Vector3(0f, 0f, -thickness * 0.5f));
                max = Vector3.Max(max, ring[i] + new Vector3(0f, 0f, thickness * 0.5f));
            }

            half = (max - min) * 0.5f;
            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<int> triangles = new List<int>();
            float z = thickness * 0.5f;

            void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outwards)
            {
                // Unity draws a triangle that is clockwise seen from outside; Cross(b - a, c - a) then points at the viewer.
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outwards) < 0f)
                {
                    (b, c) = (c, b);
                }

                int start = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                normals.Add(outwards);
                normals.Add(outwards);
                normals.Add(outwards);
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
            }

            // The outline is convex: both caps are fans from the first corner.
            for (int i = 1; i < n - 1; i++)
            {
                Triangle(ring[0] + Vector3.forward * z, ring[i] + Vector3.forward * z, ring[i + 1] + Vector3.forward * z, Vector3.forward);
                Triangle(ring[0] - Vector3.forward * z, ring[i] - Vector3.forward * z, ring[i + 1] - Vector3.forward * z, Vector3.back);
            }

            for (int i = 0; i < n; i++)
            {
                Vector3 a = ring[i];
                Vector3 b = ring[(i + 1) % n];
                // A counter-clockwise outline has its outside on the right of each edge.
                Vector3 outwards = new Vector3(b.y - a.y, a.x - b.x, 0f).normalized;
                Triangle(a - Vector3.forward * z, b - Vector3.forward * z, b + Vector3.forward * z, outwards);
                Triangle(a - Vector3.forward * z, b + Vector3.forward * z, a + Vector3.forward * z, outwards);
            }

            Mesh mesh = new Mesh { name = "RubblePiece" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Takes every piece away (a round reset or a new floor). It leaves the prop list at once: a destroyed object lives to the end of the frame, and the reset would put it back where it was built.</summary>
        public static void ClearAll()
        {
            foreach (PhysicalProp piece in pieces)
            {
                if (piece != null)
                {
                    piece.gameObject.SetActive(false);
                    Object.Destroy(piece.gameObject);
                }
            }

            pieces.Clear();
        }
    }
}
