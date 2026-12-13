using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Net;

// v0.3 (mp-netwar): the guest reads frames (docs/ONLINE.md 7.1) into a queue of ticks, and steps through them. Nothing in a frame is trusted: every count is checked against Wire's
// limits, every kind against the kinds this war has, every place for being a number; a frame that breaks one is dropped (and counted as broken), and the guest asks for a full one.
public sealed partial class RemoteWar
{
    /// <summary>One frame as read (the bodies and places whole, as the guest holds them after it), or a run of ground pages.</summary>
    private sealed class FrameState
    {
        public long Tick; public int Ticks; public int Refs; public bool IsPages, PagesLast;
        public BodyView[] Bodies = new BodyView[256]; public int[] Groups = new int[256]; public int N;
        public PlaceView[] Places = new PlaceView[64]; public int PN;
        public Happening[] H = new Happening[256]; public byte[] HTick = new byte[256]; public int HN;
        public RoundView[] Rounds = new RoundView[16]; public int RN;
        /// <summary>v0.3.1 (protocol 2): Sec.Moved.</summary>
        public Moved[] Moves = new Moved[16]; public int MN;
        /// <summary>v0.3.10 (protocol 9): Sec.Craft.</summary>
        public CraftView[] Craft = new CraftView[8]; public int VN;
        public SteerNow Steer = SteerNow.Nobody;
        public GroundOp[] Ops = new GroundOp[64]; public int ON;
        public (int X, int Z, ulong Hash)[] Checks = new (int, int, ulong)[16]; public int CN;
        public readonly List<(int X, int Z, uint[] Heights)> Pages = [];
    }

    private readonly object _q = new(); private readonly Queue<FrameState> _frames = new(); private readonly Stack<FrameState> _pool = new(); private FrameState? _lastDecoded, _shown;
    private int _sub; private bool _priming = true; private readonly Stack<uint[]> _spareHeights = new();
    private BodyView[] _vb = new BodyView[256], _vb2 = new BodyView[256]; private int[] _vg = new int[256], _vg2 = new int[256]; private int _vn;
    private PlaceView[] _vp = new PlaceView[64]; private int _vpn; private Happening[] _vh = new Happening[256]; private int _vhn;
    private RoundView[] _vr = new RoundView[16]; private int _vrn; private SteerNow _steer = SteerNow.Nobody;
    private CraftView[] _vc = new CraftView[8], _vc2 = new CraftView[8]; private int _vcn; // v0.3.10 (protocol 9): the aircraft shown now, and room for the next tick's
    private Moved[] _vm = new Moved[16]; private int _vmn; // v0.3.1: the moves of the frames shown this Step (CopyMoved; cleared at Step's start), none on the ticks between
    private readonly PackR _s1 = new(), _s2 = new(); private int[] _gone = new int[256], _chId = new int[256], _chGroup = new int[256]; private BodyBits[] _chMask = new BodyBits[256]; private BodyView[] _chV = new BodyView[256];
    private readonly List<(int X, int Z, ulong Hash)> _differ = [];
    private byte[] _seen = new byte[IWar.SeenSide * IWar.SeenSide]; private int _seenVersion; private byte[] _watched = []; private int _watchedSide, _watchedVersion; private float _watchedSquare = 64;

    private FrameState Acquire() { var f = _pool.Count > 0 ? _pool.Pop() : new FrameState(); f.Refs = 0; f.IsPages = f.PagesLast = false; f.N = f.PN = f.HN = f.RN = f.ON = f.CN = f.MN = f.VN = 0; f.Steer = SteerNow.Nobody; return f; }
    private static void Hold(FrameState f) => f.Refs++;
    private void Release(FrameState? f)
    {
        if (f is null || --f.Refs > 0) return; foreach (var p in f.Pages) _spareHeights.Push(p.Heights); f.Pages.Clear(); if (_pool.Count < 32) _pool.Push(f);
    }

    /// <summary>Forgets every frame not yet stepped (a reconnect: the host goes on from the last tick we stepped). Under _q.</summary>
    private void Forget()
    {
        while (_frames.Count > 0) Release(_frames.Dequeue()); Release(_lastDecoded); _lastDecoded = null; _sub = 0; _wantFull = false; _priming = true;
    }

    // ---- Reading (window thread, under Gate)

    private void TakeFrame(PackR r)
    {
        var tick = r.I64(); int ticks = r.U8(); int full = r.U8(); var baseTick = r.I64(); if (ticks == 0 || full > 2 || tick < 0) throw new BrokenFrame("frame head");
        lock (_q)
        {
            var b = full != 0 ? null : _lastDecoded;
            if (full == 0 && (b is null || b.Tick != baseTick || _wantFull)) { _wantFull = true; return; } // a frame went missing: ask for a full one (Ack -1)
            if (b is not null && tick <= b.Tick) throw new BrokenFrame("tick");
            int bodiesAt = -1, bodiesLen = 0, placesAt = -1, placesLen = 0; var f = Acquire(); f.Tick = tick; f.Ticks = ticks;
            try
            {
                // Panels and fog first (the kinds of bodies may come with this very frame), then the rest in order.
                while (r.More)
                {
                    var id = r.U8(); var len = (int)Math.Min(r.U32(), int.MaxValue); r.Section(_s1, len);
                    switch (id)
                    {
                        case Sec.Panels: ReadPanels(_s1); break;
                        case Sec.Fog: ReadFog(_s1, full != 0); break;
                        case Sec.Bodies: bodiesAt = _s1.At; bodiesLen = len; break;
                        case Sec.Places: placesAt = _s1.At; placesLen = len; break;
                        case Sec.Happenings: ReadHappenings(_s1, f); break;
                        case Sec.Rounds: { var n = _s1.Count(Wire.MostListItems); Grow(ref f.Rounds, n); for (var i = 0; i < n; i++) { var x = Packer<RoundView>.Read(_s1); if (float.IsFinite((float)(x.FromX + x.FromZ + x.ToX + x.ToZ) + x.FromY + x.ToY + x.Left + x.Lands)) f.Rounds[f.RN++] = x; } break; }
                        case Sec.Craft: { var n = _s1.Count(Wire.MostListItems); Grow(ref f.Craft, n); for (var i = 0; i < n; i++) { var x = Packer<CraftView>.Read(_s1); if (float.IsFinite(x.X + x.Y + x.Z + x.ToX + x.ToY + x.ToZ + x.Speed + x.Yaw + x.Nose + x.Roll + x.Health + x.Wheels + x.Doors + x.TaskX + x.TaskZ + x.TaskToX + x.TaskToZ + x.TaskReach + x.GunYaw + x.GunPitch + x.DoorYaw + x.DoorPitch + x.Hook)) f.Craft[f.VN++] = x; } break; } // v0.3.10 (protocol 9)
                        case Sec.Steer: f.Steer = Packer<SteerNow>.Read(_s1); break;
                        case Sec.Moved: { var n = _s1.Count(Wire.MostListItems); Grow(ref f.Moves, n); for (var i = 0; i < n; i++) f.Moves[f.MN++] = Packer<Moved>.Read(_s1); break; } // v0.3.1 (protocol 2)
                        case Sec.Ground: { var n = _s1.Count(Wire.MostGroundOps); Grow(ref f.Ops, n); for (var i = 0; i < n; i++) if (GroundTaker.ReadOp(_s1, HalfSize, out var op)) f.Ops[f.ON++] = op; break; }
                        case Sec.Check: { int n = _s1.U16(); Grow(ref f.Checks, n); for (var i = 0; i < n; i++) f.Checks[f.CN++] = (_s1.I32(), _s1.I32(), _s1.U64()); break; }
                        default: break; // a section this build doesn't know
                    }
                }
                var dt = b is null ? 0 : (tick - b.Tick) / (float)ISimView.TicksPerSecond;
                if (bodiesAt >= 0) { r.Reset(r.Buffer, bodiesAt, bodiesAt + bodiesLen); ReadBodies(r, b, f, dt); }
                else if (b is not null) CopyBodies(b, f, dt);
                if (placesAt >= 0) { r.Reset(r.Buffer, placesAt, placesAt + placesLen); ReadPlaces(r, b, f); }
                else if (b is not null) { Grow(ref f.Places, b.PN); System.Array.Copy(b.Places, f.Places, b.PN); f.PN = b.PN; }
            }
            catch { Release(Held(f)); throw; }
            if (full != 0) { _wantFull = false; _catching = full == 2; if (!_gotFirst) GameLog.Say(Area.Game, "Online: the host's first frame came."); _gotFirst = true; }
            Hold(f); _frames.Enqueue(f); if (_lastDecoded is not null) Release(_lastDecoded); Hold(f); _lastDecoded = f;
        }
    }

    private static FrameState Held(FrameState f) { f.Refs++; return f; }

    private void TakePages(PackR r)
    {
        lock (_q) { var f = Acquire(); f.IsPages = true; f.PagesLast = GroundTaker.ReadPages(r, HalfSize, f.Pages, _spareHeights); Hold(f); _frames.Enqueue(f); }
    }

    private void ReadBodies(PackR r, FrameState? b, FrameState f, float dt)
    {
        var goneN = r.Count(Wire.MostBodies); Grow(ref _gone, goneN); var last = 0; for (var i = 0; i < goneN; i++) { var id = last + r.VarI32(); if (i > 0 && id <= last) throw new BrokenFrame("gone order"); _gone[i] = last = id; }
        var chN = r.Count(Wire.MostBodies); Grow(ref _chId, chN); Grow(ref _chMask, chN); Grow(ref _chV, chN); Grow(ref _chGroup, chN); last = 0;
        for (var i = 0; i < chN; i++)
        {
            var id = last + r.VarI32(); if (i > 0 && id <= last) throw new BrokenFrame("body order"); last = id; var m = (BodyBits)r.VarU32() & BodyBits.All;
            _chId[i] = id; _chMask[i] = m; _chV[i] = default; _chGroup[i] = -1; ReadBody(r, m, ref _chV[i], ref _chGroup[i]); _chV[i].Id = id;
        }
        var most = (b?.N ?? 0) + chN; if (most > Wire.MostBodies) throw new BrokenFrame("bodies"); Grow(ref f.Bodies, most); Grow(ref f.Groups, most); f.N = 0;
        int gi = 0, ci = 0;
        if (b is not null)
            for (var i = 0; i < b.N; i++)
            {
                var id = b.Bodies[i].Id; while (gi < goneN && _gone[gi] < id) gi++; if (gi < goneN && _gone[gi] == id) { gi++; continue; }
                while (ci < chN && _chId[ci] < id) New(f, ci++);
                var e = b.Bodies[i]; var g = b.Groups[i]; e.ActTime += dt;
                if (ci < chN && _chId[ci] == id) { BodyWire.Take(ref e, ref g, _chMask[ci], _chV[ci], _chGroup[ci]); ci++; Check(e); }
                f.Bodies[f.N] = e; f.Groups[f.N++] = g;
            }
        while (ci < chN) New(f, ci++);
    }

    private void New(FrameState f, int ci)
    {
        if ((_chMask[ci] & (BodyBits.Ident | BodyBits.Place | BodyBits.Act)) != (BodyBits.Ident | BodyBits.Place | BodyBits.Act)) throw new BrokenFrame("new body");
        var e = default(BodyView); var g = -1; e.Carrier = e.Within = e.By = e.Killer = e.Helper = e.Helper2 = -1; BodyWire.Take(ref e, ref g, _chMask[ci], _chV[ci], _chGroup[ci]); Check(e); f.Bodies[f.N] = e; f.Groups[f.N++] = g;
    }

    private void Check(in BodyView e)
    {
        if (e.Kind >= _kinds.Length || (byte)e.Side > 2 || !Enum.IsDefined(e.Act) || (byte)e.Pose > 2 || !float.IsFinite(e.Lift + e.Yaw + e.AimYaw + e.ActTime + e.Health)) throw new BrokenFrame("body");
        // review 13: the rest of the numbers the picture uses (AimPitch may be NaN: a Plough's arm stowed; never infinite) and the veterancy it looks up (0..3)
        if (!float.IsFinite(e.Velocity.X + e.Velocity.Y + e.Steer + e.Slip) || float.IsInfinity(e.AimPitch) || e.Level > 3) throw new BrokenFrame("body");
    }

    private static void CopyBodies(FrameState b, FrameState f, float dt)
    {
        Grow(ref f.Bodies, b.N); Grow(ref f.Groups, b.N); System.Array.Copy(b.Bodies, f.Bodies, b.N); System.Array.Copy(b.Groups, f.Groups, b.N); f.N = b.N; for (var i = 0; i < f.N; i++) f.Bodies[i].ActTime += dt;
    }

    /// <summary>The fields of a mask, read exactly as BodyWire.Write writes them.</summary>
    private static void ReadBody(PackR r, BodyBits m, ref BodyView b, ref int group)
    {
        if ((m & BodyBits.Ident) != 0) { b.Kind = r.U16(); b.Side = (Side)r.U8(); b.Look = r.U8(); b.Level = r.U8(); b.Slot = r.U8(); b.Role = r.U8(); b.Officer = r.Bool(); b.Born = r.I32(); b.Rank = r.U8(); }
        if ((m & BodyBits.Act) != 0) b.Act = (Act)r.U8();
        if ((m & BodyBits.Place) != 0) { b.X = r.I32() / 1000.0; b.Z = r.I32() / 1000.0; }
        if ((m & BodyBits.Lift) != 0) b.Lift = r.F32();
        if ((m & BodyBits.Yaw) != 0) { b.Yaw = r.F32(); b.AimYaw = r.F32(); }
        if ((m & BodyBits.Velocity) != 0) b.Velocity = new Vector2(r.F16(), r.F16());
        if ((m & BodyBits.ActTime) != 0) b.ActTime = r.F32();
        if ((m & BodyBits.Health) != 0) b.Health = r.F16();
        if ((m & BodyBits.Parts) != 0) b.PartsLost = r.U16();
        if ((m & BodyBits.Load) != 0) b.Load = new Cargo(r.U16(), r.U16());
        if ((m & BodyBits.Carrier) != 0) { b.Carrier = r.I32(); b.Within = r.I32(); }
        if ((m & BodyBits.Where) != 0) { b.Where = r.U8(); b.By = r.I32(); }
        if ((m & BodyBits.Flags) != 0) { var fl = r.U8(); b.Asleep = (fl & 1) != 0; b.Broken = (fl & 2) != 0; b.Pose = (BodyPose)r.U8(); }
        if ((m & BodyBits.AimPitch) != 0) b.AimPitch = r.F32();
        if ((m & BodyBits.Rack) != 0) { b.Rockets = r.U8(); b.Legs = r.U8(); }
        if ((m & BodyBits.Job) != 0) { b.Job = r.U8(); b.JobOf = r.U16(); }
        if ((m & BodyBits.Move) != 0) { b.Move = r.U8(); b.Killer = r.I32(); }
        if ((m & BodyBits.Wheel) != 0) { b.Steer = r.F16(); b.Slip = r.F16(); }
        if ((m & BodyBits.Charge) != 0) b.Charge = r.U8();
        if ((m & BodyBits.Group) != 0) group = r.I32();
        if ((m & BodyBits.Tip) != 0) b.Tip = r.F32();
        if ((m & BodyBits.Grow) != 0) { b.GrowPart = r.U8(); b.Grow = r.U8(); }
        if ((m & BodyBits.Marks) != 0) { b.Marks = (BodyMarks)r.U16(); b.Helper = r.I32(); b.Helper2 = r.I32(); }
    }

    private void ReadPlaces(PackR r, FrameState? b, FrameState f)
    {
        var goneN = r.Count(Wire.MostPlaces); Grow(ref _gone, goneN); var last = 0; for (var i = 0; i < goneN; i++) { var id = last + r.VarI32(); if (i > 0 && id <= last) throw new BrokenFrame("gone order"); _gone[i] = last = id; }
        var chN = r.Count(Wire.MostPlaces); var most = (b?.PN ?? 0) + chN; if (most > Wire.MostPlaces + Wire.MostPlaces) throw new BrokenFrame("places"); Grow(ref f.Places, most); f.PN = 0;
        int bi = 0, gi = 0; last = 0;
        void Keep(int upTo) // the held places with ids below upTo, less the gone
        {
            while (b is not null && bi < b.PN && b.Places[bi].Id < upTo) { var id = b.Places[bi].Id; while (gi < goneN && _gone[gi] < id) gi++; if (gi < goneN && _gone[gi] == id) { gi++; bi++; continue; } f.Places[f.PN++] = b.Places[bi++]; }
        }
        for (var i = 0; i < chN; i++)
        {
            var id = last + r.VarI32(); if (i > 0 && id <= last) throw new BrokenFrame("place order"); last = id; Keep(id); var tag = r.U8();
            var had = b is not null && bi < b.PN && b.Places[bi].Id == id;
            if (tag == 0) { var p = Packer<PlaceView>.Read(r); if (p.Id != id || p.Kind >= _kinds.Length || (byte)p.Side > 2 || !double.IsFinite(p.X + p.Z) || !float.IsFinite(p.Yaw + p.Built + p.Health + p.Busy + p.Full)) throw new BrokenFrame("place"); f.Places[f.PN++] = p; }
            else if (tag == 1 && had) { var p = b!.Places[bi]; p.Busy = r.F16(); p.Full = r.F16(); f.Places[f.PN++] = p; }
            else throw new BrokenFrame("place tag");
            if (had) bi++;
        }
        Keep(int.MaxValue);
    }

    private void ReadHappenings(PackR r, FrameState f)
    {
        var n = r.Count(Wire.MostHappenings); Grow(ref f.H, n); Grow(ref f.HTick, n);
        for (var i = 0; i < n; i++)
        {
            var at = r.U8(); var h = Packer<Happening>.Read(r);
            if (!Enum.IsDefined(h.Kind) || !double.IsFinite(h.X + h.Z) || !float.IsFinite(h.At + h.Lift + h.Size + h.From.X + h.From.Y + h.From.Z)) throw new BrokenFrame("happening");
            f.H[f.HN] = h; f.HTick[f.HN++] = (byte)Math.Min(at, f.Ticks - 1);
        }
    }

    private void ReadFog(PackR r, bool full)
    {
        int parts = r.U8(); if (parts > 2) throw new BrokenFrame("fog");
        for (var p = 0; p < parts; p++)
        {
            var which = r.U8();
            if (which == 0)
            {
                var version = r.I32(); var n = r.U32(); if (n != (uint)_seen.Length) throw new BrokenFrame("seen"); var x = r.Bytes((int)n); if (full) System.Array.Clear(_seen);
                for (var i = 0; i < _seen.Length; i++) _seen[i] ^= x[i]; _seenVersion = version == _seenVersion ? version + 1 : version;
            }
            else if (which == 1)
            {
                int side = r.U16(); var square = r.F32(); var version = r.I32(); var n = r.U32(); if (side is 0 or > 4096 || n != (uint)(side * side) || !(square > 0) || !float.IsFinite(square)) throw new BrokenFrame("watched");
                var x = r.Bytes((int)n); if (full || side != _watchedSide || _watched.Length != (int)n) { _watched = new byte[n]; _watchedSide = side; }
                for (var i = 0; i < _watched.Length; i++) _watched[i] ^= x[i]; _watchedSquare = square; _watchedVersion = version == _watchedVersion ? version + 1 : version;
            }
            else throw new BrokenFrame("fog part");
        }
    }

    private static void Grow<T>(ref T[] a, int n) { if (a.Length < n) System.Array.Resize(ref a, Math.Max(n, a.Length * 2)); }

    // ---- Stepping (under _q and the ground's lock)

    /// <summary>Ground pages at the head of the queue go onto the ground now (they came after every frame before them).</summary>
    private void LeadingPages()
    {
        while (_frames.Count > 0 && _frames.Peek().IsPages)
        {
            var f = _frames.Dequeue(); foreach (var (x, z, h) in f.Pages) Earth.SetHeights(x, z, h); if (f.PagesLast) _catching = false; Release(f);
        }
    }

    /// <summary>v0.3.1 (sounds): the seconds of the host's war the bodies just shown are fresh for: a frame's length on its last tick (an act begun in that time began now), 0 on the
    /// ticks part way (their acts are carried from the last frame shown, and nothing begins).</summary>
    public float FreshSeconds { get; private set; }

    /// <summary>One tick of the frame at the head: its happenings of that tick; on its last tick its bodies, places, rounds, steering, ground changes and checks, else the bodies
    /// part way from the last shown to it.</summary>
    private void One()
    {
        if (_frames.Count == 0 || _frames.Peek().IsPages) return; /* v0.3.1 (v031-regroup): _vmn is cleared once per Step (as _vhn), so a catch-up Step keeps both frames' moves */ var f = _frames.Peek(); var last = _sub >= f.Ticks - 1;
        for (var k = 0; k < f.HN; k++) if (f.HTick[k] == _sub || last && f.HTick[k] > _sub) { if (_vhn == _vh.Length) System.Array.Resize(ref _vh, _vh.Length * 2); _vh[_vhn++] = f.H[k]; }
        if (last)
        {
            Grow(ref _vb, f.N); Grow(ref _vg, f.N); System.Array.Copy(f.Bodies, _vb, f.N); System.Array.Copy(f.Groups, _vg, f.N); _vn = f.N;
            Grow(ref _vp, f.PN); System.Array.Copy(f.Places, _vp, f.PN); _vpn = f.PN; Grow(ref _vr, f.RN); System.Array.Copy(f.Rounds, _vr, f.RN); _vrn = f.RN; Fly(f, 1); /* v0.3.10 */ _steer = f.Steer; Grow(ref _vm, _vmn + f.MN); System.Array.Copy(f.Moves, 0, _vm, _vmn, f.MN); _vmn += f.MN;
            for (var i = 0; i < f.ON; i++) GroundOps.Replay(Earth, f.Ops[i]);
            if (f.CN > 0) { _differ.Clear(); for (var i = 0; i < f.CN; i++) { var (x, z, h) = f.Checks[i]; var mine = Earth.HeightHash(x, z); if (mine != h) _differ.Add((x, z, mine)); } if (_differ.Count > 0) { GroundTaker.Differ(_stepW, _differ); Pipe.Send(_stepW.Written); } }
            FreshSeconds = (float)f.Ticks / ISimView.TicksPerSecond; Tick = f.Tick; _stepped = f.Tick; _frames.Dequeue(); if (_shown is not null) Release(_shown); _shown = f; _sub = 0; // the queue's hold passes to _shown
        }
        else
        {
            FreshSeconds = 0; var t = (_sub + 1f) / f.Ticks; Grow(ref _vb2, f.N); Grow(ref _vg2, f.N); var j = 0;
            for (var i = 0; i < f.N; i++)
            {
                var e = f.Bodies[i]; while (j < _vn && _vb[j].Id < e.Id) j++;
                if (j < _vn && _vb[j].Id == e.Id)
                {
                    ref readonly var a = ref _vb[j]; var flies = e.Where == 7 && a.Where == 7; var high = flies ? float.Lerp(Ground(a.X, a.Z) + a.Lift, Ground(e.X, e.Z) + e.Lift, t) : 0; // v0.3.10 (v0310-picture): aboard an aircraft: part way between the two heights themselves, as Fly has his aircraft; his Lift counts from a ground that runs away under him
                    e.X = a.X + (e.X - a.X) * t; e.Z = a.Z + (e.Z - a.Z) * t; e.Lift = flies ? MathF.Max(0, high - Ground(e.X, e.Z)) : a.Lift + (e.Lift - a.Lift) * t;
                    if (MathF.Abs(e.Yaw - a.Yaw) < MathF.PI) e.Yaw = a.Yaw + (e.Yaw - a.Yaw) * t; if (MathF.Abs(e.AimYaw - a.AimYaw) < MathF.PI) e.AimYaw = a.AimYaw + (e.AimYaw - a.AimYaw) * t;
                    if (e.Act == a.Act) e.ActTime = a.ActTime + 1f / ISimView.TicksPerSecond;
                }
                _vb2[i] = e; _vg2[i] = f.Groups[i];
            }
            (_vb, _vb2) = (_vb2, _vb); (_vg, _vg2) = (_vg2, _vg); _vn = f.N; Fly(f, 1f / (f.Ticks - _sub)); Tick = f.Tick - f.Ticks + 1 + _sub; _sub++;
        }
    }

    /// <summary>v0.3.10 (issue 102): the aircraft a tick on, t of what is left of their way to where the frame has them (1: there). Each starts where it was last shown, so none flies a tick twice or
    /// jumps; one that wasn't shown yet waits at its start until the frame's last tick.</summary>
    private void Fly(FrameState f, float t)
    {
        Grow(ref _vc2, f.VN);
        for (var i = 0; i < f.VN; i++)
        {
            var e = f.Craft[i]; var j = 0; while (j < _vcn && _vc[j].Number != e.Number) j++;
            if (j < _vcn)
            {
                ref readonly var a = ref _vc[j]; e = e with { X = a.ToX, Y = a.ToY, Z = a.ToZ, ToX = a.ToX + (e.ToX - a.ToX) * t, ToY = a.ToY + (e.ToY - a.ToY) * t, ToZ = a.ToZ + (e.ToZ - a.ToZ) * t, Yaw = Part(a.Yaw, e.Yaw, t), Nose = Part(a.Nose, e.Nose, t), Roll = Part(a.Roll, e.Roll, t) };
            }
            else if (t < 1) e = e with { ToX = e.X, ToY = e.Y, ToZ = e.Z };
            _vc2[i] = e;
        }
        (_vc, _vc2) = (_vc2, _vc); _vcn = f.VN;
    }
    /// <summary>Part of the short way round from one angle to another (radians).</summary>
    private static float Part(float from, float to, float t) => MathF.IEEERemainder(from + MathF.IEEERemainder(to - from, MathF.Tau) * t, MathF.Tau);
}
