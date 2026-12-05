using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The player's guns: a block drawn on the ground, the whole first salvo at once, the next ones better if somebody watches. docs/design/ARTILLERY.md 2, 6 and 8, step A.
public sealed partial class BattleSim
{
    private const byte SmokeShell = 6; private readonly Battery[] _batteries; private readonly Cloud[] _clouds = new Cloud[128]; private int _cloudN;

    private Battery[] MakeBatteries()
    {
        var big = 0; foreach (var t in _tubes) if (!t.Mortar) big++; if (_tubes.Length == 0) return [];
        return [new Battery { First = 0, Count = big }, new Battery { Mortar = true, First = big, Count = _tubes.Length - big }];
    }

    private BattleData.Tube KindOf(Battery y) => y.Mortar ? _d.Mortar : _d.Howitzer;
    private int Crewed(Tube t, out int gunner) { var crew = 0; gunner = -1; for (var i = t.First; i < t.First + t.Count; i++) if (_b[i].Able) { crew++; if (gunner < 0) gunner = i; } return crew; }

    private void GiveGuns(Battery y, in Told o)
    {
        switch (o.Kind)
        {
            case OrderKind.Fire or OrderKind.Smoke:
            {
                var plan = Lay(y, o, y.Next); if (!plan.Can) return; if (!y.Player) Take(y); y.Plan = plan; y.Next.AsSpan(0, plan.Guns).CopyTo(y.Stake); y.Firing = true; y.Smoke = o.Kind == OrderKind.Smoke; y.Salvo = y.Watched = 0; y.Shot = false; y.Seen = Watched(plan.Mid.X, plan.Mid.Y);
                y.Salvos = Salvos(o.What); y.From = _tick * Dt; y.Down = 0; y.Land = y.From + plan.Wait + plan.Flight; Array.Clear(y.Fired); Log(_b[_tubes[y.First].First].Id, false, Side.Humans, Choice.FireForEffect, Why.Ordered, plan.Mid.X, plan.Mid.Y, plan.Guns); break;
            }
            case OrderKind.Hold when _w is not null: if (!y.Player) Take(y); break; // in a war: this shoot is finished, then they start none by themselves (CONTROLS.md)
            case OrderKind.Cease or OrderKind.Hold or OrderKind.Stop: if (!y.Player) Take(y); y.Firing = false; break;
            case OrderKind.Auto: y.Player = y.Firing = false; for (var i = y.First; i < y.First + y.Count; i++) { _tubes[i].Busy = false; _tubes[i].Left = 0; _tubes[i].Error = -1; } break;
        }
    }

    private void Take(Battery y) { y.Player = true; for (var i = y.First; i < y.First + y.Count; i++) { _tubes[i].Busy = false; _tubes[i].Left = 0; } }
    private int Salvos(int size) => size switch { (int)FireSize.Short => Math.Max(1, _d.Fire.Short), (int)FireSize.Full => Math.Max(1, _d.Fire.Full), _ => int.MaxValue };

    /// <summary>Turns a drawn line into a block these guns can fill, drawn to a seen crowd close by, with a stake for each gun.</summary>
    private FirePlan Lay(Battery y, in Told o, Span<Vector2> stakes)
    {
        var d = KindOf(y); var f = _d.Fire; var p = new FirePlan { Why = "", Along = new Vector2(0, 1) }; var guns = new Vector2(); var loaded = false; var atOnce = On(CheatKind.ArtilleryNow); for (var i = y.First; i < y.First + y.Count; i++) { var t = _tubes[i]; if (Crewed(t, out _) < 2) continue; p.Guns++; guns += new Vector2(t.X, t.Z); loaded |= t.Rounds > 0 || atOnce; p.Wait = MathF.Max(p.Wait, t.Cool); }
        if (p.Guns == 0) { p.Why = "Nobody is left at the guns"; return p; } p.Guns = Math.Min(p.Guns, stakes.Length); guns /= p.Guns; p.Wait = atOnce ? 0 : MathF.Max(p.Wait, f.Lay); var smoke = o.Kind == OrderKind.Smoke;
        Vector2 a = new(o.X, o.Z), b = new(o.ToX, o.ToZ), line = b - a; var drag = line.Length(); p.Mid = (a + b) / 2; var far = p.Mid - guns; var out_ = far.Length(); var area = p.Guns * MathF.Max(1, d.FieldM2); var wall = p.Guns * MathF.Max(1, d.SmokeWall);
        if (drag < f.Click) { p.Along = out_ > 1 ? new Vector2(-far.Y, far.X) / out_ : p.Along; p.Wide = smoke ? wall : f.Shape * MathF.Sqrt(area); } else { p.Along = line / drag; p.Wide = smoke ? MathF.Min(drag, wall) : Math.Clamp(drag, MathF.Sqrt(area) / f.Shape, MathF.Max(MathF.Sqrt(area), area / MathF.Max(1, d.Thinnest))); }
        p.Deep = smoke ? 0 : area / p.Wide; p.Rows = smoke ? 1 : Math.Clamp((int)MathF.Round(MathF.Sqrt(p.Guns * p.Deep / p.Wide)), 1, p.Guns); if (!smoke) p.Mid = Snap(p, d, guns);
        var edge = _g.Half - 2; p.Mid = Vector2.Clamp(p.Mid, new Vector2(-edge), new Vector2(edge)); out_ = Vector2.Distance(p.Mid, guns); p.Flight = atOnce ? 0.5f : d.Arc * MathF.Sqrt(out_ + p.Wide * 0.5f);
        if (out_ < d.Least && !atOnce) p.Why = "Too near the guns"; else if (_w is not null && out_ > d.Reach && !atOnce) p.Why = "Too far for these guns"; else if (!loaded) p.Why = "No shells"; Stakes(p, 0, stakes); return p;
    }

    /// <summary>One stake in the middle of each gun's share. Later salvos move all of them by a part of a share, to fill the gaps.</summary>
    private static void Stakes(in FirePlan p, int salvo, Span<Vector2> into)
    {
        var across = new Vector2(-p.Along.Y, p.Along.X); (float A, float D) by = (salvo % 5) switch { 1 => (-0.25f, -0.25f), 2 => (0.25f, 0.25f), 3 => (0.25f, -0.25f), 4 => (-0.25f, 0.25f), _ => (0, 0) }; var n = 0;
        for (var r = 0; r < p.Rows; r++) { var row = p.Guns * (r + 1) / p.Rows - p.Guns * r / p.Rows; for (var c = 0; c < row; c++) into[n++] = p.Mid + p.Along * (((c + 0.5f + by.A) / row - 0.5f) * p.Wide) + across * (((r + 0.5f + by.D) / p.Rows - 0.5f) * p.Deep); }
    }

    /// <summary>A crowd somebody reported pulls the block onto where it will be, unless that puts more of ours inside.</summary>
    private Vector2 Snap(in FirePlan p, BattleData.Tube d, Vector2 guns)
    {
        var f = _d.Fire; var best = 0f; var to = p.Mid; var t = p.Wait + d.Arc * MathF.Sqrt(Vector2.Distance(p.Mid, guns));
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; for (var n = 0; n < q.ToldN; n++) { var r = q.Told[n]; if (r.Bodies < d.SnapCrowd) continue; var v = new Vector2(r.VX, r.VZ) * t; var l = v.Length(); if (l > 34) v *= 34 / l; var at = new Vector2(r.X, r.Z) + v; var away = Vector2.Distance(at, p.Mid); if (away >= f.SnapNone) continue; var score = r.Bodies * (1.2f - away / MathF.Max(1, f.SnapNone)); if (score > best) { best = score; to = at; } } }
        if (best <= 0) return p.Mid; var off = Vector2.Distance(to, p.Mid); var pull = off <= f.SnapFull ? 1 : 1 - (off - f.SnapFull) / MathF.Max(0.1f, f.SnapNone - f.SnapFull); var moved = p with { Mid = Vector2.Lerp(p.Mid, to, pull) }; var reach = d.Danger + d.First; return Inside(moved, reach, Side.Humans) > Inside(p, reach, Side.Humans) ? p.Mid : moved.Mid;
    }

    /// <summary>How many of a side are in the block or within reach of its edge. Of the enemy, only those somebody sees.</summary>
    private int Inside(in FirePlan p, float reach, Side side)
    {
        var n = 0; var bugs = side == Side.Bugs; for (var i = bugs ? FirstBug : 0; i < (bugs ? _b.Length : FirstBug); i++) { ref var b = ref _b[i]; if (!b.Alive || b.Gone) continue; var v = new Vector2(b.X, b.Z) - p.Mid; if (MathF.Abs(Vector2.Dot(v, p.Along)) > p.Wide / 2 + reach || MathF.Abs(v.X * p.Along.Y - v.Y * p.Along.X) > p.Deep / 2 + reach) continue; if (!bugs || Watched(b.X, b.Z)) n++; }
        return n;
    }

    public FireGuess Guess(in Told fire)
    {
        if (fire.Group < Infantry || fire.Group >= Infantry + _batteries.Length) return new FireGuess(false, "Only guns can do that", 0, 0, 0, 0, 0, 0, false, 0, 0); if (!float.IsFinite(fire.X + fire.Z + fire.ToX + fire.ToZ)) return new FireGuess(false, "Nowhere", 0, 0, 0, 0, 0, 0, false, 0, 0);
        var y = _batteries[fire.Group - Infantry]; var d = KindOf(y); Span<Vector2> at = stackalloc Vector2[16]; var p = Lay(y, fire, at); var left = 0; var shells = 0; var salvos = Salvos(fire.What); for (var i = y.First; i < y.First + y.Count; i++) { var t = _tubes[i]; left += t.Rounds; if (Crewed(t, out _) >= 2) shells += Math.Min(salvos, t.Rounds); }
        var seen = p.Guns > 0 && Watched(p.Mid.X, p.Mid.Y); var smoke = fire.Kind == OrderKind.Smoke; var spread = smoke ? d.Settled : seen ? d.First : d.Blind; return new FireGuess(p.Can, p.Why, p.Wait + p.Flight, spread, shells, left, p.Guns == 0 ? 0 : Inside(p, spread * 0.5f, Side.Bugs), smoke || p.Guns == 0 ? 0 : Inside(p, d.Danger + spread, Side.Humans), seen, p.Deep, p.Wide);
    }

    public int CopyStakes(in Told fire, Span<Vector2> into, out FireNow block)
    {
        block = default; if (fire.Group < Infantry || fire.Group >= Infantry + _batteries.Length || !float.IsFinite(fire.X + fire.Z + fire.ToX + fire.ToZ)) return 0; Span<Vector2> at = stackalloc Vector2[16]; var p = Lay(_batteries[fire.Group - Infantry], fire, at); if (p.Guns == 0) return 0; var n = Math.Min(p.Guns, into.Length); at[..n].CopyTo(into);
        block = Block(p, fire.Kind == OrderKind.Smoke, Watched(p.Mid.X, p.Mid.Y), p.Wait + p.Flight, p.Wait + p.Flight, Salvos(fire.What)); return n;
    }

    private static FireNow Block(in FirePlan p, bool smoke, bool seen, float lands, float of, int left) { var a = p.Mid - p.Along * (p.Wide / 2); var b = p.Mid + p.Along * (p.Wide / 2); return new FireNow(true, smoke, seen, a.X, a.Y, b.X, b.Y, p.Deep, MathF.Max(0, lands), MathF.Max(0.1f, of), left); }

    public FireNow Firing(int group)
    {
        if (group < Infantry || group >= Infantry + _batteries.Length || !_batteries[group - Infantry].Firing) return default; var y = _batteries[group - Infantry]; var now = _tick * Dt; var air = y.Down > now; var (land, from) = air ? (y.Down, y.DownFrom) : (y.Land, y.From);
        return Block(y.Plan, y.Smoke, y.Seen, land - now, land - from, y.Salvos == int.MaxValue ? -1 : y.Salvos - y.Salvo + (air ? 1 : 0));
    }

    /// <summary>The player's guns: each fires so that its shell lands with the others. The next salvo is loaded while the last is in the air.</summary>
    private void Batteries()
    {
        var now = _tick * Dt; var f = _d.Fire; var atOnce = On(CheatKind.ArtilleryNow); foreach (var y in _batteries)
        {
            if (!y.Player) continue; var d = KindOf(y); var done = y.Firing && y.Salvo >= y.Salvos; if (done && now >= y.Down) { y.Firing = done = false; } var waiting = false; var slot = 0; var rounds = 0;
            for (var n = 0; n < y.Count; n++)
            {
                var t = _tubes[y.First + n]; ref var place = ref _places[y.First + n]; t.Cool = MathF.Max(0, t.Cool - Dt); if (f.Resupply > 0 && _w is null && t.Rounds < d.Rounds && (y.Supply[n] += Dt) >= f.Resupply) { y.Supply[n] = 0; t.Rounds++; place.Full = t.Rounds / (float)d.Rounds; }
                var crew = Crewed(t, out var gunner); t.Busy = y.Firing && crew >= 2; place.Busy = t.Busy ? 1 : 0; if (!t.Busy) continue; rounds += t.Rounds; if (done) continue; var stake = y.Stake[slot++ % y.Plan.Guns]; if (y.Fired[n]) continue;
                float dx = stake.X - t.X, dz = stake.Y - t.Z, far = MathF.Sqrt(dx * dx + dz * dz), flight = atOnce ? 0.5f : d.Arc * MathF.Sqrt(far); place.Yaw = t.Yaw = Turn(t.Yaw, MathF.Atan2(dx, dz), 0.8f * Dt); if (now + flight < y.Land || t.Cool > 0.1f) { waiting = true; continue; }
                y.Fired[n] = true; if (t.Rounds <= 0) continue; if (!y.Shot) { y.Shot = true; y.Seen = Watched(y.Plan.Mid.X, y.Plan.Mid.Y); } var loose = y.Smoke ? d.Settled * 0.5f : !y.Seen ? d.Blind : y.Watched > 0 ? d.Settled : d.First; var edge = _g.Half - 2; var x = Math.Clamp(stake.X + Bell(ref _dice) * loose, -edge, edge); var z = Math.Clamp(stake.Y + Bell(ref _dice) * loose, -edge, edge);
                t.Rounds--; t.Cool = d.Reload; place.Full = t.Rounds / (float)d.Rounds; var dir = Vector3.Normalize(new Vector3(dx, (y.Mortar ? 1.3f : 0.8f) * far, dz)); _h.Add(new Happening(HappeningKind.Shot, _dice.Unit(), _b[gunner].Id, -1, (ushort)(y.Mortar ? 4 : 3), t.X + dir.X, t.Z + dir.Z, 1.6f, dir, d.Calibre));
                Launch(y.Smoke ? SmokeShell : y.Mortar ? Mortar : Howitzer, x, z, MathF.Max(0.5f, MathF.Max(y.Land - now, flight * 0.9f) + _dice.Range(-0.5f, 0.5f) * f.Within), gunner, y.Smoke ? d.SmokeWall : 0);
            }
            if (!y.Firing || waiting || done) continue; if (slot == 0 || rounds == 0 && (f.Resupply <= 0 || _w is not null)) { y.Salvo = y.Salvos; if (!y.Shot) y.Down = now; else { y.Down = y.Land; y.DownFrom = y.From; } continue; }
            // Everybody has fired. The second salvo waits for what the lookout says of the first, if there is one; the others come as fast as the guns are loaded.
            if (!y.Shot) { y.Land = now + (atOnce ? 1 : d.Reload); Array.Clear(y.Fired); continue; } var told = y.Seen && !y.Smoke; if (told) y.Watched++; y.Salvo++; y.Down = y.Land; y.DownFrom = y.From; y.From = y.Land; if (y.Salvo >= y.Salvos) continue;
            y.Land += atOnce ? 1 : y.Smoke ? MathF.Max(_d.Smoke.Again, d.Reload) : told && y.Watched == 1 ? f.Answer + y.Plan.Flight : d.Reload; y.Shot = false; Array.Clear(y.Fired); Stakes(y.Plan, y.Smoke ? 0 : y.Salvo, y.Stake);
        }
    }

    private void Puff(in Flying f, float at)
    {
        var s = _d.Smoke; _h.Add(new Happening(HappeningKind.Smoke, at, -1, _b[f.By].Id, (ushort)Math.Clamp(s.Seconds, 1, 600), f.X, f.Z, 0.3f, default, f.At)); var now = _tick * Dt; var keep = 0; for (var i = 0; i < _cloudN; i++) if (_clouds[i].Until > now) _clouds[keep++] = _clouds[i]; _cloudN = keep;
        if (_cloudN < _clouds.Length) _clouds[_cloudN++] = new Cloud { X = f.X, Z = f.Z, R = f.At * 0.6f, From = now, Until = now + s.Seconds };
    }

    /// <summary>Whether too much smoke lies between two places.</summary>
    private bool Smoked(float ax, float az, float bx, float bz)
    {
        var now = _tick * Dt; var through = 0f; float dx = bx - ax, dz = bz - az, len = MathF.Sqrt(dx * dx + dz * dz); if (len < 0.5f) return false; dx /= len; dz /= len;
        for (var i = 0; i < _cloudN; i++)
        {
            ref var c = ref _clouds[i]; if (c.Until <= now) continue; var r = c.R * Math.Clamp((now - c.From) / MathF.Max(0.1f, _d.Smoke.Thickens), 0.2f, 1); float ox = c.X - ax, oz = c.Z - az, along = ox * dx + oz * dz, off = ox * dz - oz * dx; if (MathF.Abs(off) >= r) continue;
            var half = MathF.Sqrt(r * r - off * off); through += MathF.Max(0, MathF.Min(len, along + half) - MathF.Max(0, along - half)); if (through > _d.Smoke.SeeThrough) return true;
        }
        return false;
    }
}
