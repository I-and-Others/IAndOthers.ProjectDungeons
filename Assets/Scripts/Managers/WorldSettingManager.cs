using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.Events;
using ProjectDungeons.RPG;

public class WorldSettingManager : MonoBehaviour
{
    public static WorldSettingManager Instance { get; private set; }
    
    [SerializeField] private WorldGenerator worldGenerator;
    
    [Header("Character Spawning")]
    public CharacterData[] heroesToSpawn;
    public EnemyData[] enemiesToSpawn;
    [SerializeField] private GameObject enemyPrefab;  // Base enemy prefab
    [SerializeField] private int minEnemyCount = 1;
    [SerializeField] private int maxEnemyCount = 3;
    
    private List<Character> spawnedCharacters = new List<Character>();
    
    public UnityEvent<List<Character>> onCharactersSpawned = new UnityEvent<List<Character>>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        // Ensure the persistent game state exists before spawning
        GameState.EnsureExists();

        // Journeys use a compact battle map (radius 9)
        if (worldGenerator != null)
            worldGenerator.GenerateMap(9);

        // Wait a frame to ensure world generation is complete
        Invoke(nameof(SpawnCharacters), 0.1f);
    }

    private void OnDestroy()
    {
        // Persist the live characters back into GameState before the scene unloads
        if (GameState.Instance != null && spawnedCharacters != null && spawnedCharacters.Count > 0)
        {
            GameState.Instance.SyncCharacters(spawnedCharacters);
        }
    }

    private void SpawnCharacters()
    {
        var availableTiles = FindSpawnableTiles();

        // Seed the persistent party from the inspector list on the first play
        var state = GameState.Instance;
        if (state.party.Count == 0)
        {
            foreach (var heroData in heroesToSpawn)
            {
                if (heroData == null) continue;
                state.CreateMember(heroData);
            }
        }

        // Spawn heroes from the persistent party state
        int partyLevel = 1;
        for (int i = 0; i < state.party.Count; i++)
        {
            var member = state.party[i];
            if (member == null || member.data == null) continue;
            partyLevel = Mathf.Max(partyLevel, member.level);
            if (availableTiles.Count == 0)
            {
                Debug.LogError("Not enough spawn tiles!");
                break;
            }
            SpawnCharacterFromMember(member, availableTiles);
        }

        // Inn buffs are consumed by this journey
        bool wellRested = state.journeyBuffs.Contains("well_rested");
        bool ironSkin = state.journeyBuffs.Contains("iron_skin");
        state.journeyBuffs.Clear();
        if (wellRested || ironSkin)
        {
            foreach (var character in spawnedCharacters)
            {
                if (character is Enemy || character.Stats == null) continue;
                if (wellRested) character.Stats.AddModifier(new StatModifier(StatType.MaxActionPoints, 2));
                if (ironSkin)
                {
                    character.Stats.AddModifier(new StatModifier(StatType.PhysicalArmor, 15));
                    character.Stats.AddModifier(new StatModifier(StatType.MagicArmor, 15));
                }
                character.ActionPoints = character.MaxActionPoints;
            }
        }

        // Spawn enemies scaled to the party level
        int enemyCount = Mathf.Clamp(2 + partyLevel / 2, 2, 5);
        for (int i = 0; i < enemyCount; i++)
        {
            if (availableTiles.Count == 0 || enemiesToSpawn.Length == 0)
            {
                break;
            }

            // Randomly select an enemy type; use its own model prefab when available
            EnemyData enemyData = enemiesToSpawn[Random.Range(0, enemiesToSpawn.Length)];
            GameObject prefab = enemyData != null && enemyData.characterPrefab != null ? enemyData.characterPrefab : enemyPrefab;
            var enemy = SpawnCharacter(enemyData, availableTiles, prefab) as Enemy;
            if (enemy != null && enemy.Stats != null)
            {
                // Scale the enemy to the party (level + flat armor/health growth)
                enemy.Stats.SetLevel(Mathf.Max(1, partyLevel));
                enemy.Stats.AddModifier(new StatModifier(StatType.PhysicalArmor, 4 + 3 * partyLevel));
                enemy.Stats.AddModifier(new StatModifier(StatType.MagicArmor, 4 + 3 * partyLevel));
                enemy.Stats.AddModifier(new StatModifier(StatType.MaxVitality, 8 * partyLevel));
                enemy.RestoreVitals(-1, -1, -1);
            }
        }

        // Notify that characters are spawned
        onCharactersSpawned.Invoke(spawnedCharacters);
        
        // Initialize game
        GameManager.Instance.InitializeGame(spawnedCharacters);
    }

    private void SpawnCharacterFromMember(PartyMemberState member, List<HexCell> availableTiles)
    {
        // Get random spawn position
        int randomIndex = Random.Range(0, availableTiles.Count);
        HexCell spawnTile = availableTiles[randomIndex];
        availableTiles.RemoveAt(randomIndex);

        // Spawn character
        GameObject characterObj = Instantiate(member.data.characterPrefab,
            spawnTile.transform.position,
            Quaternion.identity);

        Character character = characterObj.GetComponent<Character>();
        character.CurrentTile = spawnTile;
        spawnTile.occupant = characterObj;
        member.ApplyTo(character);

        spawnedCharacters.Add(character);
    }

    private Character SpawnCharacter(CharacterData characterData, List<HexCell> availableTiles, GameObject overridePrefab = null)
    {
        // Get random spawn position
        int randomIndex = Random.Range(0, availableTiles.Count);
        HexCell spawnTile = availableTiles[randomIndex];
        availableTiles.RemoveAt(randomIndex);

        // Use override prefab if provided, otherwise use character's default prefab
        GameObject prefabToSpawn = overridePrefab != null ? overridePrefab : characterData.characterPrefab;

        // Spawn character
        GameObject characterObj = Instantiate(prefabToSpawn, 
            spawnTile.transform.position + Vector3.up * 0.0f,
            Quaternion.identity);
        
        Character character = characterObj.GetComponent<Character>();
        character.data = characterData;
        character.CurrentTile = spawnTile;
        spawnTile.occupant = characterObj;
        character.InitializeCharacter();

        spawnedCharacters.Add(character);
        return character;
    }

    private List<HexCell> FindSpawnableTiles()
    {
        return FindObjectsOfType<HexCell>()
            .Where(hex => hex.terrain == TerrainType.Ground)
            .ToList();
    }
} 