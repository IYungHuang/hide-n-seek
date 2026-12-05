using System;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>The Runtime side of <see cref="StoryRules"/>: reads and writes the store, names what was handed over in a one-line flash.</summary>
    public static class StoryBox
    {
        public static readonly StoryFlash Flash = new StoryFlash();

        public static void ResetForScene() => Flash.Clear();

        public static void OnSinglePlayerStart()
        {
            if (StoryStore.ReadOnly)
            {
                return;
            }

            StoryDelivery d = StoryRules.OnSinglePlayerStart(StoryStore.Progress, DateTime.Now);
            if (d.Kind == StoryDeliveryKind.None)
            {
                return;
            }

            StoryStore.Save();
            Flash.Show(d.Title + " · 首頁 [檔案庫]", StoryScreen.Preview);
            Debug.Log("STORYGOT " + string.Join(",", d.DocIds));
        }

        public static void OnFloorEnded(int floor, StoryFloorEnd end, FloorStats stats)
        {
            if (StoryStore.ReadOnly || stats == null)
            {
                return;
            }

            float seconds = ReelClock.ClippingSeconds(stats.FirstMoveAt, stats.FirstWarningAt, stats.Seconds);
            StoryDelivery d = StoryRules.OnFloorEnded(StoryStore.Progress, floor, end, seconds);
            if (d.Kind == StoryDeliveryKind.None)
            {
                return;
            }

            StoryStore.Save();
            if (end == StoryFloorEnd.Cleared)
            {
                string archKey = InputDeviceTracker.UsingGamepad
                    ? GamepadBindingProfile.ButtonLabel(GamepadButtonId.North, InputDeviceTracker.Profile.GlyphStyle)
                    : "[A]";
                Flash.Show(d.Title + " · " + archKey + " 檔案庫", StoryScreen.Intermission);
            }
            else
            {
                Flash.Show(d.Title + " · 首頁 [檔案庫]", StoryScreen.Defeat);
            }

            Debug.Log("STORYGOT " + string.Join(",", d.DocIds));
        }

        /// <summary>The player opened this entry: every document in it counts as read once more.</summary>
        public static void Opened(StoryEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            StoryProgress progress = StoryStore.Progress;
            string stamp = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss");
            for (int i = 0; i < entry.DocIds.Length; i++)
            {
                StoryRead r = progress.MarkOpened(entry.DocIds[i], stamp);
                Debug.Log("STORYREAD " + entry.DocIds[i] + " first=" + r.FirstOpened + " count=" + r.Count);
            }

            StoryStore.Save();
        }

        /// <summary>The entries the player has received.</summary>
        public static bool Received(StoryEntry entry)
        {
            StoryProgress p = StoryStore.Progress;
            for (int i = 0; i < entry.DocIds.Length; i++)
            {
                if (p.Has(entry.DocIds[i]))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when something in the entry was received and never opened.</summary>
        public static bool IsUnread(StoryEntry entry)
        {
            StoryProgress p = StoryStore.Progress;
            for (int i = 0; i < entry.DocIds.Length; i++)
            {
                if (p.Has(entry.DocIds[i]) && p.ReadOf(entry.DocIds[i]) == null)
                {
                    return true;
                }
            }

            return false;
        }

        public static int UnreadCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < StoryCatalog.Entries.Count; i++)
                {
                    if (IsUnread(StoryCatalog.Entries[i]))
                    {
                        n++;
                    }
                }

                return n;
            }
        }
    }
}
