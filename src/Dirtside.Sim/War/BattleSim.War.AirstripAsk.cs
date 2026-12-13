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
    /// home end and lands toward it; if only the home end is open it goes out and comes in over that one. Who is on the plate is looked at only when at is at most airstrip.lamp seconds away.</summary>
    private StripSays StripAsk(int k, int craft, bool landing, float need, float roll, float at, out float from, out float to)
    {
        from = to = 0; if ((uint)k >= (uint)_strips.Length || _strips[k].Number == 0) return StripSays.NoStrip; ref var t = ref _strips[k]; var now = _tick * Dt; t.SaysAt = now; StripRun(t, out var a, out var b); var run = b - a; need = MathF.Max(need, roll);
        if (run < need - 0.5f) return t.Says = (StripHoles(t) & t.Laid | t.Bare) != 0 ? StripSays.Cut : StripSays.Short; if (t.Open == 0) return t.Says = StripSays.Blocked;
        var spare = MathF.Min(t.Piece, run - roll); /* a landing leaves a piece free at the end it comes in over, or goes toward */
        if ((t.Open & 2) != 0) { if (landing) { to = a + spare; from = to + roll; } else { from = a; to = a + roll; } }
        else if (landing) { from = a + spare; to = from + roll; } else { from = a + need; to = from - roll; }
        if (t.Rolls != 0 ? t.Rolls != craft : at < t.NextAt) return t.Says = StripSays.Taken; if (at - now > _d.Airstrip.Lamp) return t.Says = StripSays.Fine;
        return t.Says = PlateClear(k, MathF.Min(a, MathF.Min(from, to)), MathF.Max(a + need, MathF.Max(from, to)), out var bugs) ? StripSays.Fine : bugs ? StripSays.Bugs : StripSays.People;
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
        if (t.Rolls == 0) { if (t.Until != 0) { t.DueAt = t.DueFrom = t.DueTo = t.Until = 0; t.NextAt = MathF.Min(t.NextAt, now); } return; } if (now < t.NextAt) return;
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
            if ((_stripRed >> k & 1) == 0) continue; ref readonly var t = ref _strips[k]; var due = t.Rolls != 0; var after = t.RedUntil > now; if (t.Number == 0 || !due && !after) continue; var from = due ? after ? MathF.Min(t.DueFrom, t.RedFrom) : t.DueFrom : t.RedFrom; var to = due ? after ? MathF.Max(t.DueTo, t.RedTo) : t.DueTo : t.RedTo; var piece = MathF.Max(5, t.Piece);
            for (var m = from + piece / 2; m < to + piece / 2 && _litN < most; m += piece) { StripPlace(t, m, 0, out var x, out _, out var z); Lit(x, z, MathF.Max(piece, _d.Airstrip.Wide) / 2 + 3, LitFire); }
        }
    }

    // ---- Taking it down

    /// <summary>A hangar stands beside it: a strip is not taken down under its aircraft (plan 4.6). The hangars go first.</summary>
    private bool StripHeld(Structure s) { if (!IsStrip(s)) return false; for (var j = 0; j < _hangars.Length; j++) if (_hangars[j].Number != 0 && _hangars[j].Strip == s.Number) return true; return false; }
}
