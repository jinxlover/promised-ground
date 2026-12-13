namespace Dirtside.Sim.Battle;

// v0.3.5 (v035-bugs, C16; E:/Dirtside-data/v035-prep/plan-v035-bugs.md section 4): Masons heal shelled ground. DOCTRINE.md: "Ground that bugs hold gets greener."
// Every crater the war makes (a shell's, a blast's, ours; never the bugs' own holes, pits and mouths) is noted in the war's ring (WarState.Crater*, the oldest replaced); one inside a noted
// crater refreshes it rather than taking a slot, so a barrage leaves one scar to heal, not sixty-four. Once a second, after the building pass (MasonsHive: outlines and mending come first),
// each fresh crater (younger than masons.healFresh s) within masons.healReach m of a standing, quiet place of the Hive, quiet itself, outside our influence and clear of any standing work,
// gets up to masons.healMost free Masons of that place. They walk to its rim and work; each adds masons.heal a second. At masons.healSeconds x max(1, radius / 2) the crater is filled with
// turf (v0.3.3's turf fill: a grassed hollow, not a mound) and they go back to rest. A fight near (no longer quiet) or their nest called away sends them home. Both hands alike, no button.
// One thread (the war's step) except Heals (any thread: writes only its own bug). Nothing is made per tick.
public sealed partial class BattleSim
{
    /// <summary>The free Masons found this second (their places in the list) and their Hive place each; filled again each second.</summary>
    [Save.Made("filled again each second")] private readonly int[] _healFree = new int[256], _healFreeAt = new int[256];

    /// <summary>GroundCrater, in a war (not the bugs' own): a crater was made. Inside a noted one it refreshes that one (as wide as the wider); else it takes the next slot of the ring.</summary>
    partial void CraterNoted(float x, float z, float r)
    {
        var w = _w!; if (!float.IsFinite(x + z + r) || r <= 0) return;
        for (var c = 0; c < WarState.MostCraters; c++)
        {
            if (w.CraterAt[c] < 0) continue; float dx = x - w.CraterX[c], dz = z - w.CraterZ[c], cr = w.CraterR[c]; if (dx * dx + dz * dz > cr * cr) continue;
            w.CraterR[c] = MathF.Max(cr, r); w.CraterAt[c] = _tick; return;
        }
        var at = (int)((uint)w.CraterN % WarState.MostCraters); w.CraterN = (at + 1) % WarState.MostCraters;
        w.CraterX[at] = x; w.CraterZ[at] = z; w.CraterR[at] = r; w.CraterAt[at] = _tick; w.CraterWork[at] = 0; w.CraterMasons[at] = 0;
    }

    /// <summary>A crater bugs may heal now: noted, quiet round it (no shots there lately), outside our influence (bugs don't work under our guns) and clear of every standing work of
    /// either side (a fill would bury a hole's mouth or a pit).</summary>
    private bool Healable(int c)
    {
        var w = _w!; if (w.CraterAt[c] < 0) return false; float x = w.CraterX[c], z = w.CraterZ[c], r = w.CraterR[c]; if (!QuietAt(x, z) || InInfluence(x, z)) return false;
        for (var k = 0; k < _strips.Length; k++) if (_strips[k].Number != 0 && StripTouched(k, x, z, r * 1.15f + 2, out _, out _, out _)) return false; // v0310-strip: never a hole in an airstrip of ours
        foreach (var s in w.Buildings)
        {
            if (s.Ruin && !s.Lies || s.Long > 0) continue; var d = KindOf(s); var e = r * 1.15f + MathF.Max(d.HalfWide, d.HalfDeep) + 2; if ((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) < e * e) return false;
        }
        return true;
    }

    /// <summary>The Hive place a crater is healed from: the nearest standing, quiet place within masons.healReach m, or -1.</summary>
    private int HealPlace(int c, float reach)
    {
        var w = _w!; var m = _hive; float x = w.CraterX[c], z = w.CraterZ[c]; var best = -1; var bd = reach * reach;
        for (var k = 0; k < m.Places.Count; k++) { var p = m.Places[k]; if (p.State != HivePlace.Standing) continue; var d = (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z); if (d < bd && QuietAt(p.X, p.Z)) { bd = d; best = k; } }
        return best;
    }

    /// <summary>The Hive place of household h, or -1.</summary>
    private int HouseholdPlace(int h) => (uint)h < (uint)_hive.PlaceOf.Length ? _hive.PlaceOf[h] : -1;

    /// <summary>Once a second (StepHive second 15, after MasonsHive): healers counted at their craters, their work added; a healed crater filled with turf; free Masons sent to fresh ones.</summary>
    partial void HealCraters()
    {
        var w = _w!; var md = Md; var heal = MathF.Max(0, md.Heal); var most = Math.Clamp(md.HealMost, 0, 255); var reach = MathF.Max(0, md.HealReach); var fresh = MathF.Max(0, md.HealFresh);
        Array.Clear(w.CraterMasons); var filled = false;
        // 1. Who heals where: a Mason whose crater, place or nest can no longer go on goes home; one at work at the rim adds its share.
        for (var i = FirstBug; i < _b.Length; i++)
        {
            ref var b = ref _b[i]; if (b.Role != Role.Mason) continue; ref var t = ref _task[i]; if (t.Duty != Duty.Heal) continue; var c = t.Other;
            if (!b.Able || b.Gone || heal <= 0 || most <= 0 || (uint)c >= WarState.MostCraters || w.CraterMasons[c] >= most || (_tick - w.CraterAt[c]) * Dt > fresh /* v0.3.5 review: one held off its crater too long gives it up */ || !Healable(c) || !Employable(_houses[b.Group]) || HealPlace(c, reach) is var k && (k < 0 || k != HouseholdPlace(b.Group))) { HealEnds(i, ref b, ref t); continue; }
            w.CraterMasons[c]++; if (b.Act == Act.Work && AtCrater(c, b.X, b.Z)) w.CraterWork[c] += heal;
        }
        // 2. Healed: the hollow is filled with turf, the slot freed.
        for (var c = 0; c < WarState.MostCraters; c++)
        {
            if (w.CraterAt[c] < 0 || w.CraterWork[c] < MathF.Max(1, md.HealSeconds) * MathF.Max(1, w.CraterR[c] / 2)) continue; float x = w.CraterX[c], z = w.CraterZ[c], r = w.CraterR[c];
            w.CraterAt[c] = -1; w.CraterWork[c] = 0; w.CraterMasons[c] = 0; filled = true; _rec.CratersHealed++; /* v0.3.6 (v036-bughand, D24) */ GroundFill(x, z, r * 1.15f, Side.Bugs, turf: true); Think("Builder bugs fill a crater with turf", x, z);
        }
        if (filled) for (var i = FirstBug; i < _b.Length; i++) { ref var b = ref _b[i]; ref var t = ref _task[i]; if (b.Role == Role.Mason && t.Duty == Duty.Heal && ((uint)t.Other >= WarState.MostCraters || w.CraterAt[t.Other] < 0)) HealEnds(i, ref b, ref t); }
        if (heal <= 0 || most <= 0 || reach <= 0) return;
        // 3. Fresh craters short of hands get the nearest free Masons of the place that heals them.
        var free = 0;
        for (var i = FirstBug; i < _b.Length && free < _healFree.Length; i++)
        {
            ref readonly var b = ref _b[i]; if (b.Role != Role.Mason || !b.Able || b.Gone || b.Riding || InRoom(b) || b.Threat >= 0 || Errand(i) != ErrandNone) continue; var d = _task[i].Duty;
            if (d is Duty.Build or Duty.Fetch or Duty.Carry or Duty.Heal || (uint)b.Group >= (uint)_houses.Length || !Employable(_houses[b.Group])) continue; var k = HouseholdPlace(b.Group); if (k < 0) continue;
            _healFree[free] = i; _healFreeAt[free++] = k;
        }
        if (free == 0) return;
        for (var c = 0; c < WarState.MostCraters; c++)
        {
            if (w.CraterAt[c] < 0 || w.CraterMasons[c] >= most || (_tick - w.CraterAt[c]) * Dt > fresh || !Healable(c)) continue; var k = HealPlace(c, reach); if (k < 0) continue;
            float x = w.CraterX[c], z = w.CraterZ[c];
            while (w.CraterMasons[c] < most)
            {
                var best = -1; var bd = float.MaxValue; for (var f = 0; f < free; f++) { var i = _healFree[f]; if (i < 0 || _healFreeAt[f] != k) continue; var d = (_b[i].X - x) * (_b[i].X - x) + (_b[i].Z - z) * (_b[i].Z - z); if (d < bd) { bd = d; best = f; } }
                if (best < 0) break; var j = _healFree[best]; _healFree[best] = -1; _task[j] = new Task { Duty = Duty.Heal, Other = c, X = x, Z = z, Node = -1 }; Stir(j); /* v0.3.7 (pace, S1) */ w.CraterMasons[c]++;
            }
        }
    }

    /// <summary>A healer at x, z is close enough to crater c to work it: within its rim and a stride (Heals works only there, HealCraters counts only there). Any thread: reads only.</summary>
    private bool AtCrater(int c, float x, float z) { var w = _w!; var r = w.CraterR[c] + 3; return (x - w.CraterX[c]) * (x - w.CraterX[c]) + (z - w.CraterZ[c]) * (z - w.CraterZ[c]) < r * r; }

    /// <summary>A healer goes back to rest (its household's own orders again).</summary>
    private static void HealEnds(int i, ref Body b, ref Task t) { t.Duty = Duty.Rest; t.Other = -1; if (b.Act == Act.Work) { b.Work = 0; Do(ref b, Act.Idle); } }

    /// <summary>The bug's step, after Builds: a Mason on Duty.Heal walks to its crater's rim (spread round it by its place) and works there, facing the middle. Any thread: writes only itself.</summary>
    partial void Heals(int i, ref Body b, ref Task t, BattleData.KindData k, float pace, ref bool took)
    {
        if (b.Role != Role.Mason || t.Duty != Duty.Heal) return; took = true; var w = _w!; var c = t.Other;
        if ((uint)c >= WarState.MostCraters || w.CraterAt[c] < 0) { Move(i, ref b, 0, 0, false); if (b.Act == Act.Work) Do(ref b, Act.Idle); return; } // healed or gone: HealCraters sends it home
        float cx = w.CraterX[c], cz = w.CraterZ[c], r = w.CraterR[c] + 1; var a = MathF.Atan2(b.X - cx, b.Z - cz) + (b.Slot % 5 - 2) * 0.05f; float tx = cx + r * MathF.Sin(a), tz = cz + r * MathF.Cos(a);
        float dx = tx - b.X, dz = tz - b.Z, d = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dz * dz));
        if (d > 1.5f && !(b.Held > 0.8f && AtCrater(c, b.X, b.Z)) /* v0.3.5 review: held up short of its spot, it works there only if that counts */) { if (b.Held > 1 && b.Over <= 0) b.Over = 4; float ux = dx / d, uz = dz / d, v = k.Walk * pace; Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * v, uz * v, true); Do(ref b, Act.Walk); return; }
        Move(i, ref b, 0, 0, false); if (b.Act != Act.Work) { b.Work = 0; Do(ref b, Act.Work); } b.Yaw = b.AimYaw = MathF.Atan2(cx - b.X, cz - b.Z);
    }
}
