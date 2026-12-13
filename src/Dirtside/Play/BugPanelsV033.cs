using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.3 contract (wave 0), E:/Dirtside-data/v033-prep/contract.md. Owned by the contract: the bug player's panels' hooks a track fills in its own partial file (one body per hook),
// and the small helpers the contract's Verger and flight tiles use. Until a track fills its hook the call is dropped by the compiler: the panels work as in v0.3.2.
public sealed partial class BugPanels
{
    /// <summary>The make that raises a nest kind: 2 "verger" (v033-hill), 3 "flight" (v033-bomber), 4 "snuffer" (v0310-rocket-bug); null while war.json has no such row.</summary>
    private static MakeInfo? NestKindMake(IWar w, int kind) { var name = kind switch { 2 => "verger", 4 => "snuffer", _ => "flight" }; foreach (var m in w.Makes) if (m.Side == Side.Bugs && m.Made == Made.Nest && m.Name == name) return m; return null; }
    /// <summary>A lesson (hive.json name) the Hive knows.</summary>
    private bool Known(string lesson) { for (var i = 0; i < _lessonsN; i++) if (_lessons[i].Name == lesson) return _lessons[i].Known; return false; }

    /// <summary>The Great Comb's or a colony's panel, under its counts and before the raise tiles: v033-ages "Growth 2 / 4" and "Next: ... Dead home 210 / 400" (the Great Comb only).</summary>
    partial void GrowthLines(PlayContext c, IUi ui, IWar w, in BuildingNow b, in PlaceNow p);
    /// <summary>The same place, after GrowthLines: v033-hill "Vergers 1 / 2" at the Great Comb (bodies of kind bug_verger alive).</summary>
    partial void VergerLines(PlayContext c, IUi ui, IWar w, in BuildingNow b, in PlaceNow p);
    private void PlaceLines(PlayContext c, IUi ui, IWar w, in BuildingNow b, in PlaceNow p) { GrowthLines(c, ui, w, b, p); VergerLines(c, ui, w, b, p); }

    /// <summary>A building of the Hive's in hand, after its health: v033-ages a grown work's words (growing percentage; never taken back).</summary>
    partial void WorkLines(PlayContext c, IUi ui, IWar w, in BuildingNow b, in BuildingInfo k);

    /// <summary>The swarm panel, after its lines: v033-ages "Growth 2 / 4"; v033-bomber "Mourners N".</summary>
    partial void GrowthSwarm(PlayContext c, IUi ui, IWar w, in BugNow s);
    partial void FlightSwarm(PlayContext c, IUi ui, IWar w, in BugNow s);
    private void SwarmLines(PlayContext c, IUi ui, IWar w, in BugNow s) { GrowthSwarm(c, ui, w, s); FlightSwarm(c, ui, w, s); }
}
