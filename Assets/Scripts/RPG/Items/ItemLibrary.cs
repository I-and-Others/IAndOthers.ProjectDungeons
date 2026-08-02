using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Canonical base item definitions (single source of truth, same pattern as
    /// SkillLibrary). The editor setup tool materializes these as .asset files;
    /// runtime code can also build them in-memory when assets are missing.
    /// Loot drops and the market pool (Phase 4) roll random quality +
    /// modifiers on top of these definitions via ItemGenerator.
    /// </summary>
    public static class ItemLibrary
    {
        private static List<WeaponData> weapons;
        private static List<ArmorData> armors;
        private static List<ConsumableData> consumables;
        private static List<ScrollData> scrolls;
        private static Dictionary<CharacterType, StarterGear> starterGear;

        public class StarterGear
        {
            public WeaponData mainHand;
            public WeaponData offHand;
            public ArmorData head;
            public ArmorData chest;
            public ArmorData feet;
        }

        private static void EnsureBuilt()
        {
            // Scene loads / play-mode sessions destroy UNSAVED ScriptableObject
            // instances (Unity behavior). If the cached instances were destroyed,
            // rebuild the whole table from scratch.
            if (weapons != null)
            {
                bool alive = weapons.Count > 0 && weapons[0] != null;
                if (alive) return;
                weapons = null;
                armors = null;
                consumables = null;
                scrolls = null;
                starterGear = null;
            }

            weapons = new List<WeaponData>();
            armors = new List<ArmorData>();
            consumables = new List<ConsumableData>();
            scrolls = new List<ScrollData>();

            #region Weapons

            weapons.Add(MakeWeapon("wpn_iron_sword", "Iron Sword", 10, AttributeType.Strength, SkillElement.Physical, ItemSlot.MainHand, 12));
            weapons.Add(MakeWeapon("wpn_steel_axe", "Steel Axe", 12, AttributeType.Strength, SkillElement.Physical, ItemSlot.MainHand, 16));
            weapons.Add(MakeWeapon("wpn_dagger", "Dagger", 7, AttributeType.Finesse, SkillElement.Physical, ItemSlot.MainHand, 10));
            weapons.Add(MakeWeapon("wpn_short_bow", "Short Bow", 9, AttributeType.Finesse, SkillElement.Physical, ItemSlot.MainHand, 14));
            weapons.Add(MakeWeapon("wpn_oak_staff", "Oak Staff", 8, AttributeType.Intelligence, SkillElement.Fire, ItemSlot.MainHand, 12));
            weapons.Add(MakeWeapon("wpn_war_hammer", "War Hammer", 15, AttributeType.Strength, SkillElement.Physical, ItemSlot.MainHand, 22));

            // Off-hand weapons
            weapons.Add(MakeWeapon("wpn_round_shield", "Round Shield", 0, AttributeType.Strength, SkillElement.Physical, ItemSlot.OffHand, 10));
            weapons.Add(MakeWeapon("wpn_apprentice_tome", "Apprentice Tome", 5, AttributeType.Intelligence, SkillElement.Air, ItemSlot.OffHand, 14));
            weapons.Add(MakeWeapon("wpn_off_dagger", "Rogue's Blade", 6, AttributeType.Finesse, SkillElement.Physical, ItemSlot.OffHand, 10));

            #endregion

            #region Armor

            armors.Add(MakeArmor("arm_leather_helm", "Leather Helm", ItemSlot.Head, 2, 1, 8));
            armors.Add(MakeArmor("arm_iron_helm", "Iron Helm", ItemSlot.Head, 3, 1, 12));
            armors.Add(MakeArmor("arm_mage_cowl", "Mage Cowl", ItemSlot.Head, 1, 3, 10));
            armors.Add(MakeArmor("arm_leather_vest", "Leather Vest", ItemSlot.Chest, 3, 2, 12));
            armors.Add(MakeArmor("arm_chainmail", "Chainmail", ItemSlot.Chest, 5, 2, 20));
            armors.Add(MakeArmor("arm_robe", "Robe", ItemSlot.Chest, 1, 5, 14));
            armors.Add(MakeArmor("arm_priest_vestments", "Priest's Vestments", ItemSlot.Chest, 2, 4, 16));
            armors.Add(MakeArmor("arm_leather_boots", "Leather Boots", ItemSlot.Feet, 2, 1, 8));
            armors.Add(MakeArmor("arm_plate_boots", "Plate Boots", ItemSlot.Feet, 3, 2, 14));

            #endregion

            #region Consumables

            consumables.Add(MakeConsumable("con_minor_health", "Minor Healing Potion", ConsumableKind.Health, 25, 8));
            consumables.Add(MakeConsumable("con_health", "Healing Potion", ConsumableKind.Health, 50, 15));
            consumables.Add(MakeConsumable("con_greater_health", "Greater Healing Potion", ConsumableKind.Health, 100, 30));
            consumables.Add(MakeConsumable("con_armor", "Armor Potion", ConsumableKind.Armor, 30, 12));
            consumables.Add(MakeConsumable("con_swift_elixir", "Swift Elixir", ConsumableKind.ActionPoint, 2, 18));
            consumables.Add(MakeConsumable("con_antidote", "Antidote", ConsumableKind.CureStatuses, 0, 10));

            #endregion

            #region Skill Scrolls (journey loot — teach non-starting skills)

            scrolls.Add(MakeScroll("scr_whirlwind", "Scroll: Whirlwind", CharacterType.Warrior, 3));
            scrolls.Add(MakeScroll("scr_execute", "Scroll: Execute", CharacterType.Warrior, 4));
            scrolls.Add(MakeScroll("scr_rend", "Scroll: Rend", CharacterType.Warrior, 5));
            scrolls.Add(MakeScroll("scr_backstab", "Scroll: Backstab", CharacterType.Rogue, 3));
            scrolls.Add(MakeScroll("scr_rupture", "Scroll: Rupture", CharacterType.Rogue, 4));
            scrolls.Add(MakeScroll("scr_cripple", "Scroll: Crippling Strike", CharacterType.Rogue, 5));
            scrolls.Add(MakeScroll("scr_blizzard", "Scroll: Blizzard", CharacterType.Mage, 3));
            scrolls.Add(MakeScroll("scr_shock", "Scroll: Shock", CharacterType.Mage, 4));
            scrolls.Add(MakeScroll("scr_holy_light", "Scroll: Holy Light", CharacterType.Priest, 3));
            scrolls.Add(MakeScroll("scr_condemn", "Scroll: Condemn", CharacterType.Priest, 4));
            scrolls.Add(MakeScroll("scr_banish", "Scroll: Banish", CharacterType.Priest, 5));

            #endregion

            #region Starter Gear

            starterGear = new Dictionary<CharacterType, StarterGear>
            {
                [CharacterType.Warrior] = new StarterGear
                {
                    mainHand = Find<WeaponData>("wpn_iron_sword"),
                    offHand = Find<WeaponData>("wpn_round_shield"),
                    head = Find<ArmorData>("arm_iron_helm"),
                    chest = Find<ArmorData>("arm_chainmail"),
                    feet = Find<ArmorData>("arm_plate_boots")
                },
                [CharacterType.Rogue] = new StarterGear
                {
                    mainHand = Find<WeaponData>("wpn_dagger"),
                    offHand = Find<WeaponData>("wpn_off_dagger"),
                    head = Find<ArmorData>("arm_leather_helm"),
                    chest = Find<ArmorData>("arm_leather_vest"),
                    feet = Find<ArmorData>("arm_leather_boots")
                },
                [CharacterType.Mage] = new StarterGear
                {
                    mainHand = Find<WeaponData>("wpn_oak_staff"),
                    offHand = Find<WeaponData>("wpn_apprentice_tome"),
                    head = Find<ArmorData>("arm_mage_cowl"),
                    chest = Find<ArmorData>("arm_robe"),
                    feet = Find<ArmorData>("arm_leather_boots")
                },
                [CharacterType.Priest] = new StarterGear
                {
                    mainHand = Find<WeaponData>("wpn_oak_staff"),
                    offHand = Find<WeaponData>("wpn_apprentice_tome"),
                    head = Find<ArmorData>("arm_mage_cowl"),
                    chest = Find<ArmorData>("arm_priest_vestments"),
                    feet = Find<ArmorData>("arm_leather_boots")
                }
            };

            #endregion
        }

        public static List<WeaponData> GetWeapons() { EnsureBuilt(); return weapons; }
        public static List<ArmorData> GetArmors() { EnsureBuilt(); return armors; }
        public static List<ConsumableData> GetConsumables() { EnsureBuilt(); return consumables; }
        public static List<ScrollData> GetScrolls() { EnsureBuilt(); return scrolls; }

        /// <summary>Starter gear for a class (may contain nulls).</summary>
        public static StarterGear GetStarterGear(CharacterType type)
        {
            EnsureBuilt();
            return starterGear.TryGetValue(type, out var gear) ? gear : new StarterGear();
        }

        /// <summary>All item definitions (market stock pool, Phase 4).</summary>
        public static List<ItemDefinition> GetAllDefinitions()
        {
            EnsureBuilt();
            var all = new List<ItemDefinition>();
            all.AddRange(weapons);
            all.AddRange(armors);
            all.AddRange(consumables);
            all.AddRange(scrolls);
            return all;
        }

        public static T Find<T>(string id) where T : ItemDefinition
        {
            EnsureBuilt();
            foreach (var item in GetAllDefinitions())
                if (item.itemId == id) return item as T;
            return null;
        }

        #region Factories

        private static WeaponData MakeWeapon(string id, string name, int damage, AttributeType scaling, SkillElement element, ItemSlot slot, int value)
        {
            var weapon = ScriptableObject.CreateInstance<WeaponData>();
            weapon.name = name;
            weapon.itemId = id;
            weapon.itemName = name;
            weapon.category = ItemCategory.Weapon;
            weapon.baseValue = value;
            weapon.slot = slot;
            weapon.baseDamage = damage;
            weapon.scalingAttribute = scaling;
            weapon.element = element;
            return weapon;
        }

        private static ArmorData MakeArmor(string id, string name, ItemSlot slot, int phys, int magic, int value)
        {
            var armor = ScriptableObject.CreateInstance<ArmorData>();
            armor.name = name;
            armor.itemId = id;
            armor.itemName = name;
            armor.category = ItemCategory.Armor;
            armor.baseValue = value;
            armor.slot = slot;
            armor.physicalArmor = phys;
            armor.magicArmor = magic;
            return armor;
        }

        private static ConsumableData MakeConsumable(string id, string name, ConsumableKind kind, int power, int value)
        {
            var consumable = ScriptableObject.CreateInstance<ConsumableData>();
            consumable.name = name;
            consumable.itemId = id;
            consumable.itemName = name;
            consumable.category = ItemCategory.Consumable;
            consumable.baseValue = value;
            consumable.kind = kind;
            consumable.power = power;
            if (kind == ConsumableKind.CureStatuses)
                consumable.cures.Add(StatusEffect.Poison);
            return consumable;
        }

        private static ScrollData MakeScroll(string id, string name, CharacterType classType, int skillIndex)
        {
            var classSkills = SkillLibrary.GetClassSkills(classType);
            var scroll = ScriptableObject.CreateInstance<ScrollData>();
            scroll.name = name;
            scroll.itemId = id;
            scroll.itemName = name;
            scroll.category = ItemCategory.Misc;
            scroll.baseValue = 45;
            scroll.skillToTeach = skillIndex >= 0 && skillIndex < classSkills.Count ? classSkills[skillIndex] : null;
            return scroll;
        }

        #endregion
    }
}
