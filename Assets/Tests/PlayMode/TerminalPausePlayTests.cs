using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class TerminalPausePlayTests
    {
        [Test]
        public void PauseScreenOffersTheFiveEntriesAndNoGameFrame()
        {
            foreach (string need in new[] { "繼續", "減少畫面晃動", "螢幕特效", "重來本層", "離開" })
            {
                CollectionAssert.Contains(GrayboxHUD.PauseLabels, need);
            }
            Assert.AreEqual("", TtfGlyphs.Missing(string.Join("", GrayboxHUD.PauseLabels)));
        }
    }
}
