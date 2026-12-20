using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    /// <summary>
    /// PlayMode tests drive the maze directly, so the start menu and map preview are skipped for the whole run. Rooms
    /// are built empty; a test that wants props turns them on or spawns its own. The head bob is off so camera checks are exact.
    /// </summary>
    [SetUpFixture]
    public class PlayModeSetUp
    {
        [OneTimeSetUp]
        public void SkipTheMenu()
        {
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.InteriorStructuresEnabled = false;
            GrayboxBootstrap.FloorSurfacesEnabled = false;
            GrayboxBootstrap.LightingZonesEnabled = false;
            GrayboxBootstrap.RoomArchetypesEnabled = false;
            GrayboxBootstrap.VentsAndLaddersEnabled = false;
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.AiCompanionEnabled = false;
            PlayerCameraBob.Enabled = false;
            CrtScreen.Enabled = false;
            // The runs play the game's real sounds: silent, so a long run does not fill the room with them.
            UnityEngine.AudioListener.volume = 0f;
            // HIDENSEEK_SEED (optional): build every maze from this seed, to reproduce a failure from the run seed in its log.
            string seed = System.Environment.GetEnvironmentVariable("HIDENSEEK_SEED");
            GrayboxBootstrap.SeedOverride = string.IsNullOrEmpty(seed) ? (ulong?)null : ulong.Parse(seed);
            // Per process: two checkouts of the project testing at once share the temporary cache folder.
            FloorMetricsLog.PathOverride = System.IO.Path.Combine(UnityEngine.Application.temporaryCachePath,
                $"test-playtest-metrics-{System.Diagnostics.Process.GetCurrentProcess().Id}.csv");
            // The story's progress file: never the real save (a test that starts one player hands the box over).
            StoryStore.PathOverride = System.IO.Path.Combine(UnityEngine.Application.temporaryCachePath,
                $"test-story-progress-{System.Diagnostics.Process.GetCurrentProcess().Id}.json");
        }

        [OneTimeTearDown]
        public void RestoreTheMenu()
        {
            GrayboxBootstrap.SkipMenu = false;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.InteriorStructuresEnabled = true;
            GrayboxBootstrap.FloorSurfacesEnabled = true;
            GrayboxBootstrap.LightingZonesEnabled = true;
            GrayboxBootstrap.RoomArchetypesEnabled = true;
            GrayboxBootstrap.VentsAndLaddersEnabled = true;
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.AiCompanionEnabled = true;
            PlayerCameraBob.Enabled = true;
            CrtScreen.Enabled = true;
            UnityEngine.AudioListener.volume = 1f;
            FloorMetricsLog.PathOverride = null;
            StoryStore.PathOverride = null;
            GrayboxBootstrap.SeedOverride = null;
        }
    }
}
