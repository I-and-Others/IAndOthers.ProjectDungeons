using UnityEngine;
using System.Linq;
using System.Collections.Generic;
using Scripts.Entities.Class;
using ProjectDungeons.RPG;

public class Enemy : Character
{
    private Character targetCharacter;
    private CharacterMovement movement;
    private EnemyData enemyData => (EnemyData)data;

    protected override void Awake()
    {
        base.Awake();
        movement = GetComponent<CharacterMovement>();
    }

    /// <summary>Ranged enemies (archers/mages) can basic-attack at their preferred range.</summary>
    public override int BasicAttackRange => Mathf.Max(1, enemyData != null ? enemyData.preferredRange : 1);

    public void StartTurn()
    {
        base.StartTurn();
        ExecuteTurn();
    }

    /// <summary>Equips the enemy's skill list after the base loadout is built.</summary>
    public override void InitializeCharacter()
    {
        base.InitializeCharacter();
        var enemyData = data as EnemyData;
        if (enemyData != null && enemyData.skills != null)
        {
            var skills = new List<SkillDefinition>();
            foreach (var skill in enemyData.skills)
            {
                if (skill == null) continue;
                LearnSkill(skill);
                if (skills.Count < MaxEquippedSkills) skills.Add(skill);
            }
            SetEquippedSkills(skills);
        }
    }

    public void ExecuteTurn()
    {
        // Find closest hero
        targetCharacter = FindClosestHero();
        
        if (targetCharacter != null)
        {
            // Calculate distance to target
            int distanceToTarget = HexDistance(CurrentTile, targetCharacter.CurrentTile);
            Debug.Log($"[EnemyAI] {data.characterName}: target={targetCharacter.data.characterName}, dist={distanceToTarget}, preferredRange={enemyData.preferredRange}");
            
            // If target is within attack range, attack
            if (distanceToTarget <= enemyData.preferredRange)
            {
                PerformAttack();
            }
            // Otherwise, move towards target if not in attack range
            else
            {
                MoveTowardsTarget();
            }
        }
        
        // End turn after actions
        GameManager.Instance.EndTurn();
    }

    private void PerformAttack()
    {
        // Choose a skill to use based on cooldowns and target
        int skillToUse = ChooseSkill();
        Debug.Log($"[EnemyAI] {data.characterName} attacking {targetCharacter.data.characterName} with skillIndex={skillToUse} (0=basic)");
        
        if (skillToUse >= 0)
        {
            // Create event args with attack information
            var attackArgs = new OnAIAttackEventArgs
            {
                Attacker = this,
                Target = targetCharacter,
                SkillIndex = skillToUse,
                Damage = GetSkillDamage(skillToUse),
                SkillType = GetSkillType(skillToUse)
            };

            // Trigger the AI attack event
            EventManager.Instance.Trigger(GameEvents.ON_AI_ATTACK, this, attackArgs);
            
            // Apply the skill effect
            UseSkill(skillToUse, targetCharacter);
        }
    }

    private int ChooseSkill()
    {
        // Score every usable skill: prefer elemental skills that exploit the
        // target's surface/status, and AoE skills that hit multiple heroes.
        int bestIndex = -1;
        int bestScore = -1;

        int maxSkillIndex = Mathf.Min(MaxEquippedSkills, 2); // AI reads slots 1..2 (index 0 = basic)
        for (int i = 0; i <= maxSkillIndex; i++)
        {
            if (!CanUseSkill(i)) continue;

            var skill = GetEquippedSkill(i - 1);

            if (skill != null)
            {
                // Skills outrank the basic attack; element/surface bonuses add on top
                int score = 2;

                // Fire on oil surfaces explodes — very attractive
                if (skill.element == SkillElement.Fire && targetCharacter != null &&
                    targetCharacter.CurrentTile != null && targetCharacter.CurrentTile.surface == SurfaceType.Oil)
                    score += 4;

                // Lightning on wet/water targets deals double damage
                if (skill.element == SkillElement.Air && targetCharacter != null &&
                    (targetCharacter.HasStatus(StatusEffect.Wet) ||
                     (targetCharacter.CurrentTile != null && targetCharacter.CurrentTile.surface == SurfaceType.Water)))
                    score += 4;

                // AoE skills are great when heroes cluster
                if (skill.aoeRadius > 0 && targetCharacter != null)
                {
                    int hitCount = CountHeroesInRadius(targetCharacter.CurrentTile, skill.aoeRadius);
                    if (hitCount >= 2) score += hitCount * 2;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestIndex = i;
                }
            }
            else if (1 > bestScore) // basic attack fallback
            {
                bestScore = 1;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    private int CountHeroesInRadius(HexCell center, int radius)
    {
        int count = 0;
        foreach (var cell in CombatSystem.GetCellsInRadius(center, radius))
        {
            var occupant = CombatSystem.FindCharacterOn(cell);
            if (occupant != null && !(occupant is Enemy) && !occupant.IsDead) count++;
        }
        return count;
    }

    private int GetSkillDamage(int skillIndex)
    {
        if (skillIndex == 0) return GetBasicAttackPower();
        return GetSkillPower(GetEquippedSkill(skillIndex - 1));
    }

    private SkillType GetSkillType(int skillIndex)
    {
        if (skillIndex == 0) return data.attackType;
        return Character.GetSkillDamageType(GetEquippedSkill(skillIndex - 1));
    }

    private Character FindClosestHero()
    {
        var heroes = FindObjectsOfType<Character>()
            .Where(c => !(c is Enemy) && c.gameObject.activeInHierarchy && !c.IsDead)
            .ToList();

        if (heroes.Count == 0) return null;

        return heroes.OrderBy(h => HexDistance(CurrentTile, h.CurrentTile))
            .FirstOrDefault();
    }

    private void MoveTowardsTarget()
    {
        if (targetCharacter == null || movement == null) return;

        // Get the target's hex cell
        HexCell targetCell = targetCharacter.CurrentTile;
        if (targetCell == null) return;

        // Get current position
        HexCell currentCell = CurrentTile;
        if (currentCell == null) return;

        // Get all reachable cells with our current movement points
        var reachableCells = movement.FindReachableCells();
        if (reachableCells.Count == 0) return;

        // Find the cell that gets us closest to the preferred range
        HexCell bestCell = reachableCells
            .OrderBy(cell => Mathf.Abs(HexDistance(cell, targetCell) - enemyData.preferredRange))
            .FirstOrDefault();

        // If we found a valid cell to move to
        if (bestCell != null)
        {
            movement.MoveTo(bestCell);
        }
    }

    private int HexDistance(HexCell a, HexCell b)
    {
        return (Mathf.Abs(a.q - b.q) 
                + Mathf.Abs(a.q + a.r - b.q - b.r)
                + Mathf.Abs(a.r - b.r)) / 2;
    }
} 