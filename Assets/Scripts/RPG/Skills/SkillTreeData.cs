using System;
using System.Collections.Generic;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Branching skill tree definition per party class.
    /// Nodes can grant active skills (from SkillLibrary) or passive StatModifiers.
    /// </summary>
    [Serializable]
    public class SkillTreeNode
    {
        public string nodeId;
        public string title;
        public string description;
        public string branch;            // "Core" | Branch A | Branch B
        public int tier;                 // 1 (root), 2, 3 (capstone)
        public string prerequisiteId;    // null for tier 1
        public string skillId;           // non-empty = unlocks active skill
        public bool isPassive;
        public StatModifier passiveBonus;
        public string iconKey;
    }

    public static class SkillTreeLibrary
    {
        private static Dictionary<CharacterType, List<SkillTreeNode>> trees;

        private static void EnsureBuilt()
        {
            if (trees != null) return;
            trees = new Dictionary<CharacterType, List<SkillTreeNode>>();

            trees[CharacterType.Warrior] = new List<SkillTreeNode>
            {
                Node("war_root", "Martial Training", "Starting warrior core (+10 Physical Armor).", "Core", 1, null, null, true, new StatModifier(StatType.PhysicalArmor, 10), "shield1.nobg"),
                // Branch A: Vanguard
                Node("war_iron_bulwark", "Iron Bulwark", "+18 Physical Armor & +15 Max Vitality.", "Vanguard", 2, "war_root", null, true, new StatModifier(StatType.PhysicalArmor, 18), "iron.skin.nobg"),
                Node("war_rend", "Rend", "Unlocks Rend: deep strike that chills targets.", "Vanguard", 2, "war_root", "war_rend", false, default, "skill.war_rend"),
                Node("war_unstoppable", "Unstoppable", "Capstone: +1 Max Action Point.", "Vanguard", 3, "war_iron_bulwark", null, true, new StatModifier(StatType.MaxActionPoints, 1), "critical.strike2.nobg"),
                // Branch B: Berserker
                Node("war_whirlwind", "Whirlwind", "Unlocks Whirlwind: spin and hit all adjacent foes.", "Berserker", 2, "war_root", "war_whirlwind", false, default, "skill.war_whirlwind"),
                Node("war_brutal_might", "Brutal Might", "+15% all damage dealt.", "Berserker", 2, "war_root", null, true, new StatModifier(StatType.DamagePercent, 0, 0.15f), "diamond.blade.nobg"),
                Node("war_execute", "Execute", "Capstone: unlocks Execute for devastating single-target finish.", "Berserker", 3, "war_whirlwind", "war_execute", false, default, "skill.war_execute"),
            };

            trees[CharacterType.Rogue] = new List<SkillTreeNode>
            {
                Node("rog_root", "Shadow Training", "Starting rogue core (+5% Crit Chance).", "Core", 1, null, null, true, new StatModifier(StatType.CritChance, 5), "assassinskill.01.backstab"),
                // Branch A: Assassin
                Node("rog_backstab", "Backstab", "Unlocks Backstab: lethal close-range burst.", "Assassin", 2, "rog_root", "rog_backstab", false, default, "skill.rog_backstab"),
                Node("rog_keen_eye", "Keen Eye", "+10% Crit Chance & +2 Initiative.", "Assassin", 2, "rog_root", null, true, new StatModifier(StatType.CritChance, 10), "throwingdarts.1.nobg"),
                Node("rog_rupture", "Rupture", "Capstone: unlocks Rupture finisher.", "Assassin", 3, "rog_backstab", "rog_rupture", false, default, "skill.rog_rupture"),
                // Branch B: Venomancer
                Node("rog_venom_mist", "Venom Mist", "Unlocks Venom Mist: creates Poison surface & Toxic Cloud.", "Venomancer", 2, "rog_root", "rog_venom_mist", false, default, "skill.rog_venom_mist"),
                Node("rog_cripple", "Crippling Strike", "Unlocks Crippling Strike: slows & chills enemies.", "Venomancer", 2, "rog_root", "rog_cripple", false, default, "skill.rog_cripple"),
                Node("rog_toxic_mastery", "Toxic Mastery", "Capstone: +20% all damage & +1 Skill Slot.", "Venomancer", 3, "rog_venom_mist", null, true, new StatModifier(StatType.DamagePercent, 0, 0.20f), "poison.claw.nobg"),
            };

            trees[CharacterType.Mage] = new List<SkillTreeNode>
            {
                Node("mag_root", "Arcane Attunement", "Starting mage core (+1 Skill Slot).", "Core", 1, null, null, true, new StatModifier(StatType.MaxEquippedSkills, 1), "magicians.apprentice.nb"),
                // Branch A: Pyromancer
                Node("mag_oil_flask", "Tar Volley", "Unlocks Tar Volley: coats area in flammable Oil.", "Pyromancer", 2, "mag_root", "mag_oil_flask", false, default, "oliveoil"),
                Node("mag_flame_touch", "Flame Touch", "Unlocks Flame Touch: fast 1 AP close-range fire.", "Pyromancer", 2, "mag_root", "mag_flame_touch", false, default, "skill.mag_flame_touch"),
                Node("mag_pyro_ascendant", "Pyroclasm", "Capstone: +20% spell damage & +10 Magic Armor.", "Pyromancer", 3, "mag_oil_flask", null, true, new StatModifier(StatType.DamagePercent, 0, 0.20f), "fireball"),
                // Branch B: Stormcaller
                Node("mag_shock", "Shock", "Unlocks Shock: 1 AP ranged lightning bolt.", "Stormcaller", 2, "mag_root", "mag_shock", false, default, "skill.mag_shock"),
                Node("mag_blizzard", "Blizzard", "Unlocks Blizzard: huge AoE ice storm & frozen terrain.", "Stormcaller", 2, "mag_root", "mag_blizzard", false, default, "skill.mag_blizzard"),
                Node("mag_storm_surge", "Storm Surge", "Capstone: +1 Max Action Point for spell combos.", "Stormcaller", 3, "mag_blizzard", null, true, new StatModifier(StatType.MaxActionPoints, 1), "big.lightning.nobg"),
            };

            trees[CharacterType.Priest] = new List<SkillTreeNode>
            {
                Node("pri_root", "Divine Grace", "Starting priest core (+12 Magic Armor).", "Core", 1, null, null, true, new StatModifier(StatType.MagicArmor, 12), "healing.nobg"),
                // Branch A: Cleric
                Node("pri_holy_light", "Holy Light", "Unlocks Holy Light: AoE party heal.", "Cleric", 2, "pri_root", "pri_holy_light", false, default, "skill.pri_holy_light"),
                Node("pri_sanctuary", "Sanctuary", "+20 Max Vitality & +1 Skill Slot.", "Cleric", 2, "pri_root", null, true, new StatModifier(StatType.MaxVitality, 20), "priestskill.38.elixir"),
                Node("pri_radiant_aegis", "Radiant Aegis", "Capstone: +1 Max Action Point.", "Cleric", 3, "pri_holy_light", null, true, new StatModifier(StatType.MaxActionPoints, 1), "holywater.nobg"),
                // Branch B: Inquisitor
                Node("pri_banish", "Banish", "Unlocks Banish: searing holy damage + Chill.", "Inquisitor", 2, "pri_root", "pri_banish", false, default, "skill.pri_banish"),
                Node("pri_zeal", "Zealous Wrath", "+15% damage & +8% Crit Chance.", "Inquisitor", 2, "pri_root", null, true, new StatModifier(StatType.DamagePercent, 0, 0.15f), "warlock.19.unholyheal"),
                Node("pri_condemn", "Condemn", "Capstone: unlocks Condemn for heavy holy burst.", "Inquisitor", 3, "pri_banish", "pri_condemn", false, default, "skill.pri_condemn"),
            };
        }

        private static SkillTreeNode Node(
            string id, string title, string desc, string branch, int tier,
            string prereq, string skillId, bool isPassive, StatModifier mod, string iconKey)
        {
            return new SkillTreeNode
            {
                nodeId = id,
                title = title,
                description = desc,
                branch = branch,
                tier = tier,
                prerequisiteId = prereq,
                skillId = skillId,
                isPassive = isPassive,
                passiveBonus = mod,
                iconKey = iconKey
            };
        }

        public static List<SkillTreeNode> GetTree(CharacterType type)
        {
            EnsureBuilt();
            return trees.TryGetValue(type, out var list) ? list : new List<SkillTreeNode>();
        }

        public static SkillTreeNode FindNode(CharacterType type, string nodeId)
        {
            foreach (var n in GetTree(type))
                if (n.nodeId == nodeId) return n;
            return null;
        }

        public static string GetRootNodeId(CharacterType type)
        {
            var tree = GetTree(type);
            return tree.Count > 0 ? tree[0].nodeId : null;
        }
    }
}
