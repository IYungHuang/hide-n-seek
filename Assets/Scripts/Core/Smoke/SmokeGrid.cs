using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// The smoke in one hexagonal room: a square grid of <see cref="SmokeRules.CellSize"/> cells over the cells whose centres lie inside the
    /// walls, in the room's own frame (the middle is the origin, so the grid goes with the room when it moves or turns). Each cell holds the
    /// smoke's optical depth per metre. Walls give no exchange; props are not walls (smoke goes round them).
    /// </summary>
    public sealed class SmokeGrid
    {
        private const int Directions = 4; // +x, -x, +z, -z

        private readonly float apothem;
        private readonly (float X, float Z)[] outward;
        private readonly int span;
        private readonly int[] cellOfSlot; // span * span -> compact index or -1
        private readonly float[] cx, cz;
        private readonly int[] neighbours; // 4 per cell, -1 where the next cell is outside the room
        private readonly List<int>[] edgeCells = new List<int>[6];

        /// <summary>The sum of <see cref="Hot"/> and <see cref="Cool"/>: what sight, the picture and <see cref="Density"/> read.</summary>
        internal readonly float[] Cells;

        /// <summary>The two kinds of smoke (see <see cref="SmokeRules.CoolRate"/>): fresh canister smoke is hot, and turns cool.</summary>
        internal readonly float[] Hot, Cool;

        public SmokeGrid(float apothem, IReadOnlyList<(float X, float Z)> edgeOutward)
        {
            this.apothem = apothem;
            outward = new (float X, float Z)[6];
            for (int e = 0; e < 6; e++)
            {
                outward[e] = edgeOutward[e];
            }

            float h = SmokeRules.CellSize;
            float circum = apothem * 2f / (float)Math.Sqrt(3.0);
            int half = (int)Math.Ceiling(circum / h);
            span = half * 2 + 1; // odd, so one cell is centred on the room's middle
            cellOfSlot = new int[span * span];
            List<float> xs = new List<float>(), zs = new List<float>();
            for (int i = 0; i < span; i++)
            {
                for (int j = 0; j < span; j++)
                {
                    float x = (i - half) * h, z = (j - half) * h;
                    bool inside = Inside(x, z);
                    cellOfSlot[i * span + j] = inside ? xs.Count : -1;
                    if (inside)
                    {
                        xs.Add(x);
                        zs.Add(z);
                    }
                }
            }

            cx = xs.ToArray();
            cz = zs.ToArray();
            Cells = new float[cx.Length];
            Hot = new float[cx.Length];
            Cool = new float[cx.Length];
            neighbours = new int[cx.Length * Directions];
            for (int i = 0; i < span; i++)
            {
                for (int j = 0; j < span; j++)
                {
                    int cell = cellOfSlot[i * span + j];
                    if (cell < 0)
                    {
                        continue;
                    }

                    neighbours[cell * Directions + 0] = Slot(i + 1, j);
                    neighbours[cell * Directions + 1] = Slot(i - 1, j);
                    neighbours[cell * Directions + 2] = Slot(i, j + 1);
                    neighbours[cell * Directions + 3] = Slot(i, j - 1);
                }
            }

            for (int e = 0; e < 6; e++)
            {
                List<int> list = new List<int>();
                for (int cell = 0; cell < cx.Length; cell++)
                {
                    float away = apothem - (cx[cell] * outward[e].X + cz[cell] * outward[e].Z);
                    if (away < h)
                    {
                        list.Add(cell);
                    }
                }

                int edge = e;
                list.Sort((a, b) => AlongOf(a, edge).CompareTo(AlongOf(b, edge)));
                edgeCells[e] = list;
            }
        }

        private int Slot(int i, int j) => i < 0 || j < 0 || i >= span || j >= span ? -1 : cellOfSlot[i * span + j];

        private bool Inside(float x, float z)
        {
            for (int e = 0; e < 6; e++)
            {
                if (x * outward[e].X + z * outward[e].Z > apothem)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Whether a point lies inside the room's walls (the hexagon, not only the cells).</summary>
        public bool Contains(float x, float z) => Inside(x, z);

        /// <summary>Middle to wall (inner face), m.</summary>
        public float Apothem => apothem;

        public int Count => cx.Length;

        /// <summary>The hot smoke in the room, in the unit of <see cref="Total"/>.</summary>
        public float HotTotal
        {
            get
            {
                float sum = 0f;
                for (int i = 0; i < Hot.Length; i++)
                {
                    sum += Hot[i];
                }

                return sum * SmokeRules.CellSize * SmokeRules.CellSize;
            }
        }

        public float this[int cell] => Cells[cell];

        /// <summary>Optical depth per metre times square metres: the smoke in the room, in the unit sources add.</summary>
        public float Total
        {
            get
            {
                float sum = 0f;
                for (int i = 0; i < Cells.Length; i++)
                {
                    sum += Cells[i];
                }

                return sum * SmokeRules.CellSize * SmokeRules.CellSize;
            }
        }

        /// <summary>The highest value of any cell.</summary>
        public float Peak
        {
            get
            {
                float peak = 0f;
                for (int i = 0; i < Cells.Length; i++)
                {
                    if (Cells[i] > peak)
                    {
                        peak = Cells[i];
                    }
                }

                return peak;
            }
        }

        public (float X, float Z) CentreOf(int cell) => (cx[cell], cz[cell]);

        /// <summary>The unit vector that leaves the room through local edge <paramref name="edge"/>.</summary>
        public (float X, float Z) Outward(int edge) => outward[edge];

        /// <summary>The cell that holds this point, or -1 outside the room.</summary>
        public int CellAt(float x, float z)
        {
            float h = SmokeRules.CellSize;
            int half = span / 2;
            int i = (int)Math.Floor(x / h + 0.5f) + half, j = (int)Math.Floor(z / h + 0.5f) + half;
            return Slot(i, j);
        }

        /// <summary>The nearest cell to a point, even outside the room.</summary>
        internal int NearestCell(float x, float z)
        {
            int at = CellAt(x, z);
            if (at >= 0)
            {
                return at;
            }

            int best = 0;
            float bestSqr = float.MaxValue;
            for (int cell = 0; cell < cx.Length; cell++)
            {
                float dx = cx[cell] - x, dz = cz[cell] - z;
                float sqr = dx * dx + dz * dz;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = cell;
                }
            }

            return best;
        }

        /// <summary>
        /// The smoke at a point, from the four cells round it (a cell outside the room does not count, so the wall's edge is not faded to
        /// nothing); 0 outside the room.
        /// </summary>
        public float Density(float x, float z)
        {
            if (!Inside(x, z))
            {
                return 0f;
            }

            float h = SmokeRules.CellSize;
            int half = span / 2;
            float fx = x / h + half, fz = z / h + half;
            int i0 = (int)Math.Floor(fx), j0 = (int)Math.Floor(fz);
            float tx = fx - i0, tz = fz - j0;
            float sum = 0f, weight = 0f;
            for (int di = 0; di < 2; di++)
            {
                for (int dj = 0; dj < 2; dj++)
                {
                    int cell = Slot(i0 + di, j0 + dj);
                    if (cell < 0)
                    {
                        continue;
                    }

                    float w = (di == 0 ? 1f - tx : tx) * (dj == 0 ? 1f - tz : tz);
                    sum += Cells[cell] * w;
                    weight += w;
                }
            }

            return weight > 1e-6f ? sum / weight : 0f;
        }

        /// <summary>The cells along local edge <paramref name="edge"/> (those within a cell's width of the wall), sorted along it in the direction of <see cref="AlongOf"/> (the outward normal turned a quarter turn, (-z, x)).</summary>
        public IReadOnlyList<int> EdgeCells(int edge) => edgeCells[edge];

        /// <summary>Where along local edge <paramref name="edge"/> a cell lies (m from the edge's middle, positive along the outward normal turned a quarter turn).</summary>
        public float AlongOf(int cell, int edge)
        {
            // The tangent is the outward normal turned a quarter turn: (-z, x).
            return cx[cell] * -outward[edge].Z + cz[cell] * outward[edge].X;
        }

        internal int Neighbour(int cell, int direction) => neighbours[cell * Directions + direction];

        internal void Clear()
        {
            Array.Clear(Cells, 0, Cells.Length);
            Array.Clear(Hot, 0, Hot.Length);
            Array.Clear(Cool, 0, Cool.Length);
        }
    }
}
