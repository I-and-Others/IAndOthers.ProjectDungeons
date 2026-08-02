using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Semantic icon lookup: maps keys like "skillsicons.bonus.skill1_nobg.big_fire_arrow_nobg"
    /// (and short aliases like "big_fire_arrow_nobg") to Sprite assets from the
    /// 6000FantasyIcons and GUI_Parts packs. Built by the editor tool
    /// IconCatalogBuilder (Tools &gt; Project Dungeons &gt; Rebuild Icon Catalog).
    /// Loaded from Resources so it works at runtime and via the OneJS bridge.
    /// </summary>
    [CreateAssetMenu(fileName = "IconCatalog", menuName = "Game/Icon Catalog")]
    public class IconCatalog : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string key;
            public Sprite sprite;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        private Dictionary<string, Sprite> lookup;
        private Dictionary<string, Sprite> shortNameLookup;
        private bool lookupDirty = true;

        private static IconCatalog instance;

        /// <summary>Loads the catalog from Resources (cached).</summary>
        public static IconCatalog Instance
        {
            get
            {
                if (instance == null)
                    instance = Resources.Load<IconCatalog>("IconCatalog");
                return instance;
            }
        }

        public IReadOnlyList<Entry> Entries => entries;

        public void SetEntries(List<Entry> newEntries)
        {
            entries = newEntries;
            lookupDirty = true;
        }

        /// <summary>
        /// Resolves a sprite by key. Supports full keys ("weaponicons.vol1.sword_01")
        /// and short aliases ("sword_01"). Returns null when unknown.
        /// </summary>
        public Sprite Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            EnsureLookup();

            if (lookup.TryGetValue(key, out var sprite)) return sprite;
            if (!key.Contains(".") && shortNameLookup.TryGetValue(key, out sprite)) return sprite;
            return null;
        }

        public bool TryGet(string key, out Sprite sprite)
        {
            sprite = Get(key);
            return sprite != null;
        }

        /// <summary>All keys containing the substring (sorted, capped), for editor tooling.</summary>
        public List<string> FindKeys(string substring, int cap = 50)
        {
            var results = new List<string>();
            if (string.IsNullOrEmpty(substring)) return results;

            string needle = substring.ToLowerInvariant();
            EnsureLookup();
            foreach (var key in lookup.Keys)
            {
                if (key.Contains(needle))
                {
                    results.Add(key);
                    if (results.Count >= cap) break;
                }
            }
            results.Sort();
            return results;
        }

        /// <summary>Every unique key in the catalog (editor tooling / auto-assign).</summary>
        public List<string> GetAllKeys()
        {
            EnsureLookup();
            return new List<string>(lookup.Keys);
        }

        private void EnsureLookup()
        {
            if (!lookupDirty && lookup != null) return;

            lookup = new Dictionary<string, Sprite>();
            shortNameLookup = new Dictionary<string, Sprite>();

            foreach (var entry in entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.key) || entry.sprite == null) continue;
                if (!lookup.ContainsKey(entry.key))
                    lookup[entry.key] = entry.sprite;

                // Short alias: last path segment, e.g. "weaponicons.vol1.sword_01" -> "sword_01"
                int lastDot = entry.key.LastIndexOf('.');
                string shortName = lastDot >= 0 ? entry.key.Substring(lastDot + 1) : entry.key;
                if (!string.IsNullOrEmpty(shortName) && !shortNameLookup.ContainsKey(shortName))
                    shortNameLookup[shortName] = entry.sprite;
            }

            lookupDirty = false;
        }

        private void OnValidate()
        {
            lookupDirty = true;
        }
    }
}
