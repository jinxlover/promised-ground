using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.1.1, track bugrules (A1 section 5 rows W6, W7, W10, W11 dig, W12; the owner's answers 4, 5, 6, 7, 10, 11). OWNER: track bugrules.
// - Every weapon hurts buildings, flame too; some are better at it: each weapon's damage to a building is times its weapons.json vsBuildings (rounds and rifle fire by the shooter's
//   weapon, blasts by what burst). Flame (our flamer's gout, the Sower's fires, a Flame bug's fire) hurts the buildings it lands on, never stopped by their armour. A bug work that
//   flame brings down is Burnt, and only a burnt bug work leaves char (BattleSim.War.cs Wreck). Nothing carries a fallen work home (answer 4); bugs leave no trails (answer 6).
// - A bug hole stays open until it is closed (answer 10). Explosives (shells, grenades, rockets, bombs, charges) close it: hive.json hole.blast of their damage (after vsBuildings)
//   brings it down, "blown in" (a crater; its tunnel falls in, HiveDig.cs FallsIn). Rifle fire and flame never close it. Engineers close it: Deconstruct dragged over it marks it, the
//   nearest free team of Engineers walks there and fills it with shovels in hole.fillSeconds team-seconds, then it is gone and its crater filled. While open, the Hive's later tunnels
//   may start from it (HiveDig.cs TunnelStart). Nothing else closes it.
// - A dig (hive_pit) is cut into the ground the moment it is placed (answer 7): hive.json digCut, the shape of its model (Earth.Spiral), so its base never moves while it grows.
// One thread. Nothing here allocates.
public sealed partial class BattleSim
{
    /// <summary>A Kit charge (BattleSim.War.Kit.cs) is marked by this pen: an explosive, sure to break what it is set on. Also the pen fire hurts with: armour doesn't stop it.</summary>
    private const float Sure = 99;
    /// <summary>True while flame hurts a building, so that <see cref="Wreck"/> marks what falls now as burnt.</summary>
    [Save.Made("set and cleared within one call")] private bool _flaming;

    private static readonly BattleData.HoleData NoHoleData = new(); private BattleData.HoleData Hd => _d.Hive.Hole ?? NoHoleData;
    private static readonly BattleData.DigCutData NoDigCut = new(); private BattleData.DigCutData Dc => _d.Hive.DigCut ?? NoDigCut;

    // ---- Every weapon against buildings

    /// <summary>A <see cref="FxKind.Wall"/> is carried out: a round, a burst of rounds at a wall, a bug's teeth, or a charge. Ours count their weapon's vsBuildings; a flamer's gout burns;
    /// a bug hole only falls to explosives.</summary>
    private void WallStruck(in Fx f)
    {
        if (f.W > 0) { PieceStruck(f); return; } // v0.1.2 (defences W3): a piece of wire or a trap, or a Shield bug filling a stretch (BattleSim.War.Wire.cs)
        if (f.P < 0) { CraftStruck(f); return; } /* v0.3.10 (v0310-minds): an aircraft on the ground (BattleSim.War.CraftBitten.cs) */ var w = _w!; var slot = (int)f.P; if ((uint)slot >= (uint)w.Buildings.Count) return; var s = w.Buildings[slot]; if (s.Ruin) return; var hole = KindOf(s).Does == Purpose.BugHole;
        if (f.Y >= Sure) { if (hole) HoleBlast(s, f.Q, f.A, f.At, f.X, f.Z); else HurtWall(slot, f.Q, f.X, f.Z, f.Y, f.A, f.At); return; } // a charge: an explosive
        if ((uint)f.A >= (uint)_b.Length || _b[f.A].Side != Side.Humans) { if (!hole) HurtWall(slot, f.Q, f.X, f.Z, f.Y, f.A, f.At); return; } // a bug's teeth: as before
        if (hole) return; // rounds don't close a hole
        ref var a = ref _b[f.A]; if (a.Role == Role.Flamer) { FlameWall(f.A, s, f.X, f.Z, f.At); return; } // a flamer told to attack it throws his gout at it
        HurtWall(slot, f.Q * MathF.Max(0, WeaponOf(a).VsBuildings), f.X, f.Z, f.Y, f.A, f.At);
    }

    /// <summary>How much harder than at a body what burst hits buildings (weapons.json vsBuildings): shells, mortar bombs, grenades, rockets, the Sower's rockets. The bugs' own: 1.</summary>
    private float BlastVs(int what) => MathF.Max(0, what switch { Howitzer => _d.Howitzer.VsBuildings, Mortar => _d.Mortar.VsBuildings, Grenade => _d.Grenade.VsBuildings, Rocket => _d.Launcher.VsBuildings, SalvoRocket => _d.Salvo?.VsBuildings ?? 1, _ => MoreVs(what) }); // v0.3.2 (contract): mines, orbit (BattleSim.V032.cs)

    /// <summary>A flamer attacking a wall: the gout leaves his pipe (a Shot) and burns there (a Fire), and the building takes a gout of flame.</summary>
    private void FlameWall(int by, Structure s, float x, float z, float at)
    {
        ref var a = ref _b[by]; float dx = x - a.X, dz = z - a.Z, d = MathF.Max(0.5f, MathF.Sqrt(dx * dx + dz * dz)); var dir = Vector3.Normalize(new Vector3(dx / d, 0.15f, dz / d)); var fl = _d.Flame;
        _h.Add(new Happening(HappeningKind.Shot, at, a.Id, -1, 6, a.X + dir.X, a.Z + dir.Z, 1.0f, dir, 30)); _h.Add(new Happening(HappeningKind.Fire, at, -1, a.Id, (ushort)Math.Clamp(fl.Burn, 1, 600), x, z, 0, default, MathF.Max(0.5f, fl.Wide) * 2));
        Burns(s, _d.Flamer.Damage * MathF.Max(0, _d.Flamer.VsBuildings), x, z, by, at);
    }

    /// <summary>Fire lands at x, z with radius r: every building of the other side within it (a burrow, which has no walls, within 4 m more) is burnt by damage, less at the edge.
    /// By: who lit it (a body), or -1 (then nothing: nobody's fire). Bug holes don't burn.</summary>
    private void FlameWorks(float x, float z, float r, float damage, int by, float at)
    {
        if (_w is not { } w || damage <= 0 || (uint)by >= (uint)_b.Length) return; var side = _b[by].Side; r = MathF.Max(0.5f, r);
        for (var k = 0; k < w.Buildings.Count; k++)
        {
            var s = w.Buildings[k]; if (s.Ruin || s.Side == side || s.Side == Side.Nobody || s.Long > 0) continue; var d = KindOf(s); if (d.Does == Purpose.BugHole) continue; /* lines (trenches, banks, fences) don't burn */
            var reach = r + (d.HalfWide <= 0 ? 4 : 0); var big = MathF.Max(d.HalfWide, d.HalfDeep) * 1.42f + reach; if (MathF.Abs(s.X - x) > big || MathF.Abs(s.Z - z) > big) continue; var e = Edge(s, x, z, out _); if (e > reach) continue; Burns(s, damage * OnHeart(d) /* v0.3.10 (v0310-strike) */ * (1 - 0.4f * MathF.Min(1, e / reach)), x, z, by, at);
        }
    }

    /// <summary>Flame hurts one building: its armour doesn't stop it; if it falls now, it is burnt.</summary>
    private void Burns(Structure s, float damage, float x, float z, int by, float at)
    {
        if (s.Ruin || KindOf(s).Does == Purpose.BugHole || damage <= 0) return; _flaming = true; try { HurtWall(s.Slot, damage, x, z, Sure, by, at); } finally { _flaming = false; }
    }

    // ---- Bug holes: open until closed

    /// <summary>A bug hole that is open (standing) and that our side knows of (or every side is shown).</summary>
    private bool OpenHole(Structure s) => s.Side == Side.Bugs && !s.Ruin && KindOf(s).Does == Purpose.BugHole && (s.Known || ShowAll);
    /// <summary>A bug hole marked for Engineers to fill, still open.</summary>
    private bool HoleToFill(Structure? s) => s is { Ruin: false, Doomed: true, Side: Side.Bugs } && KindOf(s).Does == Purpose.BugHole;
    /// <summary>The hole's mouth radius (hive.json tunnel.hole).</summary>
    private float HoleRadius => MathF.Max(0.5f, Td.Hole);

    /// <summary>An explosive's damage (after vsBuildings) at a bug hole: hole.blast of it brings the hole down (its health is drawn down in that share). Ours only.</summary>
    private void HoleBlast(Structure s, float damage, int by, float at, float x, float z)
    {
        if (s.Ruin || damage <= 0 || (uint)by < (uint)_b.Length && _b[by].Side == s.Side) return; var d = KindOf(s);
        s.Hp -= damage * MathF.Max(1, d.Health) / MathF.Max(1, Hd.Blast); s.HurtAt = _tick; Fought(x, z); if ((uint)by < (uint)_b.Length && _b[by].Side == Side.Humans) WorkHurt(s); if (s.Hp <= 0) Wreck(s);
    }

    /// <summary>How far a burst at x, z is from a bug hole: 0 anywhere in its mouth.</summary>
    private float FromHole(Structure s, float x, float z) => MathF.Max(0, MathF.Sqrt((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z)) - HoleRadius);

    /// <summary>A bug hole was brought down by explosives (Wreck): blown in. A tunnel still heaving or pouring through it falls in on its next step and digs the crater itself (FallsIn);
    /// any other (its raid is out, or over) gets the same crater now.</summary>
    private void BlownIn(Structure s)
    {
        foreach (ref readonly var t in _hive.Tunnels.AsSpan()) if (t.Hole == s.Number && t.State is TunnelWaiting or TunnelOpen) return;
        var r = HoleRadius * 1.6f; GroundCrater(s.X, s.Z, r, Side.Bugs); CraterNoted(s.X, s.Z, r); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Crater, s.X, s.Z, 0, default, r)); // v0.3.6 (v036-minds, D16): our explosives made it, so Masons may heal it (BattleSim.War.Heal.cs); still marked the bugs' (whose picks the online seat)
    }

    /// <summary>A bug hole is marked: Engineers will fill it.</summary>
    private static void MarkHole(Structure s) { if (s.Doomed) return; s.Doomed = true; s.Asked = true; s.Undo = 0; s.Version++; }

    /// <summary>Engineers' shovels at a marked hole (a <see cref="FxKind.Labour"/>; p as for building): Undo counts team-seconds; at hole.fillSeconds it is shut.</summary>
    private void FillLabour(Structure s, float p)
    {
        if (!HoleToFill(s)) return; s.Undo += p / 4 * Dt; if (s.Undo >= MathF.Max(0.1f, Hd.FillSeconds)) ShutHole(s);
    }

    /// <summary>The hole is filled: its crater and lip are levelled, a tunnel still heaving or pouring through it falls in (no new crater), and the hole is closed: a shovelled-shut scar that fades.</summary>
    private void ShutHole(Structure s)
    {
        s.Shut = true; s.Doomed = false; var m = _hive.Tunnels; for (var k = 0; k < m.Length; k++) if (m[k].Hole == s.Number && m[k].State is TunnelWaiting or TunnelOpen) FallsIn(ref m[k], crater: false);
        var r = HoleRadius * 2.2f; GroundFill(s.X, s.Z, r, Side.Humans); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Fill, s.X, s.Z, 0, default, r)); Wreck(s, quiet: true);
        s.RuinAt = _tick; // owed-rules: the shovelled-shut scar stays and fades like any ruin (war.json ruins.fade), drawn as the art's filled hole (PlaceView.Closed)
    }

    /// <summary>Once a second (with HandsUndo): each marked hole nobody is filling gets the nearest team of Engineers that is free to take it (not held by the player, not the AI
    /// commander's, not on another hole), idle teams before busy ones. Teams() then sends it there and keeps it on it (BattleSim.War.Build.cs).</summary>
    private void HoleTeams()
    {
        var w = _w!; for (var k = 0; k < w.Buildings.Count; k++)
        {
            var s = w.Buildings[k]; if (!HoleToFill(s)) continue; var on = false; for (var j = 0; j < Infantry && !on; j++) if (_squads[j] is { Trade: Trade.Engineers, Able: > 0 } e && e.Site == s.Number) on = true; if (on) continue;
            Squad? best = null; var bd = float.MaxValue;
            for (var j = 0; j < Infantry; j++)
            {
                var q = _squads[j]; if (q.Trade != Trade.Engineers || q.Able == 0 || q.Aide > 0 || q.Hand != 0 || HoleToFill(Site(q))) continue;
                var d = MathF.Sqrt((q.X - s.X) * (q.X - s.X) + (q.Z - s.Z) * (q.Z - s.Z)) + (q.Site < 0 ? 0 : Site(q) is { Built: < 1 } ? 20000 : 5000); if (d < bd) { bd = d; best = q; }
            }
            if (best is not null) { best.Site = s.Number; best.SiteAt = s.Slot; JobTaken(best); }
        }
    }

    // ---- The dig cut into the ground

    /// <summary>A dig is placed: the ground is cut (hive.json digCut), in its own frame, so the model of the dig and the rules' ground are one shape.</summary>
    private void CutDig(Structure s)
    {
        var c = Dc; var d = KindOf(s); if (c.Depth <= 0) return; GroundSpiral(s.X, s.Z, s.Yaw, MathF.Max(1, d.HalfWide * c.Edge), c.Depth, c.Turns, c.Steps, MathF.Max(0, c.Under), Side.Bugs);
    }
}
