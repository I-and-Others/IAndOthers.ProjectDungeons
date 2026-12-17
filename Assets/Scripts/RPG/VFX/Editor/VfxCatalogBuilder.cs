using System;
using System.Collections.Generic;
using System.IO;
using ProjectDungeons.RPG;
using UnityEditor;
using UnityEngine;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>
    /// Builds the VFX catalog from the PixPlays asset pack:
    ///   - element keys (fire/water/air/earth/ice/poison/heal/shadow/explosion)
    ///   - per-skill keys for every SkillLibrary skill:
    ///       skill.&lt;id&gt;.cast       (cast effect at the caster)
    ///       skill.&lt;id&gt;.projectile (travelling projectile)
    ///       skill.&lt;id&gt;.hit         (impact effect at the target)
    ///   - marker keys (marker.move / marker.attack / marker.target / marker.range)
    /// Per-skill lookups fall back to element entries, so nothing is ever empty.
    /// Written to Assets/Resources/VfxCatalog.asset.
    /// </summary>
    public static class VfxCatalogBuilder
    {
        public const string CatalogPath = "Assets/Resources/VfxCatalog.asset";
        private const string PixPlaysRoot = "Assets/AssetPacks/PixPlays";
        private const string HovlMarkersRoot = "Assets/AssetPacks/Hovl Studio/Map track markers VFX/Prefabs";

        private static List<(string path, string name)> prefabs;

        [MenuItem("Tools/Project Dungeons/Rebuild VFX Catalog")]
        public static void RebuildVfxCatalog()
        {
            LoadPrefabList();
            var entries = new List<VfxCatalog.Entry>();

            // --- Element keys (existing behavior) ---
            var elementKeys = new Dictionary<string, GameObject>();
            var seen = new HashSet<string>();
            foreach (var (path, name) in prefabs)
            {
                string key = MatchKey(name);
                if (key == null || seen.Contains(path)) continue;
                seen.Add(path);

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;

                // Prefer URP over Built-In, and AoE/blast prefabs for area keys
                if (elementKeys.TryGetValue(key, out var existing))
                {
                    string existingPath = AssetDatabase.GetAssetPath(existing);
                    bool curUrp = path.Contains("Version_URP");
                    bool prevUrp = existingPath.Contains("Version_URP");
                    if ((curUrp && !prevUrp) || (curUrp == prevUrp && (path.Contains("AOE") || path.Contains("Blast"))))
                        elementKeys[key] = prefab;
                }
                else
                {
                    elementKeys[key] = prefab;
                }
            }

            // Fallbacks for elements without natural prefabs (100% URP, punchy hits/blasts — no full-screen Aura swirls)
            EnsureFallback(elementKeys, "heal", "Assets/AssetPacks/PixPlays/ElementalBlastVFX/WaterBlast/Version_URP/WaterBlast.prefab");
            EnsureFallback(elementKeys, "explosion", "Assets/AssetPacks/PixPlays/ElementalProjectiles/Fireball/Version_URP/FireballHit/FireballHit.prefab");
            EnsureFallback(elementKeys, "poison", "Assets/AssetPacks/PixPlays/ElementalBlastVFX/EarthBlast/Version_URP/EarthBlast.prefab");
            EnsureFallback(elementKeys, "ice", "Assets/AssetPacks/PixPlays/ElementalAOE/WaterAOE/Version_URP/WaterAoeVFX.prefab");
            EnsureFallback(elementKeys, "shadow", "Assets/AssetPacks/PixPlays/ElementalBlastVFX/WindBlast/Version_URP/WindBlast.prefab");

            foreach (var kvp in elementKeys)
                entries.Add(new VfxCatalog.Entry { key = kvp.Key, prefab = kvp.Value });

            // --- Per-skill keys ---
            var allSkills = new List<SkillDefinition>();
            allSkills.AddRange(SkillLibrary.GetClassSkills(CharacterType.Warrior));
            allSkills.AddRange(SkillLibrary.GetClassSkills(CharacterType.Rogue));
            allSkills.AddRange(SkillLibrary.GetClassSkills(CharacterType.Mage));
            allSkills.AddRange(SkillLibrary.GetClassSkills(CharacterType.Priest));

            var defaultFallback = elementKeys.TryGetValue("explosion", out var expPrefab) ? expPrefab : null;

            foreach (var skill in allSkills)
            {
                if (skill == null) continue;
                string element = ElementKey(skill);
                var elementPrefab = (elementKeys.TryGetValue(element, out var ep) ? ep : null) ?? defaultFallback;

                bool isAoe = skill.aoeRadius > 0;
                var cast = FindBest(ElementTokens(skill), new[] { "cast" });
                var projectile = FindBest(ElementTokens(skill), new[] { "projectile" });
                var hit = FindBest(ElementTokens(skill), isAoe ? new[] { "aoe" } : new[] { "hit", "impact" });

                entries.Add(new VfxCatalog.Entry { key = $"skill.{skill.skillId}.cast", prefab = cast ?? elementPrefab });
                entries.Add(new VfxCatalog.Entry { key = $"skill.{skill.skillId}.projectile", prefab = projectile ?? (isAoe ? null : elementPrefab) });
                entries.Add(new VfxCatalog.Entry { key = $"skill.{skill.skillId}.hit", prefab = hit ?? elementPrefab });
            }

            // --- Marker keys (Hovl Map track markers) ---
            AddMarker(entries, "marker.move", "Zone");
            AddMarker(entries, "marker.attack", "Danger zone");
            AddMarker(entries, "marker.target", "Pointer");
            AddMarker(entries, "marker.range", "Circle");

            var catalog = AssetDatabase.LoadAssetAtPath<VfxCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<VfxCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.SetEntries(entries);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[VfxCatalog] Built {entries.Count} entries -> {CatalogPath}");
        }

        #region Helpers

        private static void LoadPrefabList()
        {
            prefabs = new List<(string, string)>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PixPlaysRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (name.Contains("mesh") || name.Contains("material")) continue;
                // Exclude looping Aura prefabs (too noisy/large for one-shot combat casts/hits)
                if (path.Contains("ElementalAuras")) continue;
                prefabs.Add((path, name));
            }
            // Prioritize URP prefabs over Built-In
            prefabs.Sort((a, b) =>
            {
                int aScore = a.path.Contains("Version_URP") ? 0 : 1;
                int bScore = b.path.Contains("Version_URP") ? 0 : 1;
                return aScore.CompareTo(bScore);
            });
        }

        private static void AddMarker(List<VfxCatalog.Entry> entries, string key, string nameToken)
        {
            foreach (var (path, name) in prefabs)
            {
                if (path.StartsWith(HovlMarkersRoot) && name.Contains(nameToken.ToLowerInvariant()))
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab != null)
                    {
                        entries.Add(new VfxCatalog.Entry { key = key, prefab = prefab });
                        return;
                    }
                }
            }
            // Fallback: try the marker root directly
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { HovlMarkersRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (name.Contains(nameToken.ToLowerInvariant()))
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab != null)
                    {
                        entries.Add(new VfxCatalog.Entry { key = key, prefab = prefab });
                        return;
                    }
                }
            }
        }

        private static void EnsureFallback(Dictionary<string, GameObject> keys, string key, string path)
        {
            if (keys.ContainsKey(key)) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null) keys[key] = prefab;
        }

        private static string MatchKey(string name)
        {
            if (Contains(name, "fire") || Contains(name, "flame") || Contains(name, "ember")) return "fire";
            if (Contains(name, "water") || Contains(name, "wave") || Contains(name, "tide")) return "water";
            if (Contains(name, "wind") || Contains(name, "storm") || Contains(name, "lightning") || Contains(name, "electric")) return "air";
            if (Contains(name, "earth") || Contains(name, "rock") || Contains(name, "stone") || Contains(name, "slam")) return "earth";
            if (Contains(name, "ice") || Contains(name, "frost") || Contains(name, "snow")) return "ice";
            if (Contains(name, "poison") || Contains(name, "toxic") || Contains(name, "venom") || Contains(name, "acid")) return "poison";
            if (Contains(name, "holy") || Contains(name, "heal") || Contains(name, "light")) return "heal";
            if (Contains(name, "dark") || Contains(name, "shadow")) return "shadow";
            if (Contains(name, "blast") || Contains(name, "explosion") || Contains(name, "impact") || Contains(name, "hit")) return "explosion";
            return null;
        }

        private static string ElementKey(SkillDefinition skill)
        {
            switch (skill.element)
            {
                case SkillElement.Fire: return "fire";
                case SkillElement.Water: return "water";
                case SkillElement.Air: return "air";
                case SkillElement.Earth: return "earth";
                case SkillElement.Poison: return "poison";
                case SkillElement.Holy: return skill.powerType == SkillPowerType.Heal ? "heal" : "heal";
                case SkillElement.Shadow: return "shadow";
                default: return "explosion";
            }
        }

        private static string[] ElementTokens(SkillDefinition skill)
        {
            switch (skill.element)
            {
                case SkillElement.Fire: return new[] { "fire", "flame", "ember" };
                case SkillElement.Water: return new[] { "water", "wave", "tide" };
                case SkillElement.Air: return new[] { "lightning", "wind", "storm", "electric" };
                case SkillElement.Earth: return new[] { "earth", "stone", "rock" };
                case SkillElement.Poison: return new[] { "poison", "toxic", "acid", "venom" };
                case SkillElement.Holy: return new[] { "heal", "holy", "light" };
                case SkillElement.Shadow: return new[] { "dark", "shadow" };
                default: return new[] { "blast", "impact", "hit" };
            }
        }

        /// <summary>Finds a prefab whose name contains the element token AND all extra tokens; prefers AoE/blast for AoE roles.</summary>
        private static GameObject FindBest(string[] elementTokens, string[] extraTokens)
        {
            GameObject best = null;
            int bestScore = -1;
            foreach (var (path, name) in prefabs)
            {
                bool hasElement = false;
                foreach (var token in elementTokens)
                {
                    if (name.Contains(token)) { hasElement = true; break; }
                }
                if (!hasElement) continue;

                bool hasExtra = true;
                foreach (var token in extraTokens)
                {
                    if (!name.Contains(token)) { hasExtra = false; break; }
                }
                if (!hasExtra) continue;

                int score = 0;
                if (path.Contains("Version_URP")) score += 50;
                if (name.Contains("projectile")) score += 2;
                if (name.Contains("cast")) score += 1;
                if (name.Contains("aoe") || name.Contains("blast")) score += 1;
                if (name.Contains("hit") || name.Contains("impact")) score += 2;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
            }
            return best;
        }

        private static bool Contains(string name, string token)
        {
            return name.Contains(token, StringComparison.OrdinalIgnoreCase);
        }

        #endregion
    }
}
