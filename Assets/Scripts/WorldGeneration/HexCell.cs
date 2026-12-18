using ProjectDungeons.RPG;
using UnityEngine;

public class HexCell : MonoBehaviour
{
    public const float ElevationStepY = 0.5f;

    public int q;
    public int r;
    public int s;

    public TerrainType terrain;
    public int movementCost = 1;
    public int elevation = 0; // -1 = water, 0 = ground, 1 = mid (+0.5), 2 = high (+1.0)
    public bool isSlope;
    public int slopeHighDir = -1; // axial direction (0..5) pointing from this slope toward the higher hex
    public bool isRoad;
    public bool isRiver;
    public bool isImpassable;

    public GameObject occupant;
    public SurfaceBarrel barrel;
    public bool isFrozen;

    /// <summary>Ground elemental surface covering this hex.</summary>
    public SurfaceType surface = SurfaceType.None;
    public int surfaceTurnsRemaining;

    /// <summary>Airborne cloud layer hovering above this hex.</summary>
    public CloudType cloud = CloudType.None;
    public int cloudTurnsRemaining;

    private HexSurfaceVisualizer visualizer;
    private float? cachedColliderTopY;

    /// <summary>Top Y world coordinate where characters, markers, and surface overlays stand.</summary>
    public float SurfaceWorldY
    {
        get
        {
            if (terrain == TerrainType.Water) return transform.position.y - 0.18f;
            if (!cachedColliderTopY.HasValue)
            {
                // Prefer bridge deck height on river-crossing tiles
                if (isRiver && isRoad)
                {
                    var bridge = transform.Find("StoneWoodBridge");
                    if (bridge != null)
                    {
                        var bCol = bridge.GetComponentInChildren<Collider>();
                        if (bCol != null && bCol.Raycast(new Ray(new Vector3(transform.position.x, transform.position.y + 3f, transform.position.z), Vector3.down), out var bHit, 6f))
                            cachedColliderTopY = bHit.point.y;
                        else
                            cachedColliderTopY = transform.position.y + 0.18f;
                    }
                }
                if (!cachedColliderTopY.HasValue)
                {
                    var col = GetComponent<Collider>();
                    if (col != null)
                    {
                        var ray = new Ray(new Vector3(transform.position.x, transform.position.y + 3f, transform.position.z), Vector3.down);
                        if (col.Raycast(ray, out var hit, 6f) && hit.point.y >= -0.05f)
                            cachedColliderTopY = hit.point.y;
                    }
                }
                if (!cachedColliderTopY.HasValue)
                    cachedColliderTopY = isSlope ? transform.position.y + 0.30f : transform.position.y;
            }
            return cachedColliderTopY.Value;
        }
    }

    public Vector3 SurfaceWorldPosition => new Vector3(transform.position.x, SurfaceWorldY, transform.position.z);

    /// <summary>Terrain cost + surface modifier (road reduces cost by 0, ice/oil slow).</summary>
    public int EffectiveMovementCost => Mathf.Max(1, movementCost + SurfaceInfo.GetMovementBonus(surface));

    public float SlipChance => SurfaceInfo.GetSlipChance(surface);

    /// <summary>Water, mountains, unbridged rivers, and barrels cannot be walked onto.</summary>
    public bool IsWalkable => !isImpassable && terrain != TerrainType.Water && terrain != TerrainType.Mountain && !(isRiver && !isRoad) && barrel == null;

    /// <summary>
    /// Strict tactical hex traversal:
    ///   - Water &amp; unbridged rivers are strictly impassable (must cross via Bridge or go around).
    ///   - Same-elevation flat hexes are walkable.
    ///   - Different-elevation steps are ONLY allowed via an aligned Slope ramp (no sheer cliff jumping!).
    /// </summary>
    public bool CanStepTo(HexCell target)
    {
        if (target == null || !target.IsWalkable) return false;
        int diff = target.elevation - elevation;
        if (diff == 0) return true;
        if (Mathf.Abs(diff) > 1) return false;

        int dirToTarget = GetAxialDirection(this, target);
        if (dirToTarget < 0) return false;

        if (diff == 1)
        {
            // Stepping UP (+1): current cell must be a slope facing target, or target is a slope descending toward us
            if (isSlope && (slopeHighDir < 0 || slopeHighDir == dirToTarget)) return true;
            return false;
        }
        else // diff == -1
        {
            // Stepping DOWN (-1): target cell must be a slope whose high end points back to us
            int dirBack = (dirToTarget + 3) % 6;
            if (target.isSlope && (target.slopeHighDir < 0 || target.slopeHighDir == dirBack)) return true;
            return false;
        }
    }

    public static int GetAxialDirection(HexCell from, HexCell to)
    {
        if (from == null || to == null) return -1;
        int dq = to.q - from.q;
        int dr = to.r - from.r;
        for (int d = 0; d < HexWfcSolver.AxialDirs.Length; d++)
        {
            if (HexWfcSolver.AxialDirs[d].dq == dq && HexWfcSolver.AxialDirs[d].dr == dr)
                return d;
        }
        return -1;
    }

    public void Initialize(int q, int r, TerrainType terrainType, int movementCost,
        int elevation = 0, bool isSlope = false, bool isRoad = false, bool isRiver = false, bool isImpassable = false, int slopeHighDir = -1)
    {
        this.q = q;
        this.r = r;
        this.s = -q - r;
        this.terrain = terrainType;
        this.movementCost = Mathf.Max(1, movementCost);
        this.elevation = elevation;
        this.isSlope = isSlope;
        this.slopeHighDir = slopeHighDir;
        this.isRoad = isRoad;
        this.isRiver = isRiver;
        this.isImpassable = isImpassable;
        cachedColliderTopY = null;
        occupant = null;
        surface = SurfaceType.None;
        surfaceTurnsRemaining = 0;
        cloud = CloudType.None;
        cloudTurnsRemaining = 0;
        RefreshSurfaceVisual();
    }

    public void SetSurface(SurfaceType newSurface, int duration = -1)
    {
        if (newSurface == SurfaceType.None)
        {
            surface = SurfaceType.None;
            surfaceTurnsRemaining = 0;
            RefreshSurfaceVisual();
            return;
        }

        int turns = duration > 0 ? duration : SurfaceInfo.GetDefaultDuration(newSurface);
        if (surface == newSurface)
        {
            surfaceTurnsRemaining = Mathf.Max(surfaceTurnsRemaining, turns);
            return;
        }

        surface = newSurface;
        surfaceTurnsRemaining = turns;
        RefreshSurfaceVisual();
    }

    public void SetCloud(CloudType newCloud, int duration = -1)
    {
        if (newCloud == CloudType.None)
        {
            cloud = CloudType.None;
            cloudTurnsRemaining = 0;
            RefreshSurfaceVisual();
            return;
        }

        int turns = duration > 0 ? duration : SurfaceInfo.GetDefaultDuration(newCloud);
        if (cloud == newCloud)
        {
            cloudTurnsRemaining = Mathf.Max(cloudTurnsRemaining, turns);
            return;
        }

        cloud = newCloud;
        cloudTurnsRemaining = turns;
        RefreshSurfaceVisual();
    }

    /// <summary>Decrements surface/cloud durations at round end; clears expired ones.</summary>
    public void TickDurations()
    {
        bool changed = false;
        if (surface != SurfaceType.None && surfaceTurnsRemaining > 0)
        {
            surfaceTurnsRemaining--;
            if (surfaceTurnsRemaining <= 0)
            {
                surface = SurfaceType.None;
                changed = true;
            }
        }
        if (cloud != CloudType.None && cloudTurnsRemaining > 0)
        {
            cloudTurnsRemaining--;
            if (cloudTurnsRemaining <= 0)
            {
                cloud = CloudType.None;
                changed = true;
            }
        }
        if (changed) RefreshSurfaceVisual();
    }

    private void RefreshSurfaceVisual()
    {
        if (!Application.isPlaying && surface == SurfaceType.None && cloud == CloudType.None) return;

        if (visualizer == null)
        {
            visualizer = GetComponent<HexSurfaceVisualizer>();
            if (visualizer == null && (surface != SurfaceType.None || cloud != CloudType.None))
                visualizer = gameObject.AddComponent<HexSurfaceVisualizer>();
        }

        if (visualizer != null)
            visualizer.Refresh(this);
    }
}
