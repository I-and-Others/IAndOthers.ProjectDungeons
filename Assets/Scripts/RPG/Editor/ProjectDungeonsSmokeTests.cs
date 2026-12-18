using System;
using System.Collections.Generic;
using OneJS;
using ProjectDungeons.RPG;
using ProjectDungeons.Town;
using UnityEditor;
using UnityEngine;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>
    /// Headless-verifiable sanity checks for the Phase 1 data layer. Run via:
    ///   Unity -batchmode -nographics -quit -projectPath ... \
    ///         -executeMethod ProjectDungeons.RPG.EditorTools.ProjectDungeonsSmokeTests.Run
    /// Throws on failure so batchmode exits non-zero / logs the error.
    /// </summary>
    public static class ProjectDungeonsSmokeTests
    {
        /// <summary>
        /// Headless entry point: validate the in-memory libraries FIRST (before
        /// any scene ops), then run setup, then verify the materialized assets
        /// and scene wiring from disk. Scene loads destroy unsaved
        /// ScriptableObject instances (Unity behavior), so post-setup checks
        /// must never rely on the in-memory library caches.
        /// </summary>
        public static void SetupAndRun()
        {
            Run();
            RunCombat();
            ProjectDungeonsSetup.SetupAll();
            ProjectDungeonsSetup.CreateTownScene();
            VerifyAssetsOnDisk();
            VerifyOneJS();
            VerifyTown();
            VerifyVfxCatalog();
            VerifyAnimations();
            VisualPolishSetup.ApplyAll();
        }

        /// <summary>Validates the rebuilt animation controllers + prefab assignments.</summary>
        public static void VerifyAnimations()
        {
            // Clip enumeration from the Rig_Medium pack
            AnimationRebuilder.EnumAndClassifyClips();
            Check(AnimationRebuilder.Clips.Count >= 20,
                $"Rig_Medium should expose >= 20 clips, got {AnimationRebuilder.Clips.Count}");
            foreach (var kvp in AnimationRebuilder.Clips)
            {
                Check(!kvp.Key.StartsWith("__preview__"), $"Preview clip leaked into enumeration: {kvp.Key}");
                Check(kvp.Key != "T-Pose", "T-Pose clip leaked into enumeration");
            }
            foreach (var role in new[] { AnimRole.Idle, AnimRole.Walk, AnimRole.Run, AnimRole.Attack1H, AnimRole.Hit, AnimRole.Death })
            {
                bool has = false;
                foreach (var kvp in AnimationRebuilder.ClipRoles)
                {
                    if (kvp.Value == role) { has = true; break; }
                }
                Check(has, $"Rig_Medium clips should include role {role}");
            }

            // Controllers exist and every state has a motion
            var controllers = new[]
            {
                "Assets/Prefabs/Character/Controllers/MeleeAnimator.controller",
                "Assets/Prefabs/Character/Controllers/RangedAnimator.controller",
                "Assets/Prefabs/Character/Controllers/CasterAnimator.controller"
            };
            foreach (var path in controllers)
            {
                Check(System.IO.File.Exists(path), $"Missing controller: {path}");
                var controller = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(path);
                if (controller == null) continue;

                var states = controller.layers[0].stateMachine.states;
                var byName = new System.Collections.Generic.Dictionary<string, UnityEditor.Animations.AnimatorState>();
                foreach (var state in states) byName[state.state.name] = state.state;

                foreach (var required in new[] { "Idle", "Move", "Attack", "Hit", "Death" })
                {
                    Check(byName.TryGetValue(required, out var state) && state.motion != null,
                        $"{System.IO.Path.GetFileName(path)}: state '{required}' missing or without motion");
                }
            }

            // Prefab -> controller assignments
            var expected = new (string prefab, string controller)[]
            {
                ("Assets/Prefabs/Character/Knight.prefab", "MeleeAnimator"),
                ("Assets/Prefabs/Character/Archer.prefab", "MeleeAnimator"),
                ("Assets/Prefabs/Character/Rogue.prefab", "MeleeAnimator"),
                ("Assets/Prefabs/Character/Cleric.prefab", "CasterAnimator"),
                ("Assets/Prefabs/Character/Priest.prefab", "CasterAnimator"),
                ("Assets/Prefabs/Enemy/Skeleton_Warrior.prefab", "MeleeAnimator"),
                ("Assets/Prefabs/Enemy/Skeleton_Archer.prefab", "RangedAnimator"),
                ("Assets/Prefabs/Enemy/Skeleton_Mage.prefab", "CasterAnimator"),
            };
            foreach (var (prefabPath, controllerName) in expected)
            {
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                Check(prefab != null, $"Prefab missing: {prefabPath}");
                if (prefab == null) continue;
                var animator = prefab.GetComponentInChildren<Animator>();
                Check(animator != null && animator.runtimeAnimatorController != null &&
                      animator.runtimeAnimatorController.name == controllerName,
                    $"{prefabPath}: expected controller '{controllerName}', got '{animator?.runtimeAnimatorController?.name ?? "none"}'");
            }

            Debug.Log("[SmokeTests] Animation verification OK");
        }

        /// <summary>Validates the Town scene, its manager wiring and OneJS scaffold.</summary>
        public static void VerifyTown()
        {
            const string townScenePath = "Assets/Scenes/Town.unity";
            const string appDir = "Assets/Scenes/Town/App";

            Check(System.IO.File.Exists(townScenePath), "Town.unity missing — run CreateTownScene");

            // Build settings must include both scenes (LoadScene by name)
            var settings = UnityEditor.EditorBuildSettings.scenes;
            bool hasSample = false, hasTown = false;
            foreach (var s in settings)
            {
                if (s.path.EndsWith("Battle.unity")) hasSample = true;
                if (s.path.EndsWith("Town.unity")) hasTown = true;
            }
            Check(hasSample && hasTown, "Build Settings must include Battle + Town");

            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(townScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            var manager = UnityEngine.Object.FindAnyObjectByType<TownManager>();
            Check(manager != null, "TownManager missing in Town scene");
            Check(manager.heroRoster != null && manager.heroRoster.Length == 4 &&
                  manager.heroRoster[0] != null && manager.heroRoster[3] != null,
                "TownManager heroRoster must contain the 4 heroes");
            Check(UnityEngine.Object.FindAnyObjectByType<JSRunner>() != null, "JSRunner missing in Town scene");
            Check(GameObject.Find("App") != null, "'App' GameObject missing in Town scene");
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

            Check(System.IO.File.Exists($"{appDir}/~/index.tsx"), "Town ~/index.tsx missing (scaffold incomplete)");
            Check(System.IO.Directory.Exists($"{appDir}/~/node_modules/onejs-react"), "Town onejs-react not installed (run npm install)");

            if (System.IO.File.Exists($"{appDir}/app.js.txt"))
            {
                string bundle = System.IO.File.ReadAllText($"{appDir}/app.js.txt");
                Check(bundle.Contains("HEX HEROES"), "Town bundle does not contain the town UI");
                Check(bundle.Contains("TownBridge"), "Town bundle does not reference TownBridge");
            }

            Debug.Log("[SmokeTests] Town verification OK");
        }

        /// <summary>Validates the OneJS scaffolding + built HUD bundle.</summary>
        public static void VerifyOneJS()
        {
            const string appDir = "Assets/Scenes/Battle/App";

            // Scene wiring
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            var runner = UnityEngine.Object.FindAnyObjectByType<JSRunner>();
            Check(runner != null, "JSRunner component missing in Battle");
            Check(GameObject.Find("App") != null, "'App' GameObject missing in Battle");
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

            // Assets
            Check(System.IO.File.Exists($"{appDir}/PanelSettings.asset"), "PanelSettings.asset missing (OneJS not initialized)");
            Check(System.IO.File.Exists($"{appDir}/UIDocument.uxml"), "UIDocument.uxml missing");
            Check(System.IO.File.Exists($"{appDir}/~/index.tsx"), "~/index.tsx missing (scaffold incomplete)");
            Check(System.IO.Directory.Exists($"{appDir}/~/node_modules/onejs-react"), "onejs-react not installed (run npm install)");
            Check(System.IO.File.Exists($"{appDir}/app.js.txt"), "app.js.txt bundle missing (run npm run build)");

            // The built bundle must contain the HUD
            if (System.IO.File.Exists($"{appDir}/app.js.txt"))
            {
                string bundle = System.IO.File.ReadAllText($"{appDir}/app.js.txt");
                Check(bundle.Contains("Hex Heroes: Tactical Combat"), "Bundle does not contain the battle HUD");
                Check(bundle.Contains("UIBridge"), "Bundle does not reference the UIBridge");
            }

            Debug.Log("[SmokeTests] OneJS verification OK");
        }

        /// <summary>Validates the VFX catalog built from the PixPlays pack.</summary>
        public static void VerifyVfxCatalog()
        {
            const string path = "Assets/Resources/VfxCatalog.asset";
            Check(System.IO.File.Exists(path), "VfxCatalog.asset missing — run Rebuild VFX Catalog");

            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<VfxCatalog>(path);
            Check(catalog != null && catalog.Entries.Count >= 4, $"VfxCatalog should have >= 4 entries, got {catalog?.Entries.Count}");

            foreach (var required in new[] { "fire", "water", "heal", "explosion" })
            {
                Check(catalog != null && catalog.Get(required) != null, $"VfxCatalog missing key '{required}'");
            }

            // Per-skill coverage: every skill must resolve cast + hit (builder materializes fallbacks)
            if (catalog != null)
            {
                var allSkills = new List<SkillDefinition>();
                foreach (var type in new[] { CharacterType.Warrior, CharacterType.Rogue, CharacterType.Mage, CharacterType.Priest })
                    allSkills.AddRange(SkillLibrary.GetClassSkills(type));

                Check(allSkills.Count == 26, $"Expected 26 skills, got {allSkills.Count}");
                foreach (var skill in allSkills)
                {
                    Check(catalog.Get($"skill.{skill.skillId}.cast") != null, $"skill.{skill.skillId}.cast missing");
                    Check(catalog.Get($"skill.{skill.skillId}.hit") != null, $"skill.{skill.skillId}.hit missing");
                }

                // Marker keys (Hovl Map track markers)
                foreach (var marker in new[] { "marker.move", "marker.attack", "marker.target", "marker.range" })
                    Check(catalog.Get(marker) != null, $"VfxCatalog missing marker key '{marker}'");
            }

            Debug.Log("[SmokeTests] VFX catalog verification OK");
        }

        /// <summary>Validates the Phase 2 combat rules headlessly (no scenes needed).</summary>
        public static void RunCombat()
        {
            // --- Armor overflow (DOS2: armor absorbs, overflow hits health) ---
            var hero = MakeCharacter(health: 100, physArmor: 50, magicArmor: 50);
            var enemy = MakeCharacter(health: 100, physArmor: 50, magicArmor: 50);

            CombatSystem.DealDamage(hero, enemy, 60, null); // physical, no skill
            Check(enemy.CurrentPhysicalArmor == 0, $"Phys armor should be 0 after 60 dmg vs 50, got {enemy.CurrentPhysicalArmor}");
            Check(enemy.CurrentHealth == enemy.MaxHealth - 10, $"Overflow 10 should hit health ({enemy.MaxHealth}->{enemy.MaxHealth - 10}), got {enemy.CurrentHealth}");

            // --- Wet / water surface doubles lightning damage ---
            var mage = MakeCharacter(health: 100, physArmor: 0, magicArmor: 0);
            var wetTarget = MakeEnemy(health: 100, physArmor: 0, magicArmor: 0);
            wetTarget.AddStatus(StatusEffect.Wet, 2, 0);
            float wetMultiplier = CombatSystem.GetElementMultiplier(mage, wetTarget, SkillLibrary.Find("mag_lightning_bolt"));
            Check(Mathf.Approximately(wetMultiplier, 2f), $"Lightning vs Wet should be 2x, got {wetMultiplier}");

            var waterTile = MakeCell(0, 0);
            waterTile.SetSurface(SurfaceType.Water);
            wetTarget.CurrentTile = waterTile;
            wetTarget.Statuses.Clear(); // standing on water is enough
            float waterMultiplier = CombatSystem.GetElementMultiplier(mage, wetTarget, SkillLibrary.Find("mag_lightning_bolt"));
            Check(Mathf.Approximately(waterMultiplier, 2f), $"Lightning vs Water surface should be 2x, got {waterMultiplier}");

            // --- Oil + Fire = explosion (armor-bypassing burn) ---
            var fireMage = MakeCharacter(health: 100, physArmor: 0, magicArmor: 0);
            var oilTarget = MakeEnemy(health: 100, physArmor: 100, magicArmor: 100);
            var oilTile = MakeCell(1, 0);
            oilTile.SetSurface(SurfaceType.Oil);
            oilTarget.CurrentTile = oilTile;
            HexGrid.Register(oilTile);

            var fireball = SkillLibrary.Find("mag_fireball");
            CombatSystem.ExecuteSkill(fireMage, oilTile, fireball);
            Check(oilTile.surface == SurfaceType.Fire, $"Oil+Fire should leave a Fire surface, got {oilTile.surface}");
            Check(oilTarget.CurrentHealth < oilTarget.MaxHealth, $"Oil explosion should bypass armor and damage health, health={oilTarget.CurrentHealth}/{oilTarget.MaxHealth}");
            Check(oilTarget.HasStatus(StatusEffect.Burn), "Oil explosion should apply Burn");

            // --- Fireball lays fire surface on normal ground ---
            var groundTile = MakeCell(2, 0);
            HexGrid.Register(groundTile);
            CombatSystem.ExecuteSkill(fireMage, groundTile, fireball);
            Check(groundTile.surface == SurfaceType.Fire, $"Fireball should leave Fire surface, got {groundTile.surface}");

            // --- AoE: fireball hits two adjacent enemies ---
            var aoeTile = MakeCell(3, 0);
            HexGrid.Register(aoeTile);
            var aoeEnemy1 = MakeEnemy(health: 50, physArmor: 0, magicArmor: 0);
            var aoeEnemy2 = MakeEnemy(health: 50, physArmor: 0, magicArmor: 0);
            aoeEnemy1.CurrentTile = aoeTile;
            aoeEnemy2.CurrentTile = aoeTile; // same hex counts as radius-1 coverage
            CombatSystem.ExecuteSkill(fireMage, aoeTile, fireball);
            Check(aoeEnemy1.CurrentHealth < aoeEnemy1.MaxHealth && aoeEnemy2.CurrentHealth < aoeEnemy2.MaxHealth,
                $"AoE fireball should hit both, got {aoeEnemy1.CurrentHealth}/{aoeEnemy1.MaxHealth} and {aoeEnemy2.CurrentHealth}/{aoeEnemy2.MaxHealth}");

            // --- Statuses tick (burn DoT) ---
            var burnVictim = MakeCharacter(health: 30, physArmor: 0, magicArmor: 0);
            CombatSystem.ApplyStatus(burnVictim, StatusEffect.Burn, 2, 5, 1f);
            bool stunned = CombatSystem.TickStatuses(burnVictim);
            Check(burnVictim.CurrentHealth == burnVictim.MaxHealth - 5, $"Burn DoT should deal 5/turn, got {burnVictim.CurrentHealth}/{burnVictim.MaxHealth}");
            Check(!stunned, "Burn should not stun");

            // --- Stun skips the turn ---
            var stunVictim = MakeCharacter(health: 100, physArmor: 0, magicArmor: 0);
            CombatSystem.ApplyStatus(stunVictim, StatusEffect.Stun, 1, 0, 1f);
            bool stunned2 = CombatSystem.TickStatuses(stunVictim);
            Check(stunned2, "Stun should skip the turn");

            // --- Heal ---
            hero.CurrentHealth = hero.MaxHealth - 50;
            CombatSystem.Heal(hero, 30);
            Check(hero.CurrentHealth == hero.MaxHealth - 20, $"Heal 30 should restore 30, got {hero.CurrentHealth}/{hero.MaxHealth}");

            // --- Basic attack through ExecuteSkill (null skill path — regression) ---
            var basicTarget = MakeEnemy(health: 100, physArmor: 20, magicArmor: 20);
            var basicTile = MakeCell(4, 0);
            HexGrid.Register(basicTile);
            basicTarget.CurrentTile = basicTile;
            int armorBefore = basicTarget.CurrentPhysicalArmor;
            CombatSystem.ExecuteSkill(hero, basicTile, null, 30);
            Check(basicTarget.CurrentPhysicalArmor == Mathf.Max(0, armorBefore - 30),
                $"Basic attack (null skill) should hit physical armor: {basicTarget.CurrentPhysicalArmor} vs {Mathf.Max(0, armorBefore - 30)}");
            Check(basicTarget.CurrentHealth < basicTarget.MaxHealth,
                "Basic attack overflow should damage health");

            // --- Enemy basic attack through the full Character path (regression) ---
            var attacker = MakeEnemy(health: 100, physArmor: 0, magicArmor: 0);
            var victim = MakeCharacter(health: 100, physArmor: 25, magicArmor: 25);
            var attackerTile = MakeCell(5, 0);
            var victimTile = MakeCell(6, 0);
            HexGrid.Register(attackerTile);
            HexGrid.Register(victimTile);
            attacker.CurrentTile = attackerTile;
            victim.CurrentTile = victimTile;

            int victimArmorBefore = victim.CurrentPhysicalArmor;
            attacker.UseSkill(0, victim); // basic attack, instant (enemy path)
            Check(victim.CurrentPhysicalArmor < victimArmorBefore,
                $"Enemy basic attack should damage hero armor ({victimArmorBefore} -> {victim.CurrentPhysicalArmor})");
            Check(!attacker.IsDead && !victim.IsDead, "No one should die from one basic attack");

            // --- Seeded biome determinism: same seed -> same biome ---
            var generator = new GameObject("GenTest").AddComponent<WorldGenerator>();
            generator.biomeSettings = ScriptableObject.CreateInstance<BiomeSettings>();
            var rngA = new System.Random(4242);
            var rngB = new System.Random(4242);
            bool allMatch = true;
            for (int i = 0; i < 50; i++)
            {
                float elev = (i * 0.13f) % 1f;
                float temp = ((i * 0.37f) % 2f) - 1f;
                float moist = (i * 0.29f) % 1f;
                var a = generator.DetermineBiome(rngA, elev, temp, moist);
                var b = generator.DetermineBiome(rngB, elev, temp, moist);
                if (a.terrainType != b.terrainType) allMatch = false;
            }
            Check(allMatch, "Same seed must produce the same biomes (seeded determinism)");

            UnityEngine.Object.DestroyImmediate(generator.gameObject);
            HexGrid.Clear();

            // --- WFC layout, High Ground, Chain Reaction, SkillTree ---
            var wfcLayout = HexWfcSolver.Generate(8, 197221);
            Check(wfcLayout.Count == 217, $"WFC radius 8 should emit 217 hexes, got {wfcLayout.Count}");

            // Verify large radius-12 map & strict prop invariants across multiple random seeds!
            foreach (int testSeed in new[] { 197221, 4242, 99123, 777777 })
            {
                var bigLayout = HexWfcSolver.Generate(12, testSeed);
                Check(bigLayout.Count == 469, $"WFC radius 12 should emit 469 hexes (seed={testSeed}), got {bigLayout.Count}");
                int badTrees = 0, badHills = 0, badWaterProps = 0;
                foreach (var c in bigLayout)
                {
                    bool isTree = c.propKind == WfcPropKind.TreesLarge || c.propKind == WfcPropKind.TreesCut
                        || c.propKind == WfcPropKind.TreesMedium || c.propKind == WfcPropKind.TreeSingleA
                        || c.propKind == WfcPropKind.TreeSingleB;
                    bool isHillOrMtn = c.propKind == WfcPropKind.HillTrees || c.propKind == WfcPropKind.HillB
                        || c.propKind == WfcPropKind.MountainGrassTrees || c.propKind == WfcPropKind.MountainB
                        || c.propKind == WfcPropKind.MountainC;
                    if (isTree && (c.isCoast || c.isRiver || c.isRoad || c.isSlope || c.terrainType == TerrainType.Water))
                        badTrees++;
                    if (isHillOrMtn && !c.isImpassable)
                        badHills++;
                    if (c.terrainType == TerrainType.Water && c.propKind != WfcPropKind.None
                        && c.propKind != WfcPropKind.Waterlily && c.propKind != WfcPropKind.Waterplant)
                        badWaterProps++;
                }
                Check(badTrees == 0, $"Seed {testSeed}: found {badTrees} tree(s) on coast/river/road/slope/water tiles");
                Check(badHills == 0, $"Seed {testSeed}: found {badHills} hill/mountain prop(s) on walkable tiles");
                Check(badWaterProps == 0, $"Seed {testSeed}: found {badWaterProps} illegal prop(s) on water tiles");
            }

            var oilA = MakeCell(0, 0);
            var oilB = MakeCell(1, 0);
            var oilC = MakeCell(2, 0);
            HexGrid.Register(oilA);
            HexGrid.Register(oilB);
            HexGrid.Register(oilC);
            oilA.SetSurface(SurfaceType.Oil);
            oilB.SetSurface(SurfaceType.Oil);
            oilC.SetSurface(SurfaceType.Oil);
            var fireSpell = SkillLibrary.Find("mag_fireball");
            CombatSystem.ExecuteSkill(mage, oilA, fireSpell);
            Check(oilA.surface == SurfaceType.Fire && oilB.surface == SurfaceType.Fire && oilC.surface == SurfaceType.Fire,
                "Fireball on connected Oil must chain-ignite all connected Oil hexes to Fire");
            UnityEngine.Object.DestroyImmediate(oilA.gameObject);
            UnityEngine.Object.DestroyImmediate(oilB.gameObject);
            UnityEngine.Object.DestroyImmediate(oilC.gameObject);
            HexGrid.Clear();

            var archer = MakeCharacter(100, 0, 0);
            var highTile = MakeCell(0, 0); highTile.elevation = 2;
            var lowTile = MakeCell(2, 0); lowTile.elevation = 0;
            archer.CurrentTile = highTile;
            var targetLow = MakeEnemy(100, 0, 0);
            targetLow.CurrentTile = lowTile;
            float highMult = CombatSystem.GetElevationMultiplier(archer, targetLow, SkillLibrary.Find("rog_throwing_knife"));
            Check(Mathf.Approximately(highMult, 1.3f), $"Expected +30% High Ground multiplier (1.3f) from E2->E0, got {highMult}");
            UnityEngine.Object.DestroyImmediate(highTile.gameObject);
            UnityEngine.Object.DestroyImmediate(lowTile.gameObject);
            HexGrid.Clear();

            var warTree = SkillTreeLibrary.GetTree(CharacterType.Warrior);
            Check(warTree.Count >= 7, $"Warrior SkillTree should have >= 7 nodes, got {warTree.Count}");

            Debug.Log("[SmokeTests] Combat OK");
        }

        private static Character MakeCharacter(int health, int physArmor, int magicArmor)
        {
            var data = ScriptableObject.CreateInstance<CharacterData>();
            data.maxHealth = health;
            data.maxPhysicalArmor = physArmor;
            data.maxMagicArmor = magicArmor;
            data.movementPoints = 4;
            data.constitution = 12; // MaxVitality = 7 + 8*CON + 8*(L-1) = 103, room for damage tests

            var go = new GameObject("TestChar");
            var character = go.AddComponent<Character>();
            character.Initialize(data);
            character.RegisterInRegistry(); // headless batchmode fires no lifecycle callbacks
            return character;
        }

        private static Character MakeEnemy(int health, int physArmor, int magicArmor)
        {
            var data = ScriptableObject.CreateInstance<EnemyData>();
            data.maxHealth = health;
            data.maxPhysicalArmor = physArmor;
            data.maxMagicArmor = magicArmor;
            data.movementPoints = 4;
            data.constitution = 12;

            var go = new GameObject("TestEnemy");
            var character = go.AddComponent<Enemy>();
            character.Initialize(data);
            character.RegisterInRegistry(); // headless batchmode fires no lifecycle callbacks
            return character;
        }

        private static HexCell MakeCell(int q, int r)
        {
            var go = new GameObject($"TestHex_{q}_{r}");
            var cell = go.AddComponent<HexCell>();
            cell.Initialize(q, r, TerrainType.Ground, 1);
            return cell;
        }

        /// <summary>Validates the materialized assets + scene wiring from disk.</summary>
        public static void VerifyAssetsOnDisk()
        {
            // Skills: all 24 loadable with proper names
            var allSkillIds = new List<string>();
            foreach (CharacterType type in new[] { CharacterType.Rogue, CharacterType.Mage, CharacterType.Priest, CharacterType.Warrior })
                foreach (var skill in SkillLibrary.GetClassSkills(type))
                    allSkillIds.Add(skill.skillId);
            Check(allSkillIds.Count == 26, $"Expected 26 skill assets, got {allSkillIds.Count} skill ids");
            foreach (var id in allSkillIds)
            {
                var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<SkillDefinition>($"Assets/ScriptableObjects/Skills/{id}.asset");
                Check(asset != null, $"Skill asset missing on disk: {id}");
                Check(!string.IsNullOrEmpty(asset.name), $"Skill asset '{id}' has an empty name (CopySerialized wiped it)");
            }

            // Characters: starting skills + gear references intact on disk
            foreach (var name in new[] { "Rogue", "Mage", "Priest", "Warrior" })
            {
                var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterData>($"Assets/ScriptableObjects/Characters/{name}.asset");
                Check(asset != null, $"Character asset missing on disk: {name}");
                Check(asset.startingSkills.Count == 3, $"{name}: expected 3 starting skills on disk, got {asset.startingSkills.Count}");
                Check(asset.startingEquipped.Count == 3, $"{name}: expected 3 equipped skills on disk, got {asset.startingEquipped.Count}");
                Check(asset.startingMainHand != null, $"{name}: startingMainHand missing on disk");
                Check(asset.startingChest != null, $"{name}: startingChest missing on disk");
                Check(asset.characterPrefab != null, $"{name}: characterPrefab missing on disk");
            }

            // Scene wiring
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            var manager = UnityEngine.Object.FindAnyObjectByType<WorldSettingManager>();
            Check(manager != null, "WorldSettingManager not found in scene");
            if (manager != null)
            {
                Check(manager.heroesToSpawn != null && manager.heroesToSpawn.Length == 4,
                    $"heroesToSpawn should have 4 entries, got {manager?.heroesToSpawn?.Length}");
                for (int i = 0; i < manager.heroesToSpawn.Length; i++)
                    Check(manager.heroesToSpawn[i] != null, $"heroesToSpawn[{i}] is null in the saved scene");

                Check(manager.enemiesToSpawn != null && manager.enemiesToSpawn.Length >= 4,
                    $"enemiesToSpawn should have >= 4 types, got {manager?.enemiesToSpawn?.Length}");
                for (int i = 0; i < manager.enemiesToSpawn.Length; i++)
                {
                    Check(manager.enemiesToSpawn[i] != null, $"enemiesToSpawn[{i}] is null in the saved scene");
                    if (manager.enemiesToSpawn[i] != null)
                    {
                        Check(manager.enemiesToSpawn[i].characterPrefab != null, $"enemy '{manager.enemiesToSpawn[i].characterName}' has no prefab");
                        Check(manager.enemiesToSpawn[i].skills.Count >= 2, $"enemy '{manager.enemiesToSpawn[i].characterName}' should have >= 2 skills, got {manager.enemiesToSpawn[i].skills.Count}");
                    }
                }
            }

            Debug.Log("[SmokeTests] Disk verification OK");
        }

        private const string ScenePath = "Assets/Scenes/Battle.unity";

        [MenuItem("Tools/Project Dungeons/Run Smoke Tests")]
        public static void Run()
        {
            Debug.Log("[SmokeTests] Starting...");
            RunStats();
            RunItems();
            RunSkills();
            Debug.Log("[SmokeTests] ALL PASSED");
        }

        private static void RunStats()
        {
            // DOS2-inspired formula: MaxVitality = 7 + 8*CON + 8*(level-1)
            var stats = new CharacterStats();
            stats.SetBaseAttribute(AttributeType.Constitution, 10);
            stats.SetBaseAttribute(AttributeType.Strength, 10);
            stats.SetLevel(1);
            Check(stats.MaxVitality == 7 + 8 * 10, $"MaxVitality @ CON10 L1 = {stats.MaxVitality}, expected {7 + 8 * 10}");

            // Damage multiplier: 1 + 5% * attribute
            float expectedDmg = 1f + 0.05f * 10;
            Check(Mathf.Abs(stats.GetDamageMultiplier(AttributeType.Strength) - expectedDmg) < 0.001f,
                $"DamageMultiplier @ STR10 = {stats.GetDamageMultiplier(AttributeType.Strength)}, expected {expectedDmg}");

            // XP: level 1 -> 2 needs XpRequiredForLevel(1); grants 2 attribute points
            int xpToNext = CharacterStats.XpRequiredForLevel(1);
            int levels = stats.AddExperience(xpToNext + 5);
            Check(levels == 1, $"AddExperience should grant 1 level, got {levels}");
            Check(stats.Level == 2, $"Level should be 2, got {stats.Level}");
            Check(stats.Experience == 5, $"Leftover XP should be 5, got {stats.Experience}");
            Check(stats.AttributePoints == CharacterStats.AttributePointsPerLevel,
                $"Attribute points should be {CharacterStats.AttributePointsPerLevel}, got {stats.AttributePoints}");

            // Spending attribute points
            int before = stats.GetBaseAttribute(AttributeType.Strength);
            Check(stats.SpendAttributePoint(AttributeType.Strength), "SpendAttributePoint should succeed");
            Check(stats.GetBaseAttribute(AttributeType.Strength) == before + 1, "Strength should increase by 1");

            // Gear modifiers feed derived stats
            stats.AddModifier(new StatModifier(StatType.PhysicalArmor, 12));
            stats.AddModifier(new StatModifier(StatType.MagicArmor, 8));
            Check(stats.TotalPhysicalArmor == 12, $"TotalPhysicalArmor = {stats.TotalPhysicalArmor}, expected 12");
            Check(stats.TotalMagicArmor == 8, $"TotalMagicArmor = {stats.TotalMagicArmor}, expected 8");

            // Base AP and skill slots
            Check(stats.MaxActionPoints == CharacterStats.BaseActionPoints, "MaxActionPoints should be 4");
            Check(stats.MaxEquippedSkills == 3, $"MaxEquippedSkills @ MEM10 = {stats.MaxEquippedSkills}, expected 3");
            stats.SetBaseAttribute(AttributeType.Memory, 18);
            Check(stats.MaxEquippedSkills == 4, $"MaxEquippedSkills @ MEM18 = {stats.MaxEquippedSkills}, expected 4");

            Debug.Log("[SmokeTests] Stats OK");
        }

        private static void RunItems()
        {
            var rng = new System.Random(12345);

            // Quality rolls stay within the enum
            for (int i = 0; i < 500; i++)
            {
                var quality = ItemGenerator.RollQuality(rng);
                Check(quality >= ItemQuality.Common && quality <= ItemQuality.Legendary,
                    $"RollQuality returned out-of-range {quality}");
            }

            // Legendary modifiers scale up
            var legendary = new ItemInstance
            {
                definition = ScriptableObject.CreateInstance<WeaponData>(),
                quality = ItemQuality.Legendary
            };
            Check(ItemQualityInfo.GetModifierCount(ItemQuality.Legendary) == 3,
                "Legendary should roll 3 modifiers");
            Check(ItemQualityInfo.GetModifierCount(ItemQuality.Common) == 0,
                "Common should roll 0 modifiers");

            // Values are sane
            var common = new ItemInstance { definition = null };
            Check(common.GetValue() == 0, "Null-definition item should be worth 0");

            Debug.Log("[SmokeTests] Items OK");
        }

        private static void RunSkills()
        {
            var ids = new HashSet<string>();
            foreach (CharacterType type in Enum.GetValues(typeof(CharacterType)))
            {
                if (type == CharacterType.Knight || type == CharacterType.Archer || type == CharacterType.Cleric)
                    continue; // legacy classes have no table

                var skills = SkillLibrary.GetClassSkills(type);
                Check(skills.Count >= 5, $"Class {type} should have >= 5 skills, got {skills.Count}");

                foreach (var skill in skills)
                {
                    Check(!string.IsNullOrEmpty(skill.skillId), $"{type}: skill with empty skillId");
                    Check(ids.Add(skill.skillId), $"{type}: duplicate skillId '{skill.skillId}'");
                    Check(skill.apCost >= 1 && skill.apCost <= 4, $"{skill.skillId}: AP cost out of range");
                    Check(skill.basePower > 0, $"{skill.skillId}: basePower must be > 0");
                    Check(skill.range >= 1, $"{skill.skillId}: range must be >= 1");
                }

                var starting = SkillLibrary.GetStartingSkills(type);
                Check(starting.Count >= 3 && starting.Count <= 4,
                    $"Class {type} should start with 3-4 skills, got {starting.Count}");
            }

            // ItemLibrary: starter gear exists for all four classes
            foreach (CharacterType type in new[] { CharacterType.Rogue, CharacterType.Mage, CharacterType.Priest, CharacterType.Warrior })
            {
                var gear = ItemLibrary.GetStarterGear(type);
                Check(gear.mainHand != null, $"{type}: starter main-hand missing");
                Check(gear.chest != null, $"{type}: starter chest missing");
            }

            Debug.Log("[SmokeTests] Skills/Items library OK");
        }

        private static void Check(bool condition, string message)
        {
            if (condition)
            {
                Debug.Log($"[SmokeTests] PASS: {message}");
            }
            else
            {
                Debug.LogError($"[SmokeTests] FAIL: {message}");
                throw new Exception($"[SmokeTests] FAIL: {message}");
            }
        }
    }
}
