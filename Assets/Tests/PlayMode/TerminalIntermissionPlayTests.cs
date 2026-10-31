using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;

namespace HideNSeek.Tests
{
    public class TerminalIntermissionPlayTests
    {
        private static readonly Vector2[] Sizes = { new Vector2(1280f, 720f), new Vector2(1920f, 1080f), new Vector2(1024f, 600f) };

        [Test]
        public void PanesFitAndNeverOverlapAt1280x720And1920x1080()
        {
            foreach (Vector2 size in Sizes)
            {
                Rect screen = new Rect(0f, 0f, size.x, size.y);
                GrayboxHUD.IntermissionRects r = GrayboxHUD.IntermissionLayout(screen);
                Rect[] all = { r.Injury, r.Recovery, r.Belt, r.Debrief, r.Modules, r.Advance };
                for (int i = 0; i < all.Length; i++)
                {
                    Assert.GreaterOrEqual(all[i].x, 0f, i + " in " + size);
                    Assert.GreaterOrEqual(all[i].y, 0f, i + " in " + size);
                    Assert.LessOrEqual(all[i].xMax, screen.xMax, i + " in " + size);
                    Assert.LessOrEqual(all[i].yMax, screen.yMax, i + " in " + size);
                    for (int j = i + 1; j < all.Length; j++)
                    {
                        Assert.IsFalse(all[i].Overlaps(all[j]), "panes " + i + "/" + j + " overlap at " + size);
                    }
                }
                Assert.Less(r.Injury.x, r.Recovery.x);
                Assert.Less(r.Recovery.x, r.Belt.x);
                Assert.AreEqual(r.Injury.y, r.Belt.y, 0.01f);
                Assert.GreaterOrEqual(r.Debrief.y, r.Injury.yMax, "debrief and modules sit below the top row");
                Assert.GreaterOrEqual(r.Modules.y, r.Belt.yMax);
                Assert.GreaterOrEqual(r.Advance.y, r.Modules.yMax);
            }
        }

        [Test]
        public void TwoPlayerStillUsesTheOldLayout()
        {
            Assert.IsTrue(GrayboxHUD.UsesTerminalIntermission(1));
            Assert.IsFalse(GrayboxHUD.UsesTerminalIntermission(2));
        }

        [Test]
        public void FigurePartsStayInsideTheFigure()
        {
            Rect fig = new Rect(10f, 20f, 80f, 150f);
            foreach (BodyPart part in System.Enum.GetValues(typeof(BodyPart)))
            {
                Rect p = GrayboxHUD.FigurePart(part, fig);
                Assert.GreaterOrEqual(p.x, fig.x);
                Assert.LessOrEqual(p.xMax, fig.xMax + 0.01f);
                Assert.LessOrEqual(p.yMax, fig.yMax + 0.01f);
            }
        }

        [Test]
        public void ManyModulesAndInjuriesStayBounded()
        {
            var cards = new System.Collections.Generic.List<CardDefinition>();
            for (int i = 0; i < 12; i++) cards.Add(new CardDefinition("c" + i, "卡" + i, "d", CardEffectKind.QuietDoor));
            string text = GrayboxHUD.RecentModulesText(cards);
            StringAssert.Contains("+6", text);
            Assert.AreEqual(6, text.Split('◆').Length - 1);
            Assert.AreEqual("--", GrayboxHUD.RecentModulesText(new System.Collections.Generic.List<CardDefinition>()));
            Assert.LessOrEqual(InjuryMap.Describe(40).Count, 6);
        }
    }
}
