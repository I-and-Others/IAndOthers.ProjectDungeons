using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Data-driven VFX lookup: maps element keys ("fire", "water", "air",
    /// "earth", "heal", "explosion", "poison", "ice") to PixPlays prefabs.
    /// Built by the editor tool (VfxCatalogBuilder, part of Setup All Assets)
    /// and loaded from Resources at runtime. Swap prefabs here if the
    /// built-in-RP materials need URP conversion.
    /// </summary>
    [CreateAssetMenu(fileName = "VfxCatalog", menuName = "Game/VFX Catalog")]
    public class VfxCatalog : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string key;
            public GameObject prefab;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        private Dictionary<string, GameObject> lookup;
        private bool lookupDirty = true;

        private static VfxCatalog instance;

        public static VfxCatalog Instance
        {
            get
            {
                if (instance == null)
                    instance = Resources.Load<VfxCatalog>("VfxCatalog");
                return instance;
            }
        }

        public IReadOnlyList<Entry> Entries => entries;

        public void SetEntries(List<Entry> newEntries)
        {
            entries = newEntries;
            lookupDirty = true;
        }

        public GameObject Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (lookupDirty || lookup == null)
            {
                lookup = new Dictionary<string, GameObject>();
                foreach (var entry in entries)
                {
                    if (entry != null && !string.IsNullOrEmpty(entry.key) && entry.prefab != null)
                        lookup[entry.key] = entry.prefab;
                }
                lookupDirty = false;
            }
            return lookup.TryGetValue(key, out var prefab) ? prefab : null;
        }

        private void OnValidate()
        {
            lookupDirty = true;
        }
    }
}
