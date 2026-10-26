namespace HideNSeek.Core
{
    /// <summary>
    /// Pure C# model of a player's tactical equipment inventory (1 slot).
    /// </summary>
    public sealed class PlayerInventory
    {
        public PickupType Slot { get; private set; } = PickupType.None;

        public bool HasItem => Slot != PickupType.None;

        public bool TryEquip(PickupType item)
        {
            if (item == PickupType.None)
            {
                return false;
            }

            Slot = item;
            return true;
        }

        public PickupType Use()
        {
            PickupType used = Slot;
            Slot = PickupType.None;
            return used;
        }

        public void Clear()
        {
            Slot = PickupType.None;
        }
    }
}
