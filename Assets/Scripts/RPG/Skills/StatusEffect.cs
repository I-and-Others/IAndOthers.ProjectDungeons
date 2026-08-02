using System;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Combat status effects. Application/expiry logic lives in the combat
    /// system (Phase 2); skills only declare which ones they apply.
    /// </summary>
    public enum StatusEffect
    {
        None = 0,
        Burn = 1,    // fire damage over time
        Wet = 2,     // +lightning vulnerability, extinguishes fire
        Chill = 3,   // movement penalty
        Stun = 4,    // cannot act on next turn(s)
        Poison = 5   // poison damage over time
    }

    /// <summary>Runtime instance of a status on a character.</summary>
    [Serializable]
    public class StatusEffectInstance
    {
        public StatusEffect effect;
        public int remainingTurns;
        public int intensity; // e.g. damage per turn for DoTs
    }
}
