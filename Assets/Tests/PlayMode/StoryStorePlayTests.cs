using System.IO;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;

namespace HideNSeek.Tests
{
    public class StoryStorePlayTests
    {
        string saved;
        string path;

        [SetUp]
        public void SetUp()
        {
            saved = StoryStore.PathOverride;
            path = Path.Combine(Application.temporaryCachePath, "story-store-test-" + System.Guid.NewGuid().ToString("N") + ".json");
            StoryStore.PathOverride = path;
            StoryStore.ReadOnly = false;
        }

        [TearDown]
        public void TearDown()
        {
            StoryStore.ReadOnly = false;
            foreach (string f in Directory.GetFiles(Application.temporaryCachePath, Path.GetFileName(path) + "*"))
            {
                File.Delete(f);
            }

            StoryStore.PathOverride = saved;
        }

        [Test]
        public void EveryFieldComesBackFromTheFile()
        {
            StoryProgress p = StoryStore.Progress;
            StoryRules.OnSinglePlayerStart(p, new System.DateTime(2026, 11, 26));
            StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f);
            StoryRules.OnFloorEnded(p, 3, StoryFloorEnd.Cleared, 600f);
            StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f);
            StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f);
            p.MarkOpened("box1", "2026-11-26T10:00:00");
            p.MarkOpened("box1", "2026-11-26T10:05:00");
            Assert.IsTrue(StoryStore.Save());

            StoryStore.Reload();
            StoryProgress q = StoryStore.Progress;
            Assert.AreNotSame(p, q);
            CollectionAssert.AreEqual(p.Boxes, q.Boxes);
            CollectionAssert.AreEqual(p.Envelopes, q.Envelopes);
            CollectionAssert.AreEqual(p.Fragments, q.Fragments);
            Assert.AreEqual(2, q.FixedIssued);
            Assert.IsTrue(q.Comment1Issued);
            Assert.AreEqual("2026.11.26", q.Box1Date);
            Assert.AreEqual(p.ClippingTime, q.ClippingTime);
            Assert.AreNotEqual("", q.ClippingTime);
            Assert.AreEqual(1, q.Reads.Count);
            Assert.AreEqual("box1", q.Reads[0].Id);
            Assert.AreEqual(2, q.Reads[0].Count);
            Assert.AreEqual("2026-11-26T10:00:00", q.Reads[0].FirstOpened);
        }

        [Test]
        public void ABadFileIsKeptAndTheGameStartsFresh()
        {
            File.WriteAllText(path, "{ this is not json");
            StoryStore.Reload();
            StoryProgress p = StoryStore.Progress;
            Assert.AreEqual(0, p.Fragments.Count);
            Assert.IsNotNull(p.Reads);
            Assert.IsFalse(File.Exists(path), "the bad file was moved aside");
            string[] kept = Directory.GetFiles(Application.temporaryCachePath, Path.GetFileName(path) + ".bad-*");
            Assert.AreEqual(1, kept.Length);
            Assert.AreEqual("{ this is not json", File.ReadAllText(kept[0]));
        }

        [Test]
        public void SavingWorksWithAndWithoutAnOldFileAndLeavesNoTemporaryFile()
        {
            Assert.IsFalse(File.Exists(path));
            StoryStore.Progress.Boxes.Add("box1");
            Assert.IsTrue(StoryStore.Save());
            Assert.IsTrue(File.Exists(path));
            Assert.IsFalse(File.Exists(path + ".tmp"));

            StoryStore.Progress.Boxes.Add("box2");
            Assert.IsTrue(StoryStore.Save());
            Assert.IsFalse(File.Exists(path + ".tmp"));
            StoryStore.Reload();
            CollectionAssert.AreEqual(new[] { "box1", "box2" }, StoryStore.Progress.Boxes);
        }

        [Test]
        public void ChangingThePathReloads()
        {
            StoryStore.Progress.Boxes.Add("box1");
            StoryStore.Save();
            string other = path + ".other";
            StoryStore.PathOverride = other;
            Assert.AreEqual(0, StoryStore.Progress.Boxes.Count, "another file, another progress");
            StoryStore.PathOverride = path;
            CollectionAssert.AreEqual(new[] { "box1" }, StoryStore.Progress.Boxes);
        }

        [Test]
        public void ReadOnlyWritesNothingAndHandsNothingOver()
        {
            StoryStore.ReadOnly = true;
            Assert.IsFalse(StoryStore.Save());
            StoryBox.OnSinglePlayerStart();
            Assert.AreEqual(0, StoryStore.Progress.Fragments.Count);
            Assert.IsFalse(File.Exists(path));
        }

        [Test]
        public void AnUnwritableFolderOnlyWarns()
        {
            // A file where the folder should be: the save fails, the game goes on.
            string blocker = path + ".blocker";
            File.WriteAllText(blocker, "x");
            StoryStore.PathOverride = Path.Combine(blocker, "story.json");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("story-progress.json"));
            Assert.IsFalse(StoryStore.Save());
            Assert.IsNotNull(StoryStore.Progress);
        }
    }
}
