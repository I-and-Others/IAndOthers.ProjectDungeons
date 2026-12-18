using System.Collections.Generic;
using System.IO;
using ProjectDungeons.RPG;
using UnityEditor;
using UnityEngine;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>
    /// Generates URP-ready, mesh-readable prefabs with MeshCollider + HexCell + Hex Layer (7)
    /// from ALL measured KayKit Medieval Hexagon Pack FBXs (Coast A..E, River A..L + exact-aligned
    /// Bridges, Road A..M, Slopes Low/High, full village &amp; nature props), warms the palette toward
    /// a sunlit felixturner/hex-map-wfc aesthetic, and materializes EVERY stripped-safe runtime
    /// shader material in Assets/Resources/Materials/.
    /// </summary>
    public static class HexTileCatalogBuilder
    {
        public const string CatalogPath = "Assets/Resources/HexTileCatalog.asset";
        public const string LushPaletteTexPath = "Assets/Art/Environment/hexagons_medieval_lush.png";
        public const string LushTerrainMatPath = "Assets/Materials/Environment/HexTerrain_URP.mat";

        private const string PrefabOutDir = "Assets/Prefabs/World/WFC";
        private const string TilesRoot = "Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/tiles";
        private const string DecoRoot = "Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/decoration";
        private const string BuildingsRoot = "Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/buildings";
        private const string SourcePalettePath = "Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/tiles/base/hexagons_medieval.png";
        private const int HexLayer = 7;

        [MenuItem("Tools/Project Dungeons/Rebuild Hex Tile Catalog")]
        public static void RebuildCatalog()
        {
            EnsureFolder("Assets/Resources");
            EnsureFolder("Assets/Resources/Materials");
            EnsureFolder("Assets/Prefabs/World");
            EnsureFolder(PrefabOutDir);

            var terrainMat = GetOrCreateLushTerrainMaterial();
            var waterMat = GetOrCreateWaterMaterial();
            EnsureAllRuntimeMaterials();

            var tileMap = new (WfcTileKind kind, string relPath, bool addHexCell)[]
            {
                (WfcTileKind.Grass, "base/hex_grass.fbx", true),
                (WfcTileKind.GrassBottom, "base/hex_grass_bottom.fbx", false),
                (WfcTileKind.Water, "base/hex_water.fbx", true),
                (WfcTileKind.SlopeLow, "base/hex_grass_sloped_low.fbx", true),
                (WfcTileKind.SlopeHigh, "base/hex_grass_sloped_high.fbx", true),
                (WfcTileKind.CoastA, "coast/waterless/hex_coast_A_waterless.fbx", true),
                (WfcTileKind.CoastB, "coast/waterless/hex_coast_B_waterless.fbx", true),
                (WfcTileKind.CoastC, "coast/waterless/hex_coast_C_waterless.fbx", true),
                (WfcTileKind.CoastD, "coast/waterless/hex_coast_D_waterless.fbx", true),
                (WfcTileKind.CoastE, "coast/waterless/hex_coast_E_waterless.fbx", true),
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
                (WfcTileKind.RoadSlopedHigh, "roads/hex_road_A_sloped_high.fbx", true),
                (WfcTileKind.RiverA, "rivers/waterless/hex_river_A_waterless.fbx", true),
                (WfcTileKind.RiverACurvy, "rivers/waterless/hex_river_A_curvy_waterless.fbx", true),
                (WfcTileKind.RiverB, "rivers/waterless/hex_river_B_waterless.fbx", true),
                (WfcTileKind.RiverC, "rivers/waterless/hex_river_C_waterless.fbx", true),
                (WfcTileKind.RiverD, "rivers/waterless/hex_river_D_waterless.fbx", true),
                (WfcTileKind.RiverE, "rivers/waterless/hex_river_E_waterless.fbx", true),
                (WfcTileKind.RiverF, "rivers/waterless/hex_river_F_waterless.fbx", true),
                (WfcTileKind.RiverG, "rivers/waterless/hex_river_G_waterless.fbx", true),
                (WfcTileKind.RiverH, "rivers/waterless/hex_river_H_waterless.fbx", true),
                (WfcTileKind.RiverI, "rivers/waterless/hex_river_I_waterless.fbx", true),
                (WfcTileKind.RiverJ, "rivers/waterless/hex_river_J_waterless.fbx", true),
                (WfcTileKind.RiverK, "rivers/waterless/hex_river_K_waterless.fbx", true),
                (WfcTileKind.RiverL, "rivers/waterless/hex_river_L_waterless.fbx", true),
                (WfcTileKind.RiverCrossingA, "rivers/waterless/hex_river_crossing_A_waterless.fbx", true),
                (WfcTileKind.RiverCrossingB, "rivers/waterless/hex_river_crossing_B_waterless.fbx", true),
            };

            // Make bridge FBXs readable too so HexSurfaceVisualizer masks bridge decks precisely
            EnsureReadableModel($"{BuildingsRoot}/neutral/building_bridge_A.fbx");
            EnsureReadableModel($"{BuildingsRoot}/neutral/building_bridge_B.fbx");

            var tileEntries = new List<HexTileCatalog.TileEntry>();
            foreach (var (kind, relPath, addHexCell) in tileMap)
            {
                string fbxPath = $"{TilesRoot}/{relPath}";
                EnsureReadableModel(fbxPath);
                var prefab = BuildTilePrefab(fbxPath, $"wfc_{kind}", addHexCell, terrainMat, waterMat, kind);
                if (prefab != null)
                    tileEntries.Add(new HexTileCatalog.TileEntry { kind = kind, prefab = prefab });
            }

            var propMap = new (WfcPropKind kind, string fullPath, bool isBarrel)[]
            {
                (WfcPropKind.TreesLarge, $"{DecoRoot}/nature/trees_A_large.fbx", false),
                (WfcPropKind.TreesCut, $"{DecoRoot}/nature/trees_B_large.fbx", false),
                (WfcPropKind.TreesMedium, $"{DecoRoot}/nature/trees_A_medium.fbx", false),
                (WfcPropKind.TreeSingleA, $"{DecoRoot}/nature/tree_single_A.fbx", false),
                (WfcPropKind.TreeSingleB, $"{DecoRoot}/nature/tree_single_B.fbx", false),
                (WfcPropKind.HillTrees, $"{DecoRoot}/nature/hills_A_trees.fbx", false),
                (WfcPropKind.HillB, $"{DecoRoot}/nature/hills_B_trees.fbx", false),
                (WfcPropKind.MountainGrassTrees, $"{DecoRoot}/nature/mountain_A_grass_trees.fbx", false),
                (WfcPropKind.MountainB, $"{DecoRoot}/nature/mountain_B_grass_trees.fbx", false),
                (WfcPropKind.MountainC, $"{DecoRoot}/nature/mountain_C_grass_trees.fbx", false),
                (WfcPropKind.RockSmall, $"{DecoRoot}/nature/rock_single_A.fbx", false),
                (WfcPropKind.RockB, $"{DecoRoot}/nature/rock_single_B.fbx", false),
                (WfcPropKind.Ruins, $"{BuildingsRoot}/neutral/building_destroyed.fbx", false),
                (WfcPropKind.Fence, $"{BuildingsRoot}/neutral/fence_stone_straight.fbx", false),
                (WfcPropKind.FenceWood, $"{BuildingsRoot}/neutral/fence_wood_straight.fbx", false),
                (WfcPropKind.HomeA, $"{BuildingsRoot}/blue/building_home_A_blue.fbx", false),
                (WfcPropKind.HomeB, $"{BuildingsRoot}/blue/building_home_B_blue.fbx", false),
                (WfcPropKind.Windmill, $"{BuildingsRoot}/blue/building_windmill_blue.fbx", false),
                (WfcPropKind.Watermill, $"{BuildingsRoot}/blue/building_watermill_blue.fbx", false),
                (WfcPropKind.TowerA, $"{BuildingsRoot}/blue/building_tower_A_blue.fbx", false),
                (WfcPropKind.Church, $"{BuildingsRoot}/blue/building_church_blue.fbx", false),
                (WfcPropKind.Grain, $"{BuildingsRoot}/neutral/building_grain.fbx", false),
                (WfcPropKind.Waterlily, $"{DecoRoot}/nature/waterlily_A.fbx", false),
                (WfcPropKind.Waterplant, $"{DecoRoot}/nature/waterplant_A.fbx", false),
                (WfcPropKind.CloudBig, $"{DecoRoot}/nature/cloud_big.fbx", false),
                (WfcPropKind.CloudSmall, $"{DecoRoot}/nature/cloud_small.fbx", false),
                (WfcPropKind.OilBarrel, $"{DecoRoot}/props/barrel.fbx", true),
                (WfcPropKind.PoisonBarrel, $"{DecoRoot}/props/barrel.fbx", true),
                (WfcPropKind.WaterBarrel, $"{DecoRoot}/props/bucket_water.fbx", true),
            };

            var propEntries = new List<HexTileCatalog.PropEntry>();
            foreach (var (kind, fullPath, isBarrel) in propMap)
            {
                bool useCloudMat = kind == WfcPropKind.CloudBig || kind == WfcPropKind.CloudSmall;
                var prefab = BuildPropPrefab(fullPath, $"prop_{kind}", isBarrel, useCloudMat ? null : terrainMat, useCloudMat);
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
            Debug.Log($"[HexTileCatalog] Built {tileEntries.Count} readable tiles, {propEntries.Count} props, and all runtime VFX materials.");
        }

        /// <summary>
        /// Materializes EVERY stripped-safe custom URP shader material into Assets/Resources/Materials/
        /// so standalone Windows builds NEVER strip transparency or fall back to solid black squares.
        /// </summary>
        public static void EnsureAllRuntimeMaterials()
        {
            EnsureFolder("Assets/Resources/Materials");

            CreateOrUpdateMaterial("Assets/Resources/Materials/ContactShadow_URP.mat", "ProjectDungeons/ContactShadow_URP", m =>
            {
                m.SetColor("_ShadowColor", new Color(0.03f, 0.05f, 0.09f, 0.56f));
                m.SetFloat("_Softness", 0.72f);
            });

            CreateOrUpdateMaterial("Assets/Resources/Materials/HexMarkerFill_URP.mat", "ProjectDungeons/HexMarkerFill_URP", m =>
            {
                m.SetColor("_BaseColor", new Color(1.0f, 0.55f, 0.12f, 0.22f));
                m.SetColor("_EdgeColor", new Color(1.0f, 0.76f, 0.24f, 0.52f));
                m.SetFloat("_PulseSpeed", 3.2f);
            });

            CreateOrUpdateMaterial("Assets/Resources/Materials/ComboMarkerFill_URP.mat", "ProjectDungeons/HexMarkerFill_URP", m =>
            {
                m.SetColor("_BaseColor", new Color(1.0f, 0.26f, 0.78f, 0.30f));
                m.SetColor("_EdgeColor", new Color(1.0f, 0.52f, 0.92f, 0.68f));
                m.SetFloat("_PulseSpeed", 4.6f);
            });

            CreateOrUpdateMaterial("Assets/Resources/Materials/HexRingLine_URP.mat", "ProjectDungeons/HexRingLine_URP", m =>
            {
                m.SetColor("_Tint", Color.white);
            });

            CreateOrUpdateMaterial("Assets/Resources/Materials/StylizedHexSurface_URP.mat", "ProjectDungeons/StylizedHexSurface_URP", m =>
            {
                m.SetFloat("_WaterClipY", HexSurfaceVisualizer.WaterPlaneY + 0.02f);
                m.SetFloat("_UseWaterClip", 1f);
            });

            CreateOrUpdateMaterial("Assets/Resources/Materials/SurfaceParticleSoft_URP.mat", "ProjectDungeons/SurfaceParticle_URP", m =>
            {
                m.SetFloat("_ShapeMode", 0f);
                m.SetFloat("_Intensity", 1.0f);
            });

            CreateOrUpdateMaterial("Assets/Resources/Materials/SurfaceParticleFlame_URP.mat", "ProjectDungeons/SurfaceParticleAdditive_URP", m =>
            {
                m.SetFloat("_ShapeMode", 1f);
                m.SetFloat("_Intensity", 1.25f);
            });

            CreateOrUpdateMaterial("Assets/Resources/Materials/SurfaceParticleSpark_URP.mat", "ProjectDungeons/SurfaceParticleAdditive_URP", m =>
            {
                m.SetFloat("_ShapeMode", 2f);
                m.SetFloat("_Intensity", 1.45f);
            });

            CreateOrUpdateMaterial("Assets/Resources/Materials/SurfaceParticleRipple_URP.mat", "ProjectDungeons/SurfaceParticle_URP", m =>
            {
                m.SetFloat("_ShapeMode", 3f);
                m.SetFloat("_Intensity", 1.05f);
            });

            CreateOrUpdateMaterial("Assets/Resources/Materials/TerraIncognita_URP.mat", "ProjectDungeons/TerraIncognita_URP", m =>
            {
                m.SetColor("_BaseColor", new Color(0.56f, 0.60f, 0.66f, 1.0f));
                m.SetColor("_EdgeColor", new Color(0.79f, 0.81f, 0.85f, 1.0f));
                m.SetColor("_InnerTint", new Color(0.72f, 0.69f, 0.62f, 1.0f));
                m.SetFloat("_LineWidth", 0.026f);
            });

            CreateOrUpdateMaterial("Assets/Resources/Materials/OceanSeabed.mat", "Universal Render Pipeline/Unlit", m =>
            {
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.03f, 0.14f, 0.25f, 1f));
            });

            GetOrCreateWaterMaterial();
        }

        private static Material CreateOrUpdateMaterial(string matPath, string shaderName, System.Action<Material> configure)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[HexTileCatalog] Missing shader '{shaderName}' for {matPath}");
                return null;
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.shader = shader;
            configure?.Invoke(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureReadableModel(string fbxPath)
        {
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp != null && !imp.isReadable)
            {
                imp.isReadable = true;
                imp.SaveAndReimport();
            }
        }

        /// <summary>
        /// Generates a sunlit, warm meadow color-graded copy of KayKit's 8x4 swatch palette
        /// (inspired by felixturner/hex-map-wfc) so pine trees, roads, rivers, castles, and
        /// elemental VFX pop with crisp figure-ground contrast.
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

                        // Row 1 col 0 = Main hex grass -> warm sunlit meadow sage-emerald (Image 9 vibe!)
                        if (col == 0 && rowFromBottom == 1)
                        {
                            Color darkGrass = new Color(0.28f, 0.44f, 0.22f, 1f);
                            Color brightGrass = new Color(0.49f, 0.68f, 0.31f, 1f);
                            c = Color.Lerp(darkGrass, brightGrass, localV);
                        }
                        // Secondary foliage swatch -> lush medium emerald
                        else if (col == 4 && rowFromBottom == 2)
                        {
                            Color darkLeaf = new Color(0.18f, 0.39f, 0.20f, 1f);
                            Color brightLeaf = new Color(0.35f, 0.59f, 0.26f, 1f);
                            c = Color.Lerp(darkLeaf, brightLeaf, localV);
                        }
                        // Deep pine trees -> crisp contrasting dark teal-pine
                        else if (col == 1 && rowFromBottom == 1)
                        {
                            Color deepPine = new Color(0.07f, 0.23f, 0.16f, 1f);
                            Color brightPine = new Color(0.14f, 0.42f, 0.24f, 1f);
                            c = Color.Lerp(deepPine, brightPine, localV);
                        }
                        // River / water swatches -> sapphire-teal
                        else if (col == 1 && rowFromBottom == 2)
                        {
                            Color deepRiv = new Color(0.07f, 0.24f, 0.46f, 1f);
                            Color shallowRiv = new Color(0.16f, 0.54f, 0.72f, 1f);
                            c = Color.Lerp(deepRiv, shallowRiv, localV);
                        }
                        // Dirt roads & coastal sand -> warm crisp parchment-sandstone
                        else if ((col == 3 || col == 4) && rowFromBottom == 1)
                        {
                            c = Color.Lerp(c, new Color(0.84f, 0.75f, 0.56f, 1f), 0.48f);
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
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    r.enabled = false;
            }
            else if (terrainMat != null)
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = terrainMat;
            }

            // Attach CAD-exact matching bridge mesh (verified via probe: BridgeA aligns to RiverCrossingA at yaw=0, BridgeB to RiverCrossingB at yaw=0!)
            if (kind == WfcTileKind.RiverCrossingA || kind == WfcTileKind.RiverCrossingB)
            {
                string bridgeFile = kind == WfcTileKind.RiverCrossingA
                    ? $"{BuildingsRoot}/neutral/building_bridge_A.fbx"
                    : $"{BuildingsRoot}/neutral/building_bridge_B.fbx";
                var bridgeFbx = AssetDatabase.LoadAssetAtPath<GameObject>(bridgeFile);
                if (bridgeFbx != null)
                {
                    var bridge = (GameObject)Object.Instantiate(bridgeFbx, root.transform, false);
                    bridge.name = "StoneWoodBridge";
                    bridge.transform.localPosition = Vector3.zero;
                    bridge.transform.localRotation = Quaternion.identity;
                    bridge.transform.localScale = Vector3.one;
                    bridge.layer = HexLayer;
                    var bmf = bridge.GetComponentInChildren<MeshFilter>();
                    if (bmf != null && bmf.sharedMesh != null)
                    {
                        var bcol = bridge.GetComponent<MeshCollider>();
                        if (bcol == null) bcol = bridge.AddComponent<MeshCollider>();
                        bcol.sharedMesh = bmf.sharedMesh;
                        bcol.convex = false;
                    }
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
            mat.SetColor("_ShallowColor", new Color(0.18f, 0.66f, 0.78f, 0.90f));
            mat.SetColor("_MidColor", new Color(0.08f, 0.36f, 0.58f, 0.95f));
            mat.SetColor("_DeepColor", new Color(0.05f, 0.19f, 0.38f, 0.98f));
            mat.SetColor("_FoamColor", new Color(0.95f, 0.99f, 1.0f, 0.94f));
            mat.SetFloat("_WaveSpeed", 0.42f);
            mat.SetFloat("_WaveScale", 0.48f);
            mat.SetFloat("_WaveHeight", 0.012f);
            mat.SetFloat("_FoamDepth", 0.90f);
            mat.SetFloat("_ShallowDepth", 2.4f);
            mat.SetFloat("_SparklePower", 128f);
            mat.SetFloat("_FresnelPower", 3.4f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject BuildPropPrefab(string fbxPath, string name, bool isBarrel, Material terrainMat, bool isCloud)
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

            if (isCloud)
            {
                var cloudMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Environment/LowPolyCloud_URP.mat");
                if (cloudMat == null)
                {
                    EnsureFolder("Assets/Materials/Environment");
                    cloudMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    cloudMat.SetColor("_BaseColor", new Color(0.93f, 0.95f, 0.98f, 1f));
                    cloudMat.SetFloat("_Smoothness", 0.05f);
                    AssetDatabase.CreateAsset(cloudMat, "Assets/Materials/Environment/LowPolyCloud_URP.mat");
                }
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = cloudMat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else if (terrainMat != null)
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
