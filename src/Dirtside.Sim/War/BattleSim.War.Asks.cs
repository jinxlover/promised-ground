using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>What troubles a squad (v0310-asks), the worst first: who is heard when several want something. Kept in saves: append only.</summary>
internal enum AskFor : byte { None, Pressed, Chased, Hurt, Hard, Crowd, Dry }

/// <summary>A squad's troubles (v0310-asks), by its place in the list of squads: for how many seconds without a break each has lasted. NextAt: the battle second from which its sergeant may ask (again).</summary>
internal struct AskWatch { public int Pressed, Chased, Hurt, Hard, Crowd, Dry; public float NextAt; }

/// <summary>What would help one squad is being looked for (v0310-asks), one look at a time. Own1: the squad's place in the list, + 1 (0: nothing is looked for). First: it hasn't asked yet; else its request stands and the line is laid
/// afresh. Goat: a Billygoat was thought of. Step, Many: how far the search for a line is (LayStrike, LaySmoke). Seconds: how long smoke would take.</summary>
internal struct AskLook { public int Own1; public AskFor For; public bool First, Goat; public byte Step, Many; public float Seconds; }
/// <summary>What one look found: nothing helps; it goes on at the next look; this does.</summary>
internal enum AskFound : byte { Nothing, GoesOn, This }

/// <summary>A place where bugs pressed one of our squads (v0310-asks). Last: the battle second they last did (0: nothing here). Times: how often, with a calm between. It names nobody, and goes by its age.</summary>
internal struct PressedPlace { public float X, Z, Last; public int Times; }

// v0.3.10 (v0310-asks, issue 84; docs/v0310/20-aircraft-plan.md 5.2): a sergeant in trouble ASKS the player for an aircraft. He never sends one: nothing here gives an order but AskSendOrder, which is the
// player's own click on this very request (or the computer player's, where it plays our side).
// - Who: the squad's sergeant, or whoever took over. Riflemen only; not while they ride or fly.
// - What troubles them is counted once a second (AskFor), an eighth of the squads each look. It must last craft.asks.lasts seconds without a break (wounded: woundedFor). Bugs count only when the squad or our side sees them.
// - One request at a time. The worst off is heard: overrun or chased, then wounded, then what they can't deal with, then a crowd, then ammunition. The rest are dropped, never kept for later. A trouble that nothing can help lets the squad's next one be heard.
// - Only what can be done: the rules are asked the same question as by the player's own aim (GuessCall), nobody of ours may be inside, and an aircraft must be able to leave within asks.leaves seconds. One such question a look.
// - It ends by itself: the trouble is over, the sergeant is down, something of ours comes or lands there, or asks.marked seconds are gone. Then it is quiet; from the asks.ignored-th request let pass on, each doubles that.
// The line he lays and the answer: BattleSim.War.AsksLay.cs. Keep up, and leaving the ground before a raid: BattleSim.War.CraftKeep.cs. One thread (StepWar). Nothing is made while the war runs.
public sealed partial class BattleSim
{
    private BattleData.AsksData Ak => _d.Asks;

    /// <summary>By squad. Emptied in AskClears when that place is used again.</summary>
    private AskWatch[] _askWatch = [];
    /// <summary>By squad, AskKinds each: the battle second from which this trouble of theirs is looked at again, after nothing could help it. Emptied with _askWatch.</summary>
    private float[] _askAgain = []; private const int AskKinds = (int)AskFor.Dry + 1;
    private AskLook _askLook;
    private readonly PressedPlace[] _pressedAt = new PressedPlace[16];
    /// <summary>The battle second from which anybody may ask again; how many requests on end the player let pass.</summary>
    private float _askNext; private int _askIgnored;

    /// <summary>Something our men can't deal with, and where: a Rocket bug (Rocket: our side's mark of it, not the bug), a Hill bug, a Tunnel bug, a Warren (Of: its Number). Shot: a launcher in reach can deal with it.</summary>
    private struct HardThing { public float X, Z; public bool Rocket, Shot; public int Of; }
    [Save.Made("looked for again each second")] private readonly HardThing[] _hards = new HardThing[32]; [Save.Made("looked for again each second")] private int _hardN;

    /// <summary>Warrens (their Numbers, never used again) that a sergeant asked to have bombed and the player let stand: he knows of them, so nobody asks for that one again. The oldest goes when it is full.</summary>
    private readonly int[] _letStand = new int[16]; private int _letStandN;

    partial void AskClears(KeptBy what, int at, int from)
    {
        if (what == KeptBy.Craft) { if ((uint)at < (uint)_kept.Length) _kept[at] = default; return; } /* CraftKeep.cs */ if (what != KeptBy.Squad) return;
        if ((uint)at < (uint)_askWatch.Length) _askWatch[at] = default; if ((uint)(at * AskKinds) < (uint)_askAgain.Length) Array.Clear(_askAgain, at * AskKinds, AskKinds); if (_askLook.Own1 == at + 1) _askLook = default; if (_ask.Own1 != at + 1) return; if (_ask.State == AskState.Asking) AskEnds(AskState.Over); _ask.Own1 = 0; // the next squad in that place never asked
    }

    /// <summary>A second is shared out over its ticks (tick % 20), so that no tick has all of it: 0, 2 to 14 an eighth of the squads each, and one look for what would help; 15 the request there is; 16 and 18 what the squads are
    /// measured by.</summary>
    partial void StepAsks()
    {
        if (_w is null) return; StepKept(); var part = _tick % ISimView.TicksPerSecond; if (part != 15 && ((part & 1) != 0 || part > 18)) return;
        if (part == 15) { OnceTrips(); if (_askWatch.Length != _squads.Length) { Array.Resize(ref _askWatch, _squads.Length); Array.Resize(ref _askAgain, _squads.Length * AskKinds); } }
        var any = false; for (var k = 0; k < _craft.Length && !any; k++) any = _craft[k].Number != 0;
        if (!any) { if (part != 15) return; _askLook = default; Array.Clear(_askWatch); if (_ask.State == AskState.Asking) AskEnds(AskState.Over); if (_ask.State is AskState.None or AskState.Over) return; } // no aircraft, no such talk
        if (part < 15 && (_askWatch.Length != _squads.Length || _hurtNear.Length != _squads.Length)) return; /* just begun or loaded: nothing is counted yet */ var was = Through(Side.Humans);
        try
        {
            var now = _tick * Dt; switch (part)
            {
                case 15: if (_ask.Number != 0) AskStands(now); break;
                case 16: FindHards(); break;
                case 18: HurtCount(); break;
                default:
                    for (var k = part / 2; k < Infantry; k += 8) Troubles(_squads[k], ref _askWatch[k], now);
                    if (_askLook.Own1 == 0 && _ask.State != AskState.Asking && now >= _askNext) AskNext(now); if (_askLook.Own1 != 0) AskLooks(now); break;
            }
        }
        finally { _viewAs = was; }
    }

    // ---- What troubles them

    /// <summary>The man who may ask: the sergeant, or the one who leads in his place, steady and on his feet (his place in the list). -1: nobody.</summary>
    private int AskMan(Squad q) => q.Trade != Trade.Soldiers || q.Carried || q.Able == 0 || q.Spare && q.Used == 0 ? -1 : SquadLead(q);
    private static int BornOf(in Body b) => b.Born != 0 ? b.Born : b.Id;

    /// <summary>One squad, once a second.</summary>
    private void Troubles(Squad q, ref AskWatch w, float now)
    {
        if (AskMan(q) < 0) { w = new AskWatch { NextAt = w.NextAt }; return; } var upon = Upon(q, out _, out _); var pressed = false;
        if (upon >= Math.Max(1, Math.Min(Ak.Pressed, q.Seen.Length))) { var word = SquadStatus.None; SquadWord(q, ref word); pressed = word is SquadStatus.Pinned or SquadStatus.Broken or SquadStatus.Routed; }
        Lasts(ref w.Pressed, pressed); if (pressed && w.Pressed >= Ak.Lasts) PressedHere(q.X, q.Z, now);
        Lasts(ref w.Chased, q.Order == Order.FallBack && q.ToldBy != 0 && q.ToldWhat == OrderKind.Back && upon >= Math.Max(1, Ak.Chased));
        Lasts(ref w.Hurt, _hurtNear[q.I] >= Math.Max(1, Ak.Wounded)); Lasts(ref w.Hard, HardBy(q, out _)); Lasts(ref w.Crowd, CrowdBy(q, out _, out _) >= Math.Max(1, Ak.Crowd)); Lasts(ref w.Dry, RunDry(q));
        static void Lasts(ref int seconds, bool on) => seconds = on ? Math.Min(seconds + 1, 1 << 20) : 0;
    }
    private static int TroubleFor(in AskWatch w, AskFor what) => what switch { AskFor.Pressed => w.Pressed, AskFor.Chased => w.Chased, AskFor.Hurt => w.Hurt, AskFor.Hard => w.Hard, AskFor.Crowd => w.Crowd, AskFor.Dry => w.Dry, _ => 0 };
    private bool Troubled(in AskWatch w, AskFor what) => TroubleFor(w, what) is > 0 and var s && s >= (what == AskFor.Hurt ? Ak.WoundedFor : Ak.Lasts);

    /// <summary>The bugs this squad sees within asks.pressedNear: how many, their middle, and how wide they stand across its way to them.</summary>
    private int Upon(Squad q, out Vector2 mid, out float wide)
    {
        var n = 0; var sum = Vector2.Zero; var near = Ak.PressedNear; for (var k = 0; k < q.SeenN; k++) if (q.SeenAt[k] < near && SeenBug(q.Seen[k], out var at)) { sum += at; n++; }
        mid = n > 0 ? sum / n : new(q.X, q.Z); wide = 0; if (n == 0) return 0; var side = SideOf(q, mid, out _);
        for (var k = 0; k < q.SeenN; k++) if (q.SeenAt[k] < near && SeenBug(q.Seen[k], out var at)) wide = MathF.Max(wide, 2 * MathF.Abs(Vector2.Dot(at - mid, side))); return n;
    }
    private bool SeenBug(int i, out Vector2 at) { at = default; if ((uint)i >= (uint)_b.Length) return false; ref readonly var b = ref _b[i]; at = new(b.X, b.Z); return b.Side == Side.Bugs && b.Alive && !b.Gone; }
    /// <summary>Across the way from this squad to a place; way: that way itself (both a unit long).</summary>
    private static Vector2 SideOf(Squad q, Vector2 to, out Vector2 way) { way = to - new Vector2(q.X, q.Z); var d = way.Length(); way = d < 1 ? new(MathF.Sin(q.Arc), MathF.Cos(q.Arc)) : way / d; return new(-way.Y, way.X); }

    /// <summary>The greatest crowd this squad reports within asks.crowdNear: reports near each other (asks.together) are one crowd.</summary>
    private int CrowdBy(Squad q, out Vector2 mid, out float wide)
    {
        mid = new(q.X, q.Z); wide = 0; var most = 0; var best = -1;
        for (var k = 0; k < q.ToldN; k++) { if (Dist(q.Told[k].X, q.Told[k].Z, q.X, q.Z) > Ak.CrowdNear) continue; var n = 0; for (var j = 0; j < q.ToldN; j++) if (OneCrowd(q, k, j)) n += q.Told[j].Bodies; if (n > most) { most = n; best = k; } }
        if (best < 0) return 0; var sum = Vector2.Zero; for (var j = 0; j < q.ToldN; j++) if (OneCrowd(q, best, j)) sum += new Vector2(q.Told[j].X, q.Told[j].Z) * q.Told[j].Bodies; mid = sum / most;
        var side = SideOf(q, mid, out _); for (var j = 0; j < q.ToldN; j++) if (OneCrowd(q, best, j)) wide = MathF.Max(wide, 2 * MathF.Abs(Vector2.Dot(new Vector2(q.Told[j].X, q.Told[j].Z) - mid, side))); return most;
    }
    private bool OneCrowd(Squad q, int a, int b) => Dist(q.Told[a].X, q.Told[a].Z, q.Told[b].X, q.Told[b].Z) <= Ak.Together;

    /// <summary>Once a second: the Rocket bugs our side has marked, the Hill bugs and Tunnel bugs, and the Warrens we know of that nobody has cleared: those a squad of ours sees now, as somebody must point them out.</summary>
    private void FindHards()
    {
        _hardN = 0; for (var k = 0; k < _rocketMarks.Length; k++) if (MarkFresh(_rocketMarks[k])) Add(_rocketMarks[k].X, _rocketMarks[k].Z, true, true, 0);
        for (var i = FirstBug; i < _b.Length && _hardN < _hards.Length; i++) { ref readonly var b = ref _b[i]; if (b.Role is Role.Verger or Role.Bier && b.Alive && !b.Gone && b.Where == 0 && b.Under == 0 && OursWatch(b.X, b.Z) && Signaller(b.X, b.Z, -1) >= 0) Add(b.X, b.Z, false, b.Role == Role.Bier, 0); }
        var list = _w!.Buildings; for (var n = 0; n < list.Count && _hardN < _hards.Length; n++) { var s = list[n]; if (KnownBugWork(s) && !s.Ruin && s.SecuredBy < 0 && KindOf(s).Does == Purpose.Warren && Array.IndexOf(_letStand, s.Number) < 0 && Signaller(s.X, s.Z, -1) >= 0) Add(s.X, s.Z, false, false, s.Number); }
        void Add(float x, float z, bool rocket, bool shot, int of) { if (_hardN < _hards.Length) _hards[_hardN++] = new HardThing { X = x, Z = z, Rocket = rocket, Shot = shot, Of = of }; }
    }
    /// <summary>The nearest of them within asks.hardNear. A Rocket bug or a Tunnel bug in reach of a launcher of theirs with a rocket left is his to deal with.</summary>
    private bool HardBy(Squad q, out HardThing h)
    {
        h = default; var near = Ak.HardNear; var any = false;
        for (var k = 0; k < _hardN; k++) { var d = Dist(_hards[k].X, _hards[k].Z, q.X, q.Z); if (d >= near || _hards[k].Shot && d < _d.Launcher.Most && HasRocket(q)) continue; near = d; h = _hards[k]; any = true; } return any;
    }
    private bool HasRocket(Squad q) { for (var i = q.First; i < q.First + q.Count; i++) { ref readonly var b = ref _b[i]; if (b.Able && !b.Broken && b.Role == Role.Launcher && b.Mounds + b.Rounds > 0) return true; } return false; }

    /// <summary>By squad: the wounded round it who wait to be carried to a bed and whom nobody has on his list.</summary>
    [Save.Made("counted again each second")] private int[] _hurtNear = [];
    private void HurtCount()
    {
        if (_hurtNear.Length != _squads.Length) _hurtNear = new int[_squads.Length]; Array.Clear(_hurtNear); var near = _d.Lifting.RouteNear;
        for (var i = 0; i < FirstBug; i++) { if (!LeftLying(i)) continue; ref readonly var b = ref _b[i]; for (var k = 0; k < Infantry; k++) if (Dist(b.X, b.Z, _squads[k].X, _squads[k].Z) < near) _hurtNear[k]++; }
    }
    private bool LeftLying(int i) { ref readonly var b = ref _b[i]; return WaitsForMedic(b) && b.Carrier < 0 && !Spoken(i) && !InBay(i) && FarFromBed(b.X, b.Z); }
    /// <summary>No bed within medicLift.bedFar: one who lies at the hospital's or the ship's door needs no aircraft.</summary>
    private bool FarFromBed(float x, float z) { var far = _d.MedicLift.BedFar; var (sx, sz) = CareDoor(ShipBay); if (Dist(x, z, sx, sz) < far) return false; return WardFor(-1, x, z) is not { } ward || Dist(x, z, ward.X, ward.Z) >= far; }

    /// <summary>Under asks.rounds of its ammunition, and no store that reaches it has any, nor is any on its way.</summary>
    private bool RunDry(Squad q)
    {
        if (q.Ammo >= Ak.Rounds || q.Fetcher >= 0 || (uint)q.I < (uint)_haul.Runs.Length && _haul.Runs[q.I].Stage != 0 || CanFetch(q)) return false;
        var list = _w!.Buildings; for (var n = 0; n < list.Count; n++) { var s = list[n]; if (s.Side == Side.Humans && s.Stands && s.Coming[(int)Good.Cartridges] > 0 && KindOf(s).Does is Purpose.Depot or Purpose.Headquarters or Purpose.Crate or Purpose.Magazine && Dist(s.X, s.Z, q.X, q.Z) <= _d.Supply.Fetch) return false; }
        return true;
    }

    /// <summary>A squad is pressed at x, z now. A place pressed before, with a calm since, counts once more.</summary>
    private void PressedHere(float x, float z, float now)
    {
        var at = 0; for (var k = 0; k < _pressedAt.Length; k++)
        {
            ref var p = ref _pressedAt[k]; if (p.Last > 0 && now - p.Last <= Ak.Twice && Dist(p.X, p.Z, x, z) < Ak.PressedNear) { if (now - p.Last > Ak.Calm) p.Times++; p.Last = now; return; } if (p.Last < _pressedAt[at].Last) at = k;
        }
        _pressedAt[at] = new PressedPlace { X = x, Z = z, Last = now, Times = 1 };
    }
    private bool PressedTwice(float x, float z, float now) { for (var k = 0; k < _pressedAt.Length; k++) { ref readonly var p = ref _pressedAt[k]; if (p.Times > 1 && now - p.Last <= Ak.Twice && Dist(p.X, p.Z, x, z) < Ak.PressedNear) return true; } return false; }

    // ---- The one request

    /// <summary>Nobody asks now: what would help the worst off is looked for. A trouble that nothing could help is passed over for asks.again seconds, so that the squad's next one, and the next squad, are heard.</summary>
    private void AskNext(float now)
    {
        var best = -1; var what = AskFor.None; var since = 0; for (var k = 0; k < Infantry; k++)
        {
            ref readonly var w = ref _askWatch[k]; if (now < w.NextAt || AskMan(_squads[k]) < 0) continue; var v = AskFor.None; for (var a = AskFor.Pressed; a <= AskFor.Dry && v == AskFor.None; a++) if (Troubled(w, a) && now >= _askAgain[k * AskKinds + (int)a]) v = a;
            if (v == AskFor.None || best >= 0 && (Rank(v) > Rank(what) || Rank(v) == Rank(what) && TroubleFor(w, v) <= since)) continue; best = k; what = v; since = TroubleFor(w, v); // two alike: the one who has had it longer
        }
        if (best >= 0) _askLook = new AskLook { Own1 = best + 1, For = what, First = true };
        static int Rank(AskFor f) => f == AskFor.Chased ? (int)AskFor.Pressed : (int)f;
    }

    /// <summary>One look more for what would help the squad in _askLook. Found: its sergeant asks, or the line he asked for is moved with the bugs.</summary>
    private void AskLooks(float now)
    {
        ref var l = ref _askLook; var own = l.Own1 - 1; if ((uint)own >= (uint)Infantry) { l = default; return; } var q = _squads[own]; var man = AskMan(q);
        if (man < 0 || (l.First ? !Troubled(_askWatch[own], l.For) : _ask.State != AskState.Asking || _ask.Own1 != l.Own1 || _ask.For != l.For)) { l = default; return; }
        var laid = new AskSlot { For = l.For }; var found = LayAsk(q, ref laid, ref l, now); if (found == AskFound.GoesOn) return; var first = l.First; var what = l.For; l = default;
        if (!first) { if (found == AskFound.This && laid.What == _ask.What) AskLine(laid); return; } if (found == AskFound.Nothing) { _askAgain[own * AskKinds + (int)what] = now + Ak.Again; return; }
        TakeAsk(HeadOf(q), BornOf(_b[man]), laid.What); _ask.Own1 = own + 1; _ask.For = what; _ask.Covered = laid.Covered; AskLine(laid); _ask.Until = now + Ak.Shown;
        for (var k = 0; k < Infantry; k++) if (HeadOf(_squads[k]) == HeadOf(q)) _askWatch[k].NextAt = now + Ak.Squad; // those joined with it are one squad to the player
        Log(_b[man].Id, false, Side.Humans, Choice.Report, what switch { AskFor.Pressed or AskFor.Chased => Why.Crowded, AskFor.Hurt => Why.ManyDown, AskFor.Hard => Why.Dangerous, AskFor.Crowd => Why.Crowd, _ => Why.LowAmmunition }, _ask.X, _ask.Z, -1);
    }
    private void AskLine(in AskSlot a) { _ask.X = a.X; _ask.Z = a.Z; _ask.ToX = a.ToX; _ask.ToZ = a.ToZ; _ask.Load = a.Load; _ask.Of = a.Of; }

    /// <summary>The request there is, once a second.</summary>
    private void AskStands(float now)
    {
        if (_ask.State is AskState.Sent or AskState.Answered) { if (HelpAt(_ask, false) != 1) _ask.State = AskState.Over; return; } /* it is there now, or was called off */ if (_ask.State != AskState.Asking) return;
        var own = _ask.Own1 - 1; if ((uint)own >= (uint)Infantry || !StillAsks(_squads[own])) { AskEnds(AskState.Over); return; } var q = _squads[own]; _ask.Squad1 = HeadOf(q) + 1; // squads joined as one go by their first
        if (HelpAt(_ask, false) != 0) { _askIgnored = 0; AskEnds(AskState.Answered); return; } if (GunsThere()) { AskEnds(AskState.Over); return; }
        if (TroubleFor(_askWatch[own], _ask.For) > 0) _ask.Calm = 0; else if (++_ask.Calm >= MathF.Max(1, Ak.Lasts)) { AskEnds(AskState.Over); return; }
        if (now >= _ask.Since + MathF.Max(Ak.Shown, Ak.Marked)) { _askIgnored = Math.Min(_askIgnored + 1, 1000); if (_ask.Of != 0) _letStand[_letStandN++ % _letStand.Length] = _ask.Of; AskEnds(AskState.Over); return; } // let pass
        if (_ask.Calm == 0 && _askLook.Own1 == 0) _askLook = new AskLook { Own1 = own + 1, For = _ask.For }; // the bugs move, and his line with them
    }

    /// <summary>The man who asked leads this squad still, on his feet.</summary>
    private bool StillAsks(Squad q) => AskMan(q) is >= 0 and var i && BornOf(_b[i]) == _ask.Who;
    /// <summary>His place in the list, while he can ask still; -1.</summary>
    private int Asker() => _ask.Own1 - 1 is var own && (uint)own < (uint)Infantry && StillAsks(_squads[own]) ? AskMan(_squads[own]) : -1;

    /// <summary>Nobody asks any more, and it is quiet for a while (asks.quiet): from the asks.ignored-th request let pass on end each doubles that, up to asks.quietMost.</summary>
    private void AskEnds(AskState state)
    {
        var now = _tick * Dt; _ask.State = state; _ask.Until = MathF.Min(_ask.Until, now); var over = Math.Clamp(_askIgnored - Math.Max(1, Ak.Ignored) + 1, 0, 16); _askNext = now + MathF.Max(Ak.Quiet, MathF.Min(Ak.QuietMost, Ak.Quiet * (1 << over)));
    }

    /// <summary>Signals (BattleSim.Signs.cs): he waves for it as he asks, if nothing is upon him. His own thread: it only reads.</summary>
    private bool AskWaves(in Body b, Squad q)
    {
        if (_ask.State != AskState.Asking || _ask.Own1 != q.I + 1 || BornOf(b) != _ask.Who || _tick * Dt - _ask.Since >= _d.Signs.Signal) return false;
        return b.Threat < 0 && b.Press <= _d.Signs.UnderFire * _d.People.Pinned && !q.Carried && q.Enter < 0 && b.Carries < 0 && b.Load == 0 && b.Climb <= 0 && (!OutOfCover(b) || b.Pose == BodyPose.Stand || b.Act == Act.Signal);
    }
}
