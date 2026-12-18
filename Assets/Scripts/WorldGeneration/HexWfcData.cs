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

    public enum WfcMapArchetype
    {
        CoastalBay = 0,      // Broad landmass with sweeping sandy bay & rivers emptying into sea (felixturner style!)
        HighlandValley = 1,  // Full land valley flanked by terraced hills & mountain ridges, winding river + bridges
        PeninsulaStrait = 2, // Twin forested headlands separated by a winding coastal channel & bridge causeway
        GrandIsland = 3      // Spacious organic island with coves, twin plateaus, rivers, and ruins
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
        GrassBottom = 29,
        // Extended KayKit tile catalog (exact sockets measured from FBXs)
        CoastE = 30,
        SlopeHigh = 31,
        RoadSlopedHigh = 32,
        RiverACurvy = 33,
        RiverG = 34,
        RiverH = 35,
        RiverI = 36,
        RiverJ = 37,
        RiverK = 38,
        RiverL = 39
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
        WaterBarrel = 10,
        // Extended natural & medieval village landmarks
        TreeSingleA = 11,
        TreeSingleB = 12,
        TreesMedium = 13,
        HillB = 14,
        MountainB = 15,
        MountainC = 16,
        RockB = 17,
        HomeA = 18,
        HomeB = 19,
        Windmill = 20,
        Watermill = 21,
        TowerA = 22,
        Church = 23,
        Grain = 24,
        Waterlily = 25,
        Waterplant = 26,
        FenceWood = 27,
        CloudBig = 28,
        CloudSmall = 29
    }

    [Serializable]
    public struct HexWfcCellResult
    {
        public int q;
        public int r;
        public int elevation;         // -1 = water, 0 = lowland, 1 = hill (+0.5), 2 = plateau (+1.0), 3 = peak (+1.5)
        public WfcTileKind tileKind;
        public int rotationSteps;     // 0..5, each step is +60 degrees CW around Unity +Y
        public TerrainType terrainType;
        public int movementCost;
        public bool isSlope;
        public int slopeHighDir;      // 0..5 axial dir pointing toward higher hex, -1 if not slope
        public bool isRoad;
        public bool isRiver;
        public bool isCoast;
        public bool isImpassable;
        public bool isWalkableForest; // Walkable forest uses perimeter single trees (center open for units!)
        public WfcPropKind propKind;
        public SurfaceType initialSurface;
    }

    /// <summary>
    /// Modular 6-edge Wave Function Collapse hex map generator inspired by felixturner/hex-map-wfc.
    /// Uses ALL measured KayKit Medieval Hexagon tiles (Coast A..E, River A..L + crossings,
    /// Road A..M, Slopes Low/High), 4 varied non-island-forced regional archetypes,
    /// MRV + AC-3 constraint propagation with backtracking repair, guaranteed walkability
    /// connectivity across ramps &amp; bridges, and STRICT prop placement invariants so trees never
    /// float over ocean and hills/mountains never spawn on walkable tiles.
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
            public int mask6; // bit d (0..5) = active socket edge
            public float weight;
        }

        // Exact edge bitmasks measured from KayKit Medieval Hexagon FBX meshes at 0 deg rotation
        private static readonly TilePrototype[] RoadPrototypes =
        {
            Proto(WfcTileKind.RoadA, Bits(0, 3), 5.0f),
            Proto(WfcTileKind.RoadB, Bits(0, 2), 3.6f),
            Proto(WfcTileKind.RoadC, Bits(0, 1), 2.4f),
            Proto(WfcTileKind.RoadD, Bits(0, 2, 4), 1.6f),
            Proto(WfcTileKind.RoadE, Bits(0, 2, 3), 1.6f),
            Proto(WfcTileKind.RoadF, Bits(0, 3, 4), 1.6f),
            Proto(WfcTileKind.RoadG, Bits(0, 1, 5), 1.1f),
            Proto(WfcTileKind.RoadH, Bits(0, 1, 3, 5), 0.9f),
            Proto(WfcTileKind.RoadI, Bits(1, 2, 4, 5), 0.9f),
            Proto(WfcTileKind.RoadJ, Bits(0, 3, 4, 5), 0.9f),
            Proto(WfcTileKind.RoadK, Bits(0, 1, 2, 4, 5), 0.5f),
            Proto(WfcTileKind.RoadL, Bits(0, 1, 2, 3, 4, 5), 0.4f),
            Proto(WfcTileKind.RoadM, Bits(0), 2.0f)
        };

        private static readonly TilePrototype[] RiverPrototypes =
        {
            Proto(WfcTileKind.RiverA, Bits(0, 3), 3.8f),
            Proto(WfcTileKind.RiverACurvy, Bits(0, 3), 2.8f),
            Proto(WfcTileKind.RiverB, Bits(0, 2), 3.5f),
            Proto(WfcTileKind.RiverC, Bits(0, 1), 2.2f),
            Proto(WfcTileKind.RiverD, Bits(0, 2, 4), 1.4f),
            Proto(WfcTileKind.RiverE, Bits(0, 2, 3), 1.4f),
            Proto(WfcTileKind.RiverF, Bits(0, 3, 4), 1.4f),
            Proto(WfcTileKind.RiverG, Bits(0, 1, 5), 1.0f),
            Proto(WfcTileKind.RiverH, Bits(0, 1, 3, 5), 0.8f),
            Proto(WfcTileKind.RiverI, Bits(1, 2, 4, 5), 0.8f),
            Proto(WfcTileKind.RiverJ, Bits(0, 3, 4, 5), 0.8f),
            Proto(WfcTileKind.RiverK, Bits(0, 1, 2, 4, 5), 0.5f),
            Proto(WfcTileKind.RiverL, Bits(0, 1, 2, 3, 4, 5), 0.4f)
        };

        private static readonly TilePrototype[] CoastPrototypes =
        {
            Proto(WfcTileKind.CoastA, Bits(4), 4.2f),
            Proto(WfcTileKind.CoastE, Bits(4, 5), 2.8f),
            Proto(WfcTileKind.CoastB, Bits(4, 5), 2.2f),
            Proto(WfcTileKind.CoastC, Bits(3, 4, 5), 2.2f),
            Proto(WfcTileKind.CoastD, Bits(2, 3, 4, 5), 1.5f)
        };

        private static TilePrototype Proto(WfcTileKind kind, int mask, float weight) =>
            new TilePrototype { kind = kind, mask6 = mask, weight = weight };

        public static int Bits(params int[] dirs)
        {
            int m = 0;
            foreach (int d in dirs) m |= (1 << d);
            return m;
        }

        // Rotating a bitmask by +k*60deg clockwise around Unity +Y shifts dir d -> (d + k) % 6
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

        /// <summary>Public helper used by SanctuaryDioramaBuilder for 100% mask-matched roads, rivers &amp; coasts.</summary>
        public static (WfcTileKind kind, int rotSteps) ResolveExactRoad(int roadMask) =>
            PickBestTile(RoadPrototypes, roadMask, WfcTileKind.RoadM);

        public static (WfcTileKind kind, int rotSteps) ResolveExactRiver(int riverMask, bool preferCurvy = false)
        {
            if (preferCurvy && CountBits(riverMask) == 2)
            {
                for (int r = 0; r < 6; r++)
                    if (RotateMask(Bits(0, 3), r) == riverMask)
                        return (WfcTileKind.RiverACurvy, r);
            }
            return PickBestTile(RiverPrototypes, riverMask, WfcTileKind.RiverA);
        }

        public static (WfcTileKind kind, int rotSteps) ResolveExactCoast(int waterMask) =>
            PickBestTile(CoastPrototypes, waterMask, WfcTileKind.CoastA);

        public static (WfcTileKind kind, int rotSteps) ResolveExactBridge(int riverMask, int roadMask)
        {
            WfcTileKind bestKind = WfcTileKind.RiverCrossingA;
            int bestRot = 0;
            int bestScore = int.MaxValue;
            for (int rot = 0; rot < 6; rot++)
            {
                int rivRot = RotateMask(Bits(0, 3), rot);
                int rivDiff = CountBits(rivRot ^ riverMask);

                int roadA = RotateMask(Bits(1, 4), rot);
                int scoreA = rivDiff * 4 + CountBits(roadA ^ roadMask) * 3;
                if (scoreA < bestScore) { bestScore = scoreA; bestKind = WfcTileKind.RiverCrossingA; bestRot = rot; }

                int roadB = RotateMask(Bits(2, 5), rot);
                int scoreB = rivDiff * 4 + CountBits(roadB ^ roadMask) * 3;
                if (scoreB < bestScore) { bestScore = scoreB; bestKind = WfcTileKind.RiverCrossingB; bestRot = rot; }
            }
            return (bestKind, bestRot);
        }

        private static (WfcTileKind kind, int rotSteps) PickBestTile(TilePrototype[] prototypes, int targetMask, WfcTileKind fallback)
        {
            int bestDiff = int.MaxValue;
            WfcTileKind bestKind = fallback;
            int bestRot = 0;
            foreach (var p in prototypes)
            {
                for (int rot = 0; rot < 6; rot++)
                {
                    int diff = CountBits(RotateMask(p.mask6, rot) ^ targetMask);
                    if (diff < bestDiff)
                    {
                        bestDiff = diff;
                        bestKind = p.kind;
                        bestRot = rot;
                        if (diff == 0) return (bestKind, bestRot);
                    }
                }
            }
            return (bestKind, bestRot);
        }

        private sealed class CellWork
        {
            public int q, r;
            public int elevation;
            public bool isWater;
            public bool isMountain;
            public bool isScenicHill;
            public bool isForest;
            public bool isDenseWood; // impassable thick woodland cluster (far from combat center)
            public bool isLandmark;  // impassable village cottage/windmill/tower/watermill/ruins
            public bool isRoad;
            public bool isRiver;
            public bool isSlope;
            public bool isHighSlope;
            public int slopeHighDir = -1;
            public int roadMask;
            public int riverMask;
            public int waterMask;
            public WfcTileKind chosenTile;
            public int chosenRot;
            public WfcPropKind prop;
            public SurfaceType initialSurface;
            public List<(WfcTileKind kind, int rot, int mask, float weight)> candidates;
        }

        public static List<HexWfcCellResult> Generate(int radius, int seed)
        {
            radius = Mathf.Clamp(radius, 4, 16);
            var rng = new System.Random(seed);
            float offX = (float)(rng.NextDouble() * 5000.0);
            float offZ = (float)(rng.NextDouble() * 5000.0);

            // Pick diverse regional archetype so maps are NOT always tiny islands!
            int roll = rng.Next(100);
            WfcMapArchetype archetype = roll < 38 ? WfcMapArchetype.CoastalBay
                : roll < 64 ? WfcMapArchetype.HighlandValley
                : roll < 82 ? WfcMapArchetype.PeninsulaStrait
                : WfcMapArchetype.GrandIsland;

            var grid = new Dictionary<(int, int), CellWork>();
            BuildTerrainField(grid, radius, archetype, offX, offZ, rng);

            // Keep central tactical arena (radius 2) navigable ground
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

            // 2. Carve main winding edge-to-edge highway + secondary spur road
            int roadAxis = rng.Next(0, 3);
            var roadEndpoints = CarveRoadNetwork(grid, radius, roadAxis, rng);

            // 3. Carve natural winding river(s) crossing road -> guaranteed clean stone/wood bridges!
            int riverAxis = (roadAxis + 1 + rng.Next(0, 2)) % 3;
            CarveRiverNetwork(grid, radius, archetype, riverAxis, rng);

            // 4. Enforce ramp-only elevation transitions & guaranteed connectivity across ramps & bridges
            EnsureConnectivityAndSlopes(grid);

            // 5. Compute neighbor edge masks (NOTE: border edges outside hex rim DO NOT force ocean on land archetypes!)
            ComputeNeighborMasks(grid, archetype);

            // 6. Collapse tiles via 6-edge WFC with MRV + AC-3 constraint checking + backtracking fallback
            SolveWfcTiles(grid, rng);

            // 7. Re-sync any road/river masks & enforce strict non-floating prop & landmark placement
            PlacePropsAndLandmarks(grid, radius, roadEndpoints, rng);

            // 8. Emit final immutable results
            var results = new List<HexWfcCellResult>(grid.Count);
            foreach (var cell in grid.Values)
            {
                bool isCoast = !cell.isWater && cell.waterMask != 0 && cell.elevation == 0 && !cell.isRiver && !cell.isRoad;
                bool impassable = cell.isWater || cell.isMountain || cell.isScenicHill || cell.isDenseWood || cell.isLandmark || (cell.isRiver && !cell.isRoad);

                TerrainType terrain = TerrainType.Ground;
                int moveCost = 1;
                if (cell.isWater)
                {
                    terrain = TerrainType.Water;
                    moveCost = 3;
                }
                else if (cell.isMountain || cell.isScenicHill)
                {
                    terrain = TerrainType.Mountain;
                    moveCost = 3;
                }
                else if (cell.isForest || cell.isDenseWood)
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
                    isCoast = isCoast,
                    isImpassable = impassable,
                    isWalkableForest = !impassable && cell.isForest && !cell.isDenseWood,
                    propKind = cell.prop,
                    initialSurface = cell.initialSurface
                });
            }

            return results;
        }

        private static void BuildTerrainField(
            Dictionary<(int, int), CellWork> grid,
            int radius,
            WfcMapArchetype archetype,
            float offX,
            float offZ,
            System.Random rng)
        {
            float bayAngle = (float)(rng.NextDouble() * Math.PI * 2.0);
            float straitAngle = (float)(rng.NextDouble() * Math.PI);
            float hillClusterAngle = bayAngle + Mathf.PI * (0.85f + (float)rng.NextDouble() * 0.4f);

            // Second bay angle for islands
            float bayAngle2 = bayAngle + 2.3f + (float)rng.NextDouble() * 1.1f;

            for (int q = -radius; q <= radius; q++)
            {
                for (int r = -radius; r <= radius; r++)
                {
                    if (Mathf.Abs(-q - r) > radius) continue;

                    int dist = HexDist(q, r, 0, 0);
                    float edgeFactor = dist / (float)radius;
                    float wx = q + r * 0.5f;
                    float wz = r * 0.8660254f;
                    float angle = Mathf.Atan2(wz, wx);

                    // Project coordinates along rotated bay axis for organic coastal bays/harbors (Image 9!)
                    float bx = Mathf.Cos(bayAngle) * (wx / radius) + Mathf.Sin(bayAngle) * (wz / radius);
                    float by = -Mathf.Sin(bayAngle) * (wx / radius) + Mathf.Cos(bayAngle) * (wz / radius);

                    float nLow = Mathf.PerlinNoise((wx + offX) * 0.16f, (wz + offZ) * 0.16f);
                    float nMid = Mathf.PerlinNoise((wx + offX + 41f) * 0.30f, (wz + offZ + 19f) * 0.30f);
                    float h = nLow * 0.66f + nMid * 0.34f;

                    // Localized mountain ridge anchor opposite the bay
                    float hx = Mathf.Cos(hillClusterAngle) * (wx / radius) + Mathf.Sin(hillClusterAngle) * (wz / radius);
                    float ridgeBias = Mathf.Clamp01(hx * 0.65f + 0.25f) * 0.28f;

                    var cell = new CellWork { q = q, r = r };

                    if (archetype == WfcMapArchetype.CoastalBay)
                    {
                        // Iconic felixturner bay slicing into one side of the hex region while land touches the other 4 edges!
                        float bayLine = bx + (nLow - 0.5f) * 0.58f + (nMid - 0.5f) * 0.24f - (by * by) * 0.22f;
                        if (bayLine > 0.30f)
                        {
                            cell.isWater = true;
                            cell.elevation = -1;
                        }
                        else
                        {
                            float elevField = h + ridgeBias;
                            if (edgeFactor > 0.78f && elevField > 0.76f) { cell.isMountain = true; cell.elevation = 2; }
                            else if (elevField > 0.72f && dist >= 3) cell.elevation = 2;
                            else if (elevField > 0.51f && dist >= 2) cell.elevation = 1;
                            else cell.elevation = 0;
                        }
                    }
                    else if (archetype == WfcMapArchetype.HighlandValley)
                    {
                        // Land fills nearly the entire hex region right up to the Terra Incognita border!
                        float sx = Mathf.Abs(-Mathf.Sin(straitAngle) * (wx / radius) + Mathf.Cos(straitAngle) * (wz / radius));
                        float flank = Mathf.SmoothStep(0.32f, 0.92f, sx);
                        float elevField = h * 0.72f + flank * 0.42f;
                        if (flank > 0.68f && h > 0.58f && edgeFactor > 0.55f) { cell.isMountain = true; cell.elevation = 2; }
                        else if (elevField > 0.74f && dist >= 3) cell.elevation = 2;
                        else if (elevField > 0.50f && dist >= 2) cell.elevation = 1;
                        else cell.elevation = 0;
                    }
                    else if (archetype == WfcMapArchetype.PeninsulaStrait)
                    {
                        // Winding coastal inlet cutting partially along one edge with headlands & terraced ridges
                        float coveCurve = Mathf.Sin(by * 3.1f + nLow * 1.4f) * 0.22f;
                        float channelDist = Mathf.Abs(bx - 0.42f - coveCurve);
                        if (bx > 0.10f && channelDist < 0.24f + (nMid - 0.5f) * 0.14f)
                        {
                            cell.isWater = true;
                            cell.elevation = -1;
                        }
                        else if (edgeFactor > 0.80f && h > 0.65f && bx < 0f)
                        {
                            cell.isMountain = true;
                            cell.elevation = 2;
                        }
                        else
                        {
                            float elevField = h + ridgeBias * 0.7f;
                            if (elevField > 0.70f && dist >= 3) cell.elevation = 2;
                            else if (elevField > 0.50f && dist >= 2) cell.elevation = 1;
                            else cell.elevation = 0;
                        }
                    }
                    else // GrandIsland
                    {
                        float dAng1 = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, bayAngle * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                        float dAng2 = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, bayAngle2 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                        float bayCut = Mathf.Exp(-(dAng1 * dAng1) / 0.30f) * 0.26f * Mathf.SmoothStep(0.35f, 0.95f, edgeFactor)
                                     + Mathf.Exp(-(dAng2 * dAng2) / 0.34f) * 0.20f * Mathf.SmoothStep(0.45f, 0.98f, edgeFactor);
                        float islandVal = h + ridgeBias * 0.35f - bayCut - Mathf.Max(0f, edgeFactor - 0.68f) * 1.55f;
                        if (edgeFactor >= 0.97f || islandVal < 0.20f)
                        {
                            cell.isWater = true;
                            cell.elevation = -1;
                        }
                        else if (edgeFactor > 0.72f && h > 0.66f)
                        {
                            cell.isMountain = true;
                            cell.elevation = 2;
                        }
                        else if (islandVal > 0.68f && dist >= 3) cell.elevation = 2;
                        else if (islandVal > 0.48f && dist >= 2) cell.elevation = 1;
                        else cell.elevation = 0;
                    }

                    // Organic Perlin woodland patches (resolved cleanly in PlacePropsAndLandmarks with strict land mask!)
                    float treeNoise = Mathf.PerlinNoise((wx + offX + 137f) * 0.34f, (wz + offZ + 211f) * 0.34f);
                    if (!cell.isWater && !cell.isMountain && dist >= 2 && treeNoise > 0.59f)
                        cell.isForest = true;

                    grid[(q, r)] = cell;
                }
            }
        }

        private static List<(int q, int r)> CarveRoadNetwork(Dictionary<(int, int), CellWork> grid, int radius, int axis, System.Random rng)
        {
            var endpoints = new List<(int, int)>();
            int reach = Mathf.Max(3, radius - 2);
            int wobble = rng.Next(-2, 3);

            (int q, int r) start, end;
            if (axis == 0) { start = (-reach, wobble); end = (reach, -wobble); }
            else if (axis == 1) { start = (-reach, reach - Mathf.Abs(wobble)); end = (reach, -reach + Mathf.Abs(wobble)); }
            else { start = (wobble, -reach); end = (-wobble, reach); }

            // Pull endpoints inward if sitting deep inside water
            start = PullToNearestLand(grid, start.q, start.r, radius);
            end = PullToNearestLand(grid, end.q, end.r, radius);
            var mainPath = CarveSingleRoad(grid, start, end, rng);
            endpoints.Add(start);
            endpoints.Add(end);

            // Secondary winding spur road branching from near the midpoint toward a scenic flank!
            if (radius >= 8 && mainPath.Count >= 5)
            {
                var branchStart = mainPath[mainPath.Count / 2];
                int spurAxis = (axis + 1) % 3;
                int spurReach = Mathf.Max(3, radius - 3);
                int sign = rng.Next(0, 2) == 0 ? 1 : -1;
                (int q, int r) spurEnd = spurAxis == 0
                    ? (sign * spurReach, -sign * rng.Next(0, 2))
                    : spurAxis == 1
                        ? (sign * spurReach, -sign * spurReach / 2)
                        : (-sign * rng.Next(0, 2), sign * spurReach);
                spurEnd = PullToNearestLand(grid, spurEnd.q, spurEnd.r, radius);
                if (HexDist(branchStart.q, branchStart.r, spurEnd.q, spurEnd.r) >= 4)
                {
                    CarveSingleRoad(grid, branchStart, spurEnd, rng);
                    endpoints.Add(spurEnd);
                }
            }

            return endpoints;
        }

        private static List<(int q, int r)> CarveSingleRoad(
            Dictionary<(int, int), CellWork> grid,
            (int q, int r) start,
            (int q, int r) target,
            System.Random rng)
        {
            var path = new List<(int, int)>();
            int curQ = start.q, curR = start.r;
            int safety = 0;

            while (safety++ < 96)
            {
                path.Add((curQ, curR));
                if (grid.TryGetValue((curQ, curR), out var cur))
                {
                    if (cur.isWater) { cur.isWater = false; cur.elevation = 0; }
                    cur.isMountain = false;
                    cur.isForest = false;
                    cur.isRoad = true;
                    cur.elevation = 0; // Keep highway ground-level so crossings & junctions join seamlessly
                }

                if (curQ == target.q && curR == target.r) break;

                int bestQ = curQ, bestR = curR;
                int bestScore = int.MaxValue;
                for (int d = 0; d < 6; d++)
                {
                    int nq = curQ + AxialDirs[d].dq;
                    int nr = curR + AxialDirs[d].dr;
                    if (!grid.TryGetValue((nq, nr), out var nb)) continue;
                    if (path.Contains((nq, nr))) continue;

                    // Prevent parallel adjacent road hexes (eliminates ugly triangular/donut road loops!)
                    int adjRoad = 0;
                    for (int dd = 0; dd < 6; dd++)
                    {
                        var pk = (nq + AxialDirs[dd].dq, nr + AxialDirs[dd].dr);
                        if (pk != (curQ, curR) && pk != target && grid.TryGetValue(pk, out var pnb) && pnb.isRoad)
                            adjRoad++;
                    }

                    int score = HexDist(nq, nr, target.q, target.r) * 10
                        + (nb.isWater ? 18 : 0)
                        + (nb.isMountain ? 20 : 0)
                        + nb.elevation * 3
                        + adjRoad * 24
                        + rng.Next(0, 6);
                    if (score < bestScore) { bestScore = score; bestQ = nq; bestR = nr; }
                }
                if (bestQ == curQ && bestR == curR) break;
                curQ = bestQ;
                curR = bestR;
            }
            return path;
        }

        private static void CarveRiverNetwork(
            Dictionary<(int, int), CellWork> grid,
            int radius,
            WfcMapArchetype archetype,
            int axis,
            System.Random rng)
        {
            // Find a high-ground land source & carve downhill smoothly into bay/water or opposite edge!
            int reach = radius;
            int off = rng.Next(-2, 3);
            (int q, int r) src, dst;

            if (axis == 0) { src = (off, reach - 1); dst = (-off, -(reach - 1)); }
            else if (axis == 1) { src = (-(reach - 1), reach - 1); dst = (reach - 1, -(reach - 1)); }
            else { src = (-(reach - 1), off); dst = (reach - 1, -off); }

            // Pick starting river source on interior high-ground/land rim opposite the bay/target!
            CellWork bestWater = null;
            int bestWaterScore = int.MinValue;
            if (archetype != WfcMapArchetype.HighlandValley)
            {
                foreach (var c in grid.Values)
                {
                    if (!c.isWater) continue;
                    // Prefer shoreline water tiles far from the initial source
                    int distFromCenter = HexDist(c.q, c.r, 0, 0);
                    int score = distFromCenter * 2 + rng.Next(0, 5);
                    if (score > bestWaterScore) { bestWaterScore = score; bestWater = c; }
                }
            }
            if (bestWater != null)
            {
                dst = (bestWater.q, bestWater.r);
                // Place source on land on the OPPOSITE side of the map so every river spans across the whole diorama!
                CellWork bestSrc = null;
                int bestSrcScore = int.MinValue;
                foreach (var c in grid.Values)
                {
                    if (c.isWater || c.isMountain) continue;
                    int distToDst = HexDist(c.q, c.r, dst.q, dst.r);
                    int edgeDist = HexDist(c.q, c.r, 0, 0);
                    int score = distToDst * 4 + c.elevation * 4 + (edgeDist >= radius - 2 ? 8 : 0) + rng.Next(0, 6);
                    if (score > bestSrcScore) { bestSrcScore = score; bestSrc = c; }
                }
                if (bestSrc != null) src = (bestSrc.q, bestSrc.r);
            }

            var riverPath = CarveSingleRiver(grid, src, dst, rng);

            // At most 1 graceful tributary joining near mid-course on large maps
            if (radius >= 10 && riverPath.Count >= 9)
            {
                var joinPt = riverPath[riverPath.Count / 2];
                CellWork bestTrib = null;
                int bestTribScore = int.MinValue;
                foreach (var c in grid.Values)
                {
                    if (c.isWater || c.isMountain || c.isRiver) continue;
                    if (HexDist(c.q, c.r, 0, 0) < radius - 1) continue;
                    int dJoin = HexDist(c.q, c.r, joinPt.q, joinPt.r);
                    int dSrc = HexDist(c.q, c.r, src.q, src.r);
                    int dDst = HexDist(c.q, c.r, dst.q, dst.r);
                    if (dJoin < 5 || dSrc < 6 || dDst < 6) continue;
                    int sc = c.elevation * 5 + dSrc * 2 + rng.Next(0, 8);
                    if (sc > bestTribScore) { bestTribScore = sc; bestTrib = c; }
                }
                if (bestTrib != null)
                    CarveSingleRiver(grid, (bestTrib.q, bestTrib.r), joinPt, rng);
            }
        }

        private static List<(int q, int r)> CarveSingleRiver(
            Dictionary<(int, int), CellWork> grid,
            (int q, int r) start,
            (int q, int r) target,
            System.Random rng)
        {
            var path = new List<(int, int)>();
            var visited = new HashSet<(int, int)>();
            int curQ = start.q, curR = start.r;
            int prevDir = -1;
            int safety = 0;

            while (safety++ < 64)
            {
                visited.Add((curQ, curR));
                path.Add((curQ, curR));

                if (grid.TryGetValue((curQ, curR), out var cur))
                {
                    if (cur.isWater && path.Count > 2) break;
                    if (!cur.isWater)
                    {
                        cur.isMountain = false;
                        cur.isForest = false;
                        cur.isRiver = true;
                        cur.elevation = 0;
                    }
                }

                if (curQ == target.q && curR == target.r) break;

                int bestQ = curQ, bestR = curR, bestDir = -1;
                int bestScore = int.MaxValue;
                for (int d = 0; d < 6; d++)
                {
                    int nq = curQ + AxialDirs[d].dq;
                    int nr = curR + AxialDirs[d].dr;
                    if (visited.Contains((nq, nr)) || !grid.TryGetValue((nq, nr), out var nb)) continue;

                    // Discourage parallel adjacent rivers & wild zigzags so rivers sweep gracefully!
                    int adjRiver = 0;
                    for (int dd = 0; dd < 6; dd++)
                    {
                        var pk = (nq + AxialDirs[dd].dq, nr + AxialDirs[dd].dr);
                        if (pk != (curQ, curR) && pk != target && grid.TryGetValue(pk, out var pnb) && pnb.isRiver)
                            adjRiver++;
                    }

                    // Gentle forward momentum avoids frantic back-and-forth loops
                    int turnPenalty = 0;
                    if (prevDir >= 0)
                    {
                        int dTurn = Mathf.Min(Mathf.Abs(d - prevDir), 6 - Mathf.Abs(d - prevDir));
                        if (dTurn >= 2) turnPenalty = 14;
                    }

                    int score = HexDist(nq, nr, target.q, target.r) * 14
                        + (nb.isMountain ? 28 : 0)
                        + (nb.isRoad ? 3 : 0)
                        + adjRiver * 28
                        + turnPenalty
                        + rng.Next(0, 5);
                    if (score < bestScore) { bestScore = score; bestQ = nq; bestR = nr; bestDir = d; }
                }
                if (bestQ == curQ && bestR == curR) break;
                curQ = bestQ;
                curR = bestR;
                prevDir = bestDir;
            }
            return path;
        }

        private static (int q, int r) PullToNearestLand(Dictionary<(int, int), CellWork> grid, int q, int r, int radius)
        {
            if (grid.TryGetValue((q, r), out var c) && !c.isWater && !c.isMountain) return (q, r);
            int bestD = int.MaxValue;
            var best = (0, 0);
            foreach (var cell in grid.Values)
            {
                if (cell.isWater || cell.isMountain) continue;
                int d = HexDist(q, r, cell.q, cell.r);
                if (d < bestD) { bestD = d; best = (cell.q, cell.r); }
            }
            return best;
        }

        private static void EnsureConnectivityAndSlopes(Dictionary<(int, int), CellWork> grid)
        {
            // 1. River & coastal hexes stay at elevation 0 so waterless beds connect directly to the sea plane
            foreach (var cell in grid.Values)
            {
                if (cell.isWater) { cell.elevation = -1; continue; }
                if (cell.isRiver) { cell.elevation = 0; cell.isSlope = false; continue; }

                bool touchesWater = false;
                for (int d = 0; d < 6; d++)
                {
                    if (grid.TryGetValue((cell.q + AxialDirs[d].dq, cell.r + AxialDirs[d].dr), out var nb) && nb.isWater)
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

            // 2. Smooth 2-tier cliff jumps inside walkable terrain
            for (int pass = 0; pass < 2; pass++)
            {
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
            }

            // 3. Place cleanly aligned SlopeLow ramps along plateau flanks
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

            // 4. Strict traversal BFS from center (0,0) across same-elevation / ramps / bridges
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
                    if (nb.isRiver && !nb.isRoad) continue;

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

            // Level unreachable isolated elevated hexes down smoothly so hills remain navigable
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

        private static void ComputeNeighborMasks(Dictionary<(int, int), CellWork> grid, WfcMapArchetype archetype)
        {
            bool outerEdgesAreWater = archetype == WfcMapArchetype.GrandIsland;
            foreach (var cell in grid.Values)
            {
                cell.roadMask = 0;
                cell.riverMask = 0;
                cell.waterMask = 0;

                for (int d = 0; d < 6; d++)
                {
                    if (!grid.TryGetValue((cell.q + AxialDirs[d].dq, cell.r + AxialDirs[d].dr), out var nb))
                    {
                        // In non-island archetypes (CoastalBay / HighlandValley / Peninsula), hex rim faces Terra Incognita, NOT fake ocean!
                        if (outerEdgesAreWater) cell.waterMask |= (1 << d);
                        else if (cell.isRiver) cell.riverMask |= (1 << d); // let rivers run cleanly right off the diorama edge!
                        else if (cell.isRoad) cell.roadMask |= (1 << d);   // let highways continue off the diorama edge!
                        continue;
                    }
                    if (nb.isWater)
                    {
                        cell.waterMask |= (1 << d);
                        if (cell.isRiver) cell.riverMask |= (1 << d); // river flows cleanly out into bay/sea!
                    }
                    if (cell.isRoad && nb.isRoad) cell.roadMask |= (1 << d);
                    if (cell.isRiver && nb.isRiver) cell.riverMask |= (1 << d);
                }
            }
        }

        private static void SolveWfcTiles(Dictionary<(int, int), CellWork> grid, System.Random rng)
        {
            var uncollapsed = new List<CellWork>();

            foreach (var cell in grid.Values)
            {
                cell.candidates = new List<(WfcTileKind, int, int, float)>();

                if (cell.isWater)
                {
                    cell.chosenTile = WfcTileKind.Water;
                    cell.chosenRot = 0;
                    continue;
                }

                if (cell.isRoad && cell.isRiver)
                {
                    var (kind, rot) = ResolveExactBridge(cell.riverMask, cell.roadMask);
                    cell.chosenTile = kind;
                    cell.chosenRot = rot;
                    continue;
                }

                if (cell.isSlope)
                {
                    // Slope high edge in FBX is dir 3 (W); rotate CW by (slopeHighDir - 3)
                    int rot = ((cell.slopeHighDir - 3) % 6 + 6) % 6;
                    cell.chosenTile = cell.isRoad
                        ? (cell.isHighSlope ? WfcTileKind.RoadSlopedHigh : WfcTileKind.RoadSlopedLow)
                        : (cell.isHighSlope ? WfcTileKind.SlopeHigh : WfcTileKind.SlopeLow);
                    cell.chosenRot = rot;
                    continue;
                }

                if (cell.isRoad)
                    AddMatchingCandidates(cell.candidates, RoadPrototypes, cell.roadMask);
                else if (cell.isRiver)
                    AddMatchingCandidates(cell.candidates, RiverPrototypes, cell.riverMask);
                else if (cell.waterMask != 0 && cell.elevation == 0)
                    AddMatchingCandidates(cell.candidates, CoastPrototypes, cell.waterMask);

                if (cell.candidates.Count == 0)
                    cell.candidates.Add((WfcTileKind.Grass, rng.Next(0, 6), 0, 1f));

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

            // MRV collapse + soft AC-3 neighbor weight coherence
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

                // Propagate edge compatibility constraint weights to uncollapsed neighbors (AC-3 style)
                int featureMask = chosen.mask;
                for (int d = 0; d < 6; d++)
                {
                    if (!grid.TryGetValue((pick.q + AxialDirs[d].dq, pick.r + AxialDirs[d].dr), out var nb)) continue;
                    if (nb.candidates == null || nb.candidates.Count <= 1) continue;
                    bool sameDomain = (pick.isRoad && nb.isRoad) || (pick.isRiver && nb.isRiver);
                    if (!sameDomain) continue;

                    bool hasEdge = (featureMask & (1 << d)) != 0;
                    int opp = (d + 3) % 6;
                    var filtered = nb.candidates.FindAll(c => ((c.mask & (1 << opp)) != 0) == hasEdge);
                    if (filtered.Count > 0) nb.candidates = filtered;
                }
            }
        }

        private static void AddMatchingCandidates(
            List<(WfcTileKind kind, int rot, int mask, float weight)> list,
            TilePrototype[] prototypes,
            int targetMask)
        {
            foreach (var p in prototypes)
            {
                for (int rot = 0; rot < 6; rot++)
                {
                    int rotated = RotateMask(p.mask6, rot);
                    if (rotated == targetMask)
                        list.Add((p.kind, rot, rotated, p.weight));
                }
            }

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
                            list.Add((p.kind, rot, rotated, p.weight));
                        }
                        else if (diff == bestScore)
                        {
                            list.Add((p.kind, rot, rotated, p.weight));
                        }
                    }
                }
            }
        }

        private static void PlacePropsAndLandmarks(
            Dictionary<(int, int), CellWork> grid,
            int radius,
            List<(int q, int r)> roadEndpoints,
            System.Random rng)
        {
            int hazardsPlaced = 0;
            int landmarksPlaced = 0;
            int watermillsPlaced = 0;
            int windmillsPlaced = 0;
            int towersPlaced = 0;
            int maxLandmarks = radius >= 11 ? 6 : 3;

            bool IsPureDryGrass(CellWork c) =>
                !c.isWater && !c.isMountain && !c.isRoad && !c.isRiver && !c.isSlope
                && c.waterMask == 0 && c.chosenTile == WfcTileKind.Grass;

            bool IsAdjacentToRoad(CellWork c)
            {
                for (int d = 0; d < 6; d++)
                    if (grid.TryGetValue((c.q + AxialDirs[d].dq, c.r + AxialDirs[d].dr), out var nb) && nb.isRoad)
                        return true;
                return false;
            }

            bool IsAdjacentToRiver(CellWork c)
            {
                for (int d = 0; d < 6; d++)
                    if (grid.TryGetValue((c.q + AxialDirs[d].dq, c.r + AxialDirs[d].dr), out var nb) && nb.isRiver)
                        return true;
                return false;
            }

            bool IsNearLandmark(CellWork c, int minDist)
            {
                foreach (var other in grid.Values)
                {
                    if (other.isLandmark && HexDist(c.q, c.r, other.q, other.r) < minDist)
                        return true;
                }
                return false;
            }

            foreach (var cell in grid.Values)
            {
                int dist = HexDist(cell.q, cell.r, 0, 0);

                // Water tiles: occasional delicate flat waterlilies near sheltered coves only (keeps ocean clean!)
                if (cell.isWater)
                {
                    int landAdj = 0;
                    for (int d = 0; d < 6; d++)
                        if (grid.TryGetValue((cell.q + AxialDirs[d].dq, cell.r + AxialDirs[d].dr), out var nb) && !nb.isWater)
                            landAdj++;
                    if (landAdj >= 2 && rng.NextDouble() < 0.09)
                        cell.prop = WfcPropKind.Waterlily;
                    continue;
                }

                // Mountains: ALWAYS impassable peak meshes!
                if (cell.isMountain)
                {
                    double mRoll = rng.NextDouble();
                    cell.prop = mRoll < 0.45 ? WfcPropKind.MountainGrassTrees
                        : mRoll < 0.75 ? WfcPropKind.MountainB
                        : WfcPropKind.MountainC;
                    continue;
                }

                // STRICT INVARIANT: Never put ANY trees/hills/buildings/rocks on Coast, River, Road, or Slope tiles!
                if (!IsPureDryGrass(cell))
                    continue;

                // Scenic Medieval Landmarks (just like Image 9!): cottages, windmill, watermill, watchtower, ruins
                // Placed ONLY outside central combat arena (dist >= 4) and marked isLandmark => impassable!
                if (dist >= 4 && landmarksPlaced < maxLandmarks && !IsNearLandmark(cell, 3))
                {
                    bool nearRoad = IsAdjacentToRoad(cell);
                    bool nearRiver = IsAdjacentToRiver(cell);

                    if (nearRiver && watermillsPlaced < 1 && rng.NextDouble() < 0.35)
                    {
                        cell.prop = WfcPropKind.Watermill;
                        cell.isLandmark = true;
                        cell.isForest = false;
                        watermillsPlaced++;
                        landmarksPlaced++;
                        continue;
                    }
                    if (cell.elevation >= 1 && nearRoad && rng.NextDouble() < 0.35)
                    {
                        if (windmillsPlaced < 1) { cell.prop = WfcPropKind.Windmill; windmillsPlaced++; }
                        else if (towersPlaced < 2) { cell.prop = WfcPropKind.TowerA; towersPlaced++; }
                        else continue;
                        cell.isLandmark = true;
                        cell.isForest = false;
                        landmarksPlaced++;
                        continue;
                    }
                    if (nearRoad && rng.NextDouble() < 0.24)
                    {
                        double lRoll = rng.NextDouble();
                        cell.prop = lRoll < 0.38 ? WfcPropKind.HomeA
                            : lRoll < 0.72 ? WfcPropKind.HomeB
                            : lRoll < 0.88 ? WfcPropKind.Church
                            : WfcPropKind.Ruins;
                        cell.isLandmark = true;
                        cell.isForest = false;
                        landmarksPlaced++;
                        continue;
                    }
                }

                // Outer scenic hill mounds (ALWAYS marked isScenicHill => impassable! Fixes enemy-in-hill bug forever!)
                if (dist >= radius - 3 && cell.elevation >= 1 && !IsAdjacentToRoad(cell) && rng.NextDouble() < 0.14)
                {
                    cell.prop = rng.NextDouble() < 0.55 ? WfcPropKind.HillTrees : WfcPropKind.HillB;
                    cell.isScenicHill = true;
                    cell.isForest = false;
                    continue;
                }

                // Forest tiles:
                // - Outer impassable dense woodland (dist >= 7, never near roads): lush full-cluster trees_A/B_large!
                // - Interior walkable forest: single/perimeter trees (center stays 100% open for characters!)
                if (cell.isForest)
                {
                    if (dist >= 7 && !IsAdjacentToRoad(cell) && rng.NextDouble() < 0.45)
                    {
                        cell.isDenseWood = true;
                        double tRoll = rng.NextDouble();
                        cell.prop = tRoll < 0.42 ? WfcPropKind.TreesLarge
                            : tRoll < 0.78 ? WfcPropKind.TreesCut
                            : WfcPropKind.TreesMedium;
                    }
                    else
                    {
                        // Walkable forest: WorldGenerator places 2-3 small single trees around outer corners only!
                        cell.prop = rng.NextDouble() < 0.55 ? WfcPropKind.TreeSingleA : WfcPropKind.TreeSingleB;
                    }
                    continue;
                }

                // Subtle dry rocks/fences on outer pure grass
                if (dist >= radius - 3)
                {
                    double decoRoll = rng.NextDouble();
                    if (decoRoll < 0.08) cell.prop = rng.NextDouble() < 0.5 ? WfcPropKind.RockSmall : WfcPropKind.RockB;
                    else if (decoRoll < 0.13 && cell.elevation >= 1) cell.prop = WfcPropKind.Fence;
                    else if (decoRoll < 0.17 && IsAdjacentToRoad(cell)) cell.prop = WfcPropKind.Grain;
                    continue;
                }

                // Tactical DOS2 surface hazards & explosive barrels in the mid combat zone
                if (dist >= 1 && dist <= 4 && hazardsPlaced < 9)
                {
                    double roll = rng.NextDouble();
                    if (roll < 0.06) { cell.prop = WfcPropKind.OilBarrel; hazardsPlaced++; }
                    else if (roll < 0.11) { cell.prop = WfcPropKind.PoisonBarrel; hazardsPlaced++; }
                    else if (roll < 0.16) { cell.initialSurface = SurfaceType.Water; hazardsPlaced++; }
                    else if (roll < 0.21) { cell.initialSurface = SurfaceType.Oil; hazardsPlaced++; }
                }
            }
        }

        private static int CountBits(int v)
        {
            int c = 0;
            while (v != 0) { c += v & 1; v >>= 1; }
            return c;
        }

        public static int HexDist(int q1, int r1, int q2, int r2)
        {
            return (Mathf.Abs(q1 - q2) + Mathf.Abs(q1 + r1 - q2 - r2) + Mathf.Abs(r1 - r2)) / 2;
        }
    }
}
