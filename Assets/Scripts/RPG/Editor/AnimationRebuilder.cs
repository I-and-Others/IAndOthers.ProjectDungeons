using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>Role of an animation clip, derived from its name.</summary>
    public enum AnimRole
    {
        Unknown, Idle, Walk, Run, Attack1H, Attack2H, AttackRanged, Cast, Hit, Death
    }

    /// <summary>
    /// Animation overhaul for the KayKit Rig_Medium pack:
    ///   1. Enumerate + classify every clip in the 8 animation FBX files.
    ///   2. Build three controllers (Melee / Ranged / Caster) with shared
    ///      parameters (MovementSpeed 0..1, Attack, Hit, Death triggers).
    ///   3. Assign per-class controllers to hero + skeleton prefabs.
    /// Headless-safe (menu item + -executeMethod).
    /// </summary>
    public static class AnimationRebuilder
    {
        public const string RigMediumDir = "Assets/AssetPacks/KayKit_Character_Animations_1.1/Animations/fbx/Rig_Medium";
        public const string ControllersDir = "Assets/Prefabs/Character/Controllers";
        public const string MeleeControllerPath = ControllersDir + "/MeleeAnimator.controller";
        public const string RangedControllerPath = ControllersDir + "/RangedAnimator.controller";
        public const string CasterControllerPath = ControllersDir + "/CasterAnimator.controller";

        public static readonly string[] AnimationFbxFiles =
        {
            "Rig_Medium_CombatMelee.fbx", "Rig_Medium_CombatRanged.fbx", "Rig_Medium_General.fbx",
            "Rig_Medium_MovementAdvanced.fbx", "Rig_Medium_MovementBasic.fbx",
            "Rig_Medium_Simulation.fbx", "Rig_Medium_Special.fbx", "Rig_Medium_Tools.fbx"
        };

        /// <summary>Every clip found, by name (filled by EnumAndClassifyClips).</summary>
        public static Dictionary<string, AnimationClip> Clips { get; private set; } = new Dictionary<string, AnimationClip>();

        /// <summary>Classified role per clip name.</summary>
        public static Dictionary<string, AnimRole> ClipRoles { get; private set; } = new Dictionary<string, AnimRole>();

        [MenuItem("Tools/Project Dungeons/Rebuild Animations")]
        public static void RebuildAll()
        {
            ConfigureAnimationImports();
            EnumAndClassifyClips();
            BuildControllers();
            AssignControllersToPrefabs();
            Debug.Log($"[AnimRebuild] Done. Clips: {Clips.Count}, roles: {ClipRoles.Count}, controllers rebuilt + prefabs assigned.");
        }

        /// <summary>
        /// Reimports the Rig_Medium FBX files with Generic rig + per-take clips
        /// that LOOP and keep the original pose (root motion stripped). Without
        /// this, FBX-imported clips animate the file's own root bone and the
        /// characters hold their bind pose (T-pose).
        /// </summary>
        public static void ConfigureAnimationImports()
        {
            foreach (var file in AnimationFbxFiles)
            {
                string path = $"{RigMediumDir}/{file}";
                if (!File.Exists(path)) continue;

                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;

                importer.animationType = ModelImporterAnimationType.Generic;
                importer.importAnimation = true;

                // The importer's default clip definitions already carry the correct
                // per-take frame ranges — loop only idle/walk/run, never one-shots!
                var clips = new List<ModelImporterClipAnimation>();
                foreach (var clip in importer.clipAnimations)
                {
                    var role = Classify(clip.name);
                    bool shouldLoop = role == AnimRole.Idle || role == AnimRole.Walk || role == AnimRole.Run;
                    clip.loop = shouldLoop;
                    clip.loopPose = shouldLoop;
                    clip.keepOriginalOrientation = true;
                    clip.keepOriginalPositionY = true;
                    clip.keepOriginalPositionXZ = true;
                    clips.Add(clip);
                }

                if (clips.Count == 0)
                {
                    Debug.LogWarning($"[AnimRebuild] No animation takes found in {file} — skipping.");
                    continue;
                }

                importer.clipAnimations = clips.ToArray();
                importer.SaveAndReimport();
            }
            Debug.Log("[AnimRebuild] Rig_Medium imports configured (Generic, loop, root motion stripped).");
        }

        [MenuItem("Tools/Project Dungeons/Log Animation Clips")]
        public static void LogClips()
        {
            EnumAndClassifyClips();
            foreach (var kvp in Clips)
                Debug.Log($"[AnimClip] {kvp.Value.name} ({ClipRoles[kvp.Key]})");
        }

        #region Enumeration + classification

        public static void EnumAndClassifyClips()
        {
            Clips.Clear();
            ClipRoles.Clear();

            foreach (var file in AnimationFbxFiles)
            {
                string path = $"{RigMediumDir}/{file}";
                if (!File.Exists(path)) continue;

                foreach (var subAsset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (subAsset is AnimationClip clip && !clip.legacy)
                    {
                        // Skip editor preview duplicates and the T-pose reference
                        if (clip.name.StartsWith("__preview__") || clip.name == "T-Pose") continue;

                        Clips[clip.name] = clip;
                        ClipRoles[clip.name] = Classify(clip.name);
                    }
                }
            }
        }

        public static AnimRole Classify(string name)
        {
            string n = name.ToLowerInvariant();

            if (n.Contains("death") || n.Contains("die")) return AnimRole.Death;
            if (n.Contains("hit") || n.Contains("hurt") || n.Contains("reaction")) return AnimRole.Hit;
            if (n.Contains("idle")) return AnimRole.Idle;
            if (n.Contains("cast") || n.Contains("spell") || n.Contains("magic") || n.Contains("channel")) return AnimRole.Cast;
            if (n.Contains("walk")) return AnimRole.Walk;
            if (n.Contains("run") || n.Contains("sprint")) return AnimRole.Run;
            if (n.Contains("shoot") || n.Contains("bow") || n.Contains("crossbow") || n.Contains("throw")) return AnimRole.AttackRanged;
            if (n.Contains("attack") || n.Contains("stab") || n.Contains("slash") || n.Contains("chop") || n.Contains("swing") || n.Contains("bash"))
            {
                if (n.Contains("2h") || n.Contains("twohand") || n.Contains("two_hand")) return AnimRole.Attack2H;
                return AnimRole.Attack1H;
            }
            return AnimRole.Unknown;
        }

        /// <summary>
        /// Picks the best clip for a role using ordered preference groups (each
        /// group lists substrings that must ALL appear). Earlier groups win, so
        /// "Melee_1H_Attack_Stab" beats a bare "Attack" clip.
        /// </summary>
        private static AnimationClip Pick(params string[][] preferenceGroups)
        {
            foreach (var tokens in preferenceGroups)
            {
                foreach (var kvp in Clips)
                {
                    string n = kvp.Key.ToLowerInvariant();
                    bool all = true;
                    foreach (var token in tokens)
                    {
                        if (!n.Contains(token)) { all = false; break; }
                    }
                    if (all) return kvp.Value;
                }
            }
            return null;
        }

        #endregion

        #region Controller building

        public static void BuildControllers()
        {
            EnsureFolder(ControllersDir);

            BuildController(MeleeControllerPath,
                idle: Pick(new[] { "melee", "1h", "idle" }, new[] { "melee", "unarmed", "idle" }, new[] { "melee", "idle" }, new[] { "idle" }),
                walk: Pick(new[] { "walking", "1h" }, new[] { "walk", "1h" }, new[] { "walking", "melee" }, new[] { "walking" }, new[] { "walk" }),
                run: Pick(new[] { "running", "1h" }, new[] { "run", "1h" }, new[] { "running", "melee" }, new[] { "running" }, new[] { "run" }),
                attack: Pick(new[] { "melee", "1h", "attack", "stab" }, new[] { "melee", "1h", "attack" }, new[] { "melee", "2h", "attack" }, new[] { "melee", "dualwield", "attack" }, new[] { "melee", "attack" }, new[] { "attack", "stab" }, new[] { "attack" }),
                hit: Pick(new[] { "hit", "a" }, new[] { "hit", "b" }, new[] { "hit" }),
                death: Pick(new[] { "death", "a" }, new[] { "death", "b" }, new[] { "death" }));

            BuildController(RangedControllerPath,
                idle: Pick(new[] { "ranged", "idle" }, new[] { "melee", "unarmed", "idle" }, new[] { "idle" }),
                walk: Pick(new[] { "walking", "ranged" }, new[] { "walk", "ranged" }, new[] { "walking" }, new[] { "walk" }),
                run: Pick(new[] { "running", "ranged" }, new[] { "run", "ranged" }, new[] { "running" }, new[] { "run" }),
                attack: Pick(new[] { "ranged", "bow", "release" }, new[] { "ranged", "2h", "shoot" }, new[] { "ranged", "1h", "shoot" }, new[] { "ranged", "shoot" }, new[] { "shoot" }),
                hit: Pick(new[] { "hit", "a" }, new[] { "hit", "b" }, new[] { "hit" }),
                death: Pick(new[] { "death", "a" }, new[] { "death", "b" }, new[] { "death" }));

            BuildController(CasterControllerPath,
                idle: Pick(new[] { "melee", "unarmed", "idle" }, new[] { "idle" }),
                walk: Pick(new[] { "walking", "mage" }, new[] { "walk", "mage" }, new[] { "walking" }, new[] { "walk" }),
                run: Pick(new[] { "running", "mage" }, new[] { "run", "mage" }, new[] { "running" }, new[] { "run" }),
                attack: Pick(new[] { "ranged", "magic", "spellcasting", "long" }, new[] { "ranged", "magic", "spellcasting" }, new[] { "ranged", "magic", "shoot" }, new[] { "ranged", "magic", "raise" }, new[] { "ranged", "magic", "summon" }, new[] { "cast" }),
                hit: Pick(new[] { "hit", "a" }, new[] { "hit", "b" }, new[] { "hit" }),
                death: Pick(new[] { "death", "a" }, new[] { "death", "b" }, new[] { "death" }));

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AnimRebuild] Controllers built: Melee, Ranged, Caster.");
        }

        private static AnimatorController BuildController(string path, AnimationClip idle, AnimationClip walk, AnimationClip run, AnimationClip attack, AnimationClip hit, AnimationClip death)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller != null)
            {
                for (int i = controller.layers.Length - 1; i >= 0; i--)
                    controller.RemoveLayer(i);
                for (int i = controller.parameters.Length - 1; i >= 0; i--)
                    controller.RemoveParameter(i);
                foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (sub != null && sub != controller)
                        Object.DestroyImmediate(sub, true);
                }
                controller.AddLayer("Base Layer");
            }
            else
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            }

            controller.AddParameter("MovementSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);

            var stateMachine = controller.layers[0].stateMachine;

            // Locomotion blend tree (walk @ 0.3 -> run @ 1.0)
            var tree = new BlendTree
            {
                name = "Locomotion",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "MovementSpeed"
            };
            if (walk != null) tree.AddChild(walk, 0.3f);
            if (run != null) tree.AddChild(run, 1f);
            AssetDatabase.AddObjectToAsset(tree, controller);

            var idleState = stateMachine.AddState("Idle");
            idleState.motion = idle;
            var moveState = stateMachine.AddState("Move");
            moveState.motion = tree;
            var attackState = stateMachine.AddState("Attack");
            attackState.motion = attack;
            var hitState = stateMachine.AddState("Hit");
            hitState.motion = hit;
            var deathState = stateMachine.AddState("Death");
            deathState.motion = death;
            stateMachine.defaultState = idleState;

            AddTransition(idleState, moveState, 0f, 0.1f, (AnimatorConditionMode.Greater, 0.05f, "MovementSpeed"));
            AddTransition(moveState, idleState, 0f, 0.1f, (AnimatorConditionMode.Less, 0.05f, "MovementSpeed"));

            AddTriggerTransition(idleState, attackState, "Attack", exitTime: 0f);
            AddTriggerTransition(moveState, attackState, "Attack", exitTime: 0f);
            AddTriggerTransition(idleState, hitState, "Hit", exitTime: 0f);
            AddTriggerTransition(moveState, hitState, "Hit", exitTime: 0f);
            AddTriggerTransition(idleState, deathState, "Death", exitTime: 0f);
            AddTriggerTransition(moveState, deathState, "Death", exitTime: 0f);
            AddTriggerTransition(hitState, deathState, "Death", exitTime: 0f);
            AddTriggerTransition(attackState, deathState, "Death", exitTime: 0.9f);

            // Attack / Hit return to idle when finished
            var attackReturn = attackState.AddTransition(idleState);
            attackReturn.hasExitTime = true;
            attackReturn.exitTime = 0.92f;
            attackReturn.duration = 0.1f;

            var hitReturn = hitState.AddTransition(idleState);
            hitReturn.hasExitTime = true;
            hitReturn.exitTime = 0.85f;
            hitReturn.duration = 0.1f;

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void AddTransition(AnimatorState from, AnimatorState to, float exitTime, float duration, params (AnimatorConditionMode mode, float threshold, string parameter)[] conditions)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = duration;
            foreach (var (mode, threshold, parameter) in conditions)
                transition.AddCondition(mode, threshold, parameter);
        }

        private static void AddTriggerTransition(AnimatorState from, AnimatorState to, string parameter, float exitTime)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = exitTime > 0f;
            transition.exitTime = exitTime;
            transition.duration = 0.1f;
            transition.AddCondition(AnimatorConditionMode.If, 0f, parameter);
        }

        #endregion

        #region Prefab assignment

        /// <summary>Assigns the per-class controller to hero + skeleton prefabs.</summary>
        public static void AssignControllersToPrefabs()
        {
            var melee = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MeleeControllerPath);
            var ranged = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(RangedControllerPath);
            var caster = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CasterControllerPath);
            var bear = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Prefabs/Enemy/BearStandard.controller");

            AssignToPrefab("Assets/Prefabs/Character/Knight.prefab", melee);   // Warrior
            AssignToPrefab("Assets/Prefabs/Character/Archer.prefab", melee);   // Legacy Rogue
            AssignToPrefab("Assets/Prefabs/Character/Rogue.prefab", melee);    // Hooded Rogue
            AssignToPrefab("Assets/Prefabs/Character/Cleric.prefab", caster);  // Mage
            AssignToPrefab("Assets/Prefabs/Character/Mage.prefab", caster);    // Mage
            AssignToPrefab("Assets/Prefabs/Character/Priest.prefab", caster);  // Priest
            AssignToPrefab("Assets/Prefabs/Enemy/Skeleton_Warrior.prefab", melee);
            AssignToPrefab("Assets/Prefabs/Enemy/Skeleton_Rogue.prefab", melee);
            AssignToPrefab("Assets/Prefabs/Enemy/Skeleton_Archer.prefab", ranged);
            AssignToPrefab("Assets/Prefabs/Enemy/Skeleton_Mage.prefab", caster);
            AssignToPrefab("Assets/Prefabs/Enemy/DireBear.prefab", bear);      // own controller (param-compatible)

            AssetDatabase.SaveAssets();
            Debug.Log("[AnimRebuild] Prefabs assigned per-class controllers.");
        }

        private static void AssignToPrefab(string prefabPath, RuntimeAnimatorController controller)
        {
            if (!File.Exists(prefabPath) || controller == null)
            {
                Debug.LogWarning($"[AnimRebuild] Skipping AssignToPrefab({prefabPath}): controller={controller != null}");
                return;
            }

            var contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var animator = contents.GetComponentInChildren<Animator>();
                if (animator == null)
                {
                    Debug.LogWarning($"[AnimRebuild] No Animator on {prefabPath}");
                    return;
                }
                animator.runtimeAnimatorController = controller;
                EditorUtility.SetDirty(animator);
                EditorUtility.SetDirty(contents);
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
            AssetDatabase.ImportAsset(prefabPath, ImportAssetOptions.ForceUpdate);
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
