using System;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// A single stat bonus, applied to a character from equipment, buffs or
    /// consumables. Flat values add directly; percent values multiply the base
    /// (e.g. +12% damage). Attribute stats (Strength..Wits) only use <see cref="flat"/>.
    /// </summary>
    [Serializable]
    public struct StatModifier
    {
        public StatType stat;
        public int flat;
        public float percent;

        public StatModifier(StatType stat, int flat = 0, float percent = 0f)
        {
            this.stat = stat;
            this.flat = flat;
            this.percent = percent;
        }

        public override string ToString()
        {
            if (percent != 0f) return $"{stat} +{percent * 100f:0}%";
            return $"{stat} +{flat}";
        }
    }

    /// <summary>
    /// Targets a modifier can apply to. The six attributes mirror
    /// <see cref="AttributeType"/> so items can boost them directly.
    /// </summary>
    public enum StatType
    {
        Strength = 0,
        Finesse = 1,
        Intelligence = 2,
        Constitution = 3,
        Memory = 4,
        Wits = 5,
        MaxVitality = 6,
        PhysicalArmor = 7,
        MagicArmor = 8,
        DamagePercent = 9,
        Initiative = 10,
        CritChance = 11,       // flat = percentage points
        MaxActionPoints = 12,
        MaxEquippedSkills = 13
    }
}
