using System.Numerics;
using Dirtside.Flight;
using Dirtside.Ground;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Places;

// v0.3.10 (v0310-picture, issue 89, third part; docs/reports/v0310-clips.md, v0310-art-field.md): the work at a hangar's bays, drawn round the labourers who do it. The rules move the men (BattleSim.War.HangarLoads.cs, HandPlace) and
// say how far each piece of work is (HangarNow: Job, Part); nothing of theirs says where a trolley is. So:
// - A trolley is held by the man who pushes it: its bar is in his fists, it turns about them, and it goes where he goes, its wheels rolling by the metres. When he needs it at the store again he draws it after him by the same
//   bar, going backwards, both hands on it (DrawsTrolley; Crowd/CrowdTrolley.cs).
//   v0310-trolley: the rules know where each one stands and send him there first. He is told to push (Act.PushTrolley) only with the trolley in his hands: before any of the work is done (Part 0) he draws it, later he pushes it.
//   So no trolley ever goes anywhere by itself. Left standing, it stays, seen or not, as in the rules.
// - The winch's crank turns with the men's own clip, and ends its turn when they let go, so the handles are where their hands begin.
// - What is fetched lies on the trolley and goes down as it is hung; the bomb two men lift is in their hands. What is taken off an aircraft goes the same way back: the trolley comes empty, fills as the hooks empty, and is unloaded at the store.
// All are drawn as moving things: a rolling trolley never makes the kept shadows of the base be drawn again. Nothing is made per tick or frame.
public sealed partial class PlacesPart
{
    /// <summary>One trolley, in its hangar's frame, at the last two ticks. Man: who pushed it last, his body's Id + 1. Roll: metres rolled. Holds: what lies on it; Back: that came off an aircraft. Busy: the big bomb's jacks.</summary>
    private struct Cart { public bool There, Back; public CraftLoad Holds; public int Man; public float X0, Z0, Yaw0, X1, Z1, Yaw1, Roll0, Roll1, RollDrawn, Full0, Full1, Busy0, Busy1; }
    /// <summary>A winch: metres of cable at the last two ticks, and as last drawn.</summary>
    private struct Crank { public float A, B, Drawn; }
    private struct HangarMan { public int Id; public float X, Z, Yaw, Time; public Act Act; }

    private const int BayCarts = 4, CartWing = 0, CartBelts = 1, CartCoal = 2, CartBig = 3, MostMen = 384; // the wing's takes whatever hangs under a wing, and the big bomb has its own, so none is ever put in another's place before anybody's eyes
    private readonly int[] _workOf = new int[MostHangars]; private readonly Cart[] _carts = new Cart[MostHangars * 2 * BayCarts]; private readonly Crank[] _cranks = new Crank[MostHangars * 2]; private readonly HangarMan[] _men = new HangarMan[MostMen]; private int _menN;
    private readonly (int Id, float Yaw)[] _drawers = new (int, float)[MostMen]; private int _drawersN;

    /// <summary>Somebody draws a trolley after him in this tick.</summary>
    public bool TrolleysDrawn => _drawersN > 0;
    /// <summary>Whether this body draws a trolley after it, and the way it then faces: toward the trolley. NaN: the rules say so, but that trolley stands at the store here (an older save, or a game joined later): he only walks.</summary>
    public bool DrawsTrolley(int id, out float yaw) { for (var i = 0; i < _drawersN; i++) if (_drawers[i].Id == id) { yaw = _drawers[i].Yaw; return true; } yaw = 0; return false; }

    // From the files' heads (Sockets): where a man stands at each store, for the left and the right bay; how far behind a trolley's middle its pusher stands; where the six rounds lie on the wing's trolley.
    private readonly Vector3[] _bombsAt = [new(-2.2f, 0.12f, -6.4f), new(2.2f, 0.12f, -6.4f)], _bigAt = [new(-2.2f, 0.12f, -3.15f), new(2.2f, 0.12f, -3.15f)], _shellsAt = [new(-4.75f, 0.12f, -7.4f), new(4.75f, 0.12f, -7.4f)], _coalAt = [new(-11.6f, 0.12f, -6.4f), new(11.6f, 0.12f, -6.4f)];
    private readonly Vector3[] _barBombs = [new(0, 0, -2.12f)], _barBig = [new(0, 0, -2.91f)], _barBelts = [new(0, 0, -1.47f)], _barCoal = [new(0, 0, -1.62f)], _onWing = new Vector3[6];

    private void HangarSockets()
    {
        Sockets("hangar", ("bombsAt", _bombsAt), ("bigBombAt", _bigAt), ("shellsAt", _shellsAt), ("coalAt", _coalAt)); Sockets("hangar_trolley_bombs", ("pushAt", _barBombs), ("loadAt", _onWing)); Sockets("hangar_trolley_bigbomb", ("pushAt", _barBig));
        Sockets("hangar_trolley_belts", ("pushAt", _barBelts)); Sockets("hangar_trolley_coal", ("pushAt", _barCoal));
    }

    private void FreeWork(int k) { _workOf[k] = 0; Array.Clear(_carts, k * 2 * BayCarts, 2 * BayCarts); Array.Clear(_cranks, k * 2, 2); }
    private int WorkOf(int number) { var k = Array.IndexOf(_workOf, number); return number == 0 ? -1 : k; }

    /// <summary>Once a tick, after the hangars were asked for: every trolley and winch, ticks on. back: an older save was loaded.</summary>
    private void WorkTick(LiveContext c, BattleData d, long ticks, bool back)
    {
        _drawersN = 0; if (back) { Array.Clear(_workOf); Array.Clear(_carts); Array.Clear(_cranks); } if (_hangarN == 0 && Array.TrueForAll(_workOf, static n => n == 0)) return;
        for (var k = 0; k < MostHangars; k++) { if (_workOf[k] == 0) continue; var here = false; for (var i = 0; i < _hangarN && !here; i++) here = _hangars[i].Number == _workOf[k]; if (!here) FreeWork(k); }
        // Only those the picture needs: at the most three at each of 64 bays and two at each winch, and whoever had a trolley last. One who waits or stands ready takes no place, however large the crews are.
        _menN = 0; foreach (ref readonly var b in c.Sim.Bodies) if (b.Job == (byte)BodyJob.LoadingAircraft && b.Act != Act.Dead && _menN < MostMen && (b.Act is Act.PushTrolley or Act.HangBomb or Act.TurnWinch || HadCart(b.Id + 1))) _men[_menN++] = new HangarMan { Id = b.Id + 1, X = (float)b.X, Z = (float)b.Z, Yaw = b.Yaw, Act = b.Act, Time = b.ActTime };
        var dt = Math.Min(ticks, 20) / (float)ISimView.TicksPerSecond; var eye = c.Camera.Position(c.Aspect); var near = d.Look.Strip.Trolleys;
        for (var i = 0; i < _hangarN; i++)
        {
            ref readonly var h = ref _hangars[i]; var at = -1; for (var n = 0; n < _count; n++) if (_view[n].Kind == _hangarKind && _view[n].Id == h.Number) { at = n; break; } if (at < 0) continue; ref readonly var v = ref _view[at];
            var k = WorkOf(h.Number); if (k < 0) { k = Array.IndexOf(_workOf, 0); if (k < 0) continue; FreeWork(k); _workOf[k] = h.Number; } var seen = Vector3.Distance(eye, new Vector3((float)(v.X - c.OriginX), _held[at].Y, (float)(v.Z - c.OriginZ))) < near;
            for (var b = 0; b < 2; b++)
            {
                var bay = b == 0 ? h.Left : h.Right; Winds(ref _cranks[k * 2 + b], v, _winchAt[b], dt); var own = _carts.AsSpan((k * 2 + b) * BayCarts, BayCarts); var line = _winchAt[b].X; var s = b == 0 ? -1f : 1f; var part = bay.Part;
                var loads = bay.Job is BayJob.Hang or BayJob.TakeOff && bay.Hangs != CraftLoad.Crew; var big = loads && bay.Hangs == CraftLoad.BigBomb; var wing = loads && !big; ref var w = ref own[CartWing]; ref var g = ref own[CartBig];
                // Where each is pushed to, beside the aircraft (HandPlace): it tells only which way it waits at the store. The big bomb's waits beside its bomb, pointing out of the hangar, clear of the others.
                var stands = Home(_bombsAt[b], new(line - s * 2.75f, -3.1f), -_barBombs[0].Z); var pushed = Rolls(ref w, v, s, wing, part, stands, -_barBombs[0].Z, dt, seen, null) ? CartWing : -1;
                if (Rolls(ref own[CartBelts], v, s, bay.Job is BayJob.Belts or BayJob.Rounds, part, Home(_shellsAt[b], new(line - s * 2.2f, 6.1f), -_barBelts[0].Z), -_barBelts[0].Z, dt, seen, null)) pushed = CartBelts; if (Rolls(ref own[CartCoal], v, s, bay.Job == BayJob.Coal, part, Home(_coalAt[b], new(line + s * 1.6f, -1.9f), -_barCoal[0].Z), -_barCoal[0].Z, dt, seen, null)) pushed = CartCoal;
                Vector2? shove = big && part is > 0.45f and < AirPart.BigAt ? new Vector2(line, UnderBay) : MathF.Abs(g.X1 - line) < 0.05f && g.Z1 > BehindBay ? new Vector2(line, g.Busy1 < 0.05f ? BehindBay : g.Z1) : null; // under its bay, and out again once the bomb hangs or lies on it and the jacks are down
                if (Rolls(ref g, v, s, big, part, (_bigAt[b].X, _bigAt[b].Z - _barBig[0].Z, 0), -_barBig[0].Z, dt, seen, shove)) pushed = CartBig;
                if (pushed >= 0) for (var j = 0; j < BayCarts; j++) if (j != pushed) own[j].Man = 0; // he has one in his hands: he lets go of the last
                OnWing(ref w, bay, wing, part, stands); OnJacks(ref g, bay.Job, big, part, line, dt);
                ref var r = ref _carts[(k * 2 + b) * BayCarts + CartBelts]; r.Full1 = bay.Job is not (BayJob.Belts or BayJob.Rounds) || part < 0.15f ? 0 : part < 0.6f ? 1 : 1 - (part - 0.6f) / 0.4f; ref var o = ref _carts[(k * 2 + b) * BayCarts + CartCoal]; o.Full1 = bay.Job != BayJob.Coal ? 0 : part < 0.25f ? part * 4 : part < 0.6f ? 1 : 1 - (part - 0.6f) / 0.4f;
            }
        }
    }

    /// <summary>One of the trolleys was last in this man's hands (his body's Id + 1).</summary>
    private bool HadCart(int man) { for (var i = 0; i < _carts.Length; i++) if (_carts[i].Man == man) return true; return false; }

    /// <summary>Where the big bomb's trolley stands under the bay and behind it, along the hangar's own Z.</summary>
    private const float UnderBay = 1.75f, BehindBay = -0.1f;

    /// <summary>How a trolley waits at the store: its bar where its man stands there, pointing the way he will push it.</summary>
    private static (float X, float Z, float Yaw) Home(Vector3 store, Vector2 to, float bar) { var from = new Vector2(store.X, store.Z); var way = Vector2.Normalize(to - from); var at = from + way * bar; return (at.X, at.Y, MathF.Atan2(way.X, way.Y)); }

    /// <summary>What lies on the wing's trolley. A load is fetched and grows less as it is hung; one that comes off an aircraft grows on it, and lies there until he is at the store with it.</summary>
    private static void OnWing(ref Cart k, in BayNow bay, bool works, float part, (float X, float Z, float Yaw) home)
    {
        if (!works) { k.Back &= k.Full1 > 0.8f; k.Full1 = k.Back ? 1 : 0; return; } // the work is done (its last second isn't told), or was stopped: then the load hangs where it hung
        if (!k.Back) { if (part < 0.12f) { k.Full1 = 0; return; } } else if (part < 0.3f && (part < 0.12f || k.Holds != CraftLoad.Crew && Vector2.Distance(new(k.X1, k.Z1), new(home.X, home.Z)) > 1.5f)) return; /* what came off last is still on it */ var moved = Math.Clamp((part - 0.3f) / 0.7f, 0, 1); k.Holds = bay.Hangs; k.Back = bay.Job == BayJob.TakeOff; k.Full1 = k.Back ? moved : 1 - moved;
    }

    /// <summary>The big bomb's trolley: its jacks go up only when it stands under the bay, and are down before it leaves (WorkTick). The bomb lies on it until it hangs, or from when it doesn't any more. What the rules tell of the
    /// work goes on once a second, so the jacks go at their own pace: a load is taken off in a third of the time.</summary>
    private static void OnJacks(ref Cart k, BayJob job, bool works, float part, float line, float dt)
    {
        var under = MathF.Abs(k.X1 - line) < 0.05f && MathF.Abs(k.Z1 - UnderBay) < 0.05f; var up = works && under && part is > 0.45f and < AirPart.BigAt; var pace = (job == BayJob.TakeOff ? 2 : up ? 0.35f : 1) * dt; k.Busy1 = up ? MathF.Min(1, k.Busy1 + pace) : MathF.Max(0, k.Busy1 - pace);
        if (!works) { if (!k.Back) k.Full1 = 0; } else if (part >= 0.2f) { k.Back = job == BayJob.TakeOff; k.Full1 = k.Back == (part >= AirPart.BigAt) ? 1 : 0; }
    }

    /// <summary>A trolley's tick. home: how it waits at the store (hangar's frame); bar: how far behind its middle he walks; part: how far its work is; under: shoved on to there once he has let go (the big bomb's, under the
    /// bay). True: somebody has it in his hands.</summary>
    private bool Rolls(ref Cart k, in PlaceView v, float s, bool works, float part, (float X, float Z, float Yaw) home, float bar, float dt, bool seen, Vector2? under)
    {
        const float fast = 3, turns = 2.5f, shoved = 0.8f, swings = 6; k.X0 = k.X1; k.Z0 = k.Z1; k.Yaw0 = k.Yaw1; k.Roll0 = k.Roll1; k.Full0 = k.Full1; k.Busy0 = k.Busy1;
        var fresh = !k.There; if (fresh) k = new Cart { There = true, X0 = home.X, Z0 = home.Z, Yaw0 = home.Yaw, X1 = home.X, Z1 = home.Z, Yaw1 = home.Yaw }; fresh |= !seen; // nobody has seen where it was: it may be in his hands at once
        var at = new Vector2(k.X1, k.Z1); var want = at; var yaw = k.Yaw1; var most = fresh ? 1000 : fast; var held = false; var (hs, hc) = MathF.SinCos(v.Yaw);
        for (var i = 0; i < _menN; i++)
        {
            ref readonly var m = ref _men[i]; var has = works && m.Act == Act.PushTrolley; var pushes = has && part is > 0.001f and < 0.65f; /* else he draws it: none of the work is done yet, or online the news is still of the last piece; from 0.6 on it stands where it is needed (WorkParts) */ if (!has && (m.Id != k.Man || m.Act is Act.Walk or Act.Run or Act.PushTrolley)) continue; float dx = m.X - (float)v.X, dz = m.Z - (float)v.Z; var p = new Vector2(dx * hc - dz * hs, dx * hs + dz * hc);
            if (MathF.Abs(p.X) > 16 || MathF.Abs(p.Y) > 24 || has && p.X * s < 0) continue; // another hangar's, or the other bay's
            var face = m.Yaw - v.Yaw; var off = at - p; var l = off.Length();
            if (pushes)
            {
                k.Man = m.Id; held = true; var turned = MathF.IEEERemainder(face - k.Yaw1, MathF.Tau); if (fresh) k.Yaw1 = face; else if (MathF.Abs(turned) < 1.8f) face = k.Yaw1 + Math.Clamp(turned, -turns * dt, turns * dt); else face = k.Yaw1; // it turns about his hands; while he turns round to it, it waits
                yaw = face; want = p + new Vector2(MathF.Sin(face), MathF.Cos(face)) * bar; break;
            }
            if (has)
            {
                if (fresh) { off = -new Vector2(MathF.Sin(face), MathF.Cos(face)) * bar; l = bar; k.Yaw1 = MathF.Atan2(off.X, off.Y); at = p + off; want = at; } var mine = l < bar + 1.5f && Vector2.Dot(off, new Vector2(MathF.Sin(k.Yaw1), MathF.Cos(k.Yaw1))) > bar * 0.3f;
                if (_drawersN < _drawers.Length) _drawers[_drawersN++] = (m.Id - 1, mine ? v.Yaw + MathF.Atan2(off.X, off.Y) : float.NaN); if (!mine) break; k.Man = m.Id; held = true; yaw = MathF.Atan2(off.X, off.Y); if (l > bar) want = p + off / l * bar; break; // he has the bar, and goes back with it
            }
            var ahead = new Vector2(MathF.Sin(face), MathF.Cos(face)); if (l < bar + 0.6f && Vector2.Dot(off, ahead) > bar * 0.4f) { want = p + ahead * bar; yaw = face; most = MathF.Max(most, swings); } // he has brought it there, and turns with it: round his hands, so faster than it rolls
        }
        if (!held && under is { } u) { want = u; yaw = 0; most = shoved; }
        var go = want - at; var d = go.Length(); if (d > most * dt) go *= most * dt / d; at += go; var turn = MathF.IEEERemainder(yaw - k.Yaw1, MathF.Tau); k.Yaw1 += Math.Clamp(turn, -turns * dt, turns * dt); k.X1 = at.X; k.Z1 = at.Y; if (fresh && held) { k.X0 = k.X1; k.Z0 = k.Z1; k.Yaw0 = k.Yaw1; } k.Roll1 += go.X * MathF.Sin(k.Yaw1) + go.Y * MathF.Cos(k.Yaw1);
        if (MathF.Abs(k.Roll1) > 500) { k.Roll0 -= k.Roll1; k.RollDrawn -= k.Roll1; k.Roll1 = 0; } return held;
    }

    /// <summary>A winch's tick: the crank goes round with the men's clip (one turn of 1.8 s, 1.63 m of cable round its drum), and to the end of its turn when they let go.</summary>
    private void Winds(ref Crank k, in PlaceView v, Vector3 winch, float dt)
    {
        const float turn = 1.6336f, pace = turn / 1.8f; k.A = k.B; var (hs, hc) = MathF.SinCos(v.Yaw); var time = -1f;
        for (var i = 0; i < _menN && time < 0; i++) { ref readonly var m = ref _men[i]; if (m.Act != Act.TurnWinch) continue; float dx = m.X - (float)v.X, dz = m.Z - (float)v.Z; if (MathF.Abs(dx * hc - dz * hs - winch.X) < 2 && MathF.Abs(dx * hs + dz * hc - winch.Z) < 2) time = m.Time; }
        if (time >= 0) { var on = time * pace % turn; var was = k.A % turn; var by = on - was; if (by < -0.01f) by += turn; k.B = k.A + by; } 
        else if (k.A > 0.001f) { var on = k.A % turn; if (turn - on > pace * dt) k.B = k.A + pace * dt; else { k.Drawn += on - turn - k.A; k.A = on - turn; k.B = 0; } } // the last of it: at nought the handles stand straight ahead
        if (k.A > 100 * turn) { k.A -= 100 * turn; k.B -= 100 * turn; k.Drawn -= 100 * turn; }
    }

    /// <summary>Each frame, for a whole hangar: its two winches' cranks; near the eye its trolleys with what lies on them, and the bomb two men lift.</summary>
    private void Works(LiveContext c, in PlaceView v, Vector3 at, float seed, int theirs, in HangarNow now, bool near)
    {
        var k = WorkOf(now.Number); var t = c.Between; var still = c.Time == c.PreviousTime; PlaceInstance One(Vector3 p, float yaw, float phase, float was, float busy, float full) => new() { Place = new Vector4(p, yaw), State = new Vector4(1, 1, busy, full), Move = new Vector4(phase, was, seed, 0), Tint = Vector4.Zero, Light = new Vector4(0, 0, 1, 0), Cut = new Vector4(0, 0, 0, theirs) };
        for (var b = 0; b < 2; b++)
        {
            var phase = 0f; var was = 0f; if (k >= 0) { ref var w = ref _cranks[k * 2 + b]; phase = float.Lerp(w.A, w.B, t); was = still ? phase : w.Drawn; w.Drawn = phase; } Put(c, _hWinch, One(Local(at, v.Yaw, 0, 0, _winchAt[b]), v.Yaw, phase, was, 0, 1)); if (k < 0 || !near) continue;
            var bay = b == 0 ? now.Left : now.Right; if (bay.State is BayState.Empty or BayState.Building) continue;
            for (var j = 0; j < BayCarts; j++)
            {
                ref var r = ref _carts[(k * 2 + b) * BayCarts + j]; if (!r.There || j == CartBelts && bay.Kind == CraftKind.LifterMach1 || j is CartWing or CartBig && bay.Kind != CraftKind.Sparrow) continue; if (j switch { CartBelts => _tBelts, CartCoal => _tCoal, CartBig => _tBig, _ => _tBombs } is not { Model: not null } file) continue;
                var p = Local(at, v.Yaw, 0, 0, new Vector3(float.Lerp(r.X0, r.X1, t), StripGround.Deck, float.Lerp(r.Z0, r.Z1, t))); var yaw = v.Yaw + r.Yaw0 + MathF.IEEERemainder(r.Yaw1 - r.Yaw0, MathF.Tau) * t; var roll = float.Lerp(r.Roll0, r.Roll1, t); var rolled = still ? roll : r.RollDrawn; r.RollDrawn = roll; var full = float.Lerp(r.Full0, r.Full1, t);
                var own = j != CartWing || r.Holds is CraftLoad.Bombs or CraftLoad.Crew; Add(Twin(file), One(p, yaw, roll, rolled, float.Lerp(r.Busy0, r.Busy1, t), own ? full : 0)); if (own || AirPart.Current is not { } air) continue;
                var many = (int)MathF.Ceiling(full * _onWing.Length - 0.01f); for (var n = 0; n < many; n++) air.Loose(r.Holds, Local(p, yaw, 0, 0, _onWing[n]), yaw, true); // its own six are bombs: any other load lies there as it is
            }
        }
        if (!near || AirPart.Current is not { } craft) return; var (hs, hc) = MathF.SinCos(v.Yaw);
        for (var i = 0; i < _menN; i++)
        {
            ref readonly var m = ref _men[i]; if (m.Act != Act.HangBomb || MathF.Cos(m.Yaw - v.Yaw) < 0) continue; /* of the two, the one who faces out */ float dx = m.X - (float)v.X, dz = m.Z - (float)v.Z; var p = new Vector2(dx * hc - dz * hs, dx * hs + dz * hc); if (MathF.Abs(p.X) > 16 || MathF.Abs(p.Y) > 12) continue;
            var bay = p.X < 0 ? now.Left : now.Right; var time = m.Time + (t - 1) / ISimView.TicksPerSecond; if (bay.Hangs is CraftLoad.Crew or CraftLoad.BigBomb || time is < 0.6f or > 3.9f) continue; var up = 0.61f + 0.30f * MathF.Min(1, (time - 0.6f) / 1.2f); // the clip's own: they have it at 0.6 s, its underside 0.61 up; at the hook from 1.8 s, 0.91 up; they let go at 3.9 s
            craft.Loose(bay.Hangs, Local(at, v.Yaw, 0, 0, new Vector3(p.X, StripGround.Deck + up, p.Y + 0.9f)), v.Yaw, true);
        }
    }
}
