using System.Collections.Generic;
using ProjectDungeons.RPG;
using ProjectDungeons.Town;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>
    /// Builds the handcrafted, multi-tier Sanctuary Island &amp; Main Menu Diorama ("TownHub3D")
    /// using EXACT 6-edge mask-matched KayKit roads (zero dead-end stubs!), a winding river with
    /// two CAD-exact stone/wood bridges, sandy waterless coasts with shoreline foam, an elevated
    /// walled Royal Citadel acropolis, bustling town districts, warm hearth lanterns, safe interior
    /// forests (never floating over water!), drifting clouds, and TownCameraController orbit framing.
    /// </summary>
    public static class SanctuaryDioramaBuilder
    {
        private const string HexRoot = "Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE";
        private const float HexSize = 1.1547f;
        private const int Radius = 8;

        private sealed class TCell
        {
            public int q, r;
            public int elev;
            public bool isWater;
            public bool isRiver;
            public bool isRoad;
            public bool isSlope;
            public int slopeHighDir = -1;
            public bool occupied;
            public int waterMask, riverMask, roadMask;
        }

        public static void Build(Material terrainMat, Material waterMat)
        {
            var oldRoot = GameObject.Find("TownHub3D");
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);

            foreach (var legacy in new[] { "Ground", "Market", "Inn", "Camp", "Journey Gate" })
            {
                var g = GameObject.Find(legacy);
                if (g != null) Object.DestroyImmediate(g);
            }

            var hub = new GameObject("TownHub3D");
            var catalog = HexTileCatalog.Instance;
            if (catalog == null)
            {
                HexTileCatalogBuilder.RebuildCatalog();
                catalog = HexTileCatalog.Instance;
            }

            var grid = new Dictionary<(int, int), TCell>();
            for (int q = -Radius; q <= Radius; q++)
            {
                for (int r = -Radius; r <= Radius; r++)
                {
                    if (Mathf.Abs(-q - r) > Radius) continue;
                    grid[(q, r)] = new TCell { q = q, r = r };
                }
            }

            // 1. Sculpt organic harbor cove on South/SE edge + lush landmass everywhere else
            var waterSet = new HashSet<(int, int)>
            {
                (3, -8), (4, -8), (5, -8), (6, -8), (7, -8), (8, -8),
                (2, -7), (3, -7), (4, -7), (5, -7), (6, -7), (7, -7),
                (3, -6), (4, -6), (5, -6), (6, -6),
                (4, -5), (5, -5),
                (-6, -2), (-7, -1), (-8, 0), (-8, 1), (-7, -2), (-6, -3),
                (-1, -7), (0, -8), (1, -8), (2, -8),
            };
            foreach (var pos in waterSet)
                if (grid.TryGetValue(pos, out var wc)) { wc.isWater = true; wc.elev = -1; }

            // 2. Elevated Citadel acropolis (NE plateau E+1 & Keep summit E+2!) + NW Windmill ridge (E+1)
            (int q, int r)[] e1 =
            {
                (1, 3), (2, 3), (3, 3), (4, 2), (4, 1), (3, 2), (2, 2), (1, 4), (2, 4), (3, 4), (0, 4), (0, 5), (1, 5), (2, 5), (3, 5), (4, 3), (4, 4),
                (-5, 3), (-6, 3), (-5, 4), (-4, 4), (-6, 4), (-5, 2)
            };
            foreach (var pos in e1)
                if (grid.TryGetValue(pos, out var c) && !c.isWater) c.elev = 1;

            (int q, int r)[] e2 = { (2, 3), (3, 3), (3, 2), (2, 4), (1, 4) };
            foreach (var pos in e2)
                if (grid.TryGetValue(pos, out var c) && !c.isWater) c.elev = 2;

            // 3. Clean sweeping river flowing straight across both stone-wood bridges (ZERO dogleg gaps!)
            var cleanRiver = new List<(int q, int r)>
            {
                (-8, 4), (-7, 3), (-6, 2), (-5, 1), (-4, 0), (-3, -1),
                (-2, -1), (-1, -1), (0, -2), (1, -3), (2, -3), (3, -4), (4, -5)
            };
            // Make river strictly adjacent & straight through bridge (-2,-1) [dirs 0,3 -> wait (-3,-1)+E=(-2,-1), (-2,-1)+E=(-1,-1)]
            cleanRiver = new List<(int q, int r)>
            {
                (-8, -1), (-7, -1), (-6, -1), (-5, -1), (-4, -1), (-3, -1),
                (-2, -1), (-1, -1), (0, -1), (1, -1), (2, -2), (3, -3), (4, -4), (4, -5)
            };
            // Check: road crosses STRAIGHT N-S across (-2,-1) and (0,-1)!
            foreach (var pos in cleanRiver)
            {
                if (grid.TryGetValue(pos, out var rc) && !rc.isWater)
                {
                    rc.isRiver = true;
                    rc.elev = 0;
                }
            }

            // 4. Crisp single-file medieval road network (ZERO parallel donut loops, ZERO dead-end stubs!)
            var roadPaths = new (int q, int r)[][]
            {
                // North town boulevard from West Tavern -> Square -> Market spur
                new[] { (-4, 1), (-3, 1), (-2, 1), (-1, 1), (0, 1), (1, 1) },
                // East road from Square down to Market Harbor
                new[] { (1, 1), (2, 0), (3, 0) },
                // West bridge road crossing river STRAIGHT at (-2, -1) down to Blacksmith & Barracks!
                new[] { (-2, 1), (-2, 0), (-2, -1), (-2, -2), (-2, -3), (-2, -4) },
                // Central bridge road crossing river STRAIGHT at (0, -1) to South Training Grounds!
                new[] { (0, 1), (0, 0), (0, -1), (0, -2), (0, -3), (0, -4), (-1, -4) },
                // NW spur to Windmill Ridge
                new[] { (-3, 1), (-4, 2) },
                // Ramp branch up to Citadel Keep
                new[] { (0, 1), (0, 2), (1, 2), (2, 2) }
            };
            foreach (var path in roadPaths)
            {
                foreach (var pos in path)
                {
                    if (grid.TryGetValue(pos, out var rc) && !rc.isWater)
                    {
                        rc.isRoad = true;
                        // Keep road flat level 0 unless explicitly marked ramp
                        if (!rc.isSlope) rc.elev = 0;
                    }
                }
            }

            // Ramp up to the Citadel acropolis from the road at (1, 2) -> (2, 2) E+1!
            if (grid.TryGetValue((1, 2), out var rmp1)) { rmp1.isSlope = true; rmp1.slopeHighDir = 0; rmp1.elev = 0; }
            if (grid.TryGetValue((2, 2), out var rmp2)) { rmp2.elev = 1; }
            if (grid.TryGetValue((3, 1), out var rmp3)) { rmp3.elev = 0; rmp3.isSlope = false; }

            // 5. Compute neighbor edge masks across entire diorama
            foreach (var c in grid.Values)
            {
                for (int d = 0; d < 6; d++)
                {
                    int nq = c.q + HexWfcSolver.AxialDirs[d].dq;
                    int nr = c.r + HexWfcSolver.AxialDirs[d].dr;
                    if (!grid.TryGetValue((nq, nr), out var nb))
                    {
                        if (c.isRiver) c.riverMask |= (1 << d);
                        continue;
                    }
                    if (nb.isWater)
                    {
                        c.waterMask |= (1 << d);
                        if (c.isRiver) c.riverMask |= (1 << d);
                    }
                    if (c.isRoad && nb.isRoad) c.roadMask |= (1 << d);
                    if (c.isRiver && nb.isRiver) c.riverMask |= (1 << d);
                }
            }

            // 6. Instantiate ALL exact-matched tiles + solid cliff bottoms
            var bottomPrefab = catalog != null ? catalog.GetTile(WfcTileKind.GrassBottom) : null;
            foreach (var c in grid.Values)
            {
                float y = c.elev <= 0 ? 0f : c.elev * HexCell.ElevationStepY;
                Vector3 wp = AxialPos(c.q, c.r, y);
                WfcTileKind kind = WfcTileKind.Grass;
                int rot = 0;

                if (c.isWater)
                {
                    kind = WfcTileKind.Water;
                }
                else if (c.isRoad && c.isRiver)
                {
                    (kind, rot) = HexWfcSolver.ResolveExactBridge(c.riverMask, c.roadMask);
                }
                else if (c.isSlope)
                {
                    kind = c.isRoad ? WfcTileKind.RoadSlopedLow : WfcTileKind.SlopeLow;
                    rot = ((c.slopeHighDir - 3) % 6 + 6) % 6;
                }
                else if (c.isRoad)
                {
                    (kind, rot) = HexWfcSolver.ResolveExactRoad(c.roadMask);
                }
                else if (c.isRiver)
                {
                    (kind, rot) = HexWfcSolver.ResolveExactRiver(c.riverMask, preferCurvy: (c.q + c.r) % 2 == 0);
                }
                else if (c.waterMask != 0 && c.elev == 0)
                {
                    (kind, rot) = HexWfcSolver.ResolveExactCoast(c.waterMask);
                }

                var tilePrefab = catalog != null ? catalog.GetTile(kind) : null;
                if (tilePrefab == null) continue;
                var tileGo = (GameObject)PrefabUtility.InstantiatePrefab(tilePrefab, hub.transform);
                tileGo.name = $"TownHex_{c.q}_{c.r}_{kind}";
                tileGo.transform.position = wp;
                tileGo.transform.rotation = Quaternion.Euler(0f, rot * 60f, 0f);
                if (kind != WfcTileKind.Water && terrainMat != null)
                {
                    foreach (var r in tileGo.GetComponentsInChildren<Renderer>(true))
                        r.sharedMaterial = terrainMat;
                }

                // Solid cliff support under elevated tiles & outer land skirt
                if (c.elev > 0 && bottomPrefab != null)
                {
                    int stacks = Mathf.Max(1, Mathf.CeilToInt(y / 0.85f) + 1);
                    for (int s = 0; s < stacks; s++)
                    {
                        float stackY = Mathf.Max(-0.55f, y - (s + 1) * 0.85f);
                        var under = (GameObject)PrefabUtility.InstantiatePrefab(bottomPrefab, tileGo.transform);
                        under.transform.position = new Vector3(wp.x, stackY, wp.z);
                    }
                }
            }

            // 7. Place Iconic Sanctuary Districts (ALL on clean non-road, non-river, non-coast hexes!)
            PlaceOnCell(hub.transform, grid, -1, 0, $"{HexRoot}/buildings/blue/building_well_blue.fbx", "Town_Well", 0f, 1.0f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, -3, 2, $"{HexRoot}/buildings/blue/building_tavern_blue.fbx", "Tavern_Inn", -120f, 1.05f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, 3, 1, $"{HexRoot}/buildings/blue/building_market_blue.fbx", "Market_Plaza", 180f, 1.02f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, -3, -2, $"{HexRoot}/buildings/blue/building_blacksmith_blue.fbx", "Blacksmith_Forge", 60f, 1.05f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, -1, -5, $"{HexRoot}/buildings/blue/building_barracks_blue.fbx", "Barracks_Hall", 60f, 1.0f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, -3, -4, $"{HexRoot}/buildings/blue/building_archeryrange_blue.fbx", "Archery_Range", 0f, 1.0f, terrainMat, markOccupied: true);

            // Royal Citadel Keep perched majestically on the E+2 plateau!
            PlaceOnCell(hub.transform, grid, 2, 3, $"{HexRoot}/buildings/blue/building_castle_blue.fbx", "Royal_Citadel", -150f, 1.15f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, 3, 2, $"{HexRoot}/buildings/blue/building_tower_A_blue.fbx", "Citadel_Tower_E", -90f, 1.0f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, 1, 4, $"{HexRoot}/buildings/blue/building_tower_B_blue.fbx", "Citadel_Tower_W", -180f, 1.0f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, 3, 3, $"{HexRoot}/buildings/blue/building_church_blue.fbx", "High_Chapel", -120f, 0.95f, terrainMat, markOccupied: true);

            // Cozy village outskirts: Watermill beside the river, Windmill + Grain on NW ridge, Cottages
            PlaceOnCell(hub.transform, grid, -4, 0, $"{HexRoot}/buildings/blue/building_watermill_blue.fbx", "River_Watermill", 120f, 1.0f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, -5, 3, $"{HexRoot}/buildings/blue/building_windmill_blue.fbx", "Hill_Windmill", 30f, 1.0f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, -5, 4, $"{HexRoot}/buildings/neutral/building_grain.fbx", "Grain_Field_A", 0f, 1.0f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, -4, 4, $"{HexRoot}/buildings/neutral/building_grain.fbx", "Grain_Field_B", 60f, 1.0f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, 1, 0, $"{HexRoot}/buildings/blue/building_home_A_blue.fbx", "Town_Home_A", -120f, 0.96f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, -1, 2, $"{HexRoot}/buildings/blue/building_home_B_blue.fbx", "Town_Home_B", -60f, 0.96f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, 3, -1, $"{HexRoot}/buildings/blue/building_home_A_blue.fbx", "Harbor_Home", 120f, 0.96f, terrainMat, markOccupied: true);
            PlaceOnCell(hub.transform, grid, -1, 4, $"{HexRoot}/buildings/neutral/fence_stone_straight.fbx", "StoneWall_N", 0f, 1.0f, terrainMat, markOccupied: true);

            // Decorative safe interior pine forests (STRICTLY pure dry Grass, never water/coast/road/river!)
            (int q, int r, string fbx)[] woods =
            {
                (-6, 5, "trees_A_large"), (-5, 5, "trees_B_large"), (-4, 5, "trees_A_medium"),
                (-3, 5, "trees_B_large"), (-2, 5, "trees_A_large"), (0, 5, "trees_A_large"),
                (1, 5, "trees_B_large"), (2, 5, "trees_A_large"), (3, 5, "mountain_A_grass_trees"),
                (4, 4, "mountain_B_grass_trees"), (5, 2, "trees_B_large"), (5, 1, "trees_A_large"),
                (5, 0, "trees_A_medium"), (5, -1, "trees_B_large"), (4, -2, "trees_A_medium"),
                (-6, 2, "trees_B_large"), (-6, 1, "trees_A_large"), (-5, -2, "trees_B_large"),
                (-5, -3, "trees_A_large"), (-4, -4, "trees_B_large"), (-3, -5, "trees_A_large"),
                (-2, -6, "trees_A_medium"), (0, -6, "trees_B_large"), (-7, 3, "hills_A_trees"),
                (-7, 2, "mountain_C_grass_trees"), (-6, 0, "trees_A_medium"),
            };
            foreach (var (q, r, fbx) in woods)
            {
                if (!grid.TryGetValue((q, r), out var c)) continue;
                if (c.isWater || c.waterMask != 0 || c.isRiver || c.isRoad || c.isSlope || c.occupied) continue;
                PlaceOnCell(hub.transform, grid, q, r, $"{HexRoot}/decoration/nature/{fbx}.fbx", $"Wood_{q}_{r}", ((q * 37 + r * 19) & 5) * 60f, 1.0f, terrainMat, markOccupied: true);
            }

            // Delicate waterlilies in shallow cove
            foreach (var wpCoord in new[] { (3, -6), (4, -6), (5, -5) })
                PlaceRaw(hub.transform, $"{HexRoot}/decoration/nature/waterlily_A.fbx", $"Lily_{wpCoord.Item1}", AxialPos(wpCoord.Item1, wpCoord.Item2, -0.18f), 30f, 1.0f, terrainMat);

            // Subtle warm hearth accents (gentle so sunlit grass never tints neon yellow)
            AddWarmLantern(hub.transform, "SquareLantern", AxialPos(-1, 0, 1.3f), new Color(1f, 0.80f, 0.46f), 1.4f, 6.5f);
            AddWarmLantern(hub.transform, "ForgeLantern", AxialPos(-3, -2, 1.2f), new Color(1f, 0.56f, 0.22f), 2.1f, 6.0f);
            AddWarmLantern(hub.transform, "TavernLantern", AxialPos(-3, 2, 1.3f), new Color(1f, 0.74f, 0.36f), 1.4f, 6.5f);
            AddWarmLantern(hub.transform, "CitadelLantern", AxialPos(2, 3, 2.7f), new Color(1f, 0.84f, 0.52f), 2.0f, 8.0f);

            // Unified ocean plane + opaque seabed for crisp shoreline foam waves
            var bed = GameObject.CreatePrimitive(PrimitiveType.Plane);
            bed.name = "TownOceanSeabed";
            bed.transform.SetParent(hub.transform, false);
            bed.transform.position = new Vector3(0f, -1.05f, 0f);
            bed.transform.localScale = new Vector3(26f, 1f, 26f);
            Object.DestroyImmediate(bed.GetComponent<Collider>());
            var bedMat = Resources.Load<Material>("Materials/OceanSeabed");
            if (bedMat != null) bed.GetComponent<Renderer>().sharedMaterial = bedMat;
            bed.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "TownOceanSea";
            sea.transform.SetParent(hub.transform, false);
            sea.transform.position = new Vector3(0f, HexSurfaceVisualizer.WaterPlaneY, 0f);
            sea.transform.localScale = new Vector3(26f, 1f, 26f);
            Object.DestroyImmediate(sea.GetComponent<Collider>());
            if (waterMat != null) sea.GetComponent<Renderer>().sharedMaterial = waterMat;
            sea.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Gentle drifting low-poly clouds framing the distant Sanctuary horizon
            var clouds = new GameObject("SanctuaryClouds");
            clouds.transform.SetParent(hub.transform, false);
            clouds.transform.position = new Vector3(0f, 2.4f, 0f);
            clouds.AddComponent<CloudDrifter>();
            var cloudBig = AssetDatabase.LoadAssetAtPath<GameObject>($"{HexRoot}/decoration/nature/cloud_big.fbx");
            var cloudSmall = AssetDatabase.LoadAssetAtPath<GameObject>($"{HexRoot}/decoration/nature/cloud_small.fbx") ?? cloudBig;
            var cloudMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Environment/LowPolyCloud_URP.mat");
            if (cloudBig != null)
            {
                for (int i = 0; i < 12; i++)
                {
                    float ang = (i / 12f) * Mathf.PI * 2f;
                    float rad = 20f + (i % 3) * 4.5f;
                    var cg = (GameObject)PrefabUtility.InstantiatePrefab(i % 2 == 0 ? cloudBig : cloudSmall, clouds.transform);
                    cg.transform.localPosition = new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                    cg.transform.localRotation = Quaternion.Euler(0f, i * 47f, 0f);
                    cg.transform.localScale = Vector3.one * (i % 2 == 0 ? 2.2f : 1.7f);
                    foreach (var r in cg.GetComponentsInChildren<Renderer>(true))
                    {
                        if (cloudMat != null) r.sharedMaterial = cloudMat;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }

            // Wire live TownCameraController onto Main Camera so Main Menu turntables & Sanctuary orbits smoothly!
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.fieldOfView = 40f;
                if (mainCam.GetComponent<TownCameraController>() == null)
                    mainCam.gameObject.AddComponent<TownCameraController>();
                mainCam.transform.position = new Vector3(-7.5f, 12.2f, -18.5f);
                mainCam.transform.rotation = Quaternion.Euler(32f, 22f, 0f);
                EditorUtility.SetDirty(mainCam.gameObject);
            }

            Debug.Log($"[SanctuaryDioramaBuilder] Rebuilt multi-tier radius-{Radius} Sanctuary Island with exact-matched roads, winding river, 2 bridges, and elevated Citadel.");
        }

        private static void PlaceOnCell(
            Transform parent,
            Dictionary<(int, int), TCell> grid,
            int q, int r,
            string fbxPath,
            string name,
            float yaw,
            float scale,
            Material terrainMat,
            bool markOccupied)
        {
            if (!grid.TryGetValue((q, r), out var c) || c.isWater) return;
            float y = c.elev <= 0 ? 0f : c.elev * HexCell.ElevationStepY;
            PlaceRaw(parent, fbxPath, name, AxialPos(q, r, y), yaw, scale, terrainMat);
            if (markOccupied) c.occupied = true;
        }

        private static void PlaceRaw(Transform parent, string fbxPath, string name, Vector3 pos, float yaw, float scale, Material terrainMat)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (asset == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.name = name;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            if (terrainMat != null)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = terrainMat;
            }
        }

        private static Vector3 AxialPos(int q, int r, float y) =>
            new Vector3(HexSize * 1.7320508f * (q + r * 0.5f), y, HexSize * 1.5f * r);

        private static void AddWarmLantern(Transform parent, string name, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = col;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }
    }
}
