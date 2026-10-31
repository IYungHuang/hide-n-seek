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
            GrayboxBootstrap.ArchetypesEnabled = false;
            PlayerCameraBob.Enabled = false;
            CrtScreen.Enabled = false;
            // Per process: two checkouts of the project testing at once share the temporary cache folder.
            FloorMetricsLog.PathOverride = System.IO.Path.Combine(UnityEngine.Application.temporaryCachePath,
                $"test-playtest-metrics-{System.Diagnostics.Process.GetCurrentProcess().Id}.csv");
        }

        [OneTimeTearDown]
        public void RestoreTheMenu()
        {
            GrayboxBootstrap.SkipMenu = false;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.ArchetypesEnabled = true;
            PlayerCameraBob.Enabled = true;
            CrtScreen.Enabled = true;
            FloorMetricsLog.PathOverride = null;
        }
    }
}
