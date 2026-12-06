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
            StoryProgress p = new StoryProgress
            {
                Box1Date = "2026.12.31",
                ClippingTime = "上午 12 時 59 分",
                Box2Date = "2026.12.31",
                Box2RecentYear = "2025",
                Box2StillSource = "[靜止畫面 · 第 6 卷 · 疊加體迫近]\n畫面失焦。裝甲左側僅辨識末三碼：419\n右側刻有第二組編號（查無司法登錄）",
                Box2StillTime = "2025-03-19 20:59",
                Box3Date = "2026.12.31",
                Box3TapeDate = "2026.12.28",
                Box3PeakTime = "22 時 59 分",
                Box3LatePeakTime = "23 時 04 分",
                Box4Date = "2026.12.31",
                Box4TapeDate = "2027.1.3",
                ClearDate = "2026.12.31",
                Box1AfterDate = "2027.1.5",
                FirstFallSensor = 99,
                TotalFalls = 25,
            };
            for (int i = 0; i < 25; i++)
            {
                p.FallenSensors.Add(17 + i);
            }

            return p;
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
            CollectionAssert.AreEqual(
                new[] { "第 1 盒", "帶子", "紙袋", "頻道", "第 2 盒", "第 3 盒", "第 4 盒", "零碎紀錄" },
                StoryCatalog.Groups);
            string last = null;
            int g = -1;
            foreach (StoryEntry e in StoryCatalog.Entries)
            {
                int now = System.Array.IndexOf(StoryCatalog.Groups, e.Group);
                Assert.GreaterOrEqual(now, g, e.Id);
                g = now;
                last = e.Group;
            }

            Assert.AreEqual("零碎紀錄", last);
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
        public void AllTokensAreFilledWithNoBracesLeft()
        {
            StoryProgress p = Filled();
            string note = StoryCatalog.Fill(StoryCatalog.Doc("fixed1").Body, p);
            StringAssert.StartsWith("2026.12.31\n", note);
            string clip = StoryCatalog.Fill(StoryCatalog.Doc("env1.clipping").Body, p);
            StringAssert.Contains("昨日上午 12 時 59 分記錄", clip);

            foreach (StoryDoc d in StoryCatalog.Docs)
            {
                string filled = StoryCatalog.Fill(d.Body, p);
                Assert.IsFalse(filled.Contains("{"), d.Id + " still contains '{'");
                Assert.IsFalse(filled.Contains("}"), d.Id + " still contains '}'");
            }
        }

        [Test]
        public void PoolItemsReferenceValidDocsAndDuplicates()
        {
            Assert.Greater(StoryCatalog.Pool.Count, 0);
            HashSet<string> ids = new HashSet<string>();
            foreach (StoryPoolItem item in StoryCatalog.Pool)
            {
                Assert.IsTrue(ids.Add(item.DocId), "duplicate pool id " + item.DocId);
                Assert.IsNotNull(StoryCatalog.Doc(item.DocId), item.DocId);
                Assert.IsNotNull(StoryCatalog.EntryOfDoc(item.DocId), item.DocId);
                Assert.That(item.MinDepth, Is.InRange(1, 4), item.DocId);
                if (!string.IsNullOrEmpty(item.DuplicateDocId))
                {
                    Assert.IsNotNull(StoryCatalog.Doc(item.DuplicateDocId), item.DuplicateDocId);
                    Assert.IsNotNull(StoryCatalog.EntryOfDoc(item.DuplicateDocId), item.DuplicateDocId);
                }
            }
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
