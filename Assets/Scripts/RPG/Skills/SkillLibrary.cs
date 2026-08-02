using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// The canonical skill table for the four party classes. Every skill is
    /// defined here in code (single source of truth); the editor setup tool
    /// (ProjectDungeonsSetup) materializes them as .asset files, and the
    /// runtime bootstrap can also build them in-memory when assets are
    /// missing — so the game is always playable.
    ///
    /// Each class has 6 skills; characters start with the first 3-4.
    /// Execution (range/AoE/surfaces/statuses) lands in the Phase 2 combat
    /// system; this file only defines the data.
    /// </summary>
    public static class SkillLibrary
    {
        private static Dictionary<CharacterType, List<SkillDefinition>> classSkills;
        private static Dictionary<CharacterType, List<SkillDefinition>> startingSkills;

        private static void EnsureBuilt()
        {
            // Scene loads / play-mode sessions destroy UNSAVED ScriptableObject
            // instances (Unity behavior). If the cached instances were destroyed,
            // rebuild the whole table from scratch.
            if (classSkills != null)
            {
                bool alive = classSkills.TryGetValue(CharacterType.Warrior, out var list)
                             && list != null && list.Count > 0 && list[0] != null;
                if (alive) return;
                classSkills = null;
                startingSkills = null;
            }

            classSkills = new Dictionary<CharacterType, List<SkillDefinition>>();
            startingSkills = new Dictionary<CharacterType, List<SkillDefinition>>();

            classSkills[CharacterType.Warrior] = new List<SkillDefinition>
            {
                Make("war_power_strike", "Power Strike", "A heavy blow that smashes through armor.",
                     SkillElement.Physical, SkillPowerType.Damage, 16, AttributeType.Strength, 2, 2, 1),
                Make("war_cleave", "Cleave", "Sweep your weapon in an arc, hitting all adjacent foes.",
                     SkillElement.Physical, SkillPowerType.Damage, 12, AttributeType.Strength, 3, 3, 1, 1),
                Make("war_shield_bash", "Shield Bash", "Bash the target with your shield, stunning it.",
                     SkillElement.Physical, SkillPowerType.Damage, 8, AttributeType.Strength, 2, 3, 1,
                     statuses: new[] { StatusEffect.Stun }),
                Make("war_whirlwind", "Whirlwind", "Spin wildly, damaging every enemy around you.",
                     SkillElement.Physical, SkillPowerType.Damage, 10, AttributeType.Strength, 4, 4, 1, 1,
                     targetRule: SkillTargetRule.Self),
                Make("war_execute", "Execute", "A finishing strike for maximum damage.",
                     SkillElement.Physical, SkillPowerType.Damage, 30, AttributeType.Strength, 4, 5, 1),
                Make("war_rend", "Rend", "A deep wound that chills the target's blood.",
                     SkillElement.Physical, SkillPowerType.Damage, 8, AttributeType.Strength, 2, 2, 1,
                     statuses: new[] { StatusEffect.Chill })
            };

            classSkills[CharacterType.Rogue] = new List<SkillDefinition>
            {
                Make("rog_throwing_knife", "Throwing Knife", "Hurl a knife at a distant target.",
                     SkillElement.Physical, SkillPowerType.Damage, 12, AttributeType.Finesse, 2, 2, 3),
                Make("rog_flurry", "Flurry", "A rapid barrage of dagger strikes.",
                     SkillElement.Physical, SkillPowerType.Damage, 16, AttributeType.Finesse, 3, 3, 1),
                Make("rog_poison_blade", "Poison Blade", "Coat your blade in venom; the wound poisons the target.",
                     SkillElement.Poison, SkillPowerType.Damage, 8, AttributeType.Finesse, 2, 3, 1,
                     statuses: new[] { StatusEffect.Poison }, surface: SurfaceType.Poison),
                Make("rog_backstab", "Backstab", "Strike from a blind spot for massive damage.",
                     SkillElement.Physical, SkillPowerType.Damage, 20, AttributeType.Finesse, 3, 4, 1),
                Make("rog_rupture", "Rupture", "Tear open the target's defenses.",
                     SkillElement.Physical, SkillPowerType.Damage, 26, AttributeType.Finesse, 4, 5, 1),
                Make("rog_cripple", "Crippling Strike", "Hamstring the target, chilling its movement.",
                     SkillElement.Physical, SkillPowerType.Damage, 8, AttributeType.Finesse, 2, 2, 1,
                     statuses: new[] { StatusEffect.Chill })
            };

            classSkills[CharacterType.Mage] = new List<SkillDefinition>
            {
                Make("mag_fireball", "Fireball", "Hurl a ball of flame that explodes and ignites the ground.",
                     SkillElement.Fire, SkillPowerType.Damage, 14, AttributeType.Intelligence, 3, 3, 4, 1,
                     statuses: new[] { StatusEffect.Burn }, surface: SurfaceType.Fire),
                Make("mag_water_bolt", "Water Bolt", "A freezing splash of water that drenches the target.",
                     SkillElement.Water, SkillPowerType.Damage, 10, AttributeType.Intelligence, 2, 2, 4,
                     statuses: new[] { StatusEffect.Wet }, surface: SurfaceType.Water),
                Make("mag_lightning_bolt", "Lightning Bolt", "A jolt of electricity. Devastating against wet targets.",
                     SkillElement.Air, SkillPowerType.Damage, 18, AttributeType.Intelligence, 3, 3, 4,
                     statuses: new[] { StatusEffect.Stun }, statusChance: 0.25f),
                Make("mag_flame_touch", "Flame Touch", "A quick burst of fire at melee range.",
                     SkillElement.Fire, SkillPowerType.Damage, 12, AttributeType.Intelligence, 1, 1, 1,
                     statuses: new[] { StatusEffect.Burn }, statusChance: 0.5f, surface: SurfaceType.Fire),
                Make("mag_blizzard", "Blizzard", "Freezing wind and ice strike a large area.",
                     SkillElement.Water, SkillPowerType.Damage, 10, AttributeType.Intelligence, 4, 5, 4, 2,
                     statuses: new[] { StatusEffect.Chill }, surface: SurfaceType.Ice),
                Make("mag_shock", "Shock", "A small arc of lightning.", SkillElement.Air,
                     SkillPowerType.Damage, 8, AttributeType.Intelligence, 1, 1, 3,
                     statuses: new[] { StatusEffect.Stun }, statusChance: 0.35f)
            };

            classSkills[CharacterType.Priest] = new List<SkillDefinition>
            {
                Make("pri_heal", "Heal", "Restore a wounded ally's vitality.", SkillElement.Holy,
                     SkillPowerType.Heal, 20, AttributeType.Intelligence, 2, 2, 3,
                     targetRule: SkillTargetRule.Ally),
                Make("pri_smite", "Smite", "Call down holy light to sear an enemy.",
                     SkillElement.Holy, SkillPowerType.Damage, 12, AttributeType.Intelligence, 2, 2, 3),
                Make("pri_cleanse", "Cleanse", "Soothing light that mends wounds.",
                     SkillElement.Holy, SkillPowerType.Heal, 14, AttributeType.Intelligence, 2, 3, 3,
                     targetRule: SkillTargetRule.Ally),
                Make("pri_holy_light", "Holy Light", "A radiant burst that heals all allies nearby.",
                     SkillElement.Holy, SkillPowerType.Heal, 12, AttributeType.Intelligence, 4, 5, 4, 1,
                     targetRule: SkillTargetRule.Ally),
                Make("pri_condemn", "Condemn", "Overwhelming holy judgment on a single foe.",
                     SkillElement.Holy, SkillPowerType.Damage, 24, AttributeType.Intelligence, 4, 5, 4),
                Make("pri_banish", "Banish", "Holy force that chills the target's soul.",
                     SkillElement.Holy, SkillPowerType.Damage, 16, AttributeType.Intelligence, 3, 4, 3,
                     statuses: new[] { StatusEffect.Chill })
            };

            startingSkills[CharacterType.Warrior] = new List<SkillDefinition>
            {
                classSkills[CharacterType.Warrior][0], // Power Strike
                classSkills[CharacterType.Warrior][1], // Cleave
                classSkills[CharacterType.Warrior][2]  // Shield Bash
            };

            startingSkills[CharacterType.Rogue] = new List<SkillDefinition>
            {
                classSkills[CharacterType.Rogue][0], // Throwing Knife
                classSkills[CharacterType.Rogue][1], // Flurry
                classSkills[CharacterType.Rogue][2]  // Poison Blade
            };

            startingSkills[CharacterType.Mage] = new List<SkillDefinition>
            {
                classSkills[CharacterType.Mage][0], // Fireball
                classSkills[CharacterType.Mage][1], // Water Bolt
                classSkills[CharacterType.Mage][2]  // Lightning Bolt
            };

            startingSkills[CharacterType.Priest] = new List<SkillDefinition>
            {
                classSkills[CharacterType.Priest][0], // Heal
                classSkills[CharacterType.Priest][1], // Smite
                classSkills[CharacterType.Priest][2]  // Cleanse
            };
        }

        /// <summary>All skills for a class (6 each).</summary>
        public static List<SkillDefinition> GetClassSkills(CharacterType type)
        {
            EnsureBuilt();
            return classSkills.TryGetValue(type, out var skills) ? skills : new List<SkillDefinition>();
        }

        /// <summary>The skills a new character of this class starts with (3-4).</summary>
        public static List<SkillDefinition> GetStartingSkills(CharacterType type)
        {
            EnsureBuilt();
            return startingSkills.TryGetValue(type, out var skills) ? skills : new List<SkillDefinition>();
        }

        /// <summary>Looks up a skill by id across all classes.</summary>
        public static SkillDefinition Find(string id)
        {
            EnsureBuilt();
            foreach (var list in classSkills.Values)
            {
                foreach (var skill in list)
                {
                    if (skill.skillId == id) return skill;
                }
            }
            return null;
        }

        private static SkillDefinition Make(
            string id, string name, string description,
            SkillElement element, SkillPowerType powerType, int power,
            AttributeType scaling, int apCost, int cooldown, int range,
            int aoe = 0, SkillTargetRule targetRule = SkillTargetRule.Enemy,
            float statusChance = 1f, StatusEffect[] statuses = null,
            SurfaceType surface = SurfaceType.None)
        {
            var skill = ScriptableObject.CreateInstance<SkillDefinition>();
            skill.name = name;
            skill.skillId = id;
            skill.skillName = name;
            skill.description = description;
            skill.element = element;
            skill.powerType = powerType;
            skill.basePower = power;
            skill.scalingAttribute = scaling;
            skill.apCost = apCost;
            skill.cooldown = cooldown;
            skill.castTime = 0.55f;
            skill.range = range;
            skill.aoeRadius = aoe;
            skill.targetRule = targetRule;
            skill.statusChance = statusChance;
            skill.surfaceApplied = surface;
            if (statuses != null)
                skill.statusesApplied.AddRange(statuses);
            return skill;
        }
    }
}
