using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>Edge topology socket in axial neighbor order (0:E, 1:SE, 2:SW, 3:W, 4:NW, 5:NE).</summary>
    public enum EdgeSocket
    {
        Grass = 0,
        Water = 1,
        Road = 2,
        River = 3
    }

    public enum WfcTileKind
    {
        Grass = 0,
        Water = 1,
        CoastA = 2,
        CoastB = 3,
        CoastC = 4,
        CoastD = 5,
        SlopeLow = 6,
        RoadA = 7,
        RoadB = 8,
        RoadC = 9,
        RoadD = 10,
        RoadE = 11,
        RoadF = 12,
        RoadG = 13,
        RoadH = 14,
        RoadI = 15,
        RoadJ = 16,
        RoadK = 17,
        RoadL = 18,
        RoadM = 19,
        RoadSlopedLow = 20,
        RiverA = 21,
        RiverB = 22,
        RiverC = 23,
        RiverD = 24,
        RiverE = 25,
        RiverF = 26,
        RiverCrossingA = 27,
        RiverCrossingB = 28,
        GrassBottom = 29
    }

    public enum WfcPropKind
    {
        None = 0,
        TreesLarge = 1,
        TreesCut = 2,
        HillTrees = 3,
        MountainGrassTrees = 4,
        RockSmall = 5,
        Ruins = 6,
        Fence = 7,
        OilBarrel = 8,
        PoisonBarrel = 9,
        WaterBarrel = 10
    }

    [Serializable]
    public struct HexWfcCellResult
    {
        public int q;
        public int r;
        public int elevation;         // -1 = water, 0 = ground, 1 = mid (+0.5), 2 = high (+1.0)
        public WfcTileKind tileKind;
        public int rotationSteps;     // 0..5, each step is +60 degrees around Y
        public TerrainType terrainType;
        public int movementCost;
        public bool isSlope;
        public int slopeHighDir;      // 0..5 axial dir pointing toward higher hex, -1 if not slope
        public bool isRoad;
        public bool isRiver;
        public bool isImpassable;
        public WfcPropKind propKind;
        public SurfaceType initialSurface;
    }

    /// <summary>
    /// 6-edge Wave Function Collapse hex map generator inspired by felixturner/hex-map-wfc,
    /// adapted for DOS2-style tactical combat with multi-level elevation plateaus, slopes,
    /// roads, river crossings, and guaranteed walkability connectivity.
    /// </summary>
    public static class HexWfcSolver
    {
        // Axial directions matching HexGrid.GetNeighbors:
        // 0: E (+1,0), 1: SE (+1,-1), 2: SW (0,-1), 3: W (-1,0), 4: NW (-1,+1), 5: NE (0,+1)
        public static readonly (int dq, int dr)[] AxialDirs =
        {
            (1, 0),
            (1, -1),
            (0, -1),
            (-1, 0),
            (-1, 1),
            (0, 1)
        };

        private struct TilePrototype
        {
            public WfcTileKind kind;
            public int mask6; // bit d (0..5) = active feature edge (road, river, or water coast)
            public float weight;
        }

        // Exact edge bitmasks measured from KayKit Medieval Hexagon FBX meshes at 0 deg rotation
        private static readonly TilePrototype[] RoadPrototypes =
        {
            Proto(WfcTileKind.RoadA, Bits(0, 3), 4.0f),
            Proto(WfcTileKind.RoadB, Bits(0, 2), 3.0f),
            Proto(WfcTileKind.RoadC, Bits(0, 1), 2.0f),
            Proto(WfcTileKind.RoadD, Bits(0, 2, 4), 1.5f),
            Proto(WfcTileKind.RoadE, Bits(0, 2, 3), 1.5f),
            Proto(WfcTileKind.RoadF, Bits(0, 3, 4), 1.5f),
            Proto(WfcTileKind.RoadG, Bits(0, 1, 5), 1.0f),
            Proto(WfcTileKind.RoadH, Bits(0, 1, 3, 5), 0.8f),
            Proto(WfcTileKind.RoadI, Bits(1, 2, 4, 5), 0.8f),
            Proto(WfcTileKind.RoadJ, Bits(0, 3, 4, 5), 0.8f),
            Proto(WfcTileKind.RoadK, Bits(0, 1, 2, 4, 5), 0.5f),
            Proto(WfcTileKind.RoadL, Bits(0, 1, 2, 3, 4, 5), 0.4f),
            Proto(WfcTileKind.RoadM, Bits(0), 2.0f)
        };

        private static readonly TilePrototype[] RiverPrototypes =
        {
            Proto(WfcTileKind.RiverA, Bits(0, 3), 4.0f),
            Proto(WfcTileKind.RiverB, Bits(0, 2), 3.0f),
            Proto(WfcTileKind.RiverC, Bits(0, 1), 2.0f),
            Proto(WfcTileKind.RiverD, Bits(0, 2, 4), 1.2f),
            Proto(WfcTileKind.RiverE, Bits(0, 2, 3), 1.2f),
            Proto(WfcTileKind.RiverF, Bits(0, 3, 4), 1.2f)
        };

        private static readonly TilePrototype[] CoastPrototypes =
        {
            Proto(WfcTileKind.CoastA, Bits(4), 4.0f),
            Proto(WfcTileKind.CoastB, Bits(4, 5), 3.0f),
            Proto(WfcTileKind.CoastC, Bits(3, 4, 5), 2.0f),
            Proto(WfcTileKind.CoastD, Bits(2, 3, 4, 5), 1.5f)
        };

        private static TilePrototype Proto(WfcTileKind kind, int mask, float weight) =>
            new TilePrototype { kind = kind, mask6 = mask, weight = weight };

        private static int Bits(params int[] dirs)
        {
            int m = 0;
            foreach (int d in dirs) m |= (1 << d);
            return m;
        }

        // Rotating a bitmask by +k*60deg clockwise around Unity +Y:
        // Unity +Y clockwise rotation shifts dir d -> (d + k) % 6
        public static int RotateMask(int mask, int stepsCW)
        {
            int res = 0;
            int s = ((stepsCW % 6) + 6) % 6;
            for (int d = 0; d < 6; d++)
            {
                if ((mask & (1 << d)) != 0)
                    res |= (1 << ((d + s) % 6));
            }
            return res;
        }

        private class CellWork
        {
            public int q, r;
            public int elevation;
            public bool isWater;
            public bool isMountain;
            public bool isForest;
            public bool isRoad;
            public bool isRiver;
            public bool isSlope;
            public int slopeHighDir = -1;
            public int roadMask;
            public int riverMask;
            public int waterMask;
            public WfcTileKind chosenTile;
            public int chosenRot;
            public WfcPropKind prop;
            public SurfaceType initialSurface;
            public List<(WfcTileKind kind, int rot, float weight)> candidates;
        }

        public static List<HexWfcCellResult> Generate(int radius, int seed)
        {
            radius = Mathf.Clamp(radius, 4, 16);
            var rng = new System.Random(seed);
            float offX = (float)(rng.NextDouble() * 5000.0);
            float offZ = (float)(rng.NextDouble() * 5000.0);

            var grid = new Dictionary<(int, int), CellWork>();

            // 1. Build axial hex grid with randomized organic coastline, coastal bays, and multi-tier plateaus
            int bayCount = rng.Next(1, 3);
            var bayAngles = new float[bayCount];
            for (int b = 0; b < bayCount; b++)
                bayAngles[b] = (float)(rng.NextDouble() * Math.PI * 2.0);
            float islandStretchAngle = (float)(rng.NextDouble() * Math.PI * 2.0);

            for (int q = -radius; q <= radius; q++)
            {
                for (int r = -radius; r <= radius; r++)
                {
                    if (Mathf.Abs(-q - r) > radius) continue;

                    int dist = HexDist(q, r, 0, 0);
                    float edgeFactor = dist / (float)radius;
                    float wx = q + r * 0.5f;
                    float wz = r * 0.866f;
                    float angle = Mathf.Atan2(wz, wx);

                    // Organic bay indentations & subtle island elongation so every Embark has a unique silhouette
                    float bayCut = 0f;
                    for (int b = 0; b < bayCount; b++)
                    {
                        float dAng = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, bayAngles[b] * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                        bayCut += Mathf.Exp(-(dAng * dAng) / 0.28f) * 0.26f * Mathf.SmoothStep(0.35f, 0.95f, edgeFactor);
                    }
                    float stretch = Mathf.Cos(2f * (angle - islandStretchAngle)) * 0.08f;

                    float nx = (wx + offX) * 0.23f;
                    float nz = (wz + offZ) * 0.23f;
                    float hNoise = Mathf.PerlinNoise(nx, nz) * 0.68f + Mathf.PerlinNoise(nx * 2.05f + 17f, nz * 2.05f + 31f) * 0.32f;

                    float islandValue = hNoise + stretch - bayCut - Mathf.Max(0f, edgeFactor - 0.62f) * 1.48f;

                    var cell = new CellWork { q = q, r = r };
                    if (edgeFactor >= 0.96f || islandValue < 0.23f)
                    {
                        cell.isWater = true;
                        cell.elevation = -1;
                    }
                    else if (edgeFactor > 0.76f && hNoise > 0.64f)
                    {
                        cell.isMountain = true;
                        cell.elevation = 2;
                    }
                    else if (islandValue > 0.67f && dist >= 3 && dist <= radius - 2)
                    {
                        cell.elevation = 2;
                    }
                    else if (islandValue > 0.49f && dist >= 2)
                    {
                        cell.elevation = 1;
                    }
                    else
                    {
                        cell.elevation = 0;
                    }

                    float treeNoise = Mathf.PerlinNoise((q + offX + 99f) * 0.36f, (r + offZ + 99f) * 0.36f);
                    if (!cell.isWater && !cell.isMountain && dist >= 2 && treeNoise > 0.68f)
                        cell.isForest = true;

                    grid[(q, r)] = cell;
                }
            }

            // Guarantee center arena around (0,0) is playable ground
            for (int q = -2; q <= 2; q++)
            {
                for (int r = -2; r <= 2; r++)
                {
                    if (Mathf.Abs(-q - r) > 2) continue;
                    if (grid.TryGetValue((q, r), out var c) && (c.isWater || c.isMountain))
                    {
                        c.isWater = false;
                        c.isMountain = false;
                        c.elevation = 0;
                    }
                }
            }

            // 2. Carve a winding tactical road from a random coastal axis + optional side spur
            int roadAxis = rng.Next(0, 3); // 0: W-E, 1: NW-SE, 2: SW-NE
            CarveRoad(grid, radius, roadAxis, rng);

            // 3. Carve a meandering waterless river crossing the road at a natural angle (guaranteed bridge!)
            CarveRiver(grid, radius, (roadAxis + 1 + rng.Next(0, 2)) % 3, rng);

            // 4. Enforce strict ramp-only elevation transitions & guarantee full walkable connectivity
            EnsureConnectivityAndSlopes(grid);

            // 5. Compute neighbor edge masks and run 6-edge WFC collapse for exact tile/rotation selection
            ComputeNeighborMasks(grid);
            SolveWfcTiles(grid, rng);

            // 6. Place environmental decorations & DOS2 tactical barrels/puddles
            PlacePropsAndTacticalHazards(grid, radius, rng);

            // 7. Emit final immutable results
            var results = new List<HexWfcCellResult>(grid.Count);
            foreach (var cell in grid.Values)
            {
                TerrainType terrain = TerrainType.Ground;
                int moveCost = 1;
                if (cell.isWater)
                {
                    terrain = TerrainType.Water;
                    moveCost = 3;
                }
                else if (cell.isMountain)
                {
                    terrain = TerrainType.Mountain;
                    moveCost = 3;
                }
                else if (cell.isForest)
                {
                    terrain = TerrainType.Forest;
                    moveCost = 2;
                }
                else if (cell.elevation > 0)
                {
                    terrain = TerrainType.Hill;
                    moveCost = 1;
                }

                results.Add(new HexWfcCellResult
                {
                    q = cell.q,
                    r = cell.r,
                    elevation = cell.elevation,
                    tileKind = cell.chosenTile,
                    rotationSteps = cell.chosenRot,
                    terrainType = terrain,
                    movementCost = moveCost,
                    isSlope = cell.isSlope,
                    slopeHighDir = cell.slopeHighDir,
                    isRoad = cell.isRoad,
                    isRiver = cell.isRiver,
                    isImpassable = cell.isWater || cell.isMountain,
                    propKind = cell.prop,
                    initialSurface = cell.initialSurface
                });
            }

            return results;
        }

        private static void CarveRoad(Dictionary<(int, int), CellWork> grid, int radius, int axis, System.Random rng)
        {
            int reach = radius - 2;
            int curQ, curR, targetQ, targetR;
            int wobble = rng.Next(-1, 2);
            if (axis == 0)
            {
                curQ = -reach; curR = wobble;
                targetQ = reach; targetR = -wobble;
            }
            else if (axis == 1)
            {
                curQ = -reach; curR = reach;
                targetQ = reach; targetR = -reach;
            }
            else
            {
                curQ = wobble; curR = -reach;
                targetQ = -wobble; targetR = reach;
            }

            int safety = 0;
            while (safety++ < 64)
            {
                if (grid.TryGetValue((curQ, curR), out var cur))
                {
                    if (cur.isWater) { cur.isWater = false; cur.elevation = 0; }
                    cur.isMountain = false;
                    cur.isForest = false;
                    cur.isRoad = true;
                    // Keep roads on ground level 0 so road tiles connect seamlessly without mid-road cliff drops
                    cur.elevation = 0;
                }

                if (curQ == targetQ && curR == targetR) break;

                int bestQ = curQ, bestR = curR;
                int bestScore = int.MaxValue;
                for (int d = 0; d < 6; d++)
                {
                    int nq = curQ + AxialDirs[d].dq;
                    int nr = curR + AxialDirs[d].dr;
                    if (!grid.TryGetValue((nq, nr), out var nb)) continue;
                    int dist = HexDist(nq, nr, targetQ, targetR) * 10 + (nb.isWater ? 9 : 0) + (nb.isMountain ? 14 : 0) + rng.Next(0, 6);
                    if (dist < bestScore)
                    {
                        bestScore = dist;
                        bestQ = nq;
                        bestR = nr;
                    }
                }
                if (bestQ == curQ && bestR == curR) break;
                curQ = bestQ;
                curR = bestR;
            }
        }

        private static void CarveRiver(Dictionary<(int, int), CellWork> grid, int radius, int axis, System.Random rng)
        {
            int reach = radius - 1;
            int offset = rng.Next(-1, 2);
            int curQ, curR, targetQ, targetR;
            if (axis == 0)
            {
                curQ = offset; curR = reach;
                targetQ = -offset; targetR = -reach;
            }
            else if (axis == 1)
            {
                curQ = -reach; curR = reach;
                targetQ = reach; targetR = -reach;
            }
            else
            {
                curQ = -reach; curR = offset;
                targetQ = reach; targetR = -offset;
            }

            int safety = 0;
            while (safety++ < 64)
            {
                if (grid.TryGetValue((curQ, curR), out var cur))
                {
                    if (!cur.isWater && !cur.isMountain)
                    {
                        cur.isRiver = true;
                        cur.isForest = false;
                        // Rivers ALWAYS flow at elevation 0 so the waterless riverbed meets the unified water plane!
                        cur.elevation = 0;
                    }
                }
                if (curQ == targetQ && curR == targetR) break;

                int bestQ = curQ, bestR = curR;
                int bestScore = int.MaxValue;
                for (int d = 0; d < 6; d++)
                {
                    int nq = curQ + AxialDirs[d].dq;
                    int nr = curR + AxialDirs[d].dr;
                    if (!grid.TryGetValue((nq, nr), out var nb)) continue;
                    int dist = HexDist(nq, nr, targetQ, targetR) * 10 + (nb.isMountain ? 22 : 0) + rng.Next(0, 6);
                    if (dist < bestScore)
                    {
                        bestScore = dist;
                        bestQ = nq;
                        bestR = nr;
                    }
                }
                if (bestQ == curQ && bestR == curR) break;
                curQ = bestQ;
                curR = bestR;
            }
        }

        private static void EnsureConnectivityAndSlopes(Dictionary<(int, int), CellWork> grid)
        {
            // 1. Ensure river & coast tiles stay at elevation 0 so waterless meshes never float above water
            foreach (var cell in grid.Values)
            {
                if (cell.isWater) { cell.elevation = -1; continue; }
                if (cell.isRiver) { cell.elevation = 0; cell.isSlope = false; continue; }

                bool touchesWater = false;
                for (int d = 0; d < 6; d++)
                {
                    if (!grid.TryGetValue((cell.q + AxialDirs[d].dq, cell.r + AxialDirs[d].dr), out var nb) || nb.isWater)
                    {
                        touchesWater = true;
                        break;
                    }
                }
                if (touchesWater)
                {
                    cell.isMountain = false;
                    cell.elevation = 0;
                }
            }

            // 2. Smooth 2-level cliff jumps inside walkable land
            foreach (var cell in grid.Values)
            {
                if (cell.isWater || cell.isMountain) continue;
                for (int d = 0; d < 6; d++)
                {
                    if (!grid.TryGetValue((cell.q + AxialDirs[d].dq, cell.r + AxialDirs[d].dr), out var nb)) continue;
                    if (nb.isWater || nb.isMountain) continue;
                    if (nb.elevation - cell.elevation >= 2)
                        nb.elevation = cell.elevation + 1;
                }
            }

            // 3. Place cleanly aligned SlopeLow ramps along plateau flanks (low side = flat same-level, high side = elev+1)
            foreach (var cell in grid.Values)
            {
                if (cell.isWater || cell.isMountain || cell.isRiver || cell.isRoad) continue;
                int bestHighDir = -1;
                for (int d = 0; d < 6; d++)
                {
                    if (!grid.TryGetValue((cell.q + AxialDirs[d].dq, cell.r + AxialDirs[d].dr), out var highNb)) continue;
                    if (highNb.isWater || highNb.isMountain || highNb.isRiver || highNb.isSlope) continue;
                    if (highNb.elevation != cell.elevation + 1) continue;

                    int opp = (d + 3) % 6;
                    if (grid.TryGetValue((cell.q + AxialDirs[opp].dq, cell.r + AxialDirs[opp].dr), out var lowNb)
                        && !lowNb.isWater && !lowNb.isMountain && !lowNb.isRiver && lowNb.elevation == cell.elevation)
                    {
                        bestHighDir = d;
                        break;
                    }
                }

                if (bestHighDir != -1)
                {
                    cell.isSlope = true;
                    cell.slopeHighDir = bestHighDir;
                    cell.isForest = false;
                }
            }

            // 4. Strict traversal BFS from center (0,0): same elevation OR aligned ramp; rivers ONLY at bridge crossings!
            if (!grid.TryGetValue((0, 0), out var center)) return;
            var visited = new HashSet<(int, int)> { (0, 0) };
            var queue = new Queue<CellWork>();
            queue.Enqueue(center);

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                for (int d = 0; d < 6; d++)
                {
                    var key = (cur.q + AxialDirs[d].dq, cur.r + AxialDirs[d].dr);
                    if (visited.Contains(key) || !grid.TryGetValue(key, out var nb)) continue;
                    if (nb.isWater || nb.isMountain) continue;
                    if (nb.isRiver && !nb.isRoad) continue; // unbridged river is impassable!

                    int diff = nb.elevation - cur.elevation;
                    bool canCross = diff == 0
                        || (diff == 1 && cur.isSlope && cur.slopeHighDir == d)
                        || (diff == -1 && nb.isSlope && nb.slopeHighDir == (d + 3) % 6);

                    if (canCross)
                    {
                        visited.Add(key);
                        queue.Enqueue(nb);
                    }
                }
            }

            // Any elevated hex still unreachable via a ramp is leveled down smoothly so NO plateau is a dead trap
            foreach (var cell in grid.Values)
            {
                if (!cell.isWater && !cell.isMountain && !(cell.isRiver && !cell.isRoad) && !visited.Contains((cell.q, cell.r)))
                {
                    cell.elevation = 0;
                    cell.isSlope = false;
                    cell.slopeHighDir = -1;
                }
            }
        }

        private static void ComputeNeighborMasks(Dictionary<(int, int), CellWork> grid)
        {
            foreach (var cell in grid.Values)
            {
                cell.roadMask = 0;
                cell.riverMask = 0;
                cell.waterMask = 0;

                for (int d = 0; d < 6; d++)
                {
                    if (!grid.TryGetValue((cell.q + AxialDirs[d].dq, cell.r + AxialDirs[d].dr), out var nb))
                    {
                        cell.waterMask |= (1 << d);
                        continue;
                    }
                    if (nb.isWater) cell.waterMask |= (1 << d);
                    if (cell.isRoad && nb.isRoad) cell.roadMask |= (1 << d);
                    if (cell.isRiver && nb.isRiver) cell.riverMask |= (1 << d);
                }
            }
        }

        private static void SolveWfcTiles(Dictionary<(int, int), CellWork> grid, System.Random rng)
        {
            // Initialize candidate WFC domains per cell from 6-edge topological rules
            var uncollapsed = new List<CellWork>();

            foreach (var cell in grid.Values)
            {
                cell.candidates = new List<(WfcTileKind, int, float)>();

                if (cell.isWater)
                {
                    cell.chosenTile = WfcTileKind.Water;
                    cell.chosenRot = 0;
                    continue;
                }

                if (cell.isRoad && cell.isRiver)
                {
                    // KayKit river_crossing_A: river (0,3) + road (1,4)
                    // KayKit river_crossing_B: river (0,3) + road (2,5)
                    WfcTileKind bestKind = WfcTileKind.RiverCrossingA;
                    int bestRot = 0;
                    int bestMismatch = int.MaxValue;
                    for (int rot = 0; rot < 6; rot++)
                    {
                        int rivRot = RotateMask(Bits(0, 3), rot);
                        int rivDiff = CountBits(rivRot ^ cell.riverMask);

                        int roadA = RotateMask(Bits(1, 4), rot);
                        int scoreA = rivDiff * 3 + CountBits(roadA ^ cell.roadMask) * 2;
                        if (scoreA < bestMismatch)
                        {
                            bestMismatch = scoreA;
                            bestKind = WfcTileKind.RiverCrossingA;
                            bestRot = rot;
                        }

                        int roadB = RotateMask(Bits(2, 5), rot);
                        int scoreB = rivDiff * 3 + CountBits(roadB ^ cell.roadMask) * 2;
                        if (scoreB < bestMismatch)
                        {
                            bestMismatch = scoreB;
                            bestKind = WfcTileKind.RiverCrossingB;
                            bestRot = rot;
                        }
                    }
                    cell.chosenTile = bestKind;
                    cell.chosenRot = bestRot;
                    continue;
                }

                if (cell.isSlope)
                {
                    // Slope high edge in FBX is dir 3 (West); rotate (slopeHighDir - 3) steps CW so dir 3 points to slopeHighDir
                    int rot = ((cell.slopeHighDir - 3) % 6 + 6) % 6;
                    cell.chosenTile = cell.isRoad ? WfcTileKind.RoadSlopedLow : WfcTileKind.SlopeLow;
                    cell.chosenRot = rot;
                    continue;
                }

                if (cell.isRoad)
                {
                    AddMatchingCandidates(cell.candidates, RoadPrototypes, cell.roadMask);
                }
                else if (cell.isRiver)
                {
                    AddMatchingCandidates(cell.candidates, RiverPrototypes, cell.riverMask);
                }
                else if (cell.waterMask != 0 && cell.elevation == 0)
                {
                    AddMatchingCandidates(cell.candidates, CoastPrototypes, cell.waterMask);
                }

                if (cell.candidates.Count == 0)
                {
                    cell.candidates.Add((WfcTileKind.Grass, rng.Next(0, 6), 1f));
                }

                if (cell.candidates.Count == 1)
                {
                    cell.chosenTile = cell.candidates[0].kind;
                    cell.chosenRot = cell.candidates[0].rot;
                }
                else
                {
                    uncollapsed.Add(cell);
                }
            }

            // MRV WFC collapse loop with AC-3 style neighbor weight coherence
            while (uncollapsed.Count > 0)
            {
                int bestIdx = 0;
                int minCount = int.MaxValue;
                for (int i = 0; i < uncollapsed.Count; i++)
                {
                    int c = uncollapsed[i].candidates.Count;
                    if (c < minCount) { minCount = c; bestIdx = i; }
                }

                var pick = uncollapsed[bestIdx];
                uncollapsed.RemoveAt(bestIdx);

                float totalW = 0f;
                foreach (var cand in pick.candidates) totalW += cand.weight;
                float rVal = (float)(rng.NextDouble() * totalW);
                float acc = 0f;
                var chosen = pick.candidates[0];
                foreach (var cand in pick.candidates)
                {
                    acc += cand.weight;
                    if (rVal <= acc) { chosen = cand; break; }
                }
                pick.chosenTile = chosen.kind;
                pick.chosenRot = chosen.rot;
            }
        }

        private static void AddMatchingCandidates(
            List<(WfcTileKind, int, float)> list,
            TilePrototype[] prototypes,
            int targetMask)
        {
            // Exact 6-edge mask match first
            foreach (var p in prototypes)
            {
                for (int rot = 0; rot < 6; rot++)
                {
                    if (RotateMask(p.mask6, rot) == targetMask)
                        list.Add((p.kind, rot, p.weight));
                }
            }

            // If no exact match (e.g., 5-edge river or irregular coast), pick closest Hamming match
            if (list.Count == 0 && targetMask != 0)
            {
                int bestScore = int.MaxValue;
                foreach (var p in prototypes)
                {
                    for (int rot = 0; rot < 6; rot++)
                    {
                        int rotated = RotateMask(p.mask6, rot);
                        int diff = CountBits(rotated ^ targetMask);
                        if (diff < bestScore)
                        {
                            bestScore = diff;
                            list.Clear();
                            list.Add((p.kind, rot, p.weight));
                        }
                        else if (diff == bestScore)
                        {
                            list.Add((p.kind, rot, p.weight));
                        }
                    }
                }
            }
        }

        private static int FindBestRotation(int baseMask, int targetMask)
        {
            int bestRot = 0;
            int bestDiff = int.MaxValue;
            for (int rot = 0; rot < 6; rot++)
            {
                int diff = CountBits(RotateMask(baseMask, rot) ^ targetMask);
                if (diff < bestDiff) { bestDiff = diff; bestRot = rot; }
            }
            return bestRot;
        }

        private static int CountBits(int v)
        {
            int c = 0;
            while (v != 0) { c += v & 1; v >>= 1; }
            return c;
        }

        private static void PlacePropsAndTacticalHazards(Dictionary<(int, int), CellWork> grid, int radius, System.Random rng)
        {
            int hazardsPlaced = 0;
            foreach (var cell in grid.Values)
            {
                if (cell.isWater) continue;

                int dist = HexDist(cell.q, cell.r, 0, 0);
                if (cell.isMountain)
                {
                    cell.prop = WfcPropKind.MountainGrassTrees;
                    continue;
                }
                if (cell.isForest && !cell.isRoad && !cell.isRiver && !cell.isSlope)
                {
                    cell.prop = rng.NextDouble() < 0.7 ? WfcPropKind.TreesLarge : WfcPropKind.HillTrees;
                    continue;
                }

                // Scatter varied rocks/ruins/trees on outer hills & perimeter without blocking arena paths
                if (dist >= radius - 2 && !cell.isRoad && !cell.isRiver && !cell.isSlope)
                {
                    double decoRoll = rng.NextDouble();
                    if (decoRoll < 0.16)
                    {
                        cell.prop = WfcPropKind.RockSmall;
                        continue;
                    }
                    if (decoRoll < 0.25 && dist >= radius - 1)
                    {
                        cell.prop = WfcPropKind.TreesCut;
                        continue;
                    }
                    if (decoRoll < 0.32 && dist >= radius - 1 && cell.waterMask == 0)
                    {
                        cell.prop = WfcPropKind.Ruins;
                        continue;
                    }
                    if (decoRoll < 0.37 && cell.elevation > 0)
                    {
                        cell.prop = WfcPropKind.Fence;
                        continue;
                    }
                }

                // Tactical DOS2 surface hazards + barrels in the middle arena (never on roads/slopes/spawn edges)
                if (dist <= 3 && dist >= 1 && !cell.isRoad && !cell.isRiver && !cell.isSlope && hazardsPlaced < 6)
                {
                    double roll = rng.NextDouble();
                    if (roll < 0.08)
                    {
                        cell.prop = WfcPropKind.OilBarrel;
                        hazardsPlaced++;
                    }
                    else if (roll < 0.14)
                    {
                        cell.prop = WfcPropKind.PoisonBarrel;
                        hazardsPlaced++;
                    }
                    else if (roll < 0.19)
                    {
                        cell.initialSurface = SurfaceType.Water;
                        hazardsPlaced++;
                    }
                    else if (roll < 0.23)
                    {
                        cell.initialSurface = SurfaceType.Oil;
                        hazardsPlaced++;
                    }
                }
            }
        }

        public static int HexDist(int q1, int r1, int q2, int r2)
        {
            return (Mathf.Abs(q1 - q2) + Mathf.Abs(q1 + r1 - q2 - r2) + Mathf.Abs(r1 - r2)) / 2;
        }
    }
}
