using System.Collections.Generic;
using System.IO;
using ProjectDungeons.RPG;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>
    /// Enemy population: builds prefabs for the KayKit skeletons (shared
    /// KayKit rig — the hero animator controller works on them) and the Blink
    /// stylized bear (own controller built from its clips), then creates
    /// EnemyData assets with real skill loadouts, stats and rewards, and wires
    /// them into the Battle scene's WorldSettingManager.enemiesToSpawn.
    /// </summary>
    public static class EnemyFactory
    {
        private const string EnemyPrefabDir = "Assets/Prefabs/Enemy";
        private const string CharactersDir = "Assets/ScriptableObjects/Characters";
        private const string SkillsDir = "Assets/ScriptableObjects/Skills";
        private const string HeroController = "Assets/Prefabs/Character/Character Animator Controller.controller";

        private const string SkeletonModels = "Assets/AssetPacks/KayKit_Skeletons_1.0_FREE/characters/fbx";
        private const string BearPrefabSource = "Assets/AssetPacks/Blink/Art/Animals/Stylized/Bear/Bear_Prefabs/Bear_4.prefab";
        private const string BearAnimDir = "Assets/AssetPacks/Blink/Art/Animals/Stylized/Bear/Bear_Animations";

        public static Dictionary<string, EnemyData> CreateEnemyAssets()
        {
            EnsureFolder(EnemyPrefabDir);
            EnsureModelsReadable();

            // 1. Prefabs
            var warrior = BuildSkeletonPrefab("Skeleton_Warrior", "Skeleton_Warrior.fbx");
            var mage = BuildSkeletonPrefab("Skeleton_Mage", "Skeleton_Mage.fbx");
            var archer = BuildSkeletonPrefab("Skeleton_Archer", "Skeleton_Minion.fbx");
            var rogue = BuildSkeletonPrefab("Skeleton_Rogue", "Skeleton_Rogue.fbx");
            var bear = BuildBearPrefab();

            // 2. Data assets (skills come from the materialized skill assets)
            var result = new Dictionary<string, EnemyData>();
            result["skel_warrior"] = MakeEnemy("Skeleton Warrior", warrior, "Bone Cleave", 12,
                strength: 11, finesse: 8, intelligence: 6, constitution: 10, memory: 6, wits: 6,
                maxHealth: 90, physArmor: 18, magicArmor: 8, movementPoints: 3, initiative: 5,
                skills: new[] { "war_power_strike", "war_cleave", "war_shield_bash" },
                preferredRange: 1, xp: 20, gold: 14);

            result["skel_mage"] = MakeEnemy("Skeleton Mage", mage, "Soul Bolt", 9,
                strength: 6, finesse: 8, intelligence: 12, constitution: 8, memory: 8, wits: 8,
                maxHealth: 65, physArmor: 5, magicArmor: 16, movementPoints: 3, initiative: 7,
                skills: new[] { "mag_fireball", "mag_water_bolt", "mag_lightning_bolt" },
                preferredRange: 4, xp: 25, gold: 16);

            result["skel_archer"] = MakeEnemy("Skeleton Archer", archer, "Bone Arrow", 10,
                strength: 7, finesse: 11, intelligence: 6, constitution: 8, memory: 6, wits: 8,
                maxHealth: 60, physArmor: 8, magicArmor: 6, movementPoints: 3, initiative: 8,
                skills: new[] { "rog_throwing_knife", "rog_cripple" },
                preferredRange: 3, xp: 18, gold: 12);

            result["skel_rogue"] = MakeEnemy("Skeleton Rogue", rogue, "Rusty Dagger", 9,
                strength: 8, finesse: 12, intelligence: 6, constitution: 8, memory: 6, wits: 9,
                maxHealth: 70, physArmor: 8, magicArmor: 8, movementPoints: 4, initiative: 9,
                skills: new[] { "rog_flurry", "rog_poison_blade", "rog_backstab" },
                preferredRange: 1, xp: 22, gold: 14);

            result["dire_bear"] = MakeEnemy("Dire Bear", bear, "Maul", 16,
                strength: 14, finesse: 7, intelligence: 4, constitution: 13, memory: 5, wits: 6,
                maxHealth: 160, physArmor: 20, magicArmor: 12, movementPoints: 3, initiative: 5,
                skills: new[] { "war_power_strike", "war_execute", "war_rend" },
                preferredRange: 1, xp: 40, gold: 30);

            Debug.Log($"[EnemyFactory] Created {result.Count} enemy types.");
            return result;
        }

        #region Prefab builders

        /// <summary>
        /// QuickOutline needs mesh Read/Write access (uv4/vertices/normals).
        /// Enables isReadable on the skeleton + bear meshes so the outline
        /// doesn't spam "Not allowed to access..." errors at spawn.
        /// </summary>
        private static void EnsureModelsReadable()
        {
            var models = new List<string>();
            models.AddRange(Directory.GetFiles(SkeletonModels, "Skeleton_*.fbx"));
            string bearMeshesDir = "Assets/AssetPacks/Blink/Art/Animals/Stylized/Bear/Bear_Meshes";
            if (Directory.Exists(bearMeshesDir))
                models.AddRange(Directory.GetFiles(bearMeshesDir, "*.fbx"));

            foreach (var model in models)
            {
                var importer = AssetImporter.GetAtPath(model.Replace('\\', '/')) as ModelImporter;
                if (importer != null && !importer.isReadable)
                {
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                }
            }
            Debug.Log($"[EnemyFactory] Marked {models.Count} enemy models Read/Write enabled.");
        }

        private static GameObject BuildSkeletonPrefab(string name, string modelFile)
        {
            string modelPath = $"{SkeletonModels}/{modelFile}";
            string savePath = $"{EnemyPrefabDir}/{name}.prefab";

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null)
            {
                Debug.LogError($"[EnemyFactory] Model not found: {modelPath}");
                return null;
            }

            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(HeroController);
            if (controller == null)
            {
                Debug.LogError($"[EnemyFactory] Hero controller not found: {HeroController}");
                return null;
            }

            var root = new GameObject(name);
            root.layer = 6;
            root.transform.localScale = Vector3.one * 0.75f;

            var modelGO = (GameObject)Object.Instantiate(model);
            modelGO.name = "Model";
            modelGO.transform.SetParent(root.transform, false);

            var animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            foreach (var subAsset in AssetDatabase.LoadAllAssetsAtPath(modelPath))
            {
                if (subAsset is Avatar avatar)
                {
                    animator.avatar = avatar;
                    break;
                }
            }

            root.AddComponent<Enemy>();
            root.AddComponent<CharacterMovement>();
            root.AddComponent<CharacterAnimator>();
            var collider = root.AddComponent<CapsuleCollider>();
            collider.radius = 0.5f;
            collider.height = 2.5f;
            collider.center = new Vector3(0f, 1.23f, 0f);
            root.AddComponent<Outline>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, savePath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildBearPrefab()
        {
            string savePath = $"{EnemyPrefabDir}/DireBear.prefab";

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(BearPrefabSource);
            if (source == null)
            {
                Debug.LogError($"[EnemyFactory] Bear prefab not found: {BearPrefabSource}");
                return null;
            }

            var root = (GameObject)PrefabUtility.InstantiatePrefab(source);
            root.name = "DireBear";
            root.layer = 6;

            // Standard parameter controller so CharacterAnimator (MovementSpeed/Attack/Death) drives it
            var controller = CreateBearController();
            var animator = root.GetComponentInChildren<Animator>();
            if (animator == null) animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;

            root.AddComponent<Enemy>();
            root.AddComponent<CharacterMovement>();
            root.AddComponent<CharacterAnimator>();
            var collider = root.GetComponentInChildren<CapsuleCollider>();
            if (collider == null)
            {
                collider = root.AddComponent<CapsuleCollider>();
                collider.radius = 0.7f;
                collider.height = 2.0f;
                collider.center = new Vector3(0f, 1.0f, 0f);
            }
            if (root.GetComponentInChildren<Outline>() == null)
                root.AddComponent<Outline>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, savePath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static RuntimeAnimatorController CreateBearController()
        {
            string path = $"{EnemyPrefabDir}/BearStandard.controller";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("MovementSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);

            var idle = LoadClip("Bear_Idle.fbx");
            var walk = LoadClip("Bear_WalkForward.fbx");
            var run = LoadClip("Bear_RunForward.fbx");
            var attack = LoadClip("Bear_Attack1.fbx");
            var death = LoadClip("Bear_Death.fbx");

            var stateMachine = controller.layers[0].stateMachine;

            // Movement blend tree (walk -> run) — built as a sub-asset (works on all Unity versions)
            var tree = new BlendTree();
            tree.name = "Move";
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "MovementSpeed";
            if (walk != null) tree.AddChild(walk, 2f);
            if (run != null) tree.AddChild(run, 8f);
            AssetDatabase.AddObjectToAsset(tree, controller);

            var idleState = stateMachine.AddState("Idle");
            idleState.motion = idle;
            var moveState = stateMachine.AddState("Move");
            moveState.motion = tree;
            var attackState = stateMachine.AddState("Attack");
            attackState.motion = attack;
            var deathState = stateMachine.AddState("Death");
            deathState.motion = death;

            stateMachine.defaultState = idleState;

            // Transitions
            var toMove = idleState.AddTransition(moveState);
            toMove.hasExitTime = false;
            toMove.duration = 0.1f;
            toMove.AddCondition(AnimatorConditionMode.Greater, 0.1f, "MovementSpeed");

            var toIdle = moveState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.duration = 0.1f;
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "MovementSpeed");

            var toAttack = idleState.AddTransition(attackState);
            toAttack.hasExitTime = false;
            toAttack.duration = 0.1f;
            toAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

            var moveAttack = moveState.AddTransition(attackState);
            moveAttack.hasExitTime = false;
            moveAttack.duration = 0.1f;
            moveAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

            var toDeath = idleState.AddTransition(deathState);
            toDeath.hasExitTime = false;
            toDeath.duration = 0.1f;
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Death");

            var moveDeath = moveState.AddTransition(deathState);
            moveDeath.hasExitTime = false;
            moveDeath.duration = 0.1f;
            moveDeath.AddCondition(AnimatorConditionMode.If, 0f, "Death");

            // Return from attack to idle
            var attackReturn = attackState.AddTransition(idleState);
            attackReturn.hasExitTime = true;
            attackReturn.exitTime = 0.9f;
            attackReturn.duration = 0.1f;

            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
        }

        private static AnimationClip LoadClip(string clipFbx)
        {
            foreach (var subAsset in AssetDatabase.LoadAllAssetsAtPath($"{BearAnimDir}/{clipFbx}"))
            {
                if (subAsset is AnimationClip clip && !clip.legacy)
                    return clip;
            }
            return null;
        }

        #endregion

        #region EnemyData factory

        private static EnemyData MakeEnemy(
            string name, GameObject prefab, string attackName, int attackDamage,
            int strength, int finesse, int intelligence, int constitution, int memory, int wits,
            int maxHealth, int physArmor, int magicArmor, int movementPoints, int initiative,
            string[] skills, int preferredRange, int xp, int gold)
        {
            string path = $"{CharactersDir}/{name.Replace(" ", "")}.asset";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);

            var enemy = ScriptableObject.CreateInstance<EnemyData>();
            enemy.name = name;
            enemy.characterName = name;
            enemy.characterType = CharacterType.Knight; // cosmetic only for enemies
            enemy.characterPrefab = prefab;

            enemy.strength = strength;
            enemy.finesse = finesse;
            enemy.intelligence = intelligence;
            enemy.constitution = constitution;
            enemy.memory = memory;
            enemy.wits = wits;

            enemy.maxHealth = maxHealth;
            enemy.maxPhysicalArmor = physArmor;
            enemy.maxMagicArmor = magicArmor;
            enemy.movementPoints = movementPoints;
            enemy.initiative = initiative;

            enemy.attackName = attackName;
            enemy.attackDamage = attackDamage;
            enemy.attackType = SkillType.PhysicalAttack;

            foreach (var skillId in skills)
            {
                var skill = AssetDatabase.LoadAssetAtPath<SkillDefinition>($"{SkillsDir}/{skillId}.asset");
                if (skill != null) enemy.skills.Add(skill);
            }

            enemy.preferredRange = preferredRange;
            enemy.xpReward = xp;
            enemy.goldReward = gold;

            AssetDatabase.CreateAsset(enemy, path);
            return enemy;
        }

        #endregion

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
