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
            DateTime day = new DateTime(2026, 12, 31);
            string values = StoryRules.FormatDate(day)
                + ReelClock.ClippingTime(0f) + ReelClock.ClippingTime(11 * 3600) + ReelClock.ClippingTime(33 * 60f)
                + ReelClock.FormalTime(9, 120f) + ReelClock.ModernTime(6, 180f);
            for (int f = 1; f <= 12; f++)
            {
                values += ReelClock.ReelTimecode(f, 12.3f) + ReelClock.InnerReelDate(f, day) + ReelClock.OuterDubDate(f, day);
            }

            StoryProgress pFall = new StoryProgress { TotalFalls = 12 };
            for (int i = 0; i < 12; i++) pFall.FallenSensors.Add(17 + i);
            values += StoryCatalog.FormatFallenSensors(pFall);

            StoryProgress pStd = new StoryProgress();
            StoryRules.OnSinglePlayerStart(pStd, day);
            StoryRules.OnFloorEntered(pStd, 4, day);
            StoryRules.OnFloorEnded(pStd, 6, StoryFloorEnd.Cleared, new StoryFloorContext { ClearSeconds = 60f, Today = day, EncounteredStandardOni = true });
            values += pStd.Box2StillSource + pStd.Box2StillTime;

            StoryProgress pAlt = new StoryProgress();
            StoryRules.OnSinglePlayerStart(pAlt, day);
            StoryRules.OnFloorEntered(pAlt, 4, day);
            StoryRules.OnFloorEnded(pAlt, 6, StoryFloorEnd.Cleared, new StoryFloorContext { ClearSeconds = 60f, Today = day, EncounteredStandardOni = false });
            values += pAlt.Box2StillSource + pAlt.Box2StillTime;

            Assert.AreEqual("", TtfGlyphs.Missing(values));
        }

        [Test]
        public void EveryDeliveryTitleUsesOnlyGlyphsTheFontHas()
        {
            DateTime day = DateTime.Now;
            StoryProgress p = new StoryProgress();
            string all = StoryRules.OnSinglePlayerStart(p, day).Title;
            all += StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f).Title;
            all += StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f).Title;
            all += StoryRules.OnFloorEnded(p, 3, StoryFloorEnd.Cleared, 1f).Title;
            all += StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f).Title;
            all += StoryRules.OnFloorEntered(p, 4, day).Title;
            all += StoryRules.OnFloorEnded(p, 6, StoryFloorEnd.Cleared, 1f).Title;
            all += StoryRules.OnFloorEntered(p, 7, day).Title;
            all += StoryRules.OnFloorEnded(p, 9, StoryFloorEnd.Cleared, 1f).Title;
            all += StoryRules.OnFloorEntered(p, 10, day).Title;
            all += StoryRules.OnFloorEnded(p, 12, StoryFloorEnd.Cleared, 1f).Title;
            all += StoryRules.OnSinglePlayerStart(p, day).Title;
            all += StoryRules.OnPlayerFell(p, 3).Title;
            all += StoryRules.OnPlayerFell(p, 4).Title;
            all += StoryRules.OnPlayerFell(p, 7).Title;
            all += StoryRules.OnFloorEnded(p, 7, StoryFloorEnd.Died, new StoryFloorContext { WasDragged = true, Today = day }).Title;
            all += StoryRules.OnFloorEnded(p, 7, StoryFloorEnd.Cleared, new StoryFloorContext { WallBreached = true, Today = day }).Title;
            all += " · 首頁 [檔案庫] · [A] 檔案庫";
            Assert.AreEqual("", TtfGlyphs.Missing(all));
            Assert.IsTrue(all.Contains("頻道留言"), "the comment's title was part of the run");
        }
    }
}
