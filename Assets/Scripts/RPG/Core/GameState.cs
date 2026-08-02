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

    /// <summary>Attribute points spent on top of the data asset's base values (never mutates the asset).</summary>
    public int[] attributeBonuses = new int[6];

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

    /// <summary>Applies this snapshot onto a live character (spawn flow).</summary>
    public void ApplyTo(Character character)
    {
        if (character == null || data == null) return;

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

        character.SetLearnedSkills(learnedSkills);
        character.SetEquippedSkills(equippedSkills);

        character.Equipment = BuildEquipment();
        character.RefreshStatsFromEquipment();

        character.RestoreVitals(currentHealth, currentPhysicalArmor, currentMagicArmor);
    }

    /// <summary>Captures a live character into this snapshot (scene exit flow).</summary>
    public void SyncFrom(Character character)
    {
        if (character == null) return;

        data = character.data;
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

/// <summary>
/// Persistent cross-scene game state: gold, inventory, party roster, journey
/// results. A plain singleton that self-instantiates (DontDestroyOnLoad), so
/// any scene can use it without manual wiring.
/// </summary>
public class GameState : MonoBehaviour
{
    private static GameState instance;

    public static GameState Instance
    {
        get
        {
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

    /// <summary>Market stock regenerated each town visit.</summary>
    public List<ItemInstance> marketStock = new List<ItemInstance>();

    /// <summary>Inn buffs active for the NEXT journey ("well_rested", "iron_skin"). Cleared when a journey ends.</summary>
    public List<string> journeyBuffs = new List<string>();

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

    /// <summary>Creates a fresh party member state from a CharacterData asset.</summary>
    public PartyMemberState CreateMember(CharacterData data)
    {
        var member = new PartyMemberState { data = data };
        if (data != null)
        {
            member.level = data.level;
            member.xp = data.experience;
            member.learnedSkills = new List<SkillDefinition>(data.startingSkills);
            member.equippedSkills = new List<SkillDefinition>(data.startingEquipped);
        }
        party.Add(member);
        NotifyChanged();
        return member;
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
