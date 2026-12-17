using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Renders clean, subtle procedural 3D hex outline rings for movement range,
    /// attack range, AoE blast radius, and hovered hexes (replacing noisy VFX discs).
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

        private const int MaxRangeMarkers = 80;
        private const int MaxAoeMarkers = 19;

        private readonly List<LineRenderer> pool = new List<LineRenderer>();
        private readonly List<LineRenderer> activeRange = new List<LineRenderer>();
        private readonly List<LineRenderer> activeAoe = new List<LineRenderer>();
        private LineRenderer hoverRing;
        private Material lineMaterial;

        private static readonly Color MoveColor = new Color(0.18f, 0.78f, 0.96f, 0.44f);
        private static readonly Color AttackColor = new Color(0.98f, 0.36f, 0.16f, 0.78f);
        private static readonly Color AoeColor = new Color(1.0f, 0.62f, 0.12f, 0.90f);
        private static readonly Color HoverColor = new Color(1.0f, 0.88f, 0.32f, 0.92f);

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
        }

        private Material GetLineMaterial()
        {
            if (lineMaterial != null) return lineMaterial;
            // Sprites/Default natively multiplies vertex startColor/endColor with alpha in URP
            Shader shader = Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            lineMaterial = new Material(shader);
            lineMaterial.renderQueue = 3010;
            return lineMaterial;
        }

        public void ShowMove(IEnumerable<HexCell> cells)
        {
            ShowList(cells, activeRange, MoveColor, radius: 1.01f, width: 0.036f, yOffset: 0.045f, maxCount: MaxRangeMarkers);
        }

        public void ShowAttack(IEnumerable<HexCell> cells)
        {
            ShowList(cells, activeRange, AttackColor, radius: 1.03f, width: 0.048f, yOffset: 0.055f, maxCount: MaxRangeMarkers);
        }

        public void ShowTarget(HexCell cell)
        {
            Clear();
            if (cell != null) ShowHover(cell);
        }

        public void ShowHover(HexCell cell)
        {
            if (cell == null)
            {
                ClearHover();
                return;
            }
            if (hoverRing == null) hoverRing = CreateHexRing("HexHoverRing");
            PositionHexRing(hoverRing, cell.SurfaceWorldPosition + Vector3.up * 0.07f, HoverColor, 1.06f, 0.075f);
            hoverRing.gameObject.SetActive(true);
        }

        public void ClearHover()
        {
            ClearAoePreview();
            if (hoverRing != null) hoverRing.gameObject.SetActive(false);
        }

        public void ShowAoePreview(IEnumerable<HexCell> cells)
        {
            ShowList(cells, activeAoe, AoeColor, radius: 0.96f, width: 0.07f, yOffset: 0.065f, maxCount: MaxAoeMarkers);
        }

        public void ClearAoePreview()
        {
            RecycleList(activeAoe);
        }

        public void Clear()
        {
            RecycleList(activeRange);
            ClearHover();
        }

        private void ShowList(IEnumerable<HexCell> cells, List<LineRenderer> targetList, Color color, float radius, float width, float yOffset, int maxCount)
        {
            RecycleList(targetList);
            if (cells == null) return;

            int count = 0;
            foreach (var cell in cells)
            {
                if (cell == null || count >= maxCount) break;
                var lr = GetPooledRing();
                PositionHexRing(lr, cell.SurfaceWorldPosition + Vector3.up * yOffset, color, radius, width);
                lr.gameObject.SetActive(true);
                targetList.Add(lr);
                count++;
            }
        }

        private void RecycleList(List<LineRenderer> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var lr = list[i];
                if (lr == null) continue;
                lr.gameObject.SetActive(false);
                pool.Add(lr);
            }
            list.Clear();
        }

        private LineRenderer GetPooledRing()
        {
            while (pool.Count > 0)
            {
                var lr = pool[pool.Count - 1];
                pool.RemoveAt(pool.Count - 1);
                if (lr != null) return lr;
            }
            return CreateHexRing("HexRangeRing");
        }

        private LineRenderer CreateHexRing(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 6;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = GetLineMaterial();
            return lr;
        }

        private static void PositionHexRing(LineRenderer lr, Vector3 center, Color color, float radius, float width)
        {
            lr.transform.position = center;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.startColor = color;
            lr.endColor = color;

            // Pointy-top hex corners matching AxialToWorldPosition (flat width = sqrt(3) * radius)
            for (int i = 0; i < 6; i++)
            {
                float angle = (60f * i - 30f) * Mathf.Deg2Rad;
                lr.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
            }
        }
    }
}
