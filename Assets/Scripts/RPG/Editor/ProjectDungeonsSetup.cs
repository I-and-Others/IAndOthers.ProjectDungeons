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

            result[CharacterType.Warrior] = CreateCharacter(
                "Warrior", CharacterType.Warrior, skills, items,
                strength: 12, finesse: 8, intelligence: 8, constitution: 12, memory: 8, wits: 8,
                prefabName: "Knight");

            result[CharacterType.Rogue] = CreateCharacter(
                "Rogue", CharacterType.Rogue, skills, items,
                strength: 8, finesse: 14, intelligence: 8, constitution: 10, memory: 8, wits: 10,
                prefabName: "Archer");

            result[CharacterType.Mage] = CreateCharacter(
                "Mage", CharacterType.Mage, skills, items,
                strength: 8, finesse: 8, intelligence: 14, constitution: 8, memory: 10, wits: 10,
                prefabName: "Cleric");

            result[CharacterType.Priest] = CreateCharacter(
                "Priest", CharacterType.Priest, skills, items,
                strength: 8, finesse: 8, intelligence: 12, constitution: 10, memory: 10, wits: 10,
                prefabName: "Cleric");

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
            if (!File.Exists(ProjectDungeonsOneJSSetup.TownScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

                BuildGround();
                BuildBuildingMarker("Market", new Vector3(-8, 0, 8), new Color(0.95f, 0.75f, 0.2f), "building.02.blacksmith.nobg");
                BuildBuildingMarker("Inn", new Vector3(8, 0, 8), new Color(0.3f, 0.85f, 0.7f), "building.01.temple.nobg");
                BuildBuildingMarker("Camp", new Vector3(-8, 0, -8), new Color(0.35f, 0.6f, 0.95f), "barracks.01");
                BuildBuildingMarker("Journey Gate", new Vector3(8, 0, -8), new Color(0.95f, 0.4f, 0.3f), "building.06.house.nobg");

                var managerGO = new GameObject("TownManager");
                var manager = managerGO.AddComponent<TownManager>();
                manager.heroRoster = new[]
                {
                    LoadCharacter("Rogue"),
                    LoadCharacter("Priest"),
                    LoadCharacter("Mage"),
                    LoadCharacter("Warrior")
                };

                EditorSceneManager.SaveScene(scene, ProjectDungeonsOneJSSetup.TownScenePath);
                Debug.Log("[Setup] Town scene created.");
            }

            // Register both scenes in Build Settings (SceneManager.LoadScene by name)
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ProjectDungeonsOneJSSetup.BattlePath, true),
                new EditorBuildSettingsScene(ProjectDungeonsOneJSSetup.TownScenePath, true)
            };

            // Wire the roster if the scene already existed
            var townScene = EditorSceneManager.OpenScene(ProjectDungeonsOneJSSetup.TownScenePath, OpenSceneMode.Single);
            var townManager = Object.FindAnyObjectByType<TownManager>();
            if (townManager != null && (townManager.heroRoster == null || townManager.heroRoster.Length == 0))
            {
                townManager.heroRoster = new[]
                {
                    LoadCharacter("Rogue"),
                    LoadCharacter("Priest"),
                    LoadCharacter("Mage"),
                    LoadCharacter("Warrior")
                };
                EditorSceneManager.MarkSceneDirty(townScene);
                EditorSceneManager.SaveScene(townScene);
            }

            // OneJS scaffold for the town UI
            ProjectDungeonsOneJSSetup.SetupOneJSForTown();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Setup] Town scene + build settings ready.");
        }

        private static CharacterData LoadCharacter(string name)
        {
            return AssetDatabase.LoadAssetAtPath<CharacterData>($"{CharactersDir}/{name}.asset");
        }

        private static void BuildGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0, -0.1f, 0);
            ground.transform.localScale = new Vector3(42, 0.2f, 42);
            var renderer = ground.GetComponent<Renderer>();
            if (renderer != null)
                renderer.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    color = new Color(0.13f, 0.14f, 0.16f)
                };
        }

        private static void BuildBuildingMarker(string name, Vector3 position, Color color, string iconKey)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            marker.name = name;
            marker.transform.position = position + Vector3.up * 0.25f;
            marker.transform.localScale = new Vector3(1.6f, 0.5f, 1.6f);
            var renderer = marker.GetComponent<Renderer>();
            if (renderer != null)
                renderer.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };

            // Best-effort icon billboard from the icon catalog
            var iconGO = new GameObject("Icon");
            iconGO.transform.SetParent(marker.transform, false);
            iconGO.transform.localPosition = new Vector3(0, 1.3f, 0);
            var sprite = ProjectDungeons.RPG.IconCatalog.Instance != null ? ProjectDungeons.RPG.IconCatalog.Instance.Get(iconKey) : null;
            if (sprite != null)
            {
                var spriteRenderer = iconGO.AddComponent<SpriteRenderer>();
                spriteRenderer.sprite = sprite;
                spriteRenderer.sortingOrder = 10;
            }
        }

        #endregion
    }
}
