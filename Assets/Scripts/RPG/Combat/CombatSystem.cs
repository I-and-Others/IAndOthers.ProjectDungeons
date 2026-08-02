using System;
using System.Collections.Generic;
using ProjectDungeons.UI;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Pure combat resolution: skill execution against a target hex, surface
    /// interactions, status application and DoT ticking. Kept static and free
    /// of MonoBehaviour state so the rules can be unit-tested headlessly.
    ///
    /// DOS2-inspired rules:
    ///   - Physical damage hits Physical armor; elemental damage hits Magic
    ///     armor; overflow damages Vitality (health).
    ///   - Heals bypass armor.
    ///   - Air (lightning) on a target standing on Water (or Wet) deals 2x
    ///     damage and has a stun chance.
    ///   - Fire on an Oil surface explodes: AoE burn on the hex + neighbors,
    ///     and the surface turns to Fire.
    ///   - Water on Fire extinguishes it (Fire -> Water).
    ///   - Skills lay down their declared surface on the impact hex.
    ///   - Statuses: Burn/Poison damage per turn, Wet sets up lightning,
    ///     Chill slows movement, Stun skips the turn.
    /// </summary>
    public static class CombatSystem
    {
        #region Skill execution

        /// <summary>
        /// Executes a skill at a target hex (range already validated by the
        /// caller). Handles AoE radius, target rules, damage/heal, statuses,
        /// surface interactions and surface placement. A null skill is a
        /// physical basic attack (powerOverride required).
        /// </summary>
        public static void ExecuteSkill(Character caster, HexCell targetCell, SkillDefinition skill, int powerOverride = -1)
        {
            if (caster == null || targetCell == null) return;

            // Resolve the set of affected hexes (single target or AoE radius)
            var affectedCells = new List<HexCell>();
            if (skill != null && skill.aoeRadius > 0)
            {
                foreach (var cell in GetCellsInRadius(targetCell, skill.aoeRadius))
                    affectedCells.Add(cell);
            }
            else
            {
                affectedCells.Add(targetCell);
            }

            // Surface interaction happens on the impact hex BEFORE damage
            var surfaceChange = ResolveSurfaceInteraction(targetCell, skill);

            // Collect every character in the affected area (AoE hits co-occupants too)
            var targets = new HashSet<Character>();
            foreach (var cell in affectedCells)
            {
                foreach (var occupant in FindCharactersOn(cell))
                    targets.Add(occupant);
            }

            foreach (var target in targets)
            {
                if (!TargetAllowed(skill, caster, target)) continue;

                if (skill != null && skill.powerType == SkillPowerType.Heal)
                {
                    int heal = Mathf.Max(1, caster.GetSkillPower(skill));
                    Heal(target, heal);
                }
                else
                {
                    int damage = powerOverride > 0 ? powerOverride : caster.GetSkillPower(skill);
                    float multiplier = GetElementMultiplier(caster, target, skill);
                    damage = Mathf.Max(1, Mathf.RoundToInt(damage * multiplier));
                    DealDamage(caster, target, damage, skill);
                }

                // Statuses (respecting the skill's chance)
                if (skill != null)
                {
                    foreach (var status in skill.statusesApplied)
                    {
                        ApplyStatus(target, status, duration: 2, intensity: StatusIntensity(status, skill.basePower), skill.statusChance);
                    }
                }
            }

            // Lay down the skill's surface on the impact hex (after interactions)
            if (surfaceChange != SurfaceType.None)
                targetCell.SetSurface(surfaceChange);

            // Presentation: VFX at the impact hex + camera shake for heavy hits
            PlayVfx(targetCell, skill);
        }

        private static void PlayVfx(HexCell cell, SkillDefinition skill)
        {
            if (cell == null || VfxManager.Instance == null) return;

            // Per-skill hit effect first, element key as fallback
            if (skill != null)
            {
                VfxManager.Instance.PlayBest(
                    new[] { $"skill.{skill.skillId}.hit", ElementKey(skill) },
                    cell.transform.position + Vector3.up * 0.4f, 2f);
                return;
            }

            VfxManager.Instance.Play("explosion", cell.transform.position + Vector3.up * 0.4f, 2f);
        }

        private static string ElementKey(SkillDefinition skill)
        {
            if (skill == null) return "explosion";
            switch (skill.element)
            {
                case SkillElement.Fire: return "fire";
                case SkillElement.Water: return "water";
                case SkillElement.Air: return "air";
                case SkillElement.Earth: return "earth";
                case SkillElement.Poison: return "poison";
                case SkillElement.Holy: return "heal";
                case SkillElement.Shadow: return "shadow";
                default: return "explosion";
            }
        }

        /// <summary>Damage application against armor pools (DOS2-style overflow).</summary>
        public static void DealDamage(Character caster, Character target, int amount, SkillDefinition skill)
        {
            if (target == null || target.IsDead) return;

            bool physical = skill == null || skill.element == SkillElement.Physical;

            // Armor absorbs; overflow damages health. Compute overflow BEFORE the
            // clamped setters (which would swallow the negative remainder).
            if (physical)
            {
                int remaining = target.CurrentPhysicalArmor - amount;
                if (remaining < 0)
                {
                    target.CurrentPhysicalArmor = 0;
                    target.CurrentHealth -= -remaining;
                }
                else
                {
                    target.CurrentPhysicalArmor = remaining;
                }
            }
            else
            {
                int remaining = target.CurrentMagicArmor - amount;
                if (remaining < 0)
                {
                    target.CurrentMagicArmor = 0;
                    target.CurrentHealth -= -remaining;
                }
                else
                {
                    target.CurrentMagicArmor = remaining;
                }
            }

            if (target.CurrentHealth <= 0)
                target.Die();

            Debug.Log($"[Combat] {DisplayName(caster)} dealt {amount} to {DisplayName(target)} (phy armor {target.CurrentPhysicalArmor}, mag armor {target.CurrentMagicArmor})");

            // Hit reaction animation
            var hitAnimator = target.GetComponent<CharacterAnimator>();
            if (hitAnimator != null) hitAnimator.PlayHit();

            // Heavy hits shake the camera (presentation)
            if (amount >= 25 && CameraController.Instance != null)
                CameraController.Instance.Shake(0.15f);

            UIBridge.PushLog($"{DisplayName(target)} took {amount} damage");
        }

        public static void Heal(Character target, int amount)
        {
            if (target == null || target.IsDead) return;
            target.CurrentHealth = Mathf.Min(target.CurrentHealth + amount, target.MaxHealth);
            UIBridge.PushLog($"{DisplayName(target)} healed for {amount}");
        }

        private static string DisplayName(Character character)
        {
            return character != null && character.data != null ? character.data.characterName : character != null ? character.name : "?";
        }

        #endregion

        #region Targeting

        /// <summary>Whether a skill may hit this target (enemy/ally/self rules).</summary>
        public static bool TargetAllowed(SkillDefinition skill, Character caster, Character target)
        {
            if (skill == null || caster == null || target == null) return false;

            bool isEnemy = target is Enemy;
            bool casterIsEnemy = caster is Enemy;

            if (skill == null)
                return isEnemy != casterIsEnemy; // basic attack: damages the opposite side

            switch (skill.targetRule)
            {
                case SkillTargetRule.Self:
                    return target == caster;
                case SkillTargetRule.Ally:
                    return isEnemy == casterIsEnemy; // same side (heals)
                case SkillTargetRule.Ground:
                    return true;
                case SkillTargetRule.Enemy:
                default:
                    return isEnemy != casterIsEnemy; // opposite side (damage)
            }
        }

        public static Character FindCharacterOn(HexCell cell)
        {
            var found = FindCharactersOn(cell);
            return found.Count > 0 ? found[0] : null;
        }

        /// <summary>Every character standing on a cell (occupant + registry fallback).</summary>
        public static List<Character> FindCharactersOn(HexCell cell)
        {
            var result = new List<Character>();
            if (cell == null) return result;

            if (cell.occupant != null)
            {
                var occupant = cell.occupant.GetComponent<Character>();
                if (occupant != null && !occupant.IsDead) result.Add(occupant);
            }

            // Fallback: scan the live character registry (covers co-occupants)
            foreach (var character in Character.All)
            {
                if (character == null || character.IsDead || character.CurrentTile != cell) continue;
                if (!result.Contains(character)) result.Add(character);
            }
            return result;
        }

        /// <summary>All hexes within radius of a center (BFS on the hex grid).</summary>
        public static List<HexCell> GetCellsInRadius(HexCell center, int radius)
        {
            var result = new List<HexCell>();
            if (center == null) return result;

            var visited = new HashSet<HexCell> { center };
            var queue = new Queue<(HexCell cell, int distance)>();
            queue.Enqueue((center, 0));

            while (queue.Count > 0)
            {
                var (current, distance) = queue.Dequeue();
                result.Add(current);
                if (distance >= radius) continue;

                foreach (var neighbor in HexGrid.GetNeighbors(current))
                {
                    if (!visited.Contains(neighbor))
                    {
                        visited.Add(neighbor);
                        queue.Enqueue((neighbor, distance + 1));
                    }
                }
            }
            return result;
        }

        #endregion

        #region Element / surface interactions

        /// <summary>Damage multiplier for a skill against a target (surfaces + statuses).</summary>
        public static float GetElementMultiplier(Character caster, Character target, SkillDefinition skill)
        {
            if (skill == null || target == null) return 1f;

            bool onWater = target.CurrentTile != null && target.CurrentTile.surface == SurfaceType.Water;
            bool isWet = target.HasStatus(StatusEffect.Wet);

            // Lightning on water/wet targets: 2x damage (the DOS2 classic)
            if (skill.element == SkillElement.Air && (onWater || isWet))
                return 2f;

            return 1f;
        }

        /// <summary>
        /// Surface-vs-element interactions on the impact hex. Returns the
        /// surface that should remain after the interaction (or the skill's
        /// own surface if no interaction applies).
        /// </summary>
        public static SurfaceType ResolveSurfaceInteraction(HexCell cell, SkillDefinition skill)
        {
            if (cell == null || skill == null) return SurfaceType.None;

            SurfaceType existing = cell.surface;

            // Fire on Oil: explosion — AoE burn on the hex + neighbors, surface -> Fire
            if (skill.element == SkillElement.Fire && existing == SurfaceType.Oil)
            {
                ExplodeOil(cell, skill);
                return SurfaceType.Fire;
            }

            // Water on Fire: extinguish (Fire -> Water)
            if (skill.element == SkillElement.Water && existing == SurfaceType.Fire)
                return SurfaceType.Water;

            return skill.surfaceApplied;
        }

        private static void ExplodeOil(HexCell cell, SkillDefinition skill)
        {
            var victims = new HashSet<Character>();
            foreach (var affected in GetCellsInRadius(cell, 1))
            {
                foreach (var target in FindCharactersOn(affected))
                {
                    if (target != null && !target.IsDead) victims.Add(target);
                }
            }

            foreach (var victim in victims)
            {
                // Oil explosion: heavy fire damage that ignores armor pools (armor-bypassing blast)
                int damage = Mathf.Max(5, Mathf.RoundToInt(skill.basePower * 1.5f));
                victim.CurrentHealth -= damage;
                ApplyStatus(victim, StatusEffect.Burn, 2, 4, 1f);
                UIBridge.PushLog($"{DisplayName(victim)} caught in the oil explosion!");
                if (victim.CurrentHealth <= 0) victim.Die();
            }

            if (VfxManager.Instance != null)
                VfxManager.Instance.Play("explosion", cell.transform.position + Vector3.up * 0.4f, 2.5f);
            if (CameraController.Instance != null)
                CameraController.Instance.Shake(0.3f);
        }

        #endregion

        #region Statuses

        /// <summary>Status DoT intensity derived from skill power.</summary>
        public static int StatusIntensity(StatusEffect effect, int skillPower)
        {
            switch (effect)
            {
                case StatusEffect.Burn: return Mathf.Max(2, skillPower / 4);
                case StatusEffect.Poison: return Mathf.Max(2, skillPower / 5);
                default: return 0;
            }
        }

        /// <summary>Applies a status with a chance roll. Re-applying refreshes the duration.</summary>
        public static void ApplyStatus(Character target, StatusEffect effect, int duration, int intensity, float chance)
        {
            if (target == null || effect == StatusEffect.None) return;
            if (chance < 1f && UnityEngine.Random.value > chance) return;
            target.AddStatus(effect, Mathf.Max(1, duration), intensity);
        }

        /// <summary>Ticks all statuses on a character at turn start. Returns true if stunned (skip turn).</summary>
        public static bool TickStatuses(Character character)
        {
            if (character == null) return false;

            bool stunned = character.HasStatus(StatusEffect.Stun);

            for (int i = character.Statuses.Count - 1; i >= 0; i--)
            {
                var status = character.Statuses[i];

                // DoT damage (ignores armor, DOS2-style)
                if ((status.effect == StatusEffect.Burn || status.effect == StatusEffect.Poison) && status.intensity > 0)
                {
                    character.CurrentHealth -= status.intensity;
                    if (character.CurrentHealth <= 0)
                    {
                        character.Die();
                        return false;
                    }
                }

                status.remainingTurns--;
                if (status.remainingTurns <= 0)
                    character.Statuses.RemoveAt(i);
            }

            return stunned;
        }

        #endregion
    }
}
