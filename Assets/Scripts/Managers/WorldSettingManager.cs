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
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private int minEnemyCount = 2;
    [SerializeField] private int maxEnemyCount = 4;

    private readonly List<Character> spawnedCharacters = new List<Character>();

    public UnityEvent<List<Character>> onCharactersSpawned = new UnityEvent<List<Character>>();

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void Start()
    {
        GameState.EnsureExists();

        if (worldGenerator != null)
            worldGenerator.GenerateMap(worldGenerator.mapRadius >= 10 ? worldGenerator.mapRadius : 12);

        Invoke(nameof(SpawnCharacters), 0.08f);
    }

    private void OnDestroy()
    {
        var gs = GameState.HasInstance ? GameState.Instance : null;
        if (gs != null && spawnedCharacters.Count > 0)
            gs.SyncCharacters(spawnedCharacters);
    }

    private void SpawnCharacters()
    {
        var connectedTiles = FindConnectedWalkableTiles();
        if (connectedTiles.Count == 0)
        {
            Debug.LogError("[Spawn] No walkable tiles available!");
            return;
        }

        // Pick two well-separated tactical deployment anchors across the connected walkable arena
        // Prefer interior flat non-slope, non-river, non-hazard hexes (never clumping on a coastal tip!)
        var cleanCandidates = connectedTiles
            .Where(t => t.IsWalkable && !t.isSlope && !t.isRiver && t.barrel == null && t.surface == SurfaceType.None && t.terrain != TerrainType.Mountain && t.terrain != TerrainType.Water)
            .ToList();
        if (cleanCandidates.Count < 8)
            cleanCandidates = connectedTiles.Where(t => t.IsWalkable && !t.isRiver && t.terrain != TerrainType.Mountain && t.terrain != TerrainType.Water).ToList();
        if (cleanCandidates.Count < 8)
            cleanCandidates = connectedTiles;

        int CountWalkableNeighbors(HexCell cell)
        {
            int n = 0;
            foreach (var nb in HexGrid.GetNeighbors(cell))
                if (nb != null && nb.IsWalkable && !nb.isRiver) n++;
            return n;
        }

        int HexDistance(HexCell a, HexCell b) => (Mathf.Abs(a.q - b.q) + Mathf.Abs(a.r - b.r) + Mathf.Abs(a.s - b.s)) / 2;

        // Choose hero anchor on the West/Southwest interior (with at least 3 walkable neighbors)
        var centerCell = HexGrid.Get(0, 0);
        var heroAnchor = cleanCandidates
            .Where(t => centerCell == null || HexDistance(t, centerCell) <= 6)
            .OrderByDescending(t => (CountWalkableNeighbors(t) >= 4 ? 10 : CountWalkableNeighbors(t)) * 3 - t.q * 3 - t.r - t.elevation * 2)
            .FirstOrDefault() ?? cleanCandidates
            .OrderByDescending(t => (CountWalkableNeighbors(t) >= 4 ? 10 : CountWalkableNeighbors(t)) * 3 - t.q * 3)
            .First();

        // Choose enemy anchor as far as possible from heroAnchor (favoring East/Northeast & high ground!)
        var enemyAnchor = cleanCandidates
            .Where(t => HexDistance(heroAnchor, t) >= 5 && HexDistance(heroAnchor, t) <= 9)
            .OrderByDescending(t => HexDistance(heroAnchor, t) * 4 + t.elevation * 5 + (CountWalkableNeighbors(t) >= 3 ? 6 : 0))
            .FirstOrDefault() ?? cleanCandidates
            .OrderByDescending(t => HexDistance(heroAnchor, t) * 5 + t.elevation * 4)
            .First();

        var heroZone = cleanCandidates
            .Where(t => t.terrain != TerrainType.Forest)
            .OrderBy(t => HexDistance(t, heroAnchor) * 4 + t.elevation * 2 - (CountWalkableNeighbors(t) >= 3 ? 2 : 0))
            .ToList();
        if (heroZone.Count < 4)
            heroZone = cleanCandidates.OrderBy(t => HexDistance(t, heroAnchor) * 4).ToList();

        // Enforce strict minimum standoff distance (>= 5 hexes when possible) so enemies NEVER spawn right beside heroes
        var enemyZone = cleanCandidates
            .Where(t => HexDistance(t, heroAnchor) >= 5 && t.terrain != TerrainType.Forest)
            .OrderBy(t => HexDistance(t, enemyAnchor) * 4 - t.elevation * 3)
            .ToList();
        if (enemyZone.Count < 4)
            enemyZone = cleanCandidates
                .Where(t => HexDistance(t, heroAnchor) >= 4)
                .OrderBy(t => HexDistance(t, enemyAnchor) * 4 - t.elevation * 2)
                .ToList();

        var used = new HashSet<HexCell>();
        var state = GameState.Instance;
        if (state.party.Count == 0)
        {
            foreach (var heroData in heroesToSpawn)
            {
                if (heroData != null) state.CreateMember(heroData);
            }
        }

        int partyLevel = 1;
        for (int i = 0; i < state.party.Count; i++)
        {
            var member = state.party[i];
            if (member == null || member.data == null) continue;
            partyLevel = Mathf.Max(partyLevel, member.level);
            var tile = PickFirstFree(heroZone, used) ?? PickFirstFree(connectedTiles, used);
            if (tile == null) break;
            used.Add(tile);
            SpawnCharacterFromMember(member, tile);
        }

        // Apply inn journey buffs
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

        // Spawn balanced enemy squad (scaled to party level; ranged enemies prefer high ground on enemy flank!)
        int enemyCount = Mathf.Clamp(2 + partyLevel / 2, Mathf.Max(2, minEnemyCount), Mathf.Max(3, maxEnemyCount));
        var highGroundEnemyTiles = enemyZone.OrderByDescending(t => t.elevation * 3 + HexDistance(t, heroAnchor)).ToList();
        var frontlineEnemyTiles = enemyZone.OrderBy(t => HexDistance(t, enemyAnchor) * 2 + t.elevation).ToList();

        for (int i = 0; i < enemyCount; i++)
        {
            if (enemiesToSpawn == null || enemiesToSpawn.Length == 0) break;

            EnemyData enemyData = enemiesToSpawn[Random.Range(0, enemiesToSpawn.Length)];
            bool isRanged = enemyData != null && enemyData.preferredRange >= 2;
            var preferredList = isRanged ? highGroundEnemyTiles : frontlineEnemyTiles;
            var tile = PickFirstFree(preferredList, used) ?? PickFirstFree(connectedTiles, used);
            if (tile == null) break;
            used.Add(tile);

            GameObject prefab = enemyData != null && enemyData.characterPrefab != null ? enemyData.characterPrefab : enemyPrefab;
            var enemy = SpawnCharacter(enemyData, tile, prefab) as Enemy;
            if (enemy != null && enemy.Stats != null)
            {
                enemy.Stats.SetLevel(Mathf.Max(1, partyLevel));
                enemy.Stats.AddModifier(new StatModifier(StatType.PhysicalArmor, 4 + 3 * partyLevel));
                enemy.Stats.AddModifier(new StatModifier(StatType.MagicArmor, 4 + 3 * partyLevel));
                enemy.Stats.AddModifier(new StatModifier(StatType.MaxVitality, 8 * partyLevel));
                enemy.RestoreVitals(-1, -1, -1);
            }
        }

        onCharactersSpawned.Invoke(spawnedCharacters);
        GameManager.Instance.InitializeGame(spawnedCharacters);
    }

    private static HexCell PickFirstFree(List<HexCell> pool, HashSet<HexCell> used)
    {
        foreach (var cell in pool)
        {
            if (cell != null && cell.IsWalkable && !used.Contains(cell) && cell.occupant == null)
                return cell;
        }
        return null;
    }

    private void SpawnCharacterFromMember(PartyMemberState member, HexCell spawnTile)
    {
        GameObject characterObj = Instantiate(member.data.characterPrefab,
            spawnTile.SurfaceWorldPosition,
            Quaternion.Euler(0f, 90f, 0f));

        Character character = characterObj.GetComponent<Character>();
        character.CurrentTile = spawnTile;
        spawnTile.occupant = characterObj;
        member.ApplyTo(character);
        spawnedCharacters.Add(character);
    }

    private Character SpawnCharacter(CharacterData characterData, HexCell spawnTile, GameObject overridePrefab = null)
    {
        GameObject prefabToSpawn = overridePrefab != null ? overridePrefab : characterData.characterPrefab;
        GameObject characterObj = Instantiate(prefabToSpawn,
            spawnTile.SurfaceWorldPosition,
            Quaternion.Euler(0f, -90f, 0f));

        Character character = characterObj.GetComponent<Character>();
        character.data = characterData;
        character.CurrentTile = spawnTile;
        spawnTile.occupant = characterObj;
        character.InitializeCharacter();
        spawnedCharacters.Add(character);
        return character;
    }

    private static List<HexCell> FindConnectedWalkableTiles()
    {
        var visited = new HashSet<HexCell>();
        List<HexCell> bestComponent = new List<HexCell>();

        foreach (var seed in HexGrid.All())
        {
            if (seed == null || !seed.IsWalkable || visited.Contains(seed)) continue;

            var component = new List<HexCell>();
            var queue = new Queue<HexCell>();
            visited.Add(seed);
            queue.Enqueue(seed);

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                component.Add(cur);
                foreach (var nb in HexGrid.GetNeighbors(cur))
                {
                    if (nb == null || visited.Contains(nb) || !cur.CanStepTo(nb)) continue;
                    visited.Add(nb);
                    queue.Enqueue(nb);
                }
            }

            if (component.Count > bestComponent.Count)
                bestComponent = component;
        }

        return bestComponent;
    }
}
