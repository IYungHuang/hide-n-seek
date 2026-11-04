using System;
using System.Globalization;

namespace HideNSeek.Core
{
    /// <summary>Who and when a floor row belongs to. The timestamp is passed in so Core stays clock-free.</summary>
    public struct FloorMetricsContext
    {
        public string Timestamp;
        public ulong RunSeed;
        public int Floor;
        public string Difficulty;
        public int Players;
    }

    /// <summary>Formats one played floor as a playtest CSV row (invariant culture, no quoting needed).</summary>
    public static class FloorMetricsCsv
    {
        public const string Header =
            "timestamp,run_seed,floor,difficulty,players,outcome,seconds,rooms_entered,items_collected,items_used,chases,spike_hits,grazes,grabs,knockdowns,escapes,item_escapes,flings,shoves,score,grabs_heavy,grabs_standard,grabs_light,escapes_heavy,escapes_standard,escapes_light,observed_seconds,falls";

        public static string Row(FloorStats stats, FloorMetricsContext context)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            string[] cells =
            {
                context.Timestamp ?? string.Empty,
                context.RunSeed.ToString(c),
                context.Floor.ToString(c),
                context.Difficulty ?? string.Empty,
                context.Players.ToString(c),
                stats.Outcome.ToString().ToLowerInvariant(),
                stats.Seconds.ToString("0.0", c),
                stats.RoomsEntered.ToString(c),
                stats.ItemsCollected.ToString(c),
                stats.ItemsUsed.ToString(c),
                stats.Chases.ToString(c),
                stats.SpikeHits.ToString(c),
                stats.Grazes.ToString(c),
                stats.Grabs.ToString(c),
                stats.Knockdowns.ToString(c),
                stats.Escapes.ToString(c),
                stats.ItemEscapes.ToString(c),
                stats.Flings.ToString(c),
                stats.Shoves.ToString(c),
                ((int)Math.Round(Debrief.Score(stats, null))).ToString(c),
                stats.GrabsBy(GrabStyle.Pin).ToString(c),
                stats.GrabsBy(GrabStyle.Mixed).ToString(c),
                stats.GrabsBy(GrabStyle.Drag).ToString(c),
                stats.EscapesBy(GrabStyle.Pin).ToString(c),
                stats.EscapesBy(GrabStyle.Mixed).ToString(c),
                stats.EscapesBy(GrabStyle.Drag).ToString(c),
                stats.ObservedSeconds.ToString("0.0", c),
                stats.Falls.ToString(c),
            };
            return string.Join(",", cells);
        }
    }
}
