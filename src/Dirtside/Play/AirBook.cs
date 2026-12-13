using System.Numerics;
using System.Runtime.CompilerServices;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90): what the window knows of our aircraft, asked once a tick for everybody who shows them (the marks on the ground, both maps). And why a Sparrow came home without dropping: the rules
// empty its task the moment it turns for home, so the line it flew is kept here until then, and its reason stands over that line for a few seconds (plan 20, 3.5).
public sealed class AirBook
{
    private static readonly ConditionalWeakTable<PlayContext, AirBook> Each = new();
    public static AirBook Of(PlayContext c) => Each.GetOrCreateValue(c);

    private readonly CraftView[] _craft = new CraftView[64]; private int _n; private long _at = long.MinValue;

    /// <summary>The aircraft the player's side sees (our own: all of them).</summary>
    public ReadOnlySpan<CraftView> Craft(IWar war) { if (_at != war.Tick) { if (_at > war.Tick) Forget(); _at = war.Tick; _n = war.CopyCraft(_craft); Watch(war.Tick); } return _craft.AsSpan(0, _n); }

    /// <summary>An aircraft was just told something: asked afresh, so that it is seen in a pause too.</summary>
    public void Stale() => _at = long.MinValue;

    // ---- Why it came home

    private struct Flown { public int Number, Call; public Vector2 Mid; }
    /// <summary>A line that was flown for nothing: which call (a trip or a circle: the aircraft's Number below nought), where, why, and the tick it goes away.</summary>
    public struct Note { public int Call; public Vector2 At; public CraftWhy Why; public long Until; }
    private readonly Flown[] _flown = new Flown[64]; private readonly Note[] _notes = new Note[8]; private int _next;

    private void Forget() { Array.Clear(_flown); Array.Clear(_went); Array.Clear(_notes); }

    // The same for a Lifter Mach 1 that went home without doing its trip, and a Billygoat whose squad is gone: over the place it was sent to (the end of the trip it was nearer to). A supply route goes on and shows its own reason.
    private struct Went { public int Number; public CraftTask Task; public Vector2 At, End; } private readonly Went[] _went = new Went[64];
    private static bool Sent(CraftTask t) => t is CraftTask.Lift or CraftTask.CircleAt or CraftTask.CircleOver;
    private static bool ForNothing(CraftTask was, CraftWhy why) => was == CraftTask.Lift ? why is CraftWhy.BugsThere or CraftWhy.NoRoom or CraftWhy.NobodyCame or CraftWhy.Hit or CraftWhy.RocketBug : why == CraftWhy.SquadGone;
    private void Trips(long tick)
    {
        for (var k = 0; k < _went.Length; k++)
        {
            ref var w = ref _went[k]; if (w.Number == 0) continue; var at = -1; for (var i = 0; i < _n && at < 0; i++) if (_craft[i].Number == w.Number) at = i; if (at >= 0 && Sent(_craft[at].Task)) { w.Task = _craft[at].Task; w.At = new(_craft[at].TaskX, _craft[at].TaskZ); w.End = End(_craft[at]); continue; }
            if (at >= 0 && _craft[at].Task == CraftTask.None && ForNothing(w.Task, _craft[at].Why)) { var here = new Vector2(_craft[at].ToX, _craft[at].ToZ); Put(-w.Number, w.Task == CraftTask.Lift && Vector2.DistanceSquared(here, w.End) < Vector2.DistanceSquared(here, w.At) ? w.End : w.At, _craft[at].Why, tick); } w = default;
        }
        for (var i = 0; i < _n; i++)
        {
            ref readonly var a = ref _craft[i]; if (!Sent(a.Task)) continue; var free = -1; var had = false; for (var k = 0; k < _went.Length && !had; k++) if (_went[k].Number == a.Number) had = true; else if (_went[k].Number == 0 && free < 0) free = k; if (!had && free >= 0) _went[free] = new Went { Number = a.Number, Task = a.Task, At = new(a.TaskX, a.TaskZ), End = End(a) };
        }
    }
    private void Put(int call, Vector2 at, CraftWhy why, long tick) { _notes[_next] = new Note { Call = call, At = at, Why = why, Until = tick + (long)(InterfaceData.Now.Calls.NoteSeconds * ISimView.TicksPerSecond) }; _next = (_next + 1) % _notes.Length; }
    private static bool ForNothing(CraftWhy why, CraftDoing doing) => why is CraftWhy.Hit or CraftWhy.Unseen or CraftWhy.BugsGone or CraftWhy.OursThere or CraftWhy.RocketBug or CraftWhy.NoLine or CraftWhy.StripPeople or (>= CraftWhy.StripShort and <= CraftWhy.NoLoad)
        || why is CraftWhy.StripCut or CraftWhy.NoStrip && doing is CraftDoing.Parked or CraftDoing.Readying or CraftDoing.Taxiing or CraftDoing.Landed; // v0310-strike: it never got off; in the air those two say why it isn't down yet

    private void Watch(long tick)
    {
        Trips(tick);
        for (var k = 0; k < _flown.Length; k++)
        {
            ref var f = ref _flown[k]; if (f.Number == 0) continue; var at = -1; for (var i = 0; i < _n; i++) if (_craft[i].Number == f.Number) { at = i; break; }
            if (at >= 0 && _craft[at].Call == f.Call) { f.Mid = Middle(_craft[at]); continue; } /* the line may move under it (a Rocket bug that walks on): the words go over where it lies at the end */ if (at >= 0 && _craft[at].Call == 0 && ForNothing(_craft[at].Why, _craft[at].Doing) && !Noted(f.Call, tick)) Put(f.Call, f.Mid, _craft[at].Why, tick);
            f = default; // it flies another line, came home, or is lost
        }
        for (var i = 0; i < _n; i++)
        {
            ref readonly var a = ref _craft[i]; if (a.Call == 0) continue; /* v0310-strike: one whose load is still being hung has its line, and no Task yet */ var free = -1; var had = false; for (var k = 0; k < _flown.Length && !had; k++) if (_flown[k].Number == a.Number) had = true; else if (_flown[k].Number == 0 && free < 0) free = k;
            if (!had && free >= 0) _flown[free] = new Flown { Number = a.Number, Call = a.Call, Mid = Middle(a) };
        }
    }

    private static Vector2 Middle(in CraftView a) => new Vector2(a.TaskX + a.TaskToX, a.TaskZ + a.TaskToZ) / 2;

    /// <summary>A reason stands over this call's line now.</summary>
    public bool Noted(int call, long tick) { foreach (ref readonly var n in _notes.AsSpan()) if (n.Call == call && call != 0 && n.Until > tick) return true; return false; }
    /// <summary>The reasons, old ones too: look at Until.</summary>
    public ReadOnlySpan<Note> Notes => _notes;

    /// <summary>Where a task's far end is: what it was told to go to; a task with one place only: that.</summary>
    public static Vector2 End(in CraftView a) => a.TaskToX == 0 && a.TaskToZ == 0 ? new(a.TaskX, a.TaskZ) : new(a.TaskToX, a.TaskToZ);
}
