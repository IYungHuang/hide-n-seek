using NUnit.Framework;

namespace HideNSeek.Tests
{
    /// <summary>PlayMode tests drive the maze directly, so the start menu and map preview are skipped for the whole run.</summary>
    [SetUpFixture]
    public class PlayModeSetUp
    {
        [OneTimeSetUp]
        public void SkipTheMenu()
        {
            GrayboxBootstrap.SkipMenu = true;
        }

        [OneTimeTearDown]
        public void RestoreTheMenu()
        {
            GrayboxBootstrap.SkipMenu = false;
        }
    }
}
