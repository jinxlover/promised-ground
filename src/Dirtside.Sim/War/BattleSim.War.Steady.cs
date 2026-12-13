using System.Numerics;

namespace Dirtside.Sim.Battle;

// Green soldiers fire early, far and badly; veterans, and squads with an officer in them or near, let the bugs come closer and hit more. One number for both: how seasoned a squad is.
// TRACK "hands" OWNS THIS FILE (Build 3: kit-vet). Experience is each man's (Body.Xp, Level: veterancy, war.json veterancy), earned only in battle: contact here, kills and wounds in
// BattleSim.Fight.cs. The squad is as seasoned as its able men's mean level (BattleSim.War.Kit.cs Rise). Nothing bought raises it.
// Officers: one of the squad's men, made at the ship (Commission) or landed with it (war.json steady.landed). He is lost when he dies. The armed truck's crew is a squad too, so it opens fire by the same rule.
public sealed partial class BattleSim
{
    /// <summary>0 green .. 1 veterans: what they have lived through, and who leads them. Worked out in <see cref="Lives"/>.</summary>
    private float Seasoned(Squad q) => q.Sure;
    /// <summary>An officer is with them, or near enough.</summary>
    private bool Officered(Squad q) => q.Led;
    /// <summary>The ship has sent out an officer: he takes over the nearest squad of soldiers that has none. One thread.</summary>
    /// <summary>A squad of soldiers that stands and has no officer: then an officer can be made.</summary>
    private bool OfficerWanted() { for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Able > 0 && q.Trade == Trade.Soldiers && !(q.Spare && q.Used == 0) && !HasOfficer(q)) return true; } return false; }
    private void Commission(float x, float z)
    {
        var best = -1; var bd = float.MaxValue;
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Able == 0 || q.Trade != Trade.Soldiers || q.Spare && q.Used == 0 || HasOfficer(q)) continue; var d = (q.X - x) * (q.X - x) + (q.Z - z) * (q.Z - z); if (d < bd) { bd = d; best = k; } }
        if (best < 0) { Lost(); return; }
        var s = _squads[best]; var man = s.Leader >= s.First && s.Leader < s.First + s.Count && _b[s.Leader].Able && !_b[s.Leader].Broken ? s.Leader : -1;
        for (var i = s.First; i < s.First + s.Count && man < 0; i++) if (_b[i].Able && !_b[i].Broken) man = i;
        if (man < 0) return; s.Officer = man; s.OfficerId = _b[man].Id;
    }
    /// <summary>The distance at which this squad opens fire by itself.</summary>
    private float OpensFrom(Squad q) => HoldsFire(q) ? _d.Intent.QuietRange : _d.Squads.FireFrom * (_d.Steady.Far + (_d.Steady.Near - _d.Steady.Far) * q.Sure);
    /// <summary>Times the ordinary spread of their rounds.</summary>
    private float Aims(Squad q) => 1 - Math.Clamp(_d.Steady.Aim, 0, 0.95f) * q.Sure;
    /// <summary>Where this squad's broken men run to. Any thread, reads only. In a war: away from the bugs it knows of (<see cref="Lives"/>), never home to the ship far away.</summary>
    private Vector2 RearOf(Squad q) => _w is null || q.FleeX == 0 && q.FleeZ == 0 ? new(q.RearX, q.RearZ) : new(q.FleeX, q.FleeZ);
    /// <summary>v0.3.1 (plan 05 M-f): where its broken men run: its rally point (cover, worked out once a second while any of them runs), else away (<see cref="RearOf"/>). Any thread.</summary>
    private Vector2 RallyOf(Squad q) => _w is not null && float.IsFinite(q.RallyX) && float.IsFinite(q.RallyZ) ? new(q.RallyX, q.RallyZ) : RearOf(q);

    /// <summary>v0.3.1 (plan 05 M-f): once a second, one thread: each squad on foot with a man running gets a rally point: <see cref="BackTo"/> (cover away from the bugs, its way clear).</summary>
    private void Rallies()
    {
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Able + Standing(q) == 0) continue; if (q.Routed && (q.RoutLeg is 1 or 2 || q.Forced && float.IsFinite(q.RallyX))) continue; /* v0.3.9 (v039-chain): routed, they run where StepChain sent them */ var running = false; for (var i = q.First; i < q.First + q.Count && !running; i++) running = _b[i].Alive && !_b[i].Down && _b[i].Broken;
            if (!running) { q.RallyX = q.RallyZ = float.NaN; q.RallyClear = false; continue; }
            if (q.RallyClear && float.IsFinite(q.RallyX) && float.IsFinite(q.RallyZ) && RallyHolds(q, new Vector2(q.X, q.Z), new Vector2(q.RallyX, q.RallyZ))) continue; // kept while it holds, so it never moves on ahead of the men running there
            var to = BackTo(q, out var clear); q.RallyX = to.X; q.RallyZ = to.Y; q.RallyClear = clear;
        }
    }

    /// <summary>A rally point chosen before still serves: out of gas and danger, and the way there from here passes no bug the squad sees (selfCare.backClear).</summary>
    private bool RallyHolds(Squad q, Vector2 here, Vector2 at) => !InGas(at.X, at.Y) && !InDanger(at.X, at.Y) && WayClear(q, here, at);

    /// <summary>v0.3.1 (plan 05 H7): the way away from the bugs a squad sees, from a place: the thinnest of 8 bearings (each bug weighted 1 / (d + 5)), nearest the ship's bearing on a tie;
    /// none seen: towards the ship. A unit vector. Any thread, reads only.</summary>
    private Vector2 ThinnestAway(Squad q, Vector2 from)
    {
        var w = _w!; var home = new Vector2(w.Ship.X, w.Ship.Z) - from; Span<float> bins = stackalloc float[8]; var n = 0;
        for (var m = 0; m < q.SeenN; m++) { ref var s = ref _s[q.Seen[m]]; if (!s.Alive) continue; n++; var a = MathF.Atan2(s.X - from.X, s.Z - from.Y); bins[((int)MathF.Floor(a / (MathF.PI / 4) + 0.5f) % 8 + 8) % 8] += 1 / (q.SeenAt[m] + 5); }
        if (n == 0) return home.LengthSquared() > 1 ? Vector2.Normalize(home) : Vector2.UnitX;
        var heading = MathF.Atan2(home.X, home.Y); var best = 0; var bw = float.MaxValue; var bt = float.MaxValue;
        for (var j = 0; j < 8; j++) { var turn = MathF.Abs(Angle(heading, j * MathF.PI / 4)); if (bins[j] < bw - 1e-5f || MathF.Abs(bins[j] - bw) <= 1e-5f && turn < bt) { bw = bins[j]; bt = turn; best = j; } }
        return new Vector2(MathF.Sin(best * MathF.PI / 4), MathF.Cos(best * MathF.PI / 4));
    }

    /// <summary>Where a squad falls back to in a war (O): the nearest depot, bank, trench or bunker of ours that lies away from the bugs it knows of, a little behind it (a bunker with room: into it); with none, the ship.
    /// Told again while falling back: one further. "Away" is worked out in <see cref="Lives"/>, never a fixed direction.</summary>
    private Vector2 BackTo(Squad q) => BackTo(q, out _, told: true); // v0.3.2 (v032-field review): an order (O, its own fall back): told again at the flag, one further
    /// <summary>As above; v0.3.1 (plan 05 H7): never a place in gas or a danger, nor one with bugs the squad sees within selfCare.backClear of the straight way there. clear: the place passed
    /// that test (false: nothing did, and it is the ship).</summary>
    private Vector2 BackTo(Squad q, out bool clear, bool told = false)
    {
        var w = _w!; var here = new Vector2(q.X, q.Z); var flee = new Vector2(q.FleeX - q.X, q.FleeZ - q.Z); var ship = new Vector2(w.Ship.X, w.Ship.Z); var u = flee.LengthSquared() > 1 ? Vector2.Normalize(flee) : Vector2.Distance(ship, here) > 1 ? Vector2.Normalize(ship - here) : Vector2.UnitX;
        return BackTo(q, here, u, out clear, told);
    }
    /// <summary>As above, from a place of its own (here) and a way of its own (u, a unit vector away from the bugs): a gun crew's rally from its gun (FootCrews.cs CrewRally). told: an order
    /// to fall back (not a rally): only then does a squad already falling back to the flag go one further.</summary>
    private Vector2 BackTo(Squad q, Vector2 here, Vector2 u, out bool clear, bool told = false)
    {
        var w = _w!; clear = false; var ship = new Vector2(w.Ship.X, w.Ship.Z);
        if (FlagSpot(q, here, u, told, out var flag)) { clear = true; return flag; } // v0.3.2 (v032-field, G15): the fall-back flag first, while it is safe (BattleSim.War.FallFlag.cs)
        var glue = false; for (var n = 0; n < q.SeenN && !glue; n++) glue = _s[q.Seen[n]].Alive && _s[q.Seen[n]].Kind == CenserKind; var roof = glue ? Math.Clamp(_d.Commands.RoofBonus, 0, 0.9f) : 0; // v0.3.1 (plan 05 L8): a roof counts when Glue bugs are seen
        var again = q.Order == Order.FallBack; var goal = new Vector2(q.GoX, q.GoZ); var past = again ? Vector2.Dot(goal - here, u) + 20 : 15; var best = ship; var bd = float.MaxValue; var behind = 40f;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does is not (Purpose.Depot or Purpose.Bank or Purpose.Headquarters or Purpose.Trench or Purpose.Bunker or Purpose.Wall)) continue; var at = FallAt(s); /* v0.3.4 (v034-walls): onto a wall's fire step */ var ahead = Vector2.Dot(at - here, u); if (ahead < past) continue;
            var bunker = KindOf(s).Does == Purpose.Bunker; if (bunker && PortsGassed(s)) continue; // never back into gas
            var d = Vector2.Distance(at, here) * (bunker ? 1 - roof : 1); if (d >= bd) continue; if (InGas(at.X, at.Y) || InDanger(at.X, at.Y) || !WayClear(q, here, at)) continue; // v0.3.1 (H7): nor through the bugs, into gas or a shell
            clear = true; { bd = d; best = at; behind = KindOf(s).Does switch { Purpose.Trench or Purpose.Wall => 0, Purpose.Bunker => RoomFor(q, s) ? 0 : KindOf(s).HalfDeep + 2, _ => MathF.Max(KindOf(s).HalfDeep, 4) + 6 }; } // trench lines: in them (PostsFor finds the dug part); a bunker with room: into it (its very middle: BattleSim.War.Garrison.cs FallIn takes them in), a full one: close behind its wall
        }
        return best + u * behind;
    }

    /// <summary>His officer is alive and still the same man. Reads only what doesn't change while groups think.</summary>
    private bool HasOfficer(Squad q) => q.Officer >= 0 && _b[q.Officer].Id == q.OfficerId && _s[q.Officer].Alive && !_s[q.Officer].Down && !_s[q.Officer].Gone;

    /// <summary>Called in the squad's own thinking (every 5 ticks, after it has counted itself; many threads, writes only the squad and its men): experience, officers near, and where broken men would run.
    /// In contact (bugs within its opening range, or it has just opened fire), or pinned himself, each able man lives through veterancy.contact a second; broken men too, they are in the battle.</summary>
    private void Lives(Squad q)
    {
        if (_w is null) return; var st = _d.Steady; var contact = q.Opened == _tick || q.Near + q.Inside > 0; var gain = _d.Veterancy.Contact * 5 * Dt; float levels = 0; var able = 0;
        for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able) continue; if (contact || b.Press >= _d.People.Pinned) b.Xp += gain; Rise(ref b); Ranked(ref b, contact || b.Press >= _d.People.Pinned); /* v0.3.9 (v039-temper) */ able++; levels += b.Level; }
        var lived = able == 0 || Levels == 0 ? 0 : Math.Clamp(levels / able / Levels, 0, 1);
        var led = HasOfficer(q); var reach = st.OfficerReach * st.OfficerReach;
        for (var k = 0; k < Infantry && !led; k++) { var o = _squads[k]; if (o == q || !HasOfficer(o)) continue; ref var s = ref _s[o.Officer]; if ((s.X - q.X) * (s.X - q.X) + (s.Z - q.Z) * (s.Z - q.Z) < reach) led = true; }
        q.Led = led; q.Sure = led ? lived + (1 - lived) * Math.Clamp(st.Officer, 0, 1) : lived;
        // Where to run: kept while anybody runs there, so it doesn't run away ahead of them, unless it lies no further from the bugs than they stand.
        float bx = 0, bz = 0; var n = 0; for (var m = 0; m < q.SeenN; m++) { ref var s = ref _s[q.Seen[m]]; if (!s.Alive) continue; bx += s.X; bz += s.Z; n++; }
        var running = false; for (var i = q.First; i < q.First + q.Count && !running; i++) running = _b[i].Able && _b[i].Broken;
        if (running && (q.FleeX != 0 || q.FleeZ != 0) && (n == 0 || Vector2.DistanceSquared(new(q.FleeX, q.FleeZ), new(bx / n, bz / n)) > Vector2.DistanceSquared(new(q.X, q.Z), new(bx / n, bz / n)) + 400)) return;
        // v0.3.1 (plan 05 H7): bugs on two sides don't cancel out: away is the thinnest of 8 bearings (the bugs weighted 1 / (d + 5)), nearest the ship's bearing on a tie.
        var away = new Vector2(_w.Ship.X - q.X, _w.Ship.Z - q.Z);
        if (n > 0) away = ThinnestAway(q, new Vector2(q.X, q.Z)) * 10;
        if (away.Length() < 0.5f) away = new Vector2(_w.Ship.X - q.X, _w.Ship.Z - q.Z); var len = away.Length(); if (len < 0.5f) { q.FleeX = q.X; q.FleeZ = q.Z; return; }
        var far = n > 0 ? st.Flee : MathF.Min(st.Flee, len); var edge = _g.Half - 8; q.FleeX = Math.Clamp(q.X + away.X / len * far, -edge, edge); q.FleeZ = Math.Clamp(q.Z + away.Y / len * far, -edge, edge);
    }
}
