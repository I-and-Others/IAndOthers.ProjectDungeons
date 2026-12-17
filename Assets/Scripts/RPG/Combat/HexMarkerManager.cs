using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Pooled hex-range markers using the Hovl "Map track markers VFX" prefabs
    /// from the VFX catalog: blue Zone markers for movement range, red Danger
    /// zone markers for attack range, Pointer markers for the target hex.
    /// </summary>
    public class HexMarkerManager : MonoBehaviour
    {
        private static HexMarkerManager instance;

        public static HexMarkerManager Instance
        {
            get
            {
                if (instance == null && Application.isPlaying)
                {
                    var go = new GameObject("HexMarkerManager");
                    instance = go.AddComponent<HexMarkerManager>();
                }
                return instance;
            }
        }

        private const int MaxMarkers = 24;

        private readonly Dictionary<GameObject, List<GameObject>> free = new Dictionary<GameObject, List<GameObject>>();
        private readonly List<(GameObject marker, GameObject prefab)> active = new List<(GameObject, GameObject)>();

        private GameObject movePrefab;
        private GameObject attackPrefab;
        private GameObject targetPrefab;
        private GameObject hoverMarker;
        private readonly List<(GameObject marker, GameObject prefab)> aoeMarkers = new List<(GameObject, GameObject)>();

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
        }

        private void ResolvePrefabs()
        {
            if (movePrefab != null) return;
            var catalog = VfxCatalog.Instance;
            if (catalog == null) return;

            // Small circle markers for movement range (the big Zone markers overlap)
            movePrefab = catalog.Get("marker.range") ?? catalog.Get("marker.move");
            attackPrefab = catalog.Get("marker.attack") ?? catalog.Get("marker.range");
            targetPrefab = catalog.Get("marker.target") ?? catalog.Get("marker.range");
        }

        public void ShowMove(IEnumerable<HexCell> cells)
        {
            Show(cells, movePrefab);
        }

        public void ShowAttack(IEnumerable<HexCell> cells)
        {
            Show(cells, attackPrefab);
        }

        public void ShowTarget(HexCell cell)
        {
            Clear();
            if (cell == null) return;
            Show(new[] { cell }, targetPrefab);
        }

        /// <summary>Pointer marker that follows the mouse over hexes.</summary>
        public void ShowHover(HexCell cell)
        {
            ResolvePrefabs();
            if (targetPrefab == null) return;

            if (hoverMarker == null)
            {
                hoverMarker = GetFromPool(targetPrefab);
            }
            hoverMarker.SetActive(true);
            hoverMarker.transform.position = cell != null
                ? cell.SurfaceWorldPosition + Vector3.up * 0.18f
                : hoverMarker.transform.position;
        }

        public void ClearHover()
        {
            ClearAoePreview();
            if (hoverMarker == null) return;
            hoverMarker.SetActive(false);
            if (!free.TryGetValue(targetPrefab, out var list))
            {
                list = new List<GameObject>();
                free[targetPrefab] = list;
            }
            list.Add(hoverMarker);
            hoverMarker = null;
        }

        public void ShowAoePreview(IEnumerable<HexCell> cells)
        {
            ClearAoePreview();
            ResolvePrefabs();
            var prefab = attackPrefab ?? targetPrefab;
            if (prefab == null || cells == null) return;

            int count = 0;
            foreach (var cell in cells)
            {
                if (cell == null || count >= 19) break;
                var m = GetFromPool(prefab);
                m.transform.position = cell.SurfaceWorldPosition + Vector3.up * 0.22f;
                m.SetActive(true);
                aoeMarkers.Add((m, prefab));
                count++;
            }
        }

        public void ClearAoePreview()
        {
            foreach (var (marker, prefab) in aoeMarkers)
            {
                if (marker == null) continue;
                marker.SetActive(false);
                if (!free.TryGetValue(prefab, out var list))
                {
                    list = new List<GameObject>();
                    free[prefab] = list;
                }
                list.Add(marker);
            }
            aoeMarkers.Clear();
        }

        private void Show(IEnumerable<HexCell> cells, GameObject prefab)
        {
            Clear();
            ResolvePrefabs();
            if (prefab == null) return;

            int placed = 0;
            foreach (var cell in cells)
            {
                if (cell == null || placed >= MaxMarkers) break;

                var marker = GetFromPool(prefab);
                marker.transform.position = cell.SurfaceWorldPosition + Vector3.up * 0.12f;
                marker.SetActive(true);
                active.Add((marker, prefab));
                placed++;
            }
        }

        public void Clear()
        {
            foreach (var (marker, prefab) in active)
            {
                if (marker == null) continue;
                marker.SetActive(false);
                if (!free.TryGetValue(prefab, out var list))
                {
                    list = new List<GameObject>();
                    free[prefab] = list;
                }
                list.Add(marker);
            }
            active.Clear();
            ClearHover();
        }

        private GameObject GetFromPool(GameObject prefab)
        {
            if (free.TryGetValue(prefab, out var list) && list.Count > 0)
            {
                var marker = list[list.Count - 1];
                list.RemoveAt(list.Count - 1);
                return marker;
            }
            var go = Instantiate(prefab);
            go.name = prefab.name + " (marker)";
            return go;
        }
    }
}
