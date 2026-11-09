using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// The smoke of a floor (the user, 2026-11-09): one <see cref="SmokeGrid"/> per room, advanced every <see cref="SmokeRules.StepSeconds"/>.
    /// A stated model, not a fluid simulation: smoke moves down its own concentration (diffusion, with no flow through walls), crosses the
    /// openings between rooms the same way (so a door opened on a thick room is crossed fast at first and slower as the two sides even out),
    /// is carried toward an opening onto the abyss (one way, out, by an upwind pull that fades with distance) and is drawn out of every cell
    /// by the room's vent at a set share per second (the rooms have ceilings; the user, 2026-11-09). Hot smoke also runs radially away from
    /// each live source as a ceiling jet. Sources add smoke to their cells. Nothing here knows about doors or rooms as objects: the caller says, before
    /// each step, which edges are open and how wide.
    /// </summary>
    public sealed class SmokeField
    {
        private sealed class Entry
        {
            public SmokeGrid Grid;
            public float[] NextHot, NextCool;
            public bool Active;
        }

        private struct Pair
        {
            public int A, B;
            public float Weight;
        }

        /// <summary>One side of an opening, for the current: the cells that give or take near the door, and where a tongue lands.</summary>
        private sealed class Side
        {
            public int[] Near;
            public float[] NearW;
            public float NearSum;
            public int[] Throw;
            public float[] ThrowW;
            public float ThrowSum;
        }

        private sealed class Link
        {
            public Entry A, B;
            public Pair[] Pairs;
            public Side SideA, SideB;
            public float Flow; // opening width x share (m): the current's volume per metre of the smoke's height is speed x this
        }

        private struct Pull
        {
            public int Cell;
            public int StepX, StepZ; // direction slots of the two upwind neighbours
            public float FractionX, FractionZ; // per second, as a share of the cell's smoke
            public float Vx, Vz;
        }

        private sealed class AbyssOpening
        {
            public Entry Room;
            public RoomId Id;
            public int Edge;
            public float Width, Speed; // the opening's width and the pull at its mouth (m/s), for the plume outside
            public Pull[] Pulls;
            public int[] SinkCells;
            public float[] SinkRate; // per second
        }

        private struct Source
        {
            public RoomId Room;
            public int[] Cells;
            public float[] Weights;
            public float Rate;
            public float X, Z;
            public JetCell[] Jet; // the ceiling jet's carrying, laid when the source is placed or moved
        }

        /// <summary>One cell under a source's ceiling jet: where its hot smoke goes next (upwind, per axis).</summary>
        private struct JetCell
        {
            public int Cell, ToX, ToZ;
            public float FractionX, FractionZ; // per second: share of the cell moved to the next cell
        }

        private readonly float vent, plumeThinning, jetSpeed, currentSpeed;
        private readonly List<SmokePlume> plumes = new List<SmokePlume>();
        private readonly Dictionary<RoomId, Entry> rooms = new Dictionary<RoomId, Entry>();
        private readonly List<Link> links = new List<Link>();
        private readonly List<AbyssOpening> abysses = new List<AbyssOpening>();
        private readonly Dictionary<int, Source> sources = new Dictionary<int, Source>();
        private bool anySmoke;

        public SmokeField() : this(SmokeRules.VentRate, SmokeRules.PlumeThinning)
        {
        }

        /// <summary>A field with its own vent rate (tests: 0 loses nothing through the vent).</summary>
        public SmokeField(float vent) : this(vent, SmokeRules.PlumeThinning)
        {
        }

        /// <summary>A field with its own vent rate and its own thinning of the plumes outside openings onto the abyss (tests: 0 and 0 lose nothing but off the plume's end).</summary>
        public SmokeField(float vent, float plumeThinning) : this(vent, plumeThinning, SmokeRules.CeilingJetSpeed, SmokeRules.CurrentSpeed)
        {
        }

        /// <summary>A field with its own ceiling jet and door current speeds too (tests: 0 and 0 treat hot smoke as cool when it travels).</summary>
        public SmokeField(float vent, float plumeThinning, float ceilingJetSpeed, float currentSpeed)
        {
            this.vent = vent;
            this.plumeThinning = plumeThinning;
            jetSpeed = ceilingJetSpeed;
            this.currentSpeed = currentSpeed;
        }

        public void AddRoom(RoomId id, SmokeGrid grid)
        {
            rooms[id] = new Entry { Grid = grid, NextHot = new float[grid.Count], NextCool = new float[grid.Count] };
        }

        /// <summary>
        /// Smoke put into the cell at a point of a room (<paramref name="mass"/> in the unit of <see cref="Total"/>), hot or cool: for tests and
        /// anything that is not a canister.
        /// </summary>
        public void Deposit(RoomId room, float x, float z, float mass, bool hot)
        {
            if (!rooms.TryGetValue(room, out Entry entry))
            {
                return;
            }

            SmokeGrid grid = entry.Grid;
            int cell = grid.NearestCell(x, z);
            float add = mass / (SmokeRules.CellSize * SmokeRules.CellSize);
            (hot ? grid.Hot : grid.Cool)[cell] += add;
            grid.Cells[cell] += add;
            anySmoke = true;
        }

        public bool HasRoom(RoomId id) => rooms.ContainsKey(id);

        public SmokeGrid GridOf(RoomId id) => rooms[id].Grid;

        /// <summary>Nothing is burning and nothing in any room is above <see cref="SmokeRules.Faint"/>: <see cref="Step"/> does nothing, and the rest of the game can skip its smoke.</summary>
        public bool IsIdle => sources.Count == 0 && !anySmoke;

        /// <summary>Takes all the smoke and the sources away (a round reset).</summary>
        public void Clear()
        {
            foreach (Entry entry in rooms.Values)
            {
                entry.Grid.Clear();
            }

            sources.Clear();
            plumes.Clear();
            PlumeIntake = 0f;
            PlumeLost = 0f;
            anySmoke = false;
        }

        /// <summary>Forgets the openings; the caller states them again before every step.</summary>
        public void ClearOpenings()
        {
            links.Clear();
            abysses.Clear();
        }

        /// <summary>
        /// Local edge <paramref name="edgeA"/> of room <paramref name="a"/> and edge <paramref name="edgeB"/> of room <paramref name="b"/> are
        /// open to each other, <paramref name="width"/> m wide round the middle of the edge; <paramref name="share"/> (0..1) is how much of it
        /// smoke can use (a grating's bars take the rest). The cells either side are paired along the edge (the second room's order is
        /// reversed, as it looks the other way) and swap smoke by their difference. A partial cell at the end of the opening counts partly,
        /// so the flow grows smoothly with the width.
        /// </summary>
        public void Open(RoomId a, int edgeA, RoomId b, int edgeB, float width, float share)
        {
            if (width <= 0f || share <= 0f || !rooms.TryGetValue(a, out Entry ea) || !rooms.TryGetValue(b, out Entry eb))
            {
                return;
            }

            List<(int Cell, float Along)> left = Window(ea.Grid, edgeA, width);
            List<(int Cell, float Along)> right = Window(eb.Grid, edgeB, width);
            right.Reverse();
            int count = Math.Min(left.Count, right.Count);
            Pair[] pairs = new Pair[count];
            for (int i = 0; i < count; i++)
            {
                // The second room's own along runs the other way round the same opening.
                float along = (Math.Abs(left[i].Along) + Math.Abs(right[i].Along)) * 0.5f;
                pairs[i] = new Pair { A = left[i].Cell, B = right[i].Cell, Weight = Cover(along, width) * share };
            }

            links.Add(new Link { A = ea, B = eb, Pairs = pairs, SideA = CurrentSide(ea.Grid, edgeA, width), SideB = CurrentSide(eb.Grid, edgeB, width), Flow = width * share });
        }

        /// <summary>The cells of a room that feed a current through local edge <paramref name="edge"/> (within <see cref="SmokeRules.CurrentReach"/> of the opening, weighted 1 - d / reach) and the ones a tongue lands in (within <see cref="SmokeRules.CurrentThrow"/> of its middle, weighted 1 - d / throw times cos^2 of the angle off the door's axis).</summary>
        private static Side CurrentSide(SmokeGrid grid, int edge, float width)
        {
            (float nx, float nz) = grid.Outward(edge);
            float tx = -nz, tz = nx, half = width * 0.5f;
            float mx = nx * grid.Apothem, mz = nz * grid.Apothem;
            List<int> near = new List<int>(), thrown = new List<int>();
            List<float> nearW = new List<float>(), throwW = new List<float>();
            for (int cell = 0; cell < grid.Count; cell++)
            {
                (float x, float z) = grid.CentreOf(cell);
                float along = Math.Max(-half, Math.Min(half, x * tx + z * tz));
                float dx = nx * grid.Apothem + tx * along - x, dz = nz * grid.Apothem + tz * along - z;
                float d = (float)Math.Sqrt(dx * dx + dz * dz);
                if (d < SmokeRules.CurrentReach)
                {
                    near.Add(cell);
                    nearW.Add(1f - d / SmokeRules.CurrentReach);
                }

                float rx = x - mx, rz = z - mz;
                float depth = -(rx * nx + rz * nz); // how far in from the opening's middle plane
                float r = (float)Math.Sqrt(rx * rx + rz * rz);
                if (depth > 0f && r < SmokeRules.CurrentThrow)
                {
                    float cos = r > 1e-4f ? depth / r : 1f;
                    throwW.Add((1f - r / SmokeRules.CurrentThrow) * cos * cos);
                    thrown.Add(cell);
                }
            }

            Side side = new Side { Near = near.ToArray(), NearW = nearW.ToArray(), Throw = thrown.ToArray(), ThrowW = throwW.ToArray() };
            foreach (float w in side.NearW)
            {
                side.NearSum += w;
            }

            foreach (float w in side.ThrowW)
            {
                side.ThrowSum += w;
            }

            return side;
        }

        /// <summary>
        /// Local edge <paramref name="edge"/> of <paramref name="room"/> is open onto the abyss, <paramref name="width"/> m wide, with
        /// <paramref name="share"/> (0..1) of the full pull. Smoke within <see cref="SmokeRules.PullReach"/> of the opening is carried toward
        /// it at <see cref="SmokeRules.PullSpeed"/> times <paramref name="share"/>, less the farther it is; what reaches the opening leaves the
        /// room. The carrying is upwind (smoke moves to the next cell toward the opening by the share of a cell the speed covers in a step).
        /// </summary>
        public void OpenToAbyss(RoomId room, int edge, float width, float share)
        {
            if (width <= 0f || share <= 0f || !rooms.TryGetValue(room, out Entry entry))
            {
                return;
            }

            SmokeGrid grid = entry.Grid;
            float h = SmokeRules.CellSize;
            (float nx, float nz) = grid.Outward(edge);
            float tx = -nz, tz = nx;
            float half = width * 0.5f;
            List<Pull> pulls = new List<Pull>();
            for (int cell = 0; cell < grid.Count; cell++)
            {
                (float x, float z) = grid.CentreOf(cell);
                // Nearest point of the opening (a segment in the wall's plane) and the way to it.
                float along = Math.Max(-half, Math.Min(half, x * tx + z * tz));
                float px = nx * grid.Apothem + tx * along, pz = nz * grid.Apothem + tz * along;
                float dx = px - x, dz = pz - z;
                float d = (float)Math.Sqrt(dx * dx + dz * dz);
                if (d >= SmokeRules.PullReach)
                {
                    continue;
                }

                float speed = SmokeRules.PullSpeed * share * (1f - d / SmokeRules.PullReach);
                float ux = d > 1e-4f ? dx / d : nx, uz = d > 1e-4f ? dz / d : nz;
                float vx = ux * speed, vz = uz * speed;
                pulls.Add(new Pull
                {
                    Cell = cell,
                    StepX = vx >= 0f ? 0 : 1,
                    StepZ = vz >= 0f ? 2 : 3,
                    FractionX = Math.Abs(vx) / h,
                    FractionZ = Math.Abs(vz) / h,
                    Vx = vx,
                    Vz = vz,
                });
            }

            List<(int Cell, float Along)> window = Window(grid, edge, width);
            int[] sinkCells = new int[window.Count];
            float[] sinkRate = new float[window.Count];
            for (int i = 0; i < window.Count; i++)
            {
                sinkCells[i] = window[i].Cell;
                // Smoke at the opening goes out at the full pull, over the width of a cell.
                sinkRate[i] = SmokeRules.PullSpeed * share * Cover(window[i].Along, width) / h;
            }

            float mouth = SmokeRules.PullSpeed * share;
            abysses.Add(new AbyssOpening { Room = entry, Id = room, Edge = edge, Width = width, Speed = mouth, Pulls = pulls.ToArray(), SinkCells = sinkCells, SinkRate = sinkRate });
            SmokePlume plume = FindPlume(room, edge);
            if (plume != null)
            {
                // A plume already out takes the opening's width and pull as they are now (it keeps the last when the opening shuts).
                plume.MouthWidth = width;
                plume.Speed = mouth;
            }
        }

        /// <summary>The pull of the abyss at a point of a room (m/s, in the room's frame), for drawing the smoke drawn toward it.</summary>
        public (float X, float Z) PullAt(RoomId room, float x, float z)
        {
            if (!rooms.TryGetValue(room, out Entry entry))
            {
                return (0f, 0f);
            }

            int cell = entry.Grid.CellAt(x, z);
            if (cell < 0)
            {
                return (0f, 0f);
            }

            float vx = 0f, vz = 0f;
            foreach (AbyssOpening opening in abysses)
            {
                if (opening.Room != entry)
                {
                    continue;
                }

                foreach (Pull pull in opening.Pulls)
                {
                    if (pull.Cell == cell)
                    {
                        vx += pull.Vx;
                        vz += pull.Vz;
                    }
                }
            }

            return (vx, vz);
        }

        /// <summary>A source (a canister) pours smoke into the cell at a point of a room, <paramref name="rate"/> per second (see <see cref="SmokeRules.SourceRate"/>).</summary>
        public void AddSource(int handle, RoomId room, float x, float z, float rate)
        {
            if (!rooms.TryGetValue(room, out Entry entry))
            {
                return;
            }

            (int[] cells, float[] weights) = Jet(entry.Grid, x, z);
            sources[handle] = new Source { Room = room, Cells = cells, Weights = weights, Rate = rate, X = x, Z = z, Jet = CeilingJet(entry.Grid, x, z) };
        }

        public void RemoveSource(int handle) => sources.Remove(handle);

        /// <summary>Moves a source (its canister rolled, or its room did: the point is in the room's frame).</summary>
        public void MoveSource(int handle, RoomId room, float x, float z)
        {
            if (sources.TryGetValue(handle, out Source source) && rooms.TryGetValue(room, out Entry entry))
            {
                source.Room = room;
                (source.Cells, source.Weights) = Jet(entry.Grid, x, z);
                source.X = x;
                source.Z = z;
                source.Jet = CeilingJet(entry.Grid, x, z);
                sources[handle] = source;
            }
        }

        public bool HasSource(int handle) => sources.ContainsKey(handle);

        /// <summary>
        /// Where a canister's smoke goes in: its jet throws the smoke a metre or two before it slows into the room's air, so it is shared over
        /// the cells within <see cref="SmokeRules.JetRadius"/>, weighted (1 - d / R)^2 and summing to one (a stated model; poured into one
        /// cell, the cloud only crept out by diffusion and stayed a narrow column, the user's recording 2026-11-09). Cells behind a wall are
        /// not the room's, so a canister by a wall pours all into the room.
        /// </summary>
        private static (int[] Cells, float[] Weights) Jet(SmokeGrid grid, float x, float z)
        {
            List<int> cells = new List<int>();
            List<float> weights = new List<float>();
            float radius = SmokeRules.JetRadius;
            float sum = 0f;
            for (int cell = 0; cell < grid.Count; cell++)
            {
                (float cx, float cz) = grid.CentreOf(cell);
                float d = (float)Math.Sqrt((cx - x) * (cx - x) + (cz - z) * (cz - z));
                if (d < radius)
                {
                    float w = (1f - d / radius) * (1f - d / radius);
                    cells.Add(cell);
                    weights.Add(w);
                    sum += w;
                }
            }

            if (sum <= 0f)
            {
                return (new[] { grid.NearestCell(x, z) }, new[] { 1f });
            }

            for (int i = 0; i < weights.Count; i++)
            {
                weights[i] /= sum;
            }

            return (cells.ToArray(), weights.ToArray());
        }

        /// <summary>
        /// The ceiling jet's carrying for a source at (x, z) (the user, 2026-11-09; stated model, see <see cref="SmokeRules.CeilingJetSpeed"/>):
        /// each cell within <see cref="SmokeRules.CeilingJetReach"/> of the source moves its hot smoke away from it at speed
        /// CeilingJetSpeed (1 - r / reach), split on the two axes and taken upwind. The hot layer that really runs under the ceiling is folded
        /// into the grid's one layer.
        /// </summary>
        private JetCell[] CeilingJet(SmokeGrid grid, float x, float z)
        {
            List<JetCell> list = new List<JetCell>();
            if (jetSpeed <= 0f)
            {
                return list.ToArray();
            }

            float h = SmokeRules.CellSize, reach = SmokeRules.CeilingJetReach;
            for (int cell = 0; cell < grid.Count; cell++)
            {
                (float cx, float cz) = grid.CentreOf(cell);
                float dx = cx - x, dz = cz - z;
                float r = (float)Math.Sqrt(dx * dx + dz * dz);
                if (r < 1e-4f || r >= reach)
                {
                    continue;
                }

                float speed = jetSpeed * (1f - r / reach);
                float vx = dx / r * speed, vz = dz / r * speed;
                list.Add(new JetCell
                {
                    Cell = cell,
                    ToX = grid.Neighbour(cell, vx >= 0f ? 0 : 1),
                    ToZ = grid.Neighbour(cell, vz >= 0f ? 2 : 3),
                    FractionX = Math.Abs(vx) / h,
                    FractionZ = Math.Abs(vz) / h,
                });
            }

            return list.ToArray();
        }

        public float Density(RoomId room, float x, float z) => rooms.TryGetValue(room, out Entry entry) ? entry.Grid.Density(x, z) : 0f;

        /// <summary>The smoke in one room (<see cref="SmokeGrid.Total"/>).</summary>
        public float TotalIn(RoomId room) => rooms.TryGetValue(room, out Entry entry) ? entry.Grid.Total : 0f;

        /// <summary>The hot smoke in one room.</summary>
        public float HotTotalIn(RoomId room) => rooms.TryGetValue(room, out Entry entry) ? entry.Grid.HotTotal : 0f;

        public float Total
        {
            get
            {
                float sum = 0f;
                foreach (Entry entry in rooms.Values)
                {
                    sum += entry.Grid.Total;
                }

                return sum;
            }
        }

        /// <summary>Whether a room has any smoke worth drawing or counting (above <see cref="SmokeRules.Faint"/> in some cell).</summary>
        public bool HasSmoke(RoomId room) => rooms.TryGetValue(room, out Entry entry) && (entry.Grid.Peak >= SmokeRules.Faint || HasPlume(room));

        /// <summary>Advances the field by <paramref name="dt"/> seconds (cut into stable sub-steps).</summary>
        public void Step(float dt)
        {
            if (IsIdle || dt <= 0f)
            {
                return;
            }

            // Every cell gives at most four neighbours (an edge cell three and an opening) a share of D dt / h^2 each; with the pull, the sink
            // and the current's share, a cell stays non-negative while 6 D dt / h^2 <= 1.
            float h2 = SmokeRules.CellSize * SmokeRules.CellSize;
            int sub = Math.Max(1, (int)Math.Ceiling(dt * SmokeRules.Diffusion * 6f / h2));
            float sdt = dt / sub;
            MarkActive();
            for (int s = 0; s < sub; s++)
            {
                SubStep(sdt);
            }

            // Smoke that has thinned out is gone; the field is idle again when every room (and plume) is.
            anySmoke = false;
            for (int i = plumes.Count - 1; i >= 0; i--)
            {
                if (plumes[i].Peak < SmokeRules.Faint)
                {
                    PlumeLost += plumes[i].Total;
                    plumes.RemoveAt(i);
                }
                else
                {
                    anySmoke = true;
                }
            }

            foreach (Entry entry in rooms.Values)
            {
                float[] cells = entry.Grid.Cells;
                float peak = 0f;
                for (int i = 0; i < cells.Length; i++)
                {
                    if (cells[i] > peak)
                    {
                        peak = cells[i];
                    }
                }

                if (peak > 0f && peak < SmokeRules.Faint)
                {
                    entry.Grid.Clear();
                }
                else if (peak > 0f)
                {
                    anySmoke = true;
                }
            }
        }

        private void MarkActive()
        {
            foreach (Entry entry in rooms.Values)
            {
                entry.Active = entry.Grid.Peak > 0f;
            }

            foreach (Source source in sources.Values)
            {
                rooms[source.Room].Active = true;
            }

            // A room next to an active one through an opening can be reached by it.
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (Link link in links)
                {
                    if (link.A.Active != link.B.Active)
                    {
                        link.A.Active = link.B.Active = true;
                        grew = true;
                    }
                }
            }
        }

        private void SubStep(float dt)
        {
            float h = SmokeRules.CellSize;
            float k = SmokeRules.Diffusion * dt / (h * h);
            float rise = (float)Math.Exp(-vent * dt);
            float cooled = 1f - (float)Math.Exp(-SmokeRules.CoolRate * dt);
            foreach (Entry entry in rooms.Values)
            {
                if (!entry.Active)
                {
                    continue;
                }

                Diffuse(entry.Grid, entry.Grid.Hot, entry.NextHot, k);
                Diffuse(entry.Grid, entry.Grid.Cool, entry.NextCool, k);
            }

            foreach (Link link in links)
            {
                Exchange(link, link.A.Grid.Hot, link.B.Grid.Hot, link.A.NextHot, link.B.NextHot, k);
                Exchange(link, link.A.Grid.Cool, link.B.Grid.Cool, link.A.NextCool, link.B.NextCool, k);
                Current(link, dt);
            }

            foreach (Source source in sources.Values)
            {
                // The ceiling jet: hot smoke runs away from a live source along the ceiling; a wall (no neighbour) stops it.
                SmokeGrid grid = rooms[source.Room].Grid;
                float[] hot = grid.Hot, next = rooms[source.Room].NextHot;
                foreach (JetCell jet in source.Jet)
                {
                    float own = hot[jet.Cell];
                    if (jet.ToX >= 0)
                    {
                        float f = own * jet.FractionX * dt;
                        next[jet.Cell] -= f;
                        next[jet.ToX] += f;
                    }

                    if (jet.ToZ >= 0)
                    {
                        float f = own * jet.FractionZ * dt;
                        next[jet.Cell] -= f;
                        next[jet.ToZ] += f;
                    }
                }
            }

            foreach (AbyssOpening opening in abysses)
            {
                if (!opening.Room.Active)
                {
                    continue;
                }

                SmokeGrid grid = opening.Room.Grid;
                Carry(grid, grid.Hot, opening.Room.NextHot, opening, dt);
                Carry(grid, grid.Cool, opening.Room.NextCool, opening, dt);

                // What the opening draws out of the room goes into the plume outside it (nothing is deleted at the door plane).
                float removed = 0f;
                for (int i = 0; i < opening.SinkCells.Length; i++)
                {
                    int cell = opening.SinkCells[i];
                    float share = Math.Min(1f, opening.SinkRate[i] * dt);
                    float hot = grid.Hot[cell] * share, cool = grid.Cool[cell] * share;
                    opening.Room.NextHot[cell] -= hot;
                    opening.Room.NextCool[cell] -= cool;
                    removed += (hot + cool) * h * h;
                }

                if (removed > 0f)
                {
                    PlumeIntake += removed;
                    PlumeOf(opening).Mass[0] += removed;
                }
            }

            foreach (Source source in sources.Values)
            {
                float[] next = rooms[source.Room].NextHot; // a canister pours hot smoke
                for (int i = 0; i < source.Cells.Length; i++)
                {
                    next[source.Cells[i]] += source.Rate * source.Weights[i] * dt / (h * h);
                }
            }

            foreach (Entry entry in rooms.Values)
            {
                if (!entry.Active)
                {
                    continue;
                }

                SmokeGrid grid = entry.Grid;
                float[] hot = grid.Hot, cool = grid.Cool, total = grid.Cells, nh = entry.NextHot, nc = entry.NextCool;
                for (int i = 0; i < hot.Length; i++)
                {
                    float vh = nh[i] > 0f ? nh[i] : 0f, vc = nc[i] > 0f ? nc[i] : 0f;
                    float turned = vh * cooled; // hot smoke cools: the mass changes kind, not size
                    hot[i] = (vh - turned) * rise;
                    cool[i] = (vc + turned) * rise;
                    total[i] = hot[i] + cool[i];
                }
            }

            float plumeKeep = (float)Math.Exp(-(plumeThinning + vent) * dt);
            foreach (SmokePlume plume in plumes)
            {
                plume.Advance(dt, plumeKeep, ref plumeLost);
            }
        }

        private static void Diffuse(SmokeGrid grid, float[] c, float[] n, float k)
        {
            Array.Copy(c, n, c.Length);
            for (int cell = 0; cell < c.Length; cell++)
            {
                int east = grid.Neighbour(cell, 0), north = grid.Neighbour(cell, 2);
                if (east >= 0)
                {
                    float f = k * (c[cell] - c[east]);
                    n[cell] -= f;
                    n[east] += f;
                }

                if (north >= 0)
                {
                    float f = k * (c[cell] - c[north]);
                    n[cell] -= f;
                    n[north] += f;
                }
            }
        }

        /// <summary>
        /// The buoyant current through one opening (see <see cref="SmokeRules.CurrentSpeed"/>; the user, 2026-11-09). Speed = CurrentSpeed times
        /// the difference of the two sides' hot share near the opening (the share of the smoke there that is still hot; clear air is cool), toward
        /// the cooler side; no difference, no current. In a sub-step
        /// q dt (q = speed x opening width x share) times the hot side's weighted mean concentration is taken from its near cells (hot and cool
        /// in proportion, never more than a cell holds) and laid into the cool side's throw cells; the same volume comes back, taken from the
        /// cool side's near cells at their own mean and laid into the hot side's near cells. What is taken is what is put, so mass is kept.
        /// </summary>
        private void Current(Link link, float dt)
        {
            Side a = link.SideA, b = link.SideB;
            if (a.NearSum <= 0f || b.NearSum <= 0f || link.Flow <= 0f)
            {
                return;
            }

            float diff = HotShare(link.A.Grid, a) - HotShare(link.B.Grid, b);
            if (Math.Abs(diff) < 1e-6f)
            {
                return;
            }

            // What drives a door current is how warm the air at the opening is against the other side, not how thick the smoke in it is:
            // a thin layer of hot smoke reaching the door is still warm air and spills out at the top. It used to be scaled by the hot smoke's
            // concentration (full speed at 1 per metre), and the 0.1 or so that reaches a door slowed the current to 0.08 m/s (2026-11-09).
            float speed = currentSpeed * Math.Abs(diff);
            float volume = speed * link.Flow * dt; // m^2 of the flat grid moved each way this sub-step
            bool fromA = diff > 0f;
            Entry hotSide = fromA ? link.A : link.B, coolSide = fromA ? link.B : link.A;
            Side hotCells = fromA ? a : b, coolCells = fromA ? b : a;
            if (coolCells.ThrowSum > 0f)
            {
                Move(hotSide, hotCells, coolSide, coolCells.Throw, coolCells.ThrowW, coolCells.ThrowSum, volume);
            }

            Move(coolSide, coolCells, hotSide, hotCells.Near, hotCells.NearW, hotCells.NearSum, volume);
        }

        /// <summary>The share of the smoke near the opening on this side that is still hot (0 where there is next to no smoke: clear air is cool).</summary>
        private static float HotShare(SmokeGrid grid, Side side)
        {
            float hot = 0f, all = 0f;
            for (int i = 0; i < side.Near.Length; i++)
            {
                int cell = side.Near[i];
                hot += grid.Hot[cell] * side.NearW[i];
                all += (grid.Hot[cell] + grid.Cool[cell]) * side.NearW[i];
            }

            return all > SmokeRules.Faint * side.NearSum ? hot / all : 0f;
        }

        private static void Move(Entry from, Side taking, Entry to, int[] cells, float[] weights, float weightSum, float volume)
        {
            float h2 = SmokeRules.CellSize * SmokeRules.CellSize;
            float hot = 0f, cool = 0f;
            for (int i = 0; i < taking.Near.Length; i++)
            {
                int cell = taking.Near[i];
                // Each cell gives a share of what it holds: the sum over cells is volume x the weighted mean concentration.
                float share = Math.Min(1f, volume * taking.NearW[i] / (taking.NearSum * h2));
                float h = from.Grid.Hot[cell] * share, c = from.Grid.Cool[cell] * share;
                from.NextHot[cell] -= h;
                from.NextCool[cell] -= c;
                hot += h * h2;
                cool += c * h2;
            }

            for (int i = 0; i < cells.Length; i++)
            {
                float part = weights[i] / weightSum / h2;
                to.NextHot[cells[i]] += hot * part;
                to.NextCool[cells[i]] += cool * part;
            }
        }

        private static void Exchange(Link link, float[] ca, float[] cb, float[] na, float[] nb, float k)
        {
            foreach (Pair pair in link.Pairs)
            {
                float f = k * pair.Weight * (ca[pair.A] - cb[pair.B]);
                na[pair.A] -= f;
                nb[pair.B] += f;
            }
        }

        private static void Carry(SmokeGrid grid, float[] c, float[] n, AbyssOpening opening, float dt)
        {
            foreach (Pull pull in opening.Pulls)
            {
                float own = c[pull.Cell];
                int toX = grid.Neighbour(pull.Cell, pull.StepX), toZ = grid.Neighbour(pull.Cell, pull.StepZ);
                if (toX >= 0)
                {
                    float f = own * pull.FractionX * dt;
                    n[pull.Cell] -= f;
                    n[toX] += f;
                }

                if (toZ >= 0)
                {
                    float f = own * pull.FractionZ * dt;
                    n[pull.Cell] -= f;
                    n[toZ] += f;
                }
            }
        }

        private float plumeLost;

        /// <summary>Smoke that left the rooms through openings onto the abyss, ever (in the unit of <see cref="Total"/>); with no thinning it is all in the plumes or off their ends.</summary>
        public float PlumeIntake { get; private set; }

        /// <summary>Smoke that went off the far end of a plume, or was dropped with a plume that had thinned out.</summary>
        public float PlumeLost
        {
            get => plumeLost;
            private set => plumeLost = value;
        }

        private SmokePlume FindPlume(RoomId room, int edge)
        {
            foreach (SmokePlume plume in plumes)
            {
                if (plume.Room.Equals(room) && plume.Edge == edge)
                {
                    return plume;
                }
            }

            return null;
        }

        private SmokePlume PlumeOf(AbyssOpening opening)
        {
            SmokePlume plume = FindPlume(opening.Id, opening.Edge);
            if (plume == null)
            {
                (float nx, float nz) = opening.Room.Grid.Outward(opening.Edge);
                float apothem = opening.Room.Grid.Apothem;
                plume = new SmokePlume(opening.Id, opening.Edge, nx * apothem, nz * apothem, nx, nz) { MouthWidth = opening.Width, Speed = opening.Speed };
                plumes.Add(plume);
            }

            return plume;
        }

        /// <summary>The plumes outside the openings of a room onto the abyss that still hold smoke (in the room's frame).</summary>
        public IReadOnlyList<SmokePlume> Plumes(RoomId room)
        {
            List<SmokePlume> list = new List<SmokePlume>();
            foreach (SmokePlume plume in plumes)
            {
                if (plume.Room.Equals(room))
                {
                    list.Add(plume);
                }
            }

            return list;
        }

        public bool HasPlume(RoomId room)
        {
            foreach (SmokePlume plume in plumes)
            {
                if (plume.Room.Equals(room))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether any plume holds smoke (nothing to read outside the rooms when not).</summary>
        public bool HasPlumes => plumes.Count > 0;

        /// <summary>The smoke in the plumes of a room, in the unit of <see cref="Total"/>.</summary>
        public float PlumeTotal(RoomId room)
        {
            float sum = 0f;
            foreach (SmokePlume plume in plumes)
            {
                if (plume.Room.Equals(room))
                {
                    sum += plume.Total;
                }
            }

            return sum;
        }

        /// <summary>The smoke outside a room's walls at a point of its frame (optical depth per metre): in a plume of that room, else 0.</summary>
        public float PlumeDensity(RoomId room, float x, float z)
        {
            float sum = 0f;
            foreach (SmokePlume plume in plumes)
            {
                if (plume.Room.Equals(room))
                {
                    sum += plume.DensityAt(x, z);
                }
            }

            return sum;
        }

        /// <summary>The way smoke drifts at a point of a plume (m/s, the room's frame), for drawing; zero outside every plume of the room.</summary>
        public (float X, float Z) PlumeFlowAt(RoomId room, float x, float z)
        {
            foreach (SmokePlume plume in plumes)
            {
                if (plume.Room.Equals(room) && plume.Contains(x, z))
                {
                    return (plume.DirX * plume.Speed, plume.DirZ * plume.Speed);
                }
            }

            return (0f, 0f);
        }

        /// <summary>The cells of an edge that an opening of <paramref name="width"/> covers (a half cell beyond it too, which counts partly).</summary>
        private static List<(int Cell, float Along)> Window(SmokeGrid grid, int edge, float width)
        {
            List<(int Cell, float Along)> list = new List<(int, float)>();
            float reach = width * 0.5f + SmokeRules.CellSize * 0.5f;
            foreach (int cell in grid.EdgeCells(edge))
            {
                float along = grid.AlongOf(cell, edge);
                if (Math.Abs(along) <= reach)
                {
                    list.Add((cell, along));
                }
            }

            return list;
        }

        /// <summary>How much of a cell at this distance from the opening's middle the opening covers (1 inside, falling to 0 half a cell past its end).</summary>
        private static float Cover(float along, float width)
        {
            float cover = (width * 0.5f - Math.Abs(along)) / SmokeRules.CellSize + 0.5f;
            return cover < 0f ? 0f : cover > 1f ? 1f : cover;
        }
    }

    /// <summary>
    /// The smoke outside one opening onto the abyss (the user, 2026-11-09: what the abyss draws out must not be deleted at the door plane). A
    /// stated model: a one-dimensional strip of <see cref="SmokeRules.CellSize"/> cells along the opening's outward normal, from the middle
    /// of the opening, <see cref="SmokeRules.PlumeLength"/> long, as wide as the opening plus <see cref="SmokeRules.PlumeSpread"/> per metre
    /// out. The smoke in it is carried out at the pull of the opening's mouth (upwind, mass kept, so it thins as the strip widens), thins by
    /// the field's plume thinning (it mixes into the abyss's air) and goes at the far end. It keeps drifting and thinning after the opening
    /// shuts. Held as mass per cell so the mouth keeps what the room lost; the room's frame, so it goes with the room.
    /// </summary>
    public sealed class SmokePlume
    {
        internal readonly float[] Mass = new float[(int)Math.Ceiling(SmokeRules.PlumeLength / SmokeRules.CellSize - 1e-4f)];

        internal SmokePlume(RoomId room, int edge, float originX, float originZ, float dirX, float dirZ)
        {
            Room = room;
            Edge = edge;
            OriginX = originX;
            OriginZ = originZ;
            DirX = dirX;
            DirZ = dirZ;
        }

        public RoomId Room { get; }

        /// <summary>The room's own edge the plume leaves by.</summary>
        public int Edge { get; }

        /// <summary>The middle of the opening, in the room's frame.</summary>
        public float OriginX { get; }
        public float OriginZ { get; }

        /// <summary>The unit vector out of the opening.</summary>
        public float DirX { get; }
        public float DirZ { get; }

        /// <summary>The opening's width and the speed the smoke is carried at, as last stated.</summary>
        public float MouthWidth { get; internal set; }
        public float Speed { get; internal set; }

        public int Count => Mass.Length;

        /// <summary>Distance of a cell's middle from the opening (m).</summary>
        public float CentreOf(int cell) => (cell + 0.5f) * SmokeRules.CellSize;

        public float WidthAt(int cell) => WidthOfS(CentreOf(cell));

        private float WidthOfS(float s) => MouthWidth + SmokeRules.PlumeSpread * s;

        /// <summary>Optical depth per metre in a cell.</summary>
        public float ConcentrationAt(int cell) => Mass[cell] / (WidthAt(cell) * SmokeRules.CellSize);

        public float Total
        {
            get
            {
                float sum = 0f;
                for (int i = 0; i < Mass.Length; i++)
                {
                    sum += Mass[i];
                }

                return sum;
            }
        }

        public float Peak
        {
            get
            {
                float peak = 0f;
                for (int i = 0; i < Mass.Length; i++)
                {
                    float c = ConcentrationAt(i);
                    if (c > peak)
                    {
                        peak = c;
                    }
                }

                return peak;
            }
        }

        /// <summary>Along and across the plume at a point of the room's frame.</summary>
        private void Local(float x, float z, out float s, out float lateral)
        {
            float dx = x - OriginX, dz = z - OriginZ;
            s = dx * DirX + dz * DirZ;
            lateral = -dx * DirZ + dz * DirX;
        }

        /// <summary>Whether the point lies in the strip.</summary>
        public bool Contains(float x, float z)
        {
            Local(x, z, out float s, out float lateral);
            return s >= 0f && s < SmokeRules.PlumeLength && Math.Abs(lateral) <= WidthOfS(s) * 0.5f;
        }

        /// <summary>The smoke at a point (linear between cell middles along the strip); 0 outside the strip.</summary>
        public float DensityAt(float x, float z)
        {
            if (!Contains(x, z))
            {
                return 0f;
            }

            Local(x, z, out float s, out _);
            float f = s / SmokeRules.CellSize - 0.5f;
            int i0 = (int)Math.Floor(f);
            float t = f - i0;
            float a = ConcentrationAt(Math.Max(0, Math.Min(Mass.Length - 1, i0)));
            float b = ConcentrationAt(Math.Max(0, Math.Min(Mass.Length - 1, i0 + 1)));
            return a + (b - a) * t;
        }

        internal void Advance(float dt, float keep, ref float lost)
        {
            float move = Math.Min(1f, Speed * dt / SmokeRules.CellSize);
            for (int i = Mass.Length - 1; i >= 0; i--)
            {
                float carried = Mass[i] * move;
                Mass[i] -= carried;
                if (i + 1 < Mass.Length)
                {
                    Mass[i + 1] += carried;
                }
                else
                {
                    lost += carried; // past the far end
                }
            }

            for (int i = 0; i < Mass.Length; i++)
            {
                // Thinning mixes smoke into the abyss's air: it is not counted as carried off the end.
                Mass[i] *= keep;
            }
        }
    }
}
