using System.Collections.Generic;
using System.IO;
using ProjectDungeons.RPG;
using UnityEditor;
using UnityEngine;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>
    /// Generates URP-ready prefabs with MeshCollider + HexCell + Hex Layer (7)
    /// from KayKit Medieval Hexagon Pack FBXs, applies the lush emerald fantasy
    /// terrain palette material, and builds Resources/HexTileCatalog.asset.
    /// </summary>
    public static class HexTileCatalogBuilder
    {
        public const string CatalogPath = "Assets/Resources/HexTileCatalog.asset";
        public const string LushPaletteTexPath = "Assets/Art/Environment/hexagons_medieval_lush.png";
        public const string LushTerrainMatPath = "Assets/Materials/Environment/HexTerrain_URP.mat";

        private const string PrefabOutDir = "Assets/Prefabs/World/WFC";
        private const string TilesRoot = "Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/tiles";
        private const string DecoRoot = "Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/decoration";
        private const string SourcePalettePath = "Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/tiles/base/hexagons_medieval.png";
        private const int HexLayer = 7;

        [MenuItem("Tools/Project Dungeons/Rebuild Hex Tile Catalog")]
        public static void RebuildCatalog()
        {
            EnsureFolder("Assets/Resources");
            EnsureFolder("Assets/Prefabs/World");
            EnsureFolder(PrefabOutDir);

            var terrainMat = GetOrCreateLushTerrainMaterial();
            var waterMat = GetOrCreateWaterMaterial();

            var tileMap = new (WfcTileKind kind, string relPath, bool walkableCollider)[]
            {
                (WfcTileKind.Grass, "base/hex_grass.fbx", true),
                (WfcTileKind.GrassBottom, "base/hex_grass_bottom.fbx", false),
                (WfcTileKind.Water, "base/hex_water.fbx", true),
                (WfcTileKind.SlopeLow, "base/hex_grass_sloped_low.fbx", true),
                (WfcTileKind.CoastA, "coast/waterless/hex_coast_A_waterless.fbx", true),
                (WfcTileKind.CoastB, "coast/waterless/hex_coast_B_waterless.fbx", true),
                (WfcTileKind.CoastC, "coast/waterless/hex_coast_C_waterless.fbx", true),
                (WfcTileKind.CoastD, "coast/waterless/hex_coast_D_waterless.fbx", true),
                (WfcTileKind.RoadA, "roads/hex_road_A.fbx", true),
                (WfcTileKind.RoadB, "roads/hex_road_B.fbx", true),
                (WfcTileKind.RoadC, "roads/hex_road_C.fbx", true),
                (WfcTileKind.RoadD, "roads/hex_road_D.fbx", true),
                (WfcTileKind.RoadE, "roads/hex_road_E.fbx", true),
                (WfcTileKind.RoadF, "roads/hex_road_F.fbx", true),
                (WfcTileKind.RoadG, "roads/hex_road_G.fbx", true),
                (WfcTileKind.RoadH, "roads/hex_road_H.fbx", true),
                (WfcTileKind.RoadI, "roads/hex_road_I.fbx", true),
                (WfcTileKind.RoadJ, "roads/hex_road_J.fbx", true),
                (WfcTileKind.RoadK, "roads/hex_road_K.fbx", true),
                (WfcTileKind.RoadL, "roads/hex_road_L.fbx", true),
                (WfcTileKind.RoadM, "roads/hex_road_M.fbx", true),
                (WfcTileKind.RoadSlopedLow, "roads/hex_road_A_sloped_low.fbx", true),
                (WfcTileKind.RiverA, "rivers/waterless/hex_river_A_curvy_waterless.fbx", true),
                (WfcTileKind.RiverB, "rivers/waterless/hex_river_B_waterless.fbx", true),
                (WfcTileKind.RiverC, "rivers/waterless/hex_river_C_waterless.fbx", true),
                (WfcTileKind.RiverD, "rivers/waterless/hex_river_D_waterless.fbx", true),
                (WfcTileKind.RiverE, "rivers/waterless/hex_river_E_waterless.fbx", true),
                (WfcTileKind.RiverF, "rivers/waterless/hex_river_F_waterless.fbx", true),
                (WfcTileKind.RiverCrossingA, "rivers/waterless/hex_river_crossing_A_waterless.fbx", true),
                (WfcTileKind.RiverCrossingB, "rivers/waterless/hex_river_crossing_B_waterless.fbx", true),
            };

            var tileEntries = new List<HexTileCatalog.TileEntry>();
            foreach (var (kind, relPath, addHexCell) in tileMap)
            {
                var prefab = BuildTilePrefab($"{TilesRoot}/{relPath}", $"wfc_{kind}", addHexCell, terrainMat, waterMat, kind);
                if (prefab != null)
                    tileEntries.Add(new HexTileCatalog.TileEntry { kind = kind, prefab = prefab });
            }

            var propMap = new (WfcPropKind kind, string relPath, bool isBarrel)[]
            {
                (WfcPropKind.TreesLarge, "nature/trees_A_large.fbx", false),
                (WfcPropKind.TreesCut, "nature/trees_B_large.fbx", false),
                (WfcPropKind.HillTrees, "nature/hills_A_trees.fbx", false),
                (WfcPropKind.MountainGrassTrees, "nature/mountain_A_grass_trees.fbx", false),
                (WfcPropKind.RockSmall, "nature/rock_single_A.fbx", false),
                (WfcPropKind.Ruins, "../buildings/neutral/building_destroyed.fbx", false),
                (WfcPropKind.Fence, "../buildings/neutral/fence_stone_straight.fbx", false),
                (WfcPropKind.OilBarrel, "props/barrel.fbx", true),
                (WfcPropKind.PoisonBarrel, "props/barrel.fbx", true),
                (WfcPropKind.WaterBarrel, "props/bucket_water.fbx", true),
            };

            var propEntries = new List<HexTileCatalog.PropEntry>();
            foreach (var (kind, relPath, isBarrel) in propMap)
            {
                string fbxPath = Path.GetFullPath($"{DecoRoot}/{relPath}").Replace('\\', '/');
                int idx = fbxPath.IndexOf("Assets/");
                if (idx >= 0) fbxPath = fbxPath.Substring(idx);
                var prefab = BuildPropPrefab(fbxPath, $"prop_{kind}", isBarrel, terrainMat);
                if (prefab != null)
                    propEntries.Add(new HexTileCatalog.PropEntry { kind = kind, prefab = prefab });
            }

            var catalog = AssetDatabase.LoadAssetAtPath<HexTileCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<HexTileCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.SetEntries(tileEntries, propEntries);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[HexTileCatalog] Built {tileEntries.Count} lush tiles and {propEntries.Count} props.");
        }

        /// <summary>
        /// Generates a color-graded copy of KayKit's 8x4 swatch palette where the muddy
        /// yellow-olive grass swatch (col 0, row 1 from bottom) becomes rich emerald/meadow
        /// green and stone/foliage/river tones are harmonized for tabletop fantasy diorama look.
        /// </summary>
        public static Material GetOrCreateLushTerrainMaterial()
        {
            EnsureFolder("Assets/Art/Environment");
            EnsureFolder("Assets/Materials/Environment");

            var srcImporter = AssetImporter.GetAtPath(SourcePalettePath) as TextureImporter;
            if (srcImporter != null && !srcImporter.isReadable)
            {
                srcImporter.isReadable = true;
                srcImporter.SaveAndReimport();
            }

            var srcTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SourcePalettePath);
            if (srcTex != null)
            {
                int w = srcTex.width;
                int h = srcTex.height;
                var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var pixels = srcTex.GetPixels();
                int cellW = w / 8;
                int cellH = h / 4;

                for (int y = 0; y < h; y++)
                {
                    int rowFromBottom = Mathf.Clamp(y / cellH, 0, 3);
                    float localV = (y % cellH) / (float)Mathf.Max(1, cellH - 1);

                    for (int x = 0; x < w; x++)
                    {
                        int col = Mathf.Clamp(x / cellW, 0, 7);
                        Color c = pixels[y * w + x];

                        // Row 1 from bottom (row 2 from top), Col 0 = Main hex grass swatch!
                        // Transform muddy olive-yellow into rich painted fantasy emerald-meadow green
                        if (col == 0 && rowFromBottom == 1)
                        {
                            Color darkGrass = new Color(0.17f, 0.39f, 0.21f, 1f);
                            Color brightGrass = new Color(0.32f, 0.62f, 0.29f, 1f);
                            c = Color.Lerp(darkGrass, brightGrass, localV);
                        }
                        // Row 2 from bottom, Col 4 = Secondary light grass / foliage swatch -> deeper lush green
                        else if (col == 4 && rowFromBottom == 2)
                        {
                            Color darkLeaf = new Color(0.14f, 0.38f, 0.19f, 1f);
                            Color brightLeaf = new Color(0.28f, 0.56f, 0.25f, 1f);
                            c = Color.Lerp(darkLeaf, brightLeaf, localV);
                        }
                        // Row 1 from bottom, Col 1 = Pine tree emerald -> slightly richer forest pine
                        else if (col == 1 && rowFromBottom == 1)
                        {
                            Color deepPine = new Color(0.06f, 0.24f, 0.17f, 1f);
                            Color brightPine = new Color(0.11f, 0.44f, 0.27f, 1f);
                            c = Color.Lerp(deepPine, brightPine, localV);
                        }
                        // Row 2 from bottom, Col 0 & 1 = River / water blue swatches -> cohesive sapphire-teal
                        else if (col == 1 && rowFromBottom == 2)
                        {
                            Color deepRiv = new Color(0.06f, 0.22f, 0.44f, 1f);
                            Color shallowRiv = new Color(0.12f, 0.48f, 0.66f, 1f);
                            c = Color.Lerp(deepRiv, shallowRiv, localV);
                        }
                        // Row 1 from bottom, Col 3 & 4 = Dirt road / beach sand -> warmer natural sandstone
                        else if ((col == 3 || col == 4) && rowFromBottom == 1)
                        {
                            c = Color.Lerp(c, new Color(0.76f, 0.64f, 0.46f, 1f), 0.35f);
                        }

                        pixels[y * w + x] = c;
                    }
                }

                dst.SetPixels(pixels);
                dst.Apply();
                File.WriteAllBytes(LushPaletteTexPath, dst.EncodeToPNG());
                Object.DestroyImmediate(dst);
                AssetDatabase.ImportAsset(LushPaletteTexPath, ImportAssetOptions.ForceUpdate);

                var dstImporter = AssetImporter.GetAtPath(LushPaletteTexPath) as TextureImporter;
                if (dstImporter != null)
                {
                    dstImporter.sRGBTexture = true;
                    dstImporter.filterMode = FilterMode.Bilinear;
                    dstImporter.wrapMode = TextureWrapMode.Clamp;
                    dstImporter.textureCompression = TextureImporterCompression.Uncompressed;
                    dstImporter.SaveAndReimport();
                }
            }

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(LushPaletteTexPath);
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(LushTerrainMatPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, LushTerrainMatPath);
            }
            mat.shader = urpLit;
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.08f);
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_EnvironmentReflections", 0.35f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject BuildTilePrefab(
            string fbxPath,
            string name,
            bool addHexCell,
            Material terrainMat,
            Material waterMat,
            WfcTileKind kind)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (source == null)
            {
                Debug.LogWarning($"[HexTileCatalog] Missing FBX: {fbxPath}");
                return null;
            }

            string savePath = $"{PrefabOutDir}/{name}.prefab";
            var root = (GameObject)PrefabUtility.InstantiatePrefab(source);
            root.name = name;
            root.layer = HexLayer;

            var mf = root.GetComponentInChildren<MeshFilter>();
            if (addHexCell && mf != null && mf.sharedMesh != null)
            {
                var col = root.GetComponent<MeshCollider>();
                if (col == null) col = root.AddComponent<MeshCollider>();
                col.sharedMesh = mf.sharedMesh;
                col.convex = false;
            }

            if (name == "wfc_Water")
            {
                // Disable solid water-hex renderer so our unified depth-foam StylizedWater_URP sea plane flows seamlessly!
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    r.enabled = false;
            }
            else if (terrainMat != null)
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = terrainMat;
            }

            // Attach an unmistakable 3D medieval bridge mesh onto river crossing tiles
            if (kind == WfcTileKind.RiverCrossingA || kind == WfcTileKind.RiverCrossingB)
            {
                var bridgeFbx = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/buildings/neutral/building_bridge_A.fbx");
                if (bridgeFbx != null)
                {
                    var bridge = (GameObject)Object.Instantiate(bridgeFbx, root.transform, false);
                    bridge.name = "StoneWoodBridge";
                    // RiverCrossingA: road runs dirs (1,4) -> 150 deg; RiverCrossingB: road runs dirs (2,5) -> 30 deg
                    float yaw = kind == WfcTileKind.RiverCrossingA ? 150f : 30f;
                    bridge.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                    bridge.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    bridge.transform.localScale = new Vector3(0.95f, 0.92f, 0.96f);
                    if (terrainMat != null)
                    {
                        foreach (var r in bridge.GetComponentsInChildren<Renderer>(true))
                            r.sharedMaterial = terrainMat;
                    }
                }
            }

            if (addHexCell && root.GetComponent<HexCell>() == null)
                root.AddComponent<HexCell>();

            var saved = PrefabUtility.SaveAsPrefabAsset(root, savePath);
            Object.DestroyImmediate(root);
            return saved;
        }

        public static Material GetOrCreateWaterMaterial()
        {
            EnsureFolder("Assets/Resources/Materials");
            const string matPath = "Assets/Resources/Materials/StylizedWater_URP.mat";
            var shader = Shader.Find("ProjectDungeons/StylizedWater_URP");
            if (shader == null) return null;

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.shader = shader;
            mat.SetColor("_ShallowColor", new Color(0.14f, 0.64f, 0.76f, 0.88f));
            mat.SetColor("_MidColor", new Color(0.06f, 0.32f, 0.54f, 0.94f));
            mat.SetColor("_DeepColor", new Color(0.04f, 0.16f, 0.34f, 0.98f));
            mat.SetColor("_FoamColor", new Color(0.94f, 0.98f, 1.0f, 0.92f));
            mat.SetFloat("_WaveSpeed", 0.42f);
            mat.SetFloat("_WaveScale", 0.48f);
            mat.SetFloat("_WaveHeight", 0.014f);
            mat.SetFloat("_FoamDepth", 0.95f);
            mat.SetFloat("_ShallowDepth", 2.4f);
            mat.SetFloat("_SparklePower", 128f);
            mat.SetFloat("_FresnelPower", 3.4f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject BuildPropPrefab(string fbxPath, string name, bool isBarrel, Material terrainMat)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (source == null)
            {
                Debug.LogWarning($"[HexTileCatalog] Missing prop FBX: {fbxPath}");
                return null;
            }

            string savePath = $"{PrefabOutDir}/{name}.prefab";
            var root = (GameObject)PrefabUtility.InstantiatePrefab(source);
            root.name = name;

            if (terrainMat != null)
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = terrainMat;
            }

            if (isBarrel)
            {
                if (root.GetComponent<SurfaceBarrel>() == null)
                    root.AddComponent<SurfaceBarrel>();
                root.transform.localScale = Vector3.one * 1.45f;
            }

            var saved = PrefabUtility.SaveAsPrefabAsset(root, savePath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
