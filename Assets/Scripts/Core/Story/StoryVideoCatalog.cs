namespace HideNSeek.Core
{
    /// <summary>
    /// Maps narrative story entries to optional pre-rendered video files under
    /// <c>StreamingAssets/Videos/</c>. Pure data; runtime handles playback.
    /// </summary>
    public static class StoryVideoCatalog
    {
        public const string OpeningVideoFile = "v00_opening.mp4";

        public static string VideoFileForEntry(string entryId)
        {
            switch (entryId)
            {
                case "fixed1":
                    return OpeningVideoFile;
                case "env1.reports":
                case "env1.clipping":
                    return "v01_box1_documents.mp4";
                case "box2":
                case "box2.note":
                    return "v02_box2_mailbox.mp4";
                case "box3":
                    return "v03_box3_hand_delivered.mp4";
                case "box4":
                    return "v04_box4_on_desk.mp4";
                case "fixed2":
                case "env2.seismo":
                    return "f01_observatory_1965.mp4";
                case "fixed3":
                    return "f02_sensor17_face.mp4";
                case "env4.drilling":
                case "pool.caught.leap":
                    return "f03_drilling_1957.mp4";
                case "pool.clear.d1a":
                    return "f04_missed_call.mp4";
                case "env3.tape":
                    return "f05_reel8_reflection.mp4";
                case "env4.still":
                case "ending.comment":
                    return "f06_channel_upload.mp4";
                default:
                    return null;
            }
        }

        public static bool HasVideo(string entryId) => VideoFileForEntry(entryId) != null;
    }
}
