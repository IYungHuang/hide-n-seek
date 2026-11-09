using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The smoke of the floor (D-083, the user's picks 2026-11-09): the Core <see cref="SmokeField"/> with a grid in the frame of every room,
    /// fed each step from what the rooms, edges and doors are doing now. It reads the layout and the doors and writes nothing back; the
    /// canisters (<see cref="SmokeCloud"/>) are its sources, and what the oni's sight and the picture read is <see cref="Density"/>.
    /// <para>
    /// Openings (a stated model): a swing door lets through the gap its two leaves' tips leave along the doorway, half the opening times
    /// (1 - cos angle) for each leaf, so a door ajar leaks a little, one leaf open lets half as much as two; a turnstile and a roll-up grate
    /// are bars, <see cref="SmokeRules.GratingShare"/> of an opening (a grate that has risen is all of it); a bulkhead door opens as far as it
    /// has slid; a fallen turnstile and a broken wall are holes. Rooms that are apart, and doors facing no room, open onto the abyss
    /// instead, drawing smoke out (never in), weighted by <see cref="AbyssDraftRules"/> for a swing door like the wind is; what is drawn out
    /// drifts on as a plume outside the opening (<see cref="SmokePlume"/>), which sight reads too. A shut wall or
    /// door gives nothing: smoke does not cross it.
    /// </para>
    /// </summary>
    public sealed class SmokeAir : MonoBehaviour
    {
        /// <summary>The floor's walls are 0.5 m thick and the room's air ends at their inner face (the walls' half thickness inside the hexagon).</summary>
        public const float WallHalfThickness = 0.25f;

        /// <summary>A hole in a wall with no door in it (a broken wall) is as wide as its plug.</summary>
        private const float BrokenWallWidth = 2.3f;

        private const float HeightBelowFloor = 0.3f;

        private SmokeField field;
        private RoomMap map;
        private readonly Dictionary<RoomId, Room> rooms = new Dictionary<RoomId, Room>();
        private readonly List<RoomId> smoky = new List<RoomId>();
        private readonly SmokeView view = new SmokeView();
        private float carry;
        private int nextHandle = 1;

        /// <summary>The field the game reads (null before <see cref="Build"/>).</summary>
        public SmokeField Field => field;

        /// <summary>Counts the field's steps (a view over it knows when to look again).</summary>
        public int StepCount { get; private set; }

        /// <summary>No smoke anywhere and nothing burning: everything that reads smoke can skip it.</summary>
        public bool IsIdle => field == null || field.IsIdle;

        public IReadOnlyList<RoomId> SmokyRooms => smoky;

        /// <summary>What the smoke looks like (the puffs under each room); the field is what the rules read.</summary>
        public SmokeView View => view;

        public Room RoomOf(RoomId id) => rooms.TryGetValue(id, out Room room) ? room : null;

        /// <summary>A grid for every room of the new map, nothing in them; canisters of the old floor are gone.</summary>
        public void Build(RoomMap newMap)
        {
            DestroyClouds();
            view.Reset();
            map = newMap;
            field = new SmokeField();
            rooms.Clear();
            smoky.Clear();
            carry = 0f;
            StepCount = 0;
            if (map == null)
            {
                return;
            }

            float apothem = HexGeometry.Radius * 0.8660254f - WallHalfThickness;
            foreach (Room room in map.Rooms)
            {
                RoomId id = RoomMap.ToId(room);
                HexCell home = HexCell.Of(id);
                (float hx, float hz) = HexGeometry.CellCenter(home);
                List<(float X, float Z)> outward = new List<(float, float)>(6);
                for (int l = 0; l < 6; l++)
                {
                    // A room is built facing local edge l toward world edge l, so its own outward directions are the ones to its six neighbours' cells.
                    (float nx, float nz) = HexGeometry.CellCenter(home.Step(l));
                    float dx = nx - hx, dz = nz - hz;
                    float length = Mathf.Sqrt(dx * dx + dz * dz);
                    outward.Add((dx / length, dz / length));
                }

                field.AddRoom(id, new SmokeGrid(apothem, outward));
                rooms[id] = room;
            }
        }

        /// <summary>Takes all the smoke and every canister away (a round reset).</summary>
        public void Clear()
        {
            DestroyClouds();
            field?.Clear();
            view.Clear();
            smoky.Clear();
            carry = 0f;
        }

        private static void DestroyClouds()
        {
            foreach (SmokeCloud cloud in new List<SmokeCloud>(SmokeCloud.ActiveClouds))
            {
                if (cloud != null)
                {
                    cloud.gameObject.SetActive(false);
                    Destroy(cloud.gameObject);
                }
            }

            SmokeCloud.ActiveClouds.Clear();
        }

        /// <summary>The air at the game's own instance, or none.</summary>
        public static SmokeAir Current => GrayboxGame.Instance != null ? GrayboxGame.Instance.Air : null;

        /// <summary>Whether smoke stops sight from <paramref name="from"/> to <paramref name="to"/>; false when there is no smoke about.</summary>
        public static bool Obscured(Vector3 from, Vector3 to)
        {
            SmokeAir air = Current;
            return air != null && air.IsObscured(from, to);
        }

        /// <summary>The room whose air holds this point, and the point in the room's own frame; false between rooms, over the abyss, or above the smoke.</summary>
        public bool TryRoomAt(Vector3 world, out Room room, out Vector3 local)
        {
            room = null;
            local = default;
            if (field == null)
            {
                return false;
            }

            float reach = HexGeometry.Radius + 0.1f;
            foreach (KeyValuePair<RoomId, Room> pair in rooms)
            {
                Room each = pair.Value;
                if (each == null)
                {
                    continue;
                }

                float dx = each.Center.x - world.x, dz = each.Center.z - world.z;
                if (dx * dx + dz * dz > reach * reach)
                {
                    continue;
                }

                Vector3 at = each.transform.InverseTransformPoint(world);
                if (at.y >= -HeightBelowFloor && at.y <= SmokeRules.SmokeHeight && field.GridOf(pair.Key).Contains(at.x, at.z))
                {
                    room = each;
                    local = at;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The smoke at a point of the world (optical depth per metre): the room's own where the point is in a room's air, else the plume
        /// outside an opening onto the abyss if it lies in one (<see cref="PlumeDensity"/>), else 0.
        /// </summary>
        public float Density(Vector3 world)
        {
            if (IsIdle)
            {
                return 0f;
            }

            if (TryRoomAt(world, out Room room, out Vector3 local))
            {
                return field.Density(RoomMap.ToId(room), local.x, local.z);
            }

            return PlumeDensity(world);
        }

        /// <summary>
        /// The smoke of the plumes outside openings onto the abyss at a point of the world (each plume is in the frame of the room whose
        /// opening it leaves, so the point is turned into that room's frame; the plume is as tall as the room's smoke).
        /// </summary>
        public float PlumeDensity(Vector3 world)
        {
            if (field == null || !field.HasPlumes)
            {
                return 0f;
            }

            float reach = HexGeometry.Radius + SmokeRules.PlumeLength + 1f;
            float sum = 0f;
            foreach (KeyValuePair<RoomId, Room> pair in rooms)
            {
                Room each = pair.Value;
                if (each == null || !field.HasPlume(pair.Key))
                {
                    continue;
                }

                float dx = each.Center.x - world.x, dz = each.Center.z - world.z;
                if (dx * dx + dz * dz > reach * reach)
                {
                    continue;
                }

                Vector3 at = each.transform.InverseTransformPoint(world);
                if (at.y >= -HeightBelowFloor && at.y <= SmokeRules.SmokeHeight)
                {
                    sum += field.PlumeDensity(pair.Key, at.x, at.z);
                }
            }

            return sum;
        }

        /// <summary>The smoke along a line, summed every <see cref="SmokeRules.SampleStep"/> m (optical depth). The gap between rooms holds none.</summary>
        public float OpticalDepth(Vector3 from, Vector3 to)
        {
            if (IsIdle)
            {
                return 0f;
            }

            Vector3 along = to - from;
            float length = along.magnitude;
            if (length < 1e-3f)
            {
                return 0f;
            }

            int count = Mathf.Max(1, Mathf.CeilToInt(length / SmokeRules.SampleStep));
            float step = length / count;
            float sum = 0f;
            for (int i = 0; i < count; i++)
            {
                sum += Density(from + along * ((i + 0.5f) / count)) * step;
            }

            return sum;
        }

        /// <summary>The sight from <paramref name="from"/> to <paramref name="to"/> is stopped by smoke (the sum along it reaches <see cref="SmokeRules.BlockDepth"/>).</summary>
        public bool IsObscured(Vector3 from, Vector3 to)
        {
            if (IsIdle)
            {
                return false;
            }

            Vector3 along = to - from;
            float length = along.magnitude;
            if (length < 1e-3f)
            {
                return false;
            }

            int count = Mathf.Max(1, Mathf.CeilToInt(length / SmokeRules.SampleStep));
            float step = length / count;
            float sum = 0f;
            for (int i = 0; i < count; i++)
            {
                sum += Density(from + along * ((i + 0.5f) / count)) * step;
                if (SmokeRules.Blocks(sum))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>How far a ray from <paramref name="from"/> along <paramref name="direction"/> sees before smoke stops it, at most <paramref name="maxDistance"/>.</summary>
        public float SightLimit(Vector3 from, Vector3 direction, float maxDistance)
        {
            if (IsIdle)
            {
                return maxDistance;
            }

            float sum = 0f;
            float step = SmokeRules.SampleStep;
            for (float d = 0f; d < maxDistance; d += step)
            {
                float piece = Mathf.Min(step, maxDistance - d);
                float here = Density(from + direction * (d + piece * 0.5f)) * piece;
                if (SmokeRules.Blocks(sum + here))
                {
                    return here > 1e-6f ? d + piece * (SmokeRules.BlockDepth - sum) / here : d;
                }

                sum += here;
            }

            return maxDistance;
        }

        /// <summary>A canister at a point of a room (in the room's frame) starts pouring; the handle is for <see cref="RemoveSource"/>.</summary>
        public int AddSource(Room room, Vector3 local)
        {
            int handle = nextHandle++;
            field.AddSource(handle, RoomMap.ToId(room), local.x, local.z, SmokeRules.SourceRate);
            return handle;
        }

        public void RemoveSource(int handle) => field?.RemoveSource(handle);

        public void MoveSource(int handle, Room room, Vector3 local) => field?.MoveSource(handle, RoomMap.ToId(room), local.x, local.z);

        private void FixedUpdate()
        {
            if (field == null || field.IsIdle)
            {
                return;
            }

            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || !game.IsSimulationRunning)
            {
                return;
            }

            carry += Time.fixedDeltaTime;
            while (carry >= SmokeRules.StepSeconds - 1e-4f)
            {
                carry -= SmokeRules.StepSeconds;
                Advance(game);
            }
        }

        /// <summary>One field step (tests may call it to move time on without the physics loop).</summary>
        public void Advance(GrayboxGame game)
        {
            Feed(game);
            field.Step(SmokeRules.StepSeconds);
            StepCount++;
            smoky.Clear();
            foreach (RoomId id in rooms.Keys)
            {
                if (field.HasSmoke(id))
                {
                    smoky.Add(id);
                }
            }

            view.Step(this);
        }

        /// <summary>Tells the field which edges are open and how wide, from the layout and the doors as they stand now.</summary>
        private void Feed(GrayboxGame game)
        {
            field.ClearOpenings();
            ArrangedLayout layout = map.Layout as ArrangedLayout;
            if (layout == null)
            {
                return;
            }

            bool apart = game.Reconfig != null && game.Reconfig.IsApart;
            foreach (KeyValuePair<RoomId, Room> pair in rooms)
            {
                RoomId id = pair.Key;
                Room room = pair.Value;
                IReadOnlyList<ResolvedEdge> edges = layout.Edges(id);
                for (int l = 0; l < 6; l++)
                {
                    RoomEdge edge = room.Edges[l];
                    ResolvedEdge resolved = edges[l];
                    if (edge == null || resolved.State == EdgeState.Wall || edge.IsExit)
                    {
                        continue;
                    }

                    if (resolved.State == EdgeState.Open)
                    {
                        if (!resolved.HostsDoor || !resolved.Across.HasValue || !rooms.TryGetValue(resolved.Across.Value, out Room across))
                        {
                            continue;
                        }

                        RoomEdge other = across.Edges[resolved.AcrossLocalEdge];
                        if (!Describe(edge, other, map.RoomDoors[id, l], out float width, out float share, out float draft))
                        {
                            continue;
                        }

                        if (apart)
                        {
                            // The rooms are apart: both sides of the doorway look onto the abyss.
                            field.OpenToAbyss(id, l, width, share * draft);
                            field.OpenToAbyss(resolved.Across.Value, resolved.AcrossLocalEdge, width, share * draft);
                        }
                        else
                        {
                            field.Open(id, l, resolved.Across.Value, resolved.AcrossLocalEdge, width, share);
                        }
                    }
                    else if (map.RoomDoors[id, l] != EdgeDoorKind.Exit && Describe(edge, null, map.RoomDoors[id, l], out float w, out float s, out float d))
                    {
                        // A door with no room across opens onto the abyss.
                        field.OpenToAbyss(id, l, w, s * d);
                    }
                }
            }
        }

        /// <summary>
        /// How wide the opening on this edge is, how much of it smoke can use and how strongly the abyss draws through it (a swing door's
        /// draft, as the wind's). False when nothing can pass. <paramref name="across"/> is the other room's edge, whose wall panels must be
        /// open too.
        /// </summary>
        private static bool Describe(RoomEdge edge, RoomEdge across, EdgeDoorKind kind, out float width, out float share, out float draft)
        {
            width = 0f;
            share = 1f;
            draft = 1f;
            Door door = edge.Door;
            float panels = Mathf.Min(PanelsOpen(edge), across != null ? PanelsOpen(across) : 1f);
            float opening = door != null && door.Definition != null ? door.Definition.OpeningWidth : BrokenWallWidth;
            if (door == null || kind == EdgeDoorKind.Hole || door.IsCollapsed)
            {
                width = door == null ? (edge.Panels != null ? edge.Panels.Width : BrokenWallWidth) : opening;
            }
            else
            {
                switch (door.Kind)
                {
                    case DoorKind.StandardSwing:
                        // Each leaf's tip pulls back from the middle of the doorway by half the opening times (1 - cos angle).
                        for (int i = 0; i < door.LeafCount; i++)
                        {
                            width += opening * 0.5f * (1f - Mathf.Cos(Mathf.Abs(door.LeafAngle(i)) * Mathf.Deg2Rad));
                        }

                        width = Mathf.Min(width, opening);
                        draft = AbyssDraftRules.Strength(door.Angle);
                        break;
                    case DoorKind.TurnstileGate:
                        width = opening;
                        share = SmokeRules.GratingShare;
                        break;
                    case DoorKind.RollupGrate:
                        width = opening;
                        float lifted = Mathf.Clamp01(door.GrateLiftProgress);
                        share = lifted + (1f - lifted) * SmokeRules.GratingShare;
                        break;
                    case DoorKind.BulkheadDoor:
                        width = opening * Mathf.Clamp01(door.BulkheadSlideProgress);
                        break;
                }
            }

            width *= panels;
            return width > 1e-3f;
        }

        private static float PanelsOpen(RoomEdge edge) => edge == null || edge.Panels == null ? 1f : edge.Panels.Progress;
    }
}
