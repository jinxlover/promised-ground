using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.4 "The base building", track v034-stores (plan E:/Dirtside-data/v034-prep/plan-v034-stores.md; contract E:/Dirtside-data/v034-prep/contract.md). THIS TRACK OWNS THIS FILE.
// B11: the Quarry is a mine row that digs only stone; as it cuts it lowers a stepped pit in its own open front yard, and the pit stays when the quarry is gone.
// B13: the Magazine holds ammunition only (never bulk goods, never in the network); it fills from the works as a supply depot does, and squads, guns and runners draw from it.
// A Magazine that falls more than magazine.blowsAt full goes up a tick later (never inside the blast that brought it down); taken down or built over, it doesn't.
// B24: Extra carry weight (research "carry.bulk") makes every bulk load bigger; a row with scorch 2 or more (the Deep shaft) throws spoil heaps behind it as it burns its ground.
// B28: labourers sent back to the ship (Labour Dir 4) walk to where the ship sets them down and are gone: their bed is free from then. Nothing is paid back.
// Everything here runs on the war's one stepping thread and makes nothing per tick.
public sealed partial class BattleSim
{
    // ---- B13: ammunition stores

    /// <summary>A store that keeps ammunition for squads, guns and runners: a supply depot (a Goods yard is one) or a Magazine.</summary>
    private static bool AmmoStore(Purpose p) => p is Purpose.Depot or Purpose.Magazine;

    /// <summary>A Magazine's room for a good (war.json magazine): rounds, shells, and rockets once they can be made; nothing else.</summary>
    private int MagazineRoom(Good g)
    {
        var m = _d.Magazine; return Math.Max(0, g switch { Good.Cartridges => m.Cartridges, Good.Shells => m.Shells, Good.Rockets => RocketsOpen() ? m.Rockets : 0, _ => 0 });
    }

    /// <summary>Queued Magazine blasts (x, z), fired at the next step's start. Saved: one that fell just before a save still goes up after the load.</summary>
    private const int MagBlastsMost = 8;
    private readonly float[] _magX = new float[MagBlastsMost], _magZ = new float[MagBlastsMost];
    private int _magN;

    /// <summary>Wreck, before its goods are cleared: our Magazine that stood, brought down (not quiet) with more than magazine.blowsAt of its whole room in it, queues its blast.</summary>
    partial void MagazineFalls(Structure s, bool quiet)
    {
        if (quiet || s.Side != Side.Humans || s.Built < 1 || KindOf(s).Does != Purpose.Magazine || _magN >= MagBlastsMost) return;
        int held = 0, room = 0; foreach (var g in AmmoGoods) { held += Math.Max(0, s.Has[(int)g]); room += MagazineRoom(g); }
        if (room <= 0 || held <= Math.Clamp(_d.Magazine.BlowsAt, 0, 1) * room) return;
        _magX[_magN] = s.X; _magZ[_magN] = s.Z; _magN++;
    }

    /// <summary>Supplies' start, every tick: the queued blasts go up. A Magazine its neighbour's blast brings down queues its own for the next tick (a chain, never nested).</summary>
    private void MagazineBlasts()
    {
        var n = _magN; if (n <= 0) return; var kg = MathF.Max(0.1f, _d.Magazine.BlastKg);
        for (var k = 0; k < n; k++) Blast(_magX[k], _magZ[k], 0.5f, MagazineBlast, 0, -1, 0, kg); // by: body 0 (ours; Blast needs a body); OursBurst counts it ours whoever brought it down; like a mine's it points at nobody and earns nobody anything (Stung, Earned, FarKilled)
        var left = _magN - n; for (var k = 0; k < left; k++) { _magX[k] = _magX[n + k]; _magZ[k] = _magZ[n + k]; } _magN = left;
    }

    /// <summary>MoreBlast: a Magazine going up (war.json magazine blastKg, blastDamage, blastPen).</summary>
    partial void MagazineBlastOf(int what, ref (float Kg, float Damage, float Pen) r)
    {
        if (what != MagazineBlast) return; var m = _d.Magazine; r = (MathF.Max(0.1f, m.BlastKg), MathF.Max(0, m.BlastDamage), MathF.Max(0, m.BlastPen));
    }
    /// <summary>MoreVs: a Magazine's blast against buildings (magazine.vsBuildings).</summary>
    partial void MagazineVs(int what, ref float vs) { if (what == MagazineBlast) vs = MathF.Max(0, _d.Magazine.VsBuildings); }

    // ---- B24: Extra carry weight

    /// <summary>A bulk good one labourer carries more of after "Extra carry weight": iron ore, iron, copper, coal, food, steel, stone (never ammunition, never a gun).</summary>
    private static bool Bulk(Good g) => g is Good.IronOre or Good.Iron or Good.Copper or Good.Coal or Good.Food or Good.Steel or Good.Stone;
    /// <summary>Times a bulk load (Raised "carry.bulk"), worked out once a second in Supplies, never per load.</summary>
    [Save.Made("worked out once a second")] private float _carryBulk = 1;
    private void CarryBulk() => _carryBulk = MathF.Max(1, Raised(RaisesCarry));

    // ---- B11: the quarry's pit

    /// <summary>A mine of ours dug n stone: the pit deepens by a step every quarry.stepEvery, to quarry.steps.</summary>
    private void Quarried(Structure s, int n)
    {
        var q = _d.Quarry; s.Quarried += n; var every = Math.Max(1, q.StepEvery);
        while (s.Benches < q.Steps && s.Quarried >= (s.Benches + 1) * every) { Bench(s, s.Benches); s.Benches++; s.Version++; }
    }

    /// <summary>Strips of ground scooped 1.48 m apart lower evenly (the earth each throws lands on the next): a lowering of 1 by takes the trench's depth less about 1.7 of its heap.</summary>
    private const float StripGap = 1.48f, StripHeaps = 1.7f;

    /// <summary>Step k of a quarry's pit: the rectangle of its open front half (+Z in its own frame), one bench narrower each step, lowered quarry.stepDepth by strips of scooped ground
    /// (recorded for the far side). The quarry's model leaves that half open; its footprint is solid, so nobody walks in.</summary>
    private void Bench(Structure s, int k)
    {
        if (_field.Land is not { } e) return; var q = _d.Quarry; var d = KindOf(s); var inset = MathF.Max(0.5f, q.Inset);
        var half = d.HalfWide - inset * (1 + 0.85f * k); float lo = 2.5f + 0.75f * k, hi = d.HalfDeep - 0.5f - 0.75f * k; if (half < 0.5f || hi < lo) return;
        var lower = MathF.Max(0.3f, e.TrenchDepth - StripHeaps * e.TrenchHeap); var by = MathF.Max(0, q.StepDepth) / lower; if (by <= 0) return;
        float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw); var strips = Math.Max(1, (int)MathF.Round((hi - lo) / StripGap) + 1); var gap = strips > 1 ? (hi - lo) / (strips - 1) : 0;
        for (var j = 0; j < strips; j++)
        {
            var along = strips > 1 ? lo + j * gap : (lo + hi) / 2; // across -half .. half at this along, turned into the world
            float x0 = s.X - half * c + along * n, z0 = s.Z + half * n + along * c, x1 = s.X + half * c + along * n, z1 = s.Z - half * n + along * c;
            GroundScoop(x0, z0, x1, z1, by, false, Side.Humans);
        }
    }

    /// <summary>Burns, for a row with scorch 2 or more (the Deep shaft): a spoil heap behind it each time it burns, at most 12, in rows going back.</summary>
    private void Spoil(Structure s, BattleData.BuildingData d, int n)
    {
        if (d.Scorch < 2 || n > 12 || _field.Land is null) return; var k = n - 1; float c = MathF.Cos(s.Yaw), sn = MathF.Sin(s.Yaw);
        float across = (k % 4 - 1.5f) * 4.2f, along = -(d.HalfDeep + 4 + k / 4 * 4.5f); // behind it, in its own frame
        GroundMound(s.X + across * c + along * sn, s.Z - across * sn + along * c, 2.6f, 0.9f, Side.Humans);
    }

    // ---- B28: back to the ship

    /// <summary>Labour Dir 4: labourer place u walks back to the ship to sleep (his load set down, his job let go). Nothing while the ship is down.</summary>
    private void TieAboard(int u)
    {
        var h = _haul; if (_w is not { Ship: { } ship } || !ship.Stands || (uint)u >= (uint)Math.Min(WorkerSlots, h.Tie.Length)) return; if (h.TieHow[u] == TieSleep) return;
        FreeFor(u, -1); h.Tie[u] = ship.Number; h.TieHow[u] = TieSleep; var (x, z) = AboardAt(ship); h.TieX[u] = x; h.TieZ[u] = z; Toward(FirstWorker + u, x, z);
    }

    /// <summary>Where the ship sets its new labourers down (StepLine): there they go back in.</summary>
    private static (float X, float Z) AboardAt(Structure ship) => (ship.X - 30, ship.Z - 8);

    /// <summary>StepTies, once a second, for a labourer sent back to the ship: there, he is gone (not dead: no body, no count of the fallen), his bed free; on the way, he walks on
    /// (again after running from bugs). The ship down: he goes back to the share.</summary>
    private void GoesAboard(int u)
    {
        var h = _haul; var i = FirstWorker + u; ref var b = ref _b[i]; if (_w is not { Ship: { } ship } || !ship.Stands) { Untie(u); return; } var (x, z) = AboardAt(ship);
        float dx = b.X - x, dz = b.Z - z; if (dx * dx + dz * dz > 4 * 4) { if (!HandFleeing(u) && _task[i].Duty != Duty.Go) Toward(i, x, z); return; }
        FreeFor(u, -1); if (_handDigs[u] != -1) LetGo(u); if (h.WorksAt[u] >= 0) Unwork(u); NoTie(u); TakeOff(i);
        var q = _squads[b.Group]; _b[i] = Nobody(b.Id, b.Group, b.Slot, Side.Humans); _s[i].Alive = false; _s[i].Gone = true; _hashCell[i] = -1; _aside[i] = 0; _task[i] = new Task { Node = -1, Other = -1 };
        if (q.Leader == i || q.OldLeader == i) { var lead = q.First; for (var m = q.First; m < q.First + q.Count; m++) if (_b[m].Able) { lead = m; break; } q.Leader = q.OldLeader = lead; }
    }
}
