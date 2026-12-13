using Dirtside.Sim.Save;

namespace Dirtside.Sim.Battle;

// Medics carry gassed sleepers and the badly wounded to a hospital (the medics track; Build 5, item 25 and critic C2: the men track).
// v0.3.9 (v039-medics): who goes for whom, the stretcher, the ship's bay and the man who lies there are in BattleSim.War.Rescue.cs; here are the hospitals themselves.
// A medic, when no bugs have been within medics.danger for medics.calm seconds, goes for the nearest of ours lying asleep from gas, or lying bandaged with a heavy wound
// (Body.Heavy; never one still bleeding: he would die on the way), within medics.reach and not inside a danger (BattleSim.SelfCare.cs); picks him up, carries him to the nearest
// standing hospital with a free bed and puts him in. A sleeper wakes after medics.wake seconds there; a wounded man is healed after medics.heal: full health, his count of wounds
// cleared. He comes out at the door and walks back to his squad. Squads grow back ONLY this way (the owner: "Fill a squad" is gone). v0.3.9 (v039-chain, the owner: "they rejoin as
// soldiers"): if nobody else of his squad stands, a soldier keeps his place, kit and rank and forms up in the hospital's yard: the nearest sergeant with room, or a reserve
// (FormUp, BattleSim.War.Chain.cs); Engineers go to the ship's meeting point. No hospital: they lie where they fell; a bandaged heavy wound bleeds out over medics.heavyBleed (BattleSim.Men.cs).
// A hospital that falls puts its sleepers out at the door, still asleep. Who goes for whom, lifting and letting in are decided once a second on one thread
// (StepMedics); the medic only walks there (MedicDuty, every tick, writing only himself).
public sealed partial class BattleSim
{
    /// <summary>By body (ours, below FirstBug): the sleeper this medic goes for or carries, -1; and the hospital (its place in the war's list) he carries him to, -1.</summary>
    private int[] _medicFor = [], _medicWard = [];
    /// <summary>By body: seconds since a bug was last within medics.danger of this medic.</summary>
    private float[] _medicCalm = [];
    /// <summary>What the ship's Why line about sleepers last said: 0 nothing, else 2 x sleepers, + 1 when hospitals stand but are full.</summary>
    private int _wardWhy;
    private const string NoHospital = "No hospital: ", WardsFull = "Hospitals full: ";
    /// <summary>By body (ours): only from a save older than v0.3.9, where a healed man with no squad waited for a worker's place: he forms up as a soldier now. Never set any more.</summary>
    private bool[] _toWorker = [];
    /// <summary>Waiting to be carried in: asleep from gas, or bandaged with a heavy wound; outside, not riding, not already carried by a bug.</summary>
    private static bool WaitsForMedic(in Body b) => b.Side == Side.Humans && b.Alive && !b.Gone && b.Within < 0 && !b.Riding && (b.Asleep || b.Down && b.Stable && b.Heavy);
    /// <summary>Lying in a hospital's bed.</summary>
    private bool InWard(in Body b) => b.Within >= 0 && InBuilding(b) && _w is not null && Find(b.Within) is { } s && KindOf(s).Does == Purpose.Hospital;

    /// <summary>Once a second, one thread (from <see cref="StepWar"/>): sleepers in hospitals, and which medic goes for whom.</summary>
    private void StepMedics()
    {
        var w = _w!; var m = _d.Medics; var n = FirstBug;
        if (_medicFor.Length != n) { _medicFor = new int[n]; _medicWard = new int[n]; _medicCalm = new float[n]; Array.Fill(_medicFor, -1); Array.Fill(_medicWard, -1); }
        CareSize(n); if (_toWorker.Length != n) _toWorker = new bool[n];
        for (var i = 0; i < n; i++) if (_toWorker[i]) { _toWorker[i] = false; if ((uint)_b[i].Group < (uint)Infantry && _squads[_b[i].Group] is { Trade: Trade.Soldiers } q && Standing(q) == 1 && ChainMay(q)) ToYard(q, null, false); }
        // The hospitals: who wakes, who is let out, and what a fallen one puts out at its door.
        var beds = 0; var standing = false; for (var bi = 0; bi < w.Buildings.Count; bi++) { var s = w.Buildings[bi]; /* v0.3.6 (contract, D01): by index, as WakeUp gives an order */ if (s.Side != Side.Humans || s.Men is null || KindOf(s).Does != Purpose.Hospital) continue; WardSecond(s, m); if (s.Stands) { standing = true; beds += s.Men.Length - s.Held; } }
        BaySecond(n, m); StepCare(n, beds); SquadMedics();
        var waiting = 0; var wounded = 0; for (var i = 0; i < n; i++) { ref var b = ref _b[i]; if (WaitsForMedic(b) && !_inBay[i]) { waiting++; if (!b.Asleep) wounded++; } }
        ShipWhy(w.Ship, waiting - wounded, wounded, standing, beds);
    }

    /// <summary>The hospital to carry to: the one already chosen while it stands with a bed free, else the nearest such. Null: none.</summary>
    private Structure? WardFor(int slot, float x, float z)
    {
        var w = _w!; if ((uint)slot < (uint)w.Buildings.Count && w.Buildings[slot] is { Stands: true, Men: { } men } s && s.Side == Side.Humans && s.Held < men.Length && KindOf(s).Does == Purpose.Hospital) return s;
        Structure? best = null; var bd = float.MaxValue; foreach (var o in w.Buildings) { if (o.Side != Side.Humans || !o.Stands || o.Men is null || o.Held >= o.Men.Length || KindOf(o).Does != Purpose.Hospital) continue; float dx = o.X - x, dz = o.Z - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = o; } } return best;
    }

    /// <summary>A hospital's beds, once a second. Standing: each one's time there grows; a sleeper wakes at medics.wake, a wounded man is healed at medics.heal, and comes out.
    /// Fallen: everybody out at the door, still asleep or still wounded (and fetched again).</summary>
    private void WardSecond(Structure s, BattleData.MedicsData m)
    {
        var men = s.Men!; var held = 0;
        for (var k = 0; k < men.Length; k++)
        {
            var v = men[k]; if (v < 0) continue; if ((uint)v >= (uint)_b.Length) { men[k] = -1; continue; } ref var b = ref _b[v];
            if (!b.Alive || b.Gone || b.Within != s.Number) { men[k] = -1; continue; } // taken out by somebody else (the bunkers' Evict), or died there
            if (!s.Stands || !b.Asleep && !b.Down) { OutAtDoor(ref b, s, k); men[k] = -1; continue; } // fallen: out still asleep or wounded; woken by other means: out awake
            b.Work += 1;
            if (b.Asleep && b.Work >= m.Wake && (b.Down || (b.PartsLost & LimbBits) != 0)) { b.Asleep = false; b.Gassed = 0; b.Down = true; b.Work = 0; held++; continue; } // v031-melee (review): a sleeper who is also wounded or torn wakes in his bed and stays to be healed
            if (b.Work >= (b.Asleep ? m.Wake : (b.PartsLost & LimbBits) != 0 ? m.LimbHeal : m.Heal)) { WakeUp(v, ref b, s, k); men[k] = -1; continue; } held++; // v031-melee (plan 07 B.6): a lost limb takes medics.limbHeal
        }
        s.Held = held;
    }

    /// <summary>A sleeper is carried in: he lies in the first free bed, inside the building. False: no bed (Held said there was one; somebody else's Evict may leave it so), and nothing changed.</summary>
    private bool Admit(Structure s, int v)
    {
        var men = s.Men!; var bed = Array.IndexOf(men, -1); if (bed < 0) return false; ref var b = ref _b[v]; b.Carrier = -1; men[bed] = v; s.Held++;
        b.Within = s.Number; b.Port = bed; b.Where = 3; b.Work = 0; var (x, z) = BedAt(s, bed, men.Length); LayAt(ref b, x, z); Tally.Rescued++; return true;
    }

    /// <summary>He wakes, or is healed, in hospital: up at the door, and back to his squad. A wounded man comes out whole, his count of wounds cleared (a hospital's cure; a field bandage keeps it).
    /// If nobody else of his squad stands, a soldier forms up in the yard (v0.3.9, v039-chain) and the others' squad is sent to the ship's meeting point.</summary>
    private void WakeUp(int v, ref Body b, Structure s, int bed)
    {
        OutAtDoor(ref b, s, bed); Mended(v, ref b); Rejoins(b, s);
    }

    /// <summary>He wakes or is whole again, in a ward or the ship's bay (v0.3.9, v039-medics).</summary>
    private void Mended(int v, ref Body b)
    {
        var cured = !b.Asleep; if (cured) SavedOne(); /* v0.1.2 (app): records */ b.Asleep = false; b.Down = false; b.Stable = false; b.Heavy = false; b.Gassed = 0; b.Bleed = 0; b.Work = 0; b.Nerve = MathF.Max(b.Nerve, 55); b.Broken = false; Do(ref b, Act.Idle);
        if (cured) { b.Hp = b.Full; b.Downs = 0; b.PartsLost &= unchecked((ushort)~0x1F); b.Leg = 0; b.Marks = BodyMarks.None; /* no bandage, no limp */ } else b.Hp = MathF.Max(b.Hp, b.Full * _d.People.BackHealth); // v031-melee (plan 07 B.6): he comes out whole and armed (his weapon and four limbs)
        if ((uint)v < (uint)_sgSelf.Length) _sgSelf[v] = 0;
    }

    /// <summary>Back to his squad; alone, a soldier forms up in this hospital's yard (the ship: the nearest yard or its meeting point), the others go to the ship's meeting point.</summary>
    private void Rejoins(in Body b, Structure s)
    {
        if ((uint)b.Group >= (uint)Infantry) return; var q = _squads[b.Group];
        if (Standing(q) > 1) return; if (ChainMay(q)) { FormUp(q, s); return; } if (_w!.Ship is not { } ship) return; var edge = _g.Half - 6; float x = Math.Clamp(ship.RallyX, -edge, edge), z = Math.Clamp(ship.RallyZ, -edge, edge);
        GiveHands(q, new Dirtside.Sim.Order(OrderKind.Move, b.Group, x, z), x, z); // as the player's Move, without the player's door
    }

    /// <summary>Out of the building at its door, as he is (asleep or not).</summary>
    private void OutAtDoor(ref Body b, Structure s, int bed) { b.Within = -1; b.Port = -1; b.Where = 0; var (x, z) = DoorOf(s); var a = bed * 2.4f; var r = 0.4f + bed % 4 * 0.5f; LayAt(ref b, x + MathF.Cos(a) * r, z + MathF.Sin(a) * r); }

    private void LayAt(ref Body b, float x, float z) { var edge = _g.Half - 4; b.X = b.LastX = Math.Clamp(x, -edge, edge); b.Z = b.LastZ = Math.Clamp(z, -edge, edge); b.VX = b.VZ = 0; b.InTrench = false; b.Climb = 0; b.WayAt = 0; b.SinceMoved = b.Held = b.Stuck = 0; b.Target = b.Threat = -1; }

    /// <summary>The door: at the back of the building (its -Z), a step outside.</summary>
    private (float X, float Z) DoorOf(Structure s) { var f = KindOf(s).HalfDeep + 1.6f; return (s.X - MathF.Sin(s.Yaw) * f, s.Z - MathF.Cos(s.Yaw) * f); }

    /// <summary>Bed <paramref name="k"/> of <paramref name="n"/>: two rows along the ward.</summary>
    private (float X, float Z) BedAt(Structure s, int k, int n)
    {
        var d = KindOf(s); var per = Math.Max(1, (n + 1) / 2); var hw = MathF.Max(0.5f, d.HalfWide - 1); float lx = per == 1 ? 0 : -hw + k / 2 * (2 * hw / (per - 1)), lz = (k % 2 == 0 ? -0.45f : 0.45f) * d.HalfDeep;
        float c = MathF.Cos(s.Yaw), sn = MathF.Sin(s.Yaw); return (s.X + lx * c + lz * sn, s.Z - lx * sn + lz * c);
    }

    /// <summary>The ship's Why line while men wait and no bed stands free: "No hospital: 3 wounded bleeding, 2 asleep at the front". Made again only when it changes; never written over another reason.</summary>
    private void ShipWhy(Structure? ship, int asleep, int wounded, bool standing, int beds)
    {
        if (ship is null) return; var key = asleep + wounded == 0 || beds > 0 ? 0 : (wounded * 4096 + asleep) * 2 + (standing ? 1 : 0); var mine = ship.Why.StartsWith(NoHospital, StringComparison.Ordinal) || ship.Why.StartsWith(WardsFull, StringComparison.Ordinal);
        if (key == 0) { if (mine) ship.Why = ""; _wardWhy = 0; return; } if (mine && key == _wardWhy || !mine && ship.Why.Length > 0) return;
        _wardWhy = key; var hurt = wounded > 0 ? $"{wounded} wounded bleeding" : ""; var gas = asleep > 0 ? $"{asleep} asleep" : "";
        ship.Why = $"{(standing ? WardsFull : NoHospital)}{hurt}{(hurt.Length > 0 && gas.Length > 0 ? ", " : "")}{gas} at the front";
    }

    /// <summary>Men of this squad lying asleep from gas outside a hospital, for <see cref="GroupInfo.Asleep"/> (the join calls it where groups are copied).</summary>
    private int AsleepIn(Squad q) { var n = 0; for (var i = q.First; i < q.First + q.Count && i < _b.Length; i++) if (_b[i].Asleep && _b[i].Alive && !_b[i].Gone && _b[i].Within < 0) n++; return n; }
}
