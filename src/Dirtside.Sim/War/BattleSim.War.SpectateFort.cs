using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.11 (v0311-spectate): the Spectate battle's fortress (data/spectate.json fort; Spectate*.cs): what a good player has standing in Age 4, whole from the first second.
// SceneFortLaid, once, before the first tick: every part by the rules' own ways (Place, WallPlaced, Lay, Finish), so a wall has its ditch, its step and its cribs, a gate its causeway, a Sky gun its crew. Then the squads, each told to its place.
// SceneFortKept, every fort.every seconds: what fell is cleared (labourers) and ordered again (Engineers) at its place once no bug is near, with the orders a player gives: the rules say what it takes and how long. A wall that is only breached is
// mended by the Engineers themselves (WallWants). One order at a look; nothing is kept but the list of places, made once. A crew that died to the last man is called again (Recrew).
// SceneSally: the Ox tanks drive out by the gates, hold, come back in to the repair depots, and go out again.
// What doesn't fit its ground is tried round its place and else left out; the battle goes on without it.
public sealed partial class BattleSim
{
    /// <summary>One place of the fortress. Item: its row in fort.parts; Kind: its row in war.json buildings; Number: the building that stands there or last stood there (0: none yet). Next: the tick it is looked at again for an order. Fell: the tick it was found fallen (0: it stands).</summary>
    private struct FortSpot { public int Item, Kind, Number; public Vector2 At; public float Yaw; public long Next, Fell; }

    private Vector2 FortAt(SpectateStage st, float across, float ahead) => st.Mid + st.Across * across + st.Ahead * ahead;

    /// <summary>Stage's part for the fortress, after the gun pits: all of it stands, and its men are on their way to their places. Walls first, then what stands across them, then the walls are laid round that, then the rest.</summary>
    private void SceneFortLaid(SpectateStage st)
    {
        var f = st.Plan.Fort; var n = 0; foreach (var i in f.Parts) n += i.At.Length; st.Fort = new FortSpot[n]; n = 0; float yawAhead = MathF.Atan2(st.Ahead.X, st.Ahead.Y), yawAcross = MathF.Atan2(st.Across.X, st.Across.Y);
        for (var i = 0; i < f.Parts.Length; i++) foreach (var at in f.Parts[i].At)
        {
            var part = f.Parts[i]; var kind = BuildingKind(part.Build); if (kind >= 0 && (_d.Buildings[kind].Whose != Side.Humans || Lined(_d.Buildings[kind]) != part.Long > 0)) kind = -1; // a name the game doesn't know, or a line with no length: left out
            st.Fort[n++] = new FortSpot { Item = i, Kind = kind, At = FortAt(st, at[0], at[1]), Yaw = (part.Long > 0 ? yawAcross : yawAhead) + part.Turn * MathF.PI / 180 };
        }
        for (var pass = 0; pass < 4; pass++) for (var k = 0; k < st.Fort.Length; k++)
        {
            ref var s = ref st.Fort[k]; if (s.Kind < 0) continue; var d = _d.Buildings[s.Kind]; var wall = d.Does == Purpose.Wall; var turn = wall ? 0 : d.OnWall > 0 ? 1 : 3;
            if (wall && pass == 2) { if (Find(s.Number) is { } w) { w.Built = 1; Lay(w); Finish(w); w.Why = ""; } continue; } if (turn != pass) continue; FortPuts(st, ref s, d, f.Parts[s.Item].Long);
        }
        if (Book is { } bk) { bk.PieceHash(_g.Half); FormPieces(bk); bk.PieceHash(_g.Half); } // the cribs, wire, traps and mines are there in the first picture
        for (var k = 0; k < st.Fort.Length; k++) if (st.Fort[k].Number > 0) FortManned(st, st.Fort[k], f.Parts[st.Fort[k].Item]);
        var t = f.Teams; Row(Trade.Engineers, t.Engineers, _d.Crews.Engineers, 0); Row(Trade.Medics, t.Medics, MenOf(Made.MedicTeam), 8);
        for (var j = 0; j < t.Labourers; j++) { var at = FortAt(st, (j % 8 - 3.5f) * 3, -t.Back - 20 - j / 8 * 3); if (SceneOpen(at, 60)) RaiseHandAt(Trade.Workers, at.X, at.Y); }
        FortFills(st, 1);
        void Row(Trade trade, int many, int men, float back) { for (var j = 0; j < many; j++) { var at = FortAt(st, (j - (many - 1) / 2f) * t.Gap, -t.Back - back); if (SceneOpen(at, 60)) RaiseSquad(trade, men, at.X, at.Y); } }
    }

    /// <summary>One part is put down finished (a wall: its line only, so that gates and towers find it). Its spot moves with it where the ground made it stand aside.</summary>
    private void FortPuts(SpectateStage st, ref FortSpot s, BattleData.BuildingData d, float length)
    {
        var f = st.Plan.Fort; if (length > 0)
        {
            if (d.Does != Purpose.Wall && !FortFits(st, ref s, d, length)) return; var line = Place(s.Kind, s.At.X, s.At.Y, s.Yaw, 0); if (line is null) return; s.Number = line.Number; line.Long = length; line.Why = ""; Pieces(line); WallPlaced(line);
            if (d.Does == Purpose.Wall) { line.Out = Vector2.Dot(WallOut(line), st.Ahead) >= 0 ? line.Out : (sbyte)-line.Out; return; } /* its ditch towards the bugs */ line.Built = 1; Lay(line); Finish(line); return;
        }
        if (d.OnWall > 0 && WallUnder(s.At.X, s.At.Y, MathF.Max(0.5f, Gt.Snap), out var t, out _) is { } host) { s.At = LinePoint(host, t, 0); s.Yaw = host.Yaw + host.Out * MathF.PI / 2; } else if (d.OnWall >= 2 || !FortFits(st, ref s, d, 0)) return;
        var b = Place(s.Kind, s.At.X, s.At.Y, s.Yaw, 0); if (b is null) return; s.Number = b.Number; WallPlaced(b); Finish(b); b.Why = "";
        if ((uint)b.Post < (uint)_posts.Length) _posts[b.Post].Rounds = d.Does == Purpose.SkyGun ? _d.SkyGun.Rounds : _d.GunNest.Rounds;
    }

    /// <summary>The spot, or the first one round it (fort.tries of them, fort.nudge metres further and further off) with ground that will do and nothing on it. A line is tried towards the bugs and back. False: none.</summary>
    private bool FortFits(SpectateStage st, ref FortSpot s, BattleData.BuildingData d, float length)
    {
        var f = st.Plan.Fort; for (var n = 0; n < f.Tries; n++)
        {
            Vector2 at; if (length > 0) at = s.At + st.Ahead * ((n + 1) / 2 * f.Nudge * (n % 2 == 0 ? 1 : -1)); else { var a = n * 2.39996f; at = s.At + new Vector2(MathF.Sin(a), MathF.Cos(a)) * (f.Nudge * MathF.Sqrt(n)); }
            if (!Fits(at, s.Yaw)) continue; s.At = at; return true;
        }
        return false;
        bool Fits(Vector2 at, float yaw)
        {
            if (length > 0) { var way = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)); for (var m = -length / 2; m <= length / 2; m += 4) if (!SceneOpen(at + way * m, 60)) return false; return true; }
            if (!SceneOpen(at, 60) || !_g.Fits(Box(d, at.X, at.Y, yaw), _d.Builders.Steep, out _)) return false;
            foreach (var o in _w!.Buildings) { if (o.Ruin && !o.Lies) continue; var k = KindOf(o); if (Lined(k) || k.Does == Purpose.Pile) continue; var r = MathF.Max(k.HalfWide, k.HalfDeep) + MathF.Max(d.HalfWide, d.HalfDeep) + 1.5f; if ((o.X - at.X) * (o.X - at.X) + (o.Z - at.Y) * (o.Z - at.Y) < r * r) return false; }
            return true;
        }
    }

    /// <summary>The squads of one part: posts as the trenches have (Post), so Replace keeps them manned. Along a wall on its step, clear of its gates; in a tower or bunker the one squad goes in.</summary>
    private void FortManned(SpectateStage st, in FortSpot s, SpectatePlan.FortItem part)
    {
        if (part.Squads <= 0 || Find(s.Number) is not { } b) return; var d = KindOf(b); var holds = d.Does == Purpose.Bunker; if (!holds && b.Long <= 0) return; var kits = FortKits(part.Kits); var many = holds ? 1 : part.Squads; var n = 0;
        for (var j = 0; j < many; j++)
        {
            Vector2 at, from; if (holds) { at = new(b.X, b.Z); from = at - new Vector2(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw)) * (d.HalfDeep + 4); }
            else { var t = (j + 0.5f) * b.Long / many; var wall = d.Does == Purpose.Wall; if (wall) t = StepClear(b, t); at = wall ? WallStep(b, t) : LinePoint(b, t, 0); from = wall ? LinePoint(b, t, -b.Out * MathF.Max(2, st.Plan.Fort.Step)) : at; }
            var k = RaiseSquad(Trade.Soldiers, _d.Squads.Size, from.X, from.Y); if (k >= 0) { if (kits.Length > 0) SceneKit(_squads[k], kits[n++ % kits.Length]); Say(new Told(OrderKind.Move, k, at.X, at.Y, What: holds ? 2 : 0)); } Post(st, at, k, b.Number);
        }
    }

    /// <summary>The kits' rows by their names; those the game doesn't know, or our side hasn't learnt, are left out.</summary>
    private int[] FortKits(string[] names) => [.. names.Select(n => Array.FindIndex(_d.Kits, k => k.Name == n)).Where(k => k is >= 0 and < 16 && Unlocked(_d.Kits[k].Needs))];
    private void SceneKit(Squad q, int kit) { if (KitWhyNot(q, kit) == "") Fit(q, kit); }

    // ---- Kept up

    /// <summary>The stores of the fortress, once one holds less than this share of its room of something (1: whatever it holds), as the ship's are.</summary>
    private void FortFills(SpectateStage st, float under)
    {
        for (var k = 0; k < st.Fort.Length; k++)
        {
            if (st.Fort[k].Number <= 0 || Find(st.Fort[k].Number) is not { Stands: true } s || KindOf(s).Does is not (Purpose.Magazine or Purpose.Depot or Purpose.RepairDepot)) continue;
            for (var good = Good.Cartridges; good <= Good.Stone; good++) if (good is not (Good.Howitzer or Good.Mortar) && RoomFor(s, good) is var room and > 0 && s.Has[(int)good] <= (s.Has[(int)good] + room) * under) { s.Has[(int)good] += room; s.Version++; }
        }
    }

    /// <summary>Every fort.every seconds: one part that fell is cleared or ordered again. Not while bugs are near: those who build would only die.</summary>
    private void SceneFortKept(SpectateStage st)
    {
        SceneBreach(st); SceneOut(st); var f = st.Plan.Fort; var wait = Ticks(f.Wait); var told = false;
        for (var n = 0; n < st.Fort.Length; n++)
        {
            var k = (st.FortLook + n) % st.Fort.Length; ref var s = ref st.Fort[k]; if (s.Kind < 0) continue; var b = s.Number > 0 ? Find(s.Number) : null;
            if (b is { Ruin: false }) { s.Fell = 0; if (b.Stands && (uint)b.Post < (uint)_posts.Length && _tick >= s.Next && _posts[b.Post] is { Missing: false, Owed: false, Coming: false } && Standing(_squads[FirstPostSquad + b.Post]) == 0) { s.Next = _tick + wait; Say(new Told(OrderKind.Recrew, b.Number)); } continue; }
            if (s.Number > 0 && s.Fell == 0) { s.Fell = _tick; s.Next = _tick + wait; } if (told || !f.Parts[s.Item].Keep || CountNear(s.At.X, s.At.Y, f.Calm, Side.Bugs) > 0) continue;
            if (b is { Ruin: true, Lies: true }) { if (ShadowOf(b) is var w and >= 0 && !_w!.Wrecks[w].Doomed) { Say(new Told(OrderKind.Deconstruct, b.Number, b.X, b.Z, b.X, b.Z)); told = true; st.FortLook = k + 1; } continue; } // its ruin first
            if (_tick < s.Next) continue; s.Next = _tick + wait; told = true; st.FortLook = k + 1; FortAgain(st, ref s, f.Parts[s.Item]);
        }
    }

    /// <summary>A breach comes before everything else that wants mending: with no bugs at it the nearest two teams of Engineers are told to close it, as a player would (left to themselves they dig and lay what lies before the wall first).</summary>
    private void SceneBreach(SpectateStage st)
    {
        var back = 0; for (var k = 0; k < Infantry; k++) if (_squads[k] is { Trade: Trade.Engineers, Used: > 0, Able: > 0, Site: < 0, Order: Order.Hold, Carried: false } idle && Vector2.Dot(new Vector2(idle.X, idle.Z) - st.Mid, st.Ahead) < -st.Plan.GoesOn.Out && back++ > 0) { var to = FortAt(st, (k % 5 - 2) * st.Plan.Fort.Teams.Gap * 0.6f, -st.Plan.Fort.Teams.Back); Say(new Told(OrderKind.Move, k, to.X, to.Y)); break; } // of those with nothing to do at the ship all but one come up
        var bk = _def; if (bk is null) return; foreach (var f in st.Fort)
        {
            if (f.Kind < 0 || f.Number <= 0 || _d.Buildings[f.Kind].Does != Purpose.Wall || Find(f.Number) is not { Stands: true } s || bk.Owner[s.Slot] != s.Number || !Breached(s)) continue; var hole = -1;
            for (var p = bk.First[s.Slot]; p < bk.First[s.Slot] + bk.Count[s.Slot] && hole < 0; p++) if (bk.State[p] is not (DefenceBook.Unlaid or DefenceBook.Gap) && !Standing(bk, p) && CountNear(bk.X[p], bk.Z[p], st.Plan.Fort.Breach, Side.Bugs) == 0) hole = p; if (hole < 0) continue;
            var on = 0; var best = -1; var bd = float.MaxValue; for (var k = 0; k < Infantry; k++)
            {
                var q = _squads[k]; if (q.Trade != Trade.Engineers || q.Used == 0 || q.Able == 0 || q.Carried) continue; if (q.Site == s.Number) { on++; continue; } var d = Dist(q.X, q.Z, bk.X[hole], bk.Z[hole]); if (d < bd) { bd = d; best = k; }
            }
            if (on < 2 && best >= 0) { Say(new Told(OrderKind.Mend, best, bk.X[hole], bk.Z[hole], What: s.Number)); return; }
        }
    }

    /// <summary>Engineers on their way to work before the wall who stand behind it, held up by the men on its step: led through the nearest gate, as a player would. One team at a look, each again after fort.wait seconds at the soonest; not through a gate with bugs at it.</summary>
    private void SceneOut(SpectateStage st)
    {
        var gates = st.Plan.Tanks.OxAt; var p = st.Plan.Advance; if (gates.Length == 0) return; if (st.TeamDue.Length == 0) st.TeamDue = new long[Infantry]; for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (_tick < st.TeamDue[k] || q.Trade != Trade.Engineers || q.Used == 0 || q.Able == 0 || q.Hand != 0 || q.Order != Order.Reinforce || Site(q) is not { } s) continue; var at = new Vector2(q.X, q.Z) - st.Mid; float ahead = Vector2.Dot(at, st.Ahead), across = Vector2.Dot(at, st.Across);
            if (ahead is > 0 or < -9 || Vector2.Dot(new Vector2(s.X, s.Z) - st.Mid, st.Ahead) < 8) continue; var gate = gates[0][0]; foreach (var g in gates) if (MathF.Abs(g[0] - across) < MathF.Abs(gate - across)) gate = g[0]; var mid = FortAt(st, gate, 0); if (CountNear(mid.X, mid.Y, p.Clear, Side.Bugs) > 0) continue;
            st.TeamDue[k] = _tick + Ticks(st.Plan.Fort.Wait); var inside = FortAt(st, gate, -p.Gate); var outside = FortAt(st, gate, p.Gate); Say(new Told(OrderKind.Move, k, inside.X, inside.Y)); Say(new Told(OrderKind.Move, k, outside.X, outside.Y, Then: true)); Say(new Told(OrderKind.Mend, k, s.X, s.Z, What: s.Number, Then: true)); return;
        }
    }

    /// <summary>A fallen part is ordered at its place, or beside it where its place won't do now. The posts of the one that fell are the new one's.</summary>
    private void FortAgain(SpectateStage st, ref FortSpot s, SpectatePlan.FortItem part)
    {
        var f = st.Plan.Fort; var d = _d.Buildings[s.Kind]; var way = new Vector2(MathF.Sin(s.Yaw), MathF.Cos(s.Yaw)); for (var n = 0; n < Math.Min(f.Tries, d.OnWall > 0 || d.Does == Purpose.Wall ? 1 : 8); n++)
        {
            var a = n * 2.39996f; var at = part.Long > 0 ? s.At + st.Ahead * ((n + 1) / 2 * f.Nudge * (n % 2 == 0 ? 1 : -1)) : s.At + new Vector2(MathF.Sin(a), MathF.Cos(a)) * (f.Nudge * MathF.Sqrt(n)); var half = way * (part.Long / 2);
            var o = part.Long > 0 ? new Told(OrderKind.Build, -1, at.X - half.X, at.Y - half.Y, at.X + half.X, at.Y + half.Y, What: s.Kind) : new Told(OrderKind.Build, -1, at.X, at.Y, at.X + way.X * 10, at.Y + way.Y * 10, What: s.Kind);
            if (!CanBuild(o).Can) continue; var number = _w!.NextNumber; Say(o); if (_w.NextNumber == number) continue; var was = s.Number; s.Number = number; s.Fell = 0;
            for (var p = 0; p < st.Posts; p++) if (st.PostLine[p] == was) st.PostLine[p] = number; foreach (var g in _w.Buildings) if (g.GateAt == was && was > 0) g.GateAt = number; return; // its gates stand on the new wall
        }
    }

    // ---- The Ox tanks' way out and in

    /// <summary>Where the i-th Ox stands behind the wall, or is when it has driven out.</summary>
    private Vector2 OxPlace(SpectateStage st, int i, bool sally)
    {
        var t = st.Plan.Tanks; if (t.OxAt.Length == 0) return FortAt(st, (i - (t.Ox - 1) / 2f) * t.Gap, sally ? st.SallyFar : -t.OxBack); var a = t.OxAt[i % t.OxAt.Length]; return sally ? FortAt(st, a[2], st.SallyFar) : FortAt(st, a[0], -a[1]);
    }

    /// <summary>Once a second: when its time has come the next half of a sally begins, all of them out or all of them home. They go through their gate in file, the one nearest to it first, advance.file seconds apart: two at once would wedge each other in it.
    /// Nobody is sent through a gate with bugs at it (it stays shut for them). One that isn't there yet and stands still is told its way again after twice as long.</summary>
    private void SceneSally(SpectateStage st, float now)
    {
        var p = st.Plan.Advance; var at = st.Plan.Tanks.OxAt; if (st.OxDue.Length == 0) st.OxDue = new float[Math.Max(1, st.Plan.Tanks.Ox)]; if (now < p.At) return;
        if (now >= st.NextSally)
        {
            st.Advanced = !st.Advanced; if (st.Advanced) st.SallyFar = p.Outs[st.Sally++ % p.Outs.Length]; st.NextSally = now + (st.Advanced ? p.Stay : p.In);
            for (var j = 0; j < st.OxDue.Length; j++) { var before = 0; if (at.Length > 0) for (var k = 0; k < at.Length; k++) if (at[k][0] == at[j % at.Length][0] && (st.Advanced ? at[k][1] < at[j % at.Length][1] : at[k][1] > at[j % at.Length][1])) before++; st.OxDue[j] = now + before * p.File; }
        }
        var listed = false; for (var j = 0; j < st.OxDue.Length; j++)
        {
            if (now < st.OxDue[j]) continue; if (!listed) { SceneTankList(st); listed = true; } if (j >= st.Ox.Count) continue; var q = _squads[st.Ox[j]]; if ((uint)q.Truck >= (uint)_b.Length) continue; ref readonly var b = ref _b[q.Truck]; var to = OxPlace(st, j, st.Advanced);
            if (!b.Able || b.VX * b.VX + b.VZ * b.VZ > 0.25f || Dist(b.X, b.Z, to.X, to.Y) < p.There) { st.OxDue[j] = now + 1; continue; } // on its way, or there
            if (at.Length == 0) { st.OxDue[j] = now + p.File * 2; Say(new Told(OrderKind.Move, q.I, to.X, to.Y)); continue; }
            var gate = at[j % at.Length][0]; var place = new Vector2(b.X, b.Z) - st.Mid; float across = Vector2.Dot(place, st.Across), ahead = Vector2.Dot(place, st.Ahead); var outside = ahead > 0; var then = false; st.OxDue[j] = now + 1;
            if (outside != st.Advanced) { if (CountNear(FortAt(st, gate, 0).X, FortAt(st, gate, 0).Y, p.Clear, Side.Bugs) > 0) continue; } // through the gate, then: not now
            st.OxDue[j] = now + p.File * 2; var by = outside ? p.Gate : -p.Gate; if (MathF.Abs(ahead) < p.Gate * 0.7f && MathF.Abs(across - gate) > 2) Goes(across, by); // it stands against the wall: off it first
            if (outside != st.Advanced) { if (MathF.Abs(across - gate) > 2) Goes(gate, by); Goes(gate, -by); } Say(new Told(OrderKind.Move, q.I, to.X, to.Y, Then: then)); // straight through its gate, then to its place
            void Goes(float x, float y) { var v = FortAt(st, x, y); Say(new Told(OrderKind.Move, q.I, v.X, v.Y, Then: then)); then = true; }
        }
    }

    /// <summary>Where new squads come from: our muster hall in the fortress while it stands, else the ship.</summary>
    private Structure SceneHall()
    {
        foreach (var s in _w!.Buildings) if (s.Side == Side.Humans && s.Stands && !s.Doomed && KindOf(s).Does == Purpose.Muster) return s; return _w.Ship;
    }
}
