using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 contract (issue 74, docs/reports/v0310-contract.md): the constants, the fixed lists, the one place that clears them, and every hook a track fills from its own file. Owned by the contract:
// a track never edits this file; it implements its partial methods in its own file (one implementation each). With none filled the game plays as v0.3.9: every hook is an empty partial method (the
// compiler drops the call) and every list stays empty.
public sealed partial class BattleSim
{
    // ---- Constants (append-only)
    /// <summary>Munitions (Launch's What): a Sparrow's cannon, bombs, small bombs, fire cans, smoke cans, rockets and big bomb (v0310-strike; a Billygoat's guns use the first and the rockets);
    /// a Rocket bug's dart and an aircraft's hot clinker (v0310-rocket-bug).</summary>
    internal const byte CraftShell = 22, CraftBomb = 23, CraftSmallBomb = 24, CraftFireCan = 25, CraftSmokeCan = 26, CraftRocket = 27, CraftBigBomb = 28, SnufferDart = 29, HotClinker = 30;
    /// <summary>InspectBug code (HoverLabel word): "Growing", a Rocket bug growing its darts again. "Feeling" is <see cref="BugFeels"/>.</summary>
    public const byte BugGrows = 22;
    /// <summary>The first aircraft's Number. Far above any building's, as Body.Within holds either.</summary>
    internal const int FirstCraft = 1_000_000;
    private const int MostCraft = 64, MostStrips = 8, MostHangars = 32, MostDarts = 12, MostBurntWoods = 1024;

    /// <summary>What our aircraft drop and fire (not the dart, not the clinker).</summary>
    private static bool FromCraft(int what) => what is >= CraftShell and <= CraftBigBomb;

    /// <summary>The kind number of bug_snuffer (v0310-rocket-bug); -1 while bodies.json has no such kind.</summary>
    internal int SnufferKind => _snufferKind != -2 ? _snufferKind : _snufferKind = Array.FindIndex(_d.Kinds, k => k.Name == "bug_snuffer");
    [Save.Made("found again by its name")] private int _snufferKind = -2;

    // ---- The lists (saved; fixed, so nothing is made while the war runs). What is in a slot: War/CraftSlots.cs.
    private readonly CraftSlot[] _craft = new CraftSlot[MostCraft]; private int _craftGiven;
    private readonly StripSlot[] _strips = new StripSlot[MostStrips];
    private readonly HangarSlot[] _hangars = new HangarSlot[MostHangars]; private readonly BaySlot[] _bays = new BaySlot[MostHangars * 2];
    private readonly DartSlot[] _darts = new DartSlot[MostDarts]; private int _dartsGiven;
    private AskSlot _ask; private int _asksGiven;
    /// <summary>The burnt woods, by the squares of <see cref="ILand.TreeCell"/> metres: a ring (the oldest goes when it is full). _burntWoodN: how many were ever burnt.</summary>
    private readonly BurntWood[] _burntWoods = new BurntWood[MostBurntWoods]; private int _burntWoodN;

    /// <summary>The slot of the aircraft, strip or hangar with this Number, or -1. Any thread, while nobody adds or frees one.</summary>
    private int CraftAt(int number) { if (number > 0) for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number == number) return k; return -1; }
    private int StripAt(int number) { if (number > 0) for (var k = 0; k < _strips.Length; k++) if (_strips[k].Number == number) return k; return -1; }
    private int HangarAt(int number) { if (number > 0) for (var k = 0; k < _hangars.Length; k++) if (_hangars[k].Number == number) return k; return -1; }

    // ---- Taking a slot (one thread). Each is cleared first, whatever was left in it; -1: the list is full. The caller fills in the rest.
    private int TakeCraft(CraftKind kind) { for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number == 0) { FreeCraft(k); _craft[k].Number = FirstCraft + _craftGiven++; _craft[k].Kind = kind; return k; } return -1; }
    private int TakeStrip(Structure s) { for (var k = 0; k < _strips.Length; k++) if (_strips[k].Number == 0) { FreeStrip(k); _strips[k].Number = s.Number; return k; } return -1; }
    private int TakeHangar(Structure s, int strip) { for (var k = 0; k < _hangars.Length; k++) if (_hangars[k].Number == 0) { FreeHangar(k); _hangars[k].Number = s.Number; _hangars[k].Strip = strip; return k; } return -1; }
    private int TakeDart(int from, int target) { for (var k = 0; k < _darts.Length; k++) if (_darts[k].Number == 0) { FreeDart(k); _darts[k].Number = ++_dartsGiven; _darts[k].From = from; _darts[k].Target = target; return k; } return -1; }
    /// <summary>A new request in the place of the last one; its Number.</summary>
    private int TakeAsk(int squad, int who, AskWhat what) { _ask = new AskSlot { Number = ++_asksGiven, Squad1 = squad + 1, Who = who, What = what, State = AskState.Asking, Since = _tick * Dt }; return _ask.Number; }

    // ---- Clearing: the one place. A track that keeps an array of its own by any of these clears it in its "...Clears" hook below, and in no other place.
    /// <summary>What a track may keep an array by.</summary>
    private enum KeptBy : byte { Body, Squad, House, Building, Craft, Strip, Hangar, Dart }

    /// <summary>Slot <paramref name="at"/> is freed or used again: nothing is left there. from (bodies only, else -1): what was kept at slot from moves to at (from itself is cleared right after).</summary>
    private void Clears(KeptBy what, int at, int from = -1)
    {
        CraftClears(what, at, from); StripClears(what, at, from); HangarClears(what, at, from); StrikeClears(what, at, from); DownClears(what, at, from); SnufferClears(what, at, from);
        CoverClears(what, at, from); LiftClears(what, at, from); MedicLiftClears(what, at, from); AskClears(what, at, from); MindClears(what, at, from);
    }

    /// <summary>A body's place has somebody new (NewId), or nobody any more (TakeOff, Vacate, PackUp, a hand who went home).</summary>
    private void FreeBody0310(int i) { if (_w is not null) Clears(KeptBy.Body, i); }
    /// <summary>A man of ours moved to another place (NewSquad, MergeInto), after he was copied there and given his new number.</summary>
    private void MovedBody0310(int from, int to) { if (_w is null) return; Clears(KeptBy.Body, to, from); Clears(KeptBy.Body, from); }

    /// <summary>A squad's place raised or used again (RaiseSquad, NewSquad), beside Fresh039.</summary>
    private void Fresh0310(Squad q)
    {
        q.InCraft = 0; if (_w is null) return; if (_ask.Number != 0 && _ask.Squad1 == q.I + 1) _ask = default; for (var k = 0; k < _craft.Length; k++) if (_craft[k].Medics == q.I + 1) _craft[k].Medics = 0;
        Clears(KeptBy.Squad, q.I);
    }

    /// <summary>A household's place raised again (RaiseHouse).</summary>
    private void FreshHouse0310(int h) => Clears(KeptBy.House, h);

    /// <summary>A building's place is given to a new one (Place): the old one's strip or hangar goes with it.</summary>
    private void FreeBuilding0310(Structure old) { var s = StripAt(old.Number); if (s >= 0) FreeStrip(s); var h = HangarAt(old.Number); if (h >= 0) FreeHangar(h); Clears(KeptBy.Building, old.Slot); }

    /// <summary>An aircraft is gone. Whoever still counts as aboard stands on the ground (v0310-down has killed or let out all of them by then).</summary>
    private void FreeCraft(int k)
    {
        var number = _craft[k].Number; if (number != 0)
        {
            foreach (var q in _squads) if (q.InCraft == number) q.InCraft = 0; for (var j = 0; j < _darts.Length; j++) if (_darts[j].Target == number) _darts[j].Target = 0;
            for (var j = 0; j < _bays.Length; j++) if (_bays[j].Craft == number) _bays[j] = default; for (var j = 0; j < _strips.Length; j++) if (_strips[j].Rolls == number) _strips[j].Rolls = 0;
            for (var i = 0; i < FirstBug; i++) { ref var b = ref _b[i]; if (b.Where != WhereIs.Aircraft || b.Within != number) continue; b.Where = 0; b.Within = -1; b.Port = -1; b.Riding = false; }
        }
        _craft[k] = default; Clears(KeptBy.Craft, k);
    }
    private void FreeStrip(int k)
    {
        var number = _strips[k].Number; if (number != 0) { for (var j = 0; j < _craft.Length; j++) if (_craft[j].Strip == number) _craft[j].Strip = 0; for (var j = 0; j < _hangars.Length; j++) if (_hangars[j].Strip == number) _hangars[j].Strip = 0; }
        _strips[k] = default; Clears(KeptBy.Strip, k);
    }
    private void FreeHangar(int k)
    {
        var number = _hangars[k].Number; if (number != 0) for (var j = 0; j < _craft.Length; j++) if (_craft[j].Hangar == number) { _craft[j].Hangar = 0; _craft[j].Bay = 0; }
        _hangars[k] = default; _bays[k * 2] = _bays[k * 2 + 1] = default; Clears(KeptBy.Hangar, k);
    }
    private void FreeDart(int k) { _darts[k] = default; Clears(KeptBy.Dart, k); }

    // ---- Burnt woods (v0310-bugs)
    /// <summary>The wood on the square at x, z burns down (once).</summary>
    private void BurnWood(float x, float z) { var c = WoodSquare(x, z); if (WoodBurnt(x, z)) return; _burntWoods[_burntWoodN % MostBurntWoods] = c; _burntWoodN++; }
    private bool WoodBurnt(float x, float z) { var c = WoodSquare(x, z); var n = Math.Min(_burntWoodN, MostBurntWoods); for (var k = 0; k < n; k++) if (_burntWoods[k] == c) return true; return false; }
    private static BurntWood WoodSquare(float x, float z) => new((int)Math.Floor(x / ILand.TreeCell), (int)Math.Floor(z / ILand.TreeCell));

    // ---- To the view
    public int CopyCraft(Span<CraftView> into) { var n = 0; if (_w is not null) CraftOut(into, ref n); return n; }
    public int CopyStrips(Span<StripNow> into) { var n = 0; if (_w is not null) StripsOut(into, ref n); return n; }
    public int CopyHangars(Span<HangarNow> into) { var n = 0; if (_w is not null && !BugEyes) HangarsOut(into, ref n); return n; }
    public int CopyAsks(Span<AskNow> into)
    {
        if (_w is null || BugEyes || _ask.Number == 0 || into.Length == 0) return 0;
        into[0] = new AskNow(_ask.Number, _ask.Squad1 - 1, _ask.Who, _ask.What, _ask.X, _ask.Z, _ask.ToX, _ask.ToZ, _ask.Since, _ask.Until, _ask.State, _ask.Load /* v0310-hand, for asks */); return 1;
    }
    public int CopyBurntWoods(Span<BurntWood> into) { if (_w is null) return 0; var n = Math.Min(Math.Min(_burntWoodN, MostBurntWoods), into.Length); _burntWoods.AsSpan(0, n).CopyTo(into); return n; }

    /// <summary>The aircraft a squad is in (GroupInfo.Craft), -1 none.</summary>
    private int CraftOf(Squad q) => q.InCraft > 0 && CraftAt(q.InCraft) >= 0 ? q.InCraft : -1;
    /// <summary>How high a man aboard an aircraft is drawn above the ground (BodyView.Lift).</summary>
    private float AboardLift(in Body b) { var k = CraftAt(b.Within); return k < 0 ? 0 : MathF.Max(0, _craft[k].Y - _g.Drawn(b.X, b.Z)); }

    // ---- Orders
    /// <summary>A call that is for one squad of ours (Told.Group), not for a place: Cover and Lift.</summary>
    private bool CallTakesSquad(int call) => (uint)call < (uint)_d.Calls.Length && _d.Calls[call].Kind is CallKind.Cover or CallKind.Lift;
    /// <summary>What a CraftDo's Group names: an aircraft of ours, or (Keep up) a strip of ours.</summary>
    private bool CraftDoes(in Told o) => o.What == (int)CraftJob.KeepUp ? StripAt(o.Group) >= 0 : CraftAt(o.Group) >= 0;
    /// <summary>HumanCalls' arm for Strike, Cover and Lift: the call the computer player makes (null: none this thought).</summary>
    private Told? CraftCall(int n) { Told? o = null; HumanCraftCall(n, ref o); return o; }

    // ---- The step (StepWar, every tick, one thread). The cheat's freeze holds each side's own; what is falling falls.
    private void Step0310()
    {
        if (!Frozen(Side.Humans)) { StepStrips(); StepHangars(); StepCraft(); StepStrikes(); StepCovers(); StepTrips(); StepMedicLifts(); StepAsks(); }
        StepDown(); if (!Frozen(Side.Bugs)) StepDarts(); StepWoods();
    }

    // ---- Hooks, by track (each implemented once, in the track's own file). Called in a war only, on one thread, unless it says otherwise.

    // v0310-craft
    partial void StepCraft();
    /// <summary>CopyCraft: the aircraft the eyes may see (BugEyes: only where WatchedAt), as many as fit. It only reads.</summary>
    partial void CraftOut(Span<CraftView> into, ref int n);
    /// <summary>GiveWar, OrderKind.CraftDo.</summary>
    partial void CraftDoOrder(in Told o);
    /// <summary>Clears, for every kind of slot: the track's own arrays (see Clears). The same for each "...Clears" below.</summary>
    partial void CraftClears(KeptBy what, int at, int from);

    // v0310-strip
    partial void StepStrips();
    /// <summary>CopyStrips: our strips (BugEyes: only those the bugs know). It only reads.</summary>
    partial void StripsOut(Span<StripNow> into, ref int n);
    /// <summary>GiveWar, OrderKind.StripDraw.</summary>
    partial void StripDrawOrder(in Told o);
    /// <summary>GroundCrater, before the hole is made, whoever made it (a bug's too): pieces under it break.</summary>
    partial void StripCratered(float x, float z, float r);
    /// <summary>Wreck, for every building, before its ruin is made: was it a strip? Its slot stays until the ruin's place is used again, unless the track frees it.</summary>
    partial void StripFell(Structure s, bool quiet);
    partial void StripClears(KeptBy what, int at, int from);

    // v0310-hangar
    partial void StepHangars();
    /// <summary>CopyHangars (our own eyes only). It only reads.</summary>
    partial void HangarsOut(Span<HangarNow> into, ref int n);
    /// <summary>As StripFell, for a hangar.</summary>
    partial void HangarFell(Structure s, bool quiet);
    partial void HangarClears(KeptBy what, int at, int from);

    // v0310-strike (the rest of it is in Overhead.cs, which is the track's)
    partial void StepStrikes();
    /// <summary>MoreBlast: kg, damage and penetration of CraftShell to CraftBigBomb.</summary>
    partial void CraftBlast(int what, float size, ref (float Kg, float Damage, float Pen) r);
    /// <summary>MoreVs: their harm to buildings.</summary>
    partial void CraftVs(int what, ref float vs);
    /// <summary>LandsMore: one that lands its own way (fire, smoke). took: no plain Blast.</summary>
    partial void CraftLands(in Flying f, float at, ref bool took);
    partial void StrikeClears(KeptBy what, int at, int from);

    // v0310-down
    /// <summary>Every tick, frozen or not: falling, gliding and burning aircraft.</summary>
    partial void StepDown();
    partial void DownClears(KeptBy what, int at, int from);

    // v0310-rocket-bug
    /// <summary>The darts and the clinker in the air.</summary>
    partial void StepDarts();
    /// <summary>A Rocket bug's own tick (took: it acted). Its own thread: writes only itself.</summary>
    partial void SnufferTick(int i, ref Body b, Household h, ref Task t, FxList fx, ref bool took);
    /// <summary>Kill: it died (Act.Dead already).</summary>
    partial void KilledSnuffer(int i, ref Body b);
    /// <summary>InspectBug: BugFeels, BugGrows or what it does else.</summary>
    partial void SnufferDoing(int i, ref byte doing);
    /// <summary>MoreBlast, MoreVs and LandsMore for SnufferDart and HotClinker.</summary>
    partial void DartBlast(int what, float size, ref (float Kg, float Damage, float Pen) r);
    partial void DartVs(int what, ref float vs);
    partial void DartLands(in Flying f, float at, ref bool took);
    partial void SnufferClears(KeptBy what, int at, int from);

    // v0310-cover
    partial void StepCovers();
    partial void CoverClears(KeptBy what, int at, int from);

    // v0310-lift
    partial void StepTrips();
    partial void LiftClears(KeptBy what, int at, int from);

    // v0310-medics-lifter
    partial void StepMedicLifts();
    partial void MedicLiftClears(KeptBy what, int at, int from);

    // v0310-asks
    partial void StepAsks();
    /// <summary>GiveWar, OrderKind.AskSend (o.Group: the request's Number, which may be over by now).</summary>
    partial void AskSendOrder(in Told o);
    partial void AskClears(KeptBy what, int at, int from);

    // v0310-bugs (bugs and minds)
    /// <summary>Fires in woods, every tick (whoever is frozen).</summary>
    partial void StepWoods();
    /// <summary>CraftCall: the computer player's strike, cover or trip for call n (o: the call, or null).</summary>
    partial void HumanCraftCall(int n, ref Told? o);
    partial void MindClears(KeptBy what, int at, int from);
}
