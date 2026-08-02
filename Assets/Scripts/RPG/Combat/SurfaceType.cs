namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Elemental surface that can cover a hex (DOS2-style). Surfaces are
    /// applied by skills, tint the hex and show an icon billboard, and
    /// interact with elements: Air on Water doubles damage and may stun,
    /// Fire on Oil explodes, Water on Fire extinguishes, etc.
    /// </summary>
    public enum SurfaceType
    {
        None = 0,
        Water = 1,          // +lightning vulnerability, extinguishes fire
        Oil = 2,            // flammable: fire on it explodes (AoE burn)
        Fire = 3,           // burning: standing on it applies Burn
        Ice = 4,            // slippery: +1 movement cost, chance to slip (end movement)
        Poison = 5          // toxic: standing on it applies Poison
    }

    /// <summary>Static helpers for surface rules.</summary>
    public static class SurfaceInfo
    {
        /// <summary>Movement cost added by the surface (ice is slippery).</summary>
        public static int GetMovementBonus(SurfaceType surface)
        {
            switch (surface)
            {
                case SurfaceType.Ice: return 1;
                default: return 0;
            }
        }

        /// <summary>Chance (0..1) to slip and end movement when ENTERING this surface.</summary>
        public static float GetSlipChance(SurfaceType surface)
        {
            return surface == SurfaceType.Ice ? 0.2f : 0f;
        }

        /// <summary>Icon catalog short keys tried when showing the surface (first hit wins).</summary>
        public static string[] GetIconKeys(SurfaceType surface)
        {
            switch (surface)
            {
                case SurfaceType.Water: return new[] { "bucketofwater", "blackwater.nobg", "holywater.nobg" };
                case SurfaceType.Oil: return new[] { "oliveoil" };
                case SurfaceType.Fire: return new[] { "torchfire", "big.fire.arrow.nobg" };
                case SurfaceType.Ice: return new[] { "big.frost.arrow.nobg", "frost.arrow.nobg" };
                case SurfaceType.Poison: return new[] { "tech.poison" };
                default: return new string[0];
            }
        }

        /// <summary>Hex tint used when the surface is applied.</summary>
        public static UnityEngine.Color GetTint(SurfaceType surface)
        {
            switch (surface)
            {
                case SurfaceType.Water: return new UnityEngine.Color(0.35f, 0.55f, 1f, 0.55f);
                case SurfaceType.Oil: return new UnityEngine.Color(0.25f, 0.2f, 0.12f, 0.55f);
                case SurfaceType.Fire: return new UnityEngine.Color(1f, 0.45f, 0.15f, 0.6f);
                case SurfaceType.Ice: return new UnityEngine.Color(0.7f, 0.9f, 1f, 0.55f);
                case SurfaceType.Poison: return new UnityEngine.Color(0.35f, 0.8f, 0.3f, 0.55f);
                default: return UnityEngine.Color.clear;
            }
        }
    }
}
