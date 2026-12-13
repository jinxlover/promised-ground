using System.Numerics;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Crowd;

/// <summary>
/// Build 5 (items 7, 20, 35; critic C4, C11; the vehicles-wire track). The picture of vehicles by health and their wrecks:
/// - a living truck, Sower or Plough is drawn with its damaged model below war.json vehicleLooks.damagedBelow of its health (the Plough has none: its damage shows as scorch);
/// - a destroyed one is a wreck object in the rules (IWar.CopyWrecks), drawn here with its wreck model, or stand-in boxes when that is missing; upright, never rolled;
/// - riders sit on the truck's bench seats (its sidecar's seat list), each on the seat of his place in the squad, facing across the bed;
/// - the Sower's model: a rocket drawn at each slot still loaded, its legs piece turned down or up as the rules have them.
/// Variants and wrecks are kinds of their own, added after every other kind (and after the Ox's pieces), so nothing is baked twice. Nothing is allocated per body or per wreck.
/// </summary>
public sealed partial class CrowdPart
{
    /// <summary>By kind: its damaged model's kind and its wreck's, or -1; whether it is a wreck (drawn upright when dead). The wreck kinds by <see cref="WreckKind"/> (-1: never drawn).</summary>
    private int[] _damagedOf = [], _wreckOf = []; private bool[] _isWreck = []; private readonly int[] _wreckKind = [-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1]; /* v0.3.10 (contract): the three aircraft too (-1 until v0310-picture draws them) */ /* v0.3.4 (contract): by WreckKind, Thatch and Ruin too (a Ruin is never drawn: -1). v0.3.5 (contract): and Carcass (never drawn: the body is) */
    /// <summary>The Sower model's rocket and legs kinds, and its damaged model's kind; -1 when the stand-in is drawn.</summary>
    private int _rocket = -1, _legs = -1, _sowerDamaged = -1;
    /// <summary>The share of its health below which a vehicle shows its damaged model (war.json vehicleLooks.damagedBelow), read each tick.</summary>
    private float _damagedBelow = 0.5f;
    /// <summary>The wrecks of this tick, where the ground is under each and which way is up there.</summary>
    private readonly WreckView[] _wrecks = new WreckView[256]; private int _wreckN; private readonly float[] _wreckY = new float[256]; private readonly Vector3[] _wreckUp = new Vector3[256];
    /// <summary>By rider in <see cref="Seat"/>: his place in his squad, the seat he takes on a truck with bench seats.</summary>
    private int[] _riderPlace = new int[256];

    /// <summary>In the constructor, after the Ox's pieces: every body kind's damaged and wreck models, wreck stand-ins for the truck, the Sower and the Plough, and the Sower model's rocket
    /// and legs, each one more kind. A damaged model's riding pieces are its hull's (the same kinds).</summary>
    private void Variants(List<CrowdKind> kinds, ref int[] pieceOf)
    {
        var bodies = _heap; var first = kinds.Count; var damaged = new List<(int Of, int Is)>(); var wrecks = new List<(int Of, int Is)>();
        for (var k = 0; k < bodies; k++)
        {
            if (kinds[k].Damaged is { } d) { damaged.Add((k, kinds.Count)); kinds.Add(d); }
            if (kinds[k].Wreck is { } w) { wrecks.Add((k, kinds.Count)); kinds.Add(w); }
        }
        if (_sower >= 0 && kinds[_sower].Rocket is { } rocket) { _rocket = kinds.Count; kinds.Add(rocket); }
        if (_sower >= 0 && kinds[_sower].Legs is { } legs) { _legs = kinds.Count; kinds.Add(legs); }
        _damagedOf = new int[kinds.Count + 3]; _wreckOf = new int[kinds.Count + 3]; Array.Fill(_damagedOf, -1); Array.Fill(_wreckOf, -1);
        foreach (var (of, at) in damaged) _damagedOf[of] = at; foreach (var (of, at) in wrecks) _wreckOf[of] = at;
        var truck = Array.FindIndex(_infos, k => k.Name == "truck" && !k.IsPlace); var plough = Array.FindIndex(_infos, k => k.Name == "plough" && !k.IsPlace);
        void Wrecks(WreckKind what, int kind, int info)
        {
            if (kind >= 0 && _wreckOf[kind] >= 0) { _wreckKind[(int)what] = _wreckOf[kind]; return; } if (info < 0) return;
            _wreckKind[(int)what] = kinds.Count; kinds.Add(CrowdKind.WreckStandIn(what, _infos[info], static s => Console.WriteLine($"crowd: {s}")));
            if (kind >= 0) _wreckOf[kind] = _wreckKind[(int)what];
        }
        Wrecks(WreckKind.Truck, truck >= 0 ? _kindOf[truck] : -1, truck); Wrecks(WreckKind.Sower, _sower, _sowerOf); Wrecks(WreckKind.Plough, plough >= 0 ? _kindOf[plough] : -1, plough);
        // v0.1.2 (armour W4, B13 gap 12): the Ox and the howitzer tank leave wrecks too (their own wreck models when the sidecar names them, vehicle-look W4).
        var ox = Array.FindIndex(_infos, k => k.Name == "battle_tank" && !k.IsPlace); var gunTank = Array.FindIndex(_infos, k => k.Name == "howitzer_tank" && !k.IsPlace);
        Wrecks(WreckKind.Ox, ox >= 0 ? _kindOf[ox] : -1, ox); Wrecks(WreckKind.HowitzerTank, gunTank >= 0 ? _kindOf[gunTank] : -1, gunTank);
        var thatch = Array.FindIndex(_infos, k => k.Name == "thatch" && !k.IsPlace); Wrecks(WreckKind.Thatch, thatch >= 0 ? _kindOf[thatch] : -1, thatch); // v0.3.4 (v034-thatch): the Thatch's wreck
        // Build 5 (W 7.8, the gaps track): each family's smoke point, from its sidecar or over the front of the stand-in; its wreck smokes from the same point.
        _smokeOf = new Vector3[kinds.Count]; Array.Fill(_smokeOf, new Vector3(float.NaN));
        void Smoke(WreckKind what, int kind, int info)
        {
            if (kind < 0 || info < 0) return; var at = kinds[kind].SmokeAt; if (!float.IsFinite(at.X + at.Y + at.Z)) at = new Vector3(_infos[info].Radius * 0.75f, _infos[info].Height * 0.85f, 0);
            _smokeOf[kind] = at; _wreckSmoke[(int)what] = at;
        }
        Smoke(WreckKind.Truck, truck >= 0 ? _kindOf[truck] : -1, truck); Smoke(WreckKind.Sower, _sower, _sowerOf); Smoke(WreckKind.Plough, plough >= 0 ? _kindOf[plough] : -1, plough); Smoke(WreckKind.Ox, ox >= 0 ? _kindOf[ox] : -1, ox); Smoke(WreckKind.HowitzerTank, gunTank >= 0 ? _kindOf[gunTank] : -1, gunTank); Smoke(WreckKind.Thatch, thatch >= 0 ? _kindOf[thatch] : -1, thatch); /* v0.3.4 (v034-thatch) */
        for (var k = 0; k < bodies; k++) if (float.IsNaN(_smokeOf[k].X) && float.IsFinite(kinds[k].SmokeAt.X + kinds[k].SmokeAt.Y + kinds[k].SmokeAt.Z)) _smokeOf[k] = kinds[k].SmokeAt; // v0.1.2 (vehiclelook): the Ox and the howitzer tank smoke from their sidecars' points when hurt
        _sowerDamaged = _sower >= 0 ? _damagedOf[_sower] : -1;
        Array.Resize(ref _damagedOf, kinds.Count); Array.Resize(ref _wreckOf, kinds.Count); _isWreck = new bool[kinds.Count]; foreach (var w in _wreckKind) if (w >= 0) _isWreck[w] = true; foreach (var (_, at) in wrecks) _isWreck[at] = true; // v0.1.2 (vehiclelook): the Ox's and the howitzer tank's wrecks too (drawn for their dead bodies)
        var was = pieceOf.Length; Array.Resize(ref pieceOf, kinds.Count); for (var k = was; k < pieceOf.Length; k++) pieceOf[k] = -1; foreach (var (of, at) in damaged) pieceOf[at] = pieceOf[of];
        if (first < kinds.Count) Console.WriteLine($"crowd: {kinds.Count - first} vehicle looks (damaged, wrecks, rockets, legs)");
    }

    /// <summary>Build 5 (W 7.8): by crowd kind, where a truck's, a Sower's or a Plough's smoke rises (its frame); NaN for every other kind. By wreck kind, the same for its wreck.</summary>
    private Vector3[] _smokeOf = []; private readonly Vector3[] _wreckSmoke = [new(float.NaN), new(float.NaN), new(float.NaN), new(float.NaN), new(float.NaN), new(float.NaN), new(float.NaN), new(float.NaN), new(float.NaN), new(float.NaN), new(float.NaN)]; // v0.3.4 (contract): by WreckKind (v0.3.5: Carcass)

    /// <summary>Build 5 (W 7.8, for EffectsPart): where the smoke of a living vehicle of sim kind <paramref name="simKind"/> rises, in its own frame (models face +X). False: it is not a
    /// truck, a Sower or a Plough.</summary>
    public bool SmokePoint(int simKind, out Vector3 at)
    {
        at = default; if ((uint)simKind >= (uint)_kindOf.Length || _kindOf[simKind] < 0 || _kindOf[simKind] >= _smokeOf.Length) return false; at = _smokeOf[_kindOf[simKind]]; return float.IsFinite(at.X);
    }

    /// <summary>Build 5 (W 7.8): where a wreck of <paramref name="what"/> smokes, in its own frame. False: that wreck never smokes (belts and inserters).</summary>
    public bool WreckSmokePoint(WreckKind what, out Vector3 at) { at = (uint)what < (uint)_wreckSmoke.Length ? _wreckSmoke[(int)what] : new(float.NaN); return float.IsFinite(at.X); }

    /// <summary>Build 5 (W 7.8): the turn of a vehicle or wreck facing <paramref name="yaw"/> (the rules' yaw), as the crowd draws it, for points in its frame.</summary>
    public static Quaternion Turned(float yaw) => Facing(yaw);

    /// <summary>Which kind a body of crowd kind <paramref name="k"/> shows now: its damaged model when hurt, its wreck when dead (if it has them).</summary>
    private int ByHealth(int k, in BodyView b)
    {
        if ((uint)k >= (uint)_damagedOf.Length) return k;
        if (b.Act == Act.Dead) return _wreckOf[k] >= 0 ? _wreckOf[k] : k;
        return _damagedOf[k] >= 0 && b.Health < _damagedBelow ? _damagedOf[k] : k;
    }

    /// <summary>Once a tick: the band, and the wrecks with the ground under them.</summary>
    private void WrecksNow(LiveContext c)
    {
        if (c.Sim is IChanging { Data: { } d }) _damagedBelow = d.VehicleLooks.DamagedBelow;
        _wreckN = c.Sim is IWar war ? war.CopyWrecks(_wrecks) : 0; var sim = c.Sim;
        for (var i = 0; i < _wreckN; i++)
        {
            ref readonly var w = ref _wrecks[i]; const float reach = 2; var y = sim.Ground(w.X, w.Z); float e = sim.Ground(w.X + reach, w.Z), o = sim.Ground(w.X - reach, w.Z), n = sim.Ground(w.X, w.Z + reach), s = sim.Ground(w.X, w.Z - reach);
            _wreckY[i] = y + Dirtside.Ground.StripGround.Over(w.X, w.Z); /* v0.3.10 (v0310-picture) */ _wreckUp[i] = Vector3.Normalize(new Vector3((o - e) / (2 * reach), 1, (s - n) / (2 * reach)));
        }
    }

    /// <summary>Each frame, after the bodies: every wreck, one more body each, standing still where it lies (its own paint off: wrecks are burnt bare).</summary>
    private void PlaceWrecks()
    {
        for (var i = 0; i < _wreckN; i++)
        {
            ref readonly var w = ref _wrecks[i]; var kind = (uint)w.Kind < (uint)_wreckKind.Length ? _wreckKind[(int)w.Kind] : -1; if (kind < 0) continue;
            var l = Interlocked.Increment(ref _loadCount) - 1; if (l >= _loads.Length) return;
            var at = new Vector3((float)(w.X - _c.OriginX), _wreckY[i], (float)(w.Z - _c.OriginZ)); var turn = Quaternion.Normalize(Tilt(_wreckUp[i]) * Facing(w.Yaw)); var own = Hash(w.Number, 1);
            if ((w.Lies & 3) != 0 && WreckDrive(w.Kind) is { } dk) { var (off, roll) = TipPose(((w.Lies & 3) == 2 ? MathF.PI : MathF.PI / 2) * ((w.Lies & 0x80) != 0 ? -1 : 1), dk); at += Vector3.Transform(off, turn); turn = Quaternion.Normalize(turn * roll); } // v0.3.1 (v031-melee): it lies as it was rolled, on its side or roof
            _loads[l] = new CrowdPass.Body { Place = new Vector4(at, 1), Turn = turn, OldPlace = new Vector4(at, own), OldTurn = turn, Pose = new Vector4(0, 0, 0, 0.8f), OldPose = new Vector4(0, 0, 0, 1), Look = (uint)_kinds[kind].FirstLook };
            _loadKind[l] = kind;
        }
    }

    /// <summary>The seat a new rider takes on a truck with bench seats: the one of his place in his squad, when it is free. -1: any free one.</summary>
    private int BenchSeat(int carrier, int place)
    {
        var k = _slots[carrier].Kind; if (k == ushort.MaxValue || (uint)place >= 64) return -1; var seats = _kinds[k].Seats.Length;
        return place < seats && (_seats[carrier] & 1ul << place) == 0 ? place : -1;
    }

    /// <summary>v0.3.4 (v034-thatch): a man riding inside who is drawn all the same: the back gunner at his gun (crew.gunner), and the Thatch's spotter, the crew's leader, at the
    /// hood's slot (crew.spotter). Every other man inside rides out of sight.</summary>
    private bool ShownInside(in Slot s) { var k = _slots[s.Carrier].Kind; if (k == ushort.MaxValue || k >= _kinds.Length) return false; var kind = _kinds[k]; return s.Role == RoleGunner && kind.HasGunner || s.Role == RoleSergeant && kind.HasSpotter; }

    /// <summary>v0.3.4 (v034-thatch): the Thatch's spotter kneels on his step under the hood's slot and turns with the hood, as the howitzer tank's crew turn with its turret
    /// (the turret's steadied frame, OnBench). False: he is not the spotter, or the kind has none.</summary>
    private bool Spotting(ref Slot s, ref Slot on, CrowdKind kind, out Vector3 at, out Quaternion turn)
    {
        at = default; turn = Quaternion.Identity; if (!kind.HasSpotter || s.Role != RoleSergeant) return false;
        var hood = Quaternion.Normalize((on.SteadyWas.LengthSquared() > 0.5f ? on.SteadyWas : on.WasTurn) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, on.WasRel));
        at = on.WasAt + Vector3.Transform(kind.TurretAt * on.Size, on.WasTurn) + Vector3.Transform(kind.SpotterAt * on.Size, hood); turn = Quaternion.Normalize(hood * Quaternion.CreateFromAxisAngle(Vector3.UnitY, kind.SpotterTurn)); return true;
    }

    /// <summary>A rider of a kind with bench seats: on his seat (feet on the bed's floor), facing across the bed. False: the kind has none (the old way: on its back).</summary>
    private bool OnBench(ref Slot s, ref Slot on, CrowdKind kind, out Vector3 at, out Quaternion turn)
    {
        at = default; turn = Quaternion.Identity; if (kind.Seats.Length == 0) return false;
        Vector3 place; float face;
        if (kind.SeatsOnTurret && s.Seat < kind.Seats.Length) // v0.1.2 (vehiclelook): the howitzer tank's crew stand in its open turret and turn with it
        {
            var turret = Quaternion.Normalize((on.SteadyWas.LengthSquared() > 0.5f ? on.SteadyWas : on.WasTurn) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, on.WasRel));
            at = on.WasAt + Vector3.Transform(kind.TurretAt * on.Size, on.WasTurn) + Vector3.Transform(kind.Seats[s.Seat].At * on.Size, turret); turn = Quaternion.Normalize(turret * Quaternion.CreateFromAxisAngle(Vector3.UnitY, kind.Seats[s.Seat].Turn)); return true;
        }
        if (s.Seat < kind.Seats.Length) { place = kind.Seats[s.Seat].At; face = kind.Seats[s.Seat].Turn; }
        else { var extra = s.Seat - kind.Seats.Length; place = new Vector3(kind.BedAt.X + kind.BedHalf.X * 0.8f - extra % 6 * 0.6f, kind.HasBed ? kind.BedAt.Y : kind.Seats[0].At.Y, 0); face = extra % 2 == 0 ? MathF.PI / 2 : -MathF.PI / 2; } // more men than seats: standing between the benches
        at = on.WasAt + Vector3.Transform(place * on.Size, on.WasTurn); turn = Quaternion.Normalize(on.WasTurn * Quaternion.CreateFromAxisAngle(Vector3.UnitY, face)); return true;
    }

    /// <summary>The Sower model's rockets: one at each slot still loaded (the first to fire go first). False: the model has none (the stand-in's rods are drawn).</summary>
    private bool SowerRockets(in Slot s, in CrowdPass.Body body, Vector3 gunAt, Quaternion gunTurn, Vector3 oldGunAt, Quaternion oldGunTurn)
    {
        var hull = _kinds[s.Kind]; if (_rocket < 0 || hull.RocketSlots.Length == 0) return false; var size = body.Place.W; var n = hull.RocketSlots.Length;
        for (var k = Math.Max(0, n - s.Rods); k < n; k++) { var off = hull.RocketSlots[k] * size; Piece(_rocket, gunAt + Vector3.Transform(off, gunTurn), gunTurn, oldGunAt + Vector3.Transform(off, oldGunTurn), oldGunTurn, size, in body, s.Own); }
        return true;
    }

    /// <summary>The Sower model's legs: one piece at its pivot, turned up about its axis by the share the rules have them up (0 down). False: the model has none (the stand-in's posts).</summary>
    private bool SowerLegs(in Slot s, in CrowdPass.Body body, float down)
    {
        var hull = _kinds[s.Kind]; if (_legs < 0 || hull.Legs is null) return false; var size = body.Place.W;
        var at = new Vector3(body.Place.X, body.Place.Y, body.Place.Z); var old = new Vector3(body.OldPlace.X, body.OldPlace.Y, body.OldPlace.Z); var fold = Quaternion.CreateFromAxisAngle(hull.LegsAxis, (1 - down) * hull.LegsUp);
        Piece(_legs, at + Vector3.Transform(hull.LegsAt * size, body.Turn), Quaternion.Normalize(body.Turn * fold), old + Vector3.Transform(hull.LegsAt * size, body.OldTurn), Quaternion.Normalize(body.OldTurn * fold), size, in body, s.Own);
        return true;
    }
}
