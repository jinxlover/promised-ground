namespace Dirtside.Sim.Battle;

// v0.1.2 (C0; B10 2). OWNER: the night track (W1). The time of day as the rules and the picture both see it, from the tick and planet.json look.day (DayTime.cs). Any thread: reads only.
public sealed partial class BattleSim
{
    private static readonly BattleData.DayLook NoDay = new(Length: 0);
    /// <summary>planet.json look.day; a war without one has no night.</summary>
    private BattleData.DayLook Day => _d.Look.Day ?? NoDay;

    /// <summary>How dark it is this tick, 0 day .. 1 full night (<see cref="DayTime.Night"/>). 0 outside a war.</summary>
    public float Night => _w is null ? 0 : DayTime.Night(_tick, Day);

    /// <summary>The hour (0..24) and the sun's height (degrees) at a tick, for the dial on the top bar. Outside a war: noon.</summary>
    public (float Hour, float SunHeight) DayAt(double tick) => _w is null ? (12, Day.NoonHeight) : (DayTime.Hour(tick, Day), DayTime.SunHeight(tick, Day));
}
