using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>Armor piece definition. Grants flat armor pools, plus rolled random modifiers.</summary>
    [CreateAssetMenu(fileName = "New Armor", menuName = "Game/Items/Armor")]
    public class ArmorData : ItemDefinition
    {
        [Header("Armor")]
        public ItemSlot slot = ItemSlot.Chest;
        public int physicalArmor = 5;
        public int magicArmor = 5;

        private void Reset()
        {
            category = ItemCategory.Armor;
        }
    }
}
