using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.9 (v039-think, issue 37, N3): what one body has in mind, for the developer panel's Thoughts. The reasons are stored where the choices are made: by Log for every choice written to the
// log, by the order door for orders, and by the tracks' own files where a squad or a nest sets out by itself (Squad.Because, Household.Because). Nothing here changes the battle.
public sealed partial class BattleSim
{
    /// <summary>The order now being given is the AI commander's (GiveAide).</summary>
    [Save.Made("set and cleared within one order")] private bool _aideTells;

    /// <summary>Log, one thread: somebody's choice and its reason are kept with him, or with his squad or nest. An order's own reason is kept at the door (OrderedBy), because the rules give
    /// themselves orders too; arriving is no new reason to be there; a sergeant's taking over is not what the squad does.</summary>
    private void Chose(int who, bool group, Side side, Choice what, Why why)
    {
        if (!group) { var i = SlotOf(who); if (i < 0) return; ref var b = ref _b[i]; b.Did = what; b.Because = why; b.DidAt = (int)_tick; return; }
        if (what is Choice.TakeLead or Choice.Withdraw) return; var keep = why is Why.None or Why.Ordered;
        if (side == Side.Bugs) { if ((uint)who >= (uint)_houses.Length) return; var h = _houses[who]; h.Did = what; if (!keep || _w is null || On(CheatKind.CommandBugs)) h.Because = why; return; }
        if ((uint)who >= (uint)_squads.Length) return; var q = _squads[who]; q.Did = what; if (!keep && (why != Why.Reached || q.Because == Why.None)) q.Because = why;
    }

    /// <summary>GiveSquad: whose order this is. One the squad gives itself leaves both as they are: whoever gave it stores the reason.</summary>
    private void OrderedBy(Squad q, in Told o)
    {
        if (o.Kind is OrderKind.Face or OrderKind.Stance or OrderKind.HoldFire or OrderKind.Post) return; var by = _byHand ? 1 : _aideTells ? 2 : _stage is { Speaking: true } ? 3 : 0; if (by == 0) return;
        if (by == 2 && o.Kind == OrderKind.Back) return; // a fall back the squad chose itself comes by the commander's hand: its own reason stands
        q.ToldBy = (byte)by; q.ToldWhat = o.Kind; q.Because = by == 1 ? Why.Ordered : by == 2 ? Why.CommanderOrdered : Why.PlanOrdered;
    }

    /// <summary>A squad slot used again: nothing is left of whoever had it before.</summary>
    private static void FreshMind(Squad q) { q.Did = Choice.Nothing; q.ToldBy = 0; q.ToldWhat = default; }

    /// <summary>SetDoing: the reason a nest has for each thing the Hive gives it to do.</summary>
    private static Why WhyDoing(byte doing) => doing switch
    {
        HiveMind.Attacking => Why.InAttack, HiveMind.Defending => Why.HomeThreatened, HiveMind.Founding => Why.Founding, HiveMind.Scouting => Why.KnowTooLittle, HiveMind.Watching => Why.Watching,
        HiveMind.Looking => Why.Looking, HiveMind.Regrouping => Why.TooFewLeft, HiveMind.Patrolling => Why.OnPatrol, HiveMind.Answering => Why.Summoned, HiveMind.Robbing => Why.ForPlanks, _ => Why.NothingToDo
    };

    /// <summary>What to call a body: "rifleman", "Blade bug", "howitzer tank".</summary>
    public string CallOf(int body)
    {
        var i = SlotOf(body); if (i < 0) return ""; ref var b = ref _b[i]; if (b.Role != Role.Driver || (uint)b.Group >= (uint)_squads.Length) return TradeOf(b.Role);
        return _squads[b.Group].Trade switch { Trade.Armed => "Sower", Trade.Plough => "Plough", Trade.GunTank => "howitzer tank", Trade.Tank => "Ox", Trade.Thatch => "Thatch", _ => "truck" };
    }

    partial void ThoughtOf(int i, ref ThoughtNow thought, ref bool known)
    {
        ref var b = ref _b[i]; ref var t = ref _task[i]; known = true; var bug = b.Side == Side.Bugs; var far = (t.X - b.X) * (t.X - b.X) + (t.Z - b.Z) * (t.Z - b.Z) > 9;
        var at = b.Threat >= 0 ? b.Threat : b.Target; var target = (uint)at < (uint)_b.Length && _b[at].Alive && !_b[at].Gone ? _b[at].Id : -1;
        var own = b.Did != Choice.Nothing && _tick - b.DidAt <= 3 * ISimView.TicksPerSecond; var what = own ? b.Did : Choice.Nothing; var why = own ? b.Because : t.Why; // what he chose himself, for three seconds; then what his group asks of him
        var has = false; var told = OrderKind.Hold; var hand = false; var follows = -1; var nerve = 1f; var reached = true;
        if (bug)
        {
            if ((uint)b.Group >= (uint)_houses.Length) { known = false; return; } var h = _houses[b.Group]; nerve = Math.Clamp(h.Will, 0, 1); reached = HiveReaches(h); var lead = Beadle(i); if (lead >= 0 && lead != i) follows = _b[lead].Id;
            var doing = (uint)h.I < (uint)_hive.Doing.Length ? _hive.Doing[h.I] : HiveMind.Home; var held = _w is not null && HeldByPlayer(h.I); var kept = held && (uint)h.I < (uint)_hive.HeldOrder.Length ? _hive.HeldOrder[h.I] : default;
            if (_w is null) { hand = has = h.Player; told = h.Plan == Plan.Attack ? OrderKind.Attack : OrderKind.Move; }
            else if (held) { hand = has = true; told = kept.Group == 1 ? kept.Kind : h.Plan == Plan.Attack ? OrderKind.Attack : OrderKind.Move; }
            else if (doing != HiveMind.Home && reached) { has = true; told = h.Plan == Plan.Attack ? OrderKind.Attack : OrderKind.Move; }
            if (why == Why.None) why = h.Leg != 0 ? Why.Losses : _w is not null && !h.Awake && h.Because is Why.None or Why.NothingToDo ? Why.Asleep : h.Because; if (target >= 0 && why is Why.None or Why.NothingToDo or Why.Asleep) why = Why.TargetNear; /* v0.3.10 (issue 66): it has somebody, so the plain truth */ if (what == Choice.Nothing && why == h.Because) what = h.Did;
        }
        else
        {
            nerve = Math.Clamp(b.Nerve / MathF.Max(1e-3f, _d.People.Nerve), 0, 1); if ((uint)b.Group >= (uint)_squads.Length) { known = false; return; } var q = _squads[b.Group];
            has = q.ToldBy != 0; told = q.ToldWhat; hand = q.ToldBy == 1; var lead = q.Leader; if (lead == i || lead < 0 || !_b[lead].Able) lead = (uint)q.Follows < (uint)Infantry ? _squads[q.Follows].Leader : q.Band >= 0 && q.Band != q.I ? _squads[q.Band].Leader : -1; if (lead >= 0 && lead != i && _b[lead].Able) follows = _b[lead].Id;
            var still = !far && target < 0 && b.Act == Act.Idle;
            if (b.Down) { what = Choice.Nothing; why = Why.NeedsHelp; } else if (b.Broken) { what = Choice.Run; why = Why.Afraid; } else if (!own && b.Press >= _d.People.Pinned) why = Why.Pinned;
            else if (target >= 0 && q.HoldFire && !own) why = Why.HoldingFire;
            else if (why == Why.None && b.Role == Role.Hand && still) why = Why.NoWork;
            else if (why == Why.None) { why = q.Because == Why.None ? still ? Why.NoOrders : Why.None : still && q.Because is Why.Ordered or Why.CommanderOrdered or Why.PlanOrdered && !OnTheMove(q) && q.ToldWhat is not (OrderKind.Hold or OrderKind.Stop) ? Why.Waiting : q.Because; if (what == Choice.Nothing && why == q.Because) what = q.Did; }
        }
        thought = new ThoughtNow(b.Id, GroupOf(b.Id), has, told, hand, what, why, far ? t.X : float.NaN, far ? t.Z : float.NaN, target, follows, nerve, reached);
    }

    /// <summary>A standing nest or a Psybug reaches this household now, as the Hive's own second look has it (LinkHive); one no place of the Hive owns: by its circles and its own Psybugs.</summary>
    private bool HiveReaches(Household h)
    {
        if (_w is null) return h.Beadles > 0; var m = _hive; if ((uint)h.I >= (uint)m.PlaceOf.Length || m.PlaceOf[h.I] < 0) return PsybugsWith(h) > 0 || InNestRange(h.X, h.Z); return !m.Wild[h.I] && m.Cut[h.I] < 0;
    }
}
