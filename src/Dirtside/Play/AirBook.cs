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

    // ---- Why it came home

    private struct Flown { public int Number, Call; public Vector2 Mid; }
    /// <summary>A line that was flown for nothing: which call, where, why, and the tick it goes away.</summary>
    public struct Note { public int Call; public Vector2 At; public CraftWhy Why; public long Until; }
    private readonly Flown[] _flown = new Flown[64]; private readonly Note[] _notes = new Note[8]; private int _next;

    private void Forget() { Array.Clear(_flown); Array.Clear(_notes); }
    private static bool ForNothing(CraftWhy why, CraftDoing doing) => why is CraftWhy.Hit or CraftWhy.Unseen or CraftWhy.BugsGone or CraftWhy.OursThere or CraftWhy.RocketBug or CraftWhy.NoLine or (>= CraftWhy.StripShort and <= CraftWhy.NoLoad)
        || why is CraftWhy.StripCut or CraftWhy.NoStrip && doing is CraftDoing.Parked or CraftDoing.Readying or CraftDoing.Taxiing or CraftDoing.Landed; // v0310-strike: it never got off; in the air those two say why it isn't down yet

    private void Watch(long tick)
    {
        for (var k = 0; k < _flown.Length; k++)
        {
            ref var f = ref _flown[k]; if (f.Number == 0) continue; var at = -1; for (var i = 0; i < _n; i++) if (_craft[i].Number == f.Number) { at = i; break; }
            if (at >= 0 && _craft[at].Call == f.Call) continue; if (at >= 0 && _craft[at].Call == 0 && ForNothing(_craft[at].Why, _craft[at].Doing) && !Noted(f.Call, tick)) { _notes[_next] = new Note { Call = f.Call, At = f.Mid, Why = _craft[at].Why, Until = tick + (long)(InterfaceData.Now.Calls.NoteSeconds * ISimView.TicksPerSecond) }; _next = (_next + 1) % _notes.Length; }
            f = default; // it flies another line, came home, or is lost
        }
        for (var i = 0; i < _n; i++)
        {
            ref readonly var a = ref _craft[i]; if (a.Call == 0) continue; /* v0310-strike: one whose load is still being hung has its line, and no Task yet */ var free = -1; var had = false; for (var k = 0; k < _flown.Length && !had; k++) if (_flown[k].Number == a.Number) had = true; else if (_flown[k].Number == 0 && free < 0) free = k;
            if (!had && free >= 0) _flown[free] = new Flown { Number = a.Number, Call = a.Call, Mid = new Vector2(a.TaskX + a.TaskToX, a.TaskZ + a.TaskToZ) / 2 };
        }
    }

    /// <summary>A reason stands over this call's line now.</summary>
    public bool Noted(int call, long tick) { foreach (ref readonly var n in _notes.AsSpan()) if (n.Call == call && call != 0 && n.Until > tick) return true; return false; }
    /// <summary>The reasons, old ones too: look at Until.</summary>
    public ReadOnlySpan<Note> Notes => _notes;

    /// <summary>Where a task's far end is: what it was told to go to; a task with one place only: that.</summary>
    public static Vector2 End(in CraftView a) => a.TaskToX == 0 && a.TaskToZ == 0 ? new(a.TaskX, a.TaskZ) : new(a.TaskToX, a.TaskToZ);
}
