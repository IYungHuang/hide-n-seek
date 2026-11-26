using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using HideNSeek.Core;

namespace HideNSeek.Tests
{
    public class StoryCatalogTests
    {
        static StoryProgress Filled()
        {
            return new StoryProgress { Box1Date = "2026.12.31", ClippingTime = "上午 12 時 59 分" };
        }

        [Test]
        public void EveryEntryPointsAtRealDocsAndEveryDocIsInOneEntry()
        {
            Dictionary<string, int> uses = new Dictionary<string, int>();
            foreach (StoryEntry e in StoryCatalog.Entries)
            {
                Assert.That(e.DocIds.Length, Is.InRange(1, 2), e.Id);
                Assert.Contains(e.Group, StoryCatalog.Groups, e.Id);
                foreach (string id in e.DocIds)
                {
                    Assert.IsNotNull(StoryCatalog.Doc(id), id);
                    uses[id] = uses.ContainsKey(id) ? uses[id] + 1 : 1;
                }
            }

            foreach (StoryDoc d in StoryCatalog.Docs)
            {
                Assert.AreEqual(1, uses.ContainsKey(d.Id) ? uses[d.Id] : 0, d.Id);
                Assert.AreEqual(d.Id, StoryCatalog.EntryOfDoc(d.Id).DocIds[System.Array.IndexOf(StoryCatalog.EntryOfDoc(d.Id).DocIds, d.Id)]);
            }
        }

        [Test]
        public void GroupsAreInOrder()
        {
            CollectionAssert.AreEqual(new[] { "第 1 盒", "帶子", "紙袋", "頻道" }, StoryCatalog.Groups);
            string last = null;
            int g = -1;
            foreach (StoryEntry e in StoryCatalog.Entries)
            {
                int now = System.Array.IndexOf(StoryCatalog.Groups, e.Group);
                Assert.GreaterOrEqual(now, g, e.Id);
                g = now;
                last = e.Group;
            }

            Assert.AreEqual("頻道", last);
        }

        [Test]
        public void EveryBodyFitsOnePage()
        {
            StoryProgress p = Filled();
            foreach (StoryEntry e in StoryCatalog.Entries)
            {
                int columns = e.DocIds.Length == 2 ? StoryCatalog.PairColumns : StoryCatalog.PageColumns;
                foreach (string id in e.DocIds)
                {
                    string body = StoryCatalog.Fill(StoryCatalog.Doc(id).Body, p);
                    int lines = StoryText.Layout(body, columns).Count;
                    Assert.LessOrEqual(lines, StoryCatalog.PageLines, id + " is " + lines + " lines at " + columns);
                }
            }
        }

        [Test]
        public void RedactionMarkersAreWellFormed()
        {
            Regex good = new Regex(@"\[\[塗黑:(\d+)\]\]");
            foreach (StoryDoc d in StoryCatalog.Docs)
            {
                Assert.IsFalse(d.Body.Contains("█"), d.Id);
                foreach (Match m in good.Matches(d.Body))
                {
                    int n = int.Parse(m.Groups[1].Value);
                    Assert.That(n, Is.InRange(1, 12), d.Id);
                }

                string rest = good.Replace(d.Body, "");
                Assert.IsFalse(rest.Contains("[["), d.Id);
                Assert.IsFalse(rest.Contains("]]"), d.Id);
            }
        }

        [Test]
        public void TheTwoTokensAreFilled()
        {
            StoryProgress p = Filled();
            string note = StoryCatalog.Fill(StoryCatalog.Doc("fixed1").Body, p);
            StringAssert.StartsWith("2026.12.31\n", note);
            Assert.IsFalse(note.Contains("{"));
            string clip = StoryCatalog.Fill(StoryCatalog.Doc("env1.clipping").Body, p);
            StringAssert.Contains("昨日上午 12 時 59 分記錄", clip);
        }

        [Test]
        public void LayoutWrapsAndKeepsRedactionsWhole()
        {
            // 12 full-width chars = 24 cells, then one more wraps.
            List<List<StorySpan>> lines = StoryText.Layout("一二三四五六七八九十甲乙丙", 24);
            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual("一二三四五六七八九十甲乙", lines[0][0].Text);
            Assert.AreEqual("丙", lines[1][0].Text);

            // A box of 3 (6 cells) that would cross the edge moves down whole.
            lines = StoryText.Layout("一二三四五[[塗黑:3]]尾", 12);
            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual(1, lines[0].Count);
            Assert.AreEqual(3, lines[1][0].RedactWidth);
            Assert.AreEqual("尾", lines[1][1].Text);

            // ASCII is one cell, and hard breaks split lines.
            lines = StoryText.Layout("ab\n\ncd", 10);
            Assert.AreEqual(3, lines.Count);
            Assert.AreEqual(0, lines[1].Count);
            Assert.AreEqual(10, StoryText.Cells("一二三[[塗黑:2]]"));
        }
    }
}
