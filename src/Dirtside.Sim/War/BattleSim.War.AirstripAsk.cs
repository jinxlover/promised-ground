using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-strip, issue 76; docs/v0310/20-aircraft-plan.md 4.1, 4.3, 4.5 and 4.6): what an aircraft asks a strip, and who has it when. The craft's, hangar's and strike's tracks call these; who goes
// first is the hangar's. In order: StripFor (which strip), StripAsk (may I, and over which metres), StripTaken (it is mine at that second: the lamps go red before it), StripAsk again when the
// second has come, StripSound while it rolls, StripLeft when it is off the plate or gives up. The strip is free for the next airstrip.gap seconds after a take-off began and airstrip.landing
// seconds after a landing touched, without a word from the aircraft; the lamps stay red until it is off. Metres count from the home end, which can move when the strip is made longer there:
// an aircraft keeps places (StripPlace), not metres. One thread; nothing is made.
public sealed partial class BattleSim
{
    /// <summary>May aircraft craft (its Number) use strip k at battle second at? need: the unbroken metres it must have (airstrip.full for a full load, airstrip.light for a light one and to come home);
    /// roll: the metres it rolls. When Fine it begins to roll (landing: touches) at metre from and lifts (stands) at metre to; to below from is toward the home end. It takes off outward from the
    /// home end and lands toward it; if only the home end is open it goes out and comes in over that one. Who is on the plate is looked at only when at is at most airstrip.lamp seconds away.
    /// ways: which ends it could use (1 the home end, 2 the far end).</summary>
    private StripSays StripAsk(int k, int craft, bool landing, float need, float roll, float at, out float from, out float to, int ways = 3)
    {
        from = to = 0; if ((uint)k >= (uint)_strips.Length || _strips[k].Number == 0) return StripSays.NoStrip; ref var t = ref _strips[k]; var now = _tick * Dt; t.SaysAt = now; StripRun(t, out var a, out var b); var run = b - a; need = MathF.Max(need, roll);
        if (run < need - 0.5f) return t.Says = (StripHoles(t) & t.Laid | t.Bare) != 0 ? StripSays.Cut : StripSays.Short; if ((t.Open & ways) == 0) return t.Says = StripSays.Blocked;
        var spare = MathF.Min(t.Piece, run - roll); /* a landing leaves a piece free at the end it comes in over, or goes toward */
        if ((t.Open & ways & 2) != 0) { if (landing) { to = a + spare; from = to + roll; } else { from = a; to = a + roll; } }
        else if (landing) { from = a + spare; to = from + roll; } else { from = a + need; to = from - roll; }
        if (t.Rolls != 0 ? t.Rolls != craft : at < t.NextAt) return t.Says = StripSays.Taken; if (at - now > _d.Airstrip.Lamp) return t.Says = StripSays.Fine;
        return t.Says = PlateHolds(k, craft, MathF.Min(a, MathF.Min(from, to)), MathF.Max(a + need, MathF.Max(from, to)));
    }

    /// <summary>Aircraft craft gets strip k: it begins to roll (landing: touches) at battle second at, on the metres from to to, and is off the plate at second until. The lamps go red airstrip.lamp
    /// seconds before. False: another has it. Asked again by the aircraft that has it, it moves its turn (it had to wait for somebody on the plate). StripLeft, or its end (FreeCraft), gives it back.</summary>
    private bool StripTaken(int k, int craft, bool landing, float at, float from, float to, float until)
    {
        if ((uint)k >= (uint)_strips.Length || craft <= 0) return false; ref var t = ref _strips[k]; if (t.Number == 0 || t.Rolls != craft && (t.Rolls != 0 || at < t.NextAt)) return false;
        t.Rolls = craft; t.DueAt = at; t.DueFrom = MathF.Min(from, to); t.DueTo = MathF.Max(from, to); t.Until = MathF.Max(at, until); t.NextAt = at + MathF.Max(0.1f, landing ? _d.Airstrip.Landing : _d.Airstrip.Gap); return true;
    }

    /// <summary>The aircraft is off the plate before its time is up, or doesn't come: the strip is free now. Nothing if another has it.</summary>
    private void StripLeft(int k, int craft)
    {
        if ((uint)k >= (uint)_strips.Length) return; ref var t = ref _strips[k]; if (craft <= 0 || t.Rolls != craft) return; t.Rolls = 0; t.DueAt = t.DueFrom = t.DueTo = t.Until = 0; t.NextAt = 0;
    }

    /// <summary>StepStrips: an aircraft that has had the strip for its time gives way to the next, its lamps red until it is off; one that was lost before its turn leaves nothing behind.</summary>
    private static void StripTurns(ref StripSlot t, float now)
    {
        if (t.Rolls == 0) { if (t.Until != 0) { t.DueAt = t.DueFrom = t.DueTo = t.Until = 0; t.NextAt = MathF.Min(t.NextAt, now); } return; } if (now < t.NextAt || t.Until == 0) return; // Until 0: whoever has it never said when (StripTaken): it keeps the strip until it lets go
        if (t.Until > now) { var more = t.RedUntil > now; t.RedFrom = more ? MathF.Min(t.RedFrom, t.DueFrom) : t.DueFrom; t.RedTo = more ? MathF.Max(t.RedTo, t.DueTo) : t.DueTo; t.RedUntil = more ? MathF.Max(t.RedUntil, t.Until) : t.Until; } t.Rolls = 0; t.DueAt = t.DueFrom = t.DueTo = t.Until = 0;
    }

    /// <summary>Nobody has strip k or will have it at battle second at. Any thread.</summary>
    private bool StripFree(int k, float at) => (uint)k < (uint)_strips.Length && _strips[k].Number != 0 && _strips[k].Rolls == 0 && at >= _strips[k].NextAt;

    /// <summary>Every piece of strip k between two metres is laid and whole: asked by an aircraft that rolls there. Any thread.</summary>
    private bool StripSound(int k, float from, float to)
    {
        if ((uint)k >= (uint)_strips.Length) return false; ref readonly var t = ref _strips[k]; if (t.Number == 0) return false; var piece = MathF.Max(1, t.Piece); var sound = t.Laid & ~t.Broken;
        var first = (int)MathF.Floor(MathF.Min(from, to) / piece + 1e-3f); var last = Math.Max(first, (int)MathF.Ceiling(MathF.Max(from, to) / piece - 1e-3f) - 1); if (first < 0 || last >= StripPieces) return false; for (var p = first; p <= last; p++) if ((sound >> p & 1) == 0) return false; return true;
    }

    /// <summary>The nearest strip to x, z with need unbroken metres, or -1. longest: where no strip has so much, the one with the longest sound run (plan 4.6: no strip to come home to). Any thread.</summary>
    private int StripFor(float x, float z, float need, bool longest = false)
    {
        var best = -1; var bd = float.MaxValue; var far = -1; var most = 0f;
        for (var k = 0; k < _strips.Length; k++)
        {
            ref readonly var t = ref _strips[k]; if (t.Number == 0 || t.Longest <= 0) continue; if (t.Longest > most) { most = t.Longest; far = k; } if (t.Longest < need - 0.5f) continue; float dx = (t.X + t.ToX) / 2 - x, dz = (t.Z + t.ToZ) / 2 - z; var d = dx * dx + dz * dz; if (d < bd) { bd = d; best = k; }
        }
        return best >= 0 || !longest ? best : far;
    }

    /// <summary>Whether the air before each end is clear (StripSlot.Open: 1 the home end, 2 the far end): looked at every 8 s, when it is drawn and when it is finished, as what is built later may
    /// stand in the way.</summary>
    private void StripOpens(int k)
    {
        ref var t = ref _strips[k]; Vector2 a = new(t.X, t.Z), b = new(t.ToX, t.ToZ); var d = b - a; if (d.LengthSquared() < 1) { t.Open = 0; return; } d = Vector2.Normalize(d); t.Open = (byte)((EndOpen(a, -d, out _) ? 1 : 0) | (EndOpen(b, d, out _) ? 2 : 0));
    }

    /// <summary>MakeLit, by night: the two rows of lamps light the part of a strip something rolls or lands on, piece by piece, and are dark again after it (plan 4.6). Nothing stays lit in the base.</summary>
    private void StripLit(int most)
    {
        if (_stripRed == 0) return; var now = _tick * Dt; for (var k = 0; k < _strips.Length; k++)
        {
            if ((_stripRed >> k & 1) == 0) continue; ref readonly var t = ref _strips[k]; var due = StripDue(t, now); var after = t.RedUntil > now; if (t.Number == 0 || !due && !after) continue; var from = due ? after ? MathF.Min(t.DueFrom, t.RedFrom) : t.DueFrom : t.RedFrom; var to = due ? after ? MathF.Max(t.DueTo, t.RedTo) : t.DueTo : t.RedTo; var piece = MathF.Max(5, t.Piece);
            for (var m = from + piece / 2; m < to + piece / 2 && _litN < most; m += piece) { StripPlace(t, m, 0, out var x, out _, out var z); Lit(x, z, MathF.Max(piece, _d.Airstrip.Wide) / 2 + 3, LitFire); }
        }
    }

    // ---- Coming down on it (HomeStep, BattleSim.War.Craft.cs; which strip and how it flies are the craft's)

    /// <summary>Each tick of the way home of aircraft k, one that rolls, for strip s, where need metres are whole: true while it comes down there. On its way it holds the strip, and its turn is moved to when
    /// it will touch, so that the lamps go red in time. Once a second it looks at the plate: bugs or a wreck on it send it round again, our own people only in the last third of airstrip.lamp, as they walk
    /// off when the lamp goes red. False: it circles (CraftSlot.Wait says why), and asks again each second.</summary>
    private bool StripLands(int k, int s, float need)
    {
        ref var c = ref _craft[k]; var a = CraftKindOf(c); ref var t = ref _strips[s]; var now = _tick * Dt; var lamp = _d.Airstrip.Lamp; var look = (_tick + k) % ISimView.TicksPerSecond == 0; float from, to;
        if (c.Aim == CraftAim.Land && c.Strip == t.Number && t.Rolls == c.Number)
        {
            StripFrom(t, c.AimX, c.AimZ, out from, out _, out _); StripFrom(t, c.AimToX, c.AimToZ, out to, out _, out _); var left = TouchesIn(c, a); var says = look && left <= lamp ? PlateHolds(s, c.Number, MathF.Min(from, to), MathF.Max(from, to)) : StripSays.Fine; if (says == StripSays.People && left > lamp / 3) says = StripSays.Fine;
            if (says == StripSays.Fine && StripSound(s, from, to)) return StripTaken(s, c.Number, true, now + left, from, to, now + left + RollsOut(c, a));
            if (says == StripSays.Fine) says = StripSays.Cut; t.Says = says; t.SaysAt = now; c.Wait = says == StripSays.Cut ? CraftWhy.StripCut : says == StripSays.People ? CraftWhy.StripPeople : CraftWhy.StripBusy; return false;
        }
        if (!look) return false;
        for (var ways = 3; ways > 0; ways -= 2) // toward the home end if that end is the open one; the other way if the map's edge is too near there
        {
            var says = StripAsk(s, c.Number, true, need, need, now + lamp * 0.9f /* sooner than it can be there: so the plate is looked at now */, out from, out to, ways);
            if (says is not (StripSays.Fine or StripSays.People)) { if (ways == 3) c.Wait = says is StripSays.Cut or StripSays.Short ? CraftWhy.StripCut : CraftWhy.StripBusy; return false; }
            StripPlace(t, from, 0, out var x, out _, out var z); StripPlace(t, to, 0, out var tx, out _, out var tz); c.Wait = CraftWhy.NoWayIn; if (!CanComeIn(a, new(x, z), new(tx, tz))) continue;
            c.Wait = CraftWhy.StripBusy; var may = true; CraftMayLand(k, s, ref may); if (!may) return false;
            LetStripGo(c); c.Strip = t.Number; c.Wait = CraftWhy.None; t.Says = StripSays.Fine; LandCraft(k, x, z, tx, tz); var left = TouchesIn(c, a); if (StripTaken(s, c.Number, true, now + left, from, to, now + left + RollsOut(c, a))) return true; c.Wait = CraftWhy.StripBusy; return false;
        }
        return false;
    }

    /// <summary>Seconds until aircraft c, told to Land on wings, touches (ComesIn flies it; 0: now).</summary>
    private float TouchesIn(in CraftSlot c, BattleData.AircraftData a)
    {
        float ux = c.AimToX - c.AimX, uz = c.AimToZ - c.AimZ, len = MathF.Sqrt(ux * ux + uz * uz); if (len < 1) return 0; ux /= len; uz /= len; var run = MathF.Min(len, LandRoll(c, a)); float tx = c.AimToX - ux * run, tz = c.AimToZ - uz * run; var pace = MathF.Max(5, LiftOff(c, a) * 1.15f);
        if (c.Leg > 0) return MathF.Max(0, -((c.X - tx) * ux + (c.Z - tz) * uz)) / pace; var room = LinesUpAt(a, tx, tz, ux, uz); return Dist(c.X, c.Z, tx - ux * room, tz - uz * room) / MathF.Max(pace, WithEngines(c, a.Speed)) + room / pace;
    }
    /// <summary>Seconds from touching until it stands (ComesIn brakes it evenly over its run).</summary>
    private float RollsOut(in CraftSlot c, BattleData.AircraftData a) => 2 * LandRoll(c, a) / MathF.Max(5, LiftOff(c, a) * 1.15f) + 2;
    /// <summary>How far before its touching point tx, tz, coming along ux, uz, an aircraft turns into the line of a strip (m): as far out as its way down wants, or as the map allows.</summary>
    private float LinesUpAt(BattleData.AircraftData a, float tx, float tz, float ux, float uz) => MathF.Min(TurnOf(a) * 4 + _d.Craft.Cruise / Math.Clamp(_d.Craft.Approach, 0.03f, 0.15f), WayIn(tx, tz, ux, uz));

    // ---- Taking it down

    /// <summary>A hangar stands beside it: a strip is not taken down under its aircraft (plan 4.6). The hangars go first. v0310-hangar: nor while a Sparrow stands at it or comes home to it, as that could never leave
    /// again; nor a hangar with an aircraft in it. One that is coming down already isn't held: its mark can be taken off.</summary>
    private bool StripHeld(Structure s)
    {
        if (s.Doomed) return false; if (HangarHeld(s)) return true; if (!IsStrip(s)) return false; for (var j = 0; j < _hangars.Length; j++) if (_hangars[j].Number != 0 && _hangars[j].Strip == s.Number) return true;
        for (var j = 0; j < _craft.Length; j++) if (_craft[j].Number != 0 && _craft[j].Strip == s.Number && _craft[j].Hp > 0 && !Downed(_craft[j].Doing) && NeedsRun(CraftKindOf(_craft[j]))) return true; return false;
    }
}
