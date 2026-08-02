using UnityEngine;

namespace ProjectDungeons.RPG
{
    public enum ItemCategory
    {
        Weapon = 0,
        Armor = 1,
        Consumable = 2,
        Misc = 3
    }

    /// <summary>
    /// Base class for all item definitions (data assets). Runtime items are
    /// <see cref="ItemInstance"/>s, which pair a definition with a rolled
    /// quality and random modifiers — so one definition can produce many
    /// different loot drops.
    /// </summary>
    [CreateAssetMenu(fileName = "New Item", menuName = "Game/Items/Item")]
    public class ItemDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string itemId;
        public string itemName;
        public Sprite icon;
        public ItemCategory category;

        [Header("Economy")]
        [Tooltip("Base gold value before quality/modifier multipliers.")]
        public int baseValue = 10;
    }
}
