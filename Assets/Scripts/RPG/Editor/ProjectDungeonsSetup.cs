using System.Collections.Generic;
using System.IO;
using ProjectDungeons.RPG;
using ProjectDungeons.Town;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>
    /// One-click project setup: rebuilds the icon catalog, materializes every
    /// skill/item definition from SkillLibrary/ItemLibrary as .asset files,
    /// creates the four party characters (Rogue, Mage, Priest, Warrior), and
    /// wires them into the Battle's WorldSettingManager. Also runnable
    /// headless via -executeMethod (batchmode CI).
    /// </summary>
    public static class ProjectDungeonsSetup
    {
        private const string RootDir = "Assets/ScriptableObjects";
        private const string SkillsDir = RootDir + "/Skills";
        private const string ItemsDir = RootDir + "/Items";
        private const string CharactersDir = RootDir + "/Characters";
        private const string ScenePath = "Assets/Scenes/Battle.unity";

        /// <summary>Catalog rebuild only (used by diagnostics).</summary>
        public static void RebuildCatalogOnly()
        {
            IconCatalogBuilder.RebuildCatalog();
        }

        [MenuItem("Tools/Project Dungeons/Setup All Assets")]
        public static void SetupAll()
        {            EnsureFolder(RootDir);
            EnsureFolder(SkillsDir);
            EnsureFolder(ItemsDir);
            EnsureFolder(CharactersDir);

            Debug.Log("[Setup] Rebuilding icon catalog...");
            IconCatalogBuilder.RebuildCatalog();

            Debug.Log("[Setup] Rebuilding VFX catalog...");
            VfxCatalogBuilder.RebuildVfxCatalog();

            Debug.Log("[Setup] Creating skill assets...");
            var skills = CreateSkillAssets();

            Debug.Log("[Setup] Creating item assets...");
            var items = CreateItemAssets();

            Debug.Log("[Setup] Creating character assets...");
            var characters = CreateCharacterAssets(skills, items);

            Debug.Log("[Setup] Creating enemy assets...");
            var enemies = EnemyFactory.CreateEnemyAssets();

            Debug.Log("[Setup] Rebuilding animations (KayKit Rig_Medium)...");
            AnimationRebuilder.RebuildAll();

            Debug.Log("[Setup] Wiring Battle WorldSettingManager...");
            WireScene(characters, enemies);

            Debug.Log("[Setup] Auto-assigning icons...");
            IconCatalogBuilder.AutoAssignIcons();

            CreateTownScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Setup] Done. Skills: {skills.Count}, Items: {items.Count}, Characters: {characters.Count}");
        }

        #region Skills

        /// <summary>Materializes every skill from the library as an asset (by skillId). Returns them by id.</summary>
        public static Dictionary<string, SkillDefinition> CreateSkillAssets()
        {
            var result = new Dictionary<string, SkillDefinition>();

            var all = new List<SkillDefinition>();
            all.AddRange(SkillLibrary.GetClassSkills(CharacterType.Warrior));
            all.AddRange(SkillLibrary.GetClassSkills(CharacterType.Rogue));
            all.AddRange(SkillLibrary.GetClassSkills(CharacterType.Mage));
            all.AddRange(SkillLibrary.GetClassSkills(CharacterType.Priest));

            foreach (var skill in all)
            {
                string path = $"{SkillsDir}/{skill.skillId}.asset";
                CreateOrReplace(skill, path);
                // Re-load the ASSET from disk: the in-memory instance may be an
                // unsaved copy (CopySerialized path), and references to it would
                // serialize as null in downstream assets.
                result[skill.skillId] = AssetDatabase.LoadAssetAtPath<SkillDefinition>(path);
            }

            return result;
        }

        #endregion

        #region Items

        /// <summary>Materializes every item from the library as an asset (by itemId). Returns them by id.</summary>
        public static Dictionary<string, ItemDefinition> CreateItemAssets()
        {
            var result = new Dictionary<string, ItemDefinition>();

            foreach (var item in ItemLibrary.GetAllDefinitions())
            {
                string path = $"{ItemsDir}/{item.itemId}.asset";
                CreateOrReplace(item, path);
                // Re-load the ASSET from disk (see CreateSkillAssets note).
                result[item.itemId] = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            }

            return result;
        }

        #endregion

        #region Characters

        public static Dictionary<CharacterType, CharacterData> CreateCharacterAssets(
            Dictionary<string, SkillDefinition> skills,
            Dictionary<string, ItemDefinition> items)
        {
            var result = new Dictionary<CharacterType, CharacterData>();

            if (skills == null) skills = new Dictionary<string, SkillDefinition>();
            if (items == null) items = new Dictionary<string, ItemDefinition>();

            EnsureHeroVariantPrefabs();

            result[CharacterType.Warrior] = CreateCharacter(
                "Warrior", CharacterType.Warrior, skills, items,
                strength: 12, finesse: 8, intelligence: 8, constitution: 12, memory: 8, wits: 8,
                prefabName: "Knight");

            result[CharacterType.Rogue] = CreateCharacter(
                "Rogue", CharacterType.Rogue, skills, items,
                strength: 8, finesse: 14, intelligence: 8, constitution: 10, memory: 8, wits: 10,
                prefabName: "Rogue");

            result[CharacterType.Mage] = CreateCharacter(
                "Mage", CharacterType.Mage, skills, items,
                strength: 8, finesse: 8, intelligence: 14, constitution: 8, memory: 10, wits: 10,
                prefabName: "Cleric");

            result[CharacterType.Priest] = CreateCharacter(
                "Priest", CharacterType.Priest, skills, items,
                strength: 8, finesse: 8, intelligence: 12, constitution: 10, memory: 10, wits: 10,
                prefabName: "Priest");

            return result;
        }

        private static CharacterData CreateCharacter(
            string name, CharacterType type,
            Dictionary<string, SkillDefinition> skills,
            Dictionary<string, ItemDefinition> items,
            int strength, int finesse, int intelligence, int constitution, int memory, int wits,
            string prefabName)
        {
            string path = $"{CharactersDir}/{name}.asset";

            var character = ScriptableObject.CreateInstance<CharacterData>();
            character.name = name;
            character.characterName = name;
            character.characterType = type;
            character.characterPrefab = FindPrefab(prefabName);

            character.strength = strength;
            character.finesse = finesse;
            character.intelligence = intelligence;
            character.constitution = constitution;
            character.memory = memory;
            character.wits = wits;
            character.level = 1;

            // Basic attack flavored per class
            character.attackName = type == CharacterType.Mage || type == CharacterType.Priest ? "Staff Strike" : "Attack";
            character.attackDamage = 8;
            character.attackType = SkillType.PhysicalAttack;

            // Starting skills: first 3 of the class table, equipped by default
            var starting = SkillLibrary.GetStartingSkills(type);
            foreach (var skill in starting)
            {
                if (skills.TryGetValue(skill.skillId, out var asset))
                {
                    character.startingSkills.Add(asset);
                    character.startingEquipped.Add(asset);
                }
            }

            // Starting gear from the item library
            var gear = ItemLibrary.GetStarterGear(type);
            character.startingMainHand = GetItem<WeaponData>(items, gear.mainHand);
            character.startingOffHand = GetItem<WeaponData>(items, gear.offHand);
            character.startingHead = GetItem<ArmorData>(items, gear.head);
            character.startingChest = GetItem<ArmorData>(items, gear.chest);
            character.startingFeet = GetItem<ArmorData>(items, gear.feet);

            CreateOrReplace(character, path);
            return AssetDatabase.LoadAssetAtPath<CharacterData>(path);
        }

        private static T GetItem<T>(Dictionary<string, ItemDefinition> items, ItemDefinition source) where T : ItemDefinition
        {
            if (source == null || !items.TryGetValue(source.itemId, out var asset)) return null;
            return asset as T;
        }

        private static GameObject FindPrefab(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets($"t:Prefab {name}"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.StartsWith("Assets/Prefabs/Character/")) continue;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null) return prefab;
            }
            Debug.LogWarning($"[Setup] Prefab '{name}' not found in Assets/Prefabs/Character; character will have no model.");
            return null;
        }

        /// <summary>
        /// Ensures Rogue.prefab and Priest.prefab exist as visually distinct prefabs
        /// (Rogue from Archer/Rogue base, Priest from Cleric without Wizard Hat + gold-ivory robes).
        /// </summary>
        private static void EnsureHeroVariantPrefabs()
        {
            const string archerPath = "Assets/Prefabs/Character/Archer.prefab";
            const string roguePath = "Assets/Prefabs/Character/Rogue.prefab";
            const string clericPath = "Assets/Prefabs/Character/Cleric.prefab";
            const string priestPath = "Assets/Prefabs/Character/Priest.prefab";

            if (File.Exists(archerPath) && !File.Exists(roguePath))
            {
                AssetDatabase.CopyAsset(archerPath, roguePath);
            }

            if (File.Exists(clericPath))
            {
                if (!File.Exists(priestPath))
                    AssetDatabase.CopyAsset(clericPath, priestPath);

                // Customize Priest silhouette: hide Mage_Hat, show open Spellbook, tint robes gold-ivory
                EnsureFolder("Assets/Materials/Characters");
                const string priestMatPath = "Assets/Materials/Characters/PriestRobes_URP.mat";
                var priestMat = AssetDatabase.LoadAssetAtPath<Material>(priestMatPath);
                if (priestMat == null)
                {
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(
                        "Assets/AssetPacks/KayKit_Adventurers_1.0_FREE/Textures/mage_texture.png");
                    var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    priestMat = new Material(shader)
                    {
                        color = new Color(1.0f, 0.93f, 0.72f),
                    };
                    if (tex != null) priestMat.mainTexture = tex;
                    AssetDatabase.CreateAsset(priestMat, priestMatPath);
                }

                var root = PrefabUtility.LoadPrefabContents(priestPath);
                try
                {
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "Mage_Hat") t.gameObject.SetActive(false);
                        else if (t.name == "Spellbook_open") t.gameObject.SetActive(true);
                        else if (t.name == "1H_Wand") t.gameObject.SetActive(false);
                        else if (t.name == "2H_Staff") t.gameObject.SetActive(true);
                    }
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        r.sharedMaterial = priestMat;
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, priestPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        #endregion

        #region Scene wiring

        /// <summary>Sets the Battle scene WorldSettingManager heroes + enemy pool.</summary>
        public static void WireScene(Dictionary<CharacterType, CharacterData> characters, Dictionary<string, EnemyData> enemies = null)
        {
            if (!File.Exists(ScenePath))
            {
                Debug.LogWarning($"[Setup] Scene not found: {ScenePath}. Skipping scene wiring.");
                return;
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var worldSettings = Object.FindAnyObjectByType<WorldSettingManager>();
            if (worldSettings == null)
            {
                Debug.LogWarning("[Setup] WorldSettingManager not found in scene. Skipping scene wiring.");
                return;
            }

            // Load the character assets fresh from disk — in-memory instances may
            // have been invalidated by asset database operations during setup.
            var rogue = AssetDatabase.LoadAssetAtPath<CharacterData>($"{CharactersDir}/Rogue.asset");
            var priest = AssetDatabase.LoadAssetAtPath<CharacterData>($"{CharactersDir}/Priest.asset");
            var mage = AssetDatabase.LoadAssetAtPath<CharacterData>($"{CharactersDir}/Mage.asset");
            var warrior = AssetDatabase.LoadAssetAtPath<CharacterData>($"{CharactersDir}/Warrior.asset");

            if (rogue == null || priest == null || mage == null || warrior == null)
            {
                Debug.LogError($"[Setup] Character assets missing on disk: rogue={rogue != null}, priest={priest != null}, mage={mage != null}, warrior={warrior != null}");
                return;
            }

            // Direct field assignment (no SerializedObject), then dirty + save.
            worldSettings.heroesToSpawn = new[] { rogue, priest, mage, warrior };

            var worldGen = Object.FindAnyObjectByType<WorldGenerator>();
            if (worldGen != null)
            {
                worldGen.useRandomSeed = true;
                worldGen.hexSize = 1.1547f;
                EditorUtility.SetDirty(worldGen);
            }

            if (enemies != null && enemies.Count > 0)
            {
                var enemyList = new List<EnemyData>();
                enemyList.AddRange(enemies.Values);
                worldSettings.enemiesToSpawn = enemyList.ToArray();
            }

            EditorUtility.SetDirty(worldSettings);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            bool saved = EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Setup] Scene saved: {saved}");

            // Verify from disk: reopen the scene and print what was serialized.
            var verifyScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var verifyManager = Object.FindAnyObjectByType<WorldSettingManager>();
            if (verifyManager != null && verifyManager.heroesToSpawn != null)
            {
                for (int i = 0; i < verifyManager.heroesToSpawn.Length; i++)
                {
                    var hero = verifyManager.heroesToSpawn[i];
                    Debug.Log($"[Setup] Verify heroesToSpawn[{i}] = {(hero != null ? hero.name : "NULL")}");
                }
            }

            EditorSceneManager.SaveScene(verifyScene);
            Debug.Log($"[Setup] Battle heroesToSpawn -> Rogue, Priest, Mage, Warrior; enemies -> {enemies?.Count ?? 0} types");
        }

        #endregion

        #region Helpers

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        /// <summary>
        /// Creates the asset, or overwrites an existing one in place via
        /// CopySerialized (keeps the GUID stable so scene/prefab references
        /// never break across setup runs).
        /// </summary>
        private static void CreateOrReplace(ScriptableObject instance, string path)
        {
            if (instance == null)
            {
                Debug.LogWarning($"[Setup] Skipping destroyed instance for {path}");
                return;
            }

            var existing = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (existing != null && existing.GetType() == instance.GetType())
            {
                EditorUtility.CopySerialized(instance, existing);
                EditorUtility.SetDirty(existing);
                return;
            }
            if (existing != null)
                AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(instance, path);
        }

        /// <summary>
        /// Creates the Town hub scene (if missing), wires the hero roster and
        /// OneJS, and registers both scenes in Build Settings. Headless-safe.
        /// </summary>
        public static void CreateTownScene()
        {
            var scene = File.Exists(ProjectDungeonsOneJSSetup.TownScenePath)
                ? EditorSceneManager.OpenScene(ProjectDungeonsOneJSSetup.TownScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var terrainMat = HexTileCatalogBuilder.GetOrCreateLushTerrainMaterial();
            var waterMat = HexTileCatalogBuilder.GetOrCreateWaterMaterial();
            SanctuaryDioramaBuilder.Build(terrainMat, waterMat);

            var townManager = Object.FindAnyObjectByType<TownManager>();
            if (townManager == null)
            {
                var managerGO = new GameObject("TownManager");
                townManager = managerGO.AddComponent<TownManager>();
            }
            townManager.heroRoster = new[]
            {
                LoadCharacter("Rogue"),
                LoadCharacter("Priest"),
                LoadCharacter("Mage"),
                LoadCharacter("Warrior")
            };

            if (Object.FindAnyObjectByType<SoundEffectsManager>() == null)
                new GameObject("SoundEffectsManager").AddComponent<SoundEffectsManager>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ProjectDungeonsOneJSSetup.TownScenePath);

            // Register Town as index 0 (Main Menu + Sanctuary entry), Battle as index 1
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ProjectDungeonsOneJSSetup.TownScenePath, true),
                new EditorBuildSettingsScene(ProjectDungeonsOneJSSetup.BattlePath, true)
            };

            // OneJS scaffold for the town UI
            ProjectDungeonsOneJSSetup.SetupOneJSForTown();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Setup] Town scene + KayKit 3D hub + build settings ready.");
        }

        private static CharacterData LoadCharacter(string name)
        {
            return AssetDatabase.LoadAssetAtPath<CharacterData>($"{CharactersDir}/{name}.asset");
        }

        private static void BuildTownEnvironment()
        {
            var oldRoot = GameObject.Find("TownHub3D");
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);

            // Clean legacy placeholder primitives if upgrading an older Town.unity
            foreach (var legacyName in new[] { "Ground", "Market", "Inn", "Camp", "Journey Gate" })
            {
                var go = GameObject.Find(legacyName);
                if (go != null) Object.DestroyImmediate(go);
            }

            var hub = new GameObject("TownHub3D");

            // Frame Main Camera over the medieval square
            var cam = Camera.main;
            if (cam != null)
            {
                cam.transform.position = new Vector3(0f, 9.5f, -12.5f);
                cam.transform.rotation = Quaternion.Euler(34f, 0f, 0f);
                cam.backgroundColor = new Color(0.08f, 0.11f, 0.16f);
            }

            // Directional Light shadows (Skybox & PostFX handled by VisualPolishSetup)
            var light = Object.FindAnyObjectByType<Light>();
            if (light != null && light.type == LightType.Directional)
            {
                light.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
                light.color = new Color(1f, 0.93f, 0.80f);
                light.intensity = 1.25f;
                light.shadows = LightShadows.Soft;
            }

            // Build KayKit hex island floor + cobblestone square
            const string hexRoot = "Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE";
            var grassTile = AssetDatabase.LoadAssetAtPath<GameObject>($"{hexRoot}/tiles/base/hex_grass.fbx");
            var grassBottom = AssetDatabase.LoadAssetAtPath<GameObject>($"{hexRoot}/tiles/base/hex_grass_bottom.fbx");
            var roadCross = AssetDatabase.LoadAssetAtPath<GameObject>($"{hexRoot}/tiles/roads/hex_road_M.fbx");

            const float hexSize = 1.1547f;
            int radius = 5;
            for (int q = -radius; q <= radius; q++)
            {
                int r1 = Mathf.Max(-radius, -q - radius);
                int r2 = Mathf.Min(radius, -q + radius);
                for (int r = r1; r <= r2; r++)
                {
                    float x = hexSize * 1.73205f * (q + r * 0.5f);
                    float z = hexSize * 1.5f * r;
                    bool isCenter = Mathf.Abs(q) <= 1 && Mathf.Abs(r) <= 1 && Mathf.Abs(q + r) <= 1;
                    var tilePrefab = (isCenter && roadCross != null) ? roadCross : grassTile;
                    if (tilePrefab != null)
                    {
                        var tile = (GameObject)PrefabUtility.InstantiatePrefab(tilePrefab, hub.transform);
                        tile.transform.position = new Vector3(x, isCenter ? 0.05f : 0f, z);
                    }
                    if (grassBottom != null)
                    {
                        var cliff = (GameObject)PrefabUtility.InstantiatePrefab(grassBottom, hub.transform);
                        cliff.transform.position = new Vector3(x, -1f, z);
                    }
                }
            }

            // Place KayKit medieval buildings around the square
            PlaceTownAsset(hub.transform, $"{hexRoot}/buildings/blue/building_tavern_blue.fbx", "Inn_Tavern", new Vector3(-4.2f, 0f, 3.6f), 145f, 1.3f);
            PlaceTownAsset(hub.transform, $"{hexRoot}/buildings/blue/building_market_blue.fbx", "Market_Stall", new Vector3(4.2f, 0f, 3.6f), -145f, 1.3f);
            PlaceTownAsset(hub.transform, $"{hexRoot}/buildings/blue/building_barracks_blue.fbx", "Camp_Barracks", new Vector3(-4.6f, 0f, -2.8f), 45f, 1.25f);
            PlaceTownAsset(hub.transform, $"{hexRoot}/buildings/blue/building_castle_blue.fbx", "JourneyGate_Citadel", new Vector3(4.6f, 0f, -2.6f), -45f, 1.2f);
            PlaceTownAsset(hub.transform, $"{hexRoot}/buildings/blue/building_well_blue.fbx", "Town_Well", new Vector3(0f, 0.05f, 0.2f), 0f, 1.15f);
            PlaceTownAsset(hub.transform, $"{hexRoot}/buildings/blue/building_blacksmith_blue.fbx", "Blacksmith", new Vector3(0f, 0f, 5.4f), 180f, 1.25f);

            // Trees around perimeter
            PlaceTownAsset(hub.transform, $"{hexRoot}/decoration/nature/trees_A_large.fbx", "Tree_NW", new Vector3(-7.0f, 0f, 4.5f), 20f, 1.2f);
            PlaceTownAsset(hub.transform, $"{hexRoot}/decoration/nature/trees_A_large.fbx", "Tree_NE", new Vector3(7.0f, 0f, 4.5f), 110f, 1.2f);
            PlaceTownAsset(hub.transform, $"{hexRoot}/decoration/nature/trees_A_cut.fbx", "Tree_SW", new Vector3(-6.8f, 0f, -4.6f), 65f, 1.2f);
            PlaceTownAsset(hub.transform, $"{hexRoot}/decoration/nature/trees_A_cut.fbx", "Tree_SE", new Vector3(6.8f, 0f, -4.6f), -35f, 1.2f);

            // Stylized Ocean surrounding the town island
            var waterMat = HexTileCatalogBuilder.GetOrCreateWaterMaterial();
            if (waterMat != null)
            {
                var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
                sea.name = "TownOceanSea";
                sea.transform.SetParent(hub.transform, false);
                sea.transform.position = new Vector3(0f, -0.22f, 0f);
                sea.transform.localScale = new Vector3(14f, 1f, 14f);
                var col = sea.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
                var ren = sea.GetComponent<Renderer>();
                if (ren != null) ren.sharedMaterial = waterMat;
            }
        }

        private static void PlaceTownAsset(Transform parent, string fbxPath, string name, Vector3 pos, float yaw, float scale)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (asset == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.name = name;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
        }

        #endregion
    }
}
