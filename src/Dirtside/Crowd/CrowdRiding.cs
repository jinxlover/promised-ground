using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Crowd;

/// <summary>
/// v0.1.2 (vehiclelook, plan B12 2.8): our vehicles as they ride (the picture only; the rules move them, CrowdRide.cs holds the maths).
/// - Each living vehicle has a ride: its springs (one per wheel, or per road wheel of each track) ask the ground under them every tick (every fourth when it isn't drawn),
///   and the hull sits on them: heave, pitch and roll, squat and dive, lean, jolts. Its height and up go where every body's do (Slot.Y, Slot.Up), so its riders, pieces and
///   lamps ride the sprung hull with no more work.
/// - Guns stay true: a turret or rack is turned from the ground's plane under the hull (the rules' aim already holds the slope), not from the bouncing hull.
/// - Wheels (the truck, the Sower) are drawn as pieces: each at its place, up or down by its spring, spun by the distance its side has run, the front two turned by BodyView.Steer.
/// - Tracks run: each side's distance in links goes to crowd.vert in the hull's Age bits 18-24 (left) and 25-31 (right), and its strip slides.
/// - What they throw up: each tick a short list (<see cref="Kicks"/>) for the effects (Effects/VehicleKicks.cs).
/// Rides are a fixed pool, taken and given back on one thread (OnTick); nothing is allocated per body or per tick (the pool grows only past the most vehicles ever seen).
/// </summary>
public sealed partial class CrowdPart
{
    private struct RideSlot
    {
        public RideMaths.Hull Hull;
        /// <summary>The ground's plane's up (no springs) at the tick's two ends: the steadied guns are turned from it.</summary>
        public Vector3 Flat0, Flat1;
        /// <summary>Front wheels' angle; each side's wheel angle (radians) and track run (links), at the tick's two ends.</summary>
        public float Steer0, Steer1, SpinL0, SpinL1, SpinR0, SpinR1, RunL0, RunL1, RunR0, RunR1;
        /// <summary>The body's velocity a tick ago and its acceleration (smoothed), world x and z.</summary>
        public Vector2 Was, Acc;
        public float Speed, Slip, Load; public int Slot; public bool Used;
    }

    private RideSlot[] _rides = new RideSlot[64]; private int _rideUsed; private int[] _rideFree = new int[64]; private int _rideFreeCount;
    private float[] _rideGround = new float[64 * RideMaths.Most], _rideBefore = new float[64 * RideMaths.Most], _rideLift0 = new float[64 * RideMaths.Most], _rideLift1 = new float[64 * RideMaths.Most];
    /// <summary>By sim kind: whether its bodies ride (a vehicle kind with spring points). Made when the kinds are.</summary>
    private bool[] _rides4 = [];
    /// <summary>By crowd kind: its wheel's and its flat wheel's crowd kind (-1 none).</summary>
    private int[] _wheelOf = [], _flatWheelOf = [];

    /// <summary>One vehicle's kick this tick: where its back is (world), which way it faces, its ground height, how fast it goes along its nose (m/s), how much it slips, how hard
    /// it pulls (0..1), its hull's up, its crowd kind, and whether it was drawn.</summary>
    /// v0.3.1 (v031-melee): Across: its speed across its nose (a charge's shove slides it); Landed: it came down on its side or roof this tick (its roll passed a right angle or a half turn).
    public readonly record struct VehicleKick(double X, double Z, float Yaw, float Y, float Speed, float Slip, float Load, Vector3 Up, int Kind, bool Shown, float Across = 0, float Tip = 0, bool Landed = false);
    private VehicleKick[] _kicks = new VehicleKick[64]; private int _kickCount;
    /// <summary>The vehicles' kicks of this tick (read by the effects, which come after the crowd).</summary>
    public ReadOnlySpan<VehicleKick> Kicks => _kicks.AsSpan(0, _kickCount);
    /// <summary>A crowd kind's running gear (its back, half its width, exhausts), for the effects.</summary>
    public CrowdKind KindAt(int crowdKind) => _kinds[crowdKind];

    /// <summary>In the constructor, after the variants: which sim kinds ride, and the wheel models as kinds of their own (one each, however many vehicles use them).</summary>
    private void Wheels(List<CrowdKind> kinds)
    {
        _rides4 = new bool[_kindOf.Length]; for (var k = 0; k < _kindOf.Length; k++) _rides4[k] = _kindOf[k] >= 0 && kinds[_kindOf[k]].RidePoints.Length > 0 || k == _sowerOf && _sower >= 0 && kinds[_sower].RidePoints.Length > 0;
        var made = new Dictionary<string, int>(); var n = kinds.Count; _wheelOf = new int[n + 2]; _flatWheelOf = new int[n + 2]; Array.Fill(_wheelOf, -1); Array.Fill(_flatWheelOf, -1);
        int Of(CrowdKind? w) { if (w is null) return -1; var key = w.Source.Model.Path; if (!made.TryGetValue(key, out var at)) { at = kinds.Count; kinds.Add(w); made[key] = at; } return at; }
        for (var k = 0; k < n; k++) if (kinds[k].WheelPieces.Length > 0) { _wheelOf[k] = Of(kinds[k].WheelModel); _flatWheelOf[k] = Of(kinds[k].FlatWheelModel); }
        Array.Resize(ref _wheelOf, kinds.Count); Array.Resize(ref _flatWheelOf, kinds.Count); for (var k = n; k < kinds.Count; k++) _wheelOf[k] = _flatWheelOf[k] = -1;
        if (made.Count > 0) Console.WriteLine($"crowd: {made.Count} wheel models");
    }

    /// <summary>OnTick, one thread: every living vehicle has a ride.</summary>
    private void Rides(ReadOnlySpan<BodyView> bodies)
    {
        for (var i = 0; i < bodies.Length; i++)
        {
            ref readonly var b = ref bodies[i]; if ((uint)b.Kind >= (uint)_rides4.Length || !_rides4[b.Kind] || b.Act == Act.Dead) continue;
            ref var s = ref _slots[_slotOfBody[i]]; if (s.Ride > 0) continue; s.Ride = TakeRide(_slotOfBody[i]) + 1;
        }
    }

    private int TakeRide(int slot)
    {
        int r; if (_rideFreeCount > 0) r = _rideFree[--_rideFreeCount];
        else
        {
            r = _rideUsed++;
            if (r >= _rides.Length) { var n = _rides.Length * 2; Array.Resize(ref _rides, n); Array.Resize(ref _rideFree, n); Array.Resize(ref _rideGround, n * RideMaths.Most); Array.Resize(ref _rideBefore, n * RideMaths.Most); Array.Resize(ref _rideLift0, n * RideMaths.Most); Array.Resize(ref _rideLift1, n * RideMaths.Most); Array.Resize(ref _kicks, n); }
        }
        _rides[r] = new RideSlot { Slot = slot }; return r;
    }

    private void GiveRide(ref Slot s) { if (s.Ride <= 0) return; _rides[s.Ride - 1].Used = false; _rideFree[_rideFreeCount++] = s.Ride - 1; s.Ride = 0; }

    /// <summary>One tick of a living vehicle on its springs (in place of Stand): its height and up, the ground's plane under it, its wheels' angles and its tracks' run.
    /// Runs on the body threads; writes only its own ride.</summary>
    private void Ride(ref Slot s, in BodyView b, CrowdKind kind, bool fresh)
    {
        var i = s.Ride - 1; ref var r = ref _rides[i]; var pts = kind.RidePoints; var n = Math.Min(pts.Length, RideMaths.Most); var o = i * RideMaths.Most;
        Span<float> g = _rideGround.AsSpan(o, n), was = _rideBefore.AsSpan(o, n), l0 = _rideLift0.AsSpan(o, n), l1 = _rideLift1.AsSpan(o, n);
        var start = fresh || !r.Used; var (sn, cs) = MathF.SinCos(s.Yaw1); Vector2 ahead = new(sn, cs), right = new(-cs, sn);
        g.CopyTo(was); l1.CopyTo(l0);
        if (start || s.Shown || _c.Due(_c.Sim.Tick + b.Id, 4)) // v0.3.3 (v033-perf 4a)
            for (var j = 0; j < n; j++) { var p = pts[j]; double px = s.X1 + ahead.X * p.X + right.X * p.Y, pz = s.Z1 + ahead.Y * p.X + right.Y * p.Y; g[j] = _c.Sim.Ground(px, pz) + Dirtside.Ground.StripGround.Over(px, pz); /* v0.3.10 (v0310-picture): its wheels roll on an airstrip's planks */ }
        var v = float.IsFinite(b.Velocity.X + b.Velocity.Y) ? b.Velocity : Vector2.Zero;
        if (start) { g.CopyTo(was); r = new RideSlot { Slot = r.Slot, Used = true, Was = v }; }
        var raw = (v - r.Was) / Dt; if (raw.LengthSquared() > 900) raw *= 30 / raw.Length(); r.Was = v; r.Acc += (raw - r.Acc) * _accEase;
        var steps = Math.Max(1, (int)MathF.Round(Dt / OneTick)); for (var k = 0; k < steps; k++) RideMaths.Step(ref r.Hull, kind.Springs, pts.AsSpan(0, n), g, k == 0 ? was : g, Vector2.Dot(r.Acc, ahead), Vector2.Dot(r.Acc, right), OneTick, l1); // v0.3.3 (v033-perf 4a): a 2x/4x batch's springs a tick at a time
        if (start) l1.CopyTo(l0);
        s.Ground = r.Hull.H; s.Y1 = r.Hull.H + b.Lift - 0.015f; s.Up1 = RideMaths.Up(r.Hull.Pitch, r.Hull.Roll, s.Yaw1);
        var (_, fp, fr) = RideMaths.Fit(pts.AsSpan(0, n), g); r.Flat0 = r.Flat1; r.Flat1 = RideMaths.Up(fp, fr, s.Yaw1); if (start) r.Flat0 = r.Flat1;
        // How far each side ran: the wheels turn by it, the tracks run by it.
        var speed = Vector2.Dot(v, ahead); var yawRate = MathF.IEEERemainder(s.Yaw1 - s.Yaw0, MathF.Tau) / Dt; if (start) yawRate = 0;
        var (left, rightSide) = RideMaths.Sides(speed, yawRate, kind.HalfTrack, kind.Tracked, b.Steer, b.Slip);
        RideMaths.Turn(ref r.SpinL0, ref r.SpinL1, left * Dt / MathF.Max(0.05f, kind.WheelRadius), MathF.Tau); RideMaths.Turn(ref r.SpinR0, ref r.SpinR1, rightSide * Dt / MathF.Max(0.05f, kind.WheelRadius), MathF.Tau);
        if (kind.TrackPeriod > 0) { RideMaths.Turn(ref r.RunL0, ref r.RunL1, left * Dt / kind.TrackLink, 1); RideMaths.Turn(ref r.RunR0, ref r.RunR1, rightSide * Dt / kind.TrackLink, 1); }
        r.Steer0 = start ? Steer(kind, b.Steer) : r.Steer1; r.Steer1 = Steer(kind, b.Steer);
        r.Speed = speed; r.Slip = float.IsFinite(b.Slip) ? b.Slip : 0; r.Load = Math.Clamp(MathF.Abs(Vector2.Dot(r.Acc, ahead)) * 0.5f + MathF.Abs(speed) * 0.04f + r.Slip * 0.5f, 0, 1);
        static float Steer(CrowdKind kind, float steer) => kind.Tracked || !float.IsFinite(steer) ? 0 : Math.Clamp(steer, -0.75f, 0.75f);
    }

    /// <summary>OnTick, one thread, after the bodies: the kicks of every vehicle on its springs.</summary>
    private void KicksNow()
    {
        _kickCount = 0;
        for (var i = 0; i < _rideUsed; i++)
        {
            ref readonly var r = ref _rides[i]; if (!r.Used || (uint)r.Slot >= (uint)_used) continue; ref readonly var s = ref _slots[r.Slot];
            if (s.Ride != i + 1 || s.Kind == ushort.MaxValue || s.Act == Act.Dead || _kickCount >= _kicks.Length) continue;
            var (sn, cs) = MathF.SinCos(s.Yaw1); var across = (float)((s.X1 - s.X0) * -cs + (s.Z1 - s.Z0) * sn) / Dt; if (!float.IsFinite(across)) across = 0;
            float t0 = MathF.Abs(s.Tip0), t1 = MathF.Abs(s.Tip1); var landed = t0 < MathF.PI / 2 - 1e-3f && t1 >= MathF.PI / 2 - 1e-3f || t0 < MathF.PI - 1e-3f && t1 >= MathF.PI - 1e-3f;
            _kicks[_kickCount++] = new VehicleKick(s.X1, s.Z1, s.Yaw1, r.Hull.H, r.Speed, r.Slip, r.Load, s.Up1, s.Kind, s.Shown, across, s.Tip1, landed);
        }
    }

    /// <summary>The turn the turret, rack or deck of a riding vehicle is laid from: the ground's plane under it, not the bouncing hull, so the guns stay at the rules' aim.
    /// Not riding: <paramref name="hull"/> itself.</summary>
    private Quaternion Steady(in Slot s, Quaternion hull)
    {
        if (s.Ride <= 0 || s.Act == Act.Dead) return hull; ref readonly var r = ref _rides[s.Ride - 1]; if (!r.Used) return hull;
        var up = Vector3.Lerp(r.Flat0, r.Flat1, _blend); if (!(up.LengthSquared() > 1e-6f) || !float.IsFinite(up.X + up.Y + up.Z)) return hull;
        return Quaternion.Normalize(Tilt(Vector3.Normalize(up)) * Facing(s.Yaw0 + (s.Yaw1 - s.Yaw0) * _blend));
    }

    /// <summary>A riding vehicle's tracks' run for crowd.vert: the share of a link each side has run, in Age bits 18-24 (left) and 25-31 (right).</summary>
    private uint TrackBits(in Slot s, CrowdKind kind)
    {
        if (kind.TrackPeriod <= 0 || s.Ride <= 0 || s.Act == Act.Dead) return 0; ref readonly var r = ref _rides[s.Ride - 1];
        float l = r.RunL0 + (r.RunL1 - r.RunL0) * _blend, rr = r.RunR0 + (r.RunR1 - r.RunR0) * _blend; l -= MathF.Floor(l); rr -= MathF.Floor(rr);
        if (!float.IsFinite(l + rr)) return 0; return ((uint)(l * 128) & 127u) << 18 | ((uint)(rr * 128) & 127u) << 25;
    }

    /// <summary>A truck's or the Sower's wheels, one piece each: up or down by its spring, spun by its side's run, the steered ones turned (models face +X: a wheel rolls about
    /// its Z; a right wheel is the left model turned half round). A flat tyre rides lower and keeps its flat spot down.</summary>
    private void WheelsOf(in Slot s, CrowdKind kind, in CrowdPass.Body body)
    {
        if (s.Ride <= 0 || (uint)s.Kind >= (uint)_wheelOf.Length) return; var whole = _wheelOf[s.Kind]; var flat = _flatWheelOf[s.Kind]; if (whole < 0) return;
        ref readonly var r = ref _rides[s.Ride - 1]; var b = _blend; var o = (s.Ride - 1) * RideMaths.Most; var size = body.Place.W;
        var at = new Vector3(body.Place.X, body.Place.Y, body.Place.Z); var old = new Vector3(body.OldPlace.X, body.OldPlace.Y, body.OldPlace.Z);
        var steer = r.Steer0 + (r.Steer1 - r.Steer0) * b; float spinL = r.SpinL0 + (r.SpinL1 - r.SpinL0) * b, spinR = r.SpinR0 + (r.SpinR1 - r.SpinR0) * b;
        var half = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI); var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, steer);
        foreach (var w in kind.WheelPieces)
        {
            var j = Math.Clamp(w.Point, 0, RideMaths.Most - 1); var lift = _rideLift0[o + j] + (_rideLift1[o + j] - _rideLift0[o + j]) * b; if (!float.IsFinite(lift)) lift = 0;
            var hub = w.At + new Vector3(0, lift - (w.Flat ? kind.WheelRadius - kind.FlatRadius : 0), 0);
            var local = w.Steered ? turned : Quaternion.Identity; if (w.Right) local *= half;
            if (!w.Flat) local *= Quaternion.CreateFromAxisAngle(Vector3.UnitZ, w.Right ? spinR : -spinL);
            var kindOf = w.Flat && flat >= 0 ? flat : whole;
            Piece(kindOf, at + Vector3.Transform(hub * size, body.Turn), Quaternion.Normalize(body.Turn * local), old + Vector3.Transform(hub * size, body.OldTurn), Quaternion.Normalize(body.OldTurn * local), size, in body, s.Own);
        }
    }

    /// <summary>The turn of a hull whose up is <paramref name="up"/> facing the rules' <paramref name="yaw"/>, as the crowd draws it (for points in its frame: exhausts).</summary>
    public static Quaternion HullTurn(Vector3 up, float yaw) => Quaternion.Normalize(Tilt(up.LengthSquared() > 1e-6f && float.IsFinite(up.X + up.Y + up.Z) ? Vector3.Normalize(up) : Vector3.UnitY) * Facing(float.IsFinite(yaw) ? yaw : 0));

    /// <summary>For the headlamps (Places/PlacesPart.cs): where body <paramref name="id"/>'s hull was last drawn and how it was turned (picture space), and its crowd kind.
    /// False: not drawn, or not ours to say.</summary>
    public bool HullOf(int id, out Vector3 at, out Quaternion turn, out CrowdKind? kind)
    {
        at = default; turn = Quaternion.Identity; kind = null; var i = Find(id); if (i < 0) return false; ref readonly var s = ref _slots[i];
        if (!s.Drawn || s.Kind == ushort.MaxValue || s.Act == Act.Dead || !float.IsFinite(s.WasAt.X + s.WasAt.Y + s.WasAt.Z)) return false;
        at = s.WasAt; turn = s.WasTurn; kind = _kinds[s.Kind]; return true;
    }

    /// <summary>v0.3.9 (v039-fix-picture): for a stretcher (StretcherDraw.cs): where body <paramref name="id"/> stands in the frame being drawn (picture space), eased between the ticks as he is
    /// drawn himself. Asked after this part's Frame. False: he is not in the picture, or does something else than <paramref name="act"/> (a bearer climbing out of a trench still bears).</summary>
    public bool CarryNow(int id, Act act, out Vector3 at)
    {
        at = default; var i = id < 0 ? -1 : Find(id); if (i < 0) return false; ref var s = ref _slots[i]; if (s.Seen == 0 || s.Kind == ushort.MaxValue || s.Act != act && !(s.Act == Act.Emerge && act != Act.OnStretcher)) return false;
        at = Where(ref s).Item1; return float.IsFinite(at.X + at.Y + at.Z);
    }
}
