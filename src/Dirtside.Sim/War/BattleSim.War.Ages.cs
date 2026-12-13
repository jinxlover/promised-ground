using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.3 (v033-ages, H02): the colony's ages. Four ages; three costly research steps at the ship (war.json makes age_2..age_4, each with a "wing": the building that comes down) open
// ages 2 to 4, and every research row of an age needs its step. When a step is paid its landing spot is chosen and kept (WarState.AgeStage 1: the window draws its ghost, nothing may be
// built there); when it is learnt the section falls from orbit on its own engines (AgeStage 2, war.json ages.fall seconds), our men step out of its ring, and when it touches down it
// crushes what is under it (ours too), burns the ground round it grey and stands as a building of ours with beds and influence. v0.3.4 (v034-garrison, B23): each has a job too: the
// Quarters (a "home" row) makes soldiers and Engineers with a line of its own (war.json makes' "also"); the Foundry stack is an advanced furnace of rate 2 that six labourers crew; the
// Mast is a listening post that also hears what flies (its row's "sky"; BattleSim.War.Muster.cs). The age itself is worked out from
// Known (never saved): an old save is age 1 plus what it knows. A fallen section is never rebuilt; its ruin stays (a grey monument); the age is kept (it is knowledge).
// One thread (the step, the cheat). Nothing allocated per tick.
public sealed partial class BattleSim
{
    [Save.Made("found again from the makes and buildings")] private int[]? _wingKinds;

    /// <summary>The building kinds some age step brings down (war.json makes' "wing"), found once.</summary>
    private int[] WingKinds()
    {
        if (_wingKinds is { } k) return k; var n = 0; foreach (var m in _d.Makes) if (m.Wing is { Length: > 0 }) n++; var list = new int[n]; n = 0;
        foreach (var m in _d.Makes) if (m.Wing is { Length: > 0 }) list[n++] = BuildingKind(m.Wing); return _wingKinds = list;
    }

    /// <summary>A section of the ship (a kind some age step brings down).</summary>
    private bool IsSectionKind(int kind) { if (kind < 0) return false; foreach (var k in WingKinds()) if (k == kind) return true; return false; }
    private bool IsSection(Structure s) => IsSectionKind(s.Kind);
    /// <summary>The ship and its sections: never taken down, turned or built over; their ruins stay.</summary>
    private bool Fixed(Structure s) => s == _w!.Ship || IsSection(s);

    /// <summary>The colony's age now: 1, plus every age step known.</summary>
    private int AgeOf() { var w = _w; if (w is null) return 1; var age = 1; foreach (var m in _d.Makes) if (m.Wing is { Length: > 0 } && m.Made == Made.Research && w.Known.Contains(m.Name)) age++; return age; }

    /// <summary>The next age step to learn (its make number, the lowest age first), -1: none left.</summary>
    private int NextStep()
    {
        var w = _w; if (w is null) return -1; var best = -1; for (var i = 0; i < _d.Makes.Length; i++) { var m = _d.Makes[i]; if (m.Wing is not { Length: > 0 } || m.Made != Made.Research || w.Known.Contains(m.Name)) continue; if (best < 0 || m.Age < _d.Makes[best].Age) best = i; }
        return best;
    }

    /// <summary>The colony's age and the section coming down, for the window (a guest reads it through HeadNow). Through the bugs' eyes: age 0, no next, and only a section already falling.</summary>
    public AgeNow Ages
    {
        get
        {
            if (_w is not { } w) return default; var ag = Ag; var left = MathF.Max(0, w.AgeLands - _tick * Dt);
            if (BugEyes) return w.AgeStage == 2 && w.AgeKind >= 0 ? new AgeNow(0, -1, 2, w.AgeKind, w.AgeX, w.AgeZ, w.AgeYaw, left, ag.Fall, ag.Height, ag.Slant) : new AgeNow(0, -1, 0, -1, 0, 0, 0, 0, ag.Fall, ag.Height, ag.Slant);
            var stage = w.AgeKind >= 0 ? w.AgeStage : (byte)0;
            return new AgeNow((byte)Math.Clamp(AgeOf(), 1, 255), NextStep(), stage, stage == 0 ? -1 : w.AgeKind, w.AgeX, w.AgeZ, w.AgeYaw, stage == 2 ? left : 0, ag.Fall, ag.Height, ag.Slant);
        }
    }

    // ---- The spot

    partial void AgePaid(int make)
    {
        var w = _w!; if ((uint)make >= (uint)_d.Makes.Length || _d.Makes[make].Wing is not { Length: > 0 } wing) return; var kind = BuildingKind(wing); if (kind < 0) return;
        if (w.AgeStage == 2) return; // a section still falling (only a cheat can get here): this one's spot is chosen when it is learnt, or once that one is down (StepAges)
        LandingSpot(kind, _d.Makes[make].Age, out var x, out var z, out var yaw);
        w.AgeMake = make; w.AgeStage = 1; w.AgeKind = kind; w.AgeX = x; w.AgeZ = z; w.AgeYaw = yaw;
    }

    partial void AgeForgot(int make) { var w = _w!; if (w.AgeMake == make && w.AgeStage == 1) ClearAge(w); }

    partial void AgeLearnt(int make)
    {
        var w = _w!; if ((uint)make >= (uint)_d.Makes.Length || _d.Makes[make].Wing is not { Length: > 0 }) return;
        if (w.AgeStage == 2 && w.AgeMake != make) SectionLands(force: true); // only the cheat can learn a step while another falls: that one lands now
        if (w.AgeMake != make || w.AgeStage != 1) AgePaid(make); // no spot kept (an old save, the cheat)
        if (w.AgeMake != make || w.AgeKind < 0) return; w.AgeStage = 2; w.AgeLands = _tick * Dt + MathF.Max(0.5f, Ag.Fall);
    }

    private static void ClearAge(WarState w) { w.AgeStage = 0; w.AgeMake = -1; w.AgeKind = -1; }

    /// <summary>Where a section of this age lands: the first of war.json ages.spots (the ship's own metres, turned with it) that is free, then rings of ages.step metres round each in turn
    /// out to ages.search; none free: the first (it crushes what is there). It stands turned as the ship.</summary>
    private void LandingSpot(int kind, int age, out float x, out float z, out float yaw)
    {
        var w = _w!; var ship = w.Ship; var ag = Ag; var d = _d.Buildings[kind]; yaw = ship.Yaw; float c = MathF.Cos(yaw), s = MathF.Sin(yaw);
        var spots = ag.Spots is { } all && age >= 2 && age - 2 < all.Length && all[age - 2] is { Length: > 0 } here ? here : null;
        var count = spots?.Length ?? 1; float firstX = 0, firstZ = 0;
        for (var k = 0; k < count; k++)
        {
            float lx = 0, lz = -(MathF.Max(d.HalfWide, d.HalfDeep) + MathF.Max(0, ag.Gap)); if (spots is not null && spots[k] is { Length: >= 2 } p) { lx = p[0]; lz = p[1]; }
            float wx = ship.X + lx * c + lz * s, wz = ship.Z - lx * s + lz * c; if (k == 0) { firstX = wx; firstZ = wz; }
            if (SpotFree(d, wx, wz, yaw)) { x = wx; z = wz; return; }
        }
        var step = MathF.Max(1, ag.Step);
        for (var k = 0; k < count; k++)
        {
            float lx = 0, lz = -(MathF.Max(d.HalfWide, d.HalfDeep) + MathF.Max(0, ag.Gap)); if (spots is not null && spots[k] is { Length: >= 2 } p) { lx = p[0]; lz = p[1]; }
            float cx = ship.X + lx * c + lz * s, cz = ship.Z - lx * s + lz * c;
            for (var r = step; r <= ag.Search + 0.01f; r += step)
                for (var n = 0; n < 12; n++) { var a = n * MathF.Tau / 12; float wx = cx + MathF.Sin(a) * r, wz = cz + MathF.Cos(a) * r; if (SpotFree(d, wx, wz, yaw)) { x = wx; z = wz; return; } }
        }
        x = firstX; z = firstZ;
    }

    /// <summary>A section may land here without crushing anything the player could keep clear: on the map, on ground it fits, off the ore, and meeting no building that stands (piles and
    /// the Hive's works too). Trench, wire and pipe lines don't count: they may be drawn across a kept spot and are never crushed (<see cref="SectionLands"/>).</summary>
    private bool SpotFree(BattleData.BuildingData d, float x, float z, float yaw)
    {
        var r = MathF.Max(d.HalfWide, d.HalfDeep); if (MathF.Abs(x) > _g.Half - r - 10 || MathF.Abs(z) > _g.Half - r - 10) return false;
        if (!_g.Fits(Box(d, x, z, yaw), _d.Builders.Steep * 2, out _)) return false; if (FootOnOre(d, x, z, yaw)) return false; if (StripUnder(x, z, yaw, d.HalfWide, d.HalfDeep) >= 0) return false; // v0310-strip: never onto an airstrip
        foreach (var s in _w!.Buildings)
        {
            if (s.Ruin || s.Long > 0) continue; var k = KindOf(s); if (Lined(k)) continue;
            if (Meets(d, x, z, yaw, s.X, s.Z, MathF.Max(k.HalfWide, k.HalfDeep) + 1.5f)) return false;
        }
        return true;
    }

    /// <summary>A circle of radius r round (px, pz) meets the box of d at x, z turned to yaw.</summary>
    private static bool Meets(BattleData.BuildingData d, float x, float z, float yaw, float px, float pz, float r)
    {
        float c = MathF.Cos(yaw), n = MathF.Sin(yaw), dx = px - x, dz = pz - z; float across = dx * c - dz * n, along = dx * n + dz * c;
        float ex = MathF.Max(0, MathF.Abs(across) - d.HalfWide), ez = MathF.Max(0, MathF.Abs(along) - d.HalfDeep); return ex * ex + ez * ez < r * r;
    }

    /// <summary>Two turned boxes meet (separating axes), each grown by gap.</summary>
    private static bool BoxesMeet(float ax, float az, float ayaw, float ahw, float ahd, float bx, float bz, float byaw, float bhw, float bhd, float gap)
    {
        Span<Vector2> axes = [new(MathF.Cos(ayaw), -MathF.Sin(ayaw)), new(MathF.Sin(ayaw), MathF.Cos(ayaw)), new(MathF.Cos(byaw), -MathF.Sin(byaw)), new(MathF.Sin(byaw), MathF.Cos(byaw))];
        var t = new Vector2(bx - ax, bz - az); ahw += gap; ahd += gap;
        foreach (var u in axes)
        {
            var ra = ahw * MathF.Abs(Vector2.Dot(axes[0], u)) + ahd * MathF.Abs(Vector2.Dot(axes[1], u)); var rb = bhw * MathF.Abs(Vector2.Dot(axes[2], u)) + bhd * MathF.Abs(Vector2.Dot(axes[3], u));
            if (MathF.Abs(Vector2.Dot(t, u)) > ra + rb) return false;
        }
        return true;
    }

    partial void AgeSpot(BattleData.BuildingData d, float x, float z, float yaw, ref bool kept)
    {
        var w = _w; if (w is null || w.AgeStage is not (1 or 2) || (uint)w.AgeKind >= (uint)_d.Buildings.Length || d.Whose != Side.Humans || Lined(d)) return; var s = _d.Buildings[w.AgeKind];
        kept = BoxesMeet(w.AgeX, w.AgeZ, w.AgeYaw, s.HalfWide, s.HalfDeep, x, z, yaw, d.HalfWide, d.HalfDeep, 1);
    }

    // ---- The fall

    partial void StepAges()
    {
        var w = _w; if (w is null) return;
        if (w.AgeStage == 2) { if (_tick * Dt >= w.AgeLands && (_tick % 20 == 0 || w.AgeLands > (_tick - 1) * Dt)) SectionLands(force: false); return; } // a full war waits a second and tries again
        if (w.AgeStage == 0 && _tick % 20 == 13 && w.Ship is { Ruin: false } ship) // a step paid while another fell (the cheat) keeps its spot once that one is down
            for (var k = 0; k < ship.Queue.Count; k++) { var make = ship.Queue[k]; if (_d.Makes[make].Made != Made.Research) continue; if (_d.Makes[make].Wing is { Length: > 0 } && (uint)make < (uint)w.ResearchPaid.Length && w.ResearchPaid[make]) AgePaid(make); break; }
    }

    partial void AgeDangers(float now, int most)
    {
        var w = _w!; if (w.AgeStage != 2 || (uint)w.AgeKind >= (uint)_d.Buildings.Length || _dangerN >= most) return; var d = _d.Buildings[w.AgeKind]; var r = MathF.Max(d.HalfWide, d.HalfDeep) + MathF.Max(0, Ag.Clear);
        Danger(w.AgeX, w.AgeZ, r, r, now, w.AgeLands + 0.5f, DangerMark);
    }

    /// <summary>The section touches down: it crushes everything within its size and ages.crushOut (men, bugs, vehicles; buildings under its walls, ours too), burns the ground round it and
    /// the bug dead there to ash, throws up the drop's dust ring, and stands as ours. force: land even with the war's building list full (the cheat; it then waits for room no longer and is lost).</summary>
    private void SectionLands(bool force)
    {
        var w = _w!; var kind = w.AgeKind; if ((uint)kind >= (uint)_d.Buildings.Length) { ClearAge(w); return; } var d = _d.Buildings[kind]; var ag = Ag; float x = w.AgeX, z = w.AgeZ, yaw = w.AgeYaw;
        if (!Room() && !force) return; var r = MathF.Max(d.HalfWide, d.HalfDeep);
        Crush(x, z, r + MathF.Max(0, ag.CrushOut), 0, 0.5f);
        for (var bi = 0; bi < w.Buildings.Count; bi++) // v0.3.6 (contract, D01): by index (Wreck > Fell > PostFell > PayBack can lay a pile). What stands under its walls is flattened, ours too (the crush hurts only the Hive's); trench, wire and pipe lines are left (they may cross a kept spot)
        {
            var s = w.Buildings[bi]; if (s.Ruin || s == w.Ship || s == w.Hive || s.Long > 0) continue; var k = KindOf(s); if (Lined(k)) continue; var reach = MathF.Max(k.HalfWide, k.HalfDeep) * 0.5f;
            if (Meets(d, x, z, yaw, s.X, s.Z, MathF.Max(0.5f, reach))) Wreck(s);
        }
        var burnt = r * MathF.Max(0, ag.Scorch);
        if (burnt > 0) { if (_field.Land is { } earth) GroundScorch(earth, x, z, burnt, Side.Nobody); AshRing(new LandMark(new Vector2(x, z), new Vector2(0, 1), 2 * burnt, 2 * burnt, 0, MarkShape.Disc)); }
        _h.Add(new Happening(HappeningKind.Dropped, 0.5f, -1, -1, 0, x, z, 0, default, 2 * r));
        if (Place(kind, x, z, yaw, 1) is { } placed) { placed.Known = true; placed.Version++; } else if (!force) return; // the war's list full: try again next second
        ClearAge(w);
    }

    // ---- The cheat (F12): the next age now, its section falling

    private string AgeUpCheat()
    {
        var w = _w; if (w is null) return "Only in a war"; if (w.Ship is not { Ruin: false } ship) return "The ship is down"; var next = NextStep(); if (next < 0) return "Already the last age"; if (w.AgeStage == 2) return "A section is still falling";
        var at = ship.Queue.IndexOf(next); if (at >= 0) { ship.Queue.RemoveAt(at); if (at < ship.For.Count) ship.For.RemoveAt(at); } ResearchSized(); w.ResearchPaid[next] = false; w.ResearchPart[next] = 0; // out of the queue, nothing back
        var m = _d.Makes[next]; w.Known.Add(m.Name); AgeLearnt(next); return w.AgeStage == 2 ? $"{m.Shown}: the {_d.Buildings[w.AgeKind].Shown} falls" : m.Shown;
    }

    partial void AgesCheat(CheatKind kind, ref string said) => said = kind == CheatKind.AgeUp ? AgeUpCheat() : HiveGrowsCheat();
}
