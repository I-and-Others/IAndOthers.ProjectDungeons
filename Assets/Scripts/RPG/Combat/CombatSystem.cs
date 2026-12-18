using System;
using System.Collections.Generic;
using ProjectDungeons.UI;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// DOS2-inspired tactical combat resolution:
    ///   - Physical damage hits Physical Armor; Elemental damage hits Magic Armor; overflow damages Vitality.
    ///   - High Ground bonus for ranged skills (+15% per elevation tier above target, -10% below).
    ///   - Critical hits rolled from Wits / CritChance (1.5x damage).
    ///   - Dual-layer Surface + Cloud interactions with BFS chain propagation:
    ///       * Fire + Oil -> chain explosion across connected Oil -> Fire + Smoke
    ///       * Fire + Poison / PoisonCloud -> toxic detonation across connected Poison -> Fire + Smoke
    ///       * Fire + Water -> extinguishes -> Steam Cloud
    ///       * Fire + Ice -> melts -> Water + Steam
    ///       * Ice/Chill + Water -> freezes -> Ice
    ///       * Air + Water/Blood/Steam -> 2x damage + chain electrifies connected hexes + Stun
    ///   - Entering or starting a turn on Fire, Poison, Electrified, Water, or Ice applies surface hazards.
    /// </summary>
    public static class CombatSystem
    {
        public static event Action<Vector3, string, string> OnFloatingText;

        private const int MaxChainHexes = 24;

        public static void EmitFloatingText(Vector3 worldPos, string text, string kind)
        {
            OnFloatingText?.Invoke(worldPos, text, kind);
        }

        #region Skill execution

        public static void ExecuteSkill(Character caster, HexCell targetCell, SkillDefinition skill, int powerOverride = -1)
        {
            if (caster == null || targetCell == null) return;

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

            // Detonate any tactical barrels in the AoE
            foreach (var cell in affectedCells)
            {
                if (cell != null && cell.barrel != null && !cell.barrel.isDestroyed)
                    cell.barrel.Detonate(skill);
            }

            // Surface + Cloud interactions across all affected cells
            SurfaceType primaryRemainingSurface = SurfaceType.None;
            for (int i = 0; i < affectedCells.Count; i++)
            {
                var cell = affectedCells[i];
                var resolved = ResolveSurfaceInteraction(cell, skill);
                if (cell == targetCell) primaryRemainingSurface = resolved;
                if (resolved != SurfaceType.None)
                    cell.SetSurface(resolved);
            }

            // Collect unique targets in affected cells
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
                    if (skill.skillId == "pri_cleanse")
                        CureNegativeStatuses(target);
                }
                else
                {
                    int baseDmg = powerOverride > 0 ? powerOverride : caster.GetSkillPower(skill);
                    float elemMult = GetElementMultiplier(caster, target, skill);
                    float elevMult = GetElevationMultiplier(caster, target, skill);
                    bool isCrit = RollCrit(caster);
                    float critMult = isCrit ? 1.5f : 1f;

                    int finalDamage = Mathf.Max(1, Mathf.RoundToInt(baseDmg * elemMult * elevMult * critMult));
                    DealDamage(caster, target, finalDamage, skill, isCrit, elevMult);

                    if (skill != null && skill.element == SkillElement.Air && elemMult > 1.5f)
                        ApplyStatus(target, StatusEffect.Stun, 1, 0, 0.85f);
                }

                if (skill != null)
                {
                    foreach (var status in skill.statusesApplied)
                    {
                        ApplyStatus(target, status, duration: 2, intensity: StatusIntensity(status, skill.basePower), skill.statusChance);
                    }
                }
            }

            // Ensure target hex gets its declared surface if no override removed it
            if (primaryRemainingSurface != SurfaceType.None)
                targetCell.SetSurface(primaryRemainingSurface);

            PlayVfx(targetCell, skill);
        }

        private static void CureNegativeStatuses(Character target)
        {
            if (target == null) return;
            int removed = target.Statuses.RemoveAll(s =>
                s.effect == StatusEffect.Burn || s.effect == StatusEffect.Poison ||
                s.effect == StatusEffect.Chill || s.effect == StatusEffect.Stun);
            if (removed > 0)
            {
                EmitFloatingText(target.transform.position + Vector3.up * 2.1f, "CLEANSED!", "heal");
                UIBridge.PushLog($"{DisplayName(target)} was cleansed of negative statuses");
            }
        }

        private static void PlayVfx(HexCell cell, SkillDefinition skill)
        {
            if (cell == null) return;
            SoundEffectsManager.Instance?.PlayElement(skill != null ? skill.element : SkillElement.Physical);
            if (VfxManager.Instance == null) return;
            Vector3 pos = cell.SurfaceWorldPosition + Vector3.up * 0.35f;

            if (skill != null)
            {
                VfxManager.Instance.PlayBest(
                    new[] { $"skill.{skill.skillId}.hit", ElementKey(skill) },
                    pos, 2f);
                return;
            }

            VfxManager.Instance.Play("explosion", pos, 1.5f);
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

        public static void DealDamage(Character caster, Character target, int amount, SkillDefinition skill, bool isCrit = false, float elevMult = 1f)
        {
            if (target == null || target.IsDead) return;

            bool physical = skill == null || skill.element == SkillElement.Physical;
            bool brokeArmor = false;

            if (physical)
            {
                int prev = target.CurrentPhysicalArmor;
                int remaining = prev - amount;
                if (remaining < 0)
                {
                    if (prev > 0) brokeArmor = true;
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
                int prev = target.CurrentMagicArmor;
                int remaining = prev - amount;
                if (remaining < 0)
                {
                    if (prev > 0) brokeArmor = true;
                    target.CurrentMagicArmor = 0;
                    target.CurrentHealth -= -remaining;
                }
                else
                {
                    target.CurrentMagicArmor = remaining;
                }
            }

            Vector3 textPos = target.transform.position + Vector3.up * 2.0f;
            string suffix = isCrit ? " CRIT!" : "";
            EmitFloatingText(textPos, $"-{amount}{suffix}", isCrit ? "crit" : (physical ? "damage" : "magic"));

            if (elevMult > 1.05f)
            {
                int bonusPct = Mathf.RoundToInt((elevMult - 1f) * 100f);
                EmitFloatingText(textPos + Vector3.up * 0.45f, $"HIGH GROUND +{bonusPct}%", "highground");
            }
            if (brokeArmor)
            {
                EmitFloatingText(textPos + Vector3.up * 0.7f, physical ? "PHY ARMOR BROKEN" : "MAG ARMOR BROKEN", "combo");
            }

            // Visual impact juice: hit-flash + knockback jiggle + hit-react or death fall
            var targetRig = target.GetComponent<CharacterVisualRig>();
            if (targetRig != null)
                targetRig.TriggerHitFlash(caster != null ? caster.transform.position : default);

            bool killed = target.CurrentHealth <= 0;
            if (killed)
            {
                target.Die();
                if (target is Enemy && GameState.HasInstance)
                    GameState.Instance.RecordEnemyKill();
            }
            else
            {
                var hitAnimator = target.GetComponent<CharacterAnimator>();
                if (hitAnimator != null) hitAnimator.PlayHit();
            }

            if (CameraController.Instance != null)
            {
                if (isCrit || killed)
                {
                    CameraController.Instance.Shake(0.26f, 0.24f);
                    CameraController.Instance.TriggerHitstop(0.048f);
                }
                else if (brokeArmor || amount >= 18)
                {
                    CameraController.Instance.Shake(0.18f, 0.20f);
                    CameraController.Instance.TriggerHitstop(0.036f);
                }
                else
                {
                    CameraController.Instance.Shake(0.08f, 0.14f);
                }
            }

            string tag = isCrit ? " (CRIT!)" : elevMult > 1.05f ? " (High Ground)" : "";
            UIBridge.PushLog($"{DisplayName(caster)} dealt {amount}{tag} to {DisplayName(target)}");
        }

        public static void Heal(Character target, int amount)
        {
            if (target == null || target.IsDead) return;
            target.CurrentHealth = Mathf.Min(target.CurrentHealth + amount, target.MaxHealth);
            EmitFloatingText(target.transform.position + Vector3.up * 2.0f, $"+{amount}", "heal");
            UIBridge.PushLog($"{DisplayName(target)} healed for {amount}");
        }

        private static string DisplayName(Character character)
        {
            return character != null && character.data != null ? character.data.characterName : character != null ? character.name : "?";
        }

        #endregion

        #region Targeting

        public static bool TargetAllowed(SkillDefinition skill, Character caster, Character target)
        {
            if (caster == null || target == null) return false;

            bool isEnemy = target is Enemy;
            bool casterIsEnemy = caster is Enemy;

            if (skill == null)
                return isEnemy != casterIsEnemy;

            switch (skill.targetRule)
            {
                case SkillTargetRule.Self:
                    return target == caster;
                case SkillTargetRule.Ally:
                    return isEnemy == casterIsEnemy;
                case SkillTargetRule.Ground:
                    return true;
                case SkillTargetRule.Enemy:
                default:
                    return isEnemy != casterIsEnemy;
            }
        }

        public static Character FindCharacterOn(HexCell cell)
        {
            var found = FindCharactersOn(cell);
            return found.Count > 0 ? found[0] : null;
        }

        public static List<Character> FindCharactersOn(HexCell cell)
        {
            var result = new List<Character>();
            if (cell == null) return result;

            if (cell.occupant != null)
            {
                var occupant = cell.occupant.GetComponent<Character>();
                if (occupant != null && !occupant.IsDead) result.Add(occupant);
            }

            foreach (var character in Character.All)
            {
                if (character == null || character.IsDead || character.CurrentTile != cell) continue;
                if (!result.Contains(character)) result.Add(character);
            }
            return result;
        }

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

        #region Multipliers (Element + High Ground + Crit)

        public static float GetElementMultiplier(Character caster, Character target, SkillDefinition skill)
        {
            if (skill == null || target == null) return 1f;

            bool onConductive = target.CurrentTile != null &&
                (SurfaceInfo.IsConductive(target.CurrentTile.surface) || target.CurrentTile.cloud == CloudType.Steam || target.CurrentTile.cloud == CloudType.ElectrifiedSteam);
            bool isWet = target.HasStatus(StatusEffect.Wet);

            if (skill.element == SkillElement.Air && (onConductive || isWet))
                return 2f;

            // Fire deals bonus damage against Oil-soaked or Poisoned targets
            if (skill.element == SkillElement.Fire && target.CurrentTile != null &&
                (target.CurrentTile.surface == SurfaceType.Oil || target.CurrentTile.surface == SurfaceType.Poison))
                return 1.35f;

            return 1f;
        }

        /// <summary>
        /// High Ground tactical modifier for ranged skills (range >= 2):
        /// +15% per elevation level above target (up to +45%), -10% per level below (min -20%).
        /// </summary>
        public static float GetElevationMultiplier(Character caster, Character target, SkillDefinition skill)
        {
            if (caster == null || target == null || caster.CurrentTile == null || target.CurrentTile == null)
                return 1f;

            int range = skill != null ? skill.range : caster.BasicAttackRange;
            if (range < 2) return 1f;

            int diff = caster.CurrentTile.elevation - target.CurrentTile.elevation;
            if (diff > 0)
                return 1f + Mathf.Min(0.45f, diff * 0.15f);
            if (diff < 0)
                return Mathf.Max(0.80f, 1f + diff * 0.10f);
            return 1f;
        }

        public static bool RollCrit(Character caster)
        {
            if (caster == null || caster.Stats == null) return false;
            return UnityEngine.Random.value < caster.Stats.CritChance;
        }

        #endregion

        #region DOS2 Surface & Cloud Chain Reactions

        public static SurfaceType ResolveSurfaceInteraction(HexCell cell, SkillDefinition skill)
        {
            if (cell == null || skill == null) return SurfaceType.None;

            SurfaceType existing = cell.surface;
            CloudType cloud = cell.cloud;

            // --- FIRE ---
            if (skill.element == SkillElement.Fire)
            {
                if (existing == SurfaceType.Oil)
                {
                    ChainExplodeFlammable(cell, SurfaceType.Oil, skill, "OIL CHAIN EXPLOSION!");
                    return SurfaceType.Fire;
                }
                if (existing == SurfaceType.Poison || cloud == CloudType.PoisonCloud)
                {
                    ChainExplodeFlammable(cell, SurfaceType.Poison, skill, "TOXIC DETONATION!");
                    cell.SetCloud(CloudType.Smoke);
                    return SurfaceType.Fire;
                }
                if (existing == SurfaceType.Ice)
                {
                    cell.SetCloud(CloudType.Steam);
                    EmitFloatingText(cell.SurfaceWorldPosition + Vector3.up * 1.4f, "MELTED -> STEAM", "combo");
                    return SurfaceType.Water;
                }
                if (existing == SurfaceType.Water || existing == SurfaceType.ElectrifiedWater)
                {
                    cell.SetCloud(CloudType.Steam);
                    cell.SetSurface(SurfaceType.None);
                    EmitFloatingText(cell.SurfaceWorldPosition + Vector3.up * 1.4f, "STEAM CLOUD!", "combo");
                    return SurfaceType.None;
                }
                if (cloud == CloudType.Steam || cloud == CloudType.ElectrifiedSteam)
                    cell.SetCloud(CloudType.None);
            }

            // --- WATER / ICE ---
            if (skill.element == SkillElement.Water)
            {
                bool freezes = skill.surfaceApplied == SurfaceType.Ice || skill.statusesApplied.Contains(StatusEffect.Chill);
                if (existing == SurfaceType.Fire)
                {
                    cell.SetCloud(CloudType.Steam);
                    EmitFloatingText(cell.SurfaceWorldPosition + Vector3.up * 1.4f, "EXTINGUISHED -> STEAM", "combo");
                    return freezes ? SurfaceType.Ice : SurfaceType.Water;
                }
                if (freezes && (existing == SurfaceType.Water || existing == SurfaceType.ElectrifiedWater || cloud == CloudType.Steam))
                {
                    cell.SetCloud(CloudType.None);
                    EmitFloatingText(cell.SurfaceWorldPosition + Vector3.up * 1.4f, "FROZEN!", "combo");
                    return SurfaceType.Ice;
                }
            }

            // --- AIR (LIGHTNING) ---
            if (skill.element == SkillElement.Air)
            {
                if (SurfaceInfo.IsConductive(existing) || cloud == CloudType.Steam)
                {
                    ChainElectrify(cell);
                    return existing == SurfaceType.Water || existing == SurfaceType.Blood || existing == SurfaceType.ElectrifiedWater
                        ? SurfaceType.ElectrifiedWater
                        : skill.surfaceApplied;
                }
            }

            // --- POISON ---
            if (skill.element == SkillElement.Poison)
            {
                if (existing == SurfaceType.Fire)
                {
                    ChainExplodeFlammable(cell, SurfaceType.Poison, skill, "IGNITED POISON!");
                    cell.SetCloud(CloudType.Smoke);
                    return SurfaceType.Fire;
                }
                if (skill.aoeRadius > 0)
                    cell.SetCloud(CloudType.PoisonCloud);
            }

            return skill.surfaceApplied != SurfaceType.None ? skill.surfaceApplied : existing;
        }

        private static void ChainExplodeFlammable(HexCell origin, SurfaceType targetType, SkillDefinition skill, string banner)
        {
            SoundEffectsManager.Instance?.PlayExplosion();
            var chain = CollectConnected(origin, c =>
                c.surface == targetType || (targetType == SurfaceType.Poison && c.cloud == CloudType.PoisonCloud));

            var victims = new HashSet<Character>();
            foreach (var cell in chain)
            {
                cell.SetSurface(SurfaceType.Fire);
                if (cell.cloud == CloudType.PoisonCloud) cell.SetCloud(CloudType.Smoke);

                if (cell.barrel != null && !cell.barrel.isDestroyed)
                    cell.barrel.Detonate(skill);

                foreach (var n in GetCellsInRadius(cell, 1))
                {
                    foreach (var target in FindCharactersOn(n))
                    {
                        if (target != null && !target.IsDead) victims.Add(target);
                    }
                }
            }

            foreach (var victim in victims)
            {
                int blastDamage = Mathf.Max(8, Mathf.RoundToInt((skill != null ? skill.basePower : 12) * 1.4f));
                victim.CurrentHealth -= blastDamage;
                ApplyStatus(victim, StatusEffect.Burn, 2, 4, 1f);
                EmitFloatingText(victim.transform.position + Vector3.up * 2.0f, $"-{blastDamage} BLAST!", "crit");
                UIBridge.PushLog($"{DisplayName(victim)} took {blastDamage} from {banner}");
                if (victim.CurrentHealth <= 0) victim.Die();
            }

            EmitFloatingText(origin.SurfaceWorldPosition + Vector3.up * 1.6f, $"{banner} ({chain.Count} hex)", "combo");
            if (GameState.HasInstance) GameState.Instance.RecordElementalCombo();
            if (VfxManager.Instance != null)
                VfxManager.Instance.Play("explosion", origin.SurfaceWorldPosition + Vector3.up * 0.4f, 2.5f);
            if (CameraController.Instance != null)
                CameraController.Instance.Shake(0.32f);
        }

        private static void ChainElectrify(HexCell origin)
        {
            var chain = CollectConnected(origin, c =>
                SurfaceInfo.IsConductive(c.surface) || c.cloud == CloudType.Steam || c.cloud == CloudType.ElectrifiedSteam);

            foreach (var cell in chain)
            {
                if (SurfaceInfo.IsConductive(cell.surface))
                    cell.SetSurface(SurfaceType.ElectrifiedWater);
                if (cell.cloud == CloudType.Steam)
                    cell.SetCloud(CloudType.ElectrifiedSteam);

                foreach (var occupant in FindCharactersOn(cell))
                {
                    if (occupant == null || occupant.IsDead) continue;
                    ApplyStatus(occupant, StatusEffect.Wet, 2, 0, 1f);
                    if (occupant.CurrentMagicArmor <= 0)
                        ApplyStatus(occupant, StatusEffect.Stun, 1, 0, 0.7f);
                }
            }

            EmitFloatingText(origin.SurfaceWorldPosition + Vector3.up * 1.6f, $"ELECTRIFIED ({chain.Count} hex)!", "combo");
            if (GameState.HasInstance) GameState.Instance.RecordElementalCombo();
        }

        private static List<HexCell> CollectConnected(HexCell origin, Func<HexCell, bool> predicate)
        {
            var result = new List<HexCell>();
            if (origin == null) return result;

            var visited = new HashSet<HexCell> { origin };
            var queue = new Queue<HexCell>();
            queue.Enqueue(origin);

            while (queue.Count > 0 && result.Count < MaxChainHexes)
            {
                var cur = queue.Dequeue();
                result.Add(cur);
                foreach (var nb in HexGrid.GetNeighbors(cur))
                {
                    if (nb == null || visited.Contains(nb) || !predicate(nb)) continue;
                    visited.Add(nb);
                    queue.Enqueue(nb);
                }
            }
            return result;
        }

        /// <summary>Called when a character walks onto a hex or starts their turn standing on one.</summary>
        public static void OnCharacterEnterCell(Character character, HexCell cell)
        {
            if (character == null || character.IsDead || cell == null) return;

            switch (cell.surface)
            {
                case SurfaceType.Fire:
                    ApplySurfaceDamage(character, 4, false, "FIRE");
                    ApplyStatus(character, StatusEffect.Burn, 2, 4, 1f);
                    break;
                case SurfaceType.Poison:
                    ApplySurfaceDamage(character, 3, false, "POISON");
                    ApplyStatus(character, StatusEffect.Poison, 2, 3, 1f);
                    break;
                case SurfaceType.ElectrifiedWater:
                    ApplySurfaceDamage(character, 5, false, "SHOCK");
                    if (character.CurrentMagicArmor <= 0)
                        ApplyStatus(character, StatusEffect.Stun, 1, 0, 0.55f);
                    break;
                case SurfaceType.Water:
                    ApplyStatus(character, StatusEffect.Wet, 2, 0, 1f);
                    break;
                case SurfaceType.Ice:
                    ApplyStatus(character, StatusEffect.Chill, 1, 0, 0.8f);
                    break;
            }

            if (cell.cloud == CloudType.PoisonCloud)
            {
                ApplySurfaceDamage(character, 3, false, "TOXIC CLOUD");
                ApplyStatus(character, StatusEffect.Poison, 2, 3, 1f);
            }
            else if (cell.cloud == CloudType.ElectrifiedSteam)
            {
                ApplySurfaceDamage(character, 4, false, "STORM CLOUD");
                if (character.CurrentMagicArmor <= 0)
                    ApplyStatus(character, StatusEffect.Stun, 1, 0, 0.6f);
            }
            else if (cell.cloud == CloudType.Steam)
            {
                ApplyStatus(character, StatusEffect.Wet, 2, 0, 1f);
            }
        }

        private static void ApplySurfaceDamage(Character target, int amount, bool physical, string label)
        {
            if (target == null || target.IsDead) return;
            if (!physical)
            {
                int rem = target.CurrentMagicArmor - amount;
                if (rem < 0)
                {
                    target.CurrentMagicArmor = 0;
                    target.CurrentHealth -= -rem;
                }
                else
                {
                    target.CurrentMagicArmor = rem;
                }
            }
            else
            {
                target.CurrentHealth -= amount;
            }
            EmitFloatingText(target.transform.position + Vector3.up * 2.1f, $"-{amount} {label}", "magic");
            if (target.CurrentHealth <= 0) target.Die();
        }

        #endregion

        #region Statuses

        public static int StatusIntensity(StatusEffect effect, int skillPower)
        {
            switch (effect)
            {
                case StatusEffect.Burn: return Mathf.Max(3, skillPower / 3);
                case StatusEffect.Poison: return Mathf.Max(2, skillPower / 4);
                default: return 0;
            }
        }

        public static void ApplyStatus(Character target, StatusEffect effect, int duration, int intensity, float chance)
        {
            if (target == null || effect == StatusEffect.None) return;
            if (chance < 1f && UnityEngine.Random.value > chance) return;
            target.AddStatus(effect, Mathf.Max(1, duration), intensity);
            EmitFloatingText(target.transform.position + Vector3.up * 2.35f, effect.ToString().ToUpperInvariant(), "status");
        }

        public static bool TickStatuses(Character character)
        {
            if (character == null) return false;

            bool stunned = character.HasStatus(StatusEffect.Stun);

            for (int i = character.Statuses.Count - 1; i >= 0; i--)
            {
                var status = character.Statuses[i];

                if ((status.effect == StatusEffect.Burn || status.effect == StatusEffect.Poison) && status.intensity > 0)
                {
                    character.CurrentHealth -= status.intensity;
                    EmitFloatingText(character.transform.position + Vector3.up * 2.0f, $"-{status.intensity} {status.effect}", "magic");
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

            if (!character.IsDead && character.CurrentTile != null)
                OnCharacterEnterCell(character, character.CurrentTile);

            return stunned;
        }

        #endregion
    }
}
