using System.Numerics;
using Dirtside.Sim;
using LiftingData = Dirtside.Sim.Battle.BattleData.LiftingData;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 3.1, 3.2, 5.4, 5.5): the calls that fly our own aircraft, as the window holds them: the places on the bar, the load or the way down picked, the line being
// drawn, the one way an order is made of them and the one place the rules are asked about it (IWar.GuessCall), for the ground and both maps alike. The rules answer; nothing here decides.
// A call whose row the rules don't give isn't here, so it doesn't show.
public sealed partial class CallAim
{
    /// <summary>The call in hand, by the number of its row (CallInfo.Number): that is what an order carries. Its place on the bar differs, as hidden rows are left out. -1 none.</summary>
    public int Row { get; private set; } = -1;
    /// <summary>Its place on the bar, -1 none (or its row is gone).</summary>
    public int InHand => PlaceOf(Row);
    private int PlaceOf(int row) { if (row >= 0) for (var k = 0; k < InfoN; k++) if (Infos[k].Number == row) return k; return -1; }
    /// <summary>The call in hand is of this kind.</summary>
    public bool Holds(CallKind kind) => InHand is >= 0 and var k && Infos[k].Kind == kind;
    /// <summary>One of our own aircraft flies it: Strike, Cover or Lift.</summary>
    public bool Flies => Holds(CallKind.Strike) || Holds(CallKind.Cover) || Holds(CallKind.Lift);

    /// <summary>Strike: the load picked (Crew: they choose). Lift: by ropes; kept until it is changed.</summary>
    public CraftLoad Load { get; private set; } public bool Ropes { get; private set; }
    /// <summary>The ship's own run while the Strike tile stands in its place: load 8 shows its wait, its price and why not. False: the rules don't give it.</summary>
    public bool HasShip { get; private set; } public CallInfo Ship { get; private set; }

    /// <summary>Where the call would go: from (where the mouse is, or was pressed) to; the squad of ours under the mouse (Cover); a button is down, and drawn away from where it went down.</summary>
    public Vector2? At { get; private set; } public Vector2 To { get; private set; } public int Squad { get; private set; } = -1; public bool Drawn { get; private set; }
    /// <summary>Lift: the squads in hand and where they stand. Others: somebody is in hand, but no squad.</summary>
    public readonly int[] Squads = new int[16]; public readonly Vector2[] SquadsAt = new Vector2[16]; public int SquadN; public bool Others;
    /// <summary>How many each of them is, and what a Lifter Mach 1 carries: how many flights it takes (Flights).</summary>
    public readonly int[] SquadMen = new int[16]; public LiftingData Carries = FirstLifting;
    /// <summary>The land under the mouse on the small or the big map while one of these is in hand; null: the mouse is on neither. The map sets it each frame it is drawn.</summary>
    public Vector2? OnMap;

    public const string OursThere = "Ours are there", OnlySquads = "Squads only";

    public void Take(int place) { if ((uint)place >= (uint)InfoN) return; if (Infos[place].Number != Row) Load = CraftLoad.Crew; Row = Infos[place].Number; Let(); }
    public void PutAway() { if (Row < 0 && At is null) return; Row = -1; Load = CraftLoad.Crew; Let(); }
    private void Let() { At = null; Squad = -1; Drawn = false; SquadN = 0; Others = false; Array.Clear(_kept); }
    public void Point(Vector2? at, Vector2 to, int squad, bool drawn) { At = at; To = to; Squad = squad; Drawn = drawn; }

    /// <summary>A number key or a click in the row beside the tiles: the load (the same again: the crew choose), or land and ropes. False: the call in hand has no such number.</summary>
    public bool Pick(int number)
    {
        if (Holds(CallKind.Strike) && number is >= 1 and <= (int)CraftLoad.Ship) { Load = Load == (CraftLoad)number ? CraftLoad.Crew : (CraftLoad)number; return true; }
        if (Holds(CallKind.Lift) && number is 1 or 2) { Ropes = number == 2; return true; } return false;
    }
    /// <summary>How many the row beside the tiles holds now: 0, no row.</summary>
    public int Choices => Holds(CallKind.Strike) ? (int)CraftLoad.Ship : Holds(CallKind.Lift) ? 2 : 0;

    /// <summary>The calls as the rules give them, in the bar's order: Strike stands where the ship's run stood (its second place), which then is load 8; Cover and Lift come last.</summary>
    public void Read(IWar? war)
    {
        InfoN = war?.CopyCallInfos(Infos) ?? 0; HasShip = false; var strike = Find(CallKind.Strike);
        if (strike >= 0)
        {
            if (Find(CallKind.Bombing) is >= 0 and var ship) { Ship = Infos[ship]; HasShip = true; Infos[ship] = Infos[strike]; Out(strike); }
            else { var s = Infos[strike]; Out(strike); var to = Math.Min(1, InfoN); for (var k = InfoN; k > to; k--) Infos[k] = Infos[k - 1]; Infos[to] = s; InfoN++; }
        }
        Last(CallKind.Cover); Last(CallKind.Lift); InfoN = Math.Min(InfoN, Most);
    }
    /// <summary>The tiles the bar has room for.</summary>
    public const int Most = 8;
    private int Find(CallKind kind) { for (var k = 0; k < InfoN; k++) if (Infos[k].Kind == kind) return k; return -1; }
    /// <summary>What the rules say of calls of this kind now. False: there are none.</summary>
    public bool Info(CallKind kind, out CallInfo info) { var k = Find(kind); info = k >= 0 ? Infos[k] : default; return k >= 0; }
    private void Out(int place) { for (var k = place; k < InfoN - 1; k++) Infos[k] = Infos[k + 1]; InfoN--; }
    private void Last(CallKind kind) { if (Find(kind) is not (>= 0 and var k)) return; var i = Infos[k]; Out(k); Infos[InfoN++] = i; }

    // ---- The order, and the rules' answer to it

    /// <summary>The orders a call from here to there would be: one, or with Lift one for each squad in hand. Nobody in hand: a supply route. None: somebody is in hand who can't fly.</summary>
    public int Orders(Vector2 from, Vector2 to, int squad, Span<Order> into)
    {
        if (InHand is not (>= 0 and var place)) return 0; var kind = Infos[place].Kind; if (kind is not (CallKind.Bombing or CallKind.Strike or CallKind.Cover)) to = from;
        var dir = kind == CallKind.Strike ? (byte)Load : kind == CallKind.Lift && Ropes ? (byte)1 : (byte)0; var o = new Order(OrderKind.Call, kind == CallKind.Cover ? squad : -1, from.X, from.Y, to.X, to.Y, What: Row, Dir: dir);
        if (kind != CallKind.Lift || SquadN == 0 && !Others) { into[0] = o; return 1; } var n = Math.Min(SquadN, into.Length); for (var k = 0; k < n; k++) into[k] = o with { Group = Squads[k] }; return n;
    }

    private struct Kept { public Order Asked; public CallGuess Said; public long Tick, At; public bool Any; }
    private readonly Kept[] _kept = new Kept[16]; private readonly Order[] _ask = new Order[16];
    private const int Every = 5; private const long Pause = 200; // ticks an answer to the same question is good for; milliseconds between two questions for each squad after the first while the mouse moves

    /// <summary>No answer yet (online: it is on its way).</summary>
    public static bool Unanswered(in CallGuess g) => !g.Can && string.IsNullOrEmpty(g.Why);

    /// <summary>What the rules say of a call from here to there, with what is picked and who is in hand. Several squads: how long until the last, all trips together, and why for the first that can't go.</summary>
    public CallGuess Ask(IWar war, Vector2 from, Vector2 to, int squad, out string refused)
    {
        refused = ""; var n = Orders(from, to, squad, _ask); if (n == 0) return new CallGuess(false, OnlySquads, -1, 0, 0, 0); CallGuess all = default; var now = Environment.TickCount64; var any = false;
        for (var k = 0; k < n; k++)
        {
            ref var h = ref _kept[k]; var same = h.Any && h.Asked == _ask[k]; var fresh = same && war.Tick - h.Tick is >= 0 and < Every;
            if (!fresh && !(k > 0 && h.Any && !same && now - h.At < Pause && h.Asked.What == _ask[k].What && h.Asked.Dir == _ask[k].Dir && h.Asked.Group == _ask[k].Group)) { var g = war.GuessCall(_ask[k]); h = new Kept { Asked = _ask[k], Said = g, Tick = war.Tick, At = now, Any = !Unanswered(g) }; }
            ref readonly var s = ref h.Said; if (!s.Can) { if (refused == "") refused = s.Why ?? ""; if (k == 0) all = s; continue; }
            all = any ? all with { Seconds = MathF.Max(all.Seconds, s.Seconds), Trips = all.Trips + s.Trips } : s; any = true;
        }
        if (!any) all = all with { Can = false, Why = refused }; else if (all.Trips > 1 && n > 1) all = all with { Trips = all.Trips - Shared(n) }; return all;
    }

    /// <summary>The trips fewer it takes because small squads in one hand who stand close together fly as one, as the rules do it (Shares, BattleSim.War.CraftLift.cs): the rules answer for one squad at a time.</summary>
    private int Shared(int n)
    {
        Span<int> men = stackalloc int[16]; Span<Vector2> mid = stackalloc Vector2[16]; int flights = 0, fewer = 0; var seats = Math.Max(1, Carries.Seats); for (var k = 0; k < n; k++)
        {
            if (!_kept[k].Said.Can || _kept[k].Said.Trips != 1) continue; var with = -1; for (var f = 0; f < flights && with < 0; f++) if (men[f] + SquadMen[k] <= seats && Vector2.Distance(mid[f], SquadsAt[k]) < Carries.Reach) with = f;
            if (with < 0) { men[flights] = SquadMen[k]; mid[flights++] = SquadsAt[k]; continue; } mid[with] = (mid[with] * men[with] + SquadsAt[k] * SquadMen[k]) / Math.Max(1, men[with] + SquadMen[k]); men[with] += SquadMen[k]; fewer++;
        }
        return fewer;
    }
    /// <summary>The same for what the hand holds over the ground.</summary>
    public CallGuess Ask(IWar war, out string refused) => Ask(war, At ?? default, To, Squad, out refused);

    /// <summary>Where a Lifter Mach 1 comes down or hangs: its numbers, as the battle goes by them, else the first ones (an online guest holds no battle data).</summary>
    public static LiftingData Lifting(PlayContext c) => c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Lifting : FirstLifting; private static readonly LiftingData FirstLifting = new();

    // ---- The loads' names and pictures, by their number

    private static readonly string[] Shown = ["Crew's choice", "Cannon", "Bombs", "Small bombs", "Fire bombs", "Smoke", "Rockets", "Big bomb", "From the ship"];
    private static readonly string[] Icons = ["load.crew", "load.cannon", "load.bombs", "load.small_bombs", "load.fire_bombs", "load.smoke", "load.rockets", "load.big_bomb", "load.ship"];
    public static string LoadIcon(CraftLoad load) => Icons[Math.Min((int)load, Icons.Length - 1)];
    /// <summary>The player's word for a load: craft.json's, else the first one.</summary>
    public static string LoadName(PlayContext c, CraftLoad load) { var k = (int)load; return k is >= 1 and <= 7 && c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } && k <= d.CraftLoads.Length ? d.CraftLoads[k - 1].Shown : Shown[Math.Min(k, Shown.Length - 1)]; }
}
