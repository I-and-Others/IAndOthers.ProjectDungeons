using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ProjectDungeons.RPG;
using Scripts.Entities.Class;
using UnityEngine;

public class Enemy : Character
{
    private Character targetCharacter;
    private CharacterMovement movement;
    private Coroutine turnRoutine;
    private EnemyData enemyData => data as EnemyData;

    protected override void Awake()
    {
        base.Awake();
        movement = GetComponent<CharacterMovement>();
    }

    /// <summary>Ranged enemies (archers/mages) can basic-attack at their preferred range.</summary>
    public override int BasicAttackRange => Mathf.Max(1, enemyData != null ? enemyData.preferredRange : 1);

    public override void StartTurn()
    {
        base.StartTurn();
        if (turnRoutine != null) StopCoroutine(turnRoutine);
        turnRoutine = StartCoroutine(ExecuteTurnRoutine());
    }

    /// <summary>Equips the enemy's skill list after the base loadout is built.</summary>
    public override void InitializeCharacter()
    {
        base.InitializeCharacter();
        var eData = data as EnemyData;
        if (eData != null && eData.skills != null)
        {
            var skills = new List<SkillDefinition>();
            foreach (var skill in eData.skills)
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
        if (turnRoutine != null) StopCoroutine(turnRoutine);
        turnRoutine = StartCoroutine(ExecuteTurnRoutine());
    }

    private IEnumerator ExecuteTurnRoutine()
    {
        yield return new WaitForSeconds(0.25f);

        if (IsDead || HasStatus(StatusEffect.Stun))
        {
            turnRoutine = null;
            GameManager.Instance?.EndTurn();
            yield break;
        }

        targetCharacter = SelectPriorityHero();
        if (targetCharacter != null && CurrentTile != null)
        {
            int preferredRange = enemyData != null ? Mathf.Max(1, enemyData.preferredRange) : 1;
            int distanceToTarget = HexDistance(CurrentTile, targetCharacter.CurrentTile);
            int maxSkillRange = GetMaxReadySkillRange(preferredRange);

            // Move first if out of range, or if ranged & standing low while High Ground is reachable
            bool needsMove = distanceToTarget > maxSkillRange
                             || (preferredRange > 1 && targetCharacter.CurrentTile != null && CurrentTile.elevation < targetCharacter.CurrentTile.elevation);

            if (needsMove && MovementPoints > 0 && movement != null)
            {
                HexCell moveCell = ChooseBestMoveCell(targetCharacter.CurrentTile, preferredRange);
                if (moveCell != null && moveCell != CurrentTile)
                {
                    movement.MoveTo(moveCell);
                    float elapsed = 0f;
                    while (movement.IsMoving && elapsed < 3.5f && !IsDead)
                    {
                        elapsed += Time.deltaTime;
                        yield return null;
                    }
                    yield return new WaitForSeconds(0.15f);
                }
            }

            // Attack phase: allow up to 2 actions if AP and cooldowns allow
            for (int action = 0; action < 2; action++)
            {
                if (IsDead || HasStatus(StatusEffect.Stun)) break;
                targetCharacter = SelectPriorityHero();
                if (targetCharacter == null || CurrentTile == null) break;

                int dist = HexDistance(CurrentTile, targetCharacter.CurrentTile);
                int skillToUse = ChooseSkill(dist);
                if (skillToUse < 0) break;

                PerformAttack(skillToUse);
                float castWait = skillToUse == 0 ? 0.55f : ((GetEquippedSkill(skillToUse - 1)?.castTime ?? 0.4f) + 0.35f);
                yield return new WaitForSeconds(castWait);
            }
        }

        turnRoutine = null;
        GameManager.Instance?.EndTurn();
    }

    private void PerformAttack(int skillToUse)
    {
        if (targetCharacter == null || targetCharacter.CurrentTile == null) return;

        var attackArgs = new OnAIAttackEventArgs
        {
            Attacker = this,
            Target = targetCharacter,
            SkillIndex = skillToUse,
            Damage = GetSkillDamage(skillToUse),
            SkillType = GetSkillType(skillToUse)
        };

        EventManager.Instance?.Trigger(GameEvents.ON_AI_ATTACK, this, attackArgs);
        UseSkillOnCell(skillToUse, targetCharacter.CurrentTile, delayImpact: true);
    }

    private int GetMaxReadySkillRange(int preferredRange)
    {
        int best = CanUseSkill(0) ? preferredRange : 0;
        for (int i = 1; i <= EquippedSkills.Count; i++)
        {
            if (!CanUseSkill(i)) continue;
            var s = GetEquippedSkill(i - 1);
            if (s != null && s.range > best) best = s.range;
        }
        return best > 0 ? best : preferredRange;
    }

    private int ChooseSkill(int currentDistance)
    {
        int bestIndex = -1;
        int bestScore = -1;

        for (int i = 0; i <= EquippedSkills.Count; i++)
        {
            if (!CanUseSkill(i)) continue;

            if (i == 0)
            {
                if (currentDistance > BasicAttackRange) continue;
                int basicScore = 2;
                if (BasicAttackRange > 1 && CurrentTile != null && targetCharacter?.CurrentTile != null
                    && CurrentTile.elevation > targetCharacter.CurrentTile.elevation)
                    basicScore += 2;
                if (basicScore > bestScore)
                {
                    bestScore = basicScore;
                    bestIndex = 0;
                }
                continue;
            }

            var skill = GetEquippedSkill(i - 1);
            if (skill == null || currentDistance > skill.range) continue;

            int score = 4;

            if (skill.element == SkillElement.Fire && targetCharacter?.CurrentTile != null &&
                (targetCharacter.CurrentTile.surface == SurfaceType.Oil ||
                 targetCharacter.CurrentTile.surface == SurfaceType.Poison ||
                 targetCharacter.CurrentTile.cloud == CloudType.PoisonCloud))
                score += 6;

            if (skill.element == SkillElement.Air && targetCharacter != null &&
                (targetCharacter.HasStatus(StatusEffect.Wet) ||
                 (targetCharacter.CurrentTile != null &&
                  (targetCharacter.CurrentTile.surface == SurfaceType.Water ||
                   targetCharacter.CurrentTile.surface == SurfaceType.ElectrifiedWater ||
                   targetCharacter.CurrentTile.cloud == CloudType.Steam))))
                score += 6;

            if (skill.aoeRadius > 0 && targetCharacter?.CurrentTile != null)
            {
                int hitCount = CountHeroesInRadius(targetCharacter.CurrentTile, skill.aoeRadius);
                if (hitCount >= 2) score += hitCount * 3;
            }

            if (score > bestScore)
            {
                bestScore = score;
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

    private Character SelectPriorityHero()
    {
        var heroes = FindObjectsByType<Character>(FindObjectsSortMode.None)
            .Where(c => c != null && !(c is Enemy) && c.gameObject.activeInHierarchy && !c.IsDead && c.CurrentTile != null)
            .ToList();

        if (heroes.Count == 0 || CurrentTile == null) return null;

        return heroes
            .OrderBy(h => HexDistance(CurrentTile, h.CurrentTile) * 4 + (h.CurrentHealth * 3 / Mathf.Max(1, h.MaxHealth)))
            .FirstOrDefault();
    }

    private HexCell ChooseBestMoveCell(HexCell targetCell, int preferredRange)
    {
        if (targetCell == null || movement == null || CurrentTile == null) return null;

        var reachableCells = movement.FindReachableCells();
        if (reachableCells.Count == 0) return null;

        return reachableCells
            .Where(c => c == CurrentTile || (!c.isImpassable && CombatSystem.FindCharacterOn(c) == null))
            .OrderByDescending(c => ScoreCellForAI(c, targetCell, preferredRange))
            .FirstOrDefault();
    }

    private float ScoreCellForAI(HexCell cell, HexCell targetCell, int preferredRange)
    {
        int dist = HexDistance(cell, targetCell);
        float score = -Mathf.Abs(dist - preferredRange) * 3f;

        // Ranged AI loves high ground; melee dislikes getting stuck far away
        if (preferredRange > 1)
            score += (cell.elevation - targetCell.elevation) * 4f;

        // Avoid harmful ground hazards unless already trapped
        if (cell.surface == SurfaceType.Fire || cell.surface == SurfaceType.ElectrifiedWater)
            score -= 8f;
        else if (cell.surface == SurfaceType.Poison || cell.cloud == CloudType.PoisonCloud)
            score -= 5f;

        return score;
    }
}
