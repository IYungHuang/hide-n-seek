using System.Collections.Generic;
using System.Text;

namespace HideNSeek.Core
{
    public enum StoryDocKind { Box, Note, Audio, Still, Label, Report, Clipping, Comment }

    public enum StoryEndCause { None, Caught, Spike, Cleared, Fall, CoopOneEscaped }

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

    public sealed class StoryPoolItem
    {
        public string DocId { get; }
        public string DuplicateDocId { get; }
        public StoryEndCause Category { get; }
        public int MinDepth { get; }
        public bool IsLeapfrog { get; }

        public StoryPoolItem(string docId, string duplicateDocId, StoryEndCause category, int minDepth, bool isLeapfrog = false)
        {
            DocId = docId;
            DuplicateDocId = duplicateDocId;
            Category = category;
            MinDepth = minDepth;
            IsLeapfrog = isLeapfrog;
        }
    }

    /// <summary>
    /// All archive documents for Boxes 1-4, ending, subsidence, special events and fragment pools (spec 2026-11-25).
    /// A black box is written <c>[[塗黑:n]]</c>, n = its width in full-width characters (the font has no block glyph).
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

        public static readonly string[] Groups =
        {
            "第 1 盒",
            "帶子",
            "紙袋",
            "頻道",
            "第 2 盒",
            "第 3 盒",
            "第 4 盒",
            "零碎紀錄",
        };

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
            new StoryDoc("box1.after", StoryDocKind.Box, "",
                "寄　　到　住處信箱\n" +
                "收 件 人　沈以恆\n" +
                "寄 件 人\n" +
                "郵　　戳　模糊\n" +
                "收到日期　{再寄日期}\n" +
                "內　　容　錄影帶 3 卷（標籤：1965.4.12）\n" +
                "\n" +
                "外箱收件字跡與我平日筆記一致，潦草未收尾。"),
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

            // ---- Box 2 (Floors 4-6): Resonance ----
            new StoryDoc("box2", StoryDocKind.Box, "",
                "寄　　到　住處信箱\n" +
                "收 件 人　沈以恆\n" +
                "寄 件 人\n" +
                "郵　　戳　模糊\n" +
                "字　　跡　與第 1 盒相異\n" +
                "內　　容　錄影帶 3 卷（第 4 至 6 卷）\n" +
                "標　　籤　1974.9.18／1989.11.3／{第6卷年份}"),
            new StoryDoc("box2.note", StoryDocKind.Note, "",
                "{第2盒日期}\n" +
                "\n" +
                "這次直接塞進我家樓下信箱，外盒字跡換了人，郵戳一樣糊。\n" +
                "\n" +
                "第 4 卷畫面日期是 1974 年，第 5 卷跳到 1989，第 6 卷竟然是去年。\n" +
                "螢幕右下方多出一層家用攝影機的藍色日期，是有人對著終端機重錄。\n" +
                "\n" +
                "上午致電中央地質主管機關查問北部山區觀測所。\n" +
                "承辦員翻完編制清冊回電：該山區從未設立地質地震觀測所。"),
            new StoryDoc("env2.transfer", StoryDocKind.Report, "",
                "司法移送執行聯　{第6卷年份} 年\n" +
                "\n" +
                "受刑編號　P-419（米洛什·科瓦奇）／P-422\n" +
                "原關押處　中央重刑監獄死刑執行房\n" +
                "移送去向　轉 [[塗黑:4]] 地質地震觀測所\n" +
                "同意聲明　[V] 本人自願延續生命\n" +
                "審核核章　[[塗黑:3]]（表單格式 K-9）\n" +
                "\n" +
                "備註：附記欄位顯示僅 P-419 有審判紀錄，P-422 欄空白。"),
            new StoryDoc("env2.seismo", StoryDocKind.Report, "",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "共振讀數附表　表 R-3\n" +
                "\n" +
                "頻段紀錄　規律脈動，間隔 1.50 秒\n" +
                "\n" +
                "波次　紀錄時刻　　　振幅（微米）　觀測人數\n" +
                "01　　19 時 10 分　 0.14　　　　　1\n" +
                "02　　19 時 42 分　 0.21　　　　　4\n" +
                "03　　20 時 05 分　 0.36　　　　　19\n" +
                "04　　20 時 18 分　 0.52　　　　　87\n" +
                "05　　20 時 33 分　 0.79　　　　　342"),
            new StoryDoc("env2.roster", StoryDocKind.Report, "",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "控制室輪值表　1965 年 4 月\n" +
                "\n" +
                "日班　08 時至 16 時　J. Holm\n" +
                "責區　井下第 1 至 6 層監控終端\n" +
                "\n" +
                "夜班　16 時至 24 時　[[塗黑:4]]\n" +
                "備註　錄影帶存檔與通道廣播均由日班兼辦。"),
            new StoryDoc("env2.still", StoryDocKind.Still, "",
                "{第2盒同步畫面}\n" +
                "\n" +
                "擷取時間碼　{第6卷時刻}\n" +
                "終端機型號　MK-I（1965 年配發）\n" +
                "\n" +
                "比對紀錄　編號 419 與司法移送案 P-419 吻合\n" +
                "備　　註　該受刑移送年份為 {第6卷年份} 年，機型未更新。"),
            new StoryDoc("env2.note", StoryDocKind.Note, "",
                "P-419，米洛什·科瓦奇。\n" +
                "\n" +
                "——這個名字我寫過。\n" +
                "十五年前的匿名線報，他自己認的罪。\n" +
                "\n" +
                "這東西交給報社只會被法務壓下來。\n" +
                "剪好直接放頻道，今晚就能上。"),

            // ---- Box 3 (Floors 7-9): Resonance to Datum ----
            new StoryDoc("box3", StoryDocKind.Box, "",
                "寄　　到　住處信箱\n" +
                "收 件 人\n" +
                "寄 件 人\n" +
                "郵　　戳　無（親手投入）\n" +
                "收到日期　{第3盒日期}\n" +
                "內　　容　錄影帶 3 卷（第 7 至 9 卷）\n" +
                "翻錄日期　{第3盒外層日期}（第 8 卷外層時間碼）"),
            new StoryDoc("env3.resonance", StoryDocKind.Report, "",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "共振試驗紀錄　表 R-9\n" +
                "\n" +
                "對照標的　疊加體與同相測點\n" +
                "校正程序　外表校正（0 號模板）+ 相位校正（基準同步）\n" +
                "觀測位置　井下第 7 層\n" +
                "\n" +
                "波形比對　測點波形與疊加體曲線於第 7 區重合\n" +
                "重合判定　波形吻合\n" +
                "接觸備註　[[塗黑:6]]"),
            new StoryDoc("env3.holmDeath", StoryDocKind.Report, "（死亡證明）",
                "死亡證明書　字第 104 號\n" +
                "\n" +
                "姓　　名　J. Holm\n" +
                "出生年份　1918 年\n" +
                "死亡日期　1968 年 10 月 4 日\n" +
                "任職單位　[[塗黑:4]] 觀測所\n" +
                "職　　稱　資深操作員\n" +
                "\n" +
                "備　　註　已辦理除名"),
            new StoryDoc("env3.holmDuty", StoryDocKind.Report, "（值班表）",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "控制室值班紀錄表\n" +
                "\n" +
                "日　　期　1974 年 9 月 18 日\n" +
                "班　　別　16 時至 24 時\n" +
                "值班人員　J. Holm\n" +
                "監控範圍　井下第 4 層\n" +
                "\n" +
                "交接簽收　J. Holm\n" +
                "備　　註　終端運行正常"),
            new StoryDoc("env3.photo", StoryDocKind.Still, "",
                "[舊照片 · 1958 年前後]\n" +
                "\n" +
                "女童站在水泥門廊前，門牌印著 [[塗黑:4]] 地質地震觀測所。\n" +
                "相紙背面字跡：給 Janek。\n" +
                "\n" +
                "重播第 9 卷時我對著螢幕跟著念時間碼：\n" +
                "「九號——進入——」\n" +
                "媽從來沒說過她在那裡長大。"),
            new StoryDoc("env3.tape", StoryDocKind.Report, "",
                "地震紙帶摘錄 · 場次第 9 卷\n" +
                "\n" +
                "感測站　井下第 9 層\n" +
                "主要峰值時刻　{第3盒峰值時刻}（與微震／裂隙貫通同時）\n" +
                "異常末段峰值　{第3盒晚峰值時刻}（晚於測點回收時刻 3 分鐘）\n" +
                "\n" +
                "附註（第 8 卷靜止畫面）：螢幕玻璃反光映出住處書桌，\n" +
                "桌上已擺著第 3 盒紙箱。外層翻錄日期 {第3盒外層日期}，\n" +
                "早於實際收件日 {第3盒日期}。"),

            // ---- Box 4 (Floors 10-12) & Ending: Datum Plane ----
            new StoryDoc("box4", StoryDocKind.Box, "",
                "位　　置　住處書桌（未經信箱，直放螢幕旁）\n" +
                "收 件 人　沈以恆\n" +
                "寄 件 人\n" +
                "字　　跡　筆畫似本人，筆勢工整異常\n" +
                "收到日期　{第4盒日期}\n" +
                "內　　容　錄影帶 3 卷（第 10 至 12 卷）\n" +
                "翻錄日期　{第4盒外層日期}"),
            new StoryDoc("env4.drilling", StoryDocKind.Report, "",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "深井鑽探日誌　表 D-1\n" +
                "\n" +
                "日　　期　1957 年 11 月 19 日\n" +
                "鑽探深度　地下 [[塗黑:3]] 公尺\n" +
                "下井人員　0 號（姓名欄 [[塗黑:4]]）\n" +
                "\n" +
                "紀錄　10 時 14 分，0 號抵達基準。\n" +
                "電子計時儀全數停擺，現場攝影機未關閉，持續記錄影像。\n" +
                "\n" +
                "[第 2 頁自裝訂線處撕除]"),
            new StoryDoc("env4.reel13", StoryDocKind.Label, "",
                "第 4 盒紙袋夾層另附錄影帶（第 13 卷 · 未編入本次場次）\n" +
                "\n" +
                "錄製日期　1965.4.12\n" +
                "帶殼標籤　Janek Holm"),
            new StoryDoc("env4.still", StoryDocKind.Still, "",
                "[靜止畫面 · 第 12 卷 · {破關日期}]\n" +
                "\n" +
                "終端時間碼日期與今日一致。螢幕玻璃反光清楚映出我的書房，\n" +
                "一名男人坐在老攝影機前的木椅上，背光看不清正臉。\n" +
                "\n" +
                "我沒錄過這卷。\n" +
                "——17 號進入 [[塗黑:2]] 區，計時開始。"),
            new StoryDoc("env4.stack", StoryDocKind.Report, "",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "疊加構成清冊　終端存檔\n" +
                "\n" +
                "歷代測點　03、06、08、11、12、14、15、16\n" +
                "沉降納入　{沉降測點名單}\n" +
                "核對筆錄　17（已回收）\n" +
                "\n" +
                "目前合計模板數　{最終魔王臉數}"),
            new StoryDoc("ending.comment", StoryDocKind.Comment, "",
                "沈以恆調查頻道 · 第 12 卷完整錄像（{破關日期} 上傳）\n" +
                "觀看次數　1 → 14 → 68\n" +
                "\n" +
                "　霧港夜貓 · 4 分鐘前\n" +
                "　　等一下，螢幕反光後面那張桌子是你家書桌嗎　　讚 9\n" +
                "\n" +
                "　k_varnek77 · 2 分鐘前\n" +
                "　　17 號在報告上寫已回收，這卷怎麼又出來了　　讚 14\n" +
                "\n" +
                "　使用者 31907 · 剛才\n" +
                "　　你錄的那卷收到了。　　　　　　　　　　　　讚 0"),

            // ---- Subsidence (Falls), Special Events & Fragment Pool ----
            new StoryDoc("fall.first", StoryDocKind.Report, "",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "測點異動紀錄　表 S-1\n" +
                "\n" +
                "異動類型　沉降（墜入深井間隙）\n" +
                "沉降測點　{首次沉降編號}（狀態：未回收）\n" +
                "補設測點　{首次沉降編號}（投入同一卷場次）\n" +
                "\n" +
                "檢驗備註　補設個體體表出現前次傷痕，判定為校正殘留。"),
            new StoryDoc("fall.d2", StoryDocKind.Report, "",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "深井安全通告　第 19 號\n" +
                "\n" +
                "所有於地殼調整期間發生沉降之測點，一律列為未回收，\n" +
                "禁止派遣維修班下井打撈。遺留器材不予回收，傷勢記錄\n" +
                "與編號逕轉終端疊加清冊存檔。"),
            new StoryDoc("fall.d3", StoryDocKind.Report, "",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "校正殘留統計摘要　表 S-4\n" +
                "\n" +
                "測點發生沉降並於同一卷補設新個體後，共有 94% 個案\n" +
                "保留前次外觀傷勢。操作員無需重配配給，沿用本場次\n" +
                "既有器材配給與處方即可。"),
            new StoryDoc("event.drag", StoryDocKind.Audio, "",
                "[帶子音軌紀錄 · 異常事件]\n" +
                "\n" +
                "「測點遭 01 型疊加體拖離原測站。聲音訊號出現短暫干擾。\n" +
                "——不要切斷頻道，維持錄製。」"),
            new StoryDoc("event.breach", StoryDocKind.Report, "",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "測站貫通紀錄　表 B-2\n" +
                "\n" +
                "地殼調整樓層內隔牆發生貫通。現場已配發破牆凝膠與\n" +
                "撬棍等裂隙器材，貫通時刻同步登錄至紙帶。"),
            new StoryDoc("pool.coop.wave", StoryDocKind.Report, "",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "雙測點波形比對　標籤 17／17\n" +
                "\n" +
                "外表校正　兩人皆符合 0 號模板，無法自外觀區分\n" +
                "回收結果　部分回收（另一測點未回收）\n" +
                "備　　註　無法判定已回收個體為原始測點或同相測點。"),

            // ---- Pool: Caught ----
            new StoryDoc("pool.caught.d1a", StoryDocKind.Report, "",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "移送同意聯　表單格式 K-9（未發放空白聯）\n" +
                "\n" +
                "姓　　名　＿＿＿＿＿＿\n" +
                "受刑編號　＿＿＿＿＿＿\n" +
                "移送日期　＿＿＿＿＿＿\n" +
                "同意聲明　[V] 本人自願延續生命\n" +
                "本人簽名　＿＿＿＿＿＿"),
            new StoryDoc("pool.caught.d1a.dup", StoryDocKind.Note, "",
                "重複筆記 · 同意聯（表單 K-9）\n" +
                "\n" +
                "這份我看過。這次寄來的盒子底還壓著另一張。\n" +
                "編號換成新的，連簽名那一欄的位置都在同一條線上，\n" +
                "筆畫停頓的地方幾乎重疊。"),
            new StoryDoc("pool.caught.d1b", StoryDocKind.Report, "",
                "人事處分摘要　1961 年 8 月\n" +
                "\n" +
                "生化學部研究員 [[塗黑:4]] 因涉機密外洩判處極刑。\n" +
                "執行前經核定轉入井下共振計畫，保留既有防護面罩與\n" +
                "作業服直接進行單體疊加。\n" +
                "備註：押解前其隨身公事包遺失，疑似攜出部分紀錄帶。"),
            new StoryDoc("pool.caught.d1b.dup", StoryDocKind.Note, "",
                "重複筆記 · 人事摘要（1961）\n" +
                "\n" +
                "這份資料看過兩遍了。同一名研究員在不同檔案裡被寫成\n" +
                "不同病歷號，但進井下的日期完全相同。\n" +
                "1961 年就真有一卷帶子流出去的話，後來這幾箱也未必是第一批。"),
            new StoryDoc("pool.caught.d2", StoryDocKind.Report, "",
                "維生耗材領用單　倉儲組表 M-2\n" +
                "\n" +
                "領用單位　井下第 2 層裝甲整備間\n" +
                "品　　項　雙迴路呼吸濾罐、壓力錶頭、液壓固定帶\n" +
                "對應編號　P-419\n" +
                "批　　註　重裝個體維持呼吸必須拆換雙氣路，禁止斷氣。"),
            new StoryDoc("pool.caught.d2.dup", StoryDocKind.Note, "",
                "重複筆記 · 維生耗材領用單\n" +
                "\n" +
                "這張領用單我看過，領用日期不一樣。\n" +
                "P-419 的濾罐每過一陣子就要重領一次，像是那套裝甲一直沒停過。"),
            new StoryDoc("pool.caught.d3", StoryDocKind.Report, "",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "疊加體臨床觀察摘錄　表 M-8\n" +
                "\n" +
                "二號融合體胸腔測得兩組不同步呼吸頻率，判定為雙體\n" +
                "非穩定融合。外覆重型裝甲用以抑制內部結構擴張，\n" +
                "不影響其巡檢追捕本能。"),
            new StoryDoc("pool.caught.d4", StoryDocKind.Audio, "",
                "[帶子音軌紀錄 · 操作員私語]\n" +
                "\n" +
                "「——體溫下降，回收中止。訊號消失。」\n" +
                "（麥克風未關閉前的低語）\n" +
                "「——這一個，跑得比上一個像。」"),
            new StoryDoc("pool.caught.leap", StoryDocKind.Still, "",
                "[舊照片 · 1957 年深井鑽探隊合照（過曝）]\n" +
                "\n" +
                "水泥井口前站了九名工程人員。最右側一名年輕鑽工\n" +
                "臉部剛好被強光曝白，只留側臉輪廓，體格與 17 號極似，\n" +
                "背面無字樣、拍照年月模糊，無法比對身分。"),

            // ---- Pool: Spike ----
            new StoryDoc("pool.spike.d1a", StoryDocKind.Report, "",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "測站刺激管理規範　第 4 條\n" +
                "\n" +
                "各測站地刺裝置統一設定 20 秒停留時限。測點停留超時\n" +
                "即自動升起機械刺激，迫使測點持續跨站移動，避免靜止\n" +
                "造成共振讀數平線。"),
            new StoryDoc("pool.spike.d1a.dup", StoryDocKind.Note, "",
                "重複筆記 · 測站刺激規範\n" +
                "\n" +
                "同樣的規範書又多了一張。頁腳修訂年份從 1965 跳到去年，\n" +
                "但 20 秒時限一個數字都沒改過。"),
            new StoryDoc("pool.spike.d1b", StoryDocKind.Report, "",
                "[[塗黑:4]] 地質地震觀測所\n" +
                "測站遺留物清冊　表 L-1\n" +
                "\n" +
                "拾獲位置　測站地面鐵欄縫隙旁\n" +
                "物　　品　金屬髮夾 1 枚（前批測點遺落）\n" +
                "處置欄位　遺留物：不予回收（可供後續測點開啟單向門閥）。"),
            new StoryDoc("pool.spike.d2", StoryDocKind.Report, "",
                "觀察器材投放清冊　地殼調整樓層專用\n" +
                "\n" +
                "投放原則　除常規手電筒、煙霧彈、誘餌與針劑外，\n" +
                "僅於發生微震之樓層額外投放破牆凝膠與撬棍。\n" +
                "所有測點均空手進入測站，觀測其臨場器材取用反應。"),
            new StoryDoc("pool.spike.d3", StoryDocKind.Report, "",
                "換帶空檔配給核發紀錄\n" +
                "\n" +
                "器材配給　靜音鞋底、鉸鏈潤滑油、出口雷達、熱源掃描\n" +
                "處方配給　長跑健將、第二呼吸、腎上腺儲備\n" +
                "效　　期　僅限單次觀測場次，不得帶離井道。"),
            new StoryDoc("pool.spike.d4", StoryDocKind.Report, "",
                "刺激裝置年度巡檢表\n" +
                "\n" +
                "機型編號　ST-65（1965 年埋設）\n" +
                "檢測項目　地面液壓升刺行程、1.5 秒循環頻率\n" +
                "結　　果　沿用至今，零組件與 1965 年原始圖紙相符。"),

            // ---- Pool: Cleared ----
            new StoryDoc("pool.clear.d1a", StoryDocKind.Note, "",
                "手機通話與語音留言紀錄\n" +
                "\n" +
                "21:03　山麓療養院護理站（未接）\n" +
                "21:04　語音留言：\n" +
                "「沈先生，令堂今晚精神比較好一點，可是一直走到門邊。\n" +
                "她今天又問，爸什麼時候從山裡下班。有空回個電。」"),
            new StoryDoc("pool.clear.d1a.dup", StoryDocKind.Note, "",
                "重複筆記 · 療養院來電\n" +
                "\n" +
                "又是晚上九點零幾分打來，剛好是我把帶子放進機器那時候。\n" +
                "已經兩天沒回護理站電話了。"),
            new StoryDoc("pool.clear.d1b", StoryDocKind.Note, "",
                "調查筆記 · 實體物證核對\n" +
                "\n" +
                "1. 郵戳油墨屬國內北部山區支局，日期欄故意抹糊。\n" +
                "2. 老攝影機行家看過第 1 盒帶殼，確為 1965 年磁帶規格。\n" +
                "3. 地質機關回電無此單位，但我母親年輕時卻待在北部山裡。"),
            new StoryDoc("pool.clear.d2", StoryDocKind.Note, "",
                "療養院探視零記\n" +
                "\n" +
                "下午繞過去十五分鐘。媽看我進病房沒有叫名字，直接叫了一聲「爸」。\n" +
                "護理師小聲跟我說她最近常講起「山裡的觀測所」。\n" +
                "我問她爸當年做什麼工作，她只說負責看很多台小電視。"),
            new StoryDoc("pool.clear.d3", StoryDocKind.Comment, "",
                "沈以恆調查頻道 · 第 2 批補充片尾（留言截圖）\n" +
                "\n" +
                "　帕維爾說新聞 · 3 小時前\n" +
                "　　這次地圖好像跟上支影片不太一樣？　　　　讚 18\n" +
                "\n" +
                "　霧港夜貓 · 2 小時前\n" +
                "　　我看樓主根本自己剪了兩段混在一起吧　　　　讚 7\n" +
                "\n" +
                "　使用者 31907 · 1 小時前\n" +
                "　　補設測點編號怎麼跟上一輪的重複了　　　　　讚 0"),
            new StoryDoc("pool.clear.d4", StoryDocKind.Note, "",
                "聲紋比對備忘\n" +
                "\n" +
                "把第 1 卷 1965 年音軌和最新一卷的操作員聲音疊進音訊軟體。\n" +
                "不是聲音像。\n" +
                "連喉音換氣和齒音共振峰都完全重疊，像是同一天錄好的兩句話。"),
            new StoryDoc("pool.clear.leap", StoryDocKind.Report, "",
                "計畫時程對照備忘（殘頁）\n" +
                "\n" +
                "甲份檔寫：基準面計畫優先（1958），共振與同相繼之。\n" +
                "乙份檔卻記：同相校正早在 1959 年已展開測試。\n" +
                "兩份檔案同屬 [[塗黑:4]] 觀測所檔號，彼此年序互相矛盾。"),
        };

        static readonly List<StoryEntry> entries = new List<StoryEntry>
        {
            // Group: 第 1 盒 (box1 at 0, fixed1 at 1 preserved for StoryFlowPlayTests)
            new StoryEntry("box1", "第 1 盒", "外盒", "box1"),
            new StoryEntry("fixed1", "第 1 盒", "拆盒筆記", "fixed1"),
            new StoryEntry("box1.after", "第 1 盒", "外盒 · 再寄", "box1.after"),
            // Group: 帶子
            new StoryEntry("fixed2", "帶子", "操作員錄音 · 第 1 卷", "fixed2"),
            new StoryEntry("fixed3", "帶子", "靜止畫面 · 第 1 卷", "fixed3"),
            // Group: 紙袋
            new StoryEntry("env1.label", "紙袋", "帶子標籤", "env1.label"),
            new StoryEntry("env1.reports", "紙袋", "校正紀錄 K-7", "env1.reportA", "env1.reportB"),
            new StoryEntry("env1.clipping", "紙袋", "剪報", "env1.clipping"),
            // Group: 頻道
            new StoryEntry("comment1", "頻道", "頻道留言", "comment1"),
            // Group: 第 2 盒
            new StoryEntry("box2", "第 2 盒", "外盒", "box2"),
            new StoryEntry("box2.note", "第 2 盒", "拆盒筆記", "box2.note"),
            new StoryEntry("env2.transfer", "第 2 盒", "轉監紀錄", "env2.transfer"),
            new StoryEntry("env2.seismo", "第 2 盒", "共振觀測附表", "env2.seismo"),
            new StoryEntry("env2.roster", "第 2 盒", "值班表 · 1965", "env2.roster"),
            new StoryEntry("env2.still", "第 2 盒", "靜止畫面 · 第 6 卷", "env2.still"),
            new StoryEntry("env2.note", "第 2 盒", "筆記 · 舊帳", "env2.note"),
            // Group: 第 3 盒
            new StoryEntry("box3", "第 3 盒", "外盒", "box3"),
            new StoryEntry("env3.resonance", "第 3 盒", "共振試驗紀錄", "env3.resonance"),
            new StoryEntry("env3.holm", "第 3 盒", "J. Holm 紀錄", "env3.holmDeath", "env3.holmDuty"),
            new StoryEntry("env3.photo", "第 3 盒", "舊照片", "env3.photo"),
            new StoryEntry("env3.tape", "第 3 盒", "地震紙帶 · 第 9 卷", "env3.tape"),
            // Group: 第 4 盒
            new StoryEntry("box4", "第 4 盒", "外盒", "box4"),
            new StoryEntry("env4.drilling", "第 4 盒", "深井鑽探日誌 · 1957", "env4.drilling"),
            new StoryEntry("env4.reel13", "第 4 盒", "第 13 卷標籤", "env4.reel13"),
            new StoryEntry("env4.still", "第 4 盒", "靜止畫面 · 第 12 卷", "env4.still"),
            new StoryEntry("env4.stack", "第 4 盒", "疊加構成名單", "env4.stack"),
            new StoryEntry("ending.comment", "第 4 盒", "頻道留言 · 終卷", "ending.comment"),
            // Group: 零碎紀錄
            new StoryEntry("fall.first", "零碎紀錄", "沉降報告 · 補設", "fall.first"),
            new StoryEntry("fall.d2", "零碎紀錄", "深淵回收禁令", "fall.d2"),
            new StoryEntry("fall.d3", "零碎紀錄", "校正殘留統計", "fall.d3"),
            new StoryEntry("event.drag", "零碎紀錄", "操作員錄音 · 拖行", "event.drag"),
            new StoryEntry("event.breach", "零碎紀錄", "裂隙貫通紀錄", "event.breach"),
            new StoryEntry("pool.coop.wave", "零碎紀錄", "波形比對 · 17／17", "pool.coop.wave"),
            new StoryEntry("pool.caught.d1a", "零碎紀錄", "同意聯 · K-9", "pool.caught.d1a"),
            new StoryEntry("pool.caught.d1a.dup", "零碎紀錄", "重複筆記 · 同意聯", "pool.caught.d1a.dup"),
            new StoryEntry("pool.caught.d1b", "零碎紀錄", "人事摘要 · 1961", "pool.caught.d1b"),
            new StoryEntry("pool.caught.d1b.dup", "零碎紀錄", "重複筆記 · 1961 摘要", "pool.caught.d1b.dup"),
            new StoryEntry("pool.caught.d2", "零碎紀錄", "維生耗材領用單", "pool.caught.d2"),
            new StoryEntry("pool.caught.d2.dup", "零碎紀錄", "重複筆記 · 耗材單", "pool.caught.d2.dup"),
            new StoryEntry("pool.caught.d3", "零碎紀錄", "臨床觀察 · 雙呼吸", "pool.caught.d3"),
            new StoryEntry("pool.caught.d4", "零碎紀錄", "操作員錄音 · 私語", "pool.caught.d4"),
            new StoryEntry("pool.caught.leap", "零碎紀錄", "舊照片 · 鑽探隊", "pool.caught.leap"),
            new StoryEntry("pool.spike.d1a", "零碎紀錄", "規範 · 停留時限", "pool.spike.d1a"),
            new StoryEntry("pool.spike.d1a.dup", "零碎紀錄", "重複筆記 · 刺激規範", "pool.spike.d1a.dup"),
            new StoryEntry("pool.spike.d1b", "零碎紀錄", "遺留物 · 髮夾", "pool.spike.d1b"),
            new StoryEntry("pool.spike.d2", "零碎紀錄", "清冊 · 裂隙器材", "pool.spike.d2"),
            new StoryEntry("pool.spike.d3", "零碎紀錄", "配給紀錄 · 空檔", "pool.spike.d3"),
            new StoryEntry("pool.spike.d4", "零碎紀錄", "巡檢表 · 刺激裝置", "pool.spike.d4"),
            new StoryEntry("pool.clear.d1a", "零碎紀錄", "通話紀錄 · 21:03", "pool.clear.d1a"),
            new StoryEntry("pool.clear.d1a.dup", "零碎紀錄", "重複筆記 · 療養院", "pool.clear.d1a.dup"),
            new StoryEntry("pool.clear.d1b", "零碎紀錄", "調查筆記 · 物證", "pool.clear.d1b"),
            new StoryEntry("pool.clear.d2", "零碎紀錄", "探視零記 · 療養院", "pool.clear.d2"),
            new StoryEntry("pool.clear.d3", "零碎紀錄", "頻道留言 · 第 2 批", "pool.clear.d3"),
            new StoryEntry("pool.clear.d4", "零碎紀錄", "調查筆記 · 聲紋", "pool.clear.d4"),
            new StoryEntry("pool.clear.leap", "零碎紀錄", "殘頁 · 計畫時程", "pool.clear.leap"),
        };

        static readonly List<StoryPoolItem> pool = new List<StoryPoolItem>
        {
            new StoryPoolItem("pool.caught.d1a", "pool.caught.d1a.dup", StoryEndCause.Caught, 1),
            new StoryPoolItem("pool.caught.d1b", "pool.caught.d1b.dup", StoryEndCause.Caught, 1),
            new StoryPoolItem("pool.caught.d2", "pool.caught.d2.dup", StoryEndCause.Caught, 2),
            new StoryPoolItem("pool.caught.d3", null, StoryEndCause.Caught, 3),
            new StoryPoolItem("pool.caught.d4", null, StoryEndCause.Caught, 4),
            new StoryPoolItem("pool.caught.leap", null, StoryEndCause.Caught, 1, isLeapfrog: true),
            new StoryPoolItem("pool.spike.d1a", "pool.spike.d1a.dup", StoryEndCause.Spike, 1),
            new StoryPoolItem("pool.spike.d1b", null, StoryEndCause.Spike, 1),
            new StoryPoolItem("pool.spike.d2", null, StoryEndCause.Spike, 2),
            new StoryPoolItem("pool.spike.d3", null, StoryEndCause.Spike, 3),
            new StoryPoolItem("pool.spike.d4", null, StoryEndCause.Spike, 4),
            new StoryPoolItem("pool.clear.d1a", "pool.clear.d1a.dup", StoryEndCause.Cleared, 1),
            new StoryPoolItem("pool.clear.d1b", null, StoryEndCause.Cleared, 1),
            new StoryPoolItem("pool.clear.d2", null, StoryEndCause.Cleared, 2),
            new StoryPoolItem("pool.clear.d3", null, StoryEndCause.Cleared, 3),
            new StoryPoolItem("pool.clear.d4", null, StoryEndCause.Cleared, 4),
            new StoryPoolItem("pool.clear.leap", null, StoryEndCause.Cleared, 1, isLeapfrog: true),
        };

        public static IReadOnlyList<StoryDoc> Docs => docs;
        public static IReadOnlyList<StoryEntry> Entries => entries;
        public static IReadOnlyList<StoryPoolItem> Pool => pool;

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

        public static string FormatFallenSensors(StoryProgress progress)
        {
            if (progress == null || progress.TotalFalls <= 0)
            {
                return "無";
            }

            if (progress.FallenSensors == null || progress.FallenSensors.Count == 0)
            {
                return "共 " + progress.TotalFalls + " 名";
            }

            int show = progress.FallenSensors.Count < 8 ? progress.FallenSensors.Count : 8;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < show; i++)
            {
                if (i > 0) sb.Append("、");
                sb.Append(progress.FallenSensors[i]);
            }

            if (progress.TotalFalls > show)
            {
                sb.Append(" 等共 ").Append(progress.TotalFalls).Append(" 名");
            }

            return sb.ToString();
        }

        /// <summary>The body with run-time values filled in. Missing values leave tokens empty (or defaults).</summary>
        public static string Fill(string body, StoryProgress progress)
        {
            if (body == null)
            {
                return "";
            }

            StoryProgress p = progress ?? new StoryProgress();
            string S(string v) => v ?? "";
            int firstFall = p.FirstFallSensor > 0 ? p.FirstFallSensor : 17;

            return body
                .Replace(DateToken, S(p.Box1Date))
                .Replace(TimeToken, S(p.ClippingTime))
                .Replace("{第2盒日期}", S(p.Box2Date))
                .Replace("{第6卷年份}", S(p.Box2RecentYear))
                .Replace("{第2盒同步畫面}", S(p.Box2StillSource))
                .Replace("{第6卷時刻}", S(p.Box2StillTime))
                .Replace("{第3盒日期}", S(p.Box3Date))
                .Replace("{第3盒外層日期}", S(p.Box3TapeDate))
                .Replace("{第3盒峰值時刻}", S(p.Box3PeakTime))
                .Replace("{第3盒晚峰值時刻}", S(p.Box3LatePeakTime))
                .Replace("{第4盒日期}", S(p.Box4Date))
                .Replace("{第4盒外層日期}", S(p.Box4TapeDate))
                .Replace("{破關日期}", S(p.ClearDate))
                .Replace("{再寄日期}", S(p.Box1AfterDate))
                .Replace("{沉降測點名單}", FormatFallenSensors(p))
                .Replace("{最終魔王臉數}", p.FinalOniFaceCount.ToString())
                .Replace("{首次沉降編號}", firstFall.ToString());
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
