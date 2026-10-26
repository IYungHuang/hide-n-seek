using System.Collections.Generic;

namespace HideNSeek.Core
{
    public static class CardPool
    {
        public static readonly IReadOnlyList<CardDefinition> AllCards = new List<CardDefinition>
        {
            new CardDefinition(
                "AdrenalineReserves",
                "腎上腺儲備",
                "體力回復速度提升 25%",
                CardEffectKind.StatMultiplier,
                StatId.StaminaRegen,
                1.25f
            ),
            new CardDefinition(
                "SoftSoles",
                "靜音鞋底",
                "移動速度提升 8%，步伐更輕盈",
                CardEffectKind.StatMultiplier,
                StatId.MoveSpeed,
                1.08f
            ),
            new CardDefinition(
                "NimbleFootwork",
                "靈巧身法",
                "地刺安全停留時間增加 1.5 秒",
                CardEffectKind.SpikeSafeBonus,
                bonusValue: 1.5f
            ),
            new CardDefinition(
                "FirstAidPouch",
                "隨身急救包",
                "抵達每一新樓層時，自動清除 1 層傷勢",
                CardEffectKind.CleanseInjuryOnFloorStart
            ),
            new CardDefinition(
                "GreasedHinges",
                "鉸鏈潤滑油",
                "推開門扉更滑順，大幅降低推門噪音",
                CardEffectKind.QuietDoor
            ),
            new CardDefinition(
                "EmergencyRations",
                "應急口糧",
                "靜止站立時體力回復速度翻倍 (+100%)",
                CardEffectKind.StationaryRegenDouble
            ),
            new CardDefinition(
                "AthleticGait",
                "長跑健將",
                "整體移動速度提升 15%",
                CardEffectKind.StatMultiplier,
                StatId.MoveSpeed,
                1.15f
            ),
            new CardDefinition(
                "SecondWind",
                "第二呼吸",
                "體力充沛！體力回復速度大幅提升 40%",
                CardEffectKind.StatMultiplier,
                StatId.StaminaRegen,
                1.40f
            ),
            new CardDefinition(
                "ExitRadar",
                "終點雷達",
                "出發前俯瞰地圖標註逃脫出口位置",
                CardEffectKind.MapRevealExit
            ),
            new CardDefinition(
                "SupplySensor",
                "物資探測儀",
                "出發前俯瞰地圖標註全場戰術物資位置",
                CardEffectKind.MapRevealPickups
            ),
            new CardDefinition(
                "ThermalScanner",
                "熱源感應器",
                "出發前俯瞰地圖捕捉魔王的起始位置與方位",
                CardEffectKind.MapRevealOnis
            ),
            new CardDefinition(
                "HazardBlueprint",
                "陷阱藍圖",
                "出發前俯瞰地圖高亮標註所有地刺危險房間",
                CardEffectKind.MapRevealHazards
            )
        };

        public static CardDefinition Find(string id)
        {
            for (int i = 0; i < AllCards.Count; i++)
            {
                if (AllCards[i].Id == id)
                {
                    return AllCards[i];
                }
            }

            return null;
        }
    }
}
