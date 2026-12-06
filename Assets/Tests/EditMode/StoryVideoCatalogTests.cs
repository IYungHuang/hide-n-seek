using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class StoryVideoCatalogTests
    {
        [Test]
        public void OpeningAndEntryMappingsMatchApprovedVideos()
        {
            Assert.AreEqual("v00_opening.mp4", StoryVideoCatalog.OpeningVideoFile);
            Assert.AreEqual("v00_opening.mp4", StoryVideoCatalog.VideoFileForEntry("fixed1"));
            Assert.AreEqual("f01_observatory_1965.mp4", StoryVideoCatalog.VideoFileForEntry("fixed2"));
            Assert.AreEqual("f01_observatory_1965.mp4", StoryVideoCatalog.VideoFileForEntry("env2.seismo"));
            Assert.AreEqual("f02_sensor17_face.mp4", StoryVideoCatalog.VideoFileForEntry("fixed3"));
            Assert.AreEqual("f04_missed_call.mp4", StoryVideoCatalog.VideoFileForEntry("pool.clear.d1a"));

            Assert.IsTrue(StoryVideoCatalog.HasVideo("fixed1"));
            Assert.IsTrue(StoryVideoCatalog.HasVideo("fixed3"));
            Assert.IsFalse(StoryVideoCatalog.HasVideo("box1"));
            Assert.IsNull(StoryVideoCatalog.VideoFileForEntry(null));
            Assert.IsNull(StoryVideoCatalog.VideoFileForEntry(""));
        }

        [Test]
        public void IntroVideoPlayedDefaultsFalseAndSurvivesNormalize()
        {
            StoryProgress p = new StoryProgress();
            Assert.IsFalse(p.IntroVideoPlayed);

            p.IntroVideoPlayed = true;
            p.Normalize();
            Assert.IsTrue(p.IntroVideoPlayed);
        }
    }
}
