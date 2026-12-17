using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Ground elemental surface covering a hex (DOS2-style).
    /// Surfaces interact with elements and chain-react across connected hexes.
    /// </summary>
    public enum SurfaceType
    {
        None = 0,
        Water = 1,             // +lightning vulnerability, extinguishes fire, freezes to Ice
        ElectrifiedWater = 2,  // electrified puddle: lightning damage + stun chance
        Oil = 3,               // flammable & slowing: Fire triggers chain explosion -> Fire
        Fire = 4,              // burning: damages & applies Burn on enter / turn start
        Ice = 5,               // slippery: +1 move cost, slip chance, melts to Water
        Poison = 6,            // toxic: applies Poison on enter / turn start; Fire detonates -> Fire + Smoke
        Blood = 7              // conductible like Water (electrifies with Air)
    }

    /// <summary>
    /// Airborne cloud layer hovering above a hex (DOS2-style second layer).
    /// Clouds can coexist with ground surfaces and react independently.
    /// </summary>
    public enum CloudType
    {
        None = 0,
        Steam = 1,             // from Water + Fire or Fire + Ice; wets targets, conducts Air
        ElectrifiedSteam = 2,  // from Air + Steam; shocks & may stun on enter / turn start
        PoisonCloud = 3,       // toxic gas; applies Poison, explodes on Fire
        Smoke = 4              // obscures vision / extinguishes minor sparks
    }

    /// <summary>Static gameplay and presentation rules for surfaces and clouds.</summary>
    public static class SurfaceInfo
    {
        public static int GetMovementBonus(SurfaceType surface)
        {
            switch (surface)
            {
                case SurfaceType.Ice: return 1;
                case SurfaceType.Oil: return 1;
                default: return 0;
            }
        }

        public static float GetSlipChance(SurfaceType surface)
        {
            return surface == SurfaceType.Ice ? 0.25f : 0f;
        }

        public static int GetDefaultDuration(SurfaceType surface)
        {
            switch (surface)
            {
                case SurfaceType.Fire: return 3;
                case SurfaceType.ElectrifiedWater: return 3;
                case SurfaceType.Poison: return 4;
                case SurfaceType.Ice: return 4;
                case SurfaceType.Oil: return 5;
                case SurfaceType.Water: return 5;
                case SurfaceType.Blood: return 5;
                default: return 0;
            }
        }

        public static int GetDefaultDuration(CloudType cloud)
        {
            switch (cloud)
            {
                case CloudType.Steam: return 3;
                case CloudType.ElectrifiedSteam: return 2;
                case CloudType.PoisonCloud: return 3;
                case CloudType.Smoke: return 2;
                default: return 0;
            }
        }

        public static bool IsConductive(SurfaceType surface)
        {
            return surface == SurfaceType.Water || surface == SurfaceType.ElectrifiedWater || surface == SurfaceType.Blood;
        }

        public static bool IsFlammable(SurfaceType surface)
        {
            return surface == SurfaceType.Oil || surface == SurfaceType.Poison;
        }

        public static string GetDisplayName(SurfaceType surface)
        {
            switch (surface)
            {
                case SurfaceType.Water: return "Water";
                case SurfaceType.ElectrifiedWater: return "Electrified Water";
                case SurfaceType.Oil: return "Oil";
                case SurfaceType.Fire: return "Fire";
                case SurfaceType.Ice: return "Ice";
                case SurfaceType.Poison: return "Poison";
                case SurfaceType.Blood: return "Blood";
                default: return "";
            }
        }

        public static string GetDisplayName(CloudType cloud)
        {
            switch (cloud)
            {
                case CloudType.Steam: return "Steam Cloud";
                case CloudType.ElectrifiedSteam: return "Storm Cloud";
                case CloudType.PoisonCloud: return "Poison Cloud";
                case CloudType.Smoke: return "Smoke Cloud";
                default: return "";
            }
        }

        public static string[] GetIconKeys(SurfaceType surface)
        {
            switch (surface)
            {
                case SurfaceType.Water: return new[] { "bucketofwater", "blackwater.nobg", "holywater.nobg" };
                case SurfaceType.ElectrifiedWater: return new[] { "big.lightning.nobg", "bucketofwater" };
                case SurfaceType.Oil: return new[] { "oliveoil" };
                case SurfaceType.Fire: return new[] { "torchfire", "big.fire.arrow.nobg" };
                case SurfaceType.Ice: return new[] { "big.frost.arrow.nobg", "frost.arrow.nobg" };
                case SurfaceType.Poison: return new[] { "tech.poison" };
                case SurfaceType.Blood: return new[] { "deadly.potion.nobg" };
                default: return new string[0];
            }
        }

        public static Color GetTint(SurfaceType surface)
        {
            switch (surface)
            {
                case SurfaceType.Water: return new Color(0.18f, 0.52f, 0.95f, 0.72f);
                case SurfaceType.ElectrifiedWater: return new Color(0.35f, 0.85f, 1.0f, 0.82f);
                case SurfaceType.Oil: return new Color(0.14f, 0.11f, 0.08f, 0.88f);
                case SurfaceType.Fire: return new Color(1.0f, 0.36f, 0.08f, 0.85f);
                case SurfaceType.Ice: return new Color(0.68f, 0.92f, 1.0f, 0.82f);
                case SurfaceType.Poison: return new Color(0.32f, 0.88f, 0.22f, 0.82f);
                case SurfaceType.Blood: return new Color(0.62f, 0.06f, 0.08f, 0.82f);
                default: return Color.clear;
            }
        }

        public static Color GetEmission(SurfaceType surface)
        {
            switch (surface)
            {
                case SurfaceType.Fire: return new Color(2.4f, 0.65f, 0.1f, 1f);
                case SurfaceType.ElectrifiedWater: return new Color(0.4f, 1.6f, 2.4f, 1f);
                case SurfaceType.Poison: return new Color(0.25f, 1.3f, 0.15f, 1f);
                case SurfaceType.Ice: return new Color(0.25f, 0.55f, 0.8f, 1f);
                case SurfaceType.Water: return new Color(0.05f, 0.2f, 0.45f, 1f);
                default: return Color.black;
            }
        }

        public static Color GetCloudColor(CloudType cloud)
        {
            switch (cloud)
            {
                case CloudType.Steam: return new Color(0.85f, 0.92f, 0.98f, 0.5f);
                case CloudType.ElectrifiedSteam: return new Color(0.45f, 0.82f, 1f, 0.65f);
                case CloudType.PoisonCloud: return new Color(0.38f, 0.92f, 0.25f, 0.62f);
                case CloudType.Smoke: return new Color(0.22f, 0.22f, 0.25f, 0.68f);
                default: return Color.clear;
            }
        }
    }
}
