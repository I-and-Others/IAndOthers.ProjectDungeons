namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Skill damage/effect element. Physical skills hit Physical armor;
    /// elemental skills hit Magic armor (combat rules, Phase 2). Element also
    /// drives surface interactions (Water + Air = electrified, Fire + Oil = boom).
    /// </summary>
    public enum SkillElement
    {
        Physical = 0,
        Fire = 1,
        Water = 2,
        Air = 3,      // lightning
        Earth = 4,
        Poison = 5,
        Holy = 6,
        Shadow = 7
    }
}
