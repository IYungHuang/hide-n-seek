using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// Pure C# model of a player's tactical equipment backpack (4 quick slots + mission key pouch).
    /// </summary>
    public sealed class PlayerInventory
    {
        public const int SlotCount = 4;

        /// <summary>True once the player clears Floor 1 and obtains the tactical utility belt/backpack.</summary>
        public bool HasBackpack { get; set; } = false;

        /// <summary>Number of accessible slots: 1 (hands only) in Floor 1, 4 after unlocking backpack.</summary>
        public int UnlockedSlots => HasBackpack ? SlotCount : 1;

        public PickupType[] Slots { get; } = new PickupType[SlotCount];

        public int SelectedIndex { get; private set; } = 0;

        /// <summary>The currently active/selected slot item (backward compatible with 1-slot code).</summary>
        public PickupType Slot
        {
            get => (SelectedIndex >= 0 && SelectedIndex < SlotCount) ? Slots[SelectedIndex] : PickupType.None;
            set
            {
                if (SelectedIndex >= 0 && SelectedIndex < SlotCount)
                {
                    Slots[SelectedIndex] = value;
                }
            }
        }

        public bool HasItem => Slot != PickupType.None;

        public bool HasAnyItem => Array.Exists(Slots, s => s != PickupType.None);

        /// <summary>Special mission/key items that don't take up tactical combat slots.</summary>
        public HashSet<PickupType> KeyPouch { get; } = new HashSet<PickupType>();

        public bool HasKeyItem(PickupType type) => KeyPouch.Contains(type);

        public bool AddKeyItem(PickupType type)
        {
            if (type == PickupType.None) return false;
            return KeyPouch.Add(type);
        }

        public bool RemoveKeyItem(PickupType type)
        {
            return KeyPouch.Remove(type);
        }

        public bool SelectSlot(int index)
        {
            if (index < 0 || index >= UnlockedSlots)
            {
                return false;
            }
            SelectedIndex = index;
            return true;
        }

        public void NextSlot()
        {
            SelectedIndex = (SelectedIndex + 1) % UnlockedSlots;
        }

        public void PrevSlot()
        {
            SelectedIndex = (SelectedIndex - 1 + UnlockedSlots) % UnlockedSlots;
        }

        /// <summary>Equips into currently selected slot (replaces whatever was there).</summary>
        public bool TryEquip(PickupType item)
        {
            if (item == PickupType.None)
            {
                return false;
            }

            Slot = item;
            return true;
        }

        /// <summary>
        /// Attempts to add an item: fills current slot if empty, else fills first available empty slot within unlocked range.
        /// If all unlocked slots are full, returns false (caller can swap).
        /// </summary>
        public bool TryAutoStore(PickupType item, out int placedIndex)
        {
            placedIndex = -1;
            if (item == PickupType.None) return false;

            // 1. If currently selected slot is empty, put it in hands
            if (Slots[SelectedIndex] == PickupType.None)
            {
                Slots[SelectedIndex] = item;
                placedIndex = SelectedIndex;
                return true;
            }

            // 2. Look for any other empty slot within unlocked slots
            for (int i = 0; i < UnlockedSlots; i++)
            {
                if (Slots[i] == PickupType.None)
                {
                    Slots[i] = item;
                    placedIndex = i;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Swaps what two unlocked quick slots hold (reordering the belt between floors). The selection stays on its slot
        /// index, so the item in hands changes if one of the two is the selected slot.
        /// </summary>
        public bool SwapSlots(int a, int b)
        {
            if (a < 0 || b < 0 || a >= UnlockedSlots || b >= UnlockedSlots || a == b)
            {
                return false;
            }

            PickupType held = Slots[a];
            Slots[a] = Slots[b];
            Slots[b] = held;
            return true;
        }

        /// <summary>Index of the first unlocked slot holding <paramref name="item"/>, or -1.</summary>
        public int IndexOf(PickupType item)
        {
            for (int i = 0; i < UnlockedSlots; i++)
            {
                if (Slots[i] == item)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Takes <paramref name="item"/> out of the first unlocked slot holding it.</summary>
        public bool Consume(PickupType item)
        {
            int index = item == PickupType.None ? -1 : IndexOf(item);
            if (index < 0)
            {
                return false;
            }

            Slots[index] = PickupType.None;
            return true;
        }

        /// <summary>Swaps the item in the currently selected slot.</summary>
        public PickupType SwapCurrent(PickupType newItem)
        {
            PickupType old = Slot;
            Slot = newItem;
            return old;
        }

        /// <summary>Consumes the item in the currently selected slot.</summary>
        public PickupType Use()
        {
            PickupType used = Slot;
            Slot = PickupType.None;
            return used;
        }

        /// <summary>Everything the player carries is gone: the belt and the key pouch (a fall into the abyss).</summary>
        public void ClearAll() => Clear();

        public void Clear()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                Slots[i] = PickupType.None;
            }
            KeyPouch.Clear();
            SelectedIndex = 0;
        }
    }
}
