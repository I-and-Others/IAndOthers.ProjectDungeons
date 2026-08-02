using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Static registry of all hex cells in the current scene (built by
    /// WorldGenerator). Replaces the O(n) FindObjectsOfType neighbor lookups
    /// that used to run per pathfinding step.
    /// </summary>
    public static class HexGrid
    {
        private static readonly Dictionary<(int q, int r), HexCell> cells = new Dictionary<(int, int), HexCell>();

        public static int Count => cells.Count;

        public static void Register(HexCell cell)
        {
            if (cell == null) return;
            cells[(cell.q, cell.r)] = cell;
        }

        public static void Unregister(HexCell cell)
        {
            if (cell == null) return;
            cells.Remove((cell.q, cell.r));
        }

        public static void Clear()
        {
            cells.Clear();
        }

        public static HexCell Get(int q, int r)
        {
            return cells.TryGetValue((q, r), out var cell) ? cell : null;
        }

        /// <summary>The six axial neighbors (missing cells return null).</summary>
        public static List<HexCell> GetNeighbors(HexCell cell)
        {
            var neighbors = new List<HexCell>(6);
            if (cell == null) return neighbors;

            // Axial hex directions
            AddNeighbor(neighbors, cell.q + 1, cell.r);       // Right
            AddNeighbor(neighbors, cell.q + 1, cell.r - 1);   // Bottom Right
            AddNeighbor(neighbors, cell.q, cell.r - 1);       // Bottom Left
            AddNeighbor(neighbors, cell.q - 1, cell.r);       // Left
            AddNeighbor(neighbors, cell.q - 1, cell.r + 1);   // Top Left
            AddNeighbor(neighbors, cell.q, cell.r + 1);       // Top Right
            return neighbors;
        }

        /// <summary>All registered cells (used by the world generator / debug).</summary>
        public static IEnumerable<HexCell> All()
        {
            return cells.Values;
        }

        private static void AddNeighbor(List<HexCell> neighbors, int q, int r)
        {
            var neighbor = Get(q, r);
            if (neighbor != null) neighbors.Add(neighbor);
        }
    }
}
