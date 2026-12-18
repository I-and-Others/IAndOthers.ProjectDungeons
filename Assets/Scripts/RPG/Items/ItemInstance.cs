using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// A concrete item in someone's possession: a definition plus a rolled
    /// rarity quality, Forge upgrade level (+0..+5), and stat modifiers.
    /// </summary>
    [Serializable]
    public class ItemInstance
    {
        public ItemDefinition definition;
        public ItemQuality quality = ItemQuality.Common;
        public int upgradeLevel = 0; // +0..+5 Blacksmith Forge upgrades
        public List<StatModifier> modifiers = new List<StatModifier>();

        public string DisplayName
        {
            get
            {
                if (definition == null) return "?";
                string core = quality != ItemQuality.Common || modifiers.Count > 0
                    ? $"{ItemQualityInfo.GetDisplayName(quality)} {definition.itemName}"
                    : definition.itemName;
                return upgradeLevel > 0 ? $"{core} +{upgradeLevel}" : core;
            }
        }

        public Sprite Icon => definition != null ? definition.icon : null;

        /// <summary>Human-readable core item stat summary (base damage/armor/heal + forge bonus).</summary>
        public string GetBaseStatSummary()
        {
            if (definition is WeaponData w)
            {
                if (w.baseDamage <= 0)
                    return upgradeLevel > 0 ? $"Off-Hand Shield • PHY +{upgradeLevel * 4}" : "Off-Hand Shield";
                return $"DMG {w.baseDamage + upgradeLevel * 3} ({w.scalingAttribute})";
            }
            if (definition is ArmorData a)
            {
                var parts = new List<string>();
                if (a.physicalArmor > 0) parts.Add($"PHY +{a.physicalArmor + upgradeLevel * 4}");
                if (a.magicArmor > 0) parts.Add($"MAG +{a.magicArmor + upgradeLevel * 4}");
                return string.Join(" / ", parts);
            }
            if (definition is ConsumableData c)
            {
                if (c.kind == ConsumableKind.CureStatuses) return "Cures Poison, Burn & Shock";
                if (c.kind == ConsumableKind.ActionPoint) return $"Restores +{c.power} Action Points";
                return $"Restores +{c.power} HP";
            }
            if (definition is ScrollData s && s.skillToTeach != null)
                return $"Teaches {s.skillToTeach.skillName}";
            return "";
        }

        /// <summary>Gold value including rarity, modifiers, and Forge upgrade level.</summary>
        public int GetValue()
        {
            if (definition == null) return 0;
            float modBonus = 1f + modifiers.Count * 0.15f + upgradeLevel * 0.25f;
            return Mathf.Max(1, Mathf.RoundToInt(definition.baseValue * ItemQualityInfo.GetValueMultiplier(quality) * modBonus));
        }

        public int GetForgeUpgradeCost() => 30 + upgradeLevel * 25 + (int)quality * 15;

        public int GetReforgeCost()
        {
            switch (quality)
            {
                case ItemQuality.Common: return 55;
                case ItemQuality.Rare: return 95;
                case ItemQuality.Epic: return 155;
                default: return 0; // already Legendary
            }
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
