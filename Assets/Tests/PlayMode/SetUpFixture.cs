using NUnit.Framework;

namespace HideNSeek.Tests
{
    /// <summary>
    /// PlayMode tests drive the maze directly, so the start menu and map preview are skipped for the whole run. Rooms
    /// are built empty; a test that wants props turns them on or spawns its own.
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
        }

        [OneTimeTearDown]
        public void RestoreTheMenu()
        {
            GrayboxBootstrap.SkipMenu = false;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.ArchetypesEnabled = true;
        }
    }
}
