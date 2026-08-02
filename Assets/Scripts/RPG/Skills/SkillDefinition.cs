using UnityEngine;
using System.Collections.Generic;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Data-driven skill definition. Skills are learned (added to a character's
    /// learned list) and equipped into a limited loadout (max
    /// <see cref="CharacterStats.MaxEquippedSkills"/> slots). Execution is
    /// handled by the combat system (Phase 2) using range/AoE/targeting/power.
    /// </summary>
    [CreateAssetMenu(fileName = "New Skill", menuName = "Game/Skill Definition")]
    public class SkillDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string skillId;
        public string skillName;
        [TextArea(2, 5)] public string description;
        public Sprite icon;

        [Header("Costs")]
        [Range(0, 4)] public int apCost = 2;
        [Tooltip("Turns between uses. 0 = always available.")]
        public int cooldown = 2;
        [Tooltip("Seconds between casting and the damage/heal landing (impact timing).")]
        public float castTime = 0.55f;

        [Header("Targeting")]
        [Tooltip("Max distance in hexes from the caster.")]
        public int range = 3;
        [Tooltip("0 = single target; >0 = radius around the target hex (AoE).")]
        public int aoeRadius = 0;
        public SkillTargetRule targetRule = SkillTargetRule.Enemy;

        [Header("Effect")]
        public SkillPowerType powerType = SkillPowerType.Damage;
        [Tooltip("Base power: damage/heal formula is base * (1 + 5% * scalingAttribute) * surfaceMultiplier (Phase 2).")]
        public int basePower = 10;
        public SkillElement element = SkillElement.Physical;
        public AttributeType scalingAttribute = AttributeType.Strength;
        [Range(0f, 1f)] public float statusChance = 1f;
        public List<StatusEffect> statusesApplied = new List<StatusEffect>();

        [Header("Surface")]
        [Tooltip("Surface laid down on the target hex when the skill hits (None = no surface).")]
        public SurfaceType surfaceApplied = SurfaceType.None;

        [Header("Presentation (wired in Phase 5)")]
        [Tooltip("Key into the VFX catalog (e.g. fireball, lightning, heal).")]
        public string vfxKey = "";
        [Tooltip("Animator trigger played on the caster.")]
        public string animTrigger = "Attack";
    }
}
