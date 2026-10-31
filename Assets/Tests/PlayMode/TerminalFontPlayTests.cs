using NUnit.Framework;
using UnityEngine;

namespace HideNSeek.Tests
{
    public class TerminalFontPlayTests
    {
        private const string Latin = "HIDE-N-SEEK REC STANDBY NO SIGNAL FLOOR HP STA BATT LIGHT CH-0123456789:[]<>/·●▲←→↑↓×";
        private const string Han = "血量體力傷勢暫停繼續重新連線離開操作員失聯用時探索房間被抓住評級難度單人雙人協力瀕危終端待機等待";

        [Test]
        public void FontLoads()
        {
            Assert.IsNotNull(TacticalUI.Font, "Resources/Fonts/Cubic11 must load");
        }

        [Test]
        public void TheGlyphScanRejectsMissingGlyphs()
        {
            Assert.AreNotEqual("", TtfGlyphs.Missing("💉⚡📡▮"), "the scan must report glyphs the file lacks");
        }

        [Test]
        public void FontCoversEveryUiGlyph()
        {
            Assert.AreEqual("", TtfGlyphs.Missing(Latin), "latin/symbol glyphs missing");
            Assert.AreEqual("", TtfGlyphs.Missing(Han), "han glyphs missing");
            Assert.AreEqual("", TtfGlyphs.Missing(TacticalUI.FilledCell + TacticalUI.EmptyCell), "bar cells missing");
        }

        [Test]
        public void UnitSizeIsAlwaysAMultipleOfEleven()
        {
            for (int n = 1; n <= 6; n++)
            {
                Assert.AreEqual(0, TacticalUI.UnitSize(n) % 11, "units " + n);
                GUIStyle style = TacticalUI.MakeStyle(n, Color.white);
                Assert.AreEqual(0, style.fontSize % 11, "style units " + n);
            }
        }
    }
}
