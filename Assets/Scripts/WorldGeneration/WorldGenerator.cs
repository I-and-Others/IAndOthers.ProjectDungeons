using System.Collections.Generic;
using ProjectDungeons.RPG;
using UnityEngine;

public class WorldGenerator : MonoBehaviour
{
    [Header("Hex Map Settings")]
    public int mapRadius = 12;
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
        var bottomPrefab = catalog != null ? catalog.GetTile(WfcTileKind.GrassBottom) : null;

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

            // Stack KayKit hex_grass_bottom beneath elevated tiles & outer rim so cliffs are 100% solid
            if (entry.elevation > 0 && bottomPrefab != null)
            {
                int stacks = Mathf.Max(1, Mathf.CeilToInt(baseY / 0.85f) + 1);
                for (int s = 0; s < stacks; s++)
                {
                    float stackY = Mathf.Max(-0.55f, baseY - (s + 1) * 0.85f);
                    var under = Instantiate(bottomPrefab, new Vector3(worldPos.x, stackY, worldPos.z), rot, hexGO.transform);
                    under.name = $"CliffBase_{s}";
                }
            }

            // Spawn decoration / landmark / tactical barrel prop safely
            if (entry.propKind != WfcPropKind.None && catalog != null)
            {
                if (entry.isWalkableForest && (entry.propKind == WfcPropKind.TreeSingleA || entry.propKind == WfcPropKind.TreeSingleB))
                {
                    // Place 2-3 small single pines around outer hex corners so the CENTER stays 100% clear for units!
                    SpawnPerimeterForestTrees(entry, cell, worldPos, hexGO.transform, catalog);
                }
                else
                {
                    var propPrefab = catalog.GetProp(entry.propKind);
                    if (propPrefab != null)
                    {
                        float propY = entry.terrainType == TerrainType.Water ? -0.18f : cell.SurfaceWorldY;
                        // Ensure mountains/hills sit cleanly at baseY (not raised on top of slopes)
                        if (entry.propKind == WfcPropKind.MountainGrassTrees || entry.propKind == WfcPropKind.MountainB
                            || entry.propKind == WfcPropKind.MountainC || entry.propKind == WfcPropKind.HillTrees
                            || entry.propKind == WfcPropKind.HillB)
                            propY = baseY;

                        var propPos = new Vector3(worldPos.x, propY, worldPos.z);
                        float propYaw = ((entry.q * 73 + entry.r * 31) & 5) * 60f;
                        var propGO = Instantiate(propPrefab, propPos, Quaternion.Euler(0f, propYaw, 0f), hexGO.transform);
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
            }

            if (entry.initialSurface != SurfaceType.None)
                cell.SetSurface(entry.initialSurface);

            HexGrid.Register(cell);
            mapCells.Add(cell);
        }

        SpawnHexClippedWaterAndSeabed();
        SpawnTerraIncognitaAndClouds(catalog);
        Debug.Log($"[WorldGenerator] WFC generated {mapCells.Count} hexes (seed={seed}, radius={mapRadius}).");
    }

    private void SpawnPerimeterForestTrees(HexWfcCellResult entry, HexCell cell, Vector3 worldPos, Transform parent, HexTileCatalog catalog)
    {
        var treeA = catalog.GetProp(WfcPropKind.TreeSingleA);
        var treeB = catalog.GetProp(WfcPropKind.TreeSingleB) ?? treeA;
        if (treeA == null) return;

        int seedHash = Mathf.Abs(entry.q * 92821 ^ entry.r * 68917);
        int count = 2 + (seedHash % 2); // 2 or 3 outer pines
        int startCorner = seedHash % 6;

        for (int i = 0; i < count; i++)
        {
            int corner = (startCorner + i * 2) % 6;
            float angle = (corner * 60f + 30f) * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Cos(angle) * 0.62f, 0f, Mathf.Sin(angle) * 0.62f);
            var prefab = ((seedHash + i) % 2 == 0) ? treeA : treeB;
            var tGo = Instantiate(prefab, new Vector3(worldPos.x + offset.x, cell.SurfaceWorldY, worldPos.z + offset.z),
                Quaternion.Euler(0f, ((seedHash + i * 47) % 360), 0f), parent);
            tGo.name = $"Prop_PerimeterTree_{i}";
            float s = 0.78f + ((seedHash + i * 19) % 25) * 0.01f;
            tGo.transform.localScale = Vector3.one * s;
        }
    }

    /// <summary>
    /// Creates a sculpted pointy-top HEXAGONAL water plane + seabed matching the exact playable
    /// hex region footprint so rivers/bays end cleanly at the diorama edge (felixturner style!).
    /// </summary>
    private void SpawnHexClippedWaterAndSeabed()
    {
        float regionRadius = (mapRadius * 2.0f + 0.65f) * (hexSize / 1.1547f);
        var seabedMesh = BuildMacroHexMesh(regionRadius, "WfcHexSeabedMesh");
        var waterMesh = BuildMacroHexMesh(regionRadius, "WfcHexWaterMesh");

        // Opaque deep seabed below rivers & bays for crisp URP depth shoreline foam
        var seabed = new GameObject("WfcOceanSeabed");
        seabed.transform.SetParent(transform, false);
        seabed.transform.position = new Vector3(0f, -1.02f, 0f);
        seabed.AddComponent<MeshFilter>().sharedMesh = seabedMesh;
        var bedRen = seabed.AddComponent<MeshRenderer>();
        var bedMat = Resources.Load<Material>("Materials/OceanSeabed");
        if (bedMat == null)
        {
            bedMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            if (bedMat.HasProperty("_BaseColor")) bedMat.SetColor("_BaseColor", new Color(0.03f, 0.13f, 0.24f, 1f));
        }
        bedRen.sharedMaterial = bedMat;
        bedRen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Unified water surface flowing seamlessly through ocean bays, waterless coasts & rivers
        var waterMat = Resources.Load<Material>("Materials/StylizedWater_URP");
        if (waterMat != null)
        {
            var sea = new GameObject("WfcOceanSea");
            sea.transform.SetParent(transform, false);
            sea.transform.position = new Vector3(0f, HexSurfaceVisualizer.WaterPlaneY, 0f);
            sea.AddComponent<MeshFilter>().sharedMesh = waterMesh;
            var seaRen = sea.AddComponent<MeshRenderer>();
            seaRen.sharedMaterial = waterMat;
            seaRen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    /// <summary>
    /// Creates an EU4 / Civ 6 / felixturner-inspired uncharted Terra Incognita hex-grid plane
    /// surrounding the playable diorama board, plus softly drifting low-poly clouds around the rim!
    /// </summary>
    private void SpawnTerraIncognitaAndClouds(HexTileCatalog catalog)
    {
        float innerR = (mapRadius * 2.0f + 0.60f) * (hexSize / 1.1547f);
        float outerR = innerR + 125f;

        var terra = new GameObject("TerraIncognitaBoard");
        terra.transform.SetParent(transform, false);
        terra.transform.position = new Vector3(0f, -0.34f, 0f);

        var ringMesh = BuildHexAnnulusMesh(innerR * 0.992f, outerR, "TerraIncognitaAnnulus");
        terra.AddComponent<MeshFilter>().sharedMesh = ringMesh;
        var ren = terra.AddComponent<MeshRenderer>();
        var terraMat = Resources.Load<Material>("Materials/TerraIncognita_URP");
        if (terraMat == null)
        {
            var sh = Shader.Find("ProjectDungeons/TerraIncognita_URP") ?? Shader.Find("Universal Render Pipeline/Unlit");
            terraMat = new Material(sh);
        }
        else
        {
            terraMat = new Material(terraMat);
        }
        if (terraMat.HasProperty("_InnerRadius")) terraMat.SetFloat("_InnerRadius", innerR);
        if (terraMat.HasProperty("_FadeRadius")) terraMat.SetFloat("_FadeRadius", innerR + 58f);
        if (terraMat.HasProperty("_HexScale")) terraMat.SetFloat("_HexScale", hexSize);
        ren.sharedMaterial = terraMat;
        ren.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ren.receiveShadows = false;

        // Clean slim sculpted diorama board border rim tucked neatly beneath beaches/water edges
        var rimMesh = BuildHexAnnulusMesh(innerR * 0.985f, innerR * 1.015f, "DioramaRimMesh");
        var rim = new GameObject("DioramaBoardRim");
        rim.transform.SetParent(transform, false);
        rim.transform.position = new Vector3(0f, -0.25f, 0f);
        rim.AddComponent<MeshFilter>().sharedMesh = rimMesh;
        var rimRen = rim.AddComponent<MeshRenderer>();
        var rimMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default"));
        if (rimMat.HasProperty("_BaseColor")) rimMat.SetColor("_BaseColor", new Color(0.30f, 0.32f, 0.36f, 1f));
        if (rimMat.HasProperty("_Smoothness")) rimMat.SetFloat("_Smoothness", 0.12f);
        rimRen.sharedMaterial = rimMat;
        rimRen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Soft drifting low-poly clouds floating around the outer Terra Incognita border
        if (catalog == null) return;
        var cloudBig = catalog.GetProp(WfcPropKind.CloudBig);
        var cloudSmall = catalog.GetProp(WfcPropKind.CloudSmall) ?? cloudBig;
        if (cloudBig == null) return;

        var cloudsRoot = new GameObject("FrontierClouds");
        cloudsRoot.transform.SetParent(transform, false);
        cloudsRoot.transform.position = new Vector3(0f, 1.35f, 0f);
        cloudsRoot.AddComponent<CloudDrifter>();

        const int cloudCount = 16;
        for (int i = 0; i < cloudCount; i++)
        {
            float ang = (i / (float)cloudCount) * Mathf.PI * 2f + (i % 2) * 0.14f;
            float r = innerR + 2.4f + (i % 3) * 4.2f;
            var prefab = (i % 2 == 0) ? cloudBig : cloudSmall;
            var cGo = Instantiate(prefab, new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r),
                Quaternion.Euler(0f, i * 43f, 0f), cloudsRoot.transform);
            cGo.name = $"Cloud_{i}";
            float scale = (i % 2 == 0) ? 2.3f + (i % 3) * 0.45f : 1.85f + (i % 2) * 0.55f;
            cGo.transform.localScale = Vector3.one * scale;
            foreach (var cr in cGo.GetComponentsInChildren<Renderer>(true))
                cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private static Mesh BuildMacroHexMesh(float radius, string meshName)
    {
        // Macro axial hex grid corners lie at 0, 60, 120, 180, 240, 300 degrees
        var verts = new List<Vector3> { Vector3.zero };
        var uvs = new List<Vector2> { new Vector2(0.5f, 0.5f) };
        var norms = new List<Vector3> { Vector3.up };
        var tris = new List<int>();

        const int segPerSide = 4;
        int ringVerts = 6 * segPerSide;
        var corners = new Vector3[6];
        for (int c = 0; c < 6; c++)
        {
            float a = (c * 60f) * Mathf.Deg2Rad;
            corners[c] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
        }
        for (int c = 0; c < 6; c++)
        {
            Vector3 a = corners[c];
            Vector3 b = corners[(c + 1) % 6];
            for (int s = 0; s < segPerSide; s++)
            {
                Vector3 p = Vector3.Lerp(a, b, s / (float)segPerSide);
                verts.Add(p);
                norms.Add(Vector3.up);
                uvs.Add(new Vector2(0.5f + p.x / (radius * 2f), 0.5f + p.z / (radius * 2f)));
            }
        }
        for (int i = 0; i < ringVerts; i++)
        {
            int next = (i + 1) % ringVerts;
            tris.Add(0);
            tris.Add(1 + next);
            tris.Add(1 + i);
        }

        var mesh = new Mesh { name = meshName };
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh BuildHexAnnulusMesh(float innerR, float outerR, string meshName)
    {
        // Hexagonal inner cutout aligned to the macro axial grid (corners at 0, 60, ..., 300 deg)
        const int segPerSide = 6;
        int ringVerts = 6 * segPerSide;
        var verts = new Vector3[ringVerts * 2];
        var norms = new Vector3[ringVerts * 2];
        var tris = new int[ringVerts * 6];

        var inCorners = new Vector3[6];
        var outCorners = new Vector3[6];
        for (int c = 0; c < 6; c++)
        {
            float a = (c * 60f) * Mathf.Deg2Rad;
            inCorners[c] = new Vector3(Mathf.Cos(a) * innerR, 0f, Mathf.Sin(a) * innerR);
            outCorners[c] = new Vector3(Mathf.Cos(a) * outerR, 0f, Mathf.Sin(a) * outerR);
        }

        for (int c = 0; c < 6; c++)
        {
            int cNext = (c + 1) % 6;
            for (int s = 0; s < segPerSide; s++)
            {
                int i = c * segPerSide + s;
                float f = s / (float)segPerSide;
                verts[i * 2] = Vector3.Lerp(inCorners[c], inCorners[cNext], f);
                verts[i * 2 + 1] = Vector3.Lerp(outCorners[c], outCorners[cNext], f);
                norms[i * 2] = Vector3.up;
                norms[i * 2 + 1] = Vector3.up;

                int next = (i + 1) % ringVerts;
                int ti = i * 6;
                tris[ti] = i * 2;
                tris[ti + 1] = next * 2 + 1;
                tris[ti + 2] = i * 2 + 1;
                tris[ti + 3] = i * 2;
                tris[ti + 4] = next * 2;
                tris[ti + 5] = next * 2 + 1;
            }
        }

        var mesh = new Mesh { name = meshName };
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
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
