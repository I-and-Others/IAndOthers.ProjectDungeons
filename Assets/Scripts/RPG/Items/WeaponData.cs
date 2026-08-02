using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>Weapon definition. Damage/scaling are consumed by the combat system (Phase 2).</summary>
    [CreateAssetMenu(fileName = "New Weapon", menuName = "Game/Items/Weapon")]
    public class WeaponData : ItemDefinition
    {
        [Header("Weapon")]
        public ItemSlot slot = ItemSlot.MainHand;
        [Tooltip("Base damage before attribute scaling.")]
        public int baseDamage = 8;
        [Tooltip("Attribute that scales this weapon's damage (Strength/Finesse/Intelligence).")]
        public AttributeType scalingAttribute = AttributeType.Strength;
        [Tooltip("Damage element (Physical hits physical armor; elements hit magic armor).")]
        public SkillElement element = SkillElement.Physical;

        private void Reset()
        {
            category = ItemCategory.Weapon;
        }
    }
}
