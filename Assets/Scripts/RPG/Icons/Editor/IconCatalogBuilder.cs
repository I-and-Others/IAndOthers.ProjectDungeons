using System;
using System.Collections.Generic;
using System.IO;
using ProjectDungeons.RPG;
using UnityEditor;
using UnityEngine;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>
    /// Editor tools for the icon catalog:
    ///   - Rebuild Icon Catalog: scans 6000FantasyIcons + GUI_Parts, sets PNGs
    ///     to Sprite import mode, and writes Assets/Resources/IconCatalog.asset
    ///     with full-path keys plus short filename aliases.
    ///   - Auto-Assign Icons: walks all SkillDefinition / Item / CharacterData
    ///     assets and assigns icons by name matching against catalog keys.
    /// </summary>
    public static class IconCatalogBuilder
    {
        public const string CatalogPath = "Assets/Resources/IconCatalog.asset";

        /// <summary>Folder names to scan for icons (located by name, so moves like
        /// 6000FantasyIcons -> Assets/AssetPacks keep working).</summary>
        private static readonly string[] RootNames =
        {
            "6000FantasyIcons",
            "GUI_Parts",
            "GUI_Pro_Selected"
        };

        /// <summary>Resolves a root folder by name: preferred locations first,
        /// then any folder with that name anywhere under Assets.</summary>
        private static string ResolveRoot(string folderName)
        {
            string[] candidates =
            {
                $"Assets/{folderName}",
                $"Assets/AssetPacks/{folderName}",
                $"Assets/AssetPacks/Assets/{folderName}",
                $"Assets/AssetPacks/6000FantasyIcons/{folderName}"
            };
            foreach (var candidate in candidates)
            {
                if (Directory.Exists(candidate)) return candidate;
            }
            foreach (var dir in Directory.GetDirectories("Assets", folderName, SearchOption.AllDirectories))
            {
                return dir;
            }
            return null;
        }

        [MenuItem("Tools/Project Dungeons/Rebuild Icon Catalog")]
        public static void RebuildCatalog()
        {
            var roots = ResolveRoots();

            string[] pngs = Array.Empty<string>();
            foreach (var root in roots)
                pngs = Concat(pngs, Directory.GetFiles(root, "*.png", SearchOption.AllDirectories));

            var entries = new List<IconCatalog.Entry>();
            var seenShortNames = new HashSet<string>();

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < pngs.Length; i++)
                {
                    string assetPath = pngs[i].Replace('\\', '/');

                    // Ensure the texture imports as a Sprite (required for UI Toolkit/UGUI)
                    var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (importer != null && importer.textureType != TextureImporterType.Sprite)
                    {
                        importer.textureType = TextureImporterType.Sprite;
                        importer.spriteImportMode = SpriteImportMode.Single;
                        importer.SaveAndReimport();
                    }

                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                    if (sprite == null) continue;

                    string fullKey = BuildFullKey(assetPath);
                    entries.Add(new IconCatalog.Entry { key = fullKey, sprite = sprite });

                    string shortKey = BuildShortKey(assetPath);
                    if (!string.IsNullOrEmpty(shortKey) && seenShortNames.Add(shortKey))
                        entries.Add(new IconCatalog.Entry { key = shortKey, sprite = sprite });

                    if ((i + 1) % 100 == 0)
                        EditorUtility.DisplayProgressBar("Icon Catalog", $"Scanning {i + 1}/{pngs.Length}", (i + 1f) / pngs.Length);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                EditorUtility.ClearProgressBar();
            }

            var catalog = AssetDatabase.LoadAssetAtPath<IconCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<IconCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            catalog.SetEntries(entries);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[IconCatalog] Built {entries.Count} entries from {pngs.Length} files -> {CatalogPath}");
        }

        [MenuItem("Tools/Project Dungeons/Auto-Assign Icons To Assets")]
        public static void AutoAssignIcons()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<IconCatalog>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError("[IconCatalog] Catalog not found. Run 'Rebuild Icon Catalog' first.");
                return;
            }

            var keys = catalog.GetAllKeys();
            int assigned = 0;

            assigned += AssignForType<SkillDefinition>(catalog, keys, skill => SkillTokens(skill), s => $"skill.{s.skillId}");
            assigned += AssignForType<WeaponData>(catalog, keys, item => Tokenize(item.itemName));
            assigned += AssignForType<ArmorData>(catalog, keys, item => Tokenize(item.itemName));
            assigned += AssignForType<ConsumableData>(catalog, keys, item => Tokenize(item.itemName));
            assigned += AssignForType<CharacterData>(catalog, keys, data => CharacterTokens(data), d => $"portrait.{d.characterName.ToLowerInvariant()}");

            // Also materialize explicit alias keys ("skill.basic", all SkillLibrary skills, all Enemy/Hero portraits)
            // directly into IconCatalog.asset so Town & Battle UIs never show text fallbacks.
            var merged = new List<IconCatalog.Entry>(catalog.Entries);
            AddOrUpdateAlias(merged, "skill.basic", ResolveAliasSprite(catalog, keys, "skill.swordattack", "iconset.equip.sword", "sword"));
            foreach (CharacterType ct in new[] { CharacterType.Warrior, CharacterType.Rogue, CharacterType.Mage, CharacterType.Priest })
            {
                foreach (var skill in SkillLibrary.GetClassSkills(ct))
                {
                    if (skill == null) continue;
                    string alias = $"skill.{skill.skillId}";
                    var diskAsset = AssetDatabase.LoadAssetAtPath<SkillDefinition>($"Assets/ScriptableObjects/Skills/{skill.skillId}.asset");
                    Sprite sp = diskAsset != null && diskAsset.icon != null ? diskAsset.icon : ResolveAliasSprite(catalog, keys, SkillTokens(skill).ToArray());
                    AddOrUpdateAlias(merged, alias, sp);
                }
            }
            foreach (var pair in PortraitFallbacks)
            {
                AddOrUpdateAlias(merged, $"portrait.{pair.Key}", ResolveAliasSprite(catalog, keys, pair.Value));
            }
            catalog.SetEntries(merged);
            EditorUtility.SetDirty(catalog);

            AssetDatabase.SaveAssets();
            Debug.Log($"[IconCatalog] Auto-assigned icons to {assigned} assets + aliases -> {merged.Count} catalog entries.");
        }

        private static readonly Dictionary<string, string[]> SkillOverrides = new Dictionary<string, string[]>
        {
            { "war_power_strike", new[] { "skill.swordattack", "sword" } },
            { "war_cleave", new[] { "skill.cleave", "axe" } },
            { "war_shield_bash", new[] { "tech.shieldattack", "shield1.nobg", "iconset.equip.shield" } },
            { "war_whirlwind", new[] { "skill.swords", "tech.swords", "whirl" } },
            { "war_execute", new[] { "skill.execute", "diamond.blade.nobg" } },
            { "war_rend", new[] { "skill.swordmaster", "skill.swordattack", "bleed" } },
            { "rog_throwing_knife", new[] { "throwingdarts.1.nobg", "knifedagger" } },
            { "rog_flurry", new[] { "skill.daggerattack2", "skill.daggerattack", "knifedagger" } },
            { "rog_poison_blade", new[] { "poison.claw.nobg", "tech.poison" } },
            { "rog_venom_mist", new[] { "tech.poison", "poison.claw.nobg", "elixir" } },
            { "rog_backstab", new[] { "assassinskill.01.backstab", "skill.daggerattack", "assassinsdagger" } },
            { "rog_rupture", new[] { "assassinsdagger", "skill.sharpdagger" } },
            { "rog_cripple", new[] { "skill.sharpdagger", "throwingdarts.1.nobg", "dagger" } },
            { "mag_oil_flask", new[] { "oliveoil", "potion", "fireball" } },
        };

        private static readonly Dictionary<string, string[]> PortraitFallbacks = new Dictionary<string, string[]>
        {
            { "rogue", new[] { "assassin.nb", "iconset.role.assassin" } },
            { "priest", new[] { "magicians.apprentice.nb", "iconset.role.priest" } },
            { "mage", new[] { "elfmage.nb", "frostmage.nb", "iconset.role.wizard" } },
            { "warrior", new[] { "boldwarrior.nb", "warrior.nb", "iconset.role.warrior" } },
            { "dire bear", new[] { "animals.01.nobg", "animals.02.nobg", "creatures.01.nobg" } },
            { "skeleton warrior", new[] { "undead.01.nobg", "undead.02.nobg" } },
            { "skeleton rogue", new[] { "undead.02.nobg", "undead.01.nobg" } },
            { "skeleton archer", new[] { "undead.03.nobg", "undead.04.nobg" } },
            { "skeleton mage", new[] { "undead.04.nobg", "undead.03.nobg" } },
        };

        private static Sprite ResolveAliasSprite(IconCatalog catalog, List<string> keys, params string[] preferredKeysOrTokens)
        {
            foreach (var candidate in preferredKeysOrTokens)
            {
                var exact = catalog.Get(candidate);
                if (exact != null) return exact;
            }
            string best = FindBestKey(keys, new List<string>(preferredKeysOrTokens));
            return best != null ? catalog.Get(best) : null;
        }

        private static void AddOrUpdateAlias(List<IconCatalog.Entry> entries, string alias, Sprite sprite)
        {
            if (sprite == null || string.IsNullOrEmpty(alias)) return;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].key == alias)
                {
                    entries[i].sprite = sprite;
                    return;
                }
            }
            entries.Add(new IconCatalog.Entry { key = alias, sprite = sprite });
        }

        /// <summary>All icon roots resolved by name (missing folders are warned and skipped).</summary>
        private static List<string> ResolveRoots()
        {
            var roots = new List<string>();
            foreach (var name in RootNames)
            {
                var root = ResolveRoot(name);
                if (root == null)
                {
                    Debug.LogWarning($"[IconCatalog] Folder '{name}' not found under Assets — skipping.");
                    continue;
                }
                roots.Add(root);
            }
            return roots;
        }

        #region Key Building

        internal static string BuildFullKey(string assetPath)
        {
            foreach (var root in ResolveRoots())
            {
                if (assetPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                {
                    string relative = assetPath.Substring(root.Length).TrimStart('/');
                    // drop the file extension (keeps the directory path)
                    int lastDot = relative.LastIndexOf('.');
                    if (lastDot > 0)
                        relative = relative.Substring(0, lastDot);
                    return Sanitize(relative);
                }
            }
            return Sanitize(Path.GetFileNameWithoutExtension(assetPath));
        }

        internal static string BuildShortKey(string assetPath)
        {
            return Sanitize(Path.GetFileNameWithoutExtension(assetPath));
        }

        /// <summary>Lowercases and maps non-alphanumeric characters to dots (collapsed).</summary>
        internal static string Sanitize(string value)
        {
            var chars = new System.Text.StringBuilder(value.Length);
            bool lastWasDot = false;
            foreach (char c in value)
            {
                if (char.IsLetterOrDigit(c))
                {
                    chars.Append(char.ToLowerInvariant(c));
                    lastWasDot = false;
                }
                else if (!lastWasDot)
                {
                    chars.Append('.');
                    lastWasDot = true;
                }
            }
            string result = chars.ToString().Trim('.');
            return result;
        }

        #endregion

        #region Auto-Assign

        private static int AssignForType<T>(IconCatalog catalog, List<string> keys, Func<T, List<string>> tokenProvider, Func<T, string> overrideAliasProvider = null) where T : UnityEngine.Object
        {
            int assigned = 0;
            foreach (var guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<T>(path);
                if (asset == null) continue;

                var serialized = new SerializedObject(asset);
                var iconProp = serialized.FindProperty("icon") ?? serialized.FindProperty("characterIcon");
                if (iconProp == null) continue;
                if (iconProp.objectReferenceValue != null && overrideAliasProvider == null) continue;

                Sprite sprite = null;
                if (asset is SkillDefinition skill && SkillOverrides.TryGetValue(skill.skillId, out var skillPrefs))
                    sprite = ResolveAliasSprite(catalog, keys, skillPrefs);
                else if (asset is CharacterData cd && PortraitFallbacks.TryGetValue(cd.characterName.ToLowerInvariant(), out var portPrefs))
                    sprite = ResolveAliasSprite(catalog, keys, portPrefs);

                if (sprite == null && iconProp.objectReferenceValue == null)
                {
                    var tokens = tokenProvider(asset);
                    string bestKey = FindBestKey(keys, tokens);
                    if (bestKey != null) sprite = catalog.Get(bestKey);
                }

                if (sprite == null || iconProp.objectReferenceValue == sprite) continue;

                iconProp.objectReferenceValue = sprite;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                assigned++;
            }
            return assigned;
        }

        private static List<string> CharacterTokens(CharacterData data)
        {
            if (data != null && PortraitFallbacks.TryGetValue(data.characterName.ToLowerInvariant(), out var prefs))
                return new List<string>(prefs);
            return Tokenize(data != null ? data.characterName : "");
        }

        private static List<string> SkillTokens(SkillDefinition skill)
        {
            if (skill != null && SkillOverrides.TryGetValue(skill.skillId, out var prefs))
                return new List<string>(prefs);

            var tokens = Tokenize(skill.skillName);
            switch (skill.element)
            {
                case SkillElement.Fire: tokens.AddRange(new[] { "fire", "flame", "burn", "ember", "blast" }); break;
                case SkillElement.Water: tokens.AddRange(new[] { "water", "wave", "tide", "ice", "frost", "snow", "blizzard" }); break;
                case SkillElement.Air: tokens.AddRange(new[] { "lightning", "thunder", "storm", "electric", "spark" }); break;
                case SkillElement.Earth: tokens.AddRange(new[] { "earth", "rock", "stone", "quake", "boulder" }); break;
                case SkillElement.Poison: tokens.AddRange(new[] { "poison", "venom", "toxic", "plague" }); break;
                case SkillElement.Holy: tokens.AddRange(new[] { "holy", "heal", "light", "bless", "divine", "prayer" }); break;
                case SkillElement.Shadow: tokens.AddRange(new[] { "shadow", "dark", "stealth", "assassin", "night" }); break;
                default: tokens.AddRange(new[] { "sword", "dagger", "blade", "attack", "cleave", "shield" }); break;
            }
            return tokens;
        }

        private static List<string> Tokenize(string name)
        {
            var tokens = new List<string>();
            if (string.IsNullOrEmpty(name)) return tokens;
            foreach (var word in name.Split(new[] { ' ', '_', '-', '.' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (word.Length >= 3)
                    tokens.Add(word.ToLowerInvariant());
            }
            return tokens;
        }

        /// <summary>
        /// Scores every key against the tokens: each matching token adds 10
        /// (longer tokens weigh more). Clean "nobg" variants are preferred,
        /// background variants are penalized. Returns the best key or null.
        /// </summary>
        internal static string FindBestKey(List<string> keys, List<string> tokens)
        {
            if (keys == null || tokens == null || tokens.Count == 0) return null;

            string best = null;
            int bestScore = 0;

            foreach (var key in keys)
            {
                int score = 0;
                foreach (var token in tokens)
                {
                    if (key.Contains(token))
                        score += Mathf.Min(20, 4 + token.Length);
                }
                if (score == 0) continue;

                if (key.Contains("nobg")) score += 2;
                if (key.Contains("withbackground") || key.Contains("standart")) score -= 3;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = key;
                }
            }

            return best;
        }

        #endregion

        private static string[] Concat(string[] a, string[] b)
        {
            var result = new string[a.Length + b.Length];
            Array.Copy(a, 0, result, 0, a.Length);
            Array.Copy(b, 0, result, a.Length, b.Length);
            return result;
        }
    }
}
