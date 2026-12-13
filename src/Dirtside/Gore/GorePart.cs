using System.Numerics;
using System.Runtime.CompilerServices;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Gore;

/// <summary>
/// Blood and broken bodies, from what the simulation says happened: Hit, PartOff, Death, Blast, Ground. It decides nothing.
/// Everything lives in fixed arrays; when one is full the event gives less.
/// </summary>
public sealed class GorePart : ILivePart, IOpaquePass
{
    public string Name => "gore";
    public int Order => 120;
    /// <summary>0 none, 1 less (no pieces but lost limbs, a third of the fluid), 2 all of it. The player's gore level in the game menu (play.json "Gore"; Full at first).</summary>
    public static int Level { get; set; } = 2;

    private const int Laters = 49152, Buckets = 256, MaxBleeders = 512, Ids = 65536;
    private const float Tick = 1f / ISimView.TicksPerSecond;
    private struct Later { public Stamp Stamp; public int Next; public bool Keep; }
    private struct Bleeder { public int Body; public float Until, Strength, Lift; public bool Spurt, Human; public Vector3 Side; }
    /// <summary>Born (v0.3.1, v031-regroup): the body's first Id; the pieces it sheds are picked by it, as the crowd picks them (CrowdPart.Sheds, Shreds).</summary>
    private struct Victim { public int Kind, Body, Born; public KindInfo Info; public bool Human; public float Size, Yaw, Time, Worth; public Vector3 At; public uint Shell; public ushort Lost; /* v0.3.11: the parts it had lost by this tick (its death may be drawn a frame later, when the rules have stepped on) */ public IReadOnlyList<string> Parts; }
    /// <summary>A man's breakable parts when his files can't be asked (the rules' bits: rifle 0, arm_l 1, arm_r 2, leg_l 3, leg_r 4, head 5; soldier_*.body.json).</summary>
    public static readonly string[] ManParts = ["rifle", "arm_l", "arm_r", "leg_l", "leg_r", "head", "halves"];
    /// <summary>Build 4 (item 6) STAND-IN look numbers: how far round a lifted corpse its lying pieces are taken up with it (m); a drag smear is laid every
    /// SmearStep metres a thrown body really slides (the rules decide how far: thrown.slide), for at most SmearSeconds after it lands.</summary>
    private const float CarriedReach = 1.5f, SmearStep = 0.4f, SmearSeconds = 6f;
    /// <summary>A thrown body sliding after it landed: where its smear got to, how far it has slid, how big and whose it is.</summary>
    private struct Slider { public int Body; public Vector2 Last; public float Slid, Size, Until; public bool Human, Hard; }
    private readonly Slider[] _sliders = new Slider[256]; private int _sliding;
    // The carcass piece each torn body left, so a carrier that lifts the body takes it up (ring of the latest).
    private readonly int[] _carcassBody = new int[1024], _carcassSlot = new int[1024], _carcassSerial = new int[1024]; private int _carcassNext;

    private readonly GoreGpu _g; private readonly GoreHeights _ground; private readonly GoreStains _stains; private readonly GorePieces _pieces; private readonly GoreFluid _fluid; private readonly GoreDemo? _demo;
    private readonly Later[] _later = new Later[Laters]; private readonly int[] _bucket = new int[Buckets]; private int _free; private long _tick;
    private readonly Bleeder[] _bleed = new Bleeder[MaxBleeders]; private int _bleeding;
    private readonly int[] _idKey = new int[Ids], _idAt = new int[Ids];
    private readonly uint[][] _shells; private Roll _roll = new(4242); private LiveContext _c; private Vector2 _focus; private float _view = 70, _now; private bool _drawn; private long _deaths, _burstTick; private int _bursts; private double _tickMs, _worstTick; private int _ticks;

    public GorePart(LiveContext c)
    {
        _c = c; _g = new GoreGpu(c.Gpu, c.Renderer.Lighting, c.Renderer.Scene, c.Meshes.MaterialSets.Layout);
        _ground = new GoreHeights(c.Gpu, c.Sim); _g.Buffer(12, _ground.Buffer);
        _stains = new GoreStains(_g); _pieces = new GorePieces(_g, _ground, c.Meshes); _fluid = new GoreFluid(_g);
        foreach (IMovingPass m in new IMovingPass[] { _pieces, _fluid }) { c.Renderer.Casters.Add(m); c.Renderer.Moving.Add(m); }
        c.Renderer.Opaque.Add(this); c.Renderer.Before.Add(_stains.Record);
        Array.Fill(_bucket, -1); for (var i = 0; i < Laters; i++) _later[i].Next = i + 1 < Laters ? i + 1 : -1;
        _pieces.Drip = Dripped; _pieces.Struck = Struck; _shells = c.Sim.Kinds.Select(k => k.Looks.Select(Shell).ToArray()).ToArray();
        // Files are read now, not at the first blood: every bug, and (v0.3.11) every body a man is drawn in. The crowd is made before the gore (LiveRun.Make), so it can say which.
        var torn = new List<(string, IReadOnlyList<string>)>(); foreach (var k in c.Sim.Kinds) if (!k.IsPlace && k.Side == Side.Bugs) torn.Add((k.Name, k.Parts)); Crowd.CrowdPart.Current?.GoreFiles(torn);
        foreach (var k in c.Sim.Kinds) if (!k.IsPlace && k.Side == Side.Humans && k.Radius < 1) torn.Add((k.Name, ManParts)); _pieces.LoadAll(torn);
        MakeReady(typeof(GorePart), typeof(GorePieces), typeof(GoreFluid), typeof(GoreStains), typeof(StainList), typeof(GoreHeights), typeof(Ring<Drop>), typeof(Ring<Web>), typeof(Ring<Puff>), typeof(LiveBuffer<PieceGpu>), typeof(LiveBuffer<Stamp>), typeof(Roll));
        if (Environment.GetEnvironmentVariable("DIRTSIDE_GORE_DEMO") is { Length: > 0 } demo) _demo = new GoreDemo(demo);
    }

    /// <summary>v0.3.11 (gore): everything the first wound, blast and severed limb need is compiled while the picture is made: .NET compiles a method at its first call, and the first of each
    /// kind of event took 20 to 40 ms of one frame with it. (The busiest few are marked to be compiled in their fast form at once.)</summary>
    private static void MakeReady(params Type[] types)
    {
        const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.DeclaredOnly | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        foreach (var t in types)
        {
            var of = t.IsGenericType ? t.GenericTypeArguments.Select(a => a.TypeHandle).ToArray() : null;
            foreach (var m in t.GetMethods(all)) if (!m.IsAbstract && !m.ContainsGenericParameters) if (of is null) RuntimeHelpers.PrepareMethod(m.MethodHandle); else RuntimeHelpers.PrepareMethod(m.MethodHandle, of);
        }
    }

    /// <summary>Shell colour by what it is made of (BUG_INDUSTRY.md), square root of linear, and roughness in the last byte.</summary>
    private static uint Shell(string look)
    {
        var (c, r) = look switch
        {
            "iron" => (new Vector3(0.085f, 0.050f, 0.042f), 0.40f),
            "copper" => (new Vector3(0.075f, 0.125f, 0.100f), 0.48f),
            "coal" => (new Vector3(0.022f, 0.021f, 0.022f), 0.50f),
            "stone" => (new Vector3(0.235f, 0.215f, 0.180f), 0.75f),
            "crude" => (new Vector3(0.020f, 0.014f, 0.010f), 0.16f),
            "heavy" => (new Vector3(0.100f, 0.105f, 0.110f), 0.34f),
            _ => (new Vector3(0.105f, 0.074f, 0.050f), 0.46f),
        };
        c = Crowd.CrowdLook.Earthy(c); static uint B(float v) => (uint)Math.Clamp((int)(v * 255f + 0.5f), 0, 255);
        return B(MathF.Sqrt(c.X)) | B(MathF.Sqrt(c.Y)) << 8 | B(MathF.Sqrt(c.Z)) << 16 | B(r) << 24;
    }

    /// <summary>A linear colour and roughness as a piece's look (square root of linear, roughness in the last byte).</summary>
    private static uint Pack(Vector3 c, float rough)
    {
        static uint B(float v) => (uint)Math.Clamp((int)(v * 255f + 0.5f), 0, 255);
        return B(MathF.Sqrt(MathF.Max(0, c.X))) | B(MathF.Sqrt(MathF.Max(0, c.Y))) << 8 | B(MathF.Sqrt(MathF.Max(0, c.Z))) << 16 | B(rough) << 24;
    }

    // ------------------------------------------------------------------ the simulation's ticks

    public void OnTick(LiveContext c)
    {
        _c = c; if (Level == 0) { FromCrowd(c.Sim.Bodies); /* v031-ragdoll: taken, and dropped */ SalveOnly(c); _wait = _done = 0; return; } _goreShown = true;
        var watch = System.Diagnostics.Stopwatch.GetTimestamp(); Torn(double.MaxValue); // v0.3.11 (gore): what the last tick left, before the moves below: its carcasses are kept by the bodies' old Ids
        foreach (ref readonly var m in Crowd.MovedNow.Of(c.Sim)) Moved(m.Was, m.Now); // v0.3.1 (v031-regroup): a body moved to another place: what bleeds, slides or lies torn follows it
        _tick = (long)Math.Round(c.TickTime * ISimView.TicksPerSecond); _now = (float)c.TickTime; Look(c);
        var bodies = c.Sim.Bodies; Table(bodies); var t1 = System.Diagnostics.Stopwatch.GetTimestamp();
        _fluid.Forget(_now - 0.25); Land(_tick); var t2 = System.Diagnostics.Stopwatch.GetTimestamp(); for (var k = Math.Clamp(c.Span, 1, 64); k > 0; k--) _pieces.Tick(); /* v0.3.3 (v033-perf 4a): a 2x/4x batch's flight, a tick at a time */ var t3 = System.Diagnostics.Stopwatch.GetTimestamp(); Bleed(bodies); var t4 = System.Diagnostics.Stopwatch.GetTimestamp(); Slide(bodies); var t5 = System.Diagnostics.Stopwatch.GetTimestamp(); FromCrowd(bodies); // v031-ragdoll: the live ragdolls' pieces handed back
        var war = c.Sim as IWar; foreach (ref readonly var h in c.Sim.Happenings) { if (_demo is not null && h.Kind is not HappeningKind.Ground) continue; if (war is not null && war.Hides(h)) { if (h.Kind == HappeningKind.Death) Unseen(h); continue; } Happen(h, bodies); } // Build 5 (item 14): no blood of what nobody of ours watches
        if (war is not null && c.Due(_tick, 10)) SeenNow(war);
        if (_demo is not null) foreach (var h in _demo.At(_tick)) Happen(h, bodies);
        Torn(Share);
        if (Crowd.CrowdPart.Current is { } crowd) { foreach (var l in crowd.LiftedNow) Lift(l); foreach (var l in crowd.ShedNow) Shed(l, bodies); }
        var end = System.Diagnostics.Stopwatch.GetTimestamp(); var ms = System.Diagnostics.Stopwatch.GetElapsedTime(watch, end).TotalMilliseconds; _tickMs += ms; _ticks++; _worstTick = Math.Max(_worstTick, ms);
        // v0.3.3 (v033-perf 4b): where the tick goes, for the owner's measuring run (measuring only)
        _splitMs[0] += Ms(watch, t1); _splitMs[1] += Ms(t1, t2); _splitMs[2] += Ms(t2, t3); _splitMs[3] += Ms(t3, t4); _splitMs[4] += Ms(t4, t5); _splitMs[5] += Ms(t5, end);
    }

    private static double Ms(long from, long to) => System.Diagnostics.Stopwatch.GetElapsedTime(from, to).TotalMilliseconds;
    /// <summary>v0.3.3 (v033-perf 4b): summed ms of the tick's parts: the body table, the late stains, the pieces, bleeding, sliding, the happenings and the rest.</summary>
    private readonly double[] _splitMs = new double[6];

    /// <summary>
    /// v0.3.3 (v033-perf 4b): the body table (Id to place in the list) kept from tick to tick instead of cleared (65,536 entries) and filled again each tick. A body still where it
    /// was costs one look. Otherwise its chain is walked (at most 32 steps, as before): an entry with its Id is pointed at its new place; else it takes the first stale entry on the
    /// way (one whose place no longer holds its Id: a body gone or moved), else the first empty one. Ids are never used twice in one war, and <see cref="Index"/> checks every answer
    /// against the list, so a stale entry is never taken for a live body. When half the table has ever been taken, it is cleared and filled again once (rare).
    /// </summary>
    private void Table(ReadOnlySpan<BodyView> bodies)
    {
        if (_hashOf.Length < bodies.Length) Array.Resize(ref _hashOf, Math.Max(bodies.Length, _hashOf.Length * 2));
        if (_filled > Ids / 2)
        {
            Array.Clear(_idAt); Array.Clear(_hashOf); _filled = 0;
            for (var i = 0; i < bodies.Length; i++)
            {
                var k = bodies[i].Id * 40503 & Ids - 1; var n = 0; while (_idAt[k] != 0 && n++ < 32) k = k + 1 & Ids - 1;
                if (n < 32) { _idKey[k] = bodies[i].Id; _idAt[k] = i + 1; _hashOf[i] = k + 1; _filled++; }
            }
            return;
        }
        for (var i = 0; i < bodies.Length; i++)
        {
            var id = bodies[i].Id; var was = _hashOf[i] - 1; if (was >= 0 && _idAt[was] == i + 1 && _idKey[was] == id) continue;
            var k = id * 40503 & Ids - 1; var stale = -1; var found = -1; var n = 0;
            for (; n < 32 && _idAt[k] != 0; n++, k = k + 1 & Ids - 1)
            {
                if (_idKey[k] == id) { found = k; break; }
                if (stale < 0) { var at = _idAt[k] - 1; if ((uint)at >= (uint)bodies.Length || bodies[at].Id != _idKey[k]) stale = k; }
            }
            if (found < 0) { if (stale >= 0) found = stale; else if (n < 32 && _idAt[k] == 0) { found = k; _filled++; } }
            if (found < 0) { _hashOf[i] = 0; continue; } // a chain this long: not kept, as before
            _idKey[found] = id; _idAt[found] = i + 1; _hashOf[i] = found + 1;
        }
    }
    /// <summary>v0.3.3 (v033-perf 4b): by body: 1 + the table entry it sat in last tick (0: none); and how many entries have ever been taken since the table was last cleared.</summary>
    private int[] _hashOf = []; private int _filled;

    /// <summary>v0.3.1 (v031-medbug): with the gore level at none, the Medbug's salve is still shown (it heals; it is not gore): only its drops fly, and no blood is left over
    /// from before the level was set (the fluid is cleared once). Ground changes are still noted, so the drops land on the ground as it is.</summary>
    private bool _goreShown = true;
    private void SalveOnly(LiveContext c)
    {
        if (_goreShown) { _fluid.Clear(); _goreShown = false; }
        _tick = (long)Math.Round(c.TickTime * ISimView.TicksPerSecond); _now = (float)c.TickTime; Look(c); _fluid.Forget(_now - 0.25); var war = c.Sim as IWar;
        foreach (ref readonly var h in c.Sim.Happenings)
        {
            if (h.Kind == HappeningKind.Ground) _ground.Changed((float)h.X, (float)h.Z, h.Size * 2.2f);
            else if (h.Kind == HappeningKind.Salve && _demo is null && !(war is not null && war.Hides(h))) Salve(h);
        }
    }

    private void Look(LiveContext c)
    {
        _focus = new Vector2((float)(c.Camera.Focus.X + c.OriginX), (float)(c.Camera.Focus.Z + c.OriginZ)); _view = c.Camera.ViewWidthMetres; _ground.Now = _tick; _ground.Centre(_focus.X, _focus.Y);
    }

    private int Index(int id)
    {
        if (id < 0) return -1;
        var bodies = _c.Sim.Bodies; // v0.3.3 (v033-perf 4b): the table is kept between ticks, so each answer is checked against the list (a body gone since gives -1, as before)
        var k = id * 40503 & Ids - 1; for (var n = 0; n < 33 && _idAt[k] != 0; n++, k = k + 1 & Ids - 1) if (_idKey[k] == id) { var i = _idAt[k] - 1; return (uint)i < (uint)bodies.Length && bodies[i].Id == id ? i : -1; }
        return -1;
    }

    /// <summary>How much detail something there is worth: 1 in a normal view, less far out of it or when the view is very wide.</summary>
    private float Worth(float x, float z)
    {
        var d = Vector2.Distance(new Vector2(x, z), _focus) / (_view * 0.62f); return (d < 1 ? 1f : MathF.Max(0.12f, 1f / (d * d))) * Math.Clamp(110f / _view, 0.5f, 1f) * (Level == 1 ? 0.35f : 1f) * Math.Clamp(2.2f - 2.4f * _fluid.Crowded, 0.15f, 1f);
    }

    // Build 5 (item 14, Z5-critic C3: stains and gore drawn as last seen on ground our side has watched). A bug that died where nobody of ours watched leaves no spray and no
    // flying gore, but its stain is there when we next look: the place waits here (bounded, the oldest give way) and the stain is laid, already settled, once it is watched.
    private const int MostUnseen = 512; private readonly Vector2[] _unseen = new Vector2[MostUnseen]; private int _unseenN, _unseenNext;
    private void Unseen(in Happening h) { var at = _unseenN < MostUnseen ? _unseenN++ : _unseenNext++ % MostUnseen; _unseen[at] = new Vector2((float)h.X, (float)h.Z); }
    private void SeenNow(IWar war)
    {
        for (var k = 0; k < _unseenN; k++)
        {
            var p = _unseen[k]; if (!war.WatchedAt(p.X, p.Y)) continue; var at = new Vector3(p.X, _ground.At(p.X, p.Y), p.Y);
            Stain(StampKind.Splat, at + Around(0.3f), _roll.Range(0.3f, 0.6f), default, 0.8f, _now, false); Stain(StampKind.Pool, at, _roll.Range(0.5f, 0.8f), default, 0.5f, _now, false);
            _unseen[k--] = _unseen[--_unseenN];
        }
    }

    private void Happen(in Happening h, ReadOnlySpan<BodyView> bodies)
    {
        float x = (float)h.X, z = (float)h.Z;
        switch (h.Kind)
        {
            case HappeningKind.Hit or HappeningKind.PartOff or HappeningKind.Death:
            {
                // A demo death has no body: its kind is -1 - Body and its heading comes with it.
                var i = Index(h.Body); var kind = h.Body < 0 ? -1 - h.Body : i >= 0 ? bodies[i].Kind : 0; var info = _c.Sim.Kinds[kind]; if (info.IsPlace || info.Side == Side.Humans && info.Radius >= 1) return; // Build 4: trucks, ploughs and tanks don't bleed
                var look = i >= 0 ? bodies[i].Look : 0; var shells = _shells[kind]; var human = info.Side == Side.Humans;
                // v0.3.3 (v033-bomber, review): a death comes at its own height (a Mourner killed aloft, a Medbug on a back: the rules' Lift); a flyer hit or torn in the air bleeds up there.
                var up = h.Kind == HappeningKind.Death ? MathF.Max(0, h.Lift) : i >= 0 && Flyer(info) ? MathF.Max(0, bodies[i].Lift) : 0;
                var v = new Victim
                {
                    Kind = kind, Info = info, Human = human, Size = human ? 0.8f : info.Height / 1.3f, Yaw = i >= 0 ? bodies[i].Yaw : h.Other * 0.01f, At = new Vector3(x, _ground.At(x, z) + up, z), Time = _now + h.At * Tick,
                    Worth = Worth(x, z), Body = h.Body, Born = i >= 0 && bodies[i].Born != 0 ? bodies[i].Born : h.Body, Shell = shells.Length == 0 ? 0 : shells[Math.Min(look, shells.Length - 1)], Parts = info.Parts, Lost = i >= 0 ? bodies[i].PartsLost : (ushort)0,
                };
                if (human) { v.Parts = Crowd.CrowdPart.Current?.PartsOf(kind) ?? ManParts; if (Crowd.CrowdPart.Current?.CoatOf(kind, h.Body) is { } coat) v.Shell = Pack(coat, 0.85f); }
                if (h.Kind == HappeningKind.Hit) Hit(v, h); else if (h.Kind == HappeningKind.PartOff) PartOff(v, h); else if (h.Size < 0.35f || human || _wait >= _waiting.Length) Death(v, h); else _waiting[_wait++] = (v, h);
                break;
            }
            case HappeningKind.Blast when Level == 2:
                _pieces.Stir(new Vector3(x, _ground.At(x, z), z), MathF.Pow(h.Size, 1 / 3f) * 2.4f, MathF.Pow(h.Size, 1 / 3f) * 4.5f); break;
            case HappeningKind.Thrown:
            {
                var i = Index(h.Body); if (i < 0) break; var info = _c.Sim.Kinds[bodies[i].Kind]; var human = info.Side == Side.Humans; if (info.IsPlace || human && info.Radius >= 1) break; // a thrown wreck doesn't bleed
                Landing(h.Body, new Vector3(x, _ground.At(x, z), z), h.From, h.Size, human ? 0.8f : info.Height / 1.3f, human, Worth(x, z)); break;
            }
            case HappeningKind.Salve: Salve(h); break; // v0.3.1 (v031-medbug): a Medbug's gob of salve
            case HappeningKind.Ground:
                _ground.Changed(x, z, h.Size * 2.2f); _pieces.Stir(new Vector3(x, _ground.At(x, z), z), h.Size * 1.3f, 0.5f); if ((GroundShape)h.What is GroundShape.Crater or GroundShape.Trench or GroundShape.Fill) _stains.Dig(x, z, h.Size * 0.95f);
                break;
        }
    }

    // ------------------------------------------------------------------ what each thing does

    private void Hit(in Victim v, in Happening h)
    {
        var dir = Direction(h.From, out _); var at = v.At + new Vector3(0, h.Lift, 0); var s = MathF.Sqrt(v.Size); var much = (0.35f + h.Size) * v.Worth * (v.Human ? 0.5f : 1f);
        if (v.Human && h.What is >= 1 and <= 5) Place(v, h.What, out at, out _); // v0.3.1 (v031-melee, plan 07 B.3): a small bug's blow lands on his arm, leg or head: the burst comes from that joint
        // Out of the far side a fan, out of the near side a small spit.
        Spray(at + dir * 0.2f * v.Size, dir, 0.35f, (int)(13 * much + 1), 3f, 8.5f, 0.006f * s, 0.020f * s, v.Time, v.Human);
        Spray(at - dir * 0.15f * v.Size, -dir + Vector3.UnitY * 0.5f, 0.5f, (int)(4 * much), 1f, 3.5f, 0.005f * s, 0.014f * s, v.Time, v.Human);
        for (var n = (int)(2.6f * much + _roll.Unit()); n > 0; n--)
            String(at, dir * _roll.Range(0.8f, 2f) + Vector3.UnitY, (dir + _roll.Ball() * 0.35f + Vector3.UnitY * 0.3f) * _roll.Range(2.5f, 6f), 0.012f * s, v.Time, _roll.Range(0.45f, 0.8f), v.Human);
        if (!v.Human && h.Size > 0.05f && _roll.Chance(0.35f * v.Worth)) Throw(v, _roll.Chance(0.5f) ? "shard_0" : "shard_1", at, dir * 3f + Vector3.UnitY * 2.5f, 0.55f + 0.2f * s, 0.3f, 0);
        if (!v.Human && v.Worth > 0.3f) Puff(at + dir * 0.15f, dir * 2f, 0.20f * v.Size, 0.35f, v.Time, 0.5f, v.Human);
        if (h.Size is > 0.02f and < 1f) Bleeds(v, h.Lift, 2.5f + 5f * h.Size, 0.35f + h.Size, false, default);
    }

    private void PartOff(in Victim v, in Happening h)
    {
        var dir = Direction(h.From, out var strength); Place(v, h.What, out var at, out var side); var s = MathF.Sqrt(v.Size);
        if (Crowd.CrowdPart.Current?.TornLive(h.Body, h.What) != true) Part(v, h.What, dir * MathF.Min(strength, 14f) * 0.35f + side * 2.2f + Vector3.UnitY * _roll.Range(2f, 4.5f), 1f); // v031-ragdoll: a live ragdoll's limb flies in his ragdoll, drawn by the crowd: not a second, rigid one; v0.3.2 (v032-ragdoll): a falling bug's limb is handed back from its ragdoll (FromCrowd)
        Spray(at, side + Vector3.UnitY * 0.5f + dir * 0.6f, 0.55f, (int)(20 * v.Worth) + 2, 2f, 6.5f, 0.007f * s, 0.028f * s, v.Time, v.Human);
        for (var n = (int)(4 * v.Worth) + 1; n > 0; n--)
            String(at, side + Vector3.UnitY, (side + dir * 0.5f + _roll.Ball() * 0.5f + Vector3.UnitY * 0.4f) * _roll.Range(2f, 5f), 0.017f * s, v.Time, _roll.Range(0.5f, 0.9f), v.Human);
        Bleeds(v, at.Y - v.At.Y, 2.6f, 1f, true, side);
    }

    // ------------------------------------------------------------------ v031-ragdoll: what the live ragdolls hand back

    private readonly Crowd.CrowdPart.RestingPiece[] _restIn = new Crowd.CrowdPart.RestingPiece[256]; private readonly Crowd.CrowdPart.LostLimb[] _untornIn = new Crowd.CrowdPart.LostLimb[256];

    /// <summary>A live ragdoll's torn pieces given back by the crowd (a still taken for another, or a slot wanted while they flew): each becomes the rigid piece from the man's gore file,
    /// placed exactly as his ragdoll last had it, moving as it moved. And tears his ragdoll could not take after all: their rigid piece flies as any torn limb's. Nothing at gore Off.</summary>
    private void FromCrowd(ReadOnlySpan<BodyView> bodies)
    {
        if (Crowd.CrowdPart.Current is not { } crowd) return; var n = crowd.TakeRest(_restIn); var u = crowd.TakeUntorn(_untornIn); if (Level == 0) return;
        for (var i = 0; i < n; i++)
        {
            ref readonly var r = ref _restIn[i]; if ((uint)r.SimKind >= (uint)_c.Sim.Kinds.Count) continue; var info = _c.Sim.Kinds[r.SimKind];
            var bug = info.Side != Side.Humans; // v0.3.2 (v032-ragdoll): a falling bug's limb or head, from its own gore file, in its own shell
            if (_pieces.For(crowd.GoreName(r.Kind) ?? info.Name, crowd.PartsOf(r.SimKind) ?? (bug ? info.Parts : ManParts)) is not { } mine || (uint)r.Part >= (uint)mine.Parts.Length || mine.Parts[r.Part] < 0) continue;
            var shape = mine.Parts[r.Part]; var piece = _pieces.Shapes.All[shape]; var middle = piece.Home ?? piece.Middle; // its middle in the body's bind space
            var shell = crowd.CoatOf(r.SimKind, r.Born) is { } coat ? Pack(coat, 0.85f) : bug && _shells[r.SimKind] is { Length: > 0 } shells ? shells[Math.Min(r.Look, shells.Length - 1)] : 0u;
            _pieces.Throw(shape, r.At + Vector3.Transform(middle * r.Size, r.Turn), r.Turn, r.Speed, Vector3.Zero, r.Size, shell, 0.3f, r.Speed.LengthSquared() > 0.25f ? 0.5f : 0f, true, _now);
        }
        for (var i = 0; i < u; i++)
        {
            var at = Index(_untornIn[i].Body); if (at < 0 || at >= bodies.Length) continue; ref readonly var b = ref bodies[at]; var info = _c.Sim.Kinds[b.Kind]; if (info.IsPlace) continue; float x = (float)b.X, z = (float)b.Z;
            var v = new Victim { Kind = b.Kind, Info = info, Human = info.Side == Side.Humans, Size = info.Side == Side.Humans ? 0.8f : info.Height / 1.3f, Yaw = b.Yaw, At = new Vector3(x, _ground.At(x, z), z), Time = _now, Worth = Worth(x, z), Body = b.Id, Born = b.Born != 0 ? b.Born : b.Id, Parts = info.Parts,
                Shell = _shells[b.Kind] is { Length: > 0 } shells ? shells[Math.Min(b.Look, shells.Length - 1)] : 0 };
            if (v.Human) { v.Parts = crowd.PartsOf(b.Kind) ?? ManParts; if (crowd.CoatOf(b.Kind, b.Id) is { } coat) v.Shell = Pack(coat, 0.85f); }
            Place(v, _untornIn[i].Part, out _, out var side); Part(v, _untornIn[i].Part, side * 2.2f + Vector3.UnitY * _roll.Range(2f, 4.5f), 1f);
        }
    }

    /// <summary>v0.3.3 (v033-bomber): a kind that flies (its wings are parts 12 and 13, BattleSim.Muster.cs).</summary>
    private static bool Flyer(KindInfo info) => info.Parts.Count > 13 && info.Parts[12] == "wing_l";

    /// <summary>v0.3.11 (gore): bugs torn open this tick whose blood is still to be thrown. Each asks the ground some two thousand times, about a tenth of a millisecond; a shell among a
    /// hundred was ten of them in one frame. So the tick and each frame after it do what fits in <see cref="Share"/> ms, and the next tick does the rest first. Every drop, stain and piece
    /// carries its own moment of birth, so one thrown a frame later is where it would have been.</summary>
    private readonly (Victim V, Happening H)[] _waiting = new (Victim, Happening)[1024]; private int _wait, _done; private const double Share = 2.5;
    private void Torn(double most)
    {
        if (_wait == 0) return; var from = System.Diagnostics.Stopwatch.GetTimestamp();
        while (_done < _wait)
        {
            ref var w = ref _waiting[_done++]; w.V.Worth = Worth(w.V.At.X, w.V.At.Z); Death(w.V, w.H); if (Ms(from, System.Diagnostics.Stopwatch.GetTimestamp()) >= most) break;
        }
        if (_done < _wait) return; Array.Clear(_waiting, 0, _wait); _wait = _done = 0; /* no part list of a battle gone is held */
    }

    private void Death(in Victim v, in Happening h)
    {
        // Many in one tick share the air: fewer sheets and strings each, or a shell among a hundred makes a hedge.
        _deaths++; if (_tick != _burstTick) { _burstTick = _tick; _bursts = 0; } var few = 1f / (1f + 0.06f * _bursts++); var dir = Direction(h.From, out var strength); var flat = Vector3.Normalize(new Vector3(dir.X, 0, dir.Z) + new Vector3(0, 0, 1e-4f));
        var s = v.Size; var r = MathF.Sqrt(s); var torn = h.Size; var middle = v.At + new Vector3(0, v.Info.Height * 0.5f, 0);
        if (v.Human)
        {
            Spray(middle, dir, 0.4f, (int)(16 * v.Worth) + 2, 2f, 6f, 0.005f, 0.016f, v.Time, true);
            Stain(StampKind.Splat, v.At + flat * 0.5f, 0.38f, flat * 1.6f, 0.7f, v.Time + 0.25f, true);
            if (torn < 0.8f) return;
            // Build 4 (item 6): torn by a heavy blast. His limbs come off as the rules say (PartOff); here a burst of red, a wider stain and a little meat. Brief and serious.
            Spray(middle, Vector3.UnitY * 0.7f + dir * 0.5f, 0.8f, (int)(40 * v.Worth) + 4, 1.5f, 7f, 0.005f, 0.026f, v.Time, true);
            Stain(StampKind.Burst, v.At + flat * 0.3f, 0.9f, flat * 1.3f, 0.85f, v.Time + 0.08f, true);
            for (var n = Count(2 * v.Worth, 1); n > 0; n--) Throw(v, n % 2 == 0 ? "meat_0" : "meat_1", middle + _roll.Ball() * 0.2f, (dir * _roll.Range(2f, 5f) + Vector3.UnitY * _roll.Range(2f, 4f) + _roll.Ball()), _roll.Range(0.55f, 0.8f), 1f, 0.8f);
            return;
        }
        if (torn < 0.35f)
        {
            // A leg or two goes with the fall (the crowd leaves the same ones out).
            if (v.Body >= 0) for (var k = 0; k < v.Info.Parts.Count; k++) if (Crowd.CrowdPart.Sheds(v.Born, k, v.Info, torn) && Index(v.Body) is var who and >= 0 && (_c.Sim.Bodies[who].PartsLost >> k & 1) == 0) { Place(v, k, out _, out var out_); Part(v, k, dir * 2.2f + out_ * _roll.Range(0.8f, 2.2f) + Vector3.UnitY * _roll.Range(1f, 2.8f), 0.8f); }
            // Fell whole: the shot goes through it, it drops and empties slowly under itself.
            Spray(middle + dir * 0.3f * s, dir + Vector3.UnitY * 0.15f, 0.30f, (int)(26 * v.Worth) + 3, 3f, 8f, 0.007f * r, 0.030f * r, v.Time, false);
            for (var n = (int)(5 * v.Worth) + 1; n > 0; n--)
                String(middle, dir + Vector3.UnitY, (dir + _roll.Ball() * 0.35f + Vector3.UnitY * 0.35f) * _roll.Range(2.5f, 6.5f), 0.018f * r, v.Time, _roll.Range(0.5f, 0.9f), false);
            if (v.Worth > 0.25f) Puff(middle + dir * 0.3f, dir * 2.2f, 0.4f * s, 0.4f, v.Time, 0.7f, false);
            Stain(_roll.Chance(0.4f) ? StampKind.Smear : StampKind.Splat, v.At + flat * _roll.Range(0.5f, 1.1f) * s, _roll.Range(0.30f, 0.62f) * s, flat * _roll.Range(1.1f, 1.9f), 0.8f, v.Time + 0.3f, false);
            if (torn > 0.12f && _roll.Chance(v.Worth)) Throw(v, "shard_0", middle, dir * 2.5f + Vector3.UnitY * 3f, r, 0.6f, 0.3f);
            return;
        }
        // Torn: it opens. Sheets and strings first, then plates, limbs and lumps, mist last.
        var power = MathF.Min(1.6f, 0.75f + strength / 30f) * (0.5f + 0.6f * torn) * MathF.Pow(s, 0.3f); var blown = MathF.Min(strength, 45f) / 45f; var push = dir * (MathF.Min(strength, 45f) * (0.12f + 0.09f * blown)); power *= 1f - 0.35f * blown; // a near blast carries all of it away from itself
        for (var n = Count(7f * torn * v.Worth * few, 1); n > 0; n--) Sheet(middle, _roll.Range(0, MathF.Tau), push, power, r, v.Time);
        for (var n = Count((19 - 8 * blown) * torn * v.Worth * few, 2); n > 0; n--)
        {
            var o = Vector3.Normalize(_roll.Ball() + Vector3.UnitY * (0.65f - 0.45f * blown)) * _roll.Range(2.4f, 8f) * power;
            var still = _roll.Range(0.15f, 0.75f); String(middle + _roll.Ball() * 0.28f * s, o * still + push * 0.4f, o * (1 - still) + push * 0.6f, _roll.Range(0.010f, 0.030f) * r * (0.7f + still), v.Time, _roll.Range(0.35f, 1.0f - 0.2f * blown), false);
        }
        Spray(middle, Vector3.UnitY * 0.9f + push * 0.12f, 1f, Count(120 * torn * v.Worth, 8), 1.8f * power, 10f * power, 0.006f * r, 0.040f * r, v.Time, false);
        for (var n = Count(5 * torn * v.Worth, 1); n > 0; n--) Puff(middle + _roll.Ball() * 0.35f * s, _roll.Ball() * 2.6f + Vector3.UnitY * 1.6f + push, _roll.Range(0.45f, 0.85f) * s, 0.85f, v.Time, _roll.Range(0.95f, 1.5f), false);
        Stain(StampKind.Burst, v.At + flat * 0.15f * strength / 20f, 1.45f * s * (0.6f + 0.5f * torn), flat * (1f + 0.03f * MathF.Min(strength, 20f)), 0.95f, v.Time + 0.06f, false);
        Stain(StampKind.Splat, v.At + Around(0.5f * s), 0.75f * s, flat * 1.2f, 0.9f, v.Time + 0.12f, false);
        // Build 4 (item 6, "more dismemberment"): the limbs that fly are the ones the crowd leaves off the body, so none is drawn twice. Opened (0.35-0.8): the legs and
        // arms it sheds, more the harder it was torn. Torn apart (over 0.8): at Full the crowd takes the whole body away and the animal flies part by part; at Less its
        // trunk stays and only its limbs and head fly.
        var gone = torn > 0.8f; var parts = v.Info.Parts.Count; var lost = v.Lost;
        if (!gone || Level < 2)
        {
            var off = v.Body < 0 ? 0 : gone ? Crowd.CrowdPart.Shreds(v.Born, parts) : 0;
            for (var k = 0; k < parts; k++) // every part the crowd leaves off flies, near the camera or not, so none just vanishes
            {
                if ((lost >> k & 1) != 0 || (gone ? (off >> k & 1) == 0 || v.Info.Parts[k].StartsWith("plate", StringComparison.Ordinal) : !Crowd.CrowdPart.Sheds(v.Born, k, v.Info, torn))) continue;
                Place(v, k, out var at, out var side); Part(v, k, Out(at, middle, side, power) + push, 0.9f);
            }
        }
        if (Level < 2) return;
        var most = Count((gone ? Math.Clamp(5 + 10 * torn * MathF.Sqrt(s), 6, 16) : 5 + 4 * torn) * v.Worth, 1);
        var chunks = gone ? Math.Max(1, (int)(most * 0.36f)) : most; var limbs = gone ? most - chunks : 0;
        if (parts > 0)
            for (int n = 0, k = _roll.Below(parts); n < parts && limbs > 0; n++, k = (k + 5) % parts)
            {
                if ((lost >> k & 1) != 0) continue;
                Place(v, k, out var at, out var side); Part(v, k, Out(at, middle, side, power) + push, 0.9f); limbs--;
            }
        for (var n = 0; n < chunks; n++)
        {
            var o = Vector3.Normalize(_roll.Ball() + Vector3.UnitY * 0.8f) * _roll.Range(2f, 6.5f) * power; var name = n == 0 && gone ? "carcass" : !gone && n % 3 == 0 ? "shard_0" : n % 4 == 2 ? "gut" : n % 2 == 1 ? "meat_0" : "meat_1";
            if (name == "carcass") o = new Vector3(o.X * 0.35f, 1.6f + 1.2f * _roll.Unit(), o.Z * 0.35f);
            Throw(v, name, middle + _roll.Ball() * 0.25f * s, o + push * 0.8f, s * _roll.Range(0.8f, 1.25f), 1f, 1f, n);
        }
    }

    private int Count(float n, int least) => Math.Max(least, (int)(n + _roll.Unit()));
    private Vector3 Out(Vector3 at, Vector3 middle, Vector3 side, float power) => (Vector3.Normalize(at - middle + side * 0.5f + _roll.Ball() * 0.35f) * _roll.Range(2.2f, 5.5f) + Vector3.UnitY * _roll.Range(2.2f, 5.2f)) * power;
    private Vector3 Around(float r) { var a = _roll.Range(0, MathF.Tau); r *= MathF.Sqrt(_roll.Unit()); return new Vector3(MathF.Cos(a) * r, 0, MathF.Sin(a) * r); }

    private static Vector3 Direction(Vector3 from, out float strength)
    {
        strength = from.Length(); if (strength < 1e-3f) { strength = 0; return Vector3.UnitY; }
        var d = from / strength; return Vector3.Normalize(d with { Y = Math.Clamp(d.Y, -0.15f, 0.8f) });
    }

    /// <summary>Where a breakable part sits on the body (rough: the crowd knows the pose, we don't), and which way is out.</summary>
    private static void Place(in Victim v, int part, out Vector3 at, out Vector3 side)
    {
        var ahead = new Vector3(MathF.Sin(v.Yaw), 0, MathF.Cos(v.Yaw)); var right = new Vector3(-ahead.Z, 0, ahead.X); var name = v.Parts is { } list && (uint)part < (uint)list.Count ? list[part] : ""; float f = 0, r = 0, u = 0.75f;
        if (v.Human)
        {
            // A man, in metres: hips, shoulders, head.
            if (name.StartsWith("leg", StringComparison.Ordinal)) { r = name[^1] == 'l' ? -0.11f : 0.11f; u = 0.85f; } else if (name.StartsWith("arm", StringComparison.Ordinal)) { r = name[^1] == 'l' ? -0.21f : 0.21f; u = 1.38f; }
            else if (name == "head") u = 1.62f; else u = 1.1f;
            side = Vector3.Normalize(right * MathF.Sign(r) + Vector3.UnitY * (r == 0 ? 1f : 0.35f) + ahead * 0.05f); at = v.At + right * r + Vector3.UnitY * u; return;
        }
        if (name.StartsWith("leg", StringComparison.Ordinal)) { r = name[4] == 'l' ? -1 : 1; f = name[^1] == '1' ? 0.15f : -0.25f; u = 0.55f; }
        else if (name.StartsWith("arm", StringComparison.Ordinal)) { r = name[^1] == 'l' ? -0.8f : 0.8f; f = 0.45f; u = 0.65f; }
        else if (name.StartsWith("plate", StringComparison.Ordinal)) { f = 0.35f - 0.22f * (name[^1] - '1'); u = 0.95f; }
        else if (name == "head") { f = 0.75f; u = 0.65f; }
        side = Vector3.Normalize(ahead * f * 0.6f + right * r + Vector3.UnitY * (r == 0 ? 0.8f : 0.25f)); at = v.At + (ahead * f + right * r * 0.28f) * v.Size + Vector3.UnitY * u * v.Size;
    }

    private void Part(in Victim v, int part, Vector3 speed, float wet)
    {
        Place(v, part, out var at, out var side); var name = v.Human && part == Sim.Battle.BattleSim.ManHalves ? "halves" : v.Parts is { } list && (uint)part < (uint)list.Count ? list[part] : "shard"; if (v.Human && name is "rifle" or "shard") return; // the rules never tear a rifle off; v0.1.2 (kills W3): "halves", a man torn in two at the waist: his lower half
        // v0.1.2 (humans W5, B7 2.5 C): a man's pieces are cut from the body he is drawn in (tools/blender/humans/build_gore.py, <body>.gore.glb). Nothing stands in when it is missing.
        var real = v.Human ? _pieces.For(Crowd.CrowdPart.Current?.GoreOf(v.Body) ?? v.Info.Name, v.Parts) : _pieces.For(v.Info.Name, v.Info.Parts);
        if (v.Human && (real is not { } mine || (uint)part >= (uint)mine.Parts.Length || mine.Parts[part] < 0)) return;
        int shape; var size = v.Size; Quaternion turn;
        // A man's limb starts where the crowd last drew that joint, when it can say.
        if (v.Human && Crowd.CrowdPart.Current is { } crowd && crowd.TryPart(v.Body, part, out var joint, out _, out _)) at = joint + new Vector3((float)_c.OriginX, 0, (float)_c.OriginZ);
        if (real is { } kind && (uint)part < (uint)kind.Parts.Length && kind.Parts[part] >= 0)
        {
            // Real models face +X; a body with yaw 0 faces +Z.
            shape = kind.Parts[part]; size = 1; turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, v.Yaw - MathF.PI / 2); if (_pieces.Shapes.All[shape].Home is { } home) at = v.At + Vector3.Transform(home, turn);
        }
        else
        {
            var ahead = new Vector3(MathF.Sin(v.Yaw), 0, MathF.Cos(v.Yaw)); var x = name.StartsWith("plate", StringComparison.Ordinal) ? -ahead : name == "head" ? ahead : side;
            shape = Stand(name); turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(-x.Z, x.X)); // a bug without its gore file (BugArtTests keeps every one shipped)
        }
        var heavy = MathF.Pow(v.Size, 0.25f); _pieces.Throw(shape, at, turn, speed / heavy, _roll.Ball() * _roll.Range(5f, 17f) / heavy, size, v.Shell, _roll.Range(0.05f, 0.60f) * wet, 0.8f, v.Human, v.Time);
        if (v.Worth > 0.2f) String(at, speed * 0.12f, speed * 0.88f / heavy, 0.020f * MathF.Sqrt(v.Size), v.Time, _roll.Range(0.35f, 0.7f), v.Human, 0.15f);
    }

    private int Stand(string name) => _pieces.Shapes.Find(name == "head" ? "head" : name.StartsWith("arm", StringComparison.Ordinal) ? "arm" : name.StartsWith("leg", StringComparison.Ordinal) ? name[^1] == '1' ? "leg_a" : "leg_b"
        : name.StartsWith("plate", StringComparison.Ordinal) ? name[^1] < '3' ? "plate_0" : name[^1] < '5' ? "plate_1" : "plate_2" : "shard_0");

    private void Throw(in Victim v, string name, Vector3 at, Vector3 speed, float size, float wet, float bleed, int n = 0)
    {
        if (Level < 2) return;
        // The files hold parts and small lumps; the open trunk and the guts are made here for every kind.
        var shape = -1; if (name is not ("carcass" or "gut") && _pieces.For(v.Info.Name, v.Info.Parts) is { Chunks.Length: > 0 } real) { shape = real.Chunks[(n + _roll.Below(2)) % real.Chunks.Length]; size = 1; }
        if (shape < 0) shape = _pieces.Shapes.Find(name);
        var heavy = MathF.Pow(v.Size, 0.25f);
        var whole = name == "carcass"; var slot = _pieces.Throw(shape, at, whole ? Quaternion.CreateFromAxisAngle(Vector3.UnitY, v.Yaw - MathF.PI / 2 + _roll.Bell()) : Quaternion.Normalize(new Quaternion(_roll.Ball(), _roll.Bell())), speed / heavy, _roll.Ball() * (whole ? 3f : _roll.Range(4f, 15f)) / heavy, size, v.Shell, wet, bleed, v.Human, v.Time);
        if (bleed > 0.5f && v.Worth > 0.2f) String(at, speed * 0.1f, speed * 0.9f / heavy, 0.026f * MathF.Sqrt(v.Size), v.Time, _roll.Range(0.4f, 0.8f), v.Human, 0.15f);
        if (whole && slot >= 0 && v.Body >= 0) { var c = _carcassNext; _carcassNext = (c + 1) % _carcassBody.Length; _carcassBody[c] = v.Body; _carcassSlot[c] = slot; _carcassSerial[c] = _pieces.Serial(slot); }
    }

    // ------------------------------------------------------------------ Build 4 (item 6): thrown bodies, carried remains

    /// <summary>A thrown body comes down (HappeningKind.Thrown: From its way and speed then, Size how hard 0..1): a splat where it struck and a few drops up; then
    /// (<see cref="Slide"/>) a smear along the way it really slides, and a small pool where it comes to rest. Red for men, ichor for bugs, by the stains' own colours.</summary>
    private void Landing(int body, Vector3 at, Vector3 from, float hard, float size, bool human, float worth)
    {
        var flat = new Vector2(from.X, from.Z); var speed = flat.Length(); var way = speed > 0.05f ? new Vector3(flat.X / speed, 0, flat.Y / speed) : Vector3.UnitX; var s = human ? 0.8f : size;
        Stain(StampKind.Splat, at + way * 0.2f * s, (0.26f + 0.32f * hard) * s, way * Math.Clamp(1f + 0.3f * speed, 1f, 2.6f), 0.8f, _now, human);
        if (worth > 0.3f && hard > 0.2f) Spray(at + Vector3.UnitY * 0.12f * s, Vector3.UnitY + way * 0.5f, 0.75f, (int)(9 * hard * worth) + 1, 0.8f, 2.5f + 3f * hard, 0.005f, 0.017f * MathF.Sqrt(s), _now, human);
        // It slides on (or bounces): follow it, the same entry again after a bounce.
        var n = 0; while (n < _sliding && _sliders[n].Body != body) n++; var again = n < _sliding; if (!again) { if (_sliding == _sliders.Length) return; _sliding++; }
        _sliders[n] = new Slider { Body = body, Last = new Vector2(at.X, at.Z), Size = s, Until = _now + SmearSeconds, Human = human, Hard = hard > 0.5f || again && _sliders[n].Hard, Slid = again ? _sliders[n].Slid : 0 };
    }

    /// <summary>Each tick: a thrown body sliding on the ground leaves a drag smear, thinning out, every <see cref="SmearStep"/> metres; where it stops, what it still
    /// bleeds pools. Taken up, gone or too long: forgotten. Fixed arrays, nothing allocated.</summary>
    private void Slide(ReadOnlySpan<BodyView> bodies)
    {
        for (var i = _sliding - 1; i >= 0; i--)
        {
            ref var l = ref _sliders[i]; var at = Index(l.Body); if (at < 0 || l.Until < _now || bodies[at].Carrier >= 0 || bodies[at].Act != Act.Dead) { l = _sliders[--_sliding]; continue; }
            ref readonly var b = ref bodies[at]; if (b.Lift > 0.05f) continue; // in the air again: it lands again first
            var here = new Vector2((float)b.X, (float)b.Z); var gone = here - l.Last; var d = gone.Length();
            if (d >= SmearStep)
            {
                var way = gone / d; var t = MathF.Min(1, l.Slid / 3f); var mid = l.Last + gone * 0.5f;
                Stain(StampKind.Smear, new Vector3(mid.X, _ground.At(mid.X, mid.Y), mid.Y), MathF.Max(0.08f, 0.2f * l.Size * (1.15f - 0.55f * t)), new Vector3(way.X, 0, way.Y) * 2.4f, 0.7f * (1 - 0.45f * t), _now, l.Human);
                l.Last = here; l.Slid += d;
            }
            if (b.Velocity != default) continue;
            l = _sliders[--_sliding];
        }
    }

    /// <summary>v0.3.1 (v031-regroup): a body moved to another place in the list (a new Id): the bleeders, sliders and torn carcasses kept by its old Id are its again.</summary>
    private void Moved(int was, int now)
    {
        for (var i = 0; i < _bleeding; i++) if (_bleed[i].Body == was) _bleed[i].Body = now;
        for (var i = 0; i < _sliding; i++) if (_sliders[i].Body == was) _sliders[i].Body = now;
        for (var i = 0; i < _carcassBody.Length; i++) if (_carcassBody[i] == was && _carcassSerial[i] != 0) _carcassBody[i] = now;
    }

    /// <summary>A carrier lifted one of the dead: its torn carcass and the pieces lying round it go with it (the crowd draws the remains on the carrier).</summary>
    private void Lift(in Crowd.CrowdPart.Lifted l)
    {
        for (var i = 0; i < _carcassBody.Length; i++) if (_carcassBody[i] == l.Body && _carcassSerial[i] != 0) { _pieces.Hide(_carcassSlot[i], _carcassSerial[i]); _carcassSerial[i] = 0; }
        _pieces.Take(new Vector2((float)l.X, (float)l.Z), CarriedReach);
    }

    /// <summary>A thrown bug lost a leg or arm landing (the crowd left it off): it flies off where it struck.</summary>
    private void Shed(in Crowd.CrowdPart.LostLimb l, ReadOnlySpan<BodyView> bodies)
    {
        var i = Index(l.Body); if (i < 0) return; ref readonly var b = ref bodies[i]; var info = _c.Sim.Kinds[b.Kind]; if (info.IsPlace) return; float x = (float)b.X, z = (float)b.Z;
        var v = new Victim { Kind = b.Kind, Info = info, Human = info.Side == Side.Humans, Size = info.Height / 1.3f, Yaw = b.Yaw, At = new Vector3(x, _ground.At(x, z), z), Time = _now, Worth = Worth(x, z), Body = b.Id, Born = b.Born != 0 ? b.Born : b.Id, Parts = info.Parts,
            Shell = _shells[b.Kind] is { Length: > 0 } shells ? shells[Math.Min(b.Look, shells.Length - 1)] : 0 };
        Place(v, l.Part, out var at, out var side);
        Part(v, l.Part, side * _roll.Range(1.5f, 3.5f) + Vector3.UnitY * _roll.Range(1.5f, 3f), 0.9f); Spray(at, side + Vector3.UnitY * 0.4f, 0.5f, (int)(10 * v.Worth) + 1, 1.5f, 4.5f, 0.006f, 0.022f, _now, false);
    }

    // ------------------------------------------------------------------ fluid

    /// <summary>v0.3.1 (v031-medbug, plan 06 A.4): a Medbug's gob (HappeningKind.Salve): a short arc of drops of salve (liquid 2: Drop.Human 2) from its spout (the "mouth" socket as the
    /// crowd drew it) onto its patient's back (To + Lift), gone into the coat as they land there (crowd.frag paints it); a few miss and rest on the ground as beads whose light goes out
    /// over look.salveFade. A wild Medbug (Other -1) spills its whole sac on the ground. No pools, no stains.</summary>
    private void Salve(in Happening h)
    {
        float x = (float)h.X, z = (float)h.Z; var to = new Vector3(x, _ground.At(x, z) + h.Lift, z); var worth = Worth(x, z); var time = _now + h.At * Tick; var fade = MathF.Max(0.5f, Sim.Battle.BattleData.GameLook.SalveFade);
        var o = new Vector3((float)_c.OriginX, 0, (float)_c.OriginZ); var way = h.From.LengthSquared() > 1e-4f ? Vector3.Normalize(new Vector3(h.From.X, 0, h.From.Z)) : Vector3.UnitX;
        Vector3 from; if (Crowd.CrowdPart.Current is { } crowd && crowd.TrySocket(h.Body, "mouth", out var mouth, out _)) from = mouth + o; else from = h.Other < 0 ? to + way * 0.15f : to + way * 0.35f + Vector3.UnitY * 0.12f;
        if (h.Other < 0) { for (var n = (int)(26 * worth) + 4; n > 0; n--) SalveDrop(from, way * _roll.Range(0.3f, 1.4f) + _roll.Ball() * 0.8f + Vector3.UnitY * _roll.Range(-0.5f, 0.8f), _roll.Range(0.006f, 0.018f), time + _roll.Unit() * 0.4f, -1, fade); return; }
        const float T = 0.22f; const float Drag = 0.3f; var d = to - from; var aim = new Vector3(d.X / T, d.Y / T + 0.5f * GoreFluid.Gravity * T, d.Z / T); var many = (int)(9 * worth) + 3;
        for (var n = 0; n < many; n++)
        {
            var miss = n < 2 && _roll.Chance(0.5f); var speed = aim * _roll.Range(0.92f, 1.08f) + _roll.Ball() * (miss ? 1.1f : 0.25f);
            SalveDrop(from, speed, _roll.Range(0.005f, 0.014f) * (n == 0 ? 1.4f : 1), time + n * 0.012f, miss ? -1 : T * _roll.Range(0.9f, 1.05f), fade, Drag);
        }
    }

    /// <summary>One drop of salve. life below 0: it flies until it meets the ground, then rests there for fade seconds.</summary>
    private void SalveDrop(Vector3 from, Vector3 speed, float r, float start, float life, float fade, float drag = 0.3f)
    {
        if (life < 0) life = GoreFluid.Landing(_ground, from, speed, drag) + fade;
        _fluid.Drops.Add(new Drop { From = from, Birth = start, Speed = speed, Life = life, Radius = r, Drag = drag, Chance = _roll.Unit(), Human = 2 }, start + life);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Spray(Vector3 at, Vector3 dir, float spread, int count, float slow, float fast, float small, float big, float time, bool human)
    {
        var axis = Vector3.Normalize(dir + new Vector3(0, 1e-4f, 0));
        for (; count > 0; count--)
        {
            // Many small, few big; small ones start faster and are stopped sooner by the air.
            var k = _roll.Unit(); k = k * k * k; var r = small + (big - small) * k; var d = Vector3.Normalize(axis + _roll.Ball() * spread * 1.25f);
            var speed = d * (slow + (fast - slow) * MathF.Sqrt(_roll.Unit())) * (1.05f - 0.35f * k); var drag = Math.Clamp(0.016f / r, 0.22f, 2.8f);
            var from = at + d * 0.08f; var life = GoreFluid.Landing(_ground, from, speed, drag); var start = time + _roll.Unit() * 0.03f;
            if (!_fluid.Drops.Add(new Drop { From = from, Birth = start, Speed = speed, Life = life, Radius = r, Drag = drag, Chance = _roll.Unit(), Human = human ? 1 : 0 }, start + life)) return;
            if (life < 2.99f) Splash(from, speed, drag, r, start, life, human);
        }
    }

    /// <summary>What a drop leaves where it lands: round when it falls steeply, long when it comes in flat.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Splash(Vector3 from, Vector3 speed, float drag, float r, float start, float life, bool human)
    {
        var p = GoreFluid.At(from, speed, drag, life); var v = GoreFluid.SpeedAt(speed, drag, life); var flat = new Vector2(v.X, v.Z); var l = flat.Length(); var fall = MathF.Max(-v.Y, 0.5f); var stretch = Math.Clamp(1f + 0.75f * l / fall, 1f, 4.5f);
        var wide = r * (1.9f + 0.22f * MathF.Min(v.Length(), 9f)); var kind = wide < 0.045f ? StampKind.Drop : stretch > 2.1f ? StampKind.Smear : StampKind.Splat; if (kind == StampKind.Splat) wide *= 1.7f; else if (kind == StampKind.Smear) wide *= 1.3f;
        Put(new Stamp { X = p.X, Z = p.Z, Radius = wide, Birth = start + life, Along = (l > 1e-3f ? flat / l : Vector2.UnitX) * stretch, Amount = kind == StampKind.Drop ? 0.55f : 0.75f, Code = Code(kind, human) }, wide > 0.06f || _roll.Chance(0.2f));
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void String(Vector3 at, Vector3 slow, Vector3 reach, float width, float time, float life, bool human, float drag = 0.35f)
    {
        var across = Vector3.Normalize(Vector3.Cross(reach, _roll.Ball()) + new Vector3(1e-4f, 0, 0)); _fluid.Strings.Add(new Web { From = at, Birth = time, Speed = slow, Life = life, Reach = reach, Drag = drag, Side = across * reach.Length() * (drag < 0.2f ? 0.12f : _roll.Range(0.15f, 0.5f)), Width = width, Chance = _roll.Unit(), Human = human ? 1 : 0, Tear = 1 }, time + life);
        // It comes down as a line of drops.
        for (var k = 0; k < 3; k++)
        {
            var v = slow + reach * (0.35f + 0.3f * k); if (!_roll.Chance(0.7f)) continue;
            var t = GoreFluid.Landing(_ground, at, v, drag, 2f); if (t < 1.99f) Splash(at, v, drag, width * 1.1f, time, t, human);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Sheet(Vector3 at, float around, Vector3 push, float power, float r, float time)
    {
        var rise = _roll.Range(0.30f, 1.15f); var o = new Vector3(MathF.Cos(around) * MathF.Cos(rise), MathF.Sin(rise), MathF.Sin(around) * MathF.Cos(rise));
        var side = Vector3.Normalize(Vector3.Cross(o, Vector3.UnitY) + _roll.Ball() * 0.35f); var fast = _roll.Range(3.2f, 6.2f) * power; var life = _roll.Range(0.55f, 1.0f);
        _fluid.Sheets.Add(new Web { From = at + o * 0.16f * r + _roll.Ball() * 0.12f * r, Birth = time, Speed = o * fast * _roll.Range(0.2f, 0.5f) + push * 0.6f, Life = life, Reach = o * fast * 0.75f + push * 0.4f, Drag = 0.5f, Side = side * _roll.Range(0.30f, 0.62f) * fast, Width = 1, Chance = _roll.Unit(), Tear = _roll.Range(0.85f, 1.15f) }, time + life);
        for (var k = 0; k < 4; k++)
        {
            var v = o * fast * (0.45f + 0.28f * k) + side * _roll.Bell() * 1.2f + push; var t = GoreFluid.Landing(_ground, at, v, 0.5f); if (t < 2.5f) for (var j = 0; j < 3; j++) Splash(at, v + _roll.Ball() * 0.7f, 0.5f, _roll.Range(0.010f, 0.034f) * r, time, t, false);
        }
    }

    private void Puff(Vector3 at, Vector3 speed, float radius, float dense, float time, float life, bool human) =>
        _fluid.Puffs.Add(new Puff { From = at, Birth = time, Speed = speed, Life = life, Radius = radius, Dense = dense, Chance = _roll.Unit(), Human = human ? 1 : 0 }, time + life);

    private void Dripped(Vector3 at, Vector3 speed, bool human)
    {
        var v = speed * 0.55f + _roll.Ball() * 0.8f; var r = _roll.Range(0.007f, 0.024f); var t = GoreFluid.Landing(_ground, at, v, 0.5f, 2f);
        _fluid.Drops.Add(new Drop { From = at, Birth = _now, Speed = v, Life = t, Radius = r, Drag = 0.5f, Chance = _roll.Unit(), Human = human ? 1 : 0 }, _now + t);
        if (t < 1.99f && Worth(at.X, at.Z) > 0.3f) Splash(at, v, 0.5f, r, _now, t, human);
    }

    private void Struck(Vector3 at, Vector3 speed, float size, bool meat, bool human)
    {
        var flat = new Vector3(speed.X, 0, speed.Z); var l = flat.Length();
        Stain(l > 2.5f ? StampKind.Smear : StampKind.Splat, at, meat ? size * 1.15f : MathF.Min(size * 0.30f, 0.22f), (l > 0.1f ? flat / l : Vector3.UnitX) * Math.Clamp(1 + l * 0.35f, 1, 3), meat ? 0.75f : 0.4f, _now, human);
        if (meat && Worth(at.X, at.Z) > 0.4f) Spray(at + Vector3.UnitY * 0.03f, Vector3.UnitY + flat * 0.15f, 0.9f, 5, 0.6f, 2.6f, 0.004f, 0.014f, _now, human);
    }

    // ------------------------------------------------------------------ the ground

    private uint Code(StampKind kind, bool human) => (uint)kind | (human ? 8u : 0u) | _roll.Next() << 8;

    private void Stain(StampKind kind, Vector3 at, float radius, Vector3 along, float amount, float time, bool human) =>
        Put(new Stamp { X = at.X, Z = at.Z, Radius = MathF.Min(radius, StainList.MaxRadius), Birth = time, Along = new Vector2(along.X, along.Z), Amount = amount, Code = Code(kind, human) }, true);

    // Build 5 (liquid-look W3, U 3D): the stamps that pretended to be pools welling up and runs trickling downhill are gone. Pools, runs and rivers are now the liquid itself,
    // with its real volume (the rules' Earth.Liquid, drawn by Liquid/LiquidPart.cs); spray, splats, smears and drops stay here as stains.

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Put(in Stamp s, bool keep)
    {
        var tick = (long)MathF.Ceiling(s.Birth * ISimView.TicksPerSecond); if (tick <= _tick) { _stains.Add(s, keep); return; }
        if (_free < 0 || tick - _tick >= Buckets) return;
        var n = _free; _free = _later[n].Next; var b = (int)(tick % Buckets); _later[n] = new Later { Stamp = s, Keep = keep, Next = _bucket[b] }; _bucket[b] = n;
    }

    /// <summary>The stains due at this tick are laid. v0.3.3 (v033-perf 4b): and those of every tick since the last call (ticks shown to the picture two or more at a time, in
    /// fast time and at 2x and 4x, left a skipped tick's stains waiting a whole turn of the buckets, 12.8 s).</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Land(long tick)
    {
        var from = _landed < 0 || tick <= _landed ? tick : Math.Max(_landed + 1, tick - Buckets + 1); _landed = tick;
        for (var t = from; t <= tick; t++)
        {
            var b = (int)(((t % Buckets) + Buckets) % Buckets); var n = _bucket[b]; _bucket[b] = -1;
            while (n >= 0) { ref var l = ref _later[n]; _stains.Add(l.Stamp, l.Keep); var next = l.Next; l.Next = _free; _free = n; n = next; }
        }
    }
    private long _landed = -1;

    // ------------------------------------------------------------------ wounds that go on

    private void Bleeds(in Victim v, float lift, float seconds, float strength, bool spurt, Vector3 side)
    {
        if (v.Body < 0) return;
        if (!spurt) for (var i = 0; i < _bleeding; i++) if (_bleed[i].Body == v.Body && !_bleed[i].Spurt) { _bleed[i].Until = MathF.Max(_bleed[i].Until, _now + seconds); _bleed[i].Strength = MathF.Min(2, _bleed[i].Strength + strength * 0.5f); return; }
        if (_bleeding < MaxBleeders) _bleed[_bleeding++] = new Bleeder { Body = v.Body, Until = _now + seconds, Strength = strength * MathF.Sqrt(v.Size), Lift = lift, Spurt = spurt, Human = v.Human, Side = side };
    }

    private void Bleed(ReadOnlySpan<BodyView> bodies)
    {
        var span = Math.Clamp(_c.Span, 1, 64); // v0.3.3 (v033-perf 4a): the ticks this picture tick covers
        for (var i = _bleeding - 1; i >= 0; i--)
        {
            ref var b = ref _bleed[i]; var at = Index(b.Body); if (at < 0 || b.Until < _now) { b = _bleed[--_bleeding]; continue; }
            ref readonly var body = ref bodies[at]; float x = (float)body.X, z = (float)body.Z; var dead = body.Act == Act.Dead; if (Worth(x, z) < 0.3f) continue;
            var p = new Vector3(x, _ground.At(x, z) + (dead ? MathF.Min(b.Lift, 0.4f) : b.Lift), z); var left = b.Until - _now;
            if (b.Spurt)
            {
                var beat = MathF.Max(0, MathF.Sin(_now * 11f + b.Body));
                if (beat > 0.3f) Spray(p + b.Side * 0.25f, b.Side + Vector3.UnitY * 0.5f, 0.22f, (int)(1 + 3 * beat * b.Strength) * span, 0.8f, (1.2f + 2.6f * beat) * MathF.Min(1, left), 0.006f, 0.020f * MathF.Sqrt(b.Strength), _now, b.Human);
            }
            else if (!dead) { var drops = 0; for (var k = 0; k < span; k++) if (_roll.Chance(0.30f * b.Strength)) drops++; if (drops > 0) Spray(p, -Vector3.UnitY + _roll.Ball() * 0.5f, 0.3f, drops, 0.1f, 0.6f, 0.007f, 0.020f, _now, b.Human); } // v0.3.3 (v033-perf 4a): a drop a tick, over a 2x/4x batch
        }
    }

    // ------------------------------------------------------------------ frames

    public void Frame(LiveContext c)
    {
        _c = c; Look(c); var first = !_drawn; _drawn = true;
        // Stains and mist lie over every solid thing, so this pass comes last whoever was made after it.
        if (c.Renderer.Opaque[^1] != this) { c.Renderer.Opaque.Remove(this); c.Renderer.Opaque.Add(this); }
        if (Level == 0 && _fluid.Drops.Live == 0) { _fluid.Frame(c.Renderer.Sun.Direction); return; } // v0.3.1 (v031-medbug): at none, only while salve flies (SalveOnly); the shadows still learn it is gone
        if (Level > 0) Torn(Share);
        if (first) { _tickMs = _worstTick = 0; _ticks = 0; } // time what is watched, not the run-up
        _ground.Fill(first ? 4000 : 0.15); _stains.Centre(_focus.X, _focus.Y);
        _g.Params.Span[0] = new GoreParams
        {
            Origin = new Vector4((float)c.OriginX, (float)c.OriginZ, (float)c.Time, (float)c.PreviousTime), Layer0 = _stains.Window(0), Layer1 = _stains.Window(1), Layer2 = _stains.Window(2), Heights = _ground.Window,
            View = new Vector4(c.Height * 0.5f / MathF.Tan(c.Camera.FovDeg * MathF.PI / 360f), 0, 0, 0),
        }; _g.Params.Flush();
        if (Level > 0) _pieces.Frame(c.Time, c.PreviousTime, c.TickTime, c.Blend, new Vector2((float)c.OriginX, (float)c.OriginZ)); _fluid.Frame(c.Renderer.Sun.Direction);
    }

    public void Prepare(in FrameInfo frame) { _pieces.Prepare(frame); _fluid.Prepare(frame); }

    public void Draw(CommandBuffer commands, in FrameInfo frame)
    {
        if (Level == 0) { if (_fluid.Drops.Live > 0) _fluid.Draw(commands, frame); return; } // v0.3.1 (v031-medbug): at none, the salve's drops only (SalveOnly)
        _pieces.Draw(commands, frame); _stains.Draw(commands, frame); _fluid.Draw(commands, frame); _fluid.DrawMist(commands, frame);
    }

    /// <summary>RT: the pieces' ray meshes and last frame's counts (for the showcase's numbers).</summary>
    public Dirtside.Render.Rt.RtGore? Rays => _pieces.Rays;
    public int Lying => _pieces.Lying;
    public string? Summary => FormattableString.Invariant($"{_deaths} deaths, {_tickMs / Math.Max(1, _ticks):F2} ms a tick (worst {_worstTick:F2}), {_stains.Kept} stains remembered, {_pieces.Lying} pieces lying, {_pieces.Aloft} in the air, {_fluid.Drops.Live} drops, {_fluid.Strings.Live} strings, {_fluid.Sheets.Live} sheets, {_pieces.LastTriangles} piece triangles in the last frame{(_pieces.Shapes.Real ? "" : "; pieces are stand-ins")}")
        + FormattableString.Invariant($"; a tick: table {_splitMs[0] / Math.Max(1, _ticks):F2}, land {_splitMs[1] / Math.Max(1, _ticks):F2}, pieces {_splitMs[2] / Math.Max(1, _ticks):F2}, bleed {_splitMs[3] / Math.Max(1, _ticks):F2}, slide {_splitMs[4] / Math.Max(1, _ticks):F2}, happenings {_splitMs[5] / Math.Max(1, _ticks):F2} ms"); // v0.3.3 (v033-perf 4b)

    public void Dispose()
    {
        _c.Renderer.Opaque.Remove(this); _c.Renderer.Before.Remove(_stains.Record);
        foreach (IMovingPass m in new IMovingPass[] { _pieces, _fluid }) { _c.Renderer.Casters.Remove(m); _c.Renderer.Moving.Remove(m); }
        _fluid.Dispose(); _pieces.Dispose(); _stains.Dispose(); _ground.Dispose(); _g.Dispose();
    }
}
