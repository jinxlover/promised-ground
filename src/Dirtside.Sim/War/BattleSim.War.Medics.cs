using Dirtside.Sim.Save;

namespace Dirtside.Sim.Battle;

// Medics carry gassed sleepers to a hospital (owner of this file: the medics track; owner's answer, 5 Dec 2026).
// A squad's medic, when no bugs have been within medics.danger for medics.calm seconds, goes for the nearest of ours lying asleep from gas within medics.reach,
// picks him up, carries him to the nearest standing hospital with a free bed and puts him in. After medics.wake seconds there he wakes, comes out at the door
// and walks back to his squad (if nobody else of his squad stands, the squad is sent to the ship's meeting point). No hospital: sleepers lie where they fell.
// A hospital that falls puts its sleepers out at the door, still asleep. Who goes for whom, lifting and letting in are decided once a second on one thread
// (StepMedics); the medic only walks there (MedicDuty, every tick, writing only himself).
public sealed partial class BattleSim
{
    /// <summary>By body (ours, below FirstBug): the sleeper this medic goes for or carries, -1; and the hospital (its place in the war's list) he carries him to, -1.</summary>
    private int[] _medicFor = [], _medicWard = [];
    /// <summary>By body: seconds since a bug was last within medics.danger of this medic.</summary>
    private float[] _medicCalm = [];
    [Made("scratch of one StepMedics")] private int[] _sleepers = [];
    [Made("scratch of one StepMedics")] private bool[] _sleeperTaken = [];
    /// <summary>What the ship's Why line about sleepers last said: 0 nothing, else 2 x sleepers, + 1 when hospitals stand but are full.</summary>
    private int _wardWhy;
    private const string NoHospital = "No hospital: ", WardsFull = "Hospitals full: ";

    /// <summary>A medic in a war, before his ordinary duty (from Man). Writes only himself. False: he does as ordinary.</summary>
    private bool MedicDuty(int i, ref Body b, Squad q)
    {
        if ((uint)i >= (uint)_medicFor.Length) return false; var v = _medicFor[i]; if (v < 0 || b.Carries >= 0 && b.Carries != v) return false;
        if (b.Threat >= 0 && Distance(ref b, b.Threat) < 2.4f) return false; // a bug on him: he fights (and drops whoever he carries), as anybody would
        var run = _d.Kinds[b.Kind].Run * b.Pace; b.Up = false;
        if (b.Carries == v)
        {
            var w = _w!; var slot = _medicWard[i]; if ((uint)slot >= (uint)w.Buildings.Count) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Carry); return true; } // StepMedics finds him a bed within the second
            var (dx, dz) = DoorOf(w.Buildings[slot]); if (GoTo(i, ref b, dx, dz, -1, run * _d.Medics.Carry, 1.5f)) Do(ref b, Act.Work); else Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Carry); return true; // at the door: let in within the second
        }
        ref var s = ref _s[v]; if (GoTo(i, ref b, s.X, s.Z, s.InTrench ? s.Node : -1, run, 1.2f)) Do(ref b, Act.Lift); else Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run); return true; // beside him: lifted within the second
    }

    /// <summary>Once a second, one thread (from <see cref="StepWar"/>): sleepers in hospitals, and which medic goes for whom.</summary>
    private void StepMedics()
    {
        var w = _w!; var m = _d.Medics; var n = FirstBug;
        if (_medicFor.Length != n) { _medicFor = new int[n]; _medicWard = new int[n]; _medicCalm = new float[n]; Array.Fill(_medicFor, -1); Array.Fill(_medicWard, -1); }
        if (_sleepers.Length != n) { _sleepers = new int[n]; _sleeperTaken = new bool[n]; }
        // The hospitals: who wakes, who is let out, and what a fallen one puts out at its door.
        var beds = 0; var standing = false; foreach (var s in w.Buildings) { if (s.Side != Side.Humans || s.Men is null || KindOf(s).Does != Purpose.Hospital) continue; WardSecond(s, m); if (s.Stands) { standing = true; beds += s.Men.Length - s.Held; } }
        // Ours lying asleep outside, and who is already being fetched.
        var waiting = 0; for (var i = 0; i < n; i++) { ref var b = ref _b[i]; _sleeperTaken[i] = false; if (b.Side == Side.Humans && b.Asleep && b.Alive && !b.Gone && b.Within < 0 && !b.Riding) _sleepers[waiting++] = i; }
        var free = beds; for (var i = 0; i < n; i++) { var v = _medicFor[i]; if ((uint)v < (uint)n) { _sleeperTaken[v] = true; beds--; } }
        for (var i = 0; i < n; i++) { ref var b = ref _b[i]; if (b.Role == Role.Medic && b.Side == Side.Humans) MedicSecond(i, ref b, m, waiting, ref beds); else _medicFor[i] = -1; }
        ShipWhy(w.Ship, waiting, standing, free);
    }

    /// <summary>One medic, once a second: is his errand still good, is it calm, lift, let in, or a new errand.</summary>
    private void MedicSecond(int i, ref Body b, BattleData.MedicsData m, int waiting, ref int beds)
    {
        var v = _medicFor[i];
        if (!b.Able || b.Riding || b.Broken) { if (v >= 0 && b.Carries == v) Put(i); if (v >= 0) { _medicFor[i] = -1; beds++; } _medicCalm[i] = 0; return; } // down, gone or running: whoever he carried lies where he was dropped
        if (v >= 0) { ref var s = ref _b[v]; if (!s.Asleep || !s.Alive || s.Gone || s.Within >= 0 || s.Carrier >= 0 && s.Carrier != i) { if (b.Carries == v) Put(i); _medicFor[i] = v = -1; beds++; } }
        var near = Closest(b.X, b.Z, m.Danger, Side.Bugs, true) >= 0; _medicCalm[i] = near ? 0 : _medicCalm[i] + 1;
        if (v >= 0 && b.Carries != v && (near || b.Within >= 0 || (uint)i < (uint)_task.Length && _task[i].Duty == Duty.Help)) { _medicFor[i] = -1; beds++; return; } // bugs came near before he reached him, a mate bleeds (bleeding men first), or he went into a bunker: he stays with his squad
        if (v >= 0)
        {
            var ward = WardFor(_medicWard[i], b.X, b.Z); if (ward is null) { if (b.Carries == v) Put(i); _medicFor[i] = -1; return; } _medicWard[i] = ward.Slot; // no bed left anywhere: he lays him down
            ref var s = ref _b[v];
            if (b.Carries != v) { float lx = s.X - b.X, lz = s.Z - b.Z; if (lx * lx + lz * lz < 1.8f * 1.8f && s.Carrier < 0) { s.Carrier = i; b.Carries = v; s.InTrench = false; } return; } // lifted
            var (dx, dz) = DoorOf(ward); float ex = dx - b.X, ez = dz - b.Z; if (ex * ex + ez * ez < 3.5f * 3.5f) { if (Admit(ward, v)) { b.Carries = -1; b.Load = 0; } else Put(i); _medicFor[i] = -1; } return; // let in (no bed after all: laid down at the door, fetched again)
        }
        if (waiting == 0 || beds <= 0 || _medicCalm[i] < m.Calm || b.Carries >= 0 || b.Within >= 0 || (uint)i >= (uint)_task.Length || _task[i].Duty is Duty.Help or Duty.Fetch or Duty.Build) return;
        var best = -1; var bd = m.Reach * m.Reach; for (var k = 0; k < waiting; k++) { var c = _sleepers[k]; if (_sleeperTaken[c]) continue; ref var s = ref _b[c]; if (s.Carrier >= 0) continue; float dx = s.X - b.X, dz = s.Z - b.Z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = c; } }
        if (best < 0) return; var to = WardFor(-1, b.X, b.Z); if (to is null) return; _medicFor[i] = best; _medicWard[i] = to.Slot; _sleeperTaken[best] = true; beds--;
    }

    /// <summary>The hospital to carry to: the one already chosen while it stands with a bed free, else the nearest such. Null: none.</summary>
    private Structure? WardFor(int slot, float x, float z)
    {
        var w = _w!; if ((uint)slot < (uint)w.Buildings.Count && w.Buildings[slot] is { Stands: true, Men: { } men } s && s.Side == Side.Humans && s.Held < men.Length && KindOf(s).Does == Purpose.Hospital) return s;
        Structure? best = null; var bd = float.MaxValue; foreach (var o in w.Buildings) { if (o.Side != Side.Humans || !o.Stands || o.Men is null || o.Held >= o.Men.Length || KindOf(o).Does != Purpose.Hospital) continue; float dx = o.X - x, dz = o.Z - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = o; } } return best;
    }

    /// <summary>A hospital's beds, once a second. Standing: each sleeper's time there grows; at medics.wake he wakes and comes out. Fallen: everybody out at the door, still asleep.</summary>
    private void WardSecond(Structure s, BattleData.MedicsData m)
    {
        var men = s.Men!; var held = 0;
        for (var k = 0; k < men.Length; k++)
        {
            var v = men[k]; if (v < 0) continue; if ((uint)v >= (uint)_b.Length) { men[k] = -1; continue; } ref var b = ref _b[v];
            if (!b.Alive || b.Gone || b.Within != s.Number) { men[k] = -1; continue; } // taken out by somebody else (the bunkers' Evict), or died there
            if (!s.Stands || !b.Asleep) { OutAtDoor(ref b, s, k); men[k] = -1; continue; } // fallen: out still asleep; woken by other means: out awake
            b.Work += 1; if (b.Work >= m.Wake) { WakeUp(ref b, s, k); men[k] = -1; continue; } held++;
        }
        s.Held = held;
    }

    /// <summary>A sleeper is carried in: he lies in the first free bed, inside the building. False: no bed (Held said there was one; somebody else's Evict may leave it so), and nothing changed.</summary>
    private bool Admit(Structure s, int v)
    {
        var men = s.Men!; var bed = Array.IndexOf(men, -1); if (bed < 0) return false; ref var b = ref _b[v]; b.Carrier = -1; men[bed] = v; s.Held++;
        b.Within = s.Number; b.Port = bed; b.Where = 3; b.Work = 0; var (x, z) = BedAt(s, bed, men.Length); LayAt(ref b, x, z); Tally.Rescued++; return true;
    }

    /// <summary>He wakes in hospital: up at the door, and back to his squad. If nobody else of his squad stands, the squad is sent to the ship's meeting point.</summary>
    private void WakeUp(ref Body b, Structure s, int bed)
    {
        OutAtDoor(ref b, s, bed); b.Asleep = false; b.Down = false; b.Stable = false; b.Gassed = 0; b.Bleed = 0; b.Work = 0; b.Hp = MathF.Max(b.Hp, b.Full * _d.People.BackHealth); b.Nerve = MathF.Max(b.Nerve, 55); b.Broken = false; Do(ref b, Act.Idle);
        if ((uint)b.Group >= (uint)Infantry || Standing(_squads[b.Group]) > 1 || _w!.Ship is not { } ship) return; var edge = _g.Half - 6; float x = Math.Clamp(ship.RallyX, -edge, edge), z = Math.Clamp(ship.RallyZ, -edge, edge);
        GiveHands(_squads[b.Group], new Dirtside.Sim.Order(OrderKind.Move, b.Group, x, z), x, z); // as the player's Move, without the player's door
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

    /// <summary>The ship's Why line while sleepers wait and no bed stands free: "No hospital: 3 asleep at the front". Made again only when it changes; never written over another reason.</summary>
    private void ShipWhy(Structure? ship, int waiting, bool standing, int beds)
    {
        if (ship is null) return; var key = waiting == 0 || beds > 0 ? 0 : waiting * 2 + (standing ? 1 : 0); var mine = ship.Why.StartsWith(NoHospital, StringComparison.Ordinal) || ship.Why.StartsWith(WardsFull, StringComparison.Ordinal);
        if (key == 0) { if (mine) ship.Why = ""; _wardWhy = 0; return; } if (mine && key == _wardWhy || !mine && ship.Why.Length > 0) return;
        _wardWhy = key; ship.Why = $"{(standing ? WardsFull : NoHospital)}{waiting} asleep at the front";
    }

    /// <summary>Men of this squad lying asleep from gas outside a hospital, for <see cref="GroupInfo.Asleep"/> (the join calls it where groups are copied).</summary>
    private int AsleepIn(Squad q) { var n = 0; for (var i = q.First; i < q.First + q.Count && i < _b.Length; i++) if (_b[i].Asleep && _b[i].Alive && !_b[i].Gone && _b[i].Within < 0) n++; return n; }
}
