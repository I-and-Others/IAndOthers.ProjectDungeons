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
            if (terrain == TerrainType.Water) return transform.position.y - 0.2f;
            if (!cachedColliderTopY.HasValue)
            {
                var col = GetComponentInChildren<Collider>();
                if (col != null)
                {
                    var ray = new Ray(new Vector3(transform.position.x, transform.position.y + 3f, transform.position.z), Vector3.down);
                    if (col.Raycast(ray, out var hit, 6f))
                        cachedColliderTopY = hit.point.y;
                }
                if (!cachedColliderTopY.HasValue)
                    cachedColliderTopY = isSlope ? transform.position.y + 0.35f : transform.position.y;
            }
            return cachedColliderTopY.Value;
        }
    }

    public Vector3 SurfaceWorldPosition => new Vector3(transform.position.x, SurfaceWorldY, transform.position.z);

    /// <summary>Terrain cost + surface modifier (road reduces cost by 0, ice/oil slow).</summary>
    public int EffectiveMovementCost => Mathf.Max(1, movementCost + SurfaceInfo.GetMovementBonus(surface));

    public float SlipChance => SurfaceInfo.GetSlipChance(surface);

    public bool IsWalkable => !isImpassable && terrain != TerrainType.Water && terrain != TerrainType.Mountain && !(isRiver && !isRoad) && barrel == null;

    public bool CanStepTo(HexCell target)
    {
        if (target == null || !target.IsWalkable) return false;
        if (Mathf.Abs(target.elevation - elevation) <= 1) return true;
        return isSlope || target.isSlope;
    }

    public void Initialize(int q, int r, TerrainType terrainType, int movementCost,
        int elevation = 0, bool isSlope = false, bool isRoad = false, bool isRiver = false, bool isImpassable = false)
    {
        this.q = q;
        this.r = r;
        this.s = -q - r;
        this.terrain = terrainType;
        this.movementCost = Mathf.Max(1, movementCost);
        this.elevation = elevation;
        this.isSlope = isSlope;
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
