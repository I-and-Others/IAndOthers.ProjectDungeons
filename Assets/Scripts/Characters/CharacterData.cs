using UnityEngine;
using ProjectDungeons.RPG;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "New Character", menuName = "Game/Character Data")]
public class CharacterData : ScriptableObject
{
    [Header("Basic Info")]
    public string characterName;
    public CharacterType characterType;
    public Sprite characterIcon;
    public GameObject characterPrefab;

    [Header("Attributes (DOS2-style)")]
    [Tooltip("Strength: melee physical damage. Finesse: dagger/bow damage. Intelligence: spell damage. Constitution: vitality. Memory: skill slots. Wits: initiative & crit.")]
    public int strength = 10;
    public int finesse = 10;
    public int intelligence = 10;
    public int constitution = 10;
    public int memory = 10;
    public int wits = 10;

    [Header("Progression")]
    public int level = 1;
    public int experience;

    [Header("Starting Loadout (Phase 1 skill system)")]
    [Tooltip("Skills this character knows from the start.")]
    public List<SkillDefinition> startingSkills = new List<SkillDefinition>();
    [Tooltip("Skills equipped from the start (subset of startingSkills, max = Memory-based slot cap).")]
    public List<SkillDefinition> startingEquipped = new List<SkillDefinition>();

    [Header("Starting Gear (stats-only equipment)")]
    public WeaponData startingMainHand;
    public WeaponData startingOffHand;
    public ArmorData startingHead;
    public ArmorData startingChest;
    public ArmorData startingFeet;

    [Header("Base Stats (legacy/fallback, kept until combat v2)")]
    public int maxHealth = 100;
    public int maxPhysicalArmor = 50;
    public int maxMagicArmor = 50;
    public int movementPoints = 4;
    public int initiative = 5;


    [Header("Basic Attack")]
    public string attackName = "Attack";
    public int attackDamage = 10;
    public SkillType attackType = SkillType.PhysicalAttack;
    public Sprite attackIcon;

    [Header("Skill 1")]
    public string skill1Name;
    public int skill1Damage;
    public SkillType skill1Type;
    public Sprite skill1Icon;
    public int skill1ActionPointCost = 2;
    public int skill1Cooldown = 2;

    [Header("Skill 2")]
    public string skill2Name;
    public int skill2Damage;
    public SkillType skill2Type;
    public Sprite skill2Icon;
    public int skill2ActionPointCost = 2;
    public int skill2Cooldown = 3;

    /// <summary>Creates a per-instance <see cref="CharacterStats"/> from this data asset.
    /// Always returns a fresh copy so runtime XP/attribute changes never write
    /// back into the shared ScriptableObject.
    /// </summary>
    public CharacterStats CreateStats()
    {
        var stats = new CharacterStats();
        stats.SetBaseAttribute(AttributeType.Strength, strength);
        stats.SetBaseAttribute(AttributeType.Finesse, finesse);
        stats.SetBaseAttribute(AttributeType.Intelligence, intelligence);
        stats.SetBaseAttribute(AttributeType.Constitution, constitution);
        stats.SetBaseAttribute(AttributeType.Memory, memory);
        stats.SetBaseAttribute(AttributeType.Wits, wits);
        stats.SetLevel(level);
        stats.SetExperience(experience);
        return stats;
    }

    /// <summary>The asset's base value for an attribute (spent points live on the member state, not here).</summary>
    public int GetBaseAttributeValue(AttributeType type)
    {
        switch (type)
        {
            case AttributeType.Strength: return strength;
            case AttributeType.Finesse: return finesse;
            case AttributeType.Intelligence: return intelligence;
            case AttributeType.Constitution: return constitution;
            case AttributeType.Memory: return memory;
            case AttributeType.Wits: return wits;
            default: return 10;
        }
    }
}
