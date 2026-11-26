using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;

namespace HideNSeek.Tests
{
    /// <summary>Pure layout checks for the story's screens: the home page with five rows, the intermission's notice, the archive.</summary>
    public class StoryLayoutPlayTests
    {
        static readonly Vector2[] Sizes = { new Vector2(1280, 720), new Vector2(1920, 1080), new Vector2(1024, 600) };

        static bool Inside(Rect outer, Rect inner) =>
            inner.x >= outer.x - 0.01f && inner.y >= outer.y - 0.01f && inner.xMax <= outer.xMax + 0.01f && inner.yMax <= outer.yMax + 0.01f;

        [Test]
        public void TheHomePageFitsFiveRowsAndThreeTips()
        {
            foreach (Vector2 size in Sizes)
            {
                Rect screen = new Rect(0f, 0f, size.x, size.y);
                MatchController.MenuRects r = MatchController.MenuLayout(screen, 5, 3);
                Rect chrome = new Rect(14f, 14f, size.x - 28f, size.y - 28f);
                string at = size.x + "x" + size.y;
                Assert.IsTrue(Inside(chrome, r.Plate), "plate " + at);
                Assert.IsTrue(Inside(r.Plate, r.Title), "title " + at);
                Assert.IsTrue(Inside(r.Plate, r.Sub), "sub " + at);
                Assert.IsFalse(r.Title.Overlaps(r.Sub), "title/sub " + at);
                Assert.AreEqual(5, r.Rows.Length);
                Assert.AreEqual(3, r.Tips.Length);
                Rect before = r.Sub;
                for (int i = 0; i < r.Rows.Length; i++)
                {
                    Assert.IsTrue(Inside(r.Plate, r.Rows[i]), "row " + i + " " + at);
                    Assert.IsFalse(r.Rows[i].Overlaps(before), "row " + i + " overlaps what is above " + at);
                    before = r.Rows[i];
                }

                for (int i = 0; i < r.Tips.Length; i++)
                {
                    Assert.IsTrue(Inside(r.Plate, r.Tips[i]), "tip " + i + " " + at);
                    Assert.IsFalse(r.Tips[i].Overlaps(before), "tip " + i + " overlaps what is above " + at);
                    before = r.Tips[i];
                }
            }
        }

        [Test]
        public void TheIntermissionNoticeSitsUnderTheSubLineAndClearOfEveryPane()
        {
            foreach (Vector2 size in Sizes)
            {
                Rect screen = new Rect(0f, 0f, size.x, size.y);
                Rect flash = GrayboxHUD.IntermissionFlashRect(screen);
                Rect sub = GrayboxHUD.IntermissionSubRect(screen);
                GrayboxHUD.IntermissionRects r = GrayboxHUD.IntermissionLayout(screen);
                string at = size.x + "x" + size.y;
                Assert.IsFalse(flash.Overlaps(sub), "sub " + at);
                Assert.GreaterOrEqual(flash.y, sub.yMax - 0.01f, "under the sub line " + at);
                foreach (Rect pane in new[] { r.Injury, r.Recovery, r.Belt, r.Debrief, r.Modules, r.Advance })
                {
                    Assert.IsFalse(flash.Overlaps(pane), "pane " + at);
                }

                Assert.LessOrEqual(flash.yMax, r.Injury.y + 0.01f, "above the panes " + at);
            }
        }

        [Test]
        public void TheArchiveFitsAPageAndTwoHalves()
        {
            foreach (Vector2 size in Sizes)
            {
                Rect screen = new Rect(0f, 0f, size.x, size.y);
                ArchiveRects r = StoryArchive.Layout(screen);
                int s = TacticalUI.ScaleFor(size.y);
                string at = size.x + "x" + size.y;
                Assert.IsTrue(Inside(screen, r.Header) && Inside(screen, r.List) && Inside(screen, r.Body), at);
                Assert.IsFalse(r.List.Overlaps(r.Body), "list/body " + at);
                Assert.IsFalse(r.Header.Overlaps(r.List) || r.Header.Overlaps(r.Body), "header " + at);
                Assert.IsTrue(Inside(r.Body, r.BodyLeft) && Inside(r.Body, r.BodyRight), "halves " + at);
                Assert.IsFalse(r.BodyLeft.Overlaps(r.BodyRight), "halves " + at);
                float cell = TacticalUI.UnitSize(r.Units) * s * 0.5f;
                float line = (TacticalUI.UnitSize(r.Units) + 4f) * s;
                Assert.GreaterOrEqual(r.Body.width, StoryCatalog.PageColumns * cell, "page columns " + at);
                Assert.GreaterOrEqual(r.Body.height, StoryCatalog.PageLines * line, "page lines " + at);
                Assert.GreaterOrEqual(r.BodyLeft.width, StoryCatalog.PairColumns * cell, "pair columns " + at);
                Assert.That(r.Units, Is.InRange(1, 2));
            }
        }
    }
}
