using System.Collections.Generic;
using System.IO;
using ProjectDungeons.RPG;
using UnityEditor;
using UnityEngine;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>
    /// Unifies art direction, materials, weapon attachments, Avatars, scale, and
    /// CharacterVisualRig across all Hero, Skeleton, and DireBear prefabs.
    /// </summary>
    public static class CharacterArtPolishSetup
    {
        private const string MatDir = "Assets/Materials/Characters";
        private const string ArtDir = "Assets/Art/Characters";
        private const string AdvCharsDir = "Assets/AssetPacks/KayKit_Adventurers_1.0_FREE/Characters/fbx";
        private const string SkelCharsDir = "Assets/AssetPacks/KayKit_Skeletons_1.0_FREE/characters/fbx";
        private const string SkelWeaponsDir = "Assets/AssetPacks/KayKit_Skeletons_1.0_FREE/assets/fbx(unity)";
        private const string BearTexPath = "Assets/AssetPacks/Blink/Art/Animals/Stylized/Bear/Bear_Textures/Stylized_Bear_Albedo4.png";

        [MenuItem("Tools/Project Dungeons/Unify Character Art & Weapons")]
        public static void ApplyAll()
        {
            EnsureFolder(MatDir);
            EnsureFolder(ArtDir);

            // 1. Ensure all hero, skeleton & skeleton weapon FBXs import cleanly
            EnsureHumanoidAvatar($"{AdvCharsDir}/Knight.fbx");
            EnsureHumanoidAvatar($"{AdvCharsDir}/RogueHooded.fbx");
            EnsureHumanoidAvatar($"{AdvCharsDir}/Mage.fbx");
            EnsureHumanoidAvatar($"{SkelCharsDir}/Skeleton_Warrior.fbx");
            EnsureHumanoidAvatar($"{SkelCharsDir}/Skeleton_Rogue.fbx");
            EnsureHumanoidAvatar($"{SkelCharsDir}/Skeleton_Minion.fbx");
            EnsureHumanoidAvatar($"{SkelCharsDir}/Skeleton_Mage.fbx");
            foreach (var wf in new[] { "Skeleton_Axe.fbx", "Skeleton_Blade.fbx", "Skeleton_Crossbow.fbx", "Skeleton_Shield_Large_A.fbx", "Skeleton_Staff.fbx" })
            {
                var wImp = AssetImporter.GetAtPath($"{SkelWeaponsDir}/{wf}") as ModelImporter;
                if (wImp != null && !wImp.isReadable) { wImp.isReadable = true; wImp.SaveAndReimport(); }
            }

            // 2. Build cohesive StylizedCharacter_URP materials
            var knightMat = BuildStylizedMaterial("Knight_Stylized", FindTexture("knight_texture"),
                Color.white, specStrength: 0.16f, specShininess: 42f, rimColor: new Color(0.76f, 0.88f, 1.0f), rimStrength: 0.30f);
            var rogueMat = BuildStylizedMaterial("Rogue_Stylized", FindTexture("rogue_texture"),
                Color.white, specStrength: 0.06f, specShininess: 24f, rimColor: new Color(0.65f, 0.90f, 0.96f), rimStrength: 0.28f);
            var mageMat = BuildStylizedMaterial("Mage_Stylized", FindTexture("mage_texture"),
                Color.white, specStrength: 0.08f, specShininess: 28f, rimColor: new Color(0.84f, 0.76f, 1.0f), rimStrength: 0.30f);

            var priestTex = BuildPriestIvoryGoldTexture(FindTexture("mage_texture"));
            var priestMat = BuildStylizedMaterial("PriestRobes_URP", priestTex,
                new Color(1.0f, 0.99f, 0.95f), specStrength: 0.10f, specShininess: 32f,
                rimColor: new Color(1.0f, 0.92f, 0.65f), rimStrength: 0.34f);

            var skelMat = BuildStylizedMaterial("Skeleton_Stylized", FindTexture("skeleton_texture"),
                new Color(0.96f, 0.95f, 0.92f), specStrength: 0.08f, specShininess: 28f,
                rimColor: new Color(0.55f, 0.92f, 0.88f), rimStrength: 0.28f);

            var skelEyesMat = BuildStylizedMaterial("SkeletonEyes_Glow", null,
                new Color(0.15f, 0.95f, 0.82f), specStrength: 0f, specShininess: 16f,
                rimColor: Color.cyan, rimStrength: 0.2f, emission: new Color(0.25f, 1.35f, 1.10f));

            var bearTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BearTexPath) ?? FindTexture("Stylized_Bear_Albedo4");
            var bearMat = BuildStylizedMaterial("DireBear_Stylized", bearTex,
                new Color(0.96f, 0.90f, 0.82f), specStrength: 0.05f, specShininess: 18f,
                rimColor: new Color(0.82f, 0.88f, 1.0f), rimStrength: 0.28f, posterize: 0.55f);

            // 3. Polish Heroes (clean single weapon loadouts, Hooded Rogue, Ivory/Gold Priest!)
            PolishHeroPrefab("Assets/Prefabs/Character/Knight.prefab", null, $"{AdvCharsDir}/Knight.fbx", knightMat, 0.78f,
                enabledWeapons: new[] { "1H_Sword", "Badge_Shield" },
                disabledParts: new[] { "2H_Sword", "1H_Sword_Offhand", "Rectangle_Shield", "Round_Shield", "Spike_Shield" });

            PolishHeroPrefab("Assets/Prefabs/Character/Rogue.prefab", $"{AdvCharsDir}/RogueHooded.fbx", $"{AdvCharsDir}/RogueHooded.fbx", rogueMat, 0.78f,
                enabledWeapons: new[] { "Knife", "Knife_Offhand" },
                disabledParts: new[] { "1H_Crossbow", "2H_Crossbow", "Throwable" });

            PolishHeroPrefab("Assets/Prefabs/Character/Cleric.prefab", null, $"{AdvCharsDir}/Mage.fbx", mageMat, 0.78f,
                enabledWeapons: new[] { "2H_Staff", "Spellbook_open" },
                disabledParts: new[] { "1H_Wand", "Spellbook" });

            PolishHeroPrefab("Assets/Prefabs/Character/Priest.prefab", null, $"{AdvCharsDir}/Mage.fbx", priestMat, 0.78f,
                enabledWeapons: new[] { "1H_Wand", "Spellbook" },
                disabledParts: new[] { "2H_Staff", "Spellbook_open", "Mage_Hat" });

            // 4. Polish Skeletons (fix missing Avatars + equip authentic weapons + glowing eyes!)
            PolishSkeletonPrefab("Assets/Prefabs/Enemy/Skeleton_Warrior.prefab", $"{SkelCharsDir}/Skeleton_Warrior.fbx",
                skelMat, skelEyesMat, 0.78f,
                rightWeaponFbx: $"{SkelWeaponsDir}/Skeleton_Axe.fbx",
                leftWeaponFbx: $"{SkelWeaponsDir}/Skeleton_Shield_Large_A.fbx");

            PolishSkeletonPrefab("Assets/Prefabs/Enemy/Skeleton_Rogue.prefab", $"{SkelCharsDir}/Skeleton_Rogue.fbx",
                skelMat, skelEyesMat, 0.78f,
                rightWeaponFbx: $"{SkelWeaponsDir}/Skeleton_Blade.fbx",
                leftWeaponFbx: $"{SkelWeaponsDir}/Skeleton_Blade.fbx", leftScale: 0.85f);

            PolishSkeletonPrefab("Assets/Prefabs/Enemy/Skeleton_Archer.prefab", $"{SkelCharsDir}/Skeleton_Minion.fbx",
                skelMat, skelEyesMat, 0.78f,
                rightWeaponFbx: $"{SkelWeaponsDir}/Skeleton_Crossbow.fbx",
                leftWeaponFbx: null);

            PolishSkeletonPrefab("Assets/Prefabs/Enemy/Skeleton_Mage.prefab", $"{SkelCharsDir}/Skeleton_Mage.fbx",
                skelMat, skelEyesMat, 0.78f,
                rightWeaponFbx: $"{SkelWeaponsDir}/Skeleton_Staff.fbx",
                leftWeaponFbx: null);

            // 5. Polish DireBear (painterly shader + proportionate boss scale + CharacterVisualRig)
            PolishDireBearPrefab("Assets/Prefabs/Enemy/DireBear.prefab", bearMat, 0.82f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CharacterArtPolishSetup] All Hero, Skeleton, and DireBear prefabs unified with StylizedCharacter_URP, clean weapons, avatars, and CharacterVisualRig.");
        }

        private static void PolishHeroPrefab(
            string prefabPath,
            string replacementModelFbx,
            string avatarSourceFbx,
            Material mat,
            float scale,
            string[] enabledWeapons,
            string[] disabledParts)
        {
            if (!File.Exists(prefabPath)) return;
            var contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                contents.transform.localScale = Vector3.one * scale;
                RuntimeAnimatorController existingCtrl = contents.GetComponentInChildren<Animator>()?.runtimeAnimatorController;

                if (!string.IsNullOrEmpty(replacementModelFbx))
                {
                    var newModelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(replacementModelFbx);
                    if (newModelAsset != null)
                    {
                        if (contents.transform.childCount > 0)
                            Object.DestroyImmediate(contents.transform.GetChild(0).gameObject);

                        var inst = (GameObject)Object.Instantiate(newModelAsset, contents.transform, false);
                        inst.name = Path.GetFileNameWithoutExtension(replacementModelFbx);
                        inst.transform.SetAsFirstSibling();
                        inst.transform.localPosition = Vector3.zero;
                        inst.transform.localRotation = Quaternion.identity;
                        inst.transform.localScale = Vector3.one;
                    }
                }

                // Place a SINGLE Animator directly on child 0 (model root where 'Rig' lives) so Humanoid Avatar binds 1:1
                ConfigureModelChildAnimator(contents, LoadAvatarFromFbx(avatarSourceFbx), existingCtrl);

                var enableSet = new HashSet<string>(enabledWeapons);
                var disableSet = new HashSet<string>(disabledParts);

                foreach (var t in contents.GetComponentsInChildren<Transform>(true))
                {
                    if (enableSet.Contains(t.name)) t.gameObject.SetActive(true);
                    else if (disableSet.Contains(t.name)) t.gameObject.SetActive(false);
                }

                foreach (var r in contents.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.gameObject.name == "ContactShadow" || r.gameObject.name == "UnitHexAura") continue;
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = true;
                }

                EnsureVisualComponents(contents);
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void PolishSkeletonPrefab(
            string prefabPath,
            string fbxPath,
            Material boneMat,
            Material eyesMat,
            float scale,
            string rightWeaponFbx,
            string leftWeaponFbx,
            float leftScale = 1f)
        {
            if (!File.Exists(prefabPath)) return;
            var contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                contents.transform.localScale = Vector3.one * scale;

                // Place a SINGLE Animator directly on child 0 (Model) with the Humanoid Avatar!
                RuntimeAnimatorController existingCtrl = contents.GetComponentInChildren<Animator>()?.runtimeAnimatorController;
                ConfigureModelChildAnimator(contents, LoadAvatarFromFbx(fbxPath), existingCtrl);

                // Remove any previously attached weapon clones before re-attaching
                Transform slotR = FindChildRecursive(contents.transform, "handslot.r");
                Transform slotL = FindChildRecursive(contents.transform, "handslot.l");

                if (slotR != null)
                {
                    ClearChildren(slotR);
                    // Crossbow/Staff/Blade natural grip alignment in KayKit handslot.r
                    Quaternion rRot = rightWeaponFbx != null && rightWeaponFbx.Contains("Crossbow")
                        ? Quaternion.Euler(0f, 0f, 0f)
                        : Quaternion.identity;
                    AttachWeapon(slotR, rightWeaponFbx, boneMat, Vector3.zero, rRot, 1f);
                }
                if (slotL != null)
                {
                    ClearChildren(slotL);
                    Vector3 lPos = leftWeaponFbx != null && leftWeaponFbx.Contains("Shield")
                        ? new Vector3(0f, 0.02f, 0.14f)
                        : Vector3.zero;
                    AttachWeapon(slotL, leftWeaponFbx, boneMat, lPos, Quaternion.identity, leftScale);
                }

                foreach (var r in contents.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.gameObject.name == "ContactShadow" || r.gameObject.name == "UnitHexAura") continue;
                    bool isEyes = r.name.ToLowerInvariant().Contains("eyes");
                    r.sharedMaterial = isEyes ? eyesMat : boneMat;
                    r.shadowCastingMode = isEyes
                        ? UnityEngine.Rendering.ShadowCastingMode.Off
                        : UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = true;
                }

                EnsureVisualComponents(contents);
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void PolishDireBearPrefab(string prefabPath, Material bearMat, float scale)
        {
            if (!File.Exists(prefabPath)) return;
            var contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                contents.transform.localScale = Vector3.one * scale;
                foreach (var r in contents.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.gameObject.name == "ContactShadow" || r.gameObject.name == "UnitHexAura") continue;
                    r.sharedMaterial = bearMat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = true;
                }

                EnsureVisualComponents(contents);
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void AttachWeapon(Transform slot, string fbxPath, Material mat, Vector3 localPos, Quaternion localRot, float scale)
        {
            if (slot == null || string.IsNullOrEmpty(fbxPath)) return;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (asset == null)
            {
                Debug.LogWarning($"[CharacterArtPolishSetup] Missing weapon FBX: {fbxPath}");
                return;
            }
            var go = (GameObject)Object.Instantiate(asset, slot, false);
            go.name = Path.GetFileNameWithoutExtension(fbxPath);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = Vector3.one * scale;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        private static void EnsureVisualComponents(GameObject root)
        {
            if (root.GetComponent<CharacterVisualRig>() == null)
                root.AddComponent<CharacterVisualRig>();

            // Remove obsolete QuickOutline so Outline.Awake() never spams Mesh Read/Write errors
            foreach (var outline in root.GetComponentsInChildren<Outline>(true))
                Object.DestroyImmediate(outline, true);
        }

        private static void ConfigureModelChildAnimator(GameObject root, Avatar avatar, RuntimeAnimatorController ctrl)
        {
            if (root.transform.childCount == 0) return;
            var modelChild = root.transform.GetChild(0).gameObject;

            // Remove any Animator sitting on the root so child 0 owns the single Animator 1:1 with Rig
            var rootAnim = root.GetComponent<Animator>();
            if (rootAnim != null)
            {
                if (ctrl == null) ctrl = rootAnim.runtimeAnimatorController;
                Object.DestroyImmediate(rootAnim);
            }

            var modelAnim = modelChild.GetComponent<Animator>();
            if (modelAnim == null) modelAnim = modelChild.AddComponent<Animator>();
            if (avatar != null) modelAnim.avatar = avatar;
            if (ctrl != null) modelAnim.runtimeAnimatorController = ctrl;
            modelAnim.applyRootMotion = false;
            modelAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            EditorUtility.SetDirty(modelAnim);
        }

        private static void EnsureHumanoidAvatar(string fbxPath)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;

            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                dirty = true;
            }
            if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                dirty = true;
            }
            if (!importer.isReadable)
            {
                importer.isReadable = true;
                dirty = true;
            }
            if (dirty) importer.SaveAndReimport();
        }

        private static Avatar LoadAvatarFromFbx(string fbxPath)
        {
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (sub is Avatar a) return a;
            }
            return null;
        }

        private static Material BuildStylizedMaterial(
            string name,
            Texture2D tex,
            Color tint,
            float specStrength,
            float specShininess,
            Color rimColor,
            float rimStrength,
            Color emission = default,
            float posterize = 0f)
        {
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("ProjectDungeons/StylizedCharacter_URP") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            if (tex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_ShadowTint")) mat.SetColor("_ShadowTint", new Color(0.32f, 0.36f, 0.48f, 1f));
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", rimColor);
            if (mat.HasProperty("_RimPower")) mat.SetFloat("_RimPower", 3.6f);
            if (mat.HasProperty("_RimStrength")) mat.SetFloat("_RimStrength", rimStrength);
            if (mat.HasProperty("_SpecStrength")) mat.SetFloat("_SpecStrength", specStrength);
            if (mat.HasProperty("_SpecShininess")) mat.SetFloat("_SpecShininess", specShininess);
            if (mat.HasProperty("_StylizePosterize")) mat.SetFloat("_StylizePosterize", posterize);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            if (mat.HasProperty("_HitFlash")) mat.SetFloat("_HitFlash", 0f);
            if (mat.HasProperty("_FadeAlpha")) mat.SetFloat("_FadeAlpha", 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Transforms the purple Mage texture into a radiant Ivory, Gold & Royal Blue
        /// Holy Cleric texture so Priest is visually unmistakable from Mage.
        /// </summary>
        private static Texture2D BuildPriestIvoryGoldTexture(Texture2D mageTex)
        {
            string outPath = $"{ArtDir}/priest_cleric_texture.png";
            if (mageTex == null) return null;

            string srcPath = AssetDatabase.GetAssetPath(mageTex);
            var imp = AssetImporter.GetAtPath(srcPath) as TextureImporter;
            if (imp != null && !imp.isReadable)
            {
                imp.isReadable = true;
                imp.SaveAndReimport();
            }

            int w = mageTex.width;
            int h = mageTex.height;
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = mageTex.GetPixels();

            for (int i = 0; i < pixels.Length; i++)
            {
                Color c = pixels[i];
                Color.RGBToHSV(c, out float hue, out float sat, out float val);

                // Purple / indigo robe hues (~0.62..0.85) -> Luminous warm Ivory-White robes
                if (hue >= 0.58f && hue <= 0.88f && sat > 0.18f)
                {
                    float lum = Mathf.Lerp(0.76f, 0.96f, val);
                    pixels[i] = new Color(lum, lum * 0.96f, lum * 0.86f, c.a);
                }
                // Orange / warm accent trims (~0.04..0.15) -> Burnished Holy Gold
                else if (hue >= 0.03f && hue <= 0.16f && sat > 0.45f)
                {
                    pixels[i] = new Color(0.95f, 0.76f, 0.24f, c.a);
                }
                // Dark near-black slate (~val < 0.28, low sat) -> Warm Cleric Slate-Gold trim
                else if (val < 0.26f && sat < 0.35f)
                {
                    pixels[i] = Color.Lerp(c, new Color(0.32f, 0.26f, 0.22f, c.a), 0.45f);
                }
            }

            dst.SetPixels(pixels);
            dst.Apply();
            File.WriteAllBytes(outPath, dst.EncodeToPNG());
            Object.DestroyImmediate(dst);
            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);

            var outImp = AssetImporter.GetAtPath(outPath) as TextureImporter;
            if (outImp != null)
            {
                outImp.sRGBTexture = true;
                outImp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        private static Texture2D FindTexture(string nameFragment)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{nameFragment} t:Texture2D"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path).Equals(nameFragment, System.StringComparison.OrdinalIgnoreCase))
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            return null;
        }

        private static Transform FindChildRecursive(Transform parent, string name)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(parent.GetChild(i).gameObject);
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
