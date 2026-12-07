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
            Assert.AreEqual("v01_box1_documents.mp4", StoryVideoCatalog.VideoFileForEntry("env1.reports"));
            Assert.AreEqual("v01_box1_documents.mp4", StoryVideoCatalog.VideoFileForEntry("env1.clipping"));
            Assert.AreEqual("v02_box2_mailbox.mp4", StoryVideoCatalog.VideoFileForEntry("box2"));
            Assert.AreEqual("v02_box2_mailbox.mp4", StoryVideoCatalog.VideoFileForEntry("box2.note"));
            Assert.AreEqual("v03_box3_hand_delivered.mp4", StoryVideoCatalog.VideoFileForEntry("box3"));
            Assert.AreEqual("v04_box4_on_desk.mp4", StoryVideoCatalog.VideoFileForEntry("box4"));
            Assert.AreEqual("f01_observatory_1965.mp4", StoryVideoCatalog.VideoFileForEntry("fixed2"));
            Assert.AreEqual("f01_observatory_1965.mp4", StoryVideoCatalog.VideoFileForEntry("env2.seismo"));
            Assert.AreEqual("f02_sensor17_face.mp4", StoryVideoCatalog.VideoFileForEntry("fixed3"));
            Assert.AreEqual("f03_drilling_1957.mp4", StoryVideoCatalog.VideoFileForEntry("env4.drilling"));
            Assert.AreEqual("f03_drilling_1957.mp4", StoryVideoCatalog.VideoFileForEntry("pool.caught.leap"));
            Assert.AreEqual("f04_missed_call.mp4", StoryVideoCatalog.VideoFileForEntry("pool.clear.d1a"));
            Assert.AreEqual("f05_reel8_reflection.mp4", StoryVideoCatalog.VideoFileForEntry("env3.tape"));
            Assert.AreEqual("f06_channel_upload.mp4", StoryVideoCatalog.VideoFileForEntry("env4.still"));
            Assert.AreEqual("f06_channel_upload.mp4", StoryVideoCatalog.VideoFileForEntry("ending.comment"));

            Assert.IsTrue(StoryVideoCatalog.HasVideo("fixed1"));
            Assert.IsTrue(StoryVideoCatalog.HasVideo("fixed3"));
            Assert.IsTrue(StoryVideoCatalog.HasVideo("env4.drilling"));
            Assert.IsTrue(StoryVideoCatalog.HasVideo("env3.tape"));
            Assert.IsTrue(StoryVideoCatalog.HasVideo("ending.comment"));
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
