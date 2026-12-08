namespace HideNSeek.Core
{
    public enum PickupType
    {
        None = 0,
        MedicalInjector = 1,
        AdrenalineShot = 2,
        DecoyBeacon = 3,
        LockpickKit = 4,
        DoorJammer = 5,
        SmokeGrenade = 6,
        TacticalFlashlight = 7,
        BlueKeycard = 8,
        RedKeycard = 9,
        ManualCrank = 10,
        FuseCell = 11,
        Crowbar = 12,
        BreachGel = 13,
        LayoutScanner = 14
    }

    /// <summary>What an item does when its holder is grabbed. Data only: the struggle never switches on item type.</summary>
    public enum CaptureItemEffect
    {
        None,
        BreakGrip
    }

    public static class TacticalItemInfo
    {
        public static CaptureItemEffect CaptureEffect(PickupType type)
        {
            return type == PickupType.TacticalFlashlight || type == PickupType.SmokeGrenade
                ? CaptureItemEffect.BreakGrip
                : CaptureItemEffect.None;
        }

        /// <summary>Items that work on a cracked wall (D-082) and only appear on floors that move.</summary>
        public static bool IsCrackTool(PickupType type)
        {
            return type == PickupType.Crowbar || type == PickupType.BreachGel;
        }

        /// <summary>Floor 6+ reconnaissance scanner showing the true 45-degree layout until the next reconfiguration (B-029 Plan 4).</summary>
        public static bool IsLayoutScanner(PickupType type) => type == PickupType.LayoutScanner;

        public static bool IsKeyItem(PickupType type)
        {
            return type == PickupType.BlueKeycard ||
                   type == PickupType.RedKeycard ||
                   type == PickupType.ManualCrank ||
                   type == PickupType.FuseCell;
        }

        public static string GetName(PickupType type)
        {
            switch (type)
            {
                case PickupType.MedicalInjector:
                    return "急救針劑";
                case PickupType.AdrenalineShot:
                    return "腎上腺素";
                case PickupType.DecoyBeacon:
                    return "金屬噪聲罐";
                case PickupType.LockpickKit:
                    return "開鎖工具包";
                case PickupType.DoorJammer:
                    return "戰術門阻器";
                case PickupType.SmokeGrenade:
                    return "滅火煙霧彈";
                case PickupType.TacticalFlashlight:
                    return "老舊強光手電筒";
                case PickupType.BlueKeycard:
                    return "藍色門禁卡";
                case PickupType.RedKeycard:
                    return "紅色門禁卡";
                case PickupType.ManualCrank:
                    return "手動齒輪曲柄";
                case PickupType.FuseCell:
                    return "高壓保險絲";
                case PickupType.Crowbar:
                    return "撬棍";
                case PickupType.BreachGel:
                    return "破牆凝膠";
                case PickupType.LayoutScanner:
                    return "配置圖掃描器";
                default:
                    return "無道具";
            }
        }

        public static string GetDescription(PickupType type) => GetDescription(type, "[F]", "[E]");

        public static string GetDescription(PickupType type, string useKey, string interactKey)
        {
            switch (type)
            {
                case PickupType.MedicalInjector:
                    return $"按 {useKey} 使用：清除所有傷勢，並恢復 1 點生命值與 50 體力";
                case PickupType.AdrenalineShot:
                    return $"按 {useKey} 使用：8 秒內移動速度 +25% 且體力快速回復";
                case PickupType.DecoyBeacon:
                    return $"按住 {useKey} 舉手瞄準，放開丟出金屬罐（輕按直接丟），碰撞聲東擊西引誘魔王轉向";
                case PickupType.LockpickKit:
                    return "被動生效：開鎖速度提升 2.5 倍且不消耗髮夾";
                case PickupType.DoorJammer:
                    return $"對關閉的門按住 {interactKey}（或按 {useKey}）安裝卡死，魔王需猛砸 3 下才能破門";
                case PickupType.SmokeGrenade:
                    return $"按住 {useKey} 舉手瞄準，放開丟出（輕按直接丟），落地噴煙遮蔽魔王視線；被抓住時按 {useKey} 腳邊爆開掙脫";
                case PickupType.TacticalFlashlight:
                    return $"輕按 {useKey} 開關燈，長按 {useKey} 強光閃（耗一格電）晃暈看著燈的魔王；開燈時魔王看得到光斑";
                case PickupType.BlueKeycard:
                    return $"1 級安防權限，靠近氣壓防爆門按 {interactKey} 自動解鎖刷卡槽";
                case PickupType.RedKeycard:
                    return $"2 級最高權限，靠近隔離艙門按 {interactKey} 解鎖防爆門";
                case PickupType.ManualCrank:
                    return $"靠近金屬格柵門齒輪箱按 {interactKey} 插入，手動升起格柵通道";
                case PickupType.FuseCell:
                    return $"靠近燒毀的配電箱按 {interactKey} 更換，恢復電動氣密門供電";
                case PickupType.Crowbar:
                    return $"對準裂牆按住 {interactKey} 撬動，三下撬開，比踢牆快也安靜；不會消耗";
                case PickupType.BreachGel:
                    return $"對準裂牆按 {useKey} 貼上，3 秒後爆開（聲音很大且會傷及附近的人，貼上後先退開）";
                case PickupType.LayoutScanner:
                    return $"按 {useKey} 掃描目前樓層真實配置（45 度全圖，再按 {useKey} 或 Esc 關閉；可跨層攜帶，每次重組後需重新掃描）";
                default:
                    return "";
            }
        }
    }
}
