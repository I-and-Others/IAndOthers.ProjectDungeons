using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Maps WFC tile kinds and props to baked URP prefabs so WorldGenerator
    /// can build multi-elevation KayKit hex maps in runtime and WebGL builds
    /// without Editor dependencies.
    /// </summary>
    [CreateAssetMenu(fileName = "HexTileCatalog", menuName = "Game/Hex Tile Catalog")]
    public class HexTileCatalog : ScriptableObject
    {
        [Serializable]
        public class TileEntry
        {
            public WfcTileKind kind;
            public GameObject prefab;
        }

        [Serializable]
        public class PropEntry
        {
            public WfcPropKind kind;
            public GameObject prefab;
        }

        [SerializeField] private List<TileEntry> tiles = new List<TileEntry>();
        [SerializeField] private List<PropEntry> props = new List<PropEntry>();

        private Dictionary<WfcTileKind, GameObject> tileLookup;
        private Dictionary<WfcPropKind, GameObject> propLookup;
        private static HexTileCatalog instance;

        public static HexTileCatalog Instance
        {
            get
            {
                if (instance == null)
                    instance = Resources.Load<HexTileCatalog>("HexTileCatalog");
                return instance;
            }
        }

        public void SetEntries(List<TileEntry> newTiles, List<PropEntry> newProps)
        {
            tiles = newTiles;
            props = newProps;
            tileLookup = null;
            propLookup = null;
        }

        public GameObject GetTile(WfcTileKind kind)
        {
            if (tileLookup == null)
            {
                tileLookup = new Dictionary<WfcTileKind, GameObject>();
                foreach (var t in tiles)
                    if (t != null && t.prefab != null) tileLookup[t.kind] = t.prefab;
            }
            return tileLookup.TryGetValue(kind, out var prefab) ? prefab : null;
        }

        public GameObject GetProp(WfcPropKind kind)
        {
            if (propLookup == null)
            {
                propLookup = new Dictionary<WfcPropKind, GameObject>();
                foreach (var p in props)
                    if (p != null && p.prefab != null) propLookup[p.kind] = p.prefab;
            }
            return propLookup.TryGetValue(kind, out var prefab) ? prefab : null;
        }

        private void OnValidate()
        {
            tileLookup = null;
            propLookup = null;
        }
    }
}
