using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Destructible DOS2-style tactical barrel sitting on a hex.
    /// Shatters when hit by any skill, basic attack, or nearby explosion,
    /// spilling its elemental payload across the hex and neighbors.
    /// </summary>
    public class SurfaceBarrel : MonoBehaviour
    {
        public SurfaceType payloadSurface = SurfaceType.Oil;
        public CloudType payloadCloud = CloudType.None;
        public int spillRadius = 1;
        public bool isDestroyed;

        private HexCell hostCell;

        public void Bind(HexCell cell, SurfaceType surface, CloudType cloud = CloudType.None)
        {
            hostCell = cell;
            payloadSurface = surface;
            payloadCloud = cloud;
            isDestroyed = false;

            // Tint barrel accent so players can visually read Oil (dark amber) vs Poison (toxic green) vs Water (blue)
            var renderers = GetComponentsInChildren<Renderer>();
            Color tint = surface == SurfaceType.Oil ? new Color(0.55f, 0.35f, 0.12f)
                       : surface == SurfaceType.Poison ? new Color(0.35f, 0.85f, 0.25f)
                       : new Color(0.25f, 0.6f, 0.95f);
            foreach (var r in renderers)
            {
                if (r == null || r.material == null) continue;
                r.material.color = tint;
            }
        }

        public void Detonate(SkillDefinition triggerSkill = null)
        {
            if (isDestroyed) return;
            isDestroyed = true;

            if (hostCell != null)
            {
                hostCell.barrel = null;
                foreach (var cell in CombatSystem.GetCellsInRadius(hostCell, spillRadius))
                {
                    if (cell == null || cell.isImpassable || cell.terrain == TerrainType.Water) continue;
                    if (payloadSurface != SurfaceType.None)
                        cell.SetSurface(payloadSurface);
                    if (payloadCloud != CloudType.None)
                        cell.SetCloud(payloadCloud);
                }

                // If triggered by Fire on flammable barrel, immediately ignite the spill!
                if (triggerSkill != null && triggerSkill.element == SkillElement.Fire &&
                    (payloadSurface == SurfaceType.Oil || payloadSurface == SurfaceType.Poison))
                {
                    CombatSystem.ResolveSurfaceInteraction(hostCell, triggerSkill);
                }
            }

            if (VfxManager.Instance != null)
                VfxManager.Instance.Play("explosion", transform.position + Vector3.up * 0.3f, 1.8f);

            Destroy(gameObject);
        }
    }
}
