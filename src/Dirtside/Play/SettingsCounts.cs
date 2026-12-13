using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>Plain counts of the battle so far, from what the rules report each tick: killed by what, lost by kind, shells used. No judgement.</summary>
public sealed class SettingsCounts
{
    public enum Cause { Rifles, MachineGuns, Rockets, Grenades, Howitzers, Mortars, Bursting, CloseUp, Glue, Bled, BugGrenades, Flame }
    public static readonly string[] Names = ["Rifles", "Machine guns", "Rockets", "Grenades", "Howitzers", "Mortars", "Bursting bugs", "Close up", "Glue", "Wounds, later", "Bug grenades", "Flame bugs"];
    /// <summary>The dead by cause.</summary>
    public readonly int[] Bugs = new int[Names.Length], Men = new int[Names.Length];
    /// <summary>The dead of each kind, by its number in the game.</summary>
    public int[] Lost { get; private set; } = [];
    public int Shells { get; private set; }
    public int Bombs { get; private set; }
    /// <summary>Glue bugs' grenades: gas clouds, and HE bursts (blast munition 9).</summary>
    public int Gas { get; private set; }
    public int BugHe { get; private set; }
    private int[] _kind = []; private Act[] _act = [];

    public void Tick(ISimView sim)
    {
        if (Lost.Length == 0) Lost = new int[sim.Kinds.Count]; var known = false; var hurt = -1; var by = -1; var burst = Cause.Bled;
        foreach (ref readonly var h in sim.Happenings)
            switch (h.Kind)
            {
                // A burst or a splash is reported first, then whom it hit. A hit by somebody names him. A death follows the hit that caused it.
                case HappeningKind.Blast: burst = h.What switch { 0 => Cause.Howitzers, 1 => Cause.Mortars, 2 => Cause.Grenades, 3 => Cause.Rockets, 9 => Cause.BugGrenades, _ => Cause.Bursting }; if (h.What == 0) Shells++; else if (h.What == 1) Bombs++; else if (h.What == 9) BugHe++; break;
                case HappeningKind.Gas: Gas++; break;
                case HappeningKind.Fire when h.Other == Happening.PutOut: break; // v0.3.10
                case HappeningKind.Fire when h.Body < 0: burst = Cause.Flame; break; // a Flame bug's fire (a bug that burns as it dies names itself)
                case HappeningKind.Spray when h.Body < 0: burst = Cause.Glue; break;
                case HappeningKind.Hit: hurt = h.Body; by = h.Other; break;
                case HappeningKind.Death:
                {
                    if (!known) { known = true; foreach (ref readonly var b in sim.Bodies) { if (b.Id >= _kind.Length) { Array.Resize(ref _kind, b.Id + 1024); Array.Resize(ref _act, b.Id + 1024); } _kind[b.Id] = b.Kind; _act[b.Id] = b.Act; } }
                    if (h.Body < 0 || h.Body >= _kind.Length) break; var kind = _kind[h.Body]; Lost[kind]++; Cause c;
                    if (hurt != h.Body) c = Cause.Bled; else if (by < 0) c = burst; else if (by >= _kind.Length || sim.Kinds[_kind[by]].Side == Side.Bugs || _act[by] == Act.Strike) c = Cause.CloseUp; else c = sim.Kinds[_kind[by]].Name == "soldier_gunner" ? Cause.MachineGuns : Cause.Rifles;
                    (sim.Kinds[kind].Side == Side.Bugs ? Bugs : Men)[(int)c]++; break;
                }
            }
    }
}
