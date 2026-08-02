using ProjectDungeons.RPG;
using UnityEngine;

public class HexCell : MonoBehaviour
{
    public int q;  // Axial coordinate q
    public int r;  // Axial coordinate r
    public int s;  // Axial coordinate s => -q - r

    public TerrainType terrain;
    public int movementCost;
    public GameObject occupant;  // Could be null if no occupant on the tile

    public bool isFrozen = false; // Default to not frozen

    /// <summary>Elemental surface covering this hex (None = clean).</summary>
    public SurfaceType surface = SurfaceType.None;

    private SpriteRenderer surfaceIcon;

    /// <summary>Terrain cost + surface modifier (ice surfaces are slippery).</summary>
    public int EffectiveMovementCost => movementCost + SurfaceInfo.GetMovementBonus(surface);

    /// <summary>Chance to slip when entering this hex (ice).</summary>
    public float SlipChance => SurfaceInfo.GetSlipChance(surface);

    public void Initialize(int q, int r, TerrainType terrainType, int movementCost)
    {
        this.q = q;
        this.r = r;
        this.s = -q - r;

        this.terrain = terrainType;
        this.movementCost = movementCost;
        occupant = null; // No occupant by default, can be assigned later
        surface = SurfaceType.None;
        RefreshSurfaceVisual();
    }

    /// <summary>
    /// Sets the elemental surface: updates the hex tint and shows a small
    /// icon billboard above the hex (budget approach — no mesh changes).
    /// </summary>
    public void SetSurface(SurfaceType newSurface)
    {
        if (surface == newSurface) return;
        surface = newSurface;
        RefreshSurfaceVisual();
    }

    private void RefreshSurfaceVisual()
    {
        // Tint the hex mesh
        var renderer = GetComponentInChildren<Renderer>();
        if (renderer != null && renderer.material != null)
        {
            var tint = SurfaceInfo.GetTint(surface);
            renderer.material.color = tint.a > 0f ? tint : Color.white;
        }

        // Icon billboard above the hex
        if (surface == SurfaceType.None)
        {
            if (surfaceIcon != null) surfaceIcon.gameObject.SetActive(false);
            return;
        }

        var sprite = ResolveIcon();
        if (sprite == null) return;

        if (surfaceIcon == null)
        {
            var go = new GameObject("SurfaceIcon");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            surfaceIcon = go.AddComponent<SpriteRenderer>();
            surfaceIcon.sortingOrder = 5;
        }

        surfaceIcon.sprite = sprite;
        surfaceIcon.color = Color.white;
        surfaceIcon.gameObject.SetActive(true);
    }

    private Sprite ResolveIcon()
    {
        var catalog = IconCatalog.Instance;
        if (catalog == null) return null;
        foreach (var key in SurfaceInfo.GetIconKeys(surface))
        {
            var sprite = catalog.Get(key);
            if (sprite != null) return sprite;
        }
        return null;
    }
}
