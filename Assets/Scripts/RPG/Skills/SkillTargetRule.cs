namespace ProjectDungeons.RPG
{
    /// <summary>Who/what a skill can be aimed at.</summary>
    public enum SkillTargetRule
    {
        Enemy = 0,  // targets an enemy character
        Ally = 1,   // targets a friendly character
        Self = 2,   // targets the caster
        Ground = 3  // targets a hex; area effects apply at that position
    }
}
