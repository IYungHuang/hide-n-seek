using System;
using System.IO;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The story's progress as one JSON file in the save folder (box 1 spec, 2026-11-25). Written to a temporary file and swapped in,
    /// a bad file is kept under another name, and no IO problem ever reaches the game: failures are warnings only.
    /// </summary>
    public static class StoryStore
    {
        public const string FileName = "story-progress.json";

        static string pathOverride;
        static StoryProgress cached;

        /// <summary>Tests point the store at a scratch file. Changing it drops the loaded progress. Null = the default.</summary>
        public static string PathOverride
        {
            get => pathOverride;
            set
            {
                pathOverride = value;
                cached = null;
            }
        }

        /// <summary>True when the game was started with <c>-startFloor</c> (a debugging start): nothing is handed out and nothing is written.</summary>
        public static bool ReadOnly;

        public static string FilePath => string.IsNullOrEmpty(pathOverride)
            ? Path.Combine(Application.persistentDataPath, FileName)
            : pathOverride;

        public static StoryProgress Progress
        {
            get
            {
                if (cached == null)
                {
                    cached = Load();
                }

                return cached;
            }
        }

        /// <summary>Forget what is in memory; the next <see cref="Progress"/> reads the file again.</summary>
        public static void Reload() => cached = null;

        static StoryProgress Load()
        {
            string path = FilePath;
            StoryProgress progress = null;
            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    try
                    {
                        progress = JsonUtility.FromJson<StoryProgress>(json);
                    }
                    catch (Exception)
                    {
                        progress = null;
                    }

                    if (progress == null)
                    {
                        string bad = path + ".bad-" + DateTime.UtcNow.Ticks;
                        File.Move(path, bad);
                        Debug.LogWarning(FileName + " 讀不了，已改名保留為 " + Path.GetFileName(bad) + "，從沒有進度開始。");
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning(FileName + " 讀取失敗，當作沒有進度：" + e.Message);
                progress = null;
            }

            if (progress == null)
            {
                progress = new StoryProgress();
            }

            progress.Normalize();
            return progress;
        }

        public static bool Save()
        {
            if (ReadOnly)
            {
                return false;
            }

            try
            {
                string path = FilePath;
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Progress, true));
                if (File.Exists(path))
                {
                    File.Replace(tmp, path, null);
                }
                else
                {
                    File.Move(tmp, path);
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
