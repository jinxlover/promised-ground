using System.Numerics;

namespace Dirtside.Sim.Battle;

// Green soldiers fire early, far and badly; veterans, and squads with an officer in them or near, let the bugs come closer and hit more. One number for both: how seasoned a squad is.
// TRACK "hands" OWNS THIS FILE. Experience: bugs the squad has brought down (counted where a round kills, BattleSim.Fight.cs), worked out in the squad's own thinking.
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
    private float OpensFrom(Squad q) => q.HoldFire ? 12 : _d.Squads.FireFrom * (_d.Steady.Far + (_d.Steady.Near - _d.Steady.Far) * q.Sure);
    /// <summary>Times the ordinary spread of their rounds.</summary>
    private float Aims(Squad q) => 1 - Math.Clamp(_d.Steady.Aim, 0, 0.95f) * q.Sure;
    /// <summary>Where this squad's broken men run to. Any thread, reads only. In a war: away from the bugs it knows of (<see cref="Lives"/>), never home to the ship far away.</summary>
    private Vector2 RearOf(Squad q) => _w is null || q.FleeX == 0 && q.FleeZ == 0 ? new(q.RearX, q.RearZ) : new(q.FleeX, q.FleeZ);

    /// <summary>His officer is alive and still the same man. Reads only what doesn't change while groups think.</summary>
    private bool HasOfficer(Squad q) => q.Officer >= 0 && _b[q.Officer].Id == q.OfficerId && _s[q.Officer].Alive && !_s[q.Officer].Down && !_s[q.Officer].Gone;

    /// <summary>Called in the squad's own thinking (every 5 ticks, after it has counted itself; many threads, writes only the squad): experience, officers near, and where broken men would run.</summary>
    private void Lives(Squad q)
    {
        if (_w is null) return; var st = _d.Steady; var lived = Math.Clamp(q.Kills / (float)Math.Max(1, st.Kills), 0, 1);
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
