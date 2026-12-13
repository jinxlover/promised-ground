using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>v0.3.10 (v0310-hand): what an aircraft has in mind, for F12 Thoughts (this PC's own battle only). Flies: what it does with its wings or wheels now, Far metres from where that ends, High metres over the ground it wants
/// (0: the usual). Home: it is on its way home, Why; Wait: what keeps it up or in. Goes: where on its way over the ground it is (""). Work: how far it is with what it was told (""). Bay: what is done to it, or what it waits for
/// (""). After: the bug its gun or rockets go for, its Id, -1 none. Dodges: it breaks away from a missile. Ring: a known Rocket bug reaches it here. Aboard: how many living it carries.</summary>
public readonly record struct CraftThought(int Number, CraftKind Kind, CraftDoing Doing, CraftTask Task, int Group, string Flies, float Far, float High, bool Home, CraftWhy Why, CraftWhy Wait, string Goes, string Work, string Bay, int After, bool Dodges, bool Ring,
    float Health, int EnginesOut, bool Coal, CraftLoad Load, int Passes, int Belts, int Rounds, int Rockets, int Boxes, int Aboard, StripSays Strip);

public sealed partial class BattleSim
{
    /// <summary>Between steps. False: no aircraft has this Number. It only reads; the words are for a developer, four times a second at most.</summary>
    public bool CopyCraftThought(int number, out CraftThought thought)
    {
        thought = default; var k = _w is null ? -1 : CraftAt(number); if (k < 0) return false; ref readonly var c = ref _craft[k]; var now = _tick * Dt; var after = -1;
        var work = ""; if (_strike[k].Call != 0) { ref readonly var s = ref _strike[k]; work = $"Its line: {Spaced(s.Leg.ToString())}, {Spaced(s.Load.ToString())}{(s.Tries > 0 ? $", went round {s.Tries} times" : "")}{(s.Why != CraftWhy.None ? ", it is off: " + CraftWord(s.Why) : "")}"; after = s.Target1 - 1; }
        else if (_cover[k].On)
        {
            ref readonly var v = ref _cover[k]; work = $"Its circle: {v.Round:0} m round, {(v.Near ? "over it" : "not there")}, {v.Over:0} s of {Cv.Over:0}{(v.Dares != 0 ? ", told to dare the Rocket bug" : "")}"; after = (v.Mark1 > 0 ? v.MarkId : v.Hard1 > 0 ? v.HardId : v.Door1 > 0 ? v.DoorId : 0) is var id and > 0 ? id : -1;
        }
        else if (TripOfCraft(number) is var t and >= 0) { ref readonly var p = ref _trips[t]; work = $"Its {(p.Kind == TripKind.Route ? "route" : "trip")}: {Spaced(p.Stage.ToString())} for {now - p.Since:0} s, {(p.Ropes ? "ropes" : "lands")}{(p.Held > 0 ? $", held up {p.Held:0} s" : "")}{(p.Ends ? ", the last time" : "")}{(p.Turns != CraftWhy.None ? ", turns: " + CraftWord(p.Turns) : "")}"; }
        var bay = ""; if (BayOf(k) is var j and >= 0 && InBay(c, _hangars[j / 2])) { ref readonly var y = ref _bays[j]; bay = y.Job != BayJob.None ? $"In its bay: {Spaced(y.Job.ToString())}, {MathF.Max(0, y.Time - y.Done):0} s left of it, {(y.Late > 1 ? $"waits for its labourers {y.Late:0} s, " : "")}ready in {y.Left:0} s" : y.Wait != BayWait.None ? "In its bay, waits: " + WaitWord(y.Wait) : "In its bay: " + Spaced(y.State.ToString()); if (y.Fixed != CraftLoad.Crew) bay += ". Fixed: " + Spaced(y.Fixed.ToString()); }
        var says = StripAt(c.Strip) is var r and >= 0 && now - _strips[r].SaysAt < 2 ? _strips[r].Says : StripSays.Fine;
        thought = new CraftThought(number, c.Kind, c.Doing, c.Task, c.TaskSquad1 - 1, Spaced(c.Aim.ToString()), c.Aim is CraftAim.Stay or CraftAim.Winch ? 0 : Dist(c.X, c.Z, c.AimX, c.AimZ), c.High, c.Home, c.Why, c.Wait, c.Goes == CraftGoes.Nowhere ? "" : Spaced(c.Goes.ToString()), work, bay, after, c.Breaks != 0, RingAt(c.X, c.Z) >= 0,
            Math.Clamp(c.Hp / MathF.Max(1, CraftKindOf(c).Health), 0, 1), BitOperations.PopCount(c.EnginesOut), c.Coal, c.Load, c.Passes, c.Belts, c.Rounds, c.Rockets, c.Boxes, AboardCraft(number, out _), says);
        return true;
    }
}
