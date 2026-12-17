using System.Collections.Generic;
using ProjectDungeons.RPG;
using UnityEngine;

public class WorldGenerator : MonoBehaviour
{
    [Header("Hex Map Settings")]
    public int mapRadius = 8;
    public float hexSize = 1.1547f; // exact KayKit width 2.00 / sqrt(3)

    [Header("Random Seed")]
    public bool useRandomSeed = true;
    public int customSeed = 197221;

    [Header("Noise Settings (legacy inspector compatibility)")]
    public float elevScale = 12f;
    public float tempScale = 15f;
    public float moistScale = 10f;
    [Range(0f, 1f)] public float seaLevel = 0.35f;
    [Range(0f, 1f)] public float mountainLevel = 0.75f;

    [Header("Legacy Prefabs (fallback if HexTileCatalog missing)")]
    public GameObject waterPrefab;
    public GameObject mountainPrefab;
    public GameObject snowPrefab;
    public GameObject desertPrefab;
    public GameObject forestPrefab;
    public GameObject grassPrefab;
    public BiomeSettings biomeSettings;

    private readonly List<HexCell> mapCells = new List<HexCell>();

    public IReadOnlyList<HexCell> MapCells => mapCells;

    private void Start()
    {
        if (mapCells.Count == 0)
            GenerateMap();
    }

    public void GenerateMap()
    {
        GenerateMap(mapRadius);
    }

    public void GenerateMap(int radius)
    {
        mapRadius = Mathf.Clamp(radius, 4, 16);
        GenerateWfcMap();
    }

    public void ClearMap()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }
        mapCells.Clear();
        HexGrid.Clear();
    }

    private void GenerateWfcMap()
    {
        ClearMap();

        int seed = useRandomSeed
            ? ((System.Environment.TickCount ^ System.Guid.NewGuid().GetHashCode()) & 0x7FFFFFFF)
            : customSeed;
        if (seed <= 0) seed = 197221;
        var layout = HexWfcSolver.Generate(mapRadius, seed);
        var catalog = HexTileCatalog.Instance;

        foreach (var entry in layout)
        {
            float baseY = entry.elevation <= 0 ? 0f : entry.elevation * HexCell.ElevationStepY;
            Vector3 worldPos = AxialToWorldPosition(entry.q, entry.r, baseY);
            Quaternion rot = Quaternion.Euler(0f, entry.rotationSteps * 60f, 0f);

            GameObject tilePrefab = catalog != null ? catalog.GetTile(entry.tileKind) : null;
            if (tilePrefab == null) tilePrefab = ResolveFallbackPrefab(entry);
            if (tilePrefab == null) continue;

            GameObject hexGO = Instantiate(tilePrefab, worldPos, rot, transform);
            hexGO.name = $"Hex_{entry.q}_{entry.r}_E{entry.elevation}";
            hexGO.layer = 7;

            var cell = hexGO.GetComponent<HexCell>();
            if (cell == null) cell = hexGO.AddComponent<HexCell>();

            cell.Initialize(
                entry.q, entry.r,
                entry.terrainType,
                entry.movementCost,
                entry.elevation,
                entry.isSlope,
                entry.isRoad,
                entry.isRiver,
                entry.isImpassable);

            // Stack KayKit hex_grass_bottom beneath elevated tiles so cliffs have solid sides
            if (entry.elevation > 0 && catalog != null)
            {
                var bottomPrefab = catalog.GetTile(WfcTileKind.GrassBottom);
                if (bottomPrefab != null)
                {
                    // Bottom mesh is 1.0 unit tall (minY=-1, maxY=0). Stack at y=0 and +0.5 if needed
                    int stacks = Mathf.CeilToInt(baseY);
                    for (int s = 0; s < stacks; s++)
                    {
                        float stackY = baseY - (s + 1) * 1.0f;
                        // Avoid sinking far below water floor
                        if (stackY < -0.5f) stackY = -0.5f;
                        var under = Instantiate(bottomPrefab, new Vector3(worldPos.x, stackY, worldPos.z), rot, hexGO.transform);
                        under.name = $"CliffBase_{s}";
                    }
                }
            }

            // Spawn decoration / tactical barrel prop if present
            if (entry.propKind != WfcPropKind.None && catalog != null)
            {
                var propPrefab = catalog.GetProp(entry.propKind);
                if (propPrefab != null)
                {
                    var propPos = new Vector3(worldPos.x, cell.SurfaceWorldY, worldPos.z);
                    var propGO = Instantiate(propPrefab, propPos, Quaternion.Euler(0f, ((entry.q * 73 + entry.r * 31) & 5) * 60f, 0f), hexGO.transform);
                    propGO.name = $"Prop_{entry.propKind}";

                    var barrel = propGO.GetComponent<SurfaceBarrel>();
                    if (barrel != null)
                    {
                        cell.barrel = barrel;
                        if (entry.propKind == WfcPropKind.OilBarrel)
                            barrel.Bind(cell, SurfaceType.Oil);
                        else if (entry.propKind == WfcPropKind.PoisonBarrel)
                            barrel.Bind(cell, SurfaceType.Poison, CloudType.PoisonCloud);
                        else
                            barrel.Bind(cell, SurfaceType.Water);
                    }
                }
            }

            if (entry.initialSurface != SurfaceType.None)
                cell.SetSurface(entry.initialSurface);

            HexGrid.Register(cell);
            mapCells.Add(cell);
        }

        SpawnOceanBackdrop();
        Debug.Log($"[WorldGenerator] WFC generated {mapCells.Count} hexes (seed={seed}, radius={mapRadius}).");
    }

    private void SpawnOceanBackdrop()
    {
        var waterMat = Resources.Load<Material>("Materials/StylizedWater_URP");
        if (waterMat == null) return;

        var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
        sea.name = "WfcOceanSea";
        sea.transform.SetParent(transform, false);
        sea.transform.position = new Vector3(0f, -0.23f, 0f);
        sea.transform.localScale = new Vector3(18f, 1f, 18f);
        var col = sea.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }
        var ren = sea.GetComponent<Renderer>();
        if (ren != null)
        {
            ren.sharedMaterial = waterMat;
            ren.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private GameObject ResolveFallbackPrefab(HexWfcCellResult entry)
    {
        if (entry.terrainType == TerrainType.Water) return waterPrefab;
        if (entry.terrainType == TerrainType.Mountain) return mountainPrefab != null ? mountainPrefab : grassPrefab;
        if (entry.terrainType == TerrainType.Forest) return forestPrefab != null ? forestPrefab : grassPrefab;
        return grassPrefab;
    }

    public Vector3 AxialToWorldPosition(int q, int r, float y = 0f)
    {
        float x = hexSize * Mathf.Sqrt(3f) * (q + (r * 0.5f));
        float z = hexSize * (1.5f * r);
        return new Vector3(x, y, z);
    }

    /// <summary>Kept for headless determinism tests.</summary>
    public BiomeDefinition DetermineBiome(System.Random rng, float elevation, float temperature, float moisture)
    {
        var result = new BiomeDefinition();
        if (elevation < seaLevel)
        {
            result.terrainType = TerrainType.Water;
            result.prefab = waterPrefab;
            result.movementCost = 3;
            return result;
        }
        result.terrainType = elevation > mountainLevel ? TerrainType.Mountain : TerrainType.Ground;
        result.prefab = elevation > mountainLevel ? mountainPrefab : grassPrefab;
        result.movementCost = elevation > mountainLevel ? 3 : 1;
        return result;
    }
}
