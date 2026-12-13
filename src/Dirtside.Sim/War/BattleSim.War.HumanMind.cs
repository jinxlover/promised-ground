using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.2.1 (playable bugs; track v021-humanai; E:/Dirtside-data/v021-prep/00-design.md 2.4): the ship played by the computer, in a war the person plays as the bugs.
// It is a full player of our side: it builds mines and works (HumanPlan.cs), researches, makes people, fits kit, supplies the front, scouts, defends and attacks (HumanArmy.cs), through
// the ordinary orders and the rules' own checks (CanBuild, the ship's lines, the fitting hall), from its own seat at war.humanAi's delay and hand limit. The fighting itself is the AI
// commander's (Commander.cs): it hands every fighting squad over and only says Defend or Advance, and where.
//
// WHAT IT MAY KNOW (the rule for every line of these files; only the helpers below read the war):
// - its own side wholly, from the rules' own state: our squads, buildings, stores, population, research, influence;
// - the planet's ore fields only where our side found them (Patch.Found);
// - the bugs only through our side's eyes: w.Sight (Bugs: the nests we know, Seen: the land we have seen), bug buildings with Known as last seen (Structure.SeenAt...), the Hive
//   only once Known, and the orbit guess (HiveGuess). Never _houses, _hive, bug bodies, w.BugSight, Structure.Bug*, Patch.FoundBugs.
// - Its whole think runs inside ViewAs(Side.Humans) (contract B), so anything it or the commander reads through IWar is told from our side's eyes, never the person's.
// Its hand (HumanGive) never calls Give: the person's door and the battle's order number are the person's. One thread (the step), nothing made per tick.
public sealed partial class BattleSim
{
    private readonly HumanMindState _humans = new();

    /// <summary>Keys of its economy decisions in its seat (a squad's own orders use the squad's number).</summary>
    private const int KeyHome = 10000, KeyLabour = 10001, KeyEngineers = 10002, KeyDepot = 10003, KeyResearch = 10004, KeySquad = 10005, KeyAttack = 10006, KeyKit = 10007, KeyUnkit = 10008,
        KeyWorks = 10100, KeyMine = 10200, KeyMake = 10300, KeyGun = 10400, KeyDefence = 10500, KeySwitch = 11000; // list keys: the entry's place added (lists under 100 long); KeySwitch: the works' slot

    /// <summary>The ship's computer player has its turn: every tick its due orders land; every war.humanAi.think seconds it thinks, through our side's eyes. From StepWar, only in a bug war.</summary>
    private void StepHumanMind()
    {
        if (_w is not { } w || w.Ship.Ruin) return; var m = _humans; var seat = m.Seat; HumanSeatFromData(seat);
        while (seat.Next(_tick, out var p)) HumanGive(p.Order);
        var every = Math.Max(1, (int)(_d.HumanAi.Think * ISimView.TicksPerSecond)); if ((_tick + 11) % every != 0) return;
        ViewAs(Side.Humans); try { HumanThink(); } finally { ViewAs(Side.Nobody); }
    }

    /// <summary>Its seat's numbers (war.json humanAi): the delay the New Game difficulty sets in a bug war, and the hand limit. The AI commander sits at it too in a bug war (AideSeat).</summary>
    internal void HumanSeatFromData(Seat seat) { var h = _d.HumanAi; seat.Delay = h.Delay; seat.Hand = h.Orders; seat.Per = h.OrdersPer; }

    /// <summary>A decision: it lands from the seat after the delay.</summary>
    private void HumanDecide(int key, in Told o) { var seat = _humans.Seat; HumanSeatFromData(seat); HumanOwes(key, o); /* v0.3.5 (v035-shipai, C02): owed from now on (HumanPlan.cs) */ seat.Decide(key, o, _tick); }

    /// <summary>One thought: what each errand needs now, the army, then the economy, each need at most one new decision.</summary>
    private void HumanThink()
    {
        var n = HumanNames(); HumanArmy(n); HumanPlan(n); HumanCalls(); HumanFlag(); // v0.3.2 (contract): v032-orbit's calls, v032-field's fall-back flag (BattleSim.V032.cs)
    }

    // ---- Its hand

    /// <summary>One of its orders lands: through its gate, then down the paths the person's orders take inside Give, past the door and the battle's order number (as the AI commander's do).
    /// Any order to one of our squads but Auto takes it back from the commander first (TakeBack), so the commander does not undo it at its next think.</summary>
    private void HumanGive(in Told o)
    {
        if (_w is null || !float.IsFinite(o.X + o.Z + o.ToX + o.ToZ) || !HumanMay(o)) return;
        if (HumanSquadOrder(o.Kind) && o.Kind != OrderKind.Auto) TakeBack(o.Group);
        if (VehicleOrder(o)) return; // boarding a transport, a transport's Unload (War/BattleSim.War.TruckOrders.cs)
        if (CrateHeard(o)) return; // Fetch, a carrying squad's Unload, a crate's Takes (War/BattleSim.War.Crates.cs)
        if (o.Kind >= OrderKind.Build && !HumanSquadOrder(o.Kind)) { GiveWarBand(o); return; } // Build, Remove, Make, Unmake, Switch, Research (it lays "asked", as the person does: far outlines get Engineers sent)
        var q = _squads[o.Group]; if (q.Band >= 0) { GiveToBand(_squads[q.Band], o); return; } GiveSquad(q, o);
    }

    private static bool HumanSquadOrder(OrderKind k) => k is OrderKind.Move or OrderKind.Attack or OrderKind.Hold or OrderKind.Back or OrderKind.Stop or OrderKind.Auto or OrderKind.Fetch or OrderKind.Unload;

    /// <summary>Its gate: only our side's things. Our squads (moves, holds, Auto, a crate fetched or set down, a transport's Unload), our building kinds anywhere, makes at our ship and kit at
    /// our fitting halls, recipes at our works, research, a crate's switches. Never a household, a gun battery, a bug kind or a bug building.</summary>
    private bool HumanMay(in Told o)
    {
        var w = _w!;
        if (HumanSquadOrder(o.Kind)) return OurSquad(o.Group);
        switch (o.Kind)
        {
            case OrderKind.Build: return (uint)o.What < (uint)_d.Buildings.Length && _d.Buildings[o.What] is { CanBuild: true } d && d.Whose == Side.Humans && (o.Group == -1 || OurSquad(o.Group));
            case OrderKind.Make or OrderKind.Unmake: return Find(o.Group) is { Side: Side.Humans, Ruin: false } s && (s == w.Ship || KindOf(s).Does == Purpose.Fitting || HasLine(KindOf(s))); // v0.3.4 (v034-garrison, B10): and our other line buildings
            case OrderKind.Switch: return Find(o.Group) is { Side: Side.Humans, Ruin: false } s2 && KindOf(s2).Does == Purpose.Works;
            case OrderKind.Takes: return Find(o.Group) is { Side: Side.Humans } c && c.Kind == CrateKind;
            case OrderKind.Research: return o.Group == -1;
            // ---- v0.3.2 (contract): its new tools (the tracks named use them through HumanDecide).
            case OrderKind.Call: return o.Man == -1 && (o.Group == -1 || CallTakesSquad(o.What) && OurSquad(o.Group)) && HumanStrikeClear(o) /* v0310-minds: never a strike with ours inside, asked as it lands */; // v032-orbit: a call from orbit; v0.3.10 (contract): Cover and Lift, for a squad
            case OrderKind.StripDraw: return o.Group == -1 && o.Man == -1 && (o.What == -1 || Find(o.What) is { Side: Side.Humans, Ruin: false }); // v0.3.10 (contract; v0310-strip)
            case OrderKind.CraftDo: return o.Man == -1 && CraftDoes(o); // v0.3.10 (contract; v0310-craft)
            case OrderKind.AskSend: return o.Man == -1 && o.Group > 0; // v0.3.10 (contract; v0310-asks)
            case OrderKind.FallFlag: return Find(o.Group) is { Side: Side.Humans, Ruin: false }; // v032-field: the fall-back flag on one of ours
            case OrderKind.FireHold: return o.Group >= Infantry && o.Group < Infantry + _batteries.Length; // v032-guns: its mortars hold a line (What -1 lifts it)
            case OrderKind.Deconstruct: return o.Group == -1 && !o.Then; // v0.3.4 (v034-hive, B15): its labourers clear our ruins (HumanRuins: a click on the ruin)
            // ---- v0.3.6 (contract; BattleSim.V036.cs hooks): false until the track fills its own
            case OrderKind.Mend: { var may = false; HumanMayMend(o, ref may); return may; } // v036-minds (D03): its Engineers to its own outline
            default: return false;
        }
    }

    /// <summary>One of our squads (every infantry place is ours) with somebody standing.</summary>
    private bool OurSquad(int g) => (uint)g < (uint)Infantry && _squads[g] is { Used: > 0 } q && Standing(q) > 0;

    // ---- Its knowledge: the only places it reads the war (the rule at the top of this file)

    /// <summary>A bug building our side knows, standing as we last saw it.</summary>
    private static bool KnownBugWork(Structure s) => s.Side == Side.Bugs && s.Known && s.SeenAt >= 0 && !s.SeenRuin && s.SeenBuilt >= 1;

    /// <summary>Our side knows of a bug building still standing.</summary>
    private bool HumansKnowBugWorks() { foreach (var s in _w!.Buildings) if (KnownBugWork(s)) return true; return false; }

    /// <summary>Where it attacks: the known bug building nearest the ship (where we saw it); else the orbit guess round the Hive. False: nothing known at all.</summary>
    private bool HumanTarget(out Vector2 at) => KnownBugWorkNear(_w!.Ship.X, _w.Ship.Z, out at); // v0.3.1 (plan 01 3.3): one search, shared with the squads' facing (Cover.cs)

    /// <summary>The way the bugs come from, as a unit vector from the ship: the nearest nest our side knows of, else the nearest known bug building, else the orbit guess; else +X.</summary>
    private Vector2 HumanThreatDir()
    {
        var w = _w!; var ship = new Vector2(w.Ship.X, w.Ship.Z); var bd = float.MaxValue; var at = ship + new Vector2(1, 0);
        foreach (ref readonly var b in w.Sight.Bugs.AsSpan()) { if (b.Able <= 0) continue; var d = Vector2.DistanceSquared(ship, new(b.X, b.Z)); if (d < bd) { bd = d; at = new(b.X, b.Z); } }
        if (bd == float.MaxValue && HumanTarget(out var t)) at = t; var v = at - ship; var l = v.Length(); return l < 1 ? new Vector2(1, 0) : v / l;
    }

    /// <summary>Our side has seen this ground.</summary>
    private bool HumansSaw(float x, float z) => _w!.Sight.SeenAt(x, z);

    // ---- Names in war.json, found once (and again when the numbers change)

    /// <summary>Its lists as numbers: each name of war.json humanAi found in the war's own data once. A name the data lacks is dropped (written in the war's log at the war's first
    /// thought), so a renamed thing never breaks a war. Made again after a load and when the numbers change; never per tick.</summary>
    internal sealed class HumanNameTable
    {
        public BattleData Of = null!;
        public int[] Homes = [], Works = [], WorksMany = [], Recipes = [], RecipesMany = [], Makes = [], MakesMany = [], Guns = [], GunsMany = [], Defences = [], DefencesMany = [], Kits = [], KitsMany = [], Research = [];
        public Good[] MineGood = []; public int[] MinesMany = [];
        public int MineKind = -1, DepotKind = -1, SquadMake = -1, LabourMake = -1, EngineerMake = -1, ClearingShort;
    }
    [Save.Made("made again from the numbers after a load, and when they change")] private HumanNameTable? _humanNames;

    private HumanNameTable HumanNames()
    {
        if (_humanNames is { } t && ReferenceEquals(t.Of, _d)) return t; var h = _d.HumanAi; var w = _w!; var ship = KindOf(w.Ship).Name; var log = !_humans.Began; _humans.Began = true;
        t = new HumanNameTable { Of = _d };
        void Drop(string list, string name) { if (log) Think($"The ship's computer: no {name} in war.json ({list})", w.Ship.X, w.Ship.Z); }
        int Building(string list, string name) { var k = BuildingKind(name); if (k >= 0 && _d.Buildings[k].Whose == Side.Humans && _d.Buildings[k].CanBuild) return k; if (k >= 0 && IsHangar(_d.Buildings[k])) return -1; /* v0310-hangar: not to be built yet */ Drop(list, name); return -1; }
        int MakeAt(string list, string name, bool research) { for (var i = 0; i < _d.Makes.Length; i++) if (_d.Makes[i].Name == name && _d.Makes[i].At == ship && (_d.Makes[i].Made == Made.Research) == research) return _d.Makes[i].Hidden ? -1 /* v0310-hangar */ : i; Drop(list, name); return -1; }
        (int[], int[]) Picks(string list, BattleData.HumanAiPick[]? picks, Func<string, string, int> find) { var p = picks ?? []; var a = new int[p.Length]; var b = new int[p.Length]; for (var i = 0; i < p.Length; i++) { a[i] = find(list, p[i].Name); b[i] = Math.Max(0, p[i].Many); } return (a, b); }
        t.Homes = Picks("homes", h.Homes, Building).Item1;
        (t.Works, t.WorksMany) = Picks("works", h.Works, Building); (t.Guns, t.GunsMany) = Picks("guns", h.Guns, Building); (t.Defences, t.DefencesMany) = Picks("defences", h.Defences, Building);
        (t.Recipes, t.RecipesMany) = Picks("recipes", h.Recipes, (l, n) => { var k = Array.FindIndex(_d.Recipes, r => r.Name == n); if (k < 0) Drop(l, n); return k; });
        (t.Makes, t.MakesMany) = Picks("makes", h.Makes, (l, n) => MakeAt(l, n, false));
        (t.Kits, t.KitsMany) = Picks("kits", h.Kits, (l, n) => { var k = Array.FindIndex(_d.Kits, x => x.Name == n); if (k < 0 || k >= 16) { Drop(l, n); return -1; } return k; });
        var mines = h.Mines ?? []; t.MineGood = new Good[mines.Length]; t.MinesMany = new int[mines.Length];
        for (var i = 0; i < mines.Length; i++) { if (!Enum.TryParse<Good>(mines[i].Name, true, out var g) || g == Good.None) { Drop("mines", mines[i].Name); g = Good.None; } t.MineGood[i] = g; t.MinesMany[i] = Math.Max(0, mines[i].Many); }
        var research = h.Research ?? []; t.Research = new int[research.Length]; for (var i = 0; i < research.Length; i++) t.Research[i] = MakeAt("research", research[i], true);
        for (var k = 0; k < _d.Buildings.Length; k++) { var b = _d.Buildings[k]; if (b.Whose != Side.Humans || !b.CanBuild) continue; if (b.Does == Purpose.Mine && t.MineKind < 0) t.MineKind = k; if (b.Does == Purpose.Depot && t.DepotKind < 0) t.DepotKind = k; }
        for (var i = 0; i < _d.Makes.Length; i++)
        {
            var mk = _d.Makes[i]; if (mk.At != ship) continue;
            if (mk.Made == Made.Squad && t.SquadMake < 0) t.SquadMake = i; else if (mk.Made == Made.Labourers && t.LabourMake < 0) t.LabourMake = i; else if (mk.Made == Made.Engineers && t.EngineerMake < 0) t.EngineerMake = i;
            else if (mk.Made == Made.ClearingSquad && mk.Makeup is { } up) { var s = 0; foreach (var e in up) if (e.StartsWith("shortgun", StringComparison.OrdinalIgnoreCase)) s++; t.ClearingShort = s; }
        }
        return _humanNames = t;
    }
}
