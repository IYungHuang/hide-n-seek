using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// The numbers of the rubble a broken wall leaves (D-082, the user's pick 2026-11-09: real pieces, a limited number, no obstacle).
    /// A wall panel is about 10 tonnes of concrete on both sides; made all into pieces of at most <see cref="MaxPieceSize"/> that would be
    /// well over a hundred bodies and a doorway full. The model stated plainly: only a few large pieces are rigid bodies, the rest is
    /// grit and dust that is drawn and does not collide. Values marked "set value" are choices, not measurements.
    /// </summary>
    public static class RubbleRules
    {
        /// <summary>Ordinary concrete, kg/m^3.</summary>
        public const float ConcreteDensity = 2400f;

        /// <summary>No piece is wider or thicker than this (m).</summary>
        public const float MaxPieceSize = 0.35f;

        /// <summary>Spacing of the jittered grid the face is cut by (m); a set value, small enough that every cell keeps under <see cref="MaxPieceSize"/>.</summary>
        public const float CellSpacing = 0.18f;

        /// <summary>How far a grid point is moved, as a share of <see cref="CellSpacing"/>; a set value.</summary>
        public const float CellJitter = 0.35f;

        /// <summary>The pieces of one wall face that become rigid bodies, from and to (both included); a set value.</summary>
        public const int MinPiecesPerFace = 10;
        public const int MaxPiecesPerFace = 15;

        /// <summary>A cell smaller than this (m^2) is a sliver that would not read as a piece; it stays grit. A set value.</summary>
        public const float MinPieceArea = 0.02f;

        /// <summary>
        /// The share of a panel's thickness a piece is (the user's pick, 2026-11-09: a crushed wall splits through its depth too): a whole
        /// 0.24 m panel's pieces stacked two high stood 0.48 m and nobody could step over them. A set value; the rest of the depth is dust.
        /// </summary>
        public const float LayerShare = 0.5f;

        /// <summary>Speed (m/s) a piece leaves the wall with, into the room its panel belongs to; a set value, not a measurement.</summary>
        public const float PushSpeed = 1.2f;

        /// <summary>Most the pieces turn at the start (rad/s); a set value.</summary>
        public const float MaxSpin = 3f;

        /// <summary>Concrete on concrete; set values.</summary>
        public const float Friction = 0.6f;
        public const float Restitution = 0.1f;

        /// <summary>Kilograms of a piece of <paramref name="piece"/>'s outline, <paramref name="thickness"/> metres thick.</summary>
        public static float Mass(RubblePiece piece, float thickness) => ConcreteDensity * piece.Area * thickness;
    }

    /// <summary>One piece of a cut wall face. Wall-face coordinates: X along the wall from -width/2 to +width/2, Y up from the floor; the outline runs counter-clockwise.</summary>
    public readonly struct RubblePiece
    {
        public RubblePiece(IReadOnlyList<(float X, float Y)> outline)
        {
            Outline = outline;
            float area = 0f;
            float cx = 0f;
            float cy = 0f;
            for (int i = 0; i < outline.Count; i++)
            {
                (float x0, float y0) = outline[i];
                (float x1, float y1) = outline[(i + 1) % outline.Count];
                float cross = x0 * y1 - x1 * y0;
                area += cross;
                cx += (x0 + x1) * cross;
                cy += (y0 + y1) * cross;
            }

            area *= 0.5f;
            Area = area;
            Centroid = Math.Abs(area) > 1e-9f ? (cx / (6f * area), cy / (6f * area)) : outline[0];
            float widest = 0f;
            for (int i = 0; i < outline.Count; i++)
            {
                for (int j = i + 1; j < outline.Count; j++)
                {
                    float dx = outline[i].X - outline[j].X;
                    float dy = outline[i].Y - outline[j].Y;
                    widest = Math.Max(widest, (float)Math.Sqrt(dx * dx + dy * dy));
                }
            }

            Diameter = widest;
        }

        public IReadOnlyList<(float X, float Y)> Outline { get; }
        public (float X, float Y) Centroid { get; }
        public float Area { get; }

        /// <summary>The longest distance between two corners.</summary>
        public float Diameter { get; }

        /// <summary>Whether the point lies inside the outline (or on it).</summary>
        public bool Contains(float x, float y)
        {
            for (int i = 0; i < Outline.Count; i++)
            {
                (float x0, float y0) = Outline[i];
                (float x1, float y1) = Outline[(i + 1) % Outline.Count];
                if ((x1 - x0) * (y - y0) - (y1 - y0) * (x - x0) < -1e-6f)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Cuts a wall face into pieces, and picks the ones that become rigid bodies. Pure geometry; the same random stream cuts the same way.</summary>
    public static class RubbleCut
    {
        /// <summary>
        /// A Voronoi diagram of a jittered grid (<see cref="RubbleRules.CellSpacing"/>, <see cref="RubbleRules.CellJitter"/>) over a face
        /// <paramref name="width"/> by <paramref name="height"/>: every cell is the face's rectangle clipped by the bisector of its point and
        /// each near neighbour, so the cells tile the face exactly and every one is convex.
        /// </summary>
        public static IReadOnlyList<RubblePiece> Cells(float width, float height, IRandom random)
        {
            float spacing = RubbleRules.CellSpacing;
            int columns = (int)Math.Ceiling(width / spacing) + 2;
            int rows = (int)Math.Ceiling(height / spacing) + 2;
            float x0 = -columns * spacing * 0.5f;
            float y0 = height * 0.5f - rows * spacing * 0.5f;
            List<(float X, float Y)> sites = new List<(float, float)>(columns * rows);
            for (int i = 0; i < columns; i++)
            {
                for (int j = 0; j < rows; j++)
                {
                    float jx = (random.NextFloat() * 2f - 1f) * RubbleRules.CellJitter * spacing;
                    float jy = (random.NextFloat() * 2f - 1f) * RubbleRules.CellJitter * spacing;
                    sites.Add((x0 + (i + 0.5f) * spacing + jx, y0 + (j + 0.5f) * spacing + jy));
                }
            }

            // A bisector of a point further than this from the cell's own point cannot cut it (a cell reaches about one spacing).
            float reach = 2f * spacing * 2f;
            List<RubblePiece> cells = new List<RubblePiece>();
            foreach ((float X, float Y) site in sites)
            {
                List<(float X, float Y)> polygon = new List<(float, float)>
                {
                    (-width * 0.5f, 0f), (width * 0.5f, 0f), (width * 0.5f, height), (-width * 0.5f, height)
                };
                foreach ((float X, float Y) other in sites)
                {
                    float dx = other.X - site.X;
                    float dy = other.Y - site.Y;
                    if ((dx == 0f && dy == 0f) || dx * dx + dy * dy > reach * reach)
                    {
                        continue;
                    }

                    polygon = Clip(polygon, (site.X + other.X) * 0.5f, (site.Y + other.Y) * 0.5f, dx, dy);
                    if (polygon.Count < 3)
                    {
                        break;
                    }
                }

                if (polygon.Count >= 3)
                {
                    RubblePiece piece = new RubblePiece(polygon);
                    if (piece.Area > 1e-6f)
                    {
                        cells.Add(piece);
                    }
                }
            }

            return cells;
        }

        /// <summary>Sutherland-Hodgman against the half plane (p - mid) . n <= 0.</summary>
        private static List<(float X, float Y)> Clip(List<(float X, float Y)> polygon, float midX, float midY, float nx, float ny)
        {
            List<(float X, float Y)> result = new List<(float, float)>(polygon.Count + 1);
            for (int i = 0; i < polygon.Count; i++)
            {
                (float ax, float ay) = polygon[i];
                (float bx, float by) = polygon[(i + 1) % polygon.Count];
                float da = (ax - midX) * nx + (ay - midY) * ny;
                float db = (bx - midX) * nx + (by - midY) * ny;
                if (da <= 0f)
                {
                    result.Add((ax, ay));
                }

                if ((da < 0f && db > 0f) || (da > 0f && db < 0f))
                {
                    float t = da / (da - db);
                    result.Add((ax + (bx - ax) * t, ay + (by - ay) * t));
                }
            }

            return result;
        }

        /// <summary>
        /// The pieces that become rigid bodies: <see cref="RubbleRules.MinPiecesPerFace"/> to <see cref="RubbleRules.MaxPiecesPerFace"/> of the
        /// cells that are not slivers, picked without repeats. The rest of the face is grit.
        /// </summary>
        public static IReadOnlyList<RubblePiece> Choose(IReadOnlyList<RubblePiece> cells, IRandom random)
        {
            List<RubblePiece> pool = new List<RubblePiece>();
            foreach (RubblePiece cell in cells)
            {
                if (cell.Area >= RubbleRules.MinPieceArea)
                {
                    pool.Add(cell);
                }
            }

            int count = Math.Min(pool.Count, random.NextInt(RubbleRules.MinPiecesPerFace, RubbleRules.MaxPiecesPerFace + 1));
            List<RubblePiece> chosen = new List<RubblePiece>(count);
            for (int i = 0; i < count; i++)
            {
                int pick = random.NextInt(i, pool.Count);
                (pool[i], pool[pick]) = (pool[pick], pool[i]);
                chosen.Add(pool[i]);
            }

            return chosen;
        }
    }
}
