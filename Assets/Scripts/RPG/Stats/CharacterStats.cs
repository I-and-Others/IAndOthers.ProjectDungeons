using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// DOS2-inspired character stat block: the six attributes plus derived
    /// stats (Vitality, armor, initiative, crit, AP, skill slots) and a
    /// simplified XP/leveling curve. Gear and buffs add <see cref="StatModifier"/>s.
    ///
    /// Formulas (simplified from Divinity: Original Sin 2):
    ///   MaxVitality      = 7 + 8 * Constitution + 8 * (Level - 1)
    ///   Initiative       = 10 + Wits
    ///   CritChance       = Wits * 1%
    ///   DamageMultiplier = 1 + 5% * scalingAttribute (+ gear % damage)
    ///   MaxActionPoints  = 4 (+ gear)
    ///   MaxEquippedSkills= 3 + Memory / 8 (hard cap 5)
    ///   XP(level)        = 100 * level^1.5; level-up grants 2 attribute points
    /// </summary>
    [Serializable]
    public class CharacterStats
    {
        public const int BaseActionPoints = 4;
        public const int BaseEquippedSkillSlots = 3;
        public const int MaxEquippedSkillSlots = 5;
        public const int AttributePointsPerLevel = 2;

        [SerializeField] private int[] attributes = new int[6];
        [SerializeField] private int level = 1;
        [SerializeField] private int experience;
        [SerializeField] private int attributePoints;
        [SerializeField] private List<StatModifier> modifiers = new List<StatModifier>();

        /// <summary>Fired with the new level whenever the character levels up.</summary>
        public event Action<int> OnLevelUp;
        public event Action OnExperienceChanged;
        public event Action OnModifiersChanged;

        #region Basic Accessors

        public int Level => level;
        public int Experience => experience;
        public int AttributePoints => attributePoints;

        /// <summary>XP required to go from the given level to the next.</summary>
        public static int XpRequiredForLevel(int currentLevel)
        {
            return Mathf.RoundToInt(100f * Mathf.Pow(Mathf.Max(1, currentLevel), 1.5f));
        }

        public int XpToNextLevel => XpRequiredForLevel(level);

        public void SetBaseAttribute(AttributeType type, int value)
        {
            attributes[(int)type] = Mathf.Max(0, value);
        }

        public int GetBaseAttribute(AttributeType type)
        {
            return attributes[(int)type];
        }

        /// <summary>Base attribute plus any flat gear/buff bonuses.</summary>
        public int GetAttribute(AttributeType type)
        {
            return GetBaseAttribute(type) + GetFlat((StatType)(int)type);
        }

        public void SetLevel(int newLevel)
        {
            level = Mathf.Max(1, newLevel);
        }

        /// <summary>Restores unspent attribute points (state restore).</summary>
        public void SetUnspentAttributePoints(int value)
        {
            attributePoints = Mathf.Max(0, value);
        }

        public void SetExperience(int xp)
        {
            experience = Mathf.Max(0, xp);
            OnExperienceChanged?.Invoke();
        }

        #endregion

        #region Modifiers

        public IReadOnlyList<StatModifier> Modifiers => modifiers;

        public void AddModifier(StatModifier modifier)
        {
            modifiers.Add(modifier);
            OnModifiersChanged?.Invoke();
        }

        public void RemoveModifier(StatModifier modifier)
        {
            if (modifiers.Remove(modifier))
                OnModifiersChanged?.Invoke();
        }

        public void ClearModifiers()
        {
            if (modifiers.Count == 0) return;
            modifiers.Clear();
            OnModifiersChanged?.Invoke();
        }

        public int GetFlat(StatType stat)
        {
            int sum = 0;
            for (int i = 0; i < modifiers.Count; i++)
            {
                if (modifiers[i].stat == stat)
                    sum += modifiers[i].flat;
            }
            return sum;
        }

        public float GetPercent(StatType stat)
        {
            float sum = 0f;
            for (int i = 0; i < modifiers.Count; i++)
            {
                if (modifiers[i].stat == stat)
                    sum += modifiers[i].percent;
            }
            return sum;
        }

        #endregion

        #region Derived Stats (DOS2-inspired)

        public int MaxVitality => 7 + 8 * GetAttribute(AttributeType.Constitution) + 8 * (level - 1)
                                  + GetFlat(StatType.MaxVitality);

        /// <summary>Physical armor from gear/buffs only (DOS2: no armor without gear).</summary>
        public int TotalPhysicalArmor => GetFlat(StatType.PhysicalArmor);

        /// <summary>Magical armor from gear/buffs only.</summary>
        public int TotalMagicArmor => GetFlat(StatType.MagicArmor);

        public int Initiative => 10 + GetAttribute(AttributeType.Wits) + GetFlat(StatType.Initiative);

        /// <summary>Crit chance in 0..1 range. Wits grants 1% per point.</summary>
        public float CritChance =>
            Mathf.Clamp01(GetAttribute(AttributeType.Wits) * 0.01f + GetFlat(StatType.CritChance) * 0.01f);

        public int MaxActionPoints => Mathf.Max(0, BaseActionPoints + GetFlat(StatType.MaxActionPoints));

        /// <summary>Equipped skill slots. Memory grants one extra slot per 8 points above 10 (cap 5).</summary>
        public int MaxEquippedSkills => Mathf.Clamp(
            BaseEquippedSkillSlots + Mathf.Max(0, GetAttribute(AttributeType.Memory) - 10) / 8 + GetFlat(StatType.MaxEquippedSkills),
            0, MaxEquippedSkillSlots);

        /// <summary>
        /// DOS2 damage scaling: base * (1 + 5% * attribute) * (1 + 5% per level
        /// above 1) * (1 + gear % damage). The scaling attribute is the
        /// weapon's/spell's attribute (Strength, Finesse or Intelligence).
        /// </summary>
        public float GetDamageMultiplier(AttributeType scalingAttribute)
        {
            return (1f + 0.05f * GetAttribute(scalingAttribute))
                 * (1f + 0.05f * Mathf.Max(0, level - 1))
                 * (1f + GetPercent(StatType.DamagePercent));
        }

        #endregion

        #region Leveling

        /// <summary>
        /// Adds experience, levels up as many times as needed and grants
        /// <see cref="AttributePointsPerLevel"/> per level. Fires OnLevelUp
        /// for each level gained. Returns the number of levels gained.
        /// </summary>
        public int AddExperience(int amount)
        {
            if (amount <= 0) return 0;

            experience += amount;
            int levelsGained = 0;
            while (experience >= XpRequiredForLevel(level))
            {
                experience -= XpRequiredForLevel(level);
                level++;
                attributePoints += AttributePointsPerLevel;
                levelsGained++;
                OnLevelUp?.Invoke(level);
            }

            OnExperienceChanged?.Invoke();
            return levelsGained;
        }

        /// <summary>Spends one unspent attribute point on an attribute.</summary>
        public bool SpendAttributePoint(AttributeType type)
        {
            if (attributePoints <= 0) return false;
            attributePoints--;
            SetBaseAttribute(type, GetBaseAttribute(type) + 1);
            OnModifiersChanged?.Invoke();
            return true;
        }

        #endregion

        #region Copying

        public CharacterStats() { }

        public CharacterStats(CharacterStats other)
        {
            CopyFrom(other);
        }

        public void CopyFrom(CharacterStats other)
        {
            if (other == null) return;
            attributes = (int[])other.attributes.Clone();
            level = other.level;
            experience = other.experience;
            attributePoints = other.attributePoints;
            modifiers = new List<StatModifier>(other.modifiers);
        }

        #endregion
    }
}
