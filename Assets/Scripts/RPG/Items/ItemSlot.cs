namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Equipment slots. Simple set per the design: two weapon slots and a
    /// three-piece armor set. Equipment is stats-only — nothing is shown on
    /// the 3D character model.
    /// </summary>
    public enum ItemSlot
    {
        MainHand = 0,
        OffHand = 1,
        Head = 2,
        Chest = 3,
        Feet = 4
    }
}
