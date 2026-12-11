using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.5 (v035-orders, C10; E:/Dirtside-data/v035-prep/plan-v035-orders.md section 1): Fire here. Ctrl+right-click on the ground with rifle squads in hand gives OrderKind.FireAt (Group the
// squad, X, Z the spot). For war.json fireHere.seconds its able riflemen, leader and machine gunner fire at that spot by the sergeant's suppressing fire (Sergeant.cs: Suppress, Suppressing,
// SuppressAt, SuppressFire: aimed a little above it, wide, held while one of ours is on the line); medics, launchers, engineers and carriers don't. A man with a bug to shoot shoots the bug.
// It ends when the time is up, when the squad sees a bug within fireHere.near (then it fights as always), on any order that moves or stops it (SquadTold; a Shift-queued one when its turn comes,
// FireHereObeyed; a fall-back of any kind, FireHereEnd from Give), and it never fires under Hold fire.
// It does not move them. Only rifle squads take it (vehicles have their own Fire). The hooks are the contract's (Battle/BattleSim.V035.cs); nothing here allocates once the war runs.
public sealed partial class BattleSim
{
    /// <summary>By squad: where it fires here and the tick it stops (0: it doesn't). Saved.</summary>
    private float[] _sgFireX = [], _sgFireZ = []; private int[] _sgFireUntil = [];

    private BattleData.FireHereData FH => _d.FireHere;

    /// <summary>Sized with the sergeant's tables (SergeantSize, one thread).</summary>
    private void FireHereSize(int n) { if (_sgFireUntil.Length == n) return; _sgFireX = new float[n]; _sgFireZ = new float[n]; _sgFireUntil = new int[n]; }

    /// <summary>The squad fires at its spot now: told to, the time not up, not under Hold fire. Any thread, reads only.</summary>
    private bool FireHereOn(Squad q) => (uint)q.I < (uint)_sgFireUntil.Length && _tick < _sgFireUntil[q.I] && !HoldsFire(q);

    /// <summary>GiveSquad's first line for FireAt (in a war): a rifle squad of ours fires at X, Z (clamped inside the map). Others refuse it quietly.</summary>
    partial void FireHereOrder(Squad q, in Told o)
    {
        if (q.Trade != Trade.Soldiers || q.I >= Infantry || IsPostCrew(q) || !float.IsFinite(o.X + o.Z)) return; FireHereSize(Infantry); if ((uint)q.I >= (uint)_sgFireUntil.Length) return;
        var edge = _g.Half - 2; var k = q.I; _sgFireX[k] = Math.Clamp(o.X, -edge, edge); _sgFireZ[k] = Math.Clamp(o.Z, -edge, edge);
        _sgFireUntil[k] = _tick + Math.Max(1, (int)(MathF.Max(0, FH.Seconds) * ISimView.TicksPerSecond)); if ((uint)k < (uint)_sgNext.Length) _sgNext[k] = 0; // the sergeant looks at once
        Log(q.I, true, Side.Humans, Choice.OpenFire, Why.Ordered, _sgFireX[k], _sgFireZ[k], -1);
    }

    /// <summary>GiveSquad, any other order: one that moves or stops the squad ends Fire here. Its places, its stance, Hold fire and Face keep it; an order queued behind what it does (Shift)
    /// ends it when its turn comes (FireHereObeyed).</summary>
    partial void SquadTold(Squad q, in Told o)
    {
        if ((uint)q.I >= (uint)_sgFireUntil.Length || _sgFireUntil[q.I] == 0 || o.Kind is OrderKind.Post or OrderKind.Stance or OrderKind.HoldFire or OrderKind.Face || Queued(q, o)) return;
        _sgFireUntil[q.I] = 0;
    }

    /// <summary>Obey (Battle/BattleSim.Hands.cs): an order carried out now, given at once or its turn in the queue (Shift). Any but Face ends Fire here.</summary>
    private void FireHereObeyed(Squad q, in Told o) { if (o.Kind != OrderKind.Face) FireHereEnd(q); }

    /// <summary>Fire here is over for this squad (an order, or Give's fall-back: the player's Back, gas at a port, a squad giving ground). Writes only this squad's entry.</summary>
    private void FireHereEnd(Squad q) { if ((uint)q.I < (uint)_sgFireUntil.Length) _sgFireUntil[q.I] = 0; }

    /// <summary>Doing(Squad): "Firing here" while its men do.</summary>
    partial void FireHereWord(Squad q, ref string? word) { if (FireHereOn(q) && SergeantRuns(q)) word = FiringHere; }
    private const string FiringHere = "Firing here";

    /// <summary>CopyGroups: the spot while it fires there (the window's small cross).</summary>
    partial void FireHereAt(Squad q, ref float x, ref float z) { if (!FireHereOn(q) || !SergeantRuns(q)) return; x = _sgFireX[q.I]; z = _sgFireZ[q.I]; }

    /// <summary>The sergeant's look (Suppress, his own squad only): a bug seen within fireHere.near ends it; else the riflemen, leader and gunner with no bug of their own are told to fire at the
    /// spot. True: it is on (the plain suppressing fire waits).</summary>
    private bool FireHereLook(Squad q)
    {
        if (!FireHereOn(q)) return false; var near = MathF.Max(0, FH.Near);
        for (var j = 0; j < q.SeenN; j++) if (q.SeenAt[j] < near && _s[q.Seen[j]].Alive) { _sgFireUntil[q.I] = 0; return false; }
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; var slot = i - q.First; if (!b.Able || b.Broken || b.Role is not (Role.Gunner or Role.Rifleman or Role.Leader) || (uint)slot >= (uint)q.PlanTarget.Length) continue;
            if (q.SeenN == 0 || q.PlanTarget[slot] < 0) q.PlanTarget[slot] = Suppressed; // a man given a bug keeps it
        }
        return true;
    }

    /// <summary>SuppressAt while it fires here: the spot itself.</summary>
    private Vector2 FireHereSpot(Squad q) => new(_sgFireX[q.I], _sgFireZ[q.I]);
}
