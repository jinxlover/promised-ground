using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.5 (v035-siege, C13; E:/Dirtside-data/v035-prep/plan-v035-siege.md 1): buildings of ours that burn. Owned by v035-siege.
// A building of ours (Burnable) catches fire when any fire on the ground touches its box (a Flame bug's, a Sower rocket's, an orbit shell's or bomb's: ours light ours too),
// when our own burner's gout lands on it (CatchIn, from Torch), when a bug's flame burns it, or when a hit leaves it under burning.catchUnder of its health (Caught, from HurtWall).
// Alight it loses burning.hurt of its whole health a second, keeps one fire on itself (a Blaze: men and bugs standing in it burn, as in any fire; the Fire happening draws it every
// burning.every seconds), and every burning.spreadEvery seconds may light a neighbour of ours within burning.spread m (burning.spreadChance). It burns until Engineers or labourers
// beat it out (BeatOut, MendBy's first line: burning.beatSeconds team-seconds); idle teams go to fires first (Wants, Choose), and free labourers within burning.callReach come
// (FireGangs, from HandsDig). One that falls alight falls Burnt: a charred ruin (FellBurning; the picture reads PlaceView.Charred).
// Hooks (Battle/BattleSim.V035.cs): StepBurning, Caught, BeatOut, FellBurning. One thread (the war's step); nothing is made per tick.
public sealed partial class BattleSim
{
    private BattleData.BurningData Bu => _d.Burning ?? NoBurning; private static readonly BattleData.BurningData NoBurning = new();

    /// <summary>A building's own fire is a Blaze whose By is -2 - its Number (never a body: every reader of By asks for one inside the bodies first), so it is found again each
    /// second, and the catch test leaves it out (a burning building spreads only by burning.spreadChance).</summary>
    private static int BlazeOf(Structure s) => -2 - s.Number;
    private static bool OwnBlaze(in Blaze f) => f.By <= -2;
    /// <summary>Burning (BattleSim.Fires.cs): a man inside the building whose own fire this is (a garrison at its ports, a wounded man in its bed) is not burnt by it.</summary>
    private static bool InOwnFire(in Blaze f, in Body b) => f.By <= -2 && b.Within == -2 - f.By && InBuilding(b);

    /// <summary>A building of ours that can burn: standing (built), not the ship or a section of it (iron hulls), not a line, a pile, a crate, a mine belt, a pit (gun pits, Sky guns,
    /// Gun nests are sandbags and earth), a gate (part of its wall) or a squad's foxhole.</summary>
    private bool Burnable(Structure s)
    {
        if (s.Side != Side.Humans || s.Ruin || s.Built < 1 || s.Fox >= 0 || Fixed(s)) return false; var d = KindOf(s);
        return d.HalfWide > 0 && !Lined(d) && d.Does is not (Purpose.Headquarters or Purpose.Pile or Purpose.Crate or Purpose.KitCrate or Purpose.Mines or Purpose.Gun or Purpose.SkyGun
            or Purpose.GunNest or Purpose.Gate or Purpose.Bank or Purpose.Trench or Purpose.Burrow or Purpose.Cradle);
    }

    /// <summary>It catches fire (if it can and isn't alight already). Its fire is laid and drawn at the next second's step.</summary>
    private void Catch(Structure s)
    {
        if (s.Alight > 0 || !Burnable(s) || s.Hp <= 0) return; s.Alight = 1e-3f; s.Beat = 0;
    }

    /// <summary>Our burner's gout lands at x, z, radius r (Torch): every building of ours whose box it meets catches. It does them no harm by itself (HurtWall spares our own).</summary>
    private void CatchIn(float x, float z, float r)
    {
        if (_w is not { } w || r <= 0) return;
        for (var k = 0; k < w.Buildings.Count; k++)
        {
            var s = w.Buildings[k]; if (s.Side != Side.Humans || s.Ruin || s.Alight > 0) continue; var d = KindOf(s); var big = MathF.Max(d.HalfWide, d.HalfDeep) * 1.42f + r;
            if (MathF.Abs(s.X - x) > big || MathF.Abs(s.Z - z) > big || !Burnable(s) || Edge(s, x, z, out _) > r) continue; Catch(s);
        }
    }

    /// <summary>HurtWall, after the damage landed: a building of ours still standing catches when flame hurt it, or when the hit left it under burning.catchUnder of its health.</summary>
    partial void Caught(Structure s, bool flame)
    {
        if (s.Side != Side.Humans || s.Alight > 0 || s.Hp <= 0 || !Burnable(s)) return;
        if (flame || s.Hp < FullHp(s) * Math.Clamp(Bu.CatchUnder, 0, 1)) Catch(s);
    }

    /// <summary>MendBy's first line: work on a burning building goes to the fire (team-seconds into Beat); at burning.beatSeconds it is out, and its fire on the ground dies down.</summary>
    partial void BeatOut(Structure s, float team, ref bool done)
    {
        if (s.Alight <= 0 || team <= 0) return; done = true; s.Beat += team; if (s.Beat < MathF.Max(0.1f, Bu.BeatSeconds)) return;
        PutOut(s, Bu.Embers);
    }

    /// <summary>Its fire is out: no longer alight; its Blaze on the ground burns on for at most last seconds, then goes (Air).</summary>
    private void PutOut(Structure s, float last)
    {
        s.Alight = 0; s.Beat = 0; var now = _tick * Dt; var me = BlazeOf(s);
        for (var c = 0; c < _fireN; c++) if (_fires[c].By == me) _fires[c].Until = MathF.Min(_fires[c].Until, now + MathF.Max(0, last));
    }

    /// <summary>Wreck, before its Burnt line: a building that falls alight falls Burnt (a charred ruin), unless it was taken down quietly. Either way it no longer burns.</summary>
    partial void FellBurning(Structure s, bool quiet)
    {
        if (s.Alight <= 0) return; if (!quiet) s.Burnt = true; PutOut(s, Bu.Ashes);
    }

    /// <summary>Once a second (Step035, unless our side is frozen): fire on the ground catches ours; each building alight burns, keeps its fire, is drawn burning and may light a neighbour.</summary>
    partial void StepBurning()
    {
        if (_w is not { } w) return; var bu = Bu; var now = _tick * Dt; Air(now);
        if (_fireN > 0) CatchFromFires(w, now);
        var every = Math.Max(1, (int)MathF.Round(bu.Every)); var spreadEvery = Math.Max(1, (int)MathF.Round(bu.SpreadEvery)); var hurt = Math.Clamp(bu.Hurt, 0, 1);
        for (var k = 0; k < w.Buildings.Count; k++)
        {
            var s = w.Buildings[k]; if (s.Alight <= 0) continue;
            if (!Burnable(s)) { PutOut(s, bu.Ashes); continue; } // no longer one that burns (taken down, a ruin): out
            var fresh = s.Alight < 1; s.Alight = MathF.Floor(s.Alight) + 1; var d = KindOf(s); var n = (int)s.Alight;
            KeepBlaze(s, d, now);
            if (fresh || n % every == 0) { var wide = MathF.Max(d.HalfWide, d.HalfDeep) * MathF.Max(0.2f, bu.Reach) * 2; _h.Add(new Happening(HappeningKind.Fire, 0, -1, -1, (ushort)Math.Clamp(every + 1, 1, 600), s.X, s.Z, 0, default, wide)); } // the flames and smoke (the Fire happening), drawn again before they die down
            s.Hp -= FullHp(s) * hurt; if (s.Hp <= 0) { s.Hp = 0; Wreck(s); continue; } // burnt down: a charred ruin (FellBurning)
            if (!fresh && n % spreadEvery == 0 && bu.Spread > 0 && bu.SpreadChance > 0) Spread(w, s, d, bu);
        }
    }

    /// <summary>Every fire on the ground (not a building's own) whose ring meets the box of a building of ours catches it.</summary>
    private void CatchFromFires(WarState w, float now)
    {
        for (var k = 0; k < w.Buildings.Count; k++)
        {
            var s = w.Buildings[k]; if (s.Side != Side.Humans || s.Ruin || s.Alight > 0 || s.Built < 1) continue; var d = KindOf(s); var big = MathF.Max(d.HalfWide, d.HalfDeep) * 1.42f; var any = false;
            for (var c = 0; c < _fireN && !any; c++)
            {
                ref readonly var f = ref _fires[c]; if (f.Until <= now || OwnBlaze(f)) continue; var reach = big + f.R; if (MathF.Abs(s.X - f.X) > reach || MathF.Abs(s.Z - f.Z) > reach) continue;
                any = Burnable(s) && Edge(s, f.X, f.Z, out _) <= f.R && FireTakes(s, f.X, f.Z, f.R) /* v0310-hangar: earth walls; only its store burns */;
            }
            if (any) Catch(s);
        }
    }

    /// <summary>A burning building keeps one fire on itself, renewed each second: radius burning.reach of its smaller half size, so the men beating it out (round its walls, Spot)
    /// stand outside it; bugs and men who walk into it burn as in any fire (flame.hot), but not the men inside it (its garrison, its wounded in their beds: Burning, InOwnFire):
    /// they are hurt when it falls, as with any building. A full list gives the place of the fire that goes out first, as LeaveFire.</summary>
    private void KeepBlaze(Structure s, BattleData.BuildingData d, float now)
    {
        var me = BlazeOf(s); var until = now + MathF.Max(1.1f, Bu.Hold); // burning.hold: renewed each second, so it never goes out between
        for (var c = 0; c < _fireN; c++) if (_fires[c].By == me) { _fires[c].Until = until; return; }
        var r = MathF.Max(0.5f, MathF.Min(d.HalfWide, d.HalfDeep > 0 ? d.HalfDeep : d.HalfWide) * MathF.Max(0, Bu.Reach)); var fire = new Blaze { X = s.X, Z = s.Z, R = r, Until = until, Hot = MathF.Max(0, _d.Flame.Hot), All = true, By = me };
        if (_fireN < _fires.Length) { _fires[_fireN++] = fire; return; }
        var soonest = 0; for (var i = 1; i < _fireN; i++) if (_fires[i].Until < _fires[soonest].Until) soonest = i; _fires[soonest] = fire; FiresLost++;
    }

    /// <summary>The fire may leap: each building of ours not alight whose box lies within burning.spread m of this one's catches with chance burning.spreadChance (the war's dice).</summary>
    private void Spread(WarState w, Structure s, BattleData.BuildingData d, BattleData.BurningData bu)
    {
        var far = MathF.Max(0, bu.Spread) + MathF.Max(d.HalfWide, d.HalfDeep); var chance = Math.Clamp(bu.SpreadChance, 0, 1);
        for (var k = 0; k < w.Buildings.Count; k++)
        {
            var o = w.Buildings[k]; if (o == s || o.Side != Side.Humans || o.Ruin || o.Alight > 0 || o.Built < 1) continue; var od = KindOf(o); var reach = far + MathF.Max(od.HalfWide, od.HalfDeep) * 1.42f;
            if (MathF.Abs(o.X - s.X) > reach || MathF.Abs(o.Z - s.Z) > reach || !Burnable(o) || Edge(o, s.X, s.Z, out _) > far) continue;
            if (_dice.Chance(chance)) Catch(o);
        }
    }

    // ---- Labourers come to fires (from HandsDig, after the outlines and before Deconstruct)

    /// <summary>Once a second: to each building of ours alight, free labourers within burning.callReach go in a gang (builders.handsPerGang), round its walls, and beat it out
    /// (their work reaches MendBy, which beats the fire first). When it is out they are let go (HandsDig's keep, <see cref="FireKeeps"/>).</summary>
    private void FireGangs(int gang)
    {
        if (_w is not { } w) return; var reach = MathF.Max(0, Bu.CallReach); if (reach <= 0) return;
        foreach (var s in w.Buildings)
        {
            if (s.Alight <= 0 || s.Doomed || !Burnable(s)) continue; var on = HandsOn(s.Number);
            while (on < gang) { var u = FreeHandNear(new Vector2(s.X, s.Z), reach); if (u < 0) break; _handDigs[u] = s.Number; _handStretch[u] = -1; on++; }
            var m = 0; for (var u = 0; u < WorkerSlots; u++) if (_handDigs[u] == s.Number && !Tied(u)) HandTo(u, Spot(s, m++ + u, null), s.Slot);
        }
    }

    /// <summary>The free labourer (FreeHand: nothing carried, no works, no job) nearest p within reach m; -1: none. Carriers are not taken off their loads for a fire.</summary>
    private int FreeHandNear(Vector2 p, float reach)
    {
        var best = -1; var bd = reach * reach;
        for (var u = 0; u < WorkerSlots; u++) { if (!FreeHand(u)) continue; ref var b = ref _b[FirstWorker + u]; var d = Vector2.DistanceSquared(new(b.X, b.Z), p); if (d <= bd) { bd = d; best = u; } }
        return best;
    }

    /// <summary>HandsDig's keep: a labourer sent to a fire stays while it burns.</summary>
    private static bool FireKeeps(Structure s) => s.Alight > 0 && s.Built >= 1 && s.Long <= 0 && !s.Doomed;
}
