using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Renders clean, crisp procedural 3D hex outline rings and translucent AoE / combo
    /// preview fills for movement range, attack range, AoE blast radius, elemental
    /// reaction warnings, and hovered hexes.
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

        private const int MaxRangeMarkers = 120;
        private const int MaxAoeMarkers = 37;

        private readonly List<LineRenderer> pool = new List<LineRenderer>();
        private readonly List<LineRenderer> activeRange = new List<LineRenderer>();
        private readonly List<LineRenderer> activeAoe = new List<LineRenderer>();
        private readonly List<GameObject> fillPool = new List<GameObject>();
        private readonly List<GameObject> activeFills = new List<GameObject>();
        private LineRenderer hoverRing;
        private Material lineMaterial;
        private Material aoeFillMat;
        private Material comboFillMat;
        private Mesh hexFillMesh;

        private static readonly Color MoveColor = new Color(0.24f, 0.84f, 0.96f, 0.48f);
        private static readonly Color AttackColor = new Color(0.98f, 0.34f, 0.18f, 0.80f);
        private static readonly Color AoeColor = new Color(1.0f, 0.58f, 0.12f, 0.92f);
        private static readonly Color ComboColor = new Color(1.0f, 0.24f, 0.82f, 0.96f);
        private static readonly Color HoverColor = new Color(1.0f, 0.88f, 0.36f, 0.95f);

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
        }

        private void Update()
        {
            if (hoverRing != null && hoverRing.gameObject.activeSelf)
            {
                float pulse = 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * 6f);
                Color c = HoverColor;
                c.a *= pulse;
                hoverRing.startColor = c;
                hoverRing.endColor = c;
            }
        }

        private Material GetLineMaterial()
        {
            if (lineMaterial != null) return lineMaterial;
            lineMaterial = Resources.Load<Material>("Materials/HexRingLine_URP");
            if (lineMaterial != null) return lineMaterial;
            Shader shader = Shader.Find("ProjectDungeons/HexRingLine_URP") ?? Shader.Find("Sprites/Default");
            lineMaterial = new Material(shader);
            lineMaterial.renderQueue = 3015;
            return lineMaterial;
        }

        private Material GetFillMaterial(bool isCombo)
        {
            if (isCombo && comboFillMat != null) return comboFillMat;
            if (!isCombo && aoeFillMat != null) return aoeFillMat;

            var loaded = Resources.Load<Material>(isCombo ? "Materials/ComboMarkerFill_URP" : "Materials/HexMarkerFill_URP");
            if (loaded != null)
            {
                if (isCombo) comboFillMat = loaded;
                else aoeFillMat = loaded;
                return loaded;
            }

            Shader shader = Shader.Find("ProjectDungeons/HexMarkerFill_URP") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            Color baseCol = isCombo
                ? new Color(1.0f, 0.25f, 0.78f, 0.30f)
                : new Color(1.0f, 0.55f, 0.10f, 0.22f);
            Color edgeCol = isCombo
                ? new Color(1.0f, 0.45f, 0.90f, 0.65f)
                : new Color(1.0f, 0.75f, 0.22f, 0.50f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_EdgeColor")) mat.SetColor("_EdgeColor", edgeCol);
            mat.renderQueue = 3012;

            if (isCombo) comboFillMat = mat;
            else aoeFillMat = mat;
            return mat;
        }

        private Mesh GetHexFillMesh()
        {
            if (hexFillMesh != null) return hexFillMesh;
            const float radius = 0.94f;
            var verts = new Vector3[7];
            var uvs = new Vector2[7];
            var tris = new int[18];
            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0f, 0f);
            for (int i = 0; i < 6; i++)
            {
                float angle = (60f * i - 30f) * Mathf.Deg2Rad;
                verts[i + 1] = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                uvs[i + 1] = new Vector2(1f, i / 6f);
                tris[i * 3] = 0;
                tris[i * 3 + 1] = 1 + ((i + 1) % 6);
                tris[i * 3 + 2] = 1 + i;
            }
            hexFillMesh = new Mesh { name = "HexMarkerFill" };
            hexFillMesh.vertices = verts;
            hexFillMesh.uv = uvs;
            hexFillMesh.triangles = tris;
            hexFillMesh.RecalculateNormals();
            return hexFillMesh;
        }

        public void ShowMove(IEnumerable<HexCell> cells)
        {
            var filtered = new List<HexCell>();
            if (cells != null)
            {
                foreach (var c in cells)
                {
                    if (c != null && c.IsWalkable) filtered.Add(c);
                }
            }
            ShowList(filtered, activeRange, MoveColor, radius: 0.95f, width: 0.036f, yOffset: 0.048f, maxCount: MaxRangeMarkers);
        }

        public void ShowAttack(IEnumerable<HexCell> cells)
        {
            ShowList(cells, activeRange, AttackColor, radius: 0.97f, width: 0.052f, yOffset: 0.058f, maxCount: MaxRangeMarkers);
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
            PositionHexRing(hoverRing, cell.SurfaceWorldPosition + Vector3.up * 0.075f, HoverColor, 1.00f, 0.072f);
            hoverRing.gameObject.SetActive(true);
        }

        public void ClearHover()
        {
            ClearAoePreview();
            if (hoverRing != null) hoverRing.gameObject.SetActive(false);
        }

        public void ShowAoePreview(IEnumerable<HexCell> cells, SkillDefinition skill = null)
        {
            RecycleList(activeAoe);
            RecycleFills();
            if (cells == null) return;

            int count = 0;
            foreach (var cell in cells)
            {
                if (cell == null || count >= MaxAoeMarkers) break;
                bool reacts = WillTriggerReaction(cell, skill);
                Color ringCol = reacts ? ComboColor : AoeColor;

                var lr = GetPooledRing();
                PositionHexRing(lr, cell.SurfaceWorldPosition + Vector3.up * 0.07f, ringCol, 0.96f, reacts ? 0.088f : 0.068f);
                lr.gameObject.SetActive(true);
                activeAoe.Add(lr);

                var fill = GetPooledFill();
                fill.transform.position = cell.SurfaceWorldPosition + Vector3.up * 0.055f;
                fill.GetComponent<MeshRenderer>().sharedMaterial = GetFillMaterial(reacts);
                fill.SetActive(true);
                activeFills.Add(fill);
                count++;
            }
        }

        public static bool WillTriggerReaction(HexCell cell, SkillDefinition skill)
        {
            if (cell == null || skill == null) return false;
            if (cell.barrel != null && !cell.barrel.isDestroyed) return true;

            switch (skill.element)
            {
                case SkillElement.Fire:
                    return cell.surface == SurfaceType.Oil || cell.surface == SurfaceType.Poison
                        || cell.surface == SurfaceType.Water || cell.surface == SurfaceType.Ice
                        || cell.cloud == CloudType.PoisonCloud;
                case SkillElement.Air:
                    return SurfaceInfo.IsConductive(cell.surface) || cell.cloud == CloudType.Steam;
                case SkillElement.Water:
                    return cell.surface == SurfaceType.Fire || cell.surface == SurfaceType.Water;
                case SkillElement.Poison:
                    return cell.surface == SurfaceType.Fire;
                default:
                    return false;
            }
        }

        public void ClearAoePreview()
        {
            RecycleList(activeAoe);
            RecycleFills();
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

        private void RecycleFills()
        {
            for (int i = 0; i < activeFills.Count; i++)
            {
                var go = activeFills[i];
                if (go == null) continue;
                go.SetActive(false);
                fillPool.Add(go);
            }
            activeFills.Clear();
        }

        private GameObject GetPooledFill()
        {
            while (fillPool.Count > 0)
            {
                var go = fillPool[fillPool.Count - 1];
                fillPool.RemoveAt(fillPool.Count - 1);
                if (go != null) return go;
            }
            var obj = new GameObject("HexAoeFill");
            obj.transform.SetParent(transform, false);
            var mf = obj.AddComponent<MeshFilter>();
            mf.sharedMesh = GetHexFillMesh();
            var mr = obj.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return obj;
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

            for (int i = 0; i < 6; i++)
            {
                float angle = (60f * i - 30f) * Mathf.Deg2Rad;
                lr.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
            }
        }
    }
}
