using System;
using System.IO;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Appends one playtest-metrics CSV row per played floor to the save folder. Never lets an IO problem reach the game:
    /// any failure is logged as a warning and reported as false.
    /// </summary>
    public static class FloorMetricsLog
    {
        /// <summary>v2 (2026-10-29) adds grabs and escapes per oni hold style; v3 (2026-11-02) adds observed_seconds (F3 observe
        /// mode); v4 (2026-11-04) adds falls (moving rooms). A new column means a new file: the old file keeps its own header, rows never mix two layouts.</summary>
        public const string FileName = "playtest-metrics-v4.csv";

        /// <summary>Tests point the log at a scratch file so they never touch the real save folder. Null = the default.</summary>
        public static string PathOverride;

        public static string FilePath => string.IsNullOrEmpty(PathOverride)
            ? Path.Combine(Application.persistentDataPath, FileName)
            : PathOverride;

        public static bool Append(string header, string row)
        {
            try
            {
                string path = FilePath;
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                bool isNew = !File.Exists(path) || new FileInfo(path).Length == 0;
                using (StreamWriter writer = new StreamWriter(path, true))
                {
                    if (isNew)
                    {
                        writer.WriteLine(header);
                    }

                    writer.WriteLine(row);
                }

                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning(FileName + " 寫入失敗，遊戲繼續：" + e.Message);
                return false;
            }
        }
    }
}
