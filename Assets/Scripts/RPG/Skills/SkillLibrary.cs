using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Canonical skill table for the four party classes (Warrior, Rogue, Mage, Priest).
    /// Includes DOS2 surface-combo skills (Tar Flask -> Oil, Venom Mist -> Poison Cloud,
    /// Blizzard -> Ice, Water Bolt -> Water, Fireball -> Fire).
    /// </summary>
    public static class SkillLibrary
    {
        private static Dictionary<CharacterType, List<SkillDefinition>> classSkills;
        private static Dictionary<CharacterType, List<SkillDefinition>> startingSkills;

        private static void EnsureBuilt()
        {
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
                Make("war_power_strike", "Power Strike", "A heavy blow that smashes through physical armor.",
                     SkillElement.Physical, SkillPowerType.Damage, 18, AttributeType.Strength, 2, 2, 1),
                Make("war_cleave", "Cleave", "Sweep your blade in an arc, hitting all enemies around the target.",
                     SkillElement.Physical, SkillPowerType.Damage, 14, AttributeType.Strength, 2, 3, 1, 1),
                Make("war_shield_bash", "Shield Bash", "Bash the target with your shield, stunning it.",
                     SkillElement.Physical, SkillPowerType.Damage, 11, AttributeType.Strength, 2, 3, 1,
                     statuses: new[] { StatusEffect.Stun }),
                Make("war_whirlwind", "Whirlwind", "Spin wildly, damaging every enemy around you.",
                     SkillElement.Physical, SkillPowerType.Damage, 16, AttributeType.Strength, 3, 3, 1, 1,
                     targetRule: SkillTargetRule.Self),
                Make("war_execute", "Execute", "A devastating finishing strike for maximum physical damage.",
                     SkillElement.Physical, SkillPowerType.Damage, 32, AttributeType.Strength, 3, 4, 1),
                Make("war_rend", "Rend", "A crippling wound that chills the target.",
                     SkillElement.Physical, SkillPowerType.Damage, 12, AttributeType.Strength, 2, 2, 1,
                     statuses: new[] { StatusEffect.Chill })
            };

            classSkills[CharacterType.Rogue] = new List<SkillDefinition>
            {
                Make("rog_throwing_knife", "Throwing Knife", "Hurl a precision knife at range. Gains High Ground bonus.",
                     SkillElement.Physical, SkillPowerType.Damage, 14, AttributeType.Finesse, 2, 1, 4),
                Make("rog_flurry", "Flurry", "A rapid barrage of twin-dagger strikes.",
                     SkillElement.Physical, SkillPowerType.Damage, 18, AttributeType.Finesse, 2, 2, 1),
                Make("rog_poison_blade", "Poison Blade", "Coat your blade in venom, poisoning the target and ground.",
                     SkillElement.Poison, SkillPowerType.Damage, 11, AttributeType.Finesse, 2, 2, 1,
                     statuses: new[] { StatusEffect.Poison }, surface: SurfaceType.Poison),
                Make("rog_venom_mist", "Venom Mist", "Shatter a toxic vial to create a Poison surface & cloud. Explodes if ignited!",
                     SkillElement.Poison, SkillPowerType.Damage, 8, AttributeType.Finesse, 2, 3, 4, 1,
                     targetRule: SkillTargetRule.Ground, statuses: new[] { StatusEffect.Poison }, surface: SurfaceType.Poison),
                Make("rog_backstab", "Backstab", "Strike a blind spot for massive precision damage.",
                     SkillElement.Physical, SkillPowerType.Damage, 24, AttributeType.Finesse, 3, 3, 1),
                Make("rog_rupture", "Rupture", "Tear open enemy defenses with a lethal finisher.",
                     SkillElement.Physical, SkillPowerType.Damage, 30, AttributeType.Finesse, 3, 4, 1),
                Make("rog_cripple", "Crippling Strike", "Hamstring the target, chilling its movement.",
                     SkillElement.Physical, SkillPowerType.Damage, 12, AttributeType.Finesse, 2, 2, 1,
                     statuses: new[] { StatusEffect.Chill })
            };

            classSkills[CharacterType.Mage] = new List<SkillDefinition>
            {
                Make("mag_fireball", "Fireball", "Hurl a ball of flame (AoE 1). Ignites Oil & Poison into chain explosions!",
                     SkillElement.Fire, SkillPowerType.Damage, 16, AttributeType.Intelligence, 3, 3, 4, 1,
                     targetRule: SkillTargetRule.Ground, statuses: new[] { StatusEffect.Burn }, surface: SurfaceType.Fire),
                Make("mag_water_bolt", "Water Bolt", "Launch a freezing wave that wets targets and creates a Water puddle.",
                     SkillElement.Water, SkillPowerType.Damage, 12, AttributeType.Intelligence, 2, 2, 4, 1,
                     targetRule: SkillTargetRule.Ground, statuses: new[] { StatusEffect.Wet }, surface: SurfaceType.Water),
                Make("mag_lightning_bolt", "Lightning Bolt", "A jolt of electricity. Deals 2x damage and electrifies Water & Steam!",
                     SkillElement.Air, SkillPowerType.Damage, 18, AttributeType.Intelligence, 2, 3, 4,
                     statuses: new[] { StatusEffect.Stun }, statusChance: 0.3f),
                Make("mag_oil_flask", "Tar Volley", "Hurl a flask of crude oil (AoE 1). Slows movement and primes massive Fire blasts!",
                     SkillElement.Earth, SkillPowerType.Damage, 8, AttributeType.Intelligence, 2, 2, 4, 1,
                     targetRule: SkillTargetRule.Ground, surface: SurfaceType.Oil),
                Make("mag_flame_touch", "Flame Touch", "A quick melee-range burst of fire.",
                     SkillElement.Fire, SkillPowerType.Damage, 14, AttributeType.Intelligence, 1, 1, 1,
                     statuses: new[] { StatusEffect.Burn }, statusChance: 0.65f, surface: SurfaceType.Fire),
                Make("mag_blizzard", "Blizzard", "Freezing storm (AoE 2) that chills foes and freezes Water into Ice.",
                     SkillElement.Water, SkillPowerType.Damage, 14, AttributeType.Intelligence, 3, 4, 4, 2,
                     targetRule: SkillTargetRule.Ground, statuses: new[] { StatusEffect.Chill }, surface: SurfaceType.Ice),
                Make("mag_shock", "Shock", "A fast arc of lightning for 1 AP.",
                     SkillElement.Air, SkillPowerType.Damage, 10, AttributeType.Intelligence, 1, 1, 4,
                     statuses: new[] { StatusEffect.Stun }, statusChance: 0.35f)
            };

            classSkills[CharacterType.Priest] = new List<SkillDefinition>
            {
                Make("pri_heal", "Heal", "Restore a wounded ally's vitality directly.",
                     SkillElement.Holy, SkillPowerType.Heal, 24, AttributeType.Intelligence, 2, 2, 4,
                     targetRule: SkillTargetRule.Ally),
                Make("pri_smite", "Smite", "Call down holy light to sear a distant enemy.",
                     SkillElement.Holy, SkillPowerType.Damage, 14, AttributeType.Intelligence, 2, 2, 4),
                Make("pri_cleanse", "Cleanse", "Purifying light that heals and removes Burn, Poison, Chill & Stun.",
                     SkillElement.Holy, SkillPowerType.Heal, 16, AttributeType.Intelligence, 2, 2, 4,
                     targetRule: SkillTargetRule.Ally),
                Make("pri_holy_light", "Holy Light", "A radiant AoE burst that heals all allies around the target hex.",
                     SkillElement.Holy, SkillPowerType.Heal, 18, AttributeType.Intelligence, 3, 4, 4, 1,
                     targetRule: SkillTargetRule.Ally),
                Make("pri_condemn", "Condemn", "Overwhelming holy judgment on a single foe.",
                     SkillElement.Holy, SkillPowerType.Damage, 26, AttributeType.Intelligence, 3, 4, 4),
                Make("pri_banish", "Banish", "Holy force that chills the target's soul.",
                     SkillElement.Holy, SkillPowerType.Damage, 18, AttributeType.Intelligence, 2, 3, 4,
                     statuses: new[] { StatusEffect.Chill })
            };

            startingSkills[CharacterType.Warrior] = new List<SkillDefinition>
            {
                classSkills[CharacterType.Warrior][0],
                classSkills[CharacterType.Warrior][1],
                classSkills[CharacterType.Warrior][2]
            };

            startingSkills[CharacterType.Rogue] = new List<SkillDefinition>
            {
                classSkills[CharacterType.Rogue][0],
                classSkills[CharacterType.Rogue][1],
                classSkills[CharacterType.Rogue][2]
            };

            startingSkills[CharacterType.Mage] = new List<SkillDefinition>
            {
                classSkills[CharacterType.Mage][0],
                classSkills[CharacterType.Mage][1],
                classSkills[CharacterType.Mage][2]
            };

            startingSkills[CharacterType.Priest] = new List<SkillDefinition>
            {
                classSkills[CharacterType.Priest][0],
                classSkills[CharacterType.Priest][1],
                classSkills[CharacterType.Priest][2]
            };
        }

        public static List<SkillDefinition> GetClassSkills(CharacterType type)
        {
            EnsureBuilt();
            return classSkills.TryGetValue(type, out var skills) ? skills : new List<SkillDefinition>();
        }

        public static List<SkillDefinition> GetStartingSkills(CharacterType type)
        {
            EnsureBuilt();
            return startingSkills.TryGetValue(type, out var skills) ? skills : new List<SkillDefinition>();
        }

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
            skill.castTime = 0.45f;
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
