using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// A skill scroll: using it (in the town camp) teaches the character the
    /// referenced skill. Drops from journeys and occasionally sold at market.
    /// </summary>
    [CreateAssetMenu(fileName = "New Scroll", menuName = "Game/Items/Scroll")]
    public class ScrollData : ItemDefinition
    {
        [Header("Scroll")]
        [Tooltip("Skill taught when the scroll is used.")]
        public SkillDefinition skillToTeach;

        private void Reset()
        {
            category = ItemCategory.Misc;
        }
    }
}
