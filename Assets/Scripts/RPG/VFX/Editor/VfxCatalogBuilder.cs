using System;
using System.Collections.Generic;
using System.IO;
using ProjectDungeons.RPG;
using UnityEditor;
using UnityEngine;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>
    /// Builds the VFX catalog from the PixPlays asset pack: scans ElementalAOE/
    /// Blast/Projectiles prefabs and maps them to element keys by name matching.
    /// Written to Assets/Resources/VfxCatalog.asset so it loads at runtime.
    /// </summary>
    public static class VfxCatalogBuilder
    {
        public const string CatalogPath = "Assets/Resources/VfxCatalog.asset";
        private const string PixPlaysRoot = "Assets/AssetPacks/PixPlays";

        [MenuItem("Tools/Project Dungeons/Rebuild VFX Catalog")]
        public static void RebuildVfxCatalog()
        {
            var keys = new Dictionary<string, GameObject>();
            var seen = new HashSet<string>();

            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PixPlaysRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (name.Contains("mesh") || name.Contains("material")) continue;

                string key = MatchKey(name);
                if (key == null || seen.Contains(path)) continue;
                seen.Add(path);

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;

                // Prefer AoE/blast prefabs for area keys, projectiles otherwise
                if (keys.TryGetValue(key, out var existing))
                {
                    if (path.Contains("AOE") || path.Contains("Blast"))
                        keys[key] = prefab;
                }
                else
                {
                    keys[key] = prefab;
                }
            }

            var entries = new List<VfxCatalog.Entry>();
            foreach (var kvp in keys)
                entries.Add(new VfxCatalog.Entry { key = kvp.Key, prefab = kvp.Value });

            // No holy/light prefabs exist in the pack — a gentle water aura reads as healing.
            if (!keys.ContainsKey("heal"))
            {
                var aura = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/AssetPacks/PixPlays/ElementalAuras/WaterAura/Version_BuiltIn/WaterAura.prefab");
                if (aura != null)
                    entries.Add(new VfxCatalog.Entry { key = "heal", prefab = aura });
            }

            // Explicit explosion/impact prefab for oil blasts and basic attacks.
            if (!keys.ContainsKey("explosion"))
            {
                var impact = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/AssetPacks/PixPlays/ElementalProjectiles/Fireball/Version_BuiltIn/FireballHit/FireballHit.prefab");
                if (impact != null)
                    entries.Add(new VfxCatalog.Entry { key = "explosion", prefab = impact });
            }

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

        private static bool Contains(string name, string token)
        {
            return name.Contains(token, StringComparison.OrdinalIgnoreCase);
        }
    }
}
