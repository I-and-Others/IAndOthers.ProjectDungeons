namespace ProjectDungeons.RPG
{
    /// <summary>
    /// The six DOS2-style attributes. Every character has a base value for each.
    /// </summary>
    public enum AttributeType
    {
        Strength = 0,      // +physical damage (melee weapons)
        Finesse = 1,       // +physical damage (daggers/bows) and crit
        Intelligence = 2,  // +magical damage (spells)
        Constitution = 3,  // +MaxVitality (HP)
        Memory = 4,        // +equipped skill slots
        Wits = 5           // +Initiative and crit chance
    }
}
