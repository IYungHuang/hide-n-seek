using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// Eight recognizable facility room archetypes (Plan D, expanded 2026-12-14) bundling Plan A, B, and C.
    /// </summary>
    public enum RoomArchetypeId
    {
        Utility = 0,            // D-0 (A-xx)
        DrillingTunnel = 1,     // D-1 (D-xx)
        CagedInspection = 2,    // D-2 (C-xx)
        Observatory = 3,        // D-3 (S-xx)
        FloodedPump = 4,        // D-4 (P-xx)
        BlackoutSubstation = 5, // D-5 (E-xx)
        SubterraneanChapel = 6, // D-6 (R-xx)
        QuarantineWard = 7,     // D-7 (W-xx)
        VentilationAtrium = 8,  // D-8 (V-xx) 3-hex 12.5m triangular ventilation shaft atrium
        SubterraneanLavatory = 9 // D-9 (L-xx) 2-hex 3.25m low-ceiling restrooms & showers
    }

    public sealed class RoomArchetypeSpec
    {
        public RoomArchetypeId Id { get; }
        public string StencilPrefix { get; }
        public IReadOnlyList<RoomStructurePreset> Structures { get; }
        public IReadOnlyList<RoomSurfacePreset> Surfaces { get; }
        public bool HasSeismograph { get; }

        public RoomArchetypeSpec(
            RoomArchetypeId id,
            string stencilPrefix,
            IReadOnlyList<RoomStructurePreset> structures,
            IReadOnlyList<RoomSurfacePreset> surfaces,
            bool hasSeismograph = false)
        {
            Id = id;
            StencilPrefix = stencilPrefix;
            Structures = structures ?? Array.Empty<RoomStructurePreset>();
            Surfaces = surfaces ?? Array.Empty<RoomSurfacePreset>();
            HasSeismograph = hasSeismograph;
        }
    }

    public static class RoomArchetypeCatalog
    {
        public static readonly RoomArchetypeSpec Utility = new RoomArchetypeSpec(
            RoomArchetypeId.Utility,
            "A",
            new[] { RoomStructurePreset.Empty },
            Array.Empty<RoomSurfacePreset>());

        public static readonly RoomArchetypeSpec DrillingTunnel = new RoomArchetypeSpec(
            RoomArchetypeId.DrillingTunnel,
            "D",
            new[] { RoomStructurePreset.CentralTwinPillars, RoomStructurePreset.CentralTallPartition },
            new[] { RoomSurfacePreset.GravelStrip });

        public static readonly RoomArchetypeSpec CagedInspection = new RoomArchetypeSpec(
            RoomArchetypeId.CagedInspection,
            "C",
            new[]
            {
                RoomStructurePreset.OffsetInspectionPlatform,
                RoomStructurePreset.HalfShutterPartition,
                RoomStructurePreset.DiagonalWireMeshAndCover,
                RoomStructurePreset.PillarAndWireMesh
            },
            Array.Empty<RoomSurfacePreset>());

        public static readonly RoomArchetypeSpec Observatory = new RoomArchetypeSpec(
            RoomArchetypeId.Observatory,
            "S",
            new[] { RoomStructurePreset.ServiceWindowPartition, RoomStructurePreset.CentralTallPartition },
            new[] { RoomSurfacePreset.MetalGratingWalkway },
            hasSeismograph: true);

        public static readonly RoomArchetypeSpec FloodedPump = new RoomArchetypeSpec(
            RoomArchetypeId.FloodedPump,
            "P",
            new[] { RoomStructurePreset.PillarAndWireMesh, RoomStructurePreset.CentralTwinPillars },
            new[] { RoomSurfacePreset.WaterLeakPatch });

        public static readonly RoomArchetypeSpec BlackoutSubstation = new RoomArchetypeSpec(
            RoomArchetypeId.BlackoutSubstation,
            "E",
            new[] { RoomStructurePreset.DiagonalWireMeshAndCover, RoomStructurePreset.CentralTallPartition },
            new[] { RoomSurfacePreset.OilSlickCorridor, RoomSurfacePreset.MetalGratingWalkway });

        public static readonly RoomArchetypeSpec SubterraneanChapel = new RoomArchetypeSpec(
            RoomArchetypeId.SubterraneanChapel,
            "R",
            new[] { RoomStructurePreset.Empty },
            Array.Empty<RoomSurfacePreset>());

        public static readonly RoomArchetypeSpec QuarantineWard = new RoomArchetypeSpec(
            RoomArchetypeId.QuarantineWard,
            "W",
            new[] { RoomStructurePreset.Empty },
            new[] { RoomSurfacePreset.GravelStrip });

        public static readonly RoomArchetypeSpec VentilationAtrium = new RoomArchetypeSpec(
            RoomArchetypeId.VentilationAtrium,
            "V",
            new[] { RoomStructurePreset.Empty },
            Array.Empty<RoomSurfacePreset>());

        public static readonly RoomArchetypeSpec SubterraneanLavatory = new RoomArchetypeSpec(
            RoomArchetypeId.SubterraneanLavatory,
            "L",
            new[] { RoomStructurePreset.Empty },
            new[] { RoomSurfacePreset.WaterLeakPatch });

        public static readonly IReadOnlyList<RoomArchetypeSpec> All = new[]
        {
            Utility,
            DrillingTunnel,
            CagedInspection,
            Observatory,
            FloodedPump,
            BlackoutSubstation,
            SubterraneanChapel,
            QuarantineWard
        };

        public static RoomArchetypeSpec For(RoomArchetypeId id)
        {
            switch (id)
            {
                case RoomArchetypeId.DrillingTunnel:
                    return DrillingTunnel;
                case RoomArchetypeId.CagedInspection:
                    return CagedInspection;
                case RoomArchetypeId.Observatory:
                    return Observatory;
                case RoomArchetypeId.FloodedPump:
                    return FloodedPump;
                case RoomArchetypeId.BlackoutSubstation:
                    return BlackoutSubstation;
                case RoomArchetypeId.SubterraneanChapel:
                    return SubterraneanChapel;
                case RoomArchetypeId.QuarantineWard:
                    return QuarantineWard;
                case RoomArchetypeId.VentilationAtrium:
                    return VentilationAtrium;
                case RoomArchetypeId.SubterraneanLavatory:
                    return SubterraneanLavatory;
                default:
                    return Utility;
            }
        }

        public static RoomLightMode LightModeFor(RoomArchetypeId id, int floorNumber)
        {
            switch (id)
            {
                case RoomArchetypeId.DrillingTunnel:
                    return floorNumber >= 3 ? RoomLightMode.Flicker : RoomLightMode.Normal;
                case RoomArchetypeId.FloodedPump:
                    return floorNumber >= 4 ? RoomLightMode.SteamHaze : RoomLightMode.Normal;
                case RoomArchetypeId.BlackoutSubstation:
                    return RoomLightMode.Blackout;
                case RoomArchetypeId.QuarantineWard:
                    return floorNumber >= 2 ? RoomLightMode.Flicker : RoomLightMode.Normal;
                default:
                    return RoomLightMode.Normal;
            }
        }
    }

    /// <summary>
    /// 1-12+ floor archetype weight curve (Plan D §3.1).
    /// </summary>
    public static class FloorArchetypeCurve
    {
        public static readonly RoomArchetypeId[] SpecialArchetypes =
        {
            RoomArchetypeId.DrillingTunnel,
            RoomArchetypeId.CagedInspection,
            RoomArchetypeId.Observatory,
            RoomArchetypeId.FloodedPump,
            RoomArchetypeId.BlackoutSubstation,
            RoomArchetypeId.SubterraneanChapel,
            RoomArchetypeId.QuarantineWard
        };

        public static float Weight(int floorNumber, RoomArchetypeId id)
        {
            if (floorNumber <= 1)
            {
                switch (id)
                {
                    case RoomArchetypeId.Utility: return 28f;
                    case RoomArchetypeId.DrillingTunnel: return 15f;
                    case RoomArchetypeId.CagedInspection: return 15f;
                    case RoomArchetypeId.Observatory: return 12f;
                    case RoomArchetypeId.SubterraneanChapel: return 15f;
                    case RoomArchetypeId.QuarantineWard: return 15f;
                    default: return 0f;
                }
            }

            if (floorNumber == 2)
            {
                switch (id)
                {
                    case RoomArchetypeId.Utility: return 24f;
                    case RoomArchetypeId.DrillingTunnel: return 15f;
                    case RoomArchetypeId.CagedInspection: return 15f;
                    case RoomArchetypeId.Observatory: return 10f;
                    case RoomArchetypeId.FloodedPump: return 12f;
                    case RoomArchetypeId.SubterraneanChapel: return 12f;
                    case RoomArchetypeId.QuarantineWard: return 12f;
                    default: return 0f;
                }
            }

            if (floorNumber <= 5)
            {
                switch (id)
                {
                    case RoomArchetypeId.Utility: return 20f;
                    case RoomArchetypeId.DrillingTunnel: return 14f;
                    case RoomArchetypeId.CagedInspection: return 14f;
                    case RoomArchetypeId.Observatory: return 10f;
                    case RoomArchetypeId.FloodedPump: return 12f;
                    case RoomArchetypeId.BlackoutSubstation: return 10f;
                    case RoomArchetypeId.SubterraneanChapel: return 10f;
                    case RoomArchetypeId.QuarantineWard: return 10f;
                    default: return 0f;
                }
            }

            if (floorNumber <= 9)
            {
                switch (id)
                {
                    case RoomArchetypeId.Utility: return 16f;
                    case RoomArchetypeId.DrillingTunnel: return 14f;
                    case RoomArchetypeId.CagedInspection: return 14f;
                    case RoomArchetypeId.Observatory: return 10f;
                    case RoomArchetypeId.FloodedPump: return 13f;
                    case RoomArchetypeId.BlackoutSubstation: return 13f;
                    case RoomArchetypeId.SubterraneanChapel: return 10f;
                    case RoomArchetypeId.QuarantineWard: return 10f;
                    default: return 0f;
                }
            }

            switch (id)
            {
                case RoomArchetypeId.Utility: return 12f;
                case RoomArchetypeId.DrillingTunnel: return 14f;
                case RoomArchetypeId.CagedInspection: return 14f;
                case RoomArchetypeId.Observatory: return 9f;
                case RoomArchetypeId.FloodedPump: return 15f;
                case RoomArchetypeId.BlackoutSubstation: return 15f;
                case RoomArchetypeId.SubterraneanChapel: return 11f;
                case RoomArchetypeId.QuarantineWard: return 10f;
                default: return 0f;
            }
        }
    }

    public readonly struct RoomArchetypeAssignment
    {
        public readonly RoomId Room;
        public readonly RoomArchetypeId Archetype;
        public readonly RoomStructurePreset StructurePreset;
        public readonly RoomSurfacePreset SurfacePreset;
        public readonly RoomLightMode LightMode;
        public readonly string StencilCode;
        public readonly int LayoutRotationStep;
        public readonly bool HasSeismograph;
        public readonly ulong FlickerSeed;

        public RoomArchetypeAssignment(
            RoomId room,
            RoomArchetypeId archetype,
            RoomStructurePreset structurePreset,
            RoomSurfacePreset surfacePreset,
            RoomLightMode lightMode,
            string stencilCode,
            int layoutRotationStep,
            bool hasSeismograph,
            ulong flickerSeed)
        {
            Room = room;
            Archetype = archetype;
            StructurePreset = structurePreset;
            SurfacePreset = surfacePreset;
            LightMode = lightMode;
            StencilCode = stencilCode;
            LayoutRotationStep = ((layoutRotationStep % 6) + 6) % 6;
            HasSeismograph = hasSeismograph;
            FlickerSeed = flickerSeed;
        }
    }

    public static class FloorArchetypePlanner
    {
        public static Dictionary<RoomId, RoomArchetypeAssignment> Plan(
            IMapLayout layout,
            int floorNumber,
            RoomId startRoom,
            RoomId exitRoom,
            IRandom rng,
            IReadOnlyCollection<RoomId> oniStarts = null)
        {
            return Plan(
                layout,
                floorNumber,
                startRoom,
                exitRoom,
                rng,
                oniStarts,
                FloorDescentProfile.ForFloor(floorNumber));
        }

        public static Dictionary<RoomId, RoomArchetypeAssignment> Plan(
            IMapLayout layout,
            int floorNumber,
            RoomId startRoom,
            RoomId exitRoom,
            IRandom rng,
            IReadOnlyCollection<RoomId> oniStarts,
            FloorDescentProfile descentProfile)
        {
            var result = new Dictionary<RoomId, RoomArchetypeAssignment>();
            if (layout == null || rng == null)
            {
                return result;
            }

            var ordered = new List<RoomId>(layout.Rooms);
            ordered.Sort((a, b) =>
            {
                int qCmp = a.Q.CompareTo(b.Q);
                return qCmp != 0 ? qCmp : a.R.CompareTo(b.R);
            });

            var reserved = new HashSet<RoomId> { startRoom, exitRoom };
            if (oniStarts != null)
            {
                foreach (RoomId r in oniStarts)
                {
                    reserved.Add(r);
                }
            }

            var chosen = new Dictionary<RoomId, RoomArchetypeId>(ordered.Count);
            var eligible = new List<RoomId>(ordered.Count);
            for (int i = 0; i < ordered.Count; i++)
            {
                RoomId r = ordered[i];
                if (reserved.Contains(r))
                {
                    chosen[r] = RoomArchetypeId.Utility;
                }
                else
                {
                    eligible.Add(r);
                }
            }

            // Guarantee all special archetypes appear at least once from floor 3 onward (when enough rooms exist).
            if (floorNumber >= 3 && eligible.Count >= FloorArchetypeCurve.SpecialArchetypes.Length)
            {
                var pool = new List<RoomId>(eligible);
                for (int s = 0; s < FloorArchetypeCurve.SpecialArchetypes.Length; s++)
                {
                    int idx = rng.NextInt(pool.Count);
                    RoomId pick = pool[idx];
                    pool.RemoveAt(idx);
                    chosen[pick] = FloorArchetypeCurve.SpecialArchetypes[s];
                }
            }
            else if (eligible.Count > 0)
            {
                // SubterraneanChapel is the constant architectural anchor on every floor (F1-F12).
                int idx = rng.NextInt(eligible.Count);
                chosen[eligible[idx]] = RoomArchetypeId.SubterraneanChapel;
            }

            // Assign remaining eligible rooms using floor curve, descent tier weights, anti-clustering, and light-contrast weights.
            for (int i = 0; i < eligible.Count; i++)
            {
                RoomId r = eligible[i];
                if (chosen.ContainsKey(r))
                {
                    continue;
                }

                chosen[r] = PickWeightedArchetype(layout, r, floorNumber, descentProfile, chosen, rng);
            }

            var prefixCounts = new Dictionary<RoomArchetypeId, int>();
            for (int i = 0; i < ordered.Count; i++)
            {
                RoomId r = ordered[i];
                RoomArchetypeId arch = chosen[r];
                RoomArchetypeSpec spec = RoomArchetypeCatalog.For(arch);

                prefixCounts.TryGetValue(arch, out int count);
                count++;
                prefixCounts[arch] = count;
                string stencil = $"{spec.StencilPrefix}-{count:D2}";

                RoomStructurePreset structure = spec.Structures.Count > 0
                    ? spec.Structures[rng.NextInt(spec.Structures.Count)]
                    : RoomStructurePreset.Empty;
                RoomSurfacePreset surface = spec.Surfaces.Count > 0
                    ? spec.Surfaces[rng.NextInt(spec.Surfaces.Count)]
                    : null;
                RoomLightMode lightMode = RoomArchetypeCatalog.LightModeFor(arch, floorNumber);
                int rotStep = rng.NextInt(6);
                ulong seed = (ulong)(r.Q * 73856093 ^ r.R * 19349663) + (ulong)(i + 1) * 1009UL;

                result[r] = new RoomArchetypeAssignment(
                    r, arch, structure, surface, lightMode, stencil, rotStep, spec.HasSeismograph, seed);
            }

            return result;
        }

        private static RoomArchetypeId PickWeightedArchetype(
            IMapLayout layout,
            RoomId room,
            int floorNumber,
            FloorDescentProfile descentProfile,
            Dictionary<RoomId, RoomArchetypeId> chosen,
            IRandom rng)
        {
            IReadOnlyList<RoomId> neighbors = layout.Neighbors(room);
            var weights = new float[RoomArchetypeCatalog.All.Count];
            float total = 0f;

            for (int i = 0; i < RoomArchetypeCatalog.All.Count; i++)
            {
                RoomArchetypeId arch = RoomArchetypeCatalog.All[i].Id;
                float w = FloorArchetypeCurve.Weight(floorNumber, arch);
                if (w <= 0f)
                {
                    continue;
                }

                w *= descentProfile.ArchetypeWeight(arch);
                if (w <= 0f)
                {
                    continue;
                }

                bool neighborHasSameHighPressure = false;
                bool neighborIsBright = false;
                for (int n = 0; n < neighbors.Count; n++)
                {
                    if (!chosen.TryGetValue(neighbors[n], out RoomArchetypeId nArch))
                    {
                        continue;
                    }

                    if ((arch == RoomArchetypeId.BlackoutSubstation || arch == RoomArchetypeId.FloodedPump) && nArch == arch)
                    {
                        neighborHasSameHighPressure = true;
                    }

                    if (nArch == RoomArchetypeId.Utility || nArch == RoomArchetypeId.CagedInspection || nArch == RoomArchetypeId.Observatory)
                    {
                        neighborIsBright = true;
                    }
                }

                if (neighborHasSameHighPressure)
                {
                    w *= 0.25f;
                }
                if (arch == RoomArchetypeId.BlackoutSubstation && neighborIsBright)
                {
                    w *= 1.5f;
                }

                weights[i] = w;
                total += w;
            }

            if (total <= 0f)
            {
                return RoomArchetypeId.Utility;
            }

            float roll = rng.NextFloat() * total;
            float acc = 0f;
            for (int i = 0; i < weights.Length; i++)
            {
                acc += weights[i];
                if (roll <= acc)
                {
                    return RoomArchetypeCatalog.All[i].Id;
                }
            }

            return RoomArchetypeId.Utility;
        }
    }
}
