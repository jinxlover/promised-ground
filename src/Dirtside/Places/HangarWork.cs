using System.Numerics;
using Dirtside.Flight;
using Dirtside.Ground;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Places;

// v0.3.10 (v0310-picture, issue 89, third part; docs/reports/v0310-clips.md, v0310-art-field.md): the work at a hangar's bays, drawn round the labourers who do it. The rules move the men (BattleSim.War.HangarLoads.cs, HandPlace) and
// say how far each piece of work is (HangarNow: Job, Part); nothing of theirs says where a trolley is. So:
// - A trolley is held by the man who pushes it: its bar is in his fists, and it goes where he goes, its wheels rolling by the metres. When he walks back to the store for more he draws it after him by the same bar, going
//   backwards, both hands on it (DrawsTrolley; Crowd/CrowdTrolley.cs).
//   Left standing, it stays. It is put back to the store only when nobody is near enough to see it.
// - The winch's crank turns with the men's own clip, and ends its turn when they let go, so the handles are where their hands begin.
// - What is fetched lies on the trolley and goes down as it is hung; the bomb two men lift is in their hands.
// All are drawn as moving things: a rolling trolley never makes the kept shadows of the base be drawn again. Nothing is made per tick or frame.
public sealed partial class PlacesPart
{
    /// <summary>One trolley, in its hangar's frame, at the last two ticks. Model: which of the wing's three (bombs, rockets, the big bomb). Man: who pushed it last, his body's Id + 1. Roll: metres rolled.</summary>
    private struct Cart { public bool There; public byte Model; public int Man; public float X0, Z0, Yaw0, X1, Z1, Yaw1, Roll0, Roll1, RollDrawn, Full0, Full1, Busy0, Busy1; }
    /// <summary>A winch: metres of cable at the last two ticks, and as last drawn.</summary>
    private struct Crank { public float A, B, Drawn; }
    private struct HangarMan { public int Id; public float X, Z, Yaw, Time; public Act Act; }

    private const int BayCarts = 3, CartWing = 0, CartBelts = 1, CartCoal = 2, MostMen = 64;
    private readonly int[] _workOf = new int[MostHangars]; private readonly Cart[] _carts = new Cart[MostHangars * 2 * BayCarts]; private readonly Crank[] _cranks = new Crank[MostHangars * 2]; private readonly HangarMan[] _men = new HangarMan[MostMen]; private int _menN;
    private readonly (int Id, float Yaw)[] _drawers = new (int, float)[MostMen]; private int _drawersN;

    /// <summary>Somebody draws a trolley after him in this tick.</summary>
    public bool TrolleysDrawn => _drawersN > 0;
    /// <summary>Whether this body draws a trolley after it, and the way it then faces: toward the trolley.</summary>
    public bool DrawsTrolley(int id, out float yaw) { for (var i = 0; i < _drawersN; i++) if (_drawers[i].Id == id) { yaw = _drawers[i].Yaw; return true; } yaw = 0; return false; }

    // From the files' heads (Sockets): where a man stands at each store, for the left and the right bay; how far behind a trolley's middle its pusher stands; where the six rounds lie on the wing's trolley.
    private readonly Vector3[] _bombsAt = [new(-2.2f, 0.12f, -6.4f), new(2.2f, 0.12f, -6.4f)], _bigAt = [new(-2.2f, 0.12f, -3.15f), new(2.2f, 0.12f, -3.15f)], _shellsAt = [new(-4.75f, 0.12f, -7.4f), new(4.75f, 0.12f, -7.4f)], _coalAt = [new(-11.6f, 0.12f, -6.4f), new(11.6f, 0.12f, -6.4f)];
    private readonly Vector3[] _barBombs = [new(0, 0, -2.12f)], _barRockets = [new(0, 0, -1.57f)], _barBig = [new(0, 0, -2.91f)], _barBelts = [new(0, 0, -1.47f)], _barCoal = [new(0, 0, -1.62f)], _onWing = new Vector3[6];

    private void HangarSockets()
    {
        Sockets("hangar", ("bombsAt", _bombsAt), ("bigBombAt", _bigAt), ("shellsAt", _shellsAt), ("coalAt", _coalAt)); Sockets("hangar_trolley_bombs", ("pushAt", _barBombs), ("loadAt", _onWing)); Sockets("hangar_trolley_rockets", ("pushAt", _barRockets)); Sockets("hangar_trolley_bigbomb", ("pushAt", _barBig));
        Sockets("hangar_trolley_belts", ("pushAt", _barBelts)); Sockets("hangar_trolley_coal", ("pushAt", _barCoal));
    }

    private void FreeWork(int k) { _workOf[k] = 0; Array.Clear(_carts, k * 2 * BayCarts, 2 * BayCarts); Array.Clear(_cranks, k * 2, 2); }
    private int WorkOf(int number) { var k = Array.IndexOf(_workOf, number); return number == 0 ? -1 : k; }

    /// <summary>Once a tick, after the hangars were asked for: every trolley and winch, ticks on. back: an older save was loaded.</summary>
    private void WorkTick(LiveContext c, BattleData d, long ticks, bool back)
    {
        _drawersN = 0; if (back) { Array.Clear(_workOf); Array.Clear(_carts); Array.Clear(_cranks); } if (_hangarN == 0 && Array.TrueForAll(_workOf, static n => n == 0)) return;
        for (var k = 0; k < MostHangars; k++) { if (_workOf[k] == 0) continue; var here = false; for (var i = 0; i < _hangarN && !here; i++) here = _hangars[i].Number == _workOf[k]; if (!here) FreeWork(k); }
        _menN = 0; foreach (ref readonly var b in c.Sim.Bodies) if (b.Job == (byte)BodyJob.LoadingAircraft && b.Act != Act.Dead && _menN < MostMen) _men[_menN++] = new HangarMan { Id = b.Id + 1, X = (float)b.X, Z = (float)b.Z, Yaw = b.Yaw, Act = b.Act, Time = b.ActTime };
        var dt = Math.Min(ticks, 20) / (float)ISimView.TicksPerSecond; var eye = c.Camera.Position(c.Aspect); var near = d.Look.Strip.Trolleys;
        for (var i = 0; i < _hangarN; i++)
        {
            ref readonly var h = ref _hangars[i]; var at = -1; for (var n = 0; n < _count; n++) if (_view[n].Kind == _hangarKind && _view[n].Id == h.Number) { at = n; break; } if (at < 0) continue; ref readonly var v = ref _view[at];
            var k = WorkOf(h.Number); if (k < 0) { k = Array.IndexOf(_workOf, 0); if (k < 0) continue; FreeWork(k); _workOf[k] = h.Number; } var seen = Vector3.Distance(eye, new Vector3((float)(v.X - c.OriginX), _held[at].Y, (float)(v.Z - c.OriginZ))) < near;
            for (var b = 0; b < 2; b++)
            {
                var bay = b == 0 ? h.Left : h.Right; Winds(ref _cranks[k * 2 + b], v, _winchAt[b], dt); var load = bay.Hangs != CraftLoad.Crew ? bay.Hangs : bay.Load; var wing = bay.Job == BayJob.Hang && bay.Hangs != CraftLoad.Crew; var big = load == CraftLoad.BigBomb; var part = bay.Part;
                var model = (byte)(big ? 2 : load == CraftLoad.Rockets && (!seen || _carts[(k * 2 + b) * BayCarts + CartWing] is { There: true, Model: 1 }) ? 1 : 0); /* the bombs' trolley takes whatever hangs under a wing: no other is put in its place before anybody's eyes */ var bar = -(big ? _barBig : model == 1 ? _barRockets : _barBombs)[0].Z; var line = _winchAt[b].X; var s = b == 0 ? -1f : 1f;
                // Where each is pushed to, beside the aircraft (HandPlace): it tells only which way it waits at the store.
                Rolls(ref _carts[(k * 2 + b) * BayCarts + CartWing], v, s, model, wing, big ? _bigAt[b] : _bombsAt[b], big ? new(line, -3) : new(line - s * 2.75f, -3.1f), bar, dt, seen, big && wing && part > 0.45f ? new Vector2(line, part < 0.92f ? 1.75f : -0.1f) : null); /* under its bay, and out again once the bomb hangs */
                Rolls(ref _carts[(k * 2 + b) * BayCarts + CartBelts], v, s, 0, bay.Job is BayJob.Belts or BayJob.Rounds, _shellsAt[b], new(line - s * 2.2f, 6.1f), -_barBelts[0].Z, dt, seen, null); Rolls(ref _carts[(k * 2 + b) * BayCarts + CartCoal], v, s, 0, bay.Job == BayJob.Coal, _coalAt[b], new(line + s * 1.6f, -1.9f), -_barCoal[0].Z, dt, seen, null);
                ref var w = ref _carts[(k * 2 + b) * BayCarts + CartWing]; w.Full1 = !wing ? 0 : big ? part is > 0.2f and < 0.9f ? 1 : 0 : part < 0.12f ? 0 : part < 0.3f ? 1 : 1 - (part - 0.3f) / 0.7f; w.Busy1 = big && wing ? MathF.Min(Math.Clamp((part - 0.5f) / 0.3f, 0, 1), Math.Clamp((1 - part) / 0.08f, 0, 1)) : 0;
                ref var r = ref _carts[(k * 2 + b) * BayCarts + CartBelts]; r.Full1 = bay.Job is not (BayJob.Belts or BayJob.Rounds) || part < 0.15f ? 0 : part < 0.6f ? 1 : 1 - (part - 0.6f) / 0.4f; ref var o = ref _carts[(k * 2 + b) * BayCarts + CartCoal]; o.Full1 = bay.Job != BayJob.Coal ? 0 : part < 0.25f ? part * 4 : part < 0.6f ? 1 : 1 - (part - 0.6f) / 0.4f;
            }
        }
    }

    /// <summary>A trolley's tick. store: where its man takes things (hangar's frame); to: where he pushes it; bar: how far behind its middle he walks; under: shoved on to there once he has let go (the big bomb's, under the bay).</summary>
    private void Rolls(ref Cart k, in PlaceView v, float s, byte model, bool works, Vector3 store, Vector2 to, float bar, float dt, bool seen, Vector2? under)
    {
        const float fast = 3, turns = 2.5f, shoved = 0.8f; k.X0 = k.X1; k.Z0 = k.Z1; k.Yaw0 = k.Yaw1; k.Roll0 = k.Roll1; k.Full0 = k.Full1; k.Busy0 = k.Busy1; var from = new Vector2(store.X, store.Z); var way = Vector2.Normalize(to - from); var home = from + way * bar; var homeYaw = MathF.Atan2(way.X, way.Y);
        if (!k.There || !seen && !works || k.Model != model && (works || !seen)) { k = new Cart { There = true, Model = model, X0 = home.X, Z0 = home.Y, Yaw0 = homeYaw, X1 = home.X, Z1 = home.Y, Yaw1 = homeYaw }; if (!works) return; }
        var at = new Vector2(k.X1, k.Z1); var want = at; var yaw = k.Yaw1; var most = fast; var pushed = false; var draws = -1; var his = Vector2.Zero; var (hs, hc) = MathF.SinCos(v.Yaw);
        for (var i = 0; i < _menN; i++)
        {
            ref readonly var m = ref _men[i]; var pushes = works && m.Act == Act.PushTrolley; if (!pushes && m.Id != k.Man) continue; float dx = m.X - (float)v.X, dz = m.Z - (float)v.Z; var p = new Vector2(dx * hc - dz * hs, dx * hs + dz * hc);
            if (MathF.Abs(p.X) > 16 || MathF.Abs(p.Y) > 24 || pushes && p.X * s < 0) continue; // another hangar's, or the other bay's
            if (pushes) { k.Man = m.Id; yaw = m.Yaw - v.Yaw; want = p + new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)) * bar; pushed = true; break; }
            var off = at - p; var l = off.Length(); if (m.Act is not (Act.Walk or Act.Run)) { var face = m.Yaw - v.Yaw; var ahead = new Vector2(MathF.Sin(face), MathF.Cos(face)); if (l < bar + 0.6f && Vector2.Dot(off, ahead) > bar * 0.4f) { want = p + ahead * bar; yaw = face; } continue; } // he has brought it there, and turns with it
            if (l <= bar || l > bar + 3 || Vector2.Dot(off, new Vector2(MathF.Sin(k.Yaw1), MathF.Cos(k.Yaw1))) < bar * 0.5f) continue; want = p + off / l * bar; yaw = MathF.Atan2(off.X, off.Y); draws = m.Id - 1; his = p; // he has the bar, and goes back with it
        }
        if (!pushed && under is { } u) { want = u; yaw = 0; most = shoved; }
        var go = want - at; var d = go.Length(); if (d > most * dt) go *= most * dt / d; at += go; var turn = MathF.IEEERemainder(yaw - k.Yaw1, MathF.Tau); k.Yaw1 += Math.Clamp(turn, -turns * dt, turns * dt); k.X1 = at.X; k.Z1 = at.Y; if (draws >= 0 && _drawersN < _drawers.Length && Vector2.Distance(at, his) < bar + 0.35f) _drawers[_drawersN++] = (draws, v.Yaw + k.Yaw1); /* it has come up to his hands */ k.Roll1 += go.X * MathF.Sin(k.Yaw1) + go.Y * MathF.Cos(k.Yaw1);
        if (MathF.Abs(k.Roll1) > 500) { k.Roll0 -= k.Roll1; k.RollDrawn -= k.Roll1; k.Roll1 = 0; }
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
                ref var r = ref _carts[(k * 2 + b) * BayCarts + j]; if (!r.There || j == CartBelts && bay.Kind == CraftKind.LifterMach1 || j == CartWing && bay.Kind != CraftKind.Sparrow) continue; if (j switch { CartBelts => _tBelts, CartCoal => _tCoal, _ => r.Model == 2 ? _tBig : r.Model == 1 ? _tRockets : _tBombs } is not { Model: not null } file) continue;
                var p = Local(at, v.Yaw, 0, 0, new Vector3(float.Lerp(r.X0, r.X1, t), StripGround.Deck, float.Lerp(r.Z0, r.Z1, t))); var yaw = v.Yaw + r.Yaw0 + MathF.IEEERemainder(r.Yaw1 - r.Yaw0, MathF.Tau) * t; var roll = float.Lerp(r.Roll0, r.Roll1, t); var rolled = still ? roll : r.RollDrawn; r.RollDrawn = roll; var full = float.Lerp(r.Full0, r.Full1, t);
                var own = j != CartWing || r.Model != 0 || bay.Hangs is CraftLoad.Bombs or CraftLoad.Crew; Add(Twin(file), One(p, yaw, roll, rolled, float.Lerp(r.Busy0, r.Busy1, t), own ? full : 0)); if (own || AirPart.Current is not { } air) continue;
                var many = (int)MathF.Ceiling(full * _onWing.Length - 0.01f); for (var n = 0; n < many; n++) air.Loose(bay.Hangs, Local(p, yaw, 0, 0, _onWing[n]), yaw, true); // its own six are bombs: any other load lies there as it is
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
