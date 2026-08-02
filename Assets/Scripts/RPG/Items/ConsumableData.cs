using UnityEngine;
using System.Collections.Generic;

namespace ProjectDungeons.RPG
{
    public enum ConsumableKind
    {
        Health = 0,     // restores health
        Armor = 1,      // restores physical+magic armor
        ActionPoint = 2,// restores action points
        CureStatuses = 3// cures listed statuses
    }

    /// <summary>Consumable (potion/scroll) definition. Usage is wired in combat v2 / town UI.</summary>
    [CreateAssetMenu(fileName = "New Consumable", menuName = "Game/Items/Consumable")]
    public class ConsumableData : ItemDefinition
    {
        [Header("Consumable")]
        public ConsumableKind kind = ConsumableKind.Health;
        [Tooltip("Amount restored (health/armor/AP depending on kind).")]
        public int power = 20;
        [Tooltip("Statuses cured when kind == CureStatuses.")]
        public List<StatusEffect> cures = new List<StatusEffect>();
        public bool usableInCombat = true;

        private void Reset()
        {
            category = ItemCategory.Consumable;
        }
    }
}
