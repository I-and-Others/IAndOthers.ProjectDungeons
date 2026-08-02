using UnityEngine;
using System.Collections.Generic;
using ProjectDungeons.RPG;

[CreateAssetMenu(fileName = "New Enemy", menuName = "Game/Enemy Data")]
public class EnemyData : CharacterData
{
    [Header("Enemy Specific Settings")]
    public int detectionRange = 5;    // How far the enemy can see
    public int preferredRange = 1;    // Preferred distance to target
    public bool isAggressive = true;  // Whether enemy actively seeks targets

    [Header("Skills")]
    [Tooltip("Skills this enemy knows. Slot 0 is the basic attack; each skill here fills one loadout slot.")]
    public List<SkillDefinition> skills = new List<SkillDefinition>();

    [Header("Rewards")]
    [Tooltip("Experience awarded to each surviving hero when this enemy dies.")]
    public int xpReward = 20;
    [Tooltip("Gold awarded to the party when this enemy dies.")]
    public int goldReward = 12;
}
