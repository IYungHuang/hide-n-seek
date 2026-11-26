using System.Collections.Generic;
using System.Text;

namespace HideNSeek.Core
{
    public enum StoryDocKind { Box, Note, Audio, Still, Label, Report, Clipping, Comment }

    public sealed class StoryDoc
    {
        public string Id { get; }
        public StoryDocKind Kind { get; }
        public string VersionLabel { get; }
        public string Body { get; }

        public StoryDoc(string id, StoryDocKind kind, string versionLabel, string body)
        {
            Id = id;
            Kind = kind;
            VersionLabel = versionLabel;
            Body = body;
        }
    }

    /// <summary>One line in the archive: a group, a title and one document, or two shown side by side.</summary>
    public sealed class StoryEntry
    {
        public string Id { get; }
        public string Group { get; }
        public string Title { get; }
        public string[] DocIds { get; }

        public StoryEntry(string id, string group, string title, params string[] docIds)
        {
            Id = id;
            Group = group;
            Title = title;
            DocIds = docIds;
        }
    }

    /// <summary>
    /// Every text of box 1 (spec 2026-11-25, texts from docs/design/2026-11-25-fragment-samples.md). A black box is written
    /// <c>[[塗黑:n]]</c>, n = its width in full-width characters (the font has no block glyph).
    /// </summary>
    public static class StoryCatalog
    {
        /// <summary>Cells per line of a page (a full-width character is 2, ASCII 1).</summary>
        public const int PageColumns = 56;

        /// <summary>Cells per line for each half of a side-by-side pair.</summary>
        public const int PairColumns = 24;

        public const int PageLines = 18;

        public const string DateToken = "{收到日期}";
        public const string TimeToken = "{時刻}";

        public static readonly string[] Groups = { "第 1 盒", "帶子", "紙袋", "頻道" };

        static readonly List<StoryDoc> docs = new List<StoryDoc>
        {
            new StoryDoc("box1", StoryDocKind.Box, "",
                "寄　　到　報社\n" +
                "收 件 人　沈以恆\n" +
                "寄 件 人\n" +
                "郵　　戳　模糊\n" +
                "內　　容　錄影帶 3 卷\n" +
                "標　　籤　1965.4.12"),
            new StoryDoc("fixed1", StoryDocKind.Note, "",
                "{收到日期}\n" +
                "\n" +
                "報社收發轉上來的。寄件人空白，郵戳糊掉，看得出來是國內。\n" +
                "盒子裡三卷帶子，標籤：1／3、2／3、3／3。日期 1965.4.12。\n" +
                "盒底好像還壓著東西，帶子卡得緊，先不動。\n" +
                "\n" +
                "沒有附信。沒有要錢。\n" +
                "\n" +
                "二手店，錄放影機加一台老攝影機 1,800，CRT 老闆送的。\n" +
                "\n" +
                "是真的就是頭版。不是，頻道也夠衝一晚。\n" +
                "\n" +
                "——先別跟總編講。他第一句一定是：來源呢？"),
            new StoryDoc("fixed2", StoryDocKind.Audio, "", "17 號進入 [[塗黑:2]] 區，計時開始。"),
            new StoryDoc("fixed3", StoryDocKind.Still, "", "[靜止畫面 · 第 1 卷 · 測點正對鏡頭]"),
            new StoryDoc("env1.label", StoryDocKind.Label, "", "場次 0412／測點 17／第 3 卷"),
            new StoryDoc("env1.reportA", StoryDocKind.Report, "（1）",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "校正紀錄　表 K-7\n" +
                "\n" +
                "觀測場次　0412\n" +
                "日　　期　1965 年 4 月 12 日\n" +
                "測點編號　17\n" +
                "位　　置　井下第 3 層　測站 C-4\n" +
                "時　　刻　14 時 02 分\n" +
                "\n" +
                "校正第一段　完成\n" +
                "校正第二段　完成\n" +
                "結　　果　波形吻合\n" +
                "\n" +
                "備　　註　無\n" +
                "操作員簽名　[[塗黑:5]]"),
            new StoryDoc("env1.reportB", StoryDocKind.Report, "（2）",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "校正紀錄　表 K-7\n" +
                "\n" +
                "觀測場次　0412\n" +
                "日　　期　1965 年 4 月 12 日\n" +
                "測點編號　17\n" +
                "位　　置　井下第 2 層　測站 B-1\n" +
                "時　　刻　14 時 07 分\n" +
                "\n" +
                "校正第一段　完成\n" +
                "校正第二段　完成\n" +
                "結　　果　波形吻合\n" +
                "\n" +
                "備　　註　無\n" +
                "操作員簽名　＿＿＿＿＿＿"),
            new StoryDoc("env1.clipping", StoryDocKind.Clipping, "",
                "北部山區昨發生微震　觀測所稱無人傷亡\n" +
                "\n" +
                "【本報訊】[[塗黑:4]] 地質地震觀測所昨日{時刻}記錄到一次微震，震源位於觀測所下方，規模甚小。所方表示儀器運作正常，所內人員均無傷亡，附近村落亦無損害。\n" +
                "\n" +
                "一名住在山腳的居民說，當時聽見地底「像有什麼很重的東西在底下挪位置」，挪了二十來秒。所方表示純屬地層正常活動，呼籲民眾勿聽信傳言。\n" +
                "\n" +
                "（1965 年 4 月 13 日）"),
            new StoryDoc("comment1", StoryDocKind.Comment, "",
                "沈以恆調查頻道 · 收到一盒怪帶子（預告）\n" +
                "\n" +
                "　霧港夜貓 · 5 小時前\n" +
                "　　這畫質不可能是 1965 吧，剪接的？　　　　　讚 12\n" +
                "\n" +
                "　帕維爾說新聞 · 4 小時前\n" +
                "　　廣播那個聲音有夠像我小時候車站的廣播 哈　　讚 31\n" +
                "\n" +
                "　k_varnek77 · 4 小時前\n" +
                "　　等下一卷 +1　　　　　　　　　　　　　　　　讚 3\n" +
                "\n" +
                "　使用者 31907 · 3 小時前\n" +
                "　　第三卷 B-1 那段怎麼沒放？　　　　　　　　　讚 0"),
        };

        static readonly List<StoryEntry> entries = new List<StoryEntry>
        {
            new StoryEntry("box1", "第 1 盒", "外盒", "box1"),
            new StoryEntry("fixed1", "第 1 盒", "拆盒筆記", "fixed1"),
            new StoryEntry("fixed2", "帶子", "操作員錄音 · 第 1 卷", "fixed2"),
            new StoryEntry("fixed3", "帶子", "靜止畫面 · 第 1 卷", "fixed3"),
            new StoryEntry("env1.label", "紙袋", "帶子標籤", "env1.label"),
            new StoryEntry("env1.reports", "紙袋", "校正紀錄 K-7", "env1.reportA", "env1.reportB"),
            new StoryEntry("env1.clipping", "紙袋", "剪報", "env1.clipping"),
            new StoryEntry("comment1", "頻道", "頻道留言", "comment1"),
        };

        public static IReadOnlyList<StoryDoc> Docs => docs;
        public static IReadOnlyList<StoryEntry> Entries => entries;

        public static StoryDoc Doc(string id)
        {
            for (int i = 0; i < docs.Count; i++)
            {
                if (docs[i].Id == id)
                {
                    return docs[i];
                }
            }

            return null;
        }

        public static StoryEntry Entry(string id)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Id == id)
                {
                    return entries[i];
                }
            }

            return null;
        }

        public static StoryEntry EntryOfDoc(string docId)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (System.Array.IndexOf(entries[i].DocIds, docId) >= 0)
                {
                    return entries[i];
                }
            }

            return null;
        }

        /// <summary>The body with the two run-time values put in. Missing values leave the token's place empty.</summary>
        public static string Fill(string body, StoryProgress progress)
        {
            if (body == null)
            {
                return "";
            }

            string date = progress != null && progress.Box1Date != null ? progress.Box1Date : "";
            string time = progress != null && progress.ClippingTime != null ? progress.ClippingTime : "";
            return body.Replace(DateToken, date).Replace(TimeToken, time);
        }

        /// <summary>Every title, group, version label and body, for the glyph test.</summary>
        public static string AllText()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < Groups.Length; i++)
            {
                sb.Append(Groups[i]).Append('\n');
            }

            for (int i = 0; i < entries.Count; i++)
            {
                sb.Append(entries[i].Group).Append('\n').Append(entries[i].Title).Append('\n');
            }

            for (int i = 0; i < docs.Count; i++)
            {
                sb.Append(docs[i].VersionLabel).Append('\n').Append(docs[i].Body).Append('\n');
            }

            return sb.ToString();
        }
    }

    /// <summary>A run of text, or a black box of <see cref="RedactWidth"/> full-width characters.</summary>
    public struct StorySpan
    {
        public string Text;
        public int RedactWidth;
    }

    public static class StoryText
    {
        const string RedactOpen = "[[塗黑:";
        const string RedactClose = "]]";

        public static int CharCells(char c) => c < 0x80 ? 1 : 2;

        /// <summary>Width in cells: full-width 2, ASCII 1, a black box 2 per character.</summary>
        public static int Cells(string text)
        {
            int cells = 0;
            int i = 0;
            while (i < text.Length)
            {
                int w;
                int len = RedactAt(text, i, out w);
                if (len > 0)
                {
                    cells += 2 * w;
                    i += len;
                }
                else
                {
                    cells += CharCells(text[i]);
                    i++;
                }
            }

            return cells;
        }

        /// <summary>Length of a well-formed marker starting at i (0 if none) and its width.</summary>
        static int RedactAt(string text, int i, out int width)
        {
            width = 0;
            if (string.CompareOrdinal(text, i, RedactOpen, 0, RedactOpen.Length) != 0)
            {
                return 0;
            }

            int j = i + RedactOpen.Length;
            int digits = 0;
            int value = 0;
            while (j < text.Length && text[j] >= '0' && text[j] <= '9' && digits < 4)
            {
                value = value * 10 + (text[j] - '0');
                digits++;
                j++;
            }

            if (digits == 0 || string.CompareOrdinal(text, j, RedactClose, 0, RedactClose.Length) != 0)
            {
                return 0;
            }

            width = value;
            return j + RedactClose.Length - i;
        }

        /// <summary>Lines of spans: split at newlines, wrap at <paramref name="columns"/> cells, never inside a black box.</summary>
        public static List<List<StorySpan>> Layout(string body, int columns)
        {
            List<List<StorySpan>> lines = new List<List<StorySpan>>();
            if (body == null)
            {
                return lines;
            }

            if (columns < 2)
            {
                columns = 2;
            }

            string[] hard = body.Split('\n');
            for (int h = 0; h < hard.Length; h++)
            {
                string src = hard[h];
                List<StorySpan> line = new List<StorySpan>();
                StringBuilder run = new StringBuilder();
                int used = 0;
                int i = 0;
                while (i < src.Length)
                {
                    int w;
                    int len = RedactAt(src, i, out w);
                    int cells = len > 0 ? 2 * w : CharCells(src[i]);
                    int take = len > 0 ? len : 1;
                    if (used + cells > columns && used > 0)
                    {
                        if (run.Length > 0)
                        {
                            line.Add(new StorySpan { Text = run.ToString() });
                            run.Length = 0;
                        }

                        lines.Add(line);
                        line = new List<StorySpan>();
                        used = 0;
                    }

                    if (len > 0)
                    {
                        if (run.Length > 0)
                        {
                            line.Add(new StorySpan { Text = run.ToString() });
                            run.Length = 0;
                        }

                        line.Add(new StorySpan { Text = "", RedactWidth = w });
                    }
                    else
                    {
                        run.Append(src[i]);
                    }

                    used += cells;
                    i += take;
                }

                if (run.Length > 0)
                {
                    line.Add(new StorySpan { Text = run.ToString() });
                }

                lines.Add(line);
            }

            return lines;
        }
    }
}
