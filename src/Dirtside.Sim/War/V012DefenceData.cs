namespace Dirtside.Sim.Battle;

// v0.1.2 (defences W3): the numbers of night, spotlights, wire, traps and breakable defences (war.json night, light, wire, traps, defences; data records in V012Data.cs), read here with a
// default for a war.json that lacks them, and the kinds and names the defences use. Nothing here is a switch: every number has its settings line (settings.json groups Night, Spotlight,
// Barbed wire, Tank traps, Defences, tab War).
public sealed partial class BattleSim
{
    private static readonly BattleData.NightData NoNight = new(); private static readonly BattleData.LightData NoLight = new(); private static readonly BattleData.WireData NoWire = new();
    private static readonly BattleData.TrapsData NoTraps = new(); private static readonly BattleData.DefencesData NoDefences = new();
    private BattleData.NightData Nd => _d.Night ?? NoNight;
    private BattleData.LightData Ld => _d.Light ?? NoLight;
    private BattleData.WireData Wd => _d.Wire ?? NoWire;
    private BattleData.TrapsData Trd => _d.Traps ?? NoTraps;
    private BattleData.DefencesData Dd => _d.Defences ?? NoDefences;

    /// <summary>bodies.json order: the Biter (v0.1.2, B10 6; q34: the wire-cutter) comes after the Builder bug.</summary>
    internal const int BiterKind = 15;

    /// <summary>A body this big (radius in metres, defences.bigFrom) is big: it walks over wire and flattens it, and is held by tank traps. Shield bugs, Tunnel bugs and our vehicles.</summary>
    private bool Big(in Body b) => _d.Kinds[b.Kind].Radius >= Dd.BigFrom;

    /// <summary>The defences of a war (null outside one).</summary>
    private DefenceBook? Book => _w is null ? null : _def ??= new DefenceBook();
    /// <summary>Made on the war's first use; saved with the war.</summary>
    private DefenceBook? _def;
}
