using System.Collections.Generic;
using System.IO;
using ProjectDungeons.RPG;
using UnityEditor;
using UnityEngine;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>
    /// Generates URP-ready prefabs with MeshCollider + HexCell + Hex Layer (7)
    /// from KayKit Medieval Hexagon Pack FBXs and builds Resources/HexTileCatalog.asset.
    /// </summary>
    public static class HexTileCatalogBuilder
    {
        public const string CatalogPath = "Assets/Resources/HexTileCatalog.asset";
        private const string PrefabOutDir = "Assets/Prefabs/World/WFC";
        private const string TilesRoot = "Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/tiles";
        private const string DecoRoot = "Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/decoration";
        private const int HexLayer = 7;

        [MenuItem("Tools/Project Dungeons/Rebuild Hex Tile Catalog")]
        public static void RebuildCatalog()
        {
            EnsureFolder("Assets/Resources");
            EnsureFolder("Assets/Prefabs/World");
            EnsureFolder(PrefabOutDir);

            var tileMap = new (WfcTileKind kind, string relPath, bool walkableCollider)[]
            {
                (WfcTileKind.Grass, "base/hex_grass.fbx", true),
                (WfcTileKind.GrassBottom, "base/hex_grass_bottom.fbx", false),
                (WfcTileKind.Water, "base/hex_water.fbx", true),
                (WfcTileKind.SlopeLow, "base/hex_grass_sloped_low.fbx", true),
                (WfcTileKind.CoastA, "coast/hex_coast_A.fbx", true),
                (WfcTileKind.CoastB, "coast/hex_coast_B.fbx", true),
                (WfcTileKind.CoastC, "coast/hex_coast_C.fbx", true),
                (WfcTileKind.CoastD, "coast/hex_coast_D.fbx", true),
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
                (WfcTileKind.RiverA, "rivers/hex_river_A.fbx", true),
                (WfcTileKind.RiverB, "rivers/hex_river_B.fbx", true),
                (WfcTileKind.RiverC, "rivers/hex_river_C.fbx", true),
                (WfcTileKind.RiverD, "rivers/hex_river_D.fbx", true),
                (WfcTileKind.RiverE, "rivers/hex_river_E.fbx", true),
                (WfcTileKind.RiverF, "rivers/hex_river_F.fbx", true),
                (WfcTileKind.RiverCrossingA, "rivers/hex_river_crossing_A.fbx", true),
                (WfcTileKind.RiverCrossingB, "rivers/hex_river_crossing_B.fbx", true),
            };

            var tileEntries = new List<HexTileCatalog.TileEntry>();
            foreach (var (kind, relPath, addHexCell) in tileMap)
            {
                var prefab = BuildTilePrefab($"{TilesRoot}/{relPath}", $"wfc_{kind}", addHexCell);
                if (prefab != null)
                    tileEntries.Add(new HexTileCatalog.TileEntry { kind = kind, prefab = prefab });
            }

            var propMap = new (WfcPropKind kind, string relPath, bool isBarrel)[]
            {
                (WfcPropKind.TreesLarge, "nature/trees_A_large.fbx", false),
                (WfcPropKind.TreesCut, "nature/trees_A_cut.fbx", false),
                (WfcPropKind.HillTrees, "nature/hills_A_trees.fbx", false),
                (WfcPropKind.MountainGrassTrees, "nature/mountain_A_grass_trees.fbx", false),
                (WfcPropKind.RockSmall, "nature/rock_single_A.fbx", false),
                (WfcPropKind.Ruins, "../buildings/neutral/building_destroyed.fbx", false),
                (WfcPropKind.Fence, "../buildings/neutral/fence_wood_straight.fbx", false),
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
                var prefab = BuildPropPrefab(fbxPath, $"prop_{kind}", isBarrel);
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
            Debug.Log($"[HexTileCatalog] Built {tileEntries.Count} tiles and {propEntries.Count} props.");
        }

        private static GameObject BuildTilePrefab(string fbxPath, string name, bool addHexCell)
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
                var waterMat = GetOrCreateWaterMaterial();
                if (waterMat != null)
                {
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                        r.sharedMaterial = waterMat;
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
            mat.SetColor("_ShallowColor", new Color(0.10f, 0.56f, 0.78f, 0.90f));
            mat.SetColor("_DeepColor", new Color(0.04f, 0.20f, 0.42f, 0.96f));
            mat.SetColor("_FoamColor", new Color(0.76f, 0.93f, 1f, 0.65f));
            mat.SetFloat("_WaveSpeed", 0.45f);
            mat.SetFloat("_WaveScale", 0.22f);
            mat.SetFloat("_WaveHeight", 0.025f);
            mat.SetFloat("_FoamThreshold", 0.80f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject BuildPropPrefab(string fbxPath, string name, bool isBarrel)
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
