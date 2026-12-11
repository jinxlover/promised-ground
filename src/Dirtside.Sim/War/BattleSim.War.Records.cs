using System.Threading;

namespace Dirtside.Sim.Battle;

/// <summary>v0.3.2 (playtest, item 7): what took a person of ours (append only: saved as numbers). The wound that put him down is kept, so one who bleeds out is counted by it.</summary>
public enum LossCause : byte { Other, Bites, BugFire, BugSpit, Blasts, OwnFire, CarriedOff, Vehicles, Collapse }

/// <summary>
/// v0.1.2 (app; B13 gaps 54, 57): what the war has cost so far, for the end panel's Numbers and the Records panel. Fixed counters and fixed arrays: nothing is
/// made while the war runs (the per-body hit stamps are made once, on the first tick). Saved with the war like any field of it (docs/SAVING.md).
/// Goods made and used are the war's own <see cref="WarState.In"/> and <see cref="WarState.Out"/>; the dead are <see cref="BattleTally"/>'s; the rest is counted here.
/// </summary>
public sealed class WarRecords
{
    /// <summary>The last hour, a minute a step (the 10-minute and 1-hour graphs).</summary>
    public const int Minutes = 60;
    /// <summary>The whole war in this many steps; when they are full, each two become one, so a step is 1, 2, 4 ... minutes.</summary>
    public const int Whole = 120;
    /// <summary>The lines: each good (made, used), then people (sent, lost), bugs (killed, none), buildings (built, lost).</summary>
    public const int Goods = WarState.Goods, Series = WarState.Goods + 4, People = WarState.Goods, Bugs = WarState.Goods + 1, Buildings = WarState.Goods + 2, Shells = WarState.Goods + 3;
    /// <summary>How many ticks a minute is.</summary>
    public const int Minute = 60 * ISimView.TicksPerSecond;

    /// <summary>People of ours made (every man, woman and crew raised in the war), the wounded brought back on their feet, ours killed by our own fire.</summary>
    public int Sent, Saved, OwnFire;
    /// <summary>Buildings of ours finished, and lost (wrecked while standing).</summary>
    public int Built, Lost;
    /// <summary>Bugs killed by flame (a flamer's), and by burning ground (counted apart, both "fire").</summary>
    public int FlameKills, BurnKills;
    /// <summary>Howitzer and mortar shells fired by our guns.</summary>
    public int ShellsFired;
    /// <summary>v0.3.6 (contract; v036-bughand, D24): the Hive's side, counted whoever plays it: bugs grown, bugs lost, households raised, loads Biters carried home from ruins and carcasses,
    /// places founded, places lost, craters the Builder bugs healed.</summary>
    public int BugsGrown, BugsLost, HousesRaised, LoadsStripped, PlacesGrown, PlacesLost, CratersHealed;
    /// <summary>Bug kinds (bit = the body kind's place in bodies.json) our side has seen at least once (the field book shows their cards).</summary>
    public ulong KindsSeen;

    /// <summary>The last hour: minute m of the ring holds MinuteA/MinuteB[m * Series + s]; MinutesDone: how many minutes were ever written.</summary>
    public readonly long[] MinuteA = new long[Minutes * Series], MinuteB = new long[Minutes * Series]; public int MinutesDone;
    /// <summary>The whole war: WholeN steps of WholeSpan minutes each (the last one filling: WholeFill minutes of it so far).</summary>
    public readonly long[] WholeA = new long[Whole * Series], WholeB = new long[Whole * Series]; public int WholeN, WholeSpan = 1, WholeFill;
    /// <summary>Each line's totals at the last minute.</summary>
    public readonly long[] LastA = new long[Series], LastB = new long[Series];
    /// <summary>By body slot: the tick on which our own fire last hit him (0: never). Made on the first tick of the war.</summary>
    public int[] OwnHitAt = [];
    /// <summary>How far the happenings of this tick were read.</summary>
    public int Read;
    /// <summary>v0.3.2 (playtest, item 7): people of ours lost by what took them (<see cref="LossCause"/>); vehicles lost (a wreck is not a person: People lost counts people only);
    /// bugs our side has seen in this war, each once.</summary>
    public readonly int[] LostBy = new int[Causes]; public int VehiclesLost, BugsSeen;
    /// <summary>How many <see cref="LossCause"/> there are.</summary>
    public const int Causes = 9;
    /// <summary>v0.3.2 (playtest, item 7): by body slot: the last harm done to him (a <see cref="LossCause"/>), and the Id of the bug last counted as seen in that slot. Made on the first tick.</summary>
    public byte[] HarmBy = []; public int[] SeenId = [];
}

public sealed partial class BattleSim
{
    private readonly WarRecords _rec = new();
    /// <summary>v0.1.2 (app): the war's records (read between steps; the window copies what it shows).</summary>
    public WarRecords Records => _rec;

    /// <summary>Totals now of one line of <see cref="WarRecords"/>: (made or sent or killed or built, used or lost). Bugs: (lost, grown).</summary>
    public (long A, long B) RecordNow(int series)
    {
        if (_w is not { } w) return default;
        if (series < WarState.Goods) { var side = (int)(PlayerSide == Side.Bugs ? Side.Bugs : Side.Humans); return (w.In[side, series], w.Out[side, series]); } // v0.3.6 (v036-bughand, D24): the goods of the side played here (a war played as the bugs: the Hive's)
        return series switch { WarRecords.People => (_rec.Sent, Tally.MenLost), WarRecords.Bugs => (Tally.BugsLost, _rec.BugsGrown) /* v0.3.6 (v036-bughand, D24): B is the bugs grown (the humans' panel shows A only) */, WarRecords.Buildings => (_rec.Built, _rec.Lost), _ => (_rec.ShellsFired, 0) };
    }

    /// <summary>Bugs killed by laser bolts (and blades), by blasts, by fire.</summary>
    public (int Bolt, int Blast, int Fire) BugsKilledBy() => (Math.Max(0, Tally.ByRounds + Tally.ByBlade - _rec.FlameKills), Math.Max(0, Tally.ByBlast - _rec.BurnKills), _rec.FlameKills + _rec.BurnKills);

    /// <summary>Ore dug: iron ore, copper and coal out of the ground.</summary>
    public long OreDug => _w is { } w ? w.In[(int)Side.Humans, (int)Good.IronOre] + w.In[(int)Side.Humans, (int)Good.Copper] + w.In[(int)Side.Humans, (int)Good.Coal] : 0;

    /// <summary>Our side has seen a bug of this body kind.</summary>
    public bool KindSeen(int kind) => (uint)kind < 64 && (_rec.KindsSeen >> kind & 1) != 0;

    /// <summary>Men able to fight in a group (the log's one line per order).</summary>
    public int AbleOf(int group) => (uint)group < (uint)_squads.Length ? _squads[group].Able : 0;

    // ---- Counting (one thread, at the end of each tick; and the few lines that call in)

    /// <summary>A person was made (BattleSim.Muster.cs Person).</summary>
    private void PersonMade() { if (_w is not null) _rec.Sent++; }
    /// <summary>A wounded man of ours is on his feet again (Men.cs, on any thread).</summary>
    private void SavedOne() { if (_w is not null) Interlocked.Increment(ref _rec.Saved); }
    /// <summary>Our own fire hit body slot i (a blast's splinters, BattleSim.Fight.cs).</summary>
    private void OwnHit(int i) { if (_w is not null && (uint)i < (uint)_rec.OwnHitAt.Length) _rec.OwnHitAt[i] = _tick; }
    /// <summary>A bug died by flame (Flame.cs) or by burning ground (Fires.cs).</summary>
    private void FireKill(bool flame) { if (_w is null) return; if (flame) _rec.FlameKills++; else _rec.BurnKills++; }
    /// <summary>v0.3.2 (playtest, item 7): body slot i was last harmed by this (a direct kill that doesn't go through HurtPerson says it first).</summary>
    private void HarmIs(int i, LossCause harm) { if (_w is not null && (uint)i < (uint)_rec.HarmBy.Length) _rec.HarmBy[i] = (byte)harm; }
    /// <summary>v0.3.2 (playtest, item 7): a body of ours died: a person by what last harmed him, a vehicle as a vehicle.</summary>
    private void PersonLost(int i, bool vehicle) { if (_w is null) return; if (vehicle) { _rec.VehiclesLost++; return; } var harm = (uint)i < (uint)_rec.HarmBy.Length ? _rec.HarmBy[i] : (byte)0; _rec.LostBy[harm < WarRecords.Causes ? harm : 0]++; }
    /// <summary>v0.3.2 (playtest, item 7): a bug in our sight now (StepSight); counted once for each bug, however often it is seen.</summary>
    private void BugSeen(int slot, int id) { var r = _rec; if ((uint)slot >= (uint)r.SeenId.Length || r.SeenId[slot] == id + 1) return; r.SeenId[slot] = id + 1; r.BugsSeen++; }

    /// <summary>The end of a tick: what happened in it is counted; once a second, which bug kinds we see; once a minute, a step of the graphs.</summary>
    private void Recorded()
    {
        if (_w is not { } w) return; var r = _rec; if (r.OwnHitAt.Length != _b.Length) r.OwnHitAt = new int[_b.Length]; /* once */ if (r.HarmBy.Length != _b.Length) r.HarmBy = new byte[_b.Length]; if (r.SeenId.Length != _b.Length) r.SeenId = new int[_b.Length]; // v0.3.2 (playtest): once, and for a save from before
        var from = _keep ? Math.Min(r.Read, _h.Count) : 0;
        for (var k = from; k < _h.Count; k++)
        {
            var h = _h[k];
            switch (h.Kind)
            {
                case HappeningKind.Hit: if (SlotOf(h.Other) is >= 0 and var by && _b[by].Side == Side.Humans && SlotOf(h.Body) is >= 0 and var hurt && _b[hurt].Side == Side.Humans) r.OwnHitAt[hurt] = _tick; break;
                case HappeningKind.Death: if (SlotOf(h.Body) is >= 0 and var i && _b[i].Side == Side.Humans && r.OwnHitAt[i] > 0 && _tick - r.OwnHitAt[i] <= ISimView.TicksPerSecond) { r.OwnFire++; r.OwnHitAt[i] = 0; } break;
                case HappeningKind.Shot: if (h.What is 3 or 4 && SlotOf(h.Body) is >= 0 and var g && _b[g].Side == Side.Humans) r.ShellsFired++; break;
                case HappeningKind.Built: if (Find(h.Body) is { Side: Side.Humans }) r.Built++; break;
                case HappeningKind.Wrecked: if (Find(h.Body) is { Side: Side.Humans } s && s.RuinAt != LongFaded) r.Lost++; break;
            }
        }
        r.Read = _h.Count; r.BugsLost = Tally.BugsLost; // v0.3.6 (v036-bughand, D24): the Hive's dead, the tally's count
        if (_tick % ISimView.TicksPerSecond == 11) KindsSpotted();
        if (_tick % WarRecords.Minute == 0) Minuted();
    }

    /// <summary>Bug kinds our side sees now (only what is really in sight: no cheat's "show all").</summary>
    private void KindsSpotted()
    {
        var s = _w!.Sight; var all = (1UL << Math.Min(63, _d.Kinds.Length)) - 1;
        for (var i = 0; i < _b.Length && (_rec.KindsSeen & all) != all; i++) { ref readonly var b = ref _b[i]; if (b.Side != Side.Bugs || b.Gone || b.Act == Act.Dead || b.Kind >= 64 || (_rec.KindsSeen >> b.Kind & 1) != 0) continue; if (s.Watched(b.X, b.Z)) _rec.KindsSeen |= 1UL << b.Kind; }
    }

    /// <summary>A minute has passed: each line's minute into the hour's ring and into the whole war's steps.</summary>
    private void Minuted()
    {
        var r = _rec; var at = r.MinutesDone % WarRecords.Minutes * WarRecords.Series;
        if (r.WholeN == 0) { r.WholeN = 1; r.WholeFill = 0; }
        if (r.WholeFill == r.WholeSpan)
        {
            if (r.WholeN == WarRecords.Whole)
            {
                // Full: each two steps become one, and a step is twice as long.
                for (var k = 0; k < WarRecords.Whole / 2; k++) for (var s = 0; s < WarRecords.Series; s++)
                { r.WholeA[k * WarRecords.Series + s] = r.WholeA[2 * k * WarRecords.Series + s] + r.WholeA[(2 * k + 1) * WarRecords.Series + s]; r.WholeB[k * WarRecords.Series + s] = r.WholeB[2 * k * WarRecords.Series + s] + r.WholeB[(2 * k + 1) * WarRecords.Series + s]; }
                Array.Clear(r.WholeA, WarRecords.Whole / 2 * WarRecords.Series, WarRecords.Whole / 2 * WarRecords.Series); Array.Clear(r.WholeB, WarRecords.Whole / 2 * WarRecords.Series, WarRecords.Whole / 2 * WarRecords.Series); r.WholeN = WarRecords.Whole / 2; r.WholeSpan *= 2;
            }
            r.WholeN++; r.WholeFill = 0;
        }
        var last = (r.WholeN - 1) * WarRecords.Series;
        for (var s = 0; s < WarRecords.Series; s++)
        {
            var (a, b) = RecordNow(s); long da = Math.Max(0, a - r.LastA[s]), db = Math.Max(0, b - r.LastB[s]); /* v0.3.6 (v036-bughand): totals only grow; a drop is a save from before the goods followed the side played, so that step counts 0 */ r.LastA[s] = a; r.LastB[s] = b;
            r.MinuteA[at + s] = da; r.MinuteB[at + s] = db; r.WholeA[last + s] += da; r.WholeB[last + s] += db;
        }
        r.MinutesDone++; r.WholeFill++;
    }
}
