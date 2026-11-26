using System;
using System.Text.RegularExpressions;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    /// <summary>The story's texts live in Core data, which the Runtime string scan does not read: check them against the font file here.</summary>
    public class StoryGlyphPlayTests
    {
        [Test]
        public void EveryStoryTextUsesOnlyGlyphsTheFontHas()
        {
            string text = Regex.Replace(StoryCatalog.AllText(), @"\[\[塗黑:\d+\]\]", "");
            Assert.AreEqual("", TtfGlyphs.Missing(text));
        }

        [Test]
        public void TheFilledValuesUseOnlyGlyphsTheFontHas()
        {
            string values = StoryRules.FormatDate(new DateTime(2026, 12, 31)) + ReelClock.ClippingTime(0f) + ReelClock.ClippingTime(11 * 3600)
                + ReelClock.ClippingTime(33 * 60f) + ReelClock.ReelTimecode(3, 12.3f);
            Assert.AreEqual("", TtfGlyphs.Missing(values));
        }

        [Test]
        public void EveryDeliveryTitleUsesOnlyGlyphsTheFontHas()
        {
            StoryProgress p = new StoryProgress();
            string all = StoryRules.OnSinglePlayerStart(p, DateTime.Now).Title;
            all += StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f).Title;
            all += StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f).Title;
            all += StoryRules.OnFloorEnded(p, 3, StoryFloorEnd.Cleared, 1f).Title;
            all += StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f).Title;
            all += " · 首頁 [檔案庫] · [A] 檔案庫";
            Assert.AreEqual("", TtfGlyphs.Missing(all));
            Assert.IsTrue(all.Contains("頻道留言"), "the comment's title was part of the run");
        }
    }
}
