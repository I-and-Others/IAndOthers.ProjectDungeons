using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>Rarity tier of an item. Drives modifier count/strength, value and UI color.</summary>
    public enum ItemQuality
    {
        Common = 0,
        Rare = 1,
        Epic = 2,
        Legendary = 3
    }

    /// <summary>Static helpers for quality tiers.</summary>
    public static class ItemQualityInfo
    {
        public static string GetDisplayName(ItemQuality quality)
        {
            switch (quality)
            {
                case ItemQuality.Common: return "Common";
                case ItemQuality.Rare: return "Rare";
                case ItemQuality.Epic: return "Epic";
                case ItemQuality.Legendary: return "Legendary";
                default: return "Common";
            }
        }

        public static Color GetColor(ItemQuality quality)
        {
            switch (quality)
            {
                case ItemQuality.Common: return new Color(0.75f, 0.75f, 0.75f);   // gray
                case ItemQuality.Rare: return new Color(0.25f, 0.55f, 1f);       // blue
                case ItemQuality.Epic: return new Color(0.7f, 0.35f, 0.95f);     // purple
                case ItemQuality.Legendary: return new Color(1f, 0.65f, 0.1f);   // orange/gold
                default: return Color.white;
            }
        }

        /// <summary>How many random modifiers an item of this quality rolls.</summary>
        public static int GetModifierCount(ItemQuality quality) => (int)quality;

        /// <summary>Multiplier applied to rolled modifier strength.</summary>
        public static float GetModifierPower(ItemQuality quality) => 1f + (int)quality * 0.5f;

        /// <summary>Value multiplier for buying/selling (market, Phase 4).</summary>
        public static float GetValueMultiplier(ItemQuality quality) => 1f + (int)quality * 0.4f;

        /// <summary>Sell price is this fraction of the item's value.</summary>
        public const float SellFraction = 0.5f;
    }
}
