using UnityEngine;
using System;
using Scripts.Entities.Class;
using System.Collections.Generic;
using ProjectDungeons.RPG;

public class Character : MonoBehaviour
{
    public CharacterData data;

    // Registry of all live characters (avoids FindObjectsOfType in hot paths)
    private static readonly List<Character> allCharacters = new List<Character>();
    public static IReadOnlyList<Character> All => allCharacters;

    /// <summary>Active status effects (burn, wet, stun...).</summary>
    public List<StatusEffectInstance> Statuses { get; } = new List<StatusEffectInstance>();

    public bool HasStatus(StatusEffect effect) => Statuses.Exists(s => s.effect == effect);

    public void AddStatus(StatusEffect effect, int duration, int intensity)
    {
        if (effect == StatusEffect.None) return;
        var existing = Statuses.Find(s => s.effect == effect);
        if (existing != null)
        {
            existing.remainingTurns = Mathf.Max(existing.remainingTurns, duration);
            existing.intensity = Mathf.Max(existing.intensity, intensity);
        }
        else
        {
            Statuses.Add(new StatusEffectInstance { effect = effect, remainingTurns = duration, intensity = intensity });
        }
    }

    /// <summary>Per-instance DOS2-style stat block (attributes, XP, gear modifiers).</summary>
    public CharacterStats Stats { get; private set; }

    /// <summary>Stats-only equipment (two weapon slots + three armor pieces).</summary>
    public Equipment Equipment { get; set; }

    // Skill knowledge & loadout (Phase 1 data model; execution lands in combat v2)
    private readonly List<SkillDefinition> learnedSkills = new List<SkillDefinition>();
    private readonly List<SkillDefinition> equippedSkills = new List<SkillDefinition>();

    /// <summary>Every skill this character knows.</summary>
    public IReadOnlyList<SkillDefinition> LearnedSkills => learnedSkills;

    /// <summary>Skills currently equipped in the loadout (max <see cref="MaxEquippedSkills"/>).</summary>
    public IReadOnlyList<SkillDefinition> EquippedSkills => equippedSkills;
    
    // Current stats with properties to handle UI updates
    private int currentHealth;
    private int currentPhysicalArmor;
    private int currentMagicArmor;
    private int currentActionPoints;
    private int currentMovementPoints;
    private int maxMovementPoints;  // Store the max movement points
    
    // Skill cooldowns (index 0 = basic attack, equipped skills use the dictionary)
    private int basicAttackCurrentCooldown;
    private readonly Dictionary<SkillDefinition, int> skillCooldowns = new Dictionary<SkillDefinition, int>();

    public bool IsDead { get; private set; }

    public HexCell CurrentTile { get; set; }
    public int MovementPoints
    {
        get => currentMovementPoints;
        set
        {
            currentMovementPoints = Mathf.Clamp(value, 0, maxMovementPoints);
        }
    }

    public int MaxMovementPoints => maxMovementPoints;  // Add getter for max movement points

    // Progression passthrough to the DOS2-style stat block
    public int Level => Stats != null ? Stats.Level : data != null ? data.level : 1;
    public int XP => Stats != null ? Stats.Experience : 0;
    public int XpToNextLevel => Stats != null ? Stats.XpToNextLevel : 1;
    public int AttributePoints => Stats != null ? Stats.AttributePoints : 0;

    public int ActionPoints
    {
        get => currentActionPoints;
        set => currentActionPoints = Mathf.Clamp(value, 0, MaxActionPoints);
    }

    // Derived max stats come from the DOS2-style stat block
    public int MaxHealth => Stats != null ? Stats.MaxVitality : data != null ? data.maxHealth : 1;
    public int MaxPhysicalArmor => Stats != null ? Stats.TotalPhysicalArmor + data.maxPhysicalArmor : data.maxPhysicalArmor;
    public int MaxMagicArmor => Stats != null ? Stats.TotalMagicArmor + data.maxMagicArmor : data.maxMagicArmor;
    public int Initiative => Stats != null ? Stats.Initiative : data.initiative;
    public int MaxActionPoints => Stats != null ? Stats.MaxActionPoints : 4;
    public int MaxEquippedSkills => Stats != null ? Stats.MaxEquippedSkills : 3;

    // Public properties with UI update triggers
    public int CurrentHealth
    {
        get => currentHealth;
        set => currentHealth = Mathf.Clamp(value, 0, MaxHealth);
    }

    public int CurrentPhysicalArmor
    {
        get => currentPhysicalArmor;
        set => currentPhysicalArmor = Mathf.Clamp(value, 0, MaxPhysicalArmor);
    }

    public int CurrentMagicArmor
    {
        get => currentMagicArmor;
        set => currentMagicArmor = Mathf.Clamp(value, 0, MaxMagicArmor);
    }

    private const int MOVEMENT_POINTS_PER_TURN = 2; // Now characters can only move 2 hexes per turn

    protected virtual void Awake()
    {
        InitializeCharacter();
    }

    protected virtual void Start()
    {
        StartCoroutine(AlignModelToGroundRoutine());
    }

    private System.Collections.IEnumerator AlignModelToGroundRoutine()
    {
        yield return null;
        if (this == null || transform.childCount == 0) yield break;

        var model = transform.GetChild(0);
        float minFootY = float.MaxValue;
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "toes.l" || t.name == "toes.r" || t.name == "foot.l" || t.name == "foot.r")
                minFootY = Mathf.Min(minFootY, t.position.y);
        }
        if (minFootY == float.MaxValue)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                minFootY = Mathf.Min(minFootY, r.bounds.min.y);
        }

        if (minFootY < float.MaxValue)
        {
            float delta = (transform.position.y + 0.02f) - minFootY;
            if (Mathf.Abs(delta) > 0.04f && Mathf.Abs(delta) < 1.2f)
            {
                var lp = model.localPosition;
                lp.y += delta;
                model.localPosition = lp;
            }
        }
    }

    private void OnEnable()
    {
        // Registry lives in OnEnable so derived classes that define their own
        // Awake (e.g. Enemy) cannot hide it.
        if (!allCharacters.Contains(this)) allCharacters.Add(this);
    }

    private void OnDisable()
    {
        allCharacters.Remove(this);
    }

    private void OnDestroy()
    {
        allCharacters.Remove(this);
    }

    public virtual void Initialize(CharacterData characterData)
    {
        data = characterData;
        InitializeCharacter();
    }

    public virtual void InitializeCharacter()
    {
        if (data == null)
        {
            Debug.LogWarning($"{name}: CharacterData is null, skipping initialization.", this);
            return;
        }

        // Build a fresh per-instance stat block (never mutate the shared asset)
        Stats = data.CreateStats();

        // Equipment: keep existing gear if already initialized (runtime-safe), else apply starting gear
        if (Equipment == null)
        {
            Equipment = new Equipment();
            EquipStartingGear();
        }
        RefreshStatsFromEquipment();

        // Apply the starting skill loadout from the data asset
        learnedSkills.Clear();
        equippedSkills.Clear();
        foreach (var skill in data.startingSkills)
        {
            if (skill != null) learnedSkills.Add(skill);
        }
        foreach (var skill in data.startingEquipped)
        {
            if (skill != null && learnedSkills.Contains(skill) && equippedSkills.Count < MaxEquippedSkills)
                equippedSkills.Add(skill);
        }

        // Initialize all stats first
        currentHealth = MaxHealth;
        currentPhysicalArmor = MaxPhysicalArmor;
        currentMagicArmor = MaxMagicArmor;
        maxMovementPoints = data.movementPoints;
        currentMovementPoints = maxMovementPoints;
        currentActionPoints = MaxActionPoints;
        
        // Initialize all cooldowns
        basicAttackCurrentCooldown = 0;
        skillCooldowns.Clear();

        // Then update the properties to ensure proper clamping
        CurrentHealth = currentHealth;
        CurrentPhysicalArmor = currentPhysicalArmor;
        CurrentMagicArmor = currentMagicArmor;
        MovementPoints = currentMovementPoints;
    }

    /// <summary>Range of the basic attack (melee 1; ranged enemies use their preferred range).</summary>
    public virtual int BasicAttackRange => 1;

    /// <summary>
    /// Uses the skill at the given loadout index on a target. Index 0 is the
    /// basic attack; indices 1+ map to <see cref="EquippedSkills"/>. Spends AP,
    /// applies damage scaled by the skill's attribute, and puts the skill on
    /// cooldown.
    /// </summary>
    public void UseSkill(int skillIndex, Character target)
    {
        if (target == null) return;
        // Enemies resolve instantly — their turn ends right after the action.
        UseSkillOnCell(skillIndex, target.CurrentTile, delayImpact: false);
    }

    /// <summary>
    /// Executes a skill (or basic attack) at a target hex through the combat
    /// system: range check, AP spend, cooldown, attack animation, then a
    /// short cast delay before the damage lands (impact timing). Pass
    /// delayImpact:false for instant resolution (AI).
    /// </summary>
    public bool UseSkillOnCell(int skillIndex, HexCell targetCell, bool delayImpact = true)
    {
        if (targetCell == null || IsDead || CurrentTile == null)
        {
            Debug.LogWarning($"[Combat] {data.characterName}: UseSkillOnCell rejected (null target/tile/dead)");
            return false;
        }
        if (!CanUseSkill(skillIndex))
        {
            Debug.LogWarning($"[Combat] {data.characterName}: CanUseSkill({skillIndex}) = false (AP={ActionPoints})");
            return false;
        }

        SkillDefinition skill = skillIndex == 0 ? null : GetEquippedSkill(skillIndex - 1);
        int range = skillIndex == 0 ? BasicAttackRange : skill.range;
        if (HexDistance(CurrentTile, targetCell) > range)
        {
            Debug.LogWarning($"[Combat] {data.characterName}: target out of range ({HexDistance(CurrentTile, targetCell)} > {range})");
            return false;
        }

        int apCost = GetSkillActionPointCost(skillIndex);
        if (!TrySpendActionPoints(apCost)) return false;

        if (skillIndex == 0)
            basicAttackCurrentCooldown = 1;
        else
            skillCooldowns[skill] = skill.cooldown;

        // Face target smoothly, play attack animation, and add melee lunge anticipation
        var animator = GetComponent<CharacterAnimator>();
        if (animator != null && !IsDead)
        {
            animator.FacePosition(targetCell.transform.position);
            animator.PlayAttack();
        }
        if (range <= 1)
        {
            var rig = GetComponent<CharacterVisualRig>();
            if (rig != null) rig.TriggerAttackLunge(targetCell.transform.position);
        }

        // Presentation: cast VFX at the caster, projectile during the cast window
        if (VfxManager.Instance != null && skill != null)
        {
            VfxManager.Instance.PlayBest(
                new[] { $"skill.{skill.skillId}.cast", ElementVfxKey(skill) },
                transform.position + Vector3.up * 0.8f, 1.2f);
        }

        float delay = skillIndex == 0 ? 0.35f : skill != null ? skill.castTime : 0.35f;
        if (delayImpact && delay > 0f)
        {
            if (VfxManager.Instance != null && skill != null && skill.aoeRadius == 0 && targetCell != null)
            {
                VfxManager.Instance.PlayProjectile(
                    new[] { $"skill.{skill.skillId}.projectile" },
                    transform.position, targetCell.transform.position, delay);
            }
            StartCoroutine(ExecuteSkillDelayed(skillIndex, targetCell, skill, delay));
        }
        else
        {
            ExecuteSkillNow(skillIndex, targetCell, skill);
        }
        return true;
    }

    private static string ElementVfxKey(SkillDefinition skill)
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

    private System.Collections.IEnumerator ExecuteSkillDelayed(int skillIndex, HexCell targetCell, SkillDefinition skill, float delay)
    {
        yield return new WaitForSeconds(delay);
        ExecuteSkillNow(skillIndex, targetCell, skill);
    }

    private void ExecuteSkillNow(int skillIndex, HexCell targetCell, SkillDefinition skill)
    {
        if (IsDead || targetCell == null) return;
        if (skillIndex == 0)
            CombatSystem.ExecuteSkill(this, targetCell, null, GetBasicAttackPower());
        else
            CombatSystem.ExecuteSkill(this, targetCell, skill);
    }

    /// <summary>Axial hex distance between two cells.</summary>
    public static int HexDistance(HexCell a, HexCell b)
    {
        if (a == null || b == null) return int.MaxValue;
        return (Mathf.Abs(a.q - b.q)
                + Mathf.Abs(a.q + a.r - b.q - b.r)
                + Mathf.Abs(a.r - b.r)) / 2;
    }

    /// <summary>Basic attack power: weapon damage scaled by the weapon's attribute.</summary>
    public int GetBasicAttackPower()
    {
        float baseDamage = data != null ? data.attackDamage : 5;
        if (Equipment != null)
        {
            var weapon = Equipment.GetPrimaryWeapon();
            if (weapon != null)
            {
                int bonus = Equipment.mainHand != null && Equipment.mainHand.definition == weapon
                    ? Equipment.mainHand.upgradeLevel * 3
                    : (Equipment.offHand != null && Equipment.offHand.definition == weapon ? Equipment.offHand.upgradeLevel * 3 : 0);
                baseDamage = weapon.baseDamage + bonus;
            }
        }
        var scaling = Equipment != null && Equipment.GetPrimaryWeapon() != null
            ? Equipment.GetPrimaryWeapon().scalingAttribute
            : AttributeType.Strength;
        return Mathf.Max(1, Mathf.RoundToInt(baseDamage * (Stats != null ? Stats.GetDamageMultiplier(scaling) : 1f)));
    }

    /// <summary>Skill power: basePower * (1 + 5% * scalingAttribute) — DOS2-style.</summary>
    public int GetSkillPower(SkillDefinition skill)
    {
        if (skill == null) return 0;
        return Mathf.Max(1, Mathf.RoundToInt(skill.basePower * (Stats != null ? Stats.GetDamageMultiplier(skill.scalingAttribute) : 1f)));
    }

    /// <summary>Which armor pool a skill hits (Physical => phys armor, elements => magic armor, Heal => heals).</summary>
    public static SkillType GetSkillDamageType(SkillDefinition skill)
    {
        if (skill == null) return SkillType.PhysicalAttack;
        if (skill.powerType == SkillPowerType.Heal) return SkillType.Heal;
        return skill.element == SkillElement.Physical ? SkillType.PhysicalAttack : SkillType.MagicalAttack;
    }

    /// <summary>Spends action points if enough are available.</summary>
    public bool TrySpendActionPoints(int cost)
    {
        if (cost < 0 || currentActionPoints < cost) return false;
        currentActionPoints -= cost;
        EventManager.Instance?.Trigger(GameEvents.ON_CHARACTER_STAT_INFO_CHANGED, this, EventArgs.Empty);
        return true;
    }

    public void RestoreActionPoints(int amount)
    {
        if (amount <= 0) return;
        currentActionPoints = Mathf.Clamp(currentActionPoints + amount, 0, MaxActionPoints);
        EventManager.Instance?.Trigger(GameEvents.ON_CHARACTER_STAT_INFO_CHANGED, this, EventArgs.Empty);
    }

    /// <summary>
    /// Explicit registry registration for headless tests/tools. In play mode
    /// characters register themselves via OnEnable.
    /// </summary>
    public void RegisterInRegistry()
    {
        if (!allCharacters.Contains(this)) allCharacters.Add(this);
    }

    /// <summary>Kills the character (public so the combat system can resolve death).</summary>
    public void Die()
    {        if (IsDead) return; // Prevent multiple deaths
        
        IsDead = true;

        // Free the hex
        if (CurrentTile != null && CurrentTile.occupant == gameObject)
            CurrentTile.occupant = null;

        // Play death animation if available
        CharacterAnimator animator = GetComponent<CharacterAnimator>();
        if (animator != null)
        {
            animator.Die();
        }

        // Fade the model out while the death animation plays (no rotation hack —
        // the animator already handles the death pose)
        Transform modelTransform = transform.childCount > 0 ? transform.GetChild(0) : null;
        if (modelTransform != null)
        {
            StartCoroutine(FadeOutModel(modelTransform.gameObject));
        }

        // Disable character components but keep the GameObject
        var collider = GetComponent<Collider>();
        if (collider != null)
        {
            collider.enabled = false;
        }

        var movement = GetComponent<CharacterMovement>();
        if (movement != null)
        {
            movement.enabled = false;
        }

        // Remove outline if present
        var outline = GetComponent<Outline>();
        if (outline != null)
        {
            outline.enabled = false;
        }

        // Notify GameManager about death (guarded for headless/tests)
        if (GameManager.Instance != null)
            GameManager.Instance.HandleCharacterDeath(this);
    }

    private System.Collections.IEnumerator FadeOutModel(GameObject model)
    {
        // Let the full death fall animation play out cleanly before dissolving
        yield return new WaitForSeconds(1.35f);
        if (model == null) yield break;

        var rig = GetComponent<CharacterVisualRig>();
        float duration = 0.9f;
        float elapsed = 0f;

        if (rig != null)
        {
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                rig.SetFadeAlpha(1f - Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            model.SetActive(false);
            yield break;
        }

        // Fallback for models without CharacterVisualRig
        var renderers = model.GetComponentsInChildren<Renderer>();
        var materials = new List<Material>();
        foreach (var renderer in renderers)
        {
            foreach (var material in renderer.materials)
            {
                if (material.HasProperty("_Surface"))
                {
                    material.SetFloat("_Surface", 1f);
                    material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    material.SetInt("_ZWrite", 0);
                    material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    material.renderQueue = 3000;
                }
                materials.Add(material);
            }
        }

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float alpha = 1f - Mathf.Clamp01(elapsed / duration);
            foreach (var material in materials)
            {
                if (material.HasProperty("_BaseColor"))
                {
                    Color c = material.GetColor("_BaseColor");
                    c.a = alpha;
                    material.SetColor("_BaseColor", c);
                }
            }
            yield return null;
        }

        model.SetActive(false);
    }

    public virtual void StartTurn()
    {
        MovementPoints = maxMovementPoints;
        ActionPoints = MaxActionPoints;

        if (HasStatus(StatusEffect.Chill))
            MovementPoints = Mathf.Max(1, MovementPoints - 1);

        // Tick DoTs/statuses + surface hazards; a stunned character loses their turn
        bool stunned = CombatSystem.TickStatuses(this);
        if (stunned)
        {
            ActionPoints = 0;
            MovementPoints = 0;
        }

        // Reduce cooldowns
        if (basicAttackCurrentCooldown > 0) basicAttackCurrentCooldown--;
        foreach (var key in new List<SkillDefinition>(skillCooldowns.Keys))
        {
            skillCooldowns[key] = Mathf.Max(0, skillCooldowns[key] - 1);
            if (skillCooldowns[key] <= 0) skillCooldowns.Remove(key);
        }
    }

    public bool CanUseSkill(int skillNumber)
    {
        if (IsDead) return false;
        if (skillNumber == 0) return currentActionPoints >= 2 && basicAttackCurrentCooldown <= 0;

        SkillDefinition skill = GetEquippedSkill(skillNumber - 1);
        if (skill == null) return false;
        return currentActionPoints >= skill.apCost && GetSkillCooldown(skillNumber) <= 0;
    }

    public int GetSkillCooldown(int skillIndex)
    {
        if (skillIndex == 0) return basicAttackCurrentCooldown;
        SkillDefinition skill = GetEquippedSkill(skillIndex - 1);
        return skill != null && skillCooldowns.TryGetValue(skill, out int cooldown) ? cooldown : 0;
    }

    /// <summary>The AP cost of the skill at a loadout index (2 for basic attack).</summary>
    public int GetSkillActionPointCost(int skillIndex)
    {
        if (skillIndex == 0) return 2;
        SkillDefinition skill = GetEquippedSkill(skillIndex - 1);
        return skill != null ? skill.apCost : 0;
    }

    #region Skill Knowledge & Loadout
    /// <summary>Adds a skill to the character's learned list (no duplicates).</summary>
    public bool LearnSkill(SkillDefinition skill)
    {
        if (skill == null || learnedSkills.Contains(skill)) return false;
        learnedSkills.Add(skill);
        return true;
    }

    /// <summary>Replaces the learned skill list (state restore).</summary>
    public void SetLearnedSkills(IEnumerable<SkillDefinition> skills)
    {
        learnedSkills.Clear();
        if (skills == null) return;
        foreach (var skill in skills)
        {
            if (skill != null && !learnedSkills.Contains(skill)) learnedSkills.Add(skill);
        }
    }

    /// <summary>Replaces the equipped loadout, clamped to the slot cap (state restore).</summary>
    public void SetEquippedSkills(IEnumerable<SkillDefinition> skills)
    {
        equippedSkills.Clear();
        if (skills == null) return;
        foreach (var skill in skills)
        {
            if (skill != null && learnedSkills.Contains(skill) && equippedSkills.Count < MaxEquippedSkills)
                equippedSkills.Add(skill);
        }
    }

    /// <summary>Restores vitals; -1 means full (state restore).</summary>
    public void RestoreVitals(int health, int physicalArmor, int magicArmor)
    {
        CurrentHealth = health >= 0 ? health : MaxHealth;
        CurrentPhysicalArmor = physicalArmor >= 0 ? physicalArmor : MaxPhysicalArmor;
        CurrentMagicArmor = magicArmor >= 0 ? magicArmor : MaxMagicArmor;
    }

    /// <summary>Equips a learned skill into a free loadout slot.</summary>
    public bool EquipSkill(SkillDefinition skill)
    {
        if (skill == null || !learnedSkills.Contains(skill)) return false;
        if (equippedSkills.Contains(skill)) return true;
        if (equippedSkills.Count >= MaxEquippedSkills) return false;
        equippedSkills.Add(skill);
        return true;
    }

    /// <summary>Removes a skill from the loadout (stays learned).</summary>
    public bool UnequipSkill(SkillDefinition skill)
    {
        return equippedSkills.Remove(skill);
    }

    /// <summary>Returns the equipped skill at the given loadout index, or null.</summary>
    public SkillDefinition GetEquippedSkill(int index)
    {
        return index >= 0 && index < equippedSkills.Count ? equippedSkills[index] : null;
    }

    #endregion

    #region Progression

    /// <summary>Adds experience; levels up as needed. Returns levels gained.</summary>
    public int AddExperience(int amount)
    {
        if (Stats == null) return 0;
        int levels = Stats.AddExperience(amount);
        if (levels > 0)
        {
            // Level-ups fully restore vitals (fresh power, DOS2-style).
            RestoreVitals(-1, -1, -1);
        }
        EventManager.Instance.Trigger(GameEvents.ON_CHARACTER_STAT_INFO_CHANGED, this, EventArgs.Empty);
        return levels;
    }

    /// <summary>Spends one unspent attribute point on an attribute.</summary>
    public bool SpendAttributePoint(AttributeType type)
    {
        if (Stats == null || !Stats.SpendAttributePoint(type)) return false;
        EventManager.Instance.Trigger(GameEvents.ON_CHARACTER_STAT_INFO_CHANGED, this, EventArgs.Empty);
        return true;
    }

    #endregion

    #region Equipment

    /// <summary>
    /// Re-applies all gear stat modifiers to the stat block. Call after any
    /// equip/unequip so derived stats (armor, damage, initiative...) update.
    /// </summary>
    public void RefreshStatsFromEquipment()
    {
        if (Stats == null || Equipment == null) return;
        Stats.ClearModifiers();
        foreach (var modifier in Equipment.GetAllModifiers())
        {
            Stats.AddModifier(modifier);
        }
    }

    private void EquipStartingGear()
    {
        if (data.startingMainHand != null)
            Equipment.EquipDirect(new ItemInstance { definition = data.startingMainHand, quality = ItemQuality.Common });
        if (data.startingOffHand != null)
            Equipment.EquipDirect(new ItemInstance { definition = data.startingOffHand, quality = ItemQuality.Common });
        if (data.startingHead != null)
            Equipment.EquipDirect(new ItemInstance { definition = data.startingHead, quality = ItemQuality.Common });
        if (data.startingChest != null)
            Equipment.EquipDirect(new ItemInstance { definition = data.startingChest, quality = ItemQuality.Common });
        if (data.startingFeet != null)
            Equipment.EquipDirect(new ItemInstance { definition = data.startingFeet, quality = ItemQuality.Common });
    }

    #endregion
} 