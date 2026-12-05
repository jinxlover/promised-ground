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
        if (best < 0) { Tell(NewsKind.Bad, "Every squad has an officer already", x, z); return; }
        var s = _squads[best]; var man = s.Leader >= s.First && s.Leader < s.First + s.Count && _b[s.Leader].Able && !_b[s.Leader].Broken ? s.Leader : -1;
        for (var i = s.First; i < s.First + s.Count && man < 0; i++) if (_b[i].Able && !_b[i].Broken) man = i;
        if (man < 0) return; s.Officer = man; s.OfficerId = _b[man].Id; Tell(NewsKind.Good, $"An officer leads squad {best + 1}", s.X, s.Z);
    }
    /// <summary>The distance at which this squad opens fire by itself.</summary>
    private float OpensFrom(Squad q) => HoldsFire(q) ? 12 : _d.Squads.FireFrom * (_d.Steady.Far + (_d.Steady.Near - _d.Steady.Far) * q.Sure);
    /// <summary>Times the ordinary spread of their rounds.</summary>
    private float Aims(Squad q) => 1 - Math.Clamp(_d.Steady.Aim, 0, 0.95f) * q.Sure;
    /// <summary>Where this squad's broken men run to. Any thread, reads only. In a war: away from the bugs it knows of (<see cref="Lives"/>), never home to the ship far away.</summary>
    private Vector2 RearOf(Squad q) => _w is null || q.FleeX == 0 && q.FleeZ == 0 ? new(q.RearX, q.RearZ) : new(q.FleeX, q.FleeZ);

    /// <summary>Where a squad falls back to in a war (T): the nearest depot, bank, trench or bunker of ours that lies away from the bugs it knows of, a little behind it (a bunker with room: into it); with none, the ship.
    /// Told again while falling back: one further. "Away" is worked out in <see cref="Lives"/>, never a fixed direction.</summary>
    private Vector2 BackTo(Squad q)
    {
        var w = _w!; var here = new Vector2(q.X, q.Z); var flee = new Vector2(q.FleeX - q.X, q.FleeZ - q.Z); var ship = new Vector2(w.Ship.X, w.Ship.Z); var u = flee.LengthSquared() > 1 ? Vector2.Normalize(flee) : Vector2.Distance(ship, here) > 1 ? Vector2.Normalize(ship - here) : Vector2.UnitX;
        var again = q.Order == Order.FallBack; var goal = new Vector2(q.GoX, q.GoZ); var past = again ? Vector2.Dot(goal - here, u) + 20 : 15; var best = ship; var bd = float.MaxValue; var behind = 40f;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does is not (Purpose.Depot or Purpose.Bank or Purpose.Headquarters or Purpose.Trench or Purpose.Bunker)) continue; var at = new Vector2(s.X, s.Z); var ahead = Vector2.Dot(at - here, u); if (ahead < past) continue;
            var bunker = KindOf(s).Does == Purpose.Bunker; if (bunker && PortsGassed(s)) continue; // never back into gas
            var d = Vector2.Distance(at, here); if (d < bd) { bd = d; best = at; behind = KindOf(s).Does switch { Purpose.Trench => 0, Purpose.Bunker => RoomFor(q, s) ? 0 : KindOf(s).HalfDeep + 2, _ => MathF.Max(KindOf(s).HalfDeep, 4) + 6 }; } // trench lines: in them (PostsFor finds the dug part); a bunker with room: into it (its very middle: BattleSim.War.Garrison.cs FallIn takes them in), a full one: close behind its wall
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
        for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able) continue; if (contact || b.Press >= _d.People.Pinned) b.Xp += gain; Rise(ref b); able++; levels += b.Level; }
        var lived = able == 0 || Levels == 0 ? 0 : Math.Clamp(levels / able / Levels, 0, 1);
        var led = HasOfficer(q); var reach = st.OfficerReach * st.OfficerReach;
        for (var k = 0; k < Infantry && !led; k++) { var o = _squads[k]; if (o == q || !HasOfficer(o)) continue; ref var s = ref _s[o.Officer]; if ((s.X - q.X) * (s.X - q.X) + (s.Z - q.Z) * (s.Z - q.Z) < reach) led = true; }
        q.Led = led; q.Sure = led ? lived + (1 - lived) * Math.Clamp(st.Officer, 0, 1) : lived;
        // Where to run: kept while anybody runs there, so it doesn't run away ahead of them, unless it lies no further from the bugs than they stand.
        float bx = 0, bz = 0; var n = 0; for (var m = 0; m < q.SeenN; m++) { ref var s = ref _s[q.Seen[m]]; if (!s.Alive) continue; bx += s.X; bz += s.Z; n++; }
        var running = false; for (var i = q.First; i < q.First + q.Count && !running; i++) running = _b[i].Able && _b[i].Broken;
        if (running && (q.FleeX != 0 || q.FleeZ != 0) && (n == 0 || Vector2.DistanceSquared(new(q.FleeX, q.FleeZ), new(bx / n, bz / n)) > Vector2.DistanceSquared(new(q.X, q.Z), new(bx / n, bz / n)) + 400)) return;
        var away = n > 0 ? new Vector2(q.X - bx / n, q.Z - bz / n) : new Vector2(_w.Ship.X - q.X, _w.Ship.Z - q.Z);
        if (away.Length() < 0.5f) away = new Vector2(_w.Ship.X - q.X, _w.Ship.Z - q.Z); var len = away.Length(); if (len < 0.5f) { q.FleeX = q.X; q.FleeZ = q.Z; return; }
        var far = n > 0 ? st.Flee : MathF.Min(st.Flee, len); var edge = _g.Half - 8; q.FleeX = Math.Clamp(q.X + away.X / len * far, -edge, edge); q.FleeZ = Math.Clamp(q.Z + away.Y / len * far, -edge, edge);
    }
}
