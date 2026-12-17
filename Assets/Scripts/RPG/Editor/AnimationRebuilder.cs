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
    /// Full Humanoid animation overhaul for the KayKit Rig_Medium pack + DireBear:
    ///   1. Reimports all 8 Rig_Medium FBXs as Humanoid with root motion locked & proper looping.
    ///   2. Enumerates + classifies every clip (filtering static *_Pose takes from active states).
    ///   3. Rebuilds Melee, Ranged, Caster, and BearStandard (0..1 normalized + Hit state).
    ///   4. Assigns per-class controllers cleanly to every hero + enemy prefab.
    /// </summary>
    public static class AnimationRebuilder
    {
        public const string RigMediumDir = "Assets/AssetPacks/KayKit_Character_Animations_1.1/Animations/fbx/Rig_Medium";
        public const string ControllersDir = "Assets/Prefabs/Character/Controllers";
        public const string MeleeControllerPath = ControllersDir + "/MeleeAnimator.controller";
        public const string RangedControllerPath = ControllersDir + "/RangedAnimator.controller";
        public const string CasterControllerPath = ControllersDir + "/CasterAnimator.controller";
        public const string BearControllerPath = "Assets/Prefabs/Enemy/BearStandard.controller";
        private const string BearAnimDir = "Assets/AssetPacks/Blink/Art/Animals/Stylized/Bear/Bear_Animations";

        public static readonly string[] AnimationFbxFiles =
        {
            "Rig_Medium_CombatMelee.fbx", "Rig_Medium_CombatRanged.fbx", "Rig_Medium_General.fbx",
            "Rig_Medium_MovementAdvanced.fbx", "Rig_Medium_MovementBasic.fbx",
            "Rig_Medium_Simulation.fbx", "Rig_Medium_Special.fbx", "Rig_Medium_Tools.fbx"
        };

        public static Dictionary<string, AnimationClip> Clips { get; private set; } = new Dictionary<string, AnimationClip>();
        public static Dictionary<string, AnimRole> ClipRoles { get; private set; } = new Dictionary<string, AnimRole>();

        [MenuItem("Tools/Project Dungeons/Rebuild Animations")]
        public static void RebuildAll()
        {
            ConfigureAnimationImports();
            ConfigureBearAnimationImports();
            EnumAndClassifyClips();
            BuildControllers();
            BuildBearController();
            AssignControllersToPrefabs();
            Debug.Log($"[AnimRebuild] Done. Humanoid clips: {Clips.Count}, controllers rebuilt + prefabs assigned.");
        }

        public static void ConfigureAnimationImports()
        {
            foreach (var file in AnimationFbxFiles)
            {
                string path = $"{RigMediumDir}/{file}";
                if (!File.Exists(path)) continue;

                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;

                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;

                var sourceClips = importer.clipAnimations != null && importer.clipAnimations.Length > 0
                    ? importer.clipAnimations
                    : importer.defaultClipAnimations;

                var clips = new List<ModelImporterClipAnimation>();
                foreach (var clip in sourceClips)
                {
                    var role = Classify(clip.name);
                    bool shouldLoop = role == AnimRole.Idle || role == AnimRole.Walk || role == AnimRole.Run;
                    clip.loopTime = shouldLoop;
                    clip.loop = shouldLoop;
                    clip.loopPose = shouldLoop;
                    clip.lockRootRotation = true;
                    clip.lockRootHeightY = true;
                    clip.lockRootPositionXZ = true;
                    clip.keepOriginalOrientation = true;
                    clip.keepOriginalPositionY = true;
                    clip.keepOriginalPositionXZ = true;
                    clips.Add(clip);
                }

                if (clips.Count > 0)
                    importer.clipAnimations = clips.ToArray();

                importer.SaveAndReimport();
            }
            Debug.Log("[AnimRebuild] Rig_Medium imports configured (Humanoid, looped locomotion, locked root motion).");
        }

        private static void ConfigureBearAnimationImports()
        {
            var bearClips = new (string file, bool loop)[]
            {
                ("Bear_Idle.fbx", true),
                ("Bear_WalkForward.fbx", true),
                ("Bear_RunForward.fbx", true),
                ("Bear_Attack1.fbx", false),
                ("Bear_GetHitFront.fbx", false),
                ("Bear_Death.fbx", false),
            };

            foreach (var (file, loop) in bearClips)
            {
                string path = $"{BearAnimDir}/{file}";
                if (!File.Exists(path)) continue;
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;

                var source = importer.clipAnimations != null && importer.clipAnimations.Length > 0
                    ? importer.clipAnimations
                    : importer.defaultClipAnimations;
                bool changed = false;
                for (int i = 0; i < source.Length; i++)
                {
                    if (source[i].loopTime != loop || !source[i].keepOriginalPositionXZ)
                    {
                        source[i].loopTime = loop;
                        source[i].loop = loop;
                        source[i].loopPose = loop;
                        source[i].lockRootRotation = true;
                        source[i].lockRootHeightY = true;
                        source[i].lockRootPositionXZ = true;
                        source[i].keepOriginalOrientation = true;
                        source[i].keepOriginalPositionY = true;
                        source[i].keepOriginalPositionXZ = true;
                        changed = true;
                    }
                }
                if (changed && source.Length > 0)
                {
                    importer.clipAnimations = source;
                    importer.SaveAndReimport();
                }
            }
        }

        [MenuItem("Tools/Project Dungeons/Log Animation Clips")]
        public static void LogClips()
        {
            EnumAndClassifyClips();
            foreach (var kvp in Clips)
                Debug.Log($"[AnimClip] {kvp.Value.name} ({ClipRoles[kvp.Key]}) human={kvp.Value.isHumanMotion} len={kvp.Value.length:F2}s");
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
            if (n.Contains("attack") || n.Contains("stab") || n.Contains("slash") || n.Contains("chop") || n.Contains("swing") || n.Contains("bash") || n.Contains("slice"))
            {
                if (n.Contains("2h") || n.Contains("twohand") || n.Contains("two_hand")) return AnimRole.Attack2H;
                return AnimRole.Attack1H;
            }
            return AnimRole.Unknown;
        }

        private static AnimationClip Pick(bool excludePoses, params string[][] preferenceGroups)
        {
            foreach (var tokens in preferenceGroups)
            {
                foreach (var kvp in Clips)
                {
                    string n = kvp.Key.ToLowerInvariant();
                    if (excludePoses && (n.EndsWith("_pose") || n.Contains("pose"))) continue;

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

            var walkClip = Pick(true, new[] { "walking_a" }, new[] { "walking_b" }, new[] { "walking" }, new[] { "walk" });
            var runClip = Pick(true, new[] { "running_a" }, new[] { "running_b" }, new[] { "running" }, new[] { "run" });
            var hitClip = Pick(true, new[] { "hit_a" }, new[] { "hit_b" }, new[] { "hit" });
            var deathA = Pick(true, new[] { "death_a" }, new[] { "death_b" }, new[] { "death" });
            var deathB = Pick(true, new[] { "death_b" }, new[] { "death_a" }, new[] { "death" });

            BuildController(MeleeControllerPath,
                idle: Pick(true, new[] { "idle_combat" }, new[] { "melee", "1h", "idle" }, new[] { "idle_a" }, new[] { "idle" }),
                walk: walkClip,
                run: runClip,
                attack: Pick(true,
                    new[] { "1h", "attack", "slice" },
                    new[] { "melee", "1h", "attack", "chop" },
                    new[] { "melee", "1h", "attack", "stab" },
                    new[] { "melee", "1h", "attack" },
                    new[] { "attack" }),
                hit: hitClip,
                death: deathA,
                attackSpeed: 1.15f);

            BuildController(RangedControllerPath,
                idle: Pick(true, new[] { "ranged", "idle" }, new[] { "idle_combat" }, new[] { "idle_a" }, new[] { "idle" }),
                walk: walkClip,
                run: runClip,
                attack: Pick(true,
                    new[] { "ranged", "1h", "shoot" },
                    new[] { "ranged", "2h", "shoot" },
                    new[] { "ranged", "bow", "release" },
                    new[] { "ranged", "shoot" },
                    new[] { "shoot" }),
                hit: hitClip,
                death: deathB,
                attackSpeed: 1.1f);

            BuildController(CasterControllerPath,
                idle: Pick(true, new[] { "idle_b" }, new[] { "idle_a" }, new[] { "idle_combat" }, new[] { "idle" }),
                walk: walkClip,
                run: runClip,
                attack: Pick(true,
                    new[] { "spellcast_shoot" },
                    new[] { "spellcast_raise" },
                    new[] { "spellcast_long" },
                    new[] { "spellcasting" },
                    new[] { "magic", "shoot" },
                    new[] { "cast" }),
                hit: hitClip,
                death: deathA,
                attackSpeed: 1.1f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AnimRebuild] Humanoid controllers built: Melee, Ranged, Caster.");
        }

        public static void BuildBearController()
        {
            var idle = LoadBearClip("Bear_Idle.fbx");
            var walk = LoadBearClip("Bear_WalkForward.fbx");
            var run = LoadBearClip("Bear_RunForward.fbx");
            var attack = LoadBearClip("Bear_Attack1.fbx");
            var hit = LoadBearClip("Bear_GetHitFront.fbx");
            var death = LoadBearClip("Bear_Death.fbx");

            BuildController(BearControllerPath, idle, walk, run, attack, hit, death, attackSpeed: 1.15f);
            AssetDatabase.SaveAssets();
            Debug.Log("[AnimRebuild] BearStandard controller rebuilt (0..1 normalized locomotion + Hit state).");
        }

        private static AnimationClip LoadBearClip(string clipFbx)
        {
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath($"{BearAnimDir}/{clipFbx}"))
            {
                if (sub is AnimationClip c && !c.legacy && !c.name.StartsWith("__preview__"))
                    return c;
            }
            return null;
        }

        private static AnimatorController BuildController(
            string path,
            AnimationClip idle,
            AnimationClip walk,
            AnimationClip run,
            AnimationClip attack,
            AnimationClip hit,
            AnimationClip death,
            float attackSpeed = 1.0f)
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

            var tree = new BlendTree
            {
                name = "Locomotion",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "MovementSpeed"
            };
            if (walk != null) tree.AddChild(walk, 0.35f);
            if (run != null) tree.AddChild(run, 1.0f);
            AssetDatabase.AddObjectToAsset(tree, controller);

            var idleState = stateMachine.AddState("Idle");
            idleState.motion = idle;
            var moveState = stateMachine.AddState("Move");
            moveState.motion = tree;
            var attackState = stateMachine.AddState("Attack");
            attackState.motion = attack;
            attackState.speed = attackSpeed;
            var hitState = stateMachine.AddState("Hit");
            hitState.motion = hit;
            var deathState = stateMachine.AddState("Death");
            deathState.motion = death;
            stateMachine.defaultState = idleState;

            AddTransition(idleState, moveState, 0.10f, (AnimatorConditionMode.Greater, 0.05f, "MovementSpeed"));
            AddTransition(moveState, idleState, 0.12f, (AnimatorConditionMode.Less, 0.05f, "MovementSpeed"));

            AddTriggerTransition(idleState, attackState, "Attack", exitTime: 0f);
            AddTriggerTransition(moveState, attackState, "Attack", exitTime: 0f);
            AddTriggerTransition(idleState, hitState, "Hit", exitTime: 0f);
            AddTriggerTransition(moveState, hitState, "Hit", exitTime: 0f);
            AddTriggerTransition(idleState, deathState, "Death", exitTime: 0f);
            AddTriggerTransition(moveState, deathState, "Death", exitTime: 0f);
            AddTriggerTransition(hitState, deathState, "Death", exitTime: 0f);
            AddTriggerTransition(attackState, deathState, "Death", exitTime: 0f);

            var attackReturn = attackState.AddTransition(idleState);
            attackReturn.hasExitTime = true;
            attackReturn.exitTime = 0.90f;
            attackReturn.duration = 0.12f;

            var hitReturn = hitState.AddTransition(idleState);
            hitReturn.hasExitTime = true;
            hitReturn.exitTime = 0.85f;
            hitReturn.duration = 0.10f;

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void AddTransition(AnimatorState from, AnimatorState to, float duration, params (AnimatorConditionMode mode, float threshold, string parameter)[] conditions)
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
            transition.duration = 0.08f;
            transition.AddCondition(AnimatorConditionMode.If, 0f, parameter);
        }

        #endregion

        #region Prefab assignment

        public static void AssignControllersToPrefabs()
        {
            var melee = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MeleeControllerPath);
            var ranged = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(RangedControllerPath);
            var caster = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CasterControllerPath);
            var bear = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BearControllerPath);

            AssignToPrefab("Assets/Prefabs/Character/Knight.prefab", melee);
            AssignToPrefab("Assets/Prefabs/Character/Archer.prefab", melee);
            AssignToPrefab("Assets/Prefabs/Character/Rogue.prefab", melee);
            AssignToPrefab("Assets/Prefabs/Character/Cleric.prefab", caster);
            AssignToPrefab("Assets/Prefabs/Character/Mage.prefab", caster);
            AssignToPrefab("Assets/Prefabs/Character/Priest.prefab", caster);
            AssignToPrefab("Assets/Prefabs/Enemy/Skeleton_Warrior.prefab", melee);
            AssignToPrefab("Assets/Prefabs/Enemy/Skeleton_Rogue.prefab", melee);
            AssignToPrefab("Assets/Prefabs/Enemy/Skeleton_Archer.prefab", ranged);
            AssignToPrefab("Assets/Prefabs/Enemy/Skeleton_Mage.prefab", caster);
            AssignToPrefab("Assets/Prefabs/Enemy/DireBear.prefab", bear);

            AssetDatabase.SaveAssets();
            Debug.Log("[AnimRebuild] Prefabs assigned per-class Humanoid & Bear controllers.");
        }

        private static void AssignToPrefab(string prefabPath, RuntimeAnimatorController controller)
        {
            if (!File.Exists(prefabPath) || controller == null) return;

            var contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var animator = contents.GetComponentInChildren<Animator>();
                if (animator == null) return;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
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
