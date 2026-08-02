using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Procedural item generation: rolls a quality from a weighted table, then
    /// rolls random stat modifiers from category-appropriate pools. Modifier
    /// count and strength scale with quality.
    /// </summary>
    public static class ItemGenerator
    {
        // Quality roll weights (percent)
        private static readonly (ItemQuality quality, int weight)[] QualityTable =
        {
            (ItemQuality.Common, 60),
            (ItemQuality.Rare, 25),
            (ItemQuality.Epic, 12),
            (ItemQuality.Legendary, 3)
        };

        private static readonly StatModifier[] WeaponModifierPool =
        {
            new StatModifier(StatType.Strength, 1),
            new StatModifier(StatType.Finesse, 1),
            new StatModifier(StatType.Intelligence, 1),
            new StatModifier(StatType.Wits, 1),
            new StatModifier(StatType.DamagePercent, 0, 0.05f),
            new StatModifier(StatType.CritChance, 2),
            new StatModifier(StatType.Initiative, 1)
        };

        private static readonly StatModifier[] ArmorModifierPool =
        {
            new StatModifier(StatType.Constitution, 1),
            new StatModifier(StatType.Memory, 1),
            new StatModifier(StatType.PhysicalArmor, 3),
            new StatModifier(StatType.MagicArmor, 3),
            new StatModifier(StatType.MaxVitality, 8)
        };

        public static ItemQuality RollQuality(System.Random rng)
        {
            int total = 0;
            foreach (var entry in QualityTable) total += entry.weight;

            int roll = rng.Next(total);
            foreach (var entry in QualityTable)
            {
                if (roll < entry.weight) return entry.quality;
                roll -= entry.weight;
            }
            return ItemQuality.Common;
        }

        /// <summary>
        /// Generates a full item instance from a definition: rolls quality,
        /// then (for equipment) rolls random modifiers scaled by quality.
        /// Consumables never get modifiers.
        /// </summary>
        public static ItemInstance Generate(ItemDefinition definition, System.Random rng)
        {
            if (definition == null) return null;

            var instance = new ItemInstance
            {
                definition = definition,
                quality = definition.category == ItemCategory.Consumable ? ItemQuality.Common : RollQuality(rng)
            };

            if (definition is WeaponData weapon)
                RollModifiers(instance, WeaponModifierPool, rng, weapon.slot);
            else if (definition is ArmorData armor)
                RollModifiers(instance, ArmorModifierPool, rng, armor.slot);

            return instance;
        }

        private static void RollModifiers(ItemInstance instance, StatModifier[] pool, System.Random rng, ItemSlot slot)
        {
            int count = ItemQualityInfo.GetModifierCount(instance.quality);
            float power = ItemQualityInfo.GetModifierPower(instance.quality);

            var candidates = new List<StatModifier>(pool);

            for (int i = 0; i < count && candidates.Count > 0; i++)
            {
                int index = rng.Next(candidates.Count);
                StatModifier mod = candidates[index];
                candidates.RemoveAt(index);

                // Scale flat/percent values by quality power (rounded)
                if (mod.percent != 0f)
                    mod.percent = Mathf.Round(mod.percent * power * 100f) / 100f;
                else
                    mod.flat = Mathf.Max(1, Mathf.RoundToInt(mod.flat * power));

                instance.modifiers.Add(mod);
            }
        }
    }
}
