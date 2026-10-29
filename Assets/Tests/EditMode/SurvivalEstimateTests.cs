using System.IO;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;

namespace HideNSeek.Tests
{
    /// <summary>How many hits a player lasts under today's damage numbers. A reference only; it never drives tuning.</summary>
    public class SurvivalEstimateTests
    {
        [Test]
        public void HitsToDeathRoundsUp()
        {
            Assert.AreEqual(4, SurvivalEstimate.HitsToDeath(100, 30));
            Assert.AreEqual(4, SurvivalEstimate.HitsToDeath(100, 25));
            Assert.AreEqual(1, SurvivalEstimate.HitsToDeath(100, 100));
        }

        [Test]
        public void HitsToCriticalStopsAtAQuarter()
        {
            Assert.AreEqual(3, SurvivalEstimate.HitsToCritical(100, 30), "70, 40, 10");
            Assert.AreEqual(3, SurvivalEstimate.HitsToCritical(100, 25), "75, 50, 25 is critical");
        }

        [Test]
        public void ZeroDamageNeverDies()
        {
            Assert.AreEqual(int.MaxValue, SurvivalEstimate.HitsToDeath(100, 0));
            Assert.AreEqual(int.MaxValue, SurvivalEstimate.HitsToCritical(100, 0));
        }

        [Test]
        public void DamageRangeFollowsTheTier()
        {
            DamageTuning tuning = new DamageTuning();
            (int min, int max) tackle = SurvivalEstimate.Damage(DamageTier.Tackle, tuning.ReferenceMomentum, tuning);
            Assert.AreEqual(tuning.TackleMin, tackle.min);
            Assert.AreEqual(tuning.TackleMax, tackle.max);
            Assert.GreaterOrEqual(tackle.min, 35);
            Assert.LessOrEqual(tackle.max, 45);

            (int min, int max) light = SurvivalEstimate.Damage(DamageTier.Tackle, tuning.ReferenceMomentum * 0.5f, tuning);
            Assert.AreEqual(tuning.TackleMin, light.min);
            Assert.Less(light.max, tackle.max, "a lighter oni lands in the lower part of the tier");
        }

        [Test]
        [Explicit("Writes Logs/survival-estimate.md; run by name with -testFilter SurvivalEstimateReport")]
        public void SurvivalEstimateReport()
        {
            DamageTuning tuning = new DamageTuning();
            const int maxHp = Vitality.DefaultMax;
            const int spikePerTick = 15;
            (string name, BodySpec body, float chase)[] onis =
            {
                ("標準鬼", BodySpec.Oni(), 4.59f),
                ("重型（破門者）", BodySpec.Breaker(), 4.15f),
                ("輕型（潛行者）", BodySpec.Stalker(), 4.85f),
            };
            SurvivalScenario[] scenarios =
            {
                new SurvivalScenario { Name = "只被擦到", Tier = DamageTier.Graze },
                new SurvivalScenario { Name = "被抓後掙脫（抓握本身一次擦傷）", Tier = DamageTier.Graze },
                new SurvivalScenario { Name = "拖行後被甩出", Tier = DamageTier.Hit },
                new SurvivalScenario { Name = "掙扎失敗被撲倒", Tier = DamageTier.Tackle },
                new SurvivalScenario { Name = "被撲倒並撞牆", Tier = DamageTier.Slam },
                new SurvivalScenario { Name = "地刺（每跳 " + spikePerTick + "）", Tier = DamageTier.Fixed, SpikeTicksPerContact = 1 },
            };

            StringBuilder md = new StringBuilder();
            md.AppendLine("# 存活估算（參考用，不用來調整數值）");
            md.AppendLine();
            md.AppendLine("以目前的傷害數值（`DamageTuning`、地刺每跳 " + spikePerTick + "）推算，血量 " + maxHp + "，瀕危為 " + (maxHp / 4) + " 以下。");
            md.AppendLine("傷害範圍：下限是動量為 0 的輕觸，上限是該鬼的追擊動量（質量 × 追擊速度，超過 " + tuning.ReferenceMomentum + " 取頂）。撲倒前的抓握擦傷未另計。");
            md.AppendLine("「打到瀕危／死亡」以傷害上限（最壞情況）計算。");
            md.AppendLine();

            foreach ((string name, BodySpec body, float chase) oni in onis)
            {
                float momentum = oni.body.Mass * oni.chase;
                md.AppendLine("## " + oni.name + "（動量 " + momentum.ToString("0") + "）");
                md.AppendLine();
                md.AppendLine("| 情境 | 傷害範圍 | 打到瀕危 | 打到死亡 | 每 20 秒一次 | 每 40 秒一次 | 每 60 秒一次 |");
                md.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
                foreach (SurvivalScenario scenario in scenarios)
                {
                    int min;
                    int max;
                    if (scenario.Tier == DamageTier.Fixed)
                    {
                        min = max = spikePerTick * scenario.SpikeTicksPerContact;
                    }
                    else
                    {
                        (int lo, int hi) range = SurvivalEstimate.Damage(scenario.Tier, momentum, tuning);
                        min = range.lo;
                        max = range.hi;
                    }

                    int toCritical = SurvivalEstimate.HitsToCritical(maxHp, max);
                    int toDeath = SurvivalEstimate.HitsToDeath(maxHp, max);
                    md.AppendLine("| " + scenario.Name + " | " + min + "–" + max + " | " + Hits(toCritical) + " | " + Hits(toDeath) +
                        " | " + Seconds(toDeath, 20) + " | " + Seconds(toDeath, 40) + " | " + Seconds(toDeath, 60) + " |");
                }

                md.AppendLine();
            }

            md.AppendLine("## 說明");
            md.AppendLine();
            md.AppendLine("這張表只回答「照現在的數字，一個玩家大概能挨幾下、撐多久」，是核對設計意圖用的參考，不是調整目標；");
            md.AppendLine("時間欄假設每隔 N 秒就被打一次、全程不治療，也沒有連擊或隊友救援。實際強度仍以試玩的每層數據（`playtest-metrics.csv`）為準。");

            string folder = Path.Combine(Application.dataPath, "..", "Logs");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "survival-estimate.md");
            File.WriteAllText(path, md.ToString());
            Assert.IsTrue(File.Exists(path));
        }

        private static string Hits(int hits) => hits == int.MaxValue ? "—" : hits + " 下";

        private static string Seconds(int hits, int every) => hits == int.MaxValue ? "—" : hits * every + " 秒";
    }
}
