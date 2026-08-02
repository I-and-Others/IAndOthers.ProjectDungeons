using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// A concrete item in someone's possession: a definition plus a rolled
    /// quality and random modifiers. Generated procedurally by
    /// <see cref="ItemGenerator"/>.
    /// </summary>
    [Serializable]
    public class ItemInstance
    {
        public ItemDefinition definition;
        public ItemQuality quality = ItemQuality.Common;
        public List<StatModifier> modifiers = new List<StatModifier>();

        public string DisplayName
        {
            get
            {
                if (definition == null) return "?";
                return modifiers.Count > 0
                    ? $"{ItemQualityInfo.GetDisplayName(quality)} {definition.itemName}"
                    : definition.itemName;
            }
        }

        public Sprite Icon => definition != null ? definition.icon : null;

        /// <summary>Gold value including quality and modifier multipliers.</summary>
        public int GetValue()
        {
            if (definition == null) return 0;
            float modBonus = 1f + modifiers.Count * 0.15f;
            return Mathf.Max(1, Mathf.RoundToInt(definition.baseValue * ItemQualityInfo.GetValueMultiplier(quality) * modBonus));
        }

        /// <summary>Gold the player receives when selling this item.</summary>
        public int GetSellValue() => Mathf.Max(1, Mathf.RoundToInt(GetValue() * ItemQualityInfo.SellFraction));

        /// <summary>True if this item can be equipped into a slot (weapon/armor).</summary>
        public bool IsEquipment => definition is WeaponData || definition is ArmorData;

        /// <summary>The slot this item fits, if it is equipment.</summary>
        public ItemSlot? GetEquipmentSlot()
        {
            if (definition is WeaponData weapon) return weapon.slot;
            if (definition is ArmorData armor) return armor.slot;
            return null;
        }
    }
}
