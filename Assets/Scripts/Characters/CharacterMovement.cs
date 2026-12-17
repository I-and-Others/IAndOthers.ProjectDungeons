using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using ProjectDungeons.RPG;

[RequireComponent(typeof(Character))]
public class CharacterMovement : MonoBehaviour
{
    private Character character;
    private List<HexCell> currentPath = new List<HexCell>();
    private bool isMoving = false;
    public bool IsMoving => isMoving;

    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private float rotationSpeed = 12f;
    [SerializeField] private float accelerationTime = 0.12f;

    private Vector3 moveDirection;
    private Dictionary<HexCell, int> pathCosts = new Dictionary<HexCell, int>();
    private Dictionary<HexCell, HexCell> cameFrom = new Dictionary<HexCell, HexCell>();

    private CharacterAnimator characterAnimator;

    private void Start()
    {
        character = GetComponent<Character>();
        // NOTE: character initialization is owned by the spawn flow
        // (WorldSettingManager applies data + PartyMemberState). Do not call
        // InitializeCharacter() here — it would wipe persisted state.
        characterAnimator = GetComponent<CharacterAnimator>();
        if (characterAnimator == null)
        {
            Debug.LogError("CharacterAnimator component not found!");
        }
        GameManager.Instance.onTurnStart.AddListener(OnTurnStart);
    }

    private void OnTurnStart()
    {
        if (character == GameManager.Instance.GetActiveCharacter())
        {
            // Debug.Log($"Turn started for {character.data.characterName} with {character.MovementPoints} movement points");
            ShowMovementRange();
        }
    }

    public void ShowMovementRange()
    {
        var reachableCells = FindReachableCells();
        // Here you would highlight these cells
        // Implementation depends on your highlighting system
    }

    public List<HexCell> FindReachableCells()
    {
        if (character == null || character.CurrentTile == null)
        {
            Debug.LogWarning("Character or CurrentTile is null in FindReachableCells");
            return new List<HexCell>();
        }

        // Dijkstra-style BFS honoring per-hex movement costs (ice/forest cost more)
        var reachable = new List<HexCell>();
        var bestCost = new Dictionary<HexCell, int>();
        var queue = new Queue<(HexCell cell, int cost)>();

        queue.Enqueue((character.CurrentTile, 0));
        bestCost[character.CurrentTile] = 0;

        while (queue.Count > 0)
        {
            var (current, cost) = queue.Dequeue();
            reachable.Add(current);

            foreach (var neighbor in HexGrid.GetNeighbors(current))
            {
                if (!current.CanStepTo(neighbor)) continue;

                int stepCost = neighbor.EffectiveMovementCost;
                if (neighbor.elevation > current.elevation && !current.isSlope && !neighbor.isSlope)
                    stepCost += 1; // climbing a non-ramp step costs +1 MP
                int newCost = cost + stepCost;
                if (newCost > character.MovementPoints) continue;
                if (bestCost.TryGetValue(neighbor, out int known) && known <= newCost) continue;

                bestCost[neighbor] = newCost;
                queue.Enqueue((neighbor, newCost));
            }
        }

        return reachable;
    }

    private bool IsWalkable(HexCell cell)
    {
        return cell != null && cell.IsWalkable;
    }

    private List<HexCell> GetNeighbors(HexCell cell)
    {
        // Fast static-registry lookup (was FindObjectsOfType per neighbor — O(n) hot path)
        return HexGrid.GetNeighbors(cell);
    }

    private List<HexCell> FindPath(HexCell start, HexCell goal)
    {
        if (!IsWalkable(goal)) return null;

        var frontier = new PriorityQueue<HexCell>();
        frontier.Enqueue(start, 0);

        cameFrom.Clear();
        pathCosts.Clear();

        cameFrom[start] = null;
        pathCosts[start] = 0;

        while (frontier.Count > 0)
        {
            var currentCell = frontier.Dequeue();

            if (currentCell == goal)
            {
                break;
            }

            foreach (var next in GetNeighbors(currentCell))
            {
                if (!currentCell.CanStepTo(next)) continue;

                int stepCost = next.EffectiveMovementCost;
                if (next.elevation > currentCell.elevation && !currentCell.isSlope && !next.isSlope)
                    stepCost += 1;
                int newCost = pathCosts[currentCell] + stepCost;
                if (!pathCosts.ContainsKey(next) || newCost < pathCosts[next])
                {
                    pathCosts[next] = newCost;
                    int priority = newCost + HexDistance(next, goal);
                    frontier.Enqueue(next, priority);
                    cameFrom[next] = currentCell;
                }
            }
        }

        // If we couldn't reach the goal
        if (!cameFrom.ContainsKey(goal))
            return null;

        // Reconstruct path
        var path = new List<HexCell>();
        var current = goal;

        while (current != start)
        {
            path.Add(current);
            current = cameFrom[current];
        }
        path.Reverse();

        return path;
    }

    private int HexDistance(HexCell a, HexCell b)
    {
        return (Mathf.Abs(a.q - b.q) 
                + Mathf.Abs(a.q + a.r - b.q - b.r)
                + Mathf.Abs(a.r - b.r)) / 2;
    }

    public void MoveTo(HexCell targetCell)
    {
        if (isMoving || character != GameManager.Instance.GetActiveCharacter())
        {
            // Debug.Log("Cannot move: Either already moving or not active character");
            return;
        }

        var path = FindPath(character.CurrentTile, targetCell);
        if (path == null)
        {
            // Debug.Log("No valid path found to target cell");
            return;
        }

        // The path is only affordable if its total movement cost fits the budget
        int totalCost = 0;
        var prev = character.CurrentTile;
        foreach (var cell in path)
        {
            totalCost += cell.EffectiveMovementCost;
            if (prev != null && cell.elevation > prev.elevation && !prev.isSlope && !cell.isSlope)
                totalCost += 1;
            prev = cell;
        }
        if (totalCost > character.MovementPoints)
        {
            return;
        }

        // Debug.Log($"Starting movement along path of {path.Count} steps");
        StartCoroutine(FollowPath(path));
    }

    private System.Collections.IEnumerator FollowPath(List<HexCell> path)
    {
        // Debug.Log("FollowPath started");
        isMoving = true;
        currentPath = path;

        for (int stepIdx = 0; stepIdx < path.Count; stepIdx++)
        {
            var cell = path[stepIdx];
            bool isFirst = stepIdx == 0;
            bool isLast = stepIdx == path.Count - 1;

            Vector3 startPos = transform.position;
            Vector3 targetPos = cell.SurfaceWorldPosition;
            Vector3 flatDir = new Vector3(targetPos.x - startPos.x, 0f, targetPos.z - startPos.z);
            moveDirection = flatDir.sqrMagnitude > 0.001f ? flatDir.normalized : transform.forward;

            characterAnimator.UpdateMoveDirection(moveDirection);

            float distance = Vector3.Distance(startPos, targetPos);
            float duration = Mathf.Max(0.12f, distance / Mathf.Max(1.5f, moveSpeed));
            float t = 0f;
            Vector3 previousFramePos = startPos;
            bool elevationJump = Mathf.Abs(targetPos.y - startPos.y) > 0.15f;

            while (t < 1f)
            {
                t += Time.deltaTime / duration;
                float u = Mathf.Clamp01(t);

                // Smooth ease-in only on first step, cruise continuously across intermediate hexes, ease-out on last step
                float eased;
                if (isFirst && isLast)
                    eased = Mathf.SmoothStep(0f, 1f, u);
                else if (isFirst)
                    eased = u < 0.35f ? Mathf.Lerp(0f, 0.35f, Mathf.SmoothStep(0f, 1f, u / 0.35f)) : u;
                else if (isLast)
                    eased = u > 0.65f ? Mathf.Lerp(0.65f, 1f, Mathf.SmoothStep(0f, 1f, (u - 0.65f) / 0.35f)) : u;
                else
                    eased = u;

                Vector3 pos = Vector3.Lerp(startPos, targetPos, eased);
                if (elevationJump)
                    pos.y += Mathf.Sin(eased * Mathf.PI) * 0.32f;
                transform.position = pos;

                // Feed actual stride-matched speed into the animator (no foot sliding)
                float frameDistance = Vector3.Distance(transform.position, previousFramePos);
                float worldVel = Time.deltaTime > 0.0001f ? frameDistance / Time.deltaTime : 0f;
                float normSpeed = Mathf.Clamp01(worldVel / Mathf.Max(1.5f, moveSpeed));
                characterAnimator.UpdateMovementSpeed(Mathf.Lerp(0.45f, 0.92f, normSpeed));
                previousFramePos = transform.position;

                characterAnimator.UpdateMoveDirection(moveDirection);
                yield return null;
            }

            transform.position = targetPos;

            // Maintain hex occupancy
            var prevTile = character.CurrentTile;
            if (prevTile != null && prevTile.occupant == gameObject)
                prevTile.occupant = null;
            cell.occupant = gameObject;
            character.CurrentTile = cell;
            int stepCost = cell.EffectiveMovementCost;
            if (prevTile != null && cell.elevation > prevTile.elevation && !prevTile.isSlope && !cell.isSlope)
                stepCost += 1;
            character.MovementPoints -= stepCost;

            // Surface/Cloud enter interactions (Burn, Poison, Shock, Chill)
            CombatSystem.OnCharacterEnterCell(character, cell);
            if (character.IsDead)
            {
                isMoving = false;
                currentPath.Clear();
                yield break;
            }
            
            // Slippery surfaces (ice): chance to end movement early
            if (cell.SlipChance > 0f && Random.value <= cell.SlipChance)
            {
                Debug.Log($"{character.data.characterName} slipped on the ice!");
                break;
            }
            
            // Notify camera of movement
            CameraController.Instance.OnCharacterMoved(character);
            
            GameManager.Instance.uiManager.UpdateCharacterInfo(character);
            SelectionManager.Instance.UpdateHighlights();
        }

        characterAnimator.UpdateMovementSpeed(0);
        isMoving = false;
        currentPath.Clear();
    }

    public List<HexCell> FindCellsInRange(int range)
    {
        var reachable = new List<HexCell>();
        var visited = new HashSet<HexCell>();
        var queue = new Queue<(HexCell cell, int distance)>();

        queue.Enqueue((character.CurrentTile, 0));
        visited.Add(character.CurrentTile);

        while (queue.Count > 0)
        {
            var (current, distance) = queue.Dequeue();
            reachable.Add(current);

            if (distance >= range) continue;

            foreach (var neighbor in GetNeighbors(current))
            {
                if (!visited.Contains(neighbor))
                {
                    visited.Add(neighbor);
                    queue.Enqueue((neighbor, distance + 1));
                }
            }
        }

        return reachable;
    }
}

// Helper class for pathfinding
public class PriorityQueue<T>
{
    private List<(T item, int priority)> elements = new List<(T, int)>();

    public int Count => elements.Count;

    public void Enqueue(T item, int priority)
    {
        elements.Add((item, priority));
        elements.Sort((a, b) => a.priority.CompareTo(b.priority));
    }

    public T Dequeue()
    {
        if (elements.Count == 0)
            throw new System.InvalidOperationException("Queue is empty");

        T item = elements[0].item;
        elements.RemoveAt(0);
        return item;
    }
} 