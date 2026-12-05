using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Building, making people, research, hurting buildings, winning and losing. TRACK "build" OWNS THIS FILE AND MAY SPLIT IT.
// STAND-IN so far: a plan rises by itself, without Engineers; banks are there at once; walls are hurt by simple rules; "Fill a squad" does nothing.
// Real already: where things may stand, paying, the queue, both endings.
public sealed partial class BattleSim
{
    // ---- Orders of the war. Give has asked the door already and mixed the order into the battle's number.

    private void GiveWar(in Told o)
    {
        var w = _w!; var ours = Find(o.Group) is { Side: Side.Humans } f ? f : null; switch (o.Kind)
        {
            case OrderKind.Build: { var g = CanBuild(o); if (!g.Can || !g.CanPay || _d.Buildings[o.What].Whose != Side.Humans) return; var d = _d.Buildings[o.What]; if (d.Does == Purpose.Bank) { Banks(o); return; } if (Room() && Pay(Side.Humans, d.Cost)) Place(o.What, o.X, o.Z, Faces(o), 0); break; }
            case OrderKind.Remove: { if (ours is null || ours == w.Ship || ours.Ruin) return; PayBack(Side.Humans, KindOf(ours).Cost, ours.Built < 1 ? 1 : _d.Builders.TakenDown); Wreck(ours); break; }
            case OrderKind.First: { if (ours is null) return; foreach (var x in w.Buildings) if (x.Side == Side.Humans) x.First = false; ours.First = o.What != 0; break; }
            case OrderKind.Make: { if (ours is null || KindOf(ours).Does != Purpose.Headquarters || (uint)o.What >= (uint)_d.Makes.Length || _d.Makes[o.What].At != KindOf(ours).Name || ours.Queue.Count >= 40) return; if (_d.Makes[o.What].Made == Made.Research && (w.Known.Contains(_d.Makes[o.What].Name) || ours.Queue.Contains(o.What))) return; ours.Queue.Add(o.What); break; }
            case OrderKind.Unmake: { if (ours is null || (uint)o.What >= (uint)ours.Queue.Count) return; if (o.What == 0) { if (ours.Paid) PayBack(Side.Humans, _d.Makes[ours.Queue[0]].Cost); ours.Paid = false; ours.Part = 0; } ours.Queue.RemoveAt(o.What); break; }
            case OrderKind.Switch: { if (ours is null || o.What >= _d.Recipes.Length || o.What >= 0 && _d.Recipes[o.What].At != KindOf(ours).Name) return; ours.Recipe = Math.Max(-1, o.What); ours.Work = 0; break; }
            case OrderKind.Rally: if (ours is not null) { ours.RallyX = o.X; ours.RallyZ = o.Z; } break;
            case OrderKind.Want: if (ours is not null) ours.Keep = Math.Clamp(o.What, 0, 100) / 100f; break;
            case OrderKind.Mend: break;
        }
    }

    private static float Faces(in Told o) => (o.ToX - o.X) * (o.ToX - o.X) + (o.ToZ - o.Z) * (o.ToZ - o.Z) > 1 ? MathF.Atan2(o.ToX - o.X, o.ToZ - o.Z) : -MathF.PI / 2;

    public BuildGuess CanBuild(in Told o)
    {
        if (_w is null || (uint)o.What >= (uint)_d.Buildings.Length || !float.IsFinite(o.X + o.Z + o.ToX + o.ToZ)) return new BuildGuess(false, "Nothing like that", -1, 0, false); var d = _d.Buildings[o.What]; var pay = CanPay(d.Whose, d.Cost); BuildGuess No(string why) => new(false, why, -1, d.Seconds, pay);
        if (!d.CanBuild) return No("That can't be built"); if (!Unlocked(d.Needs)) return No("First: " + LockOf(d.Needs)); if (d.Does == Purpose.Bank) return new BuildGuess(true, "", -1, d.Seconds * MathF.Max(2, Vector2.Distance(new(o.X, o.Z), new(o.ToX, o.ToZ))), true); if (!Room()) return No("No more buildings fit"); if (!_g.Fits(Box(d, o.X, o.Z, Faces(o)), _d.Builders.Steep, out var why)) return No(why);
        foreach (var s in _w.Buildings) { if (s.Ruin) continue; var k = KindOf(s); var r = MathF.Max(k.HalfWide, k.HalfDeep) + MathF.Max(d.HalfWide, d.HalfDeep) + 1.5f; if ((s.X - o.X) * (s.X - o.X) + (s.Z - o.Z) * (s.Z - o.Z) < r * r) return No("Too near to another building"); }
        var patch = -1; if (d.Does == Purpose.Mine) { patch = PatchAt(o.X, o.Z, d.Reach); if (patch < 0) return No("There is no ore here"); } return new BuildGuess(true, "", patch, d.Seconds, pay);
    }

    private void Banks(in Told o)
    {
        var a = new Vector2(o.X, o.Z); var b = new Vector2(o.ToX, o.ToZ); var n = Math.Clamp((int)(Vector2.Distance(a, b) / 2), 1, 40); var d = _d.Builders;
        for (var i = 0; i <= n; i++) { var p = Vector2.Lerp(a, b, i / (float)n); _g.Mound(p.X, p.Y, d.BankRadius, d.BankHeight); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Mound, p.X, p.Y, d.BankHeight, default, d.BankRadius)); }
    }

    private void StepBuilding() { foreach (var s in _w!.Buildings) if (s.Built < 1 && !s.Ruin) { s.Built = MathF.Min(1, s.Built + Dt / MathF.Max(0.1f, KindOf(s).Seconds)); if (s.Built >= 1) Finish(s); } }

    /// <summary>What an engineer is asked to do instead of holding his place (his group's thinking, every 5 ticks). True: he has been given a <see cref="Duty.Build"/>.</summary>
    private bool Builds(int i, ref Body b, ref Task t, Squad q) => false;
    /// <summary>A man with <see cref="Duty.Build"/> (his own thinking; writes only himself and his deeds). False: he does as ordinary.</summary>
    private bool Building(int i, ref Body b, Squad q, ref Task t, FxList fx) => false;

    /// <summary>A <see cref="FxKind.Labour"/> is carried out: the building grows or is mended. One thread.</summary>
    private void Laboured(in Fx f) { }

    // ---- People, trucks, research

    private string WhyNot(int make)
    {
        var m = _d.Makes[make]; var w = _w!; if (m.Made == Made.Research && w.Known.Contains(m.Name)) return "Known"; if (m.Made == Made.Truck && TrucksFull(out var full)) return full; /* works: the 80 trucks */ if (m.Made is Made.Squad or Made.Engineers) { var room = false; for (var k = 0; k < Infantry && !room; k++) room = _squads[k].Used == 0 || Empty(_squads[k].First, _squads[k].Count); if (!room) return "No more squads fit into this war"; }
        if (m.Made == Made.Officer && !OfficerWanted()) return "Every squad has an officer already"; // hands: refused before the price is taken
        var side = m.At == "hive" ? Side.Bugs : Side.Humans; for (var g = 1; g < WarState.Goods; g++) if (m.Cost[(Good)g] > Stored(side, (Good)g)) return $"Not enough {NameOf((Good)g).ToLowerInvariant()}"; return "";
    }

    private void StepMaking()
    {
        var s = _w!.Ship; if (s.Queue.Count == 0 || s.Ruin) return; var m = _d.Makes[s.Queue[0]]; if (!s.Paid) { if (_tick % 10 != 0 || WhyNot(s.Queue[0]) != "" || !Pay(s.Side, m.Cost)) return; s.Paid = true; s.Part = 0; }
        s.Part += Dt / MathF.Max(0.1f, m.Seconds); if (s.Part < 1) return; s.Queue.RemoveAt(0); s.Paid = false; s.Part = 0; float x = s.X - 30, z = s.Z; switch (m.Made)
        {
            case Made.Squad or Made.Engineers: { var k = RaiseSquad(m.Made == Made.Engineers ? Trade.Engineers : Trade.Soldiers, m.Made == Made.Engineers ? 4 : _d.Squads.Size, x, z); if (k >= 0) Send(_squads[k], Order.Reinforce, s.RallyX, s.RallyZ); Tell(NewsKind.Good, m.Shown + " ready", x, z); break; }
            case Made.Worker: for (var n = 0; n < 4; n++) RaiseHand(Trade.Workers, x + n, z - 8); break;
            case Made.Officer: Commission(x, z); break;
            case Made.Truck: RaiseHand(Trade.Trucks, x, z + 10); break;
            case Made.Research: _w.Known.Add(m.Name); Tell(NewsKind.Good, "Known now: " + m.Shown, s.X, s.Z); break;
        }
    }

    // ---- Walls that can be hurt

    /// <summary>A building loses health. Pen against its armour decides how much of the damage counts. From: the body that did it, or -1. One thread.</summary>
    private void HurtWall(int slot, float damage, float x, float z, float pen, int from, float at)
    {
        var w = _w!; if ((uint)slot >= (uint)w.Buildings.Count) return; var s = w.Buildings[slot]; if (s.Ruin) return; var d = KindOf(s); var mine = from >= 0 ? _b[from].Side : Side.Nobody; if (mine == s.Side) return; s.Hp -= damage * Math.Clamp(0.55f + (pen - d.Armour) * 0.25f, 0.02f, 1);
        if (_tick - s.HurtAt > 600 && s.Side == Side.Humans) Tell(s == w.Ship ? NewsKind.Alarm : NewsKind.Bad, s == w.Ship ? "The ship is under attack" : d.Shown + " is under attack", s.X, s.Z); s.HurtAt = _tick; Fought(x, z); _w!.Squares.Heat(x, z, _tick + 200); if (s.Side == Side.Bugs && mine == Side.Humans) Woken(s.X, s.Z); if (s.Hp <= 0) Wreck(s);
    }

    /// <summary>A round met something hard there: perhaps an enemy wall. Any thread: only a deed.</summary>
    private void WallHit(int i, float x, float z, float damage, float pen, float at, FxList fx)
    {
        if (MathF.Abs(x) >= _g.Half - 1 || MathF.Abs(z) >= _g.Half - 1) return; var o = _g.OwnerAt(x, z); if (o == 0 || _w!.Buildings[o - 1].Side == _b[i].Side) return; ref var f = ref fx.Add(FxKind.Wall, i); f.P = o - 1; f.Q = damage; f.Y = pen; f.X = x; f.Z = z; f.At = at;
    }

    /// <summary>A burst beside walls: the nearer the edge, the worse.</summary>
    private void BlastWalls(float x, float z, float damage, float pen, float near, int by, float at)
    {
        foreach (var s in _w!.Buildings)
        {
            if (s.Ruin) continue; var d = KindOf(s); float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw), dx = x - s.X, dz = z - s.Z, u = MathF.Max(0, MathF.Abs(dx * c - dz * n) - d.HalfWide), v = MathF.Max(0, MathF.Abs(dx * n + dz * c) - d.HalfDeep), e = MathF.Sqrt(u * u + v * v); if (e < near) HurtWall(s.Slot, damage * (1 - 0.65f * e / near), x, z, pen, by, at);
        }
    }

    /// <summary>A man whose squad was told to attack a building, with no bug to shoot at. Any thread: only himself and deeds.</summary>
    private void AimsAtWall(int i, ref Body b, Squad q, BattleData.Weapon w, FxList fx) { }

    /// <summary>A bug with no person near and an enemy wall before it cuts at that. True: that was its tick.</summary>
    private bool Gnaws(int i, ref Body b, Household h, ref Task t, BattleData.KindData k, FxList fx)
    {
        if (!h.Awake || t.Duty != Duty.Attack) return false; float s = MathF.Sin(b.Yaw), c = MathF.Cos(b.Yaw), r = k.Radius + k.Reach + 0.7f; var o = _g.OwnerAt(b.X + s * r, b.Z + c * r); if (o == 0 || _w!.Buildings[o - 1].Side == Side.Bugs) return false;
        Move(i, ref b, 0, 0, false); if (b.Cool > 0) { if (b.Act != Act.Strike || b.ActTime > 0.8f) Do(ref b, Act.Idle); return true; }
        b.Cool = k.Pause * b.Dice.Range(0.8f, 1.3f); b.Act = Act.Strike; b.ActTime = 0; ref var f = ref fx.Add(FxKind.Wall, i); f.P = o - 1; f.Q = k.Strike; f.Y = k.Front + 4; f.X = b.X + s * r; f.Z = b.Z + c * r; f.At = 0.4f; return true;
    }

    /// <summary>A war ends when a headquarters falls, and by nothing else.</summary>
    private BattleEnd EndOfWar => _w!.Hive.Ruin ? BattleEnd.Won : _w.Ship.Ruin ? BattleEnd.Lost : BattleEnd.None;

    /// <summary>Where a squad falls back to: the nearest depot on its way home, or the ship.</summary>
    private Vector2 Rear(Squad q)
    {
        var w = _w!; var ship = new Vector2(w.Ship.X, w.Ship.Z); var here = new Vector2(q.X, q.Z); var best = ship - new Vector2(40, 0); var bd = 1e9f;
        foreach (var s in w.Buildings) { if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does != Purpose.Depot) continue; var at = new Vector2(s.X, s.Z); var d = Vector2.Distance(at, here); if (d > 25 && d < bd && Vector2.Distance(at, ship) < Vector2.Distance(here, ship)) { bd = d; best = at - new Vector2(10, 0); } } return best;
    }

    /// <summary>Numbers changed while the war goes on: buildings keep their share of health. Goods in stores stay as they are.</summary>
    private void ChangeWar(BattleData was, BattleData to) { foreach (var s in _w!.Buildings) { float a = was.Buildings[s.Kind].Health, b = to.Buildings[s.Kind].Health; if (a != b) s.Hp *= b / MathF.Max(1, a); } }
}
