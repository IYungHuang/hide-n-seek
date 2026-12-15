using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// Where one body can go inside one room, around its props. Each cell knows the clearance overhead: a solid block
    /// leaves none, a roof leaves the gap under it. A cell is blocked when the body cannot fit even crouched, and needs
    /// a crouch when it cannot stand. Blocks are inflated by the body's radius, so a body that is too wide for a gap
    /// finds it closed (a body with chest armour or shoulder plates is as wide as the widest collider block a prop meets, standing where there is headroom and crouched where a low ceiling forces the crouch, <see cref="BodySpec.ClearanceRadius"/>). Points outside the grid count as free (walls and doors are handled elsewhere). A movable prop the
    /// body is strong enough to shift (<see cref="PushRules.ShoveSeconds"/> finite) is not a wall but a costly cell: shoving
    /// it along its own width takes that many seconds, which the route pays at the body's walking speed, so it goes round
    /// when the detour costs less time and through when it does not. A prop it cannot shift is a wall.
    /// </summary>
    public sealed class RoomNavGrid
    {
        /// <summary>A block whose underside is this low is solid to the floor: nothing passes under it.</summary>
        public const float SolidBelow = 0.3f;

        private const float Diagonal = 1.41421356f;
        private const float CrouchCost = 2f;

        private readonly float originX;
        private readonly float originZ;
        private readonly float cell;
        private readonly int size;
        private readonly float standHeight;
        private readonly float crouchHeight;
        private readonly float[] clearance;
        private readonly bool[] costly;

        // The prop standing in a costly cell: what shoving it takes.
        private readonly float[] propMass;
        private readonly float[] propFriction;
        private readonly float[] propHalfX;
        private readonly float[] propHalfZ;
        private readonly BodySpec body;
        private readonly float walkSpeed;

        // A* scratch, reused between searches.
        private readonly float[] cost;
        private readonly int[] parent;
        private readonly bool[] closed;
        private readonly List<(float Priority, int Index)> heap = new List<(float Priority, int Index)>();
        private readonly List<int> path = new List<int>();

        public RoomNavGrid(
            float centerX, float centerZ, float halfExtent, IReadOnlyList<PropBox> props,
            float bodyRadius, float standHeight, float crouchHeight, float cellSize = 0.25f, BodySpec body = null, float walkSpeed = 0f)
            : this(centerX, centerZ, halfExtent, props, null, null, bodyRadius, standHeight, crouchHeight, cellSize, body, walkSpeed)
        {
        }

        /// <summary>
        /// As above, with the room's <paramref name="walls"/> (walls and door posts) kept a body's widest half width away, except inside
        /// the <paramref name="lanes"/>: each a strip along a door's axis (a <see cref="WallBlock"/> whose long side is the axis) where
        /// a body centred on the axis fits between the posts. The lanes are kept open because the free width a heavy body has there
        /// (the opening less twice its half width, 0.22 m for the Breaker) can fall between cell centres; props still block them.
        /// Without the walls the grid planned through the gap between a prop and a wall that the body did not fit, and a heavy oni
        /// stood wedged there (the user's recording, 2026-11-02).
        /// </summary>
        public RoomNavGrid(
            float centerX, float centerZ, float halfExtent, IReadOnlyList<PropBox> props, IReadOnlyList<WallBlock> walls, IReadOnlyList<WallBlock> lanes,
            float bodyRadius, float standHeight, float crouchHeight, float cellSize = 0.25f, BodySpec body = null, float walkSpeed = 0f)
        {
            this.body = body;
            this.walkSpeed = walkSpeed;
            cell = cellSize;
            size = Math.Max(1, (int)Math.Ceiling(halfExtent * 2f / cellSize));
            originX = centerX - size * cellSize * 0.5f;
            originZ = centerZ - size * cellSize * 0.5f;
            this.standHeight = standHeight;
            this.crouchHeight = crouchHeight;

            int count = size * size;
            clearance = new float[count];
            costly = new bool[count];
            propMass = new float[count];
            propFriction = new float[count];
            propHalfX = new float[count];
            propHalfZ = new float[count];
            cost = new float[count];
            parent = new int[count];
            closed = new bool[count];
            for (int i = 0; i < count; i++)
            {
                clearance[i] = float.MaxValue;
            }

            // Precompute static wall clearance once (independent of crouched posture) using AABB bounds
            // instead of brute-forcing every cell x every wall on every posture pass.
            float[] wallClearance = null;
            if (walls != null && walls.Count > 0)
            {
                wallClearance = BuildWallClearance(walls, lanes, bodyRadius, count);
            }

            // A block is as wide to this body as the widest collider it meets (BodySpec.ClearanceRadius), in the posture the body has
            // at the cell: standing wherever it has headroom, crouched only where a low ceiling forces the crouch. The posture comes
            // from the clearance, which the blocks' widths in turn set, so the grid is laid again until no cell changes (a
            // crouched body only ever meets more, so the clearance only shrinks and this ends).
            bool[] crouched = new bool[count];
            for (int pass = 0; pass < count + 1; pass++)
            {
                for (int i = 0; i < count; i++)
                {
                    clearance[i] = float.MaxValue;
                    costly[i] = false;
                }

                for (int p = 0; p < props.Count; p++)
                {
                    PlaceBox(props[p], bodyRadius, crouched);
                }

                if (wallClearance != null)
                {
                    for (int i = 0; i < count; i++)
                    {
                        float wc = wallClearance[i];
                        if (wc < float.MaxValue)
                        {
                            clearance[i] = Math.Min(clearance[i], wc);
                            costly[i] = false;
                        }
                    }
                }

                bool changed = false;
                for (int i = 0; i < count; i++)
                {
                    bool forced = clearance[i] < standHeight;
                    if (forced != crouched[i])
                    {
                        crouched[i] = forced;
                        changed = true;
                    }
                }

                if (!changed)
                {
                    break;
                }
            }
        }

        private float[] BuildWallClearance(IReadOnlyList<WallBlock> walls, IReadOnlyList<WallBlock> lanes, float bodyRadius, int count)
        {
            var wallClearance = new float[count];
            for (int i = 0; i < count; i++)
            {
                wallClearance[i] = float.MaxValue;
            }

            bool[] inLaneGrid = null;
            if (lanes != null && lanes.Count > 0)
            {
                inLaneGrid = new bool[count];
                for (int l = 0; l < lanes.Count; l++)
                {
                    WallBlock lane = lanes[l];
                    float ex = Math.Abs(lane.AxisX) * lane.HalfLength + Math.Abs(lane.AxisZ) * lane.HalfWidth;
                    float ez = Math.Abs(lane.AxisZ) * lane.HalfLength + Math.Abs(lane.AxisX) * lane.HalfWidth;
                    int minX = Math.Max(0, (int)Math.Floor((lane.CenterX - ex - originX) / cell));
                    int maxX = Math.Min(size - 1, (int)Math.Floor((lane.CenterX + ex - originX) / cell));
                    int minZ = Math.Max(0, (int)Math.Floor((lane.CenterZ - ez - originZ) / cell));
                    int maxZ = Math.Min(size - 1, (int)Math.Floor((lane.CenterZ + ez - originZ) / cell));
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        float cz = CenterZ(z);
                        int row = z * size;
                        for (int x = minX; x <= maxX; x++)
                        {
                            if (!inLaneGrid[row + x] && lane.DistanceTo(CenterX(x), cz) <= 0f)
                            {
                                inLaneGrid[row + x] = true;
                            }
                        }
                    }
                }
            }

            for (int w = 0; w < walls.Count; w++)
            {
                WallBlock wall = walls[w];
                float inflate = body != null ? Math.Max(bodyRadius, body.ClearanceRadius(wall.Bottom, wall.Top, false)) : bodyRadius;
                float overhead = wall.Bottom <= SolidBelow ? 0f : wall.Bottom;
                float ex = Math.Abs(wall.AxisX) * wall.HalfLength + Math.Abs(wall.AxisZ) * wall.HalfWidth + inflate;
                float ez = Math.Abs(wall.AxisZ) * wall.HalfLength + Math.Abs(wall.AxisX) * wall.HalfWidth + inflate;
                int minX = Math.Max(0, (int)Math.Floor((wall.CenterX - ex - originX) / cell));
                int maxX = Math.Min(size - 1, (int)Math.Floor((wall.CenterX + ex - originX) / cell));
                int minZ = Math.Max(0, (int)Math.Floor((wall.CenterZ - ez - originZ) / cell));
                int maxZ = Math.Min(size - 1, (int)Math.Floor((wall.CenterZ + ez - originZ) / cell));
                for (int z = minZ; z <= maxZ; z++)
                {
                    float cz = CenterZ(z);
                    int row = z * size;
                    for (int x = minX; x <= maxX; x++)
                    {
                        int index = row + x;
                        if (wallClearance[index] <= overhead)
                        {
                            continue;
                        }
                        if (inLaneGrid != null && inLaneGrid[index] && !wall.KeptInLanes)
                        {
                            continue;
                        }
                        if (wall.DistanceTo(CenterX(x), cz) <= inflate)
                        {
                            wallClearance[index] = Math.Min(wallClearance[index], overhead);
                        }
                    }
                }
            }

            return wallClearance;
        }

        private void PlaceBox(PropBox box, float bodyRadius, bool[] crouched)
        {
            float overhead = box.Bottom <= SolidBelow ? 0f : box.Bottom;
            bool pushable = overhead <= 0f && body != null && walkSpeed > 0f && box.Mass > 0f
                            && !float.IsInfinity(PushRules.ShoveSeconds(body, box.Mass, box.Friction, 1f));
            float widest = body != null
                ? Math.Max(bodyRadius, Math.Max(body.ClearanceRadius(box.Bottom, box.Top, false), body.ClearanceRadius(box.Bottom, box.Top, true)))
                : bodyRadius;
            int minX = Math.Max(0, (int)Math.Floor((box.CenterX - box.HalfX - widest - originX) / cell));
            int maxX = Math.Min(size - 1, (int)Math.Floor((box.CenterX + box.HalfX + widest - originX) / cell));
            int minZ = Math.Max(0, (int)Math.Floor((box.CenterZ - box.HalfZ - widest - originZ) / cell));
            int maxZ = Math.Min(size - 1, (int)Math.Floor((box.CenterZ + box.HalfZ + widest - originZ) / cell));
            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    int index = z * size + x;
                    float inflate = body != null ? Math.Max(bodyRadius, body.ClearanceRadius(box.Bottom, box.Top, crouched[index])) : bodyRadius;
                    float cx = CenterX(x);
                    float cz = CenterZ(z);
                    if (Math.Abs(cx - box.CenterX) <= box.HalfX + inflate &&
                        Math.Abs(cz - box.CenterZ) <= box.HalfZ + inflate)
                    {
                        if (pushable)
                        {
                            costly[index] = true;
                            propMass[index] = box.Mass;
                            propFriction[index] = box.Friction;
                            propHalfX[index] = box.HalfX;
                            propHalfZ[index] = box.HalfZ;
                            continue;
                        }

                        clearance[index] = Math.Min(clearance[index], overhead);
                    }
                }
            }
        }

        /// <summary>
        /// What one step through a costly cell adds, in cell lengths of walking: the seconds to shove the prop along its width
        /// in the direction of the step (<see cref="PushRules.ShoveSeconds"/>), shared out over the cells of that width, at
        /// the body's walking speed.
        /// </summary>
        private float ShoveCost(int index, int dx, int dz, float stepCells)
        {
            float length = (float)Math.Sqrt(dx * dx + dz * dz);
            float ux = Math.Abs(dx) / length;
            float uz = Math.Abs(dz) / length;
            float width = 2f * (ux * propHalfX[index] + uz * propHalfZ[index]);
            float seconds = PushRules.ShoveSeconds(body, propMass[index], propFriction[index], width);
            float share = Math.Min(1f, stepCells * cell / width);
            return seconds * share * walkSpeed / cell;
        }

        /// <summary>A prop this body can shove stands here: walkable, but dear.</summary>
        public bool IsCostly(float x, float z)
        {
            int index = IndexOf(x, z);
            return index >= 0 && costly[index];
        }

        /// <summary>This body cannot stand here (a block, inflated by its clearance, is in the way; crouching allowed or not). Outside the grid is not blocked.</summary>
        public bool IsBlocked(float x, float z, bool allowCrouch)
        {
            int index = IndexOf(x, z);
            return index >= 0 && BlockedAt(index, allowCrouch);
        }

        // The connected free areas (4-neighbour), labelled once per posture rule: [0] standing only, [1] crouching allowed.
        private readonly int[][] regionOf = new int[2][];
        private readonly int[] mainRegion = new int[2];

        /// <summary>
        /// (x, z) is free and in the largest connected free area of the grid: the room proper, not a pocket the inflated blocks close
        /// off (where a body that got in by contact is the only way in). Outside the grid counts as in it.
        /// </summary>
        public bool InMainRegion(float x, float z, bool allowCrouch)
        {
            int index = IndexOf(x, z);
            if (index < 0)
            {
                return true;
            }

            int k = allowCrouch ? 1 : 0;
            if (regionOf[k] == null)
            {
                LabelRegions(k, allowCrouch);
            }

            return regionOf[k][index] == mainRegion[k] && mainRegion[k] > 0;
        }

        private void LabelRegions(int k, bool allowCrouch)
        {
            int[] label = new int[clearance.Length];
            var sizes = new List<int> { 0 };
            var stack = new Stack<int>();
            for (int i = 0; i < label.Length; i++)
            {
                if (label[i] != 0 || BlockedAt(i, allowCrouch))
                {
                    continue;
                }

                int id = sizes.Count;
                int count = 0;
                label[i] = id;
                stack.Push(i);
                while (stack.Count > 0)
                {
                    int at = stack.Pop();
                    count++;
                    int ax = at % size, az = at / size;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = ax + (d == 0 ? 1 : d == 1 ? -1 : 0);
                        int nz = az + (d == 2 ? 1 : d == 3 ? -1 : 0);
                        if (nx < 0 || nz < 0 || nx >= size || nz >= size)
                        {
                            continue;
                        }

                        int n = nz * size + nx;
                        if (label[n] == 0 && !BlockedAt(n, allowCrouch))
                        {
                            label[n] = id;
                            stack.Push(n);
                        }
                    }
                }

                sizes.Add(count);
            }

            int best = 0;
            for (int id = 1; id < sizes.Count; id++)
            {
                if (sizes[id] > sizes[best])
                {
                    best = id;
                }
            }

            regionOf[k] = label;
            mainRegion[k] = best;
        }

        /// <summary>Free height over this point (positive infinity-like when nothing is overhead).</summary>
        public float ClearanceAt(float x, float z)
        {
            int index = IndexOf(x, z);
            return index < 0 ? float.MaxValue : clearance[index];
        }

        /// <summary>Nothing on the segment stops this body or costs it a shove (a low roof it can crouch under does not).</summary>
        public bool StraightClear(float ax, float az, float bx, float bz) =>
            StraightClear(ax, az, bx, bz, true);

        /// <summary>As above; with <paramref name="allowCrouch"/> false a low cell is as solid as a wall.</summary>
        public bool StraightClear(float ax, float az, float bx, float bz, bool allowCrouch) =>
            StraightClear(ax, az, bx, bz, allowCrouch, float.NaN, float.NaN, 0f);

        /// <summary>
        /// As above; with <paramref name="avoidRadius"/> > 0 tests if the direct segment passes within <paramref name="avoidRadius"/>
        /// of (<paramref name="avoidX"/>, <paramref name="avoidZ"/>). If so, the line is considered blocked.
        /// </summary>
        public bool StraightClear(
            float ax, float az, float bx, float bz, bool allowCrouch,
            float avoidX, float avoidZ, float avoidRadius)
        {
            float dx = bx - ax;
            float dz = bz - az;
            float lengthSq = dx * dx + dz * dz;
            if (lengthSq < 1e-6f)
            {
                return true;
            }

            if (avoidRadius > 0f && !float.IsNaN(avoidX) && !float.IsNaN(avoidZ))
            {
                float tProj = ((avoidX - ax) * dx + (avoidZ - az) * dz) / lengthSq;
                if (tProj > 0.05f && tProj < 0.98f)
                {
                    float closeX = ax + dx * tProj;
                    float closeZ = az + dz * tProj;
                    float distSq = (avoidX - closeX) * (avoidX - closeX) + (avoidZ - closeZ) * (avoidZ - closeZ);
                    if (distSq < avoidRadius * avoidRadius)
                    {
                        return false;
                    }
                }
            }

            float length = (float)Math.Sqrt(lengthSq);
            int steps = Math.Max(1, (int)Math.Ceiling(length / (cell * 0.5f)));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int index = IndexOf(ax + dx * t, az + dz * t);
                if (index >= 0 && (BlockedAt(index, allowCrouch) || costly[index]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Some cell within <paramref name="lookAhead"/> of the point is too low to stand in.</summary>
        public bool NeedsCrouch(float x, float z, float lookAhead)
        {
            int reach = (int)Math.Ceiling(lookAhead / cell);
            int cx = (int)Math.Floor((x - originX) / cell);
            int cz = (int)Math.Floor((z - originZ) / cell);
            for (int dz = -reach; dz <= reach; dz++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int gx = cx + dx;
                    int gz = cz + dz;
                    if (gx < 0 || gz < 0 || gx >= size || gz >= size)
                    {
                        continue;
                    }

                    float ox = CenterX(gx) - x;
                    float oz = CenterZ(gz) - z;
                    if (ox * ox + oz * oz > lookAhead * lookAhead + cell * cell)
                    {
                        continue;
                    }

                    float c = clearance[gz * size + gx];
                    if (c < standHeight && c >= crouchHeight)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Where to head next on the way from one point to another: the target itself when the way is clear, otherwise
        /// the furthest point of the shortest route that can be walked to in a straight line. When the target cannot be
        /// reached (it is inside something this body does not fit), the route ends at the reachable point nearest to it.
        /// False only when the body stands somewhere it cannot be and there is no free cell next to it.
        /// </summary>
        public bool NextWaypoint(float fromX, float fromZ, float toX, float toZ, out float waypointX, out float waypointZ) =>
            NextWaypoint(fromX, fromZ, toX, toZ, true, out waypointX, out waypointZ, float.NaN, float.NaN, 0f);

        /// <summary>As above; with <paramref name="allowCrouch"/> false the route only uses cells this body can stand in.</summary>
        public bool NextWaypoint(
            float fromX, float fromZ, float toX, float toZ, bool allowCrouch, out float waypointX, out float waypointZ) =>
            NextWaypoint(fromX, fromZ, toX, toZ, allowCrouch, out waypointX, out waypointZ, float.NaN, float.NaN, 0f);

        /// <summary>As above; optionally biases the route away from an obstacle or ally at (<paramref name="avoidX"/>, <paramref name="avoidZ"/>).</summary>
        public bool NextWaypoint(
            float fromX, float fromZ, float toX, float toZ, bool allowCrouch, out float waypointX, out float waypointZ,
            float avoidX, float avoidZ, float avoidRadius)
        {
            waypointX = toX;
            waypointZ = toZ;
            if (StraightClear(fromX, fromZ, toX, toZ, allowCrouch, avoidX, avoidZ, avoidRadius))
            {
                return true;
            }

            int start = IndexOf(fromX, fromZ);
            if (start < 0)
            {
                return true;
            }

            if (BlockedAt(start, allowCrouch))
            {
                int free = NearestFree(start, 4, allowCrouch);
                if (free < 0)
                {
                    waypointX = fromX;
                    waypointZ = fromZ;
                    return false;
                }

                waypointX = CenterX(free % size);
                waypointZ = CenterZ(free / size);
                return true;
            }

            int goal = IndexOf(Clamp(toX, originX), Clamp(toZ, originZ));
            int end = Search(start, goal, allowCrouch, avoidX, avoidZ, avoidRadius);
            BuildPath(end);

            for (int i = path.Count - 1; i >= 1; i--)
            {
                int index = path[i];
                bool exact = index == goal && !BlockedAt(goal, allowCrouch);
                float x = exact ? toX : CenterX(index % size);
                float z = exact ? toZ : CenterZ(index / size);
                if (StraightClear(fromX, fromZ, x, z, allowCrouch, avoidX, avoidZ, avoidRadius))
                {
                    waypointX = x;
                    waypointZ = z;
                    return true;
                }
            }

            if (path.Count >= 2)
            {
                waypointX = CenterX(path[1] % size);
                waypointZ = CenterZ(path[1] / size);
            }
            else
            {
                // Already as close as this body gets. When the target is what is closed off (inside a passage too low for it) that is
                // where it waits. When the body itself is: it can reach less than half of the room's free cells, a pocket that the
                // grid's widest-block inflation closes but that the body got into by contact; standing still there for good is never
                // right (an oni stood 50 s in one), so the caller is told there is no way and decides.
                waypointX = fromX;
                waypointZ = fromZ;
                return reached * 2 >= FreeCells(allowCrouch);
            }

            return true;
        }

        private bool BlockedAt(int index, bool allowCrouch) => clearance[index] < (allowCrouch ? crouchHeight : standHeight);

        private float CenterX(int x) => originX + (x + 0.5f) * cell;
        private float CenterZ(int z) => originZ + (z + 0.5f) * cell;

        private float Clamp(float value, float origin) =>
            Math.Min(origin + size * cell - cell * 0.5f, Math.Max(origin + cell * 0.5f, value));

        private int IndexOf(float x, float z)
        {
            int gx = (int)Math.Floor((x - originX) / cell);
            int gz = (int)Math.Floor((z - originZ) / cell);
            if (gx < 0 || gz < 0 || gx >= size || gz >= size)
            {
                return -1;
            }

            return gz * size + gx;
        }

        private int NearestFree(int from, int rings, bool allowCrouch)
        {
            int fx = from % size;
            int fz = from / size;
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int dz = -rings; dz <= rings; dz++)
            {
                for (int dx = -rings; dx <= rings; dx++)
                {
                    int x = fx + dx;
                    int z = fz + dz;
                    if (x < 0 || z < 0 || x >= size || z >= size || BlockedAt(z * size + x, allowCrouch))
                    {
                        continue;
                    }

                    int distance = dx * dx + dz * dz;
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = z * size + x;
                    }
                }
            }

            return best;
        }

        /// <summary>A* from start toward goal. Returns the goal, or the reached cell nearest to it when it cannot be reached.</summary>
        // Cells the last search closed (could reach).
        private int reached;

        private int FreeCells(bool allowCrouch)
        {
            int free = 0;
            for (int i = 0; i < clearance.Length; i++)
            {
                if (!BlockedAt(i, allowCrouch))
                {
                    free++;
                }
            }

            return free;
        }

        private int Search(int start, int goal, bool allowCrouch, float avoidX = float.NaN, float avoidZ = float.NaN, float avoidRadius = 0f)
        {
            bool hasAvoid = avoidRadius > 0f && !float.IsNaN(avoidX) && !float.IsNaN(avoidZ);
            float avoidRadiusSq = avoidRadius * avoidRadius;

            for (int i = 0; i < cost.Length; i++)
            {
                cost[i] = float.MaxValue;
                parent[i] = -1;
                closed[i] = false;
            }

            heap.Clear();
            reached = 0;
            cost[start] = 0f;
            Push(start, goal);
            int nearest = start;
            float nearestDistance = Heuristic(start, goal);
            while (heap.Count > 0)
            {
                int current = Pop();
                if (closed[current])
                {
                    continue;
                }

                closed[current] = true;
                reached++;
                float distance = Heuristic(current, goal);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = current;
                }

                if (current == goal)
                {
                    return goal;
                }

                int cx = current % size;
                int cz = current / size;
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0)
                        {
                            continue;
                        }

                        int x = cx + dx;
                        int z = cz + dz;
                        if (x < 0 || z < 0 || x >= size || z >= size)
                        {
                            continue;
                        }

                        int next = z * size + x;
                        if (closed[next] || BlockedAt(next, allowCrouch))
                        {
                            continue;
                        }

                        // No cutting corners past a blocked cell.
                        if (dx != 0 && dz != 0 &&
                            (BlockedAt(cz * size + x, allowCrouch) || BlockedAt(z * size + cx, allowCrouch)))
                        {
                            continue;
                        }

                        float step = dx != 0 && dz != 0 ? Diagonal : 1f;
                        if (allowCrouch && clearance[next] < standHeight)
                        {
                            step *= CrouchCost;
                        }

                        if (costly[next])
                        {
                            step += ShoveCost(next, dx, dz, step);
                        }

                        if (hasAvoid)
                        {
                            float nx = CenterX(x);
                            float nz = CenterZ(z);
                            float distSq = (nx - avoidX) * (nx - avoidX) + (nz - avoidZ) * (nz - avoidZ);
                            if (distSq < avoidRadiusSq)
                            {
                                float dist = (float)Math.Sqrt(distSq);
                                step += (avoidRadius - dist) * 20f + 10f;
                            }
                        }

                        float total = cost[current] + step;
                        if (total < cost[next])
                        {
                            cost[next] = total;
                            parent[next] = current;
                            Push(next, goal);
                        }
                    }
                }
            }

            return nearest;
        }

        private void BuildPath(int end)
        {
            path.Clear();
            for (int index = end; index >= 0; index = parent[index])
            {
                path.Add(index);
            }

            path.Reverse();
        }

        private float Heuristic(int index, int goal)
        {
            float dx = index % size - goal % size;
            float dz = index / size - goal / size;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        // Entries keep the priority they were pushed with; a cheaper route pushes the cell again and the stale entry is
        // skipped when popped (it is already closed).
        private void Push(int index, int goal)
        {
            float priority = cost[index] + Heuristic(index, goal);
            heap.Add((priority, index));
            int child = heap.Count - 1;
            while (child > 0)
            {
                int up = (child - 1) / 2;
                if (heap[up].Priority <= priority)
                {
                    break;
                }

                heap[child] = heap[up];
                child = up;
            }

            heap[child] = (priority, index);
        }

        private int Pop()
        {
            int top = heap[0].Index;
            (float Priority, int Index) last = heap[heap.Count - 1];
            heap.RemoveAt(heap.Count - 1);
            if (heap.Count == 0)
            {
                return top;
            }

            int at = 0;
            while (true)
            {
                int left = at * 2 + 1;
                if (left >= heap.Count)
                {
                    break;
                }

                int right = left + 1;
                int smaller = right < heap.Count && heap[right].Priority < heap[left].Priority ? right : left;
                if (heap[smaller].Priority >= last.Priority)
                {
                    break;
                }

                heap[at] = heap[smaller];
                at = smaller;
            }

            heap[at] = last;
            return top;
        }
    }
}
