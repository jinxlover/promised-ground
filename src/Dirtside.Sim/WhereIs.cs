namespace Dirtside.Sim;

/// <summary>v0.1.2 (C0; B17 2.3): what <see cref="BodyView.Where"/> (and the rules' own Where) say, for tests in the rules and the window alike. OWNER of the meaning: rooms W4.</summary>
public static class WhereIs
{
    /// <summary>Where 6: in a room of a building (rooms W4).</summary>
    public const byte Room = 6;
    /// <summary>Inside a building: a bunker or hospital (3) or a room (6).</summary>
    public static bool InBuilding(byte where) => where is 3 or Room;
}
