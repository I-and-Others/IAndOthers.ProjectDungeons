using System;
using System.Collections.Generic;
using UnityEngine;
using ProjectDungeons.RPG;

/// <summary>
/// Serializable snapshot of one party member that survives scene changes
/// (town &lt;-&gt; journey). Written from / applied to a live <see cref="Character"/>
/// by the spawn flow (WorldSettingManager).
/// </summary>
[Serializable]
public class PartyMemberState
{
    public CharacterData data;

    // Progression
    public int level = 1;
    public int xp;
    public int attributePoints;
    public int skillPoints = 1;

    /// <summary>Attribute points spent on top of the data asset's base values (never mutates the asset).</summary>
    public int[] attributeBonuses = new int[6];

    // Skill tree unlocked node IDs (tier 1 root auto-unlocked on creation)
    public List<string> unlockedTreeNodes = new List<string>();

    // Skill knowledge & loadout
    public List<SkillDefinition> learnedSkills = new List<SkillDefinition>();
    public List<SkillDefinition> equippedSkills = new List<SkillDefinition>();

    // Equipment (stats-only gear)
    public ItemInstance mainHand;
    public ItemInstance offHand;
    public ItemInstance head;
    public ItemInstance chest;
    public ItemInstance feet;

    // Vitals carried between scenes (-1 = full on next spawn)
    public int currentHealth = -1;
    public int currentPhysicalArmor = -1;
    public int currentMagicArmor = -1;

    /// <summary>Builds an Equipment from the stored slots.</summary>
    public Equipment BuildEquipment()
    {
        var equipment = new Equipment();
        equipment.mainHand = mainHand;
        equipment.offHand = offHand;
        equipment.head = head;
        equipment.chest = chest;
        equipment.feet = feet;
        return equipment;
    }

    /// <summary>Ensures the class Tier-1 root node is unlocked at game start.</summary>
    public void EnsureRootTreeNode()
    {
        if (data == null) return;
        string rootId = SkillTreeLibrary.GetRootNodeId(data.characterType);
        if (!string.IsNullOrEmpty(rootId) && !unlockedTreeNodes.Contains(rootId))
            unlockedTreeNodes.Add(rootId);
    }

    public int GetTreeStatFlat(StatType stat)
    {
        if (data == null) return 0;
        EnsureRootTreeNode();
        int total = 0;
        foreach (string nodeId in unlockedTreeNodes)
        {
            var node = SkillTreeLibrary.FindNode(data.characterType, nodeId);
            if (node != null && node.isPassive && node.passiveBonus.stat == stat)
                total += node.passiveBonus.flat;
        }
        return total;
    }

    public int GetEffectiveMaxEquippedSkills()
    {
        int memory = data != null ? data.memory + attributeBonuses[(int)AttributeType.Memory] : 10;
        int bonusSlots = GetTreeStatFlat(StatType.MaxEquippedSkills);
        return Mathf.Clamp(
            CharacterStats.BaseEquippedSkillSlots + Mathf.Max(0, memory - 10) / 8 + bonusSlots,
            0, CharacterStats.MaxEquippedSkillSlots);
    }

    /// <summary>Applies this snapshot onto a live character (spawn flow).</summary>
    public void ApplyTo(Character character)
    {
        if (character == null || data == null) return;

        EnsureRootTreeNode();
        character.data = data;
        character.InitializeCharacter(); // builds Stats + default loadout from the data asset

        // Override with the persisted progression
        character.Stats.SetLevel(level);
        character.Stats.SetExperience(xp);
        character.Stats.SetUnspentAttributePoints(attributePoints);

        // Spent attribute points (stored on the member, never on the shared asset)
        for (int i = 0; i < attributeBonuses.Length && i < 6; i++)
        {
            if (attributeBonuses[i] != 0)
                character.Stats.SetBaseAttribute((AttributeType)i, data.GetBaseAttributeValue((AttributeType)i) + attributeBonuses[i]);
        }

        character.Equipment = BuildEquipment();
        character.RefreshStatsFromEquipment();

        // Apply skill tree passive bonuses after equipment refresh (so MaxEquippedSkills / MaxVitality / AP apply cleanly)
        foreach (string nodeId in unlockedTreeNodes)
        {
            var node = SkillTreeLibrary.FindNode(data.characterType, nodeId);
            if (node == null) continue;
            if (node.isPassive && (node.passiveBonus.flat != 0 || !Mathf.Approximately(node.passiveBonus.percent, 0f)))
                character.Stats.AddModifier(node.passiveBonus);
        }

        character.SetLearnedSkills(learnedSkills);
        character.SetEquippedSkills(equippedSkills);

        character.RestoreVitals(currentHealth, currentPhysicalArmor, currentMagicArmor);
    }

    /// <summary>Captures a live character into this snapshot (scene exit flow).</summary>
    public void SyncFrom(Character character)
    {
        if (character == null) return;

        data = character.data;
        int levelsGained = Mathf.Max(0, character.Level - level);
        skillPoints += levelsGained;
        level = character.Level;
        xp = character.XP;
        attributePoints = character.AttributePoints;

        // Capture spent attribute points as deltas against the asset's base values
        if (character.Stats != null && data != null)
        {
            for (int i = 0; i < 6; i++)
                attributeBonuses[i] = character.Stats.GetBaseAttribute((AttributeType)i) - data.GetBaseAttributeValue((AttributeType)i);
        }

        learnedSkills = new List<SkillDefinition>(character.LearnedSkills);
        equippedSkills = new List<SkillDefinition>(character.EquippedSkills);

        if (character.Equipment != null)
        {
            mainHand = character.Equipment.mainHand;
            offHand = character.Equipment.offHand;
            head = character.Equipment.head;
            chest = character.Equipment.chest;
            feet = character.Equipment.feet;
        }

        currentHealth = character.CurrentHealth;
        currentPhysicalArmor = character.CurrentPhysicalArmor;
        currentMagicArmor = character.CurrentMagicArmor;
    }
}

/// <summary>Guild Hall bounty / quest contract tracked across expeditions.</summary>
[Serializable]
public class QuestState
{
    public string id;
    public string title;
    public string description;
    public string kind;          // "kills" | "combo" | "flawless" | "victory"
    public int targetCount = 1;
    public int progress = 0;
    public int goldReward = 75;
    public ItemQuality rewardQuality = ItemQuality.Rare;
    public bool accepted;
    public bool claimed;

    public bool IsCompleted => progress >= targetCount;
}

/// <summary>
/// Persistent cross-scene game state: gold, inventory, party roster, shops,
/// guild quests, and journey results.
/// </summary>
public class GameState : MonoBehaviour
{
    private static GameState instance;
    private static bool applicationQuitting;

    public static bool HasInstance => !applicationQuitting && instance != null;

    public static GameState Instance
    {
        get
        {
            if (applicationQuitting) return null;
            if (instance == null)
            {
                var go = new GameObject("GameState");
                instance = go.AddComponent<GameState>();
                if (Application.isPlaying)
                    DontDestroyOnLoad(go);
            }
            return instance;
        }
    }

    /// <summary>Party-wide gold + items.</summary>
    public Inventory inventory = new Inventory();

    /// <summary>Persistent party roster (one entry per hero).</summary>
    public List<PartyMemberState> party = new List<PartyMemberState>();

    /// <summary>Journey bookkeeping (filled by the town/journey loop).</summary>
    public string lastJourneyResult = "";
    public bool lastJourneyVictory;

    /// <summary>Market stock regenerated each town visit (legacy combined + specialized shops).</summary>
    public List<ItemInstance> marketStock = new List<ItemInstance>();
    public List<ItemInstance> armoryStock = new List<ItemInstance>();
    public List<ItemInstance> apothecaryStock = new List<ItemInstance>();

    /// <summary>Guild Hall contracts &amp; bounties.</summary>
    public List<QuestState> quests = new List<QuestState>();

    /// <summary>Inn buffs active for the NEXT journey ("well_rested", "iron_skin"). Cleared when a journey ends.</summary>
    public List<string> journeyBuffs = new List<string>();

    /// <summary>Shows the title/main menu overlay on first launch in Town.</summary>
    public bool showMainMenu = true;

    private bool starterFundsGranted;

    public event Action OnStateChanged;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnApplicationQuit()
    {
        applicationQuitting = true;
    }

    /// <summary>Ensures the singleton exists (safe to call from any scene).</summary>
    public static void EnsureExists()
    {
        _ = Instance;
    }

    public void NotifyChanged()
    {
        OnStateChanged?.Invoke();
    }

    #region Party

    /// <summary>Creates a fresh party member state from a CharacterData asset with Basic (Common) starting gear.</summary>
    public PartyMemberState CreateMember(CharacterData data)
    {
        var member = new PartyMemberState { data = data };
        if (data != null)
        {
            member.level = data.level;
            member.xp = data.experience;
            member.learnedSkills = new List<SkillDefinition>(data.startingSkills);
            member.equippedSkills = new List<SkillDefinition>(data.startingEquipped);
            member.EnsureRootTreeNode();

            // Equip Basic (Common) starting gear immediately so heroes never start empty in Town!
            var starter = ItemLibrary.GetStarterGear(data.characterType);
            var mainDef = data.startingMainHand != null ? data.startingMainHand : starter.mainHand;
            var offDef = data.startingOffHand != null ? data.startingOffHand : starter.offHand;
            var headDef = data.startingHead != null ? data.startingHead : starter.head;
            var chestDef = data.startingChest != null ? data.startingChest : starter.chest;
            var feetDef = data.startingFeet != null ? data.startingFeet : starter.feet;

            if (mainDef != null) member.mainHand = new ItemInstance { definition = mainDef, quality = ItemQuality.Common };
            if (offDef != null) member.offHand = new ItemInstance { definition = offDef, quality = ItemQuality.Common };
            if (headDef != null) member.head = new ItemInstance { definition = headDef, quality = ItemQuality.Common };
            if (chestDef != null) member.chest = new ItemInstance { definition = chestDef, quality = ItemQuality.Common };
            if (feetDef != null) member.feet = new ItemInstance { definition = feetDef, quality = ItemQuality.Common };
        }
        party.Add(member);
        EnsureStarterFundsAndQuests();
        NotifyChanged();
        return member;
    }

    public void EnsureStarterFundsAndQuests()
    {
        if (!starterFundsGranted)
        {
            starterFundsGranted = true;
            if (inventory.gold < 120) inventory.AddGold(120 - inventory.gold);
            var consumables = ItemLibrary.GetConsumables();
            if (consumables.Count > 0 && inventory.Items.Count == 0)
            {
                inventory.AddItem(new ItemInstance { definition = consumables[0], quality = ItemQuality.Common });
                inventory.AddItem(new ItemInstance { definition = consumables[0], quality = ItemQuality.Common });
            }
        }

        if (quests.Count == 0)
        {
            quests.Add(new QuestState
            {
                id = "q_undead_purge",
                title = "Bounty: Frontier Purge",
                description = "Slay 3 hostile enemies across tactical expeditions.",
                kind = "kills",
                targetCount = 3,
                goldReward = 85,
                rewardQuality = ItemQuality.Rare,
                accepted = true
            });
            quests.Add(new QuestState
            {
                id = "q_elemental_combo",
                title = "Alchemist's Experiment",
                description = "Trigger an elemental surface reaction (Oil+Fire, Water+Air, etc.).",
                kind = "combo",
                targetCount = 1,
                goldReward = 70,
                rewardQuality = ItemQuality.Rare
            });
            quests.Add(new QuestState
            {
                id = "q_flawless_victory",
                title = "Flawless Vanguard",
                description = "Win an expedition with all 4 heroes surviving.",
                kind = "flawless",
                targetCount = 1,
                goldReward = 110,
                rewardQuality = ItemQuality.Epic
            });
            quests.Add(new QuestState
            {
                id = "q_conqueror",
                title = "Sanctuary Defender",
                description = "Achieve Victory on 2 procedural WFC island expeditions.",
                kind = "victory",
                targetCount = 2,
                goldReward = 140,
                rewardQuality = ItemQuality.Legendary
            });
        }
    }

    public void RecordEnemyKill()
    {
        bool changed = false;
        foreach (var q in quests)
        {
            if (q.accepted && !q.claimed && q.kind == "kills" && q.progress < q.targetCount)
            {
                q.progress++;
                changed = true;
            }
        }
        if (changed) NotifyChanged();
    }

    public void RecordElementalCombo()
    {
        bool changed = false;
        foreach (var q in quests)
        {
            if (q.accepted && !q.claimed && q.kind == "combo" && q.progress < q.targetCount)
            {
                q.progress++;
                changed = true;
            }
        }
        if (changed) NotifyChanged();
    }

    public void RecordExpeditionVictory(bool allHeroesAlive)
    {
        bool changed = false;
        foreach (var q in quests)
        {
            if (!q.accepted || q.claimed) continue;
            if (q.kind == "victory" && q.progress < q.targetCount) { q.progress++; changed = true; }
            if (q.kind == "flawless" && allHeroesAlive && q.progress < q.targetCount) { q.progress++; changed = true; }
        }
        if (changed) NotifyChanged();
    }

    public PartyMemberState GetMember(int index)
    {
        return index >= 0 && index < party.Count ? party[index] : null;
    }

    /// <summary>Syncs every live character back into its matching member state (scene exit).</summary>
    public void SyncCharacters(List<Character> characters)
    {
        if (characters == null) return;
        for (int i = 0; i < characters.Count && i < party.Count; i++)
        {
            if (characters[i] != null)
                party[i].SyncFrom(characters[i]);
        }
        NotifyChanged();
    }

    /// <summary>Resets the whole game state (new game).</summary>
    public void ResetForNewGame()
    {
        inventory = new Inventory();
        party.Clear();
        lastJourneyResult = "";
        NotifyChanged();
    }

    #endregion

    #region Economy helpers

    public void AddGold(int amount) => inventory.AddGold(amount);

    public bool TrySpendGold(int amount) => inventory.TrySpendGold(amount);

    public void AddItem(ItemInstance item) => inventory.AddItem(item);

    public bool RemoveItem(ItemInstance item) => inventory.RemoveItem(item);

    /// <summary>Defeat penalty: lose half your gold and all carried loot.</summary>
    public void ApplyDefeatPenalty()
    {
        inventory.TrySpendGold(inventory.gold / 2);
        inventory.ClearItems();
        journeyBuffs.Clear();
        lastJourneyVictory = false;
        NotifyChanged();
    }

    #endregion
}
