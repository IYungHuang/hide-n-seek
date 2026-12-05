namespace HideNSeek.Core
{
    /// <summary>
    /// Pure-C# staged checklist progression for Floor 0（「第 0 卷 · 測點校準帶」）.
    /// Stage 1 (safe locked room): move, sprint, crouch/slide, wall-hug shimmy in any order.
    /// Stage 2 (unlocked, slow oni patrolling): door-peek, pickup/use item, extract.
    /// </summary>
    public sealed class CalibrationTutorial
    {
        public struct ReportResult
        {
            public bool AnyNewCheck;
            public bool JustUnlockedRoom1;
            public string CompletedLabel;
        }

        public bool Moved { get; private set; }
        public bool Sprinted { get; private set; }
        public bool Crouched { get; private set; }
        public bool Leaned { get; private set; }
        public bool WallHugged { get; private set; }
        public bool Peeked { get; private set; }
        public bool UsedItem { get; private set; }

        public bool Room1Unlocked => Moved && Sprinted && Crouched && Leaned && WallHugged;
        public bool ReadyToExtract => Room1Unlocked && Peeked && UsedItem;
        public string LastCompletedLabel { get; private set; } = "";

        public void Reset()
        {
            Moved = false;
            Sprinted = false;
            Crouched = false;
            Leaned = false;
            WallHugged = false;
            Peeked = false;
            UsedItem = false;
            LastCompletedLabel = "";
        }

        public ReportResult Report(bool moved, bool sprinted, bool crouched, bool wallHugged, bool peeking, bool itemHeldOrUsed, bool leaned = false)
        {
            ReportResult result = default;
            bool wasUnlocked = Room1Unlocked;

            if (!Moved && moved)
            {
                Moved = true;
                Record(ref result, "移動");
            }

            if (!Sprinted && sprinted)
            {
                Sprinted = true;
                Record(ref result, "衝刺");
            }

            if (!Crouched && crouched)
            {
                Crouched = true;
                Record(ref result, "蹲伏 / 滑鏟");
            }

            if (!Leaned && leaned)
            {
                Leaned = true;
                Record(ref result, "左右探頭");
            }

            if (!WallHugged && wallHugged)
            {
                WallHugged = true;
                Record(ref result, "貼牆橫移");
            }

            if (Room1Unlocked)
            {
                if (!Peeked && peeking)
                {
                    Peeked = true;
                    Record(ref result, "門縫偷看");
                }

                if (!UsedItem && itemHeldOrUsed)
                {
                    UsedItem = true;
                    Record(ref result, "取得 / 使用裝備");
                }
            }
            else if (!UsedItem && itemHeldOrUsed)
            {
                UsedItem = true;
                Record(ref result, "取得 / 使用裝備");
            }

            if (!wasUnlocked && Room1Unlocked)
            {
                result.JustUnlockedRoom1 = true;
            }

            return result;
        }

        private void Record(ref ReportResult result, string label)
        {
            result.AnyNewCheck = true;
            result.CompletedLabel = label;
            LastCompletedLabel = label;
        }

        public static string RelativeDirection(float forwardDot, float rightDot)
        {
            if (forwardDot > 0.65f) return "前方";
            if (forwardDot < -0.65f) return "後方";
            if (forwardDot > 0.25f) return rightDot >= 0f ? "右前方" : "左前方";
            return rightDot >= 0f ? "右側" : "左側";
        }
    }
}
