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

    private static int seedCounter = 1;

    private void GenerateWfcMap()
    {
        ClearMap();

        int seed;
        if (useRandomSeed)
        {
            byte[] buf = new byte[4];
            System.Security.Cryptography.RandomNumberGenerator.Fill(buf);
            seed = (System.BitConverter.ToInt32(buf, 0) ^ (seedCounter++ * 7919)) & 0x7FFFFFFF;
            if (seed <= 0) seed = 197221 + seedCounter;
        }
        else
        {
            seed = customSeed > 0 ? customSeed : 197221;
        }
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
                entry.isImpassable,
                entry.slopeHighDir);

            // Stack KayKit hex_grass_bottom beneath elevated tiles so cliffs have solid gap-free sides
            if (entry.elevation > 0 && catalog != null)
            {
                var bottomPrefab = catalog.GetTile(WfcTileKind.GrassBottom);
                if (bottomPrefab != null)
                {
                    int stacks = Mathf.Max(1, Mathf.CeilToInt(baseY / 0.85f) + 1);
                    for (int s = 0; s < stacks; s++)
                    {
                        float stackY = baseY - (s + 1) * 0.85f;
                        if (stackY < -0.55f) stackY = -0.55f;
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

        // Opaque seabed below waterless rivers/coasts so URP depth buffer produces clean shoreline foam everywhere
        var seabed = GameObject.CreatePrimitive(PrimitiveType.Plane);
        seabed.name = "WfcOceanSeabed";
        seabed.transform.SetParent(transform, false);
        seabed.transform.position = new Vector3(0f, -1.10f, 0f);
        seabed.transform.localScale = new Vector3(22f, 1f, 22f);
        var bedCol = seabed.GetComponent<Collider>();
        if (bedCol != null)
        {
            if (Application.isPlaying) Destroy(bedCol);
            else DestroyImmediate(bedCol);
        }
        var bedRen = seabed.GetComponent<Renderer>();
        if (bedRen != null)
        {
            var bedMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            if (bedMat.HasProperty("_BaseColor")) bedMat.SetColor("_BaseColor", new Color(0.03f, 0.13f, 0.24f, 1f));
            bedRen.sharedMaterial = bedMat;
            bedRen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Single continuous water plane flowing seamlessly through ocean, waterless coasts, and waterless rivers!
        var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
        sea.name = "WfcOceanSea";
        sea.transform.SetParent(transform, false);
        sea.transform.position = new Vector3(0f, -0.18f, 0f);
        sea.transform.localScale = new Vector3(22f, 1f, 22f);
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
