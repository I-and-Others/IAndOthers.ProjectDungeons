using System;
using System.Collections.Generic;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// A character's equipped gear: two weapon slots and a three-piece armor
    /// set. Stats-only — nothing is rendered on the 3D model.
    /// </summary>
    [Serializable]
    public class Equipment
    {
        public ItemInstance mainHand;
        public ItemInstance offHand;
        public ItemInstance head;
        public ItemInstance chest;
        public ItemInstance feet;

        public ItemInstance GetItem(ItemSlot slot)
        {
            switch (slot)
            {
                case ItemSlot.MainHand: return mainHand;
                case ItemSlot.OffHand: return offHand;
                case ItemSlot.Head: return head;
                case ItemSlot.Chest: return chest;
                case ItemSlot.Feet: return feet;
                default: return null;
            }
        }

        /// <summary>
        /// Equips an item into its slot (moves it out of the inventory).
        /// Returns the previously equipped item (to put back into the inventory),
        /// or null if the slot was empty.
        /// </summary>
        public ItemInstance Equip(ItemInstance item, Inventory inventory)
        {
            if (item == null || item.definition == null) return null;

            ItemSlot? slot = item.GetEquipmentSlot();
            if (slot == null) return null; // not equipment

            ItemInstance previous = GetItem(slot.Value);
            SetItem(slot.Value, item);

            if (inventory != null)
            {
                inventory.RemoveItem(item);
                if (previous != null) inventory.AddItem(previous);
            }
            return previous;
        }

        /// <summary>Unequips the item in the given slot into the inventory.</summary>
        public ItemInstance Unequip(ItemSlot slot, Inventory inventory)
        {
            ItemInstance item = GetItem(slot);
            if (item == null) return null;

            SetItem(slot, null);
            if (inventory != null) inventory.AddItem(item);
            return item;
        }

        /// <summary>Equips an item without inventory bookkeeping (used for starting gear / setup).</summary>
        public void EquipDirect(ItemInstance item)
        {
            ItemSlot? slot = item?.GetEquipmentSlot();
            if (slot == null) return;
            SetItem(slot.Value, item);
        }

        /// <summary>
        /// All stat modifiers granted by the currently equipped gear:
        /// rolled modifiers from every piece plus the base armor values of
        /// armor pieces. Applied to CharacterStats (see Character.RefreshStatsFromEquipment).
        /// </summary>
        public List<StatModifier> GetAllModifiers()
        {
            var result = new List<StatModifier>();

            foreach (ItemSlot slot in Enum.GetValues(typeof(ItemSlot)))
            {
                ItemInstance item = GetItem(slot);
                if (item == null) continue;

                if (item.definition is ArmorData armor)
                {
                    if (armor.physicalArmor > 0)
                        result.Add(new StatModifier(StatType.PhysicalArmor, armor.physicalArmor + item.upgradeLevel * 4));
                    if (armor.magicArmor > 0)
                        result.Add(new StatModifier(StatType.MagicArmor, armor.magicArmor + item.upgradeLevel * 4));
                }

                if (item.modifiers != null)
                    result.AddRange(item.modifiers);
            }

            return result;
        }

        /// <summary>The weapon in the main hand (or off-hand if empty), or null.</summary>
        public WeaponData GetPrimaryWeapon()
        {
            if (mainHand != null && mainHand.definition is WeaponData w1) return w1;
            if (offHand != null && offHand.definition is WeaponData w2) return w2;
            return null;
        }

        private void SetItem(ItemSlot slot, ItemInstance item)
        {
            switch (slot)
            {
                case ItemSlot.MainHand: mainHand = item; break;
                case ItemSlot.OffHand: offHand = item; break;
                case ItemSlot.Head: head = item; break;
                case ItemSlot.Chest: chest = item; break;
                case ItemSlot.Feet: feet = item; break;
            }
        }
    }
}
