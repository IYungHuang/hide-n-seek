namespace HideNSeek.Core
{
    public enum PickupType
    {
        None = 0,
        MedicalInjector = 1,
        AdrenalineShot = 2,
        DecoyBeacon = 3
    }

    public static class TacticalItemInfo
    {
        public static string GetName(PickupType type)
        {
            switch (type)
            {
                case PickupType.MedicalInjector:
                    return "急救針劑";
                case PickupType.AdrenalineShot:
                    return "腎上腺素";
                case PickupType.DecoyBeacon:
                    return "誘餌信標";
                default:
                    return "無道具";
            }
        }

        public static string GetDescription(PickupType type)
        {
            switch (type)
            {
                case PickupType.MedicalInjector:
                    return "清除所有傷勢，並恢復 1 點生命值與 50 體力";
                case PickupType.AdrenalineShot:
                    return "8 秒內移動速度 +25% 且體力快速回復";
                case PickupType.DecoyBeacon:
                    return "部署聲東擊西信標，發出巨響將全場魔王吸引至此";
                default:
                    return "";
            }
        }
    }
}
