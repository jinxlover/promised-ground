using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using Dirtside.Anim;
using Dirtside.Assets;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Crowd;

/// <summary>
/// Every living and dead body of the simulation. Each tick (<see cref="OnTick"/>) a body is matched to its slot by Id and its place, tilt and
/// clip at the tick's end are worked out; each frame the two ends are blended into one record for the card. Nothing is allocated per body.
/// </summary>
public sealed unsafe partial class CrowdPart : ILivePart
{
    private const float OneTick = 1f / ISimView.TicksPerSecond;
    /// <summary>v0.3.3 (v033-perf 4a): the time the last picture tick covered: one tick, or a 2x/4x frame's batch (LiveContext.Span), so clips, falls, wheels and springs keep pace.</summary>
    private float Dt = OneTick, _paceEase = 0.4f, _accEase = 0.35f, _sagEase = 0.25f;

    private struct Slot
    {
        /// <summary>v0.3.1 (v031-regroup): Born, the body's first Id (BodyView.Born): size, mud, idle looks, torn pieces and the dead pose are picked by it, so a body that moves to another
        /// place in the list (and so to a new Id: MovedNow) is drawn the same.</summary>
        public int Born;
        public int Id; public long Seen; public ushort Kind; public Act Act; public bool Fresh, Hold, Drawn, Torn, High, Shown; public byte Clip, OldClip, Look, Seat; public ushort Lost; public Cargo Load;
        /// <summary>v0.3.2 (v032-field): the body's job (BodyView.Job): a Biter salvaging one of our mines carries it in its jaws (CrowdField.cs).</summary>
        public byte Job;
        /// <summary>Build 4 (critic 3.5): Lost is wounds and gore (what Sag, Shreds and Fallen read); Stowed is put away (the rifle while digging or carrying a tube). The picture hides both; a stowed rifle is never a wound.</summary>
        public ushort Stowed;
        /// <summary>v0.1.2 (lasers W2, B16 3.4): the parts (0..11) laser bolts have burnt, when the last burn was made and by which weapon (FxBolts: its colour), and whether a bolt killed
        /// it (the burns go black and it smoulders). Picture only.</summary>
        public ushort Burnt; public double BurnAt; public byte BurnWeapon; public bool Charred;
        /// <summary>v0.1.6 (item 5): burns the rules have made but the drawn bolt has not reached yet: the parts, the moment the first of them lands (the bolt's own sub-tick time,
        /// as the bolt is drawn), whether one is a hot hit (look.bolts.heatHits close together) and whether it kills. Merged when the picture's clock gets there.
        /// Heat: hits gathered (each adds one, falling to a third every look.bolts.heatFade seconds), as of HeatAt.</summary>
        public ushort PendBurnt; public double PendAt; public bool PendHot, PendCharred; public byte PendWeapon; public float Heat; public double HeatAt;
        /// <summary>v0.1.2 (kills W3): the slot of the bug that holds him (-1 none); the kill move or knock he (or it) is in as last seen, and seconds since it began (picture-kept).</summary>
        public int Holder; public byte MoveWas; public float MoveT;
        /// <summary>v0.1.2 (cutaway W3): in a room of a building (BodyView.Where 6): which (its Number) and his Lift. Drawn on its floor; not drawn above its cut (Places/CutAway.cs).</summary>
        public bool InRoom; public int RoomOf; public float RoomLift;
        /// <summary>v0.3.10 (v0310-picture, CrowdAboard.cs): the Number of the aircraft he is aboard, 0 none. Set every tick.</summary>
        public int Flies;
        /// <summary>v0.3.10 (v0310-picture, CrowdTrolley.cs): how far he is turned from the way the rules have him face, his trolley's bar in his hands; 0 for everybody else.</summary>
        public float Swung;
        /// <summary>v0.1.2 (B11): his pose last tick, and the move between stances he is playing (its clip, seconds left).</summary>
        /// <summary>v0.3.9 (v039-motions, CrowdMotions.cs): his ground speed whichever way he goes, how much of it is ahead and to his right, how fast he turns (radians a second), which step he is in
        /// (0 ahead, 1 back, 2 left, 3 right), whether a crawl is played crouched, and whether he steps round on the spot.</summary>
        public float Foot, Ahead, Beside, Turning; public byte Going; public bool LowRun, TurnsNow;
        public byte PoseWas, BetweenClip, BetweenNext; public float BetweenLeft; // BetweenNext: the clip after it plus one (0: none), for stand to prone and back
        /// <summary>Slot of what this one rides, or -1.</summary>
        public int Carrier;
        /// <summary>v0.1.2 (vehiclelook, CrowdRiding.cs): a vehicle's ride on its springs, its place in the pool + 1 (0 none); the turn its turret was last laid from (riders in an
        /// open turret sit by it).</summary>
        public int Ride; public Quaternion SteadyWas;
        /// <summary>v0.3.1 (v031-melee, plan 07 A.8): a vehicle's roll about its far edge (BodyView.Tip, + to its right) at the tick's two ends, and its kind's drive numbers' index.</summary>
        public float Tip0, Tip1; public int SimKind;
        /// <summary>v0.3.1 (v031-melee, plan 07 D.2): his live ragdoll slot + 1 (0 none), his still + 1, the seconds left of blending out of his last live pose (Out of OutAll, the held frame
        /// OutFrame), the live frame last written; his velocity, rise (m/s) and lift as the rules give them (a start's push).</summary>
        public short Live, Still; public float Out, OutAll; public int OutFrame, LiveFrame; public Vector2 Vel; public float Rise, LiftNow;
        /// <summary>v0.3.2 (v032-ragdoll): Live below 0 is a dead bug's live ragdoll (its bug slot + 1, negated: CrowdLive.Bugs.cs). Frozen: its DeadFor when it was frozen into a still
        /// (a still sinks from then, not from when the rules stopped moving it).</summary>
        public float Frozen;
        /// <summary>v0.3.1 (v031-melee, review): seconds since a dead body last left the ground (a maul's toss, a blast): a live ragdoll may start then, as at the death.</summary>
        public float AloftFor;
        public double X0, Z0, X1, Z1; public float Y0, Y1, Yaw0, Yaw1; public Vector3 Up0, Up1;
        /// <summary>Seconds into the clip and into the one being left, and how much is left of that one, at the tick's two ends.</summary>
        public float T0, T1, Old0, Old1, Mix0, Mix1;
        /// <summary>How far it has climbed on others, and how far the crush has moved it aside from where the rules have it.</summary>
        public float Climb; public Vector2 Aside; public bool Laid; public float Pace, Speed, ActTime, Health, Own, Size, Mud, DeadFor, Drop; public ushort DropFor; public float Ground; public Vector2 Slope; public double AskedX, AskedZ;
        /// <summary>A living body that lost legs: how far it sinks and which way it leans (body frame, radians), at the tick's two ends.</summary>
        public Vector3 Sag0, Sag1;
        /// <summary>Build 4 (the Ox, CrowdPieces.cs): its turret off the hull and its gun's pitch (radians) at the tick's two ends, and as last drawn.</summary>
        public float Rel0, Rel1, Pitch0, Pitch1, WasRel, WasPitch;
        /// <summary>Build 4 (the Ox's rail gun belt, CrowdPieces.cs): rounds fed so far (counted as its gunner fires), and at the tick's two ends.</summary>
        public float Feed, Feed0, Feed1;
        // As last drawn, for the velocity target.
        public Vector3 WasAt, WasPose; public Quaternion WasTurn;
        /// <summary>Item 9: how far an idle man looks off his post (radians, eased); Scout: he is his squad's officer this tick; Glasses: he holds the binoculars up.
        /// Rank and Role as the rules give them, for the rank bars and the kit.</summary>
        public float Drift; public bool Scout, Glasses; public byte Rank, Role;
        /// <summary>Build 4: one of a team of Engineers (who carry the kit on the pack, Build 5: work.json "kit"), not a squad's own engineer.</summary>
        public bool Team;
        /// <summary>v0.1.2 (humans W5): how full his cartridge is (BodyView.Charge, 0..255): the laser's window glows with it.</summary>
        public byte Charge;
        /// <summary>v0.1.2 (humans W5): getting up after a knock: the clip (up_from_back or up_from_stomach) and seconds of it left.</summary>
        public byte UpClip; public float UpLeft;
        /// <summary>v0.3.9 (v039-signs): the small move he is making while he stands about (its clip, seconds left), and the last turn he had for one (CrowdLife.cs).</summary>
        public byte LifeClip; public float LifeLeft; public int LifeTurn;
        /// <summary>Build 4 (item 5): when his last rocket left the tube (the Shot with What 2), and whether the tube is on his shoulder now (rifle stowed) or slung on his back.</summary>
        public double RocketAt; public bool TubeUp;
        /// <summary>Build 4 (item 6, gore-look): thrown by a blast. Aloft: in the air now (its height changes); Thrown: it flew after it died. Spin: how far it has
        /// tumbled (radians, at the tick's two ends) about SpinAxis (world), at SpinRate; on the ground it eases back to a whole turn, so it lies in its death pose.
        /// Moved: seconds it flew or slid (the sinking and the roll of the dead start when it stops). ThrownClip: the baked fall it plays (255 none).
        /// Extra: limbs it lost when it landed (the picture's, like Shed). LastLift: Lift a tick ago. Landings: how many hard landings so far.</summary>
        /// <summary>Build 5 (the Sower): rockets in its rack, and how far its legs are down (0..1) at the tick's two ends.</summary>
        public byte Rods; public float Legs0, Legs1;
        /// <summary>v0.3.10 (v0310-rocket-bug): BodyView.Legs of a Rocket bug: the stem that fires; dead, 1: it died with them up.</summary>
        public byte Stem;
        public bool Aloft, Thrown; public float TornBy; public float Spin0, Spin1, SpinRate, Moved, LastLift; public Vector3 SpinAxis; public byte ThrownClip, Landings; public ushort Extra;
        /// <summary>v0.3.1 (v031-medbug): when a Medbug last spat salve on it (crowd.frag's coat), the part it is growing back (its bit + 1, 0 none) and how far, eased between gobs;
        /// a Medbug climbing on: where it started, in its patient's frame (so a patient that moves doesn't drag it through the air), and whether that is worked out yet.</summary>
        public double SalveAt; public byte GrowPart; public float Grown; public Vector3 MountFrom; public bool Mounted;
    }

    /// <summary>Build 4 (item 12): a stroke of a shovel this tick, for the dirt puffs (EffectsPart): where the blade is (world metres, height over the ground), which way the earth flies,
    /// and whether it is the throw (else the drive).</summary>
    public readonly record struct DigStroke(double X, double Z, float Lift, Vector3 Dir, bool Throw);
    private readonly DigStroke[] _strokes = new DigStroke[512]; private int _strokeCount;
    /// <summary>The strokes of this tick (read by the effects, which come after the crowd).</summary>
    public ReadOnlySpan<DigStroke> Strokes => _strokes.AsSpan(0, Math.Min(_strokeCount, _strokes.Length));
    /// <summary>v0.3.1 (v031-melee, plan 07 D.4): a big bug this tick bracing for a charge (its feet dig in: a dust puff), skidding round (dirt thrown off its slewing feet) or stumbling
    /// into something. X, Z: where it stands; Yaw: its heading; Radius: its size; What: 0 the brace began, 1 skidding, 2 the stumble began.</summary>
    public readonly record struct ChargeKick(double X, double Z, float Yaw, float Radius, byte What, float Speed);
    private readonly ChargeKick[] _chargeKicks = new ChargeKick[64]; private int _chargeKickCount;
    public ReadOnlySpan<ChargeKick> ChargeKicks => _chargeKicks.AsSpan(0, Math.Min(_chargeKickCount, _chargeKicks.Length));
    /// <summary>Digging as the picture shows it (assets/anim/work.json).</summary>
    public WorkLooks Work => _work;

    /// <summary>The crowd of the running picture, for parts that need to know where a limb is (gore) or where a load hangs. Null before it is made.</summary>
    public static CrowdPart? Current { get; private set; }

    private readonly LiveContext _c; private readonly CrowdPass _pass; private readonly CrowdKind[] _kinds; private readonly KindInfo[] _infos; private readonly int[] _kindOf; private readonly int _heap;
    /// <summary>Build 5 (the Sower): its crowd kind, the rules' truck kind it is drawn for, and its rod and leg props; -1 when there is no truck kind.</summary>
    private readonly int _sower = -1, _sowerOf = -1, _rod = -1, _leg = -1;
    private Slot[] _slots = new Slot[4096]; private int _used; private int[] _free = new int[4096]; private int _freeCount; private int[] _slotOfBody = new int[4096]; private ulong[] _seats = new ulong[4096];
    private int[] _table = new int[16384]; private int _tableMask = 16383; private int[] _riders = new int[256]; private CrowdPass.Body[] _loads = new CrowdPass.Body[4096]; private readonly Vector3[]?[] _seatAt; private int _riderCount, _loadCount; private readonly (double X, double Z, float R)[] _stirred = new (double, double, float)[256]; private int _stirredCount;
    /// <summary>The gore part is running: it throws the whole of a torn body about, so the crowd takes that body away at once. Without it a shredded trunk stays.</summary>
    private bool _gore;
    /// <summary>The gore level this tick (0 when there is no gore part): read once a tick from GorePart.Level, the player's Off / Less / Full.</summary>
    private int _goreLevel;
    private readonly CrowdHeap _heaps = new(); private readonly List<(float X, int Slot)> _big = []; private readonly List<(float Z, int Slot)> _men = []; private BodyView* _bodies; private int _bodyCount; private readonly Action<int> _update, _place; private const int Chunk = 256;
    private double _oldOriginX, _oldOriginZ, _lastTime = double.NaN; private float _blend; private bool _still; private Vector3 _originStep;
    private double _tickMs, _fillMs, _listMs; private int _ticks, _frames; private readonly Stopwatch _watch = new();
    // ---- Item 9 and plan K (looks only): idle poses, the officer's binoculars, rank bars, the kit ----
    /// <summary>Roles as numbered in Battle/State.cs: who keeps his own clips (gun crews, workers, drivers), and the kit soldiers.</summary>
    private const byte RoleSergeant = 1, RoleMedic = 2, RoleGunner = 3, RoleAssistant = 4, RoleLauncher = 5, RoleCrew = 6, RoleEngineer = 13, RoleHand = 14, RoleDriver = 15, RoleFlamer = 17, RoleShortgun = 18, RoleMarksman = 19;
    /// <summary>Props are drawn only this near the camera: zoomed out, no bars.</summary>
    private const float PropsNear = 70;
    /// <summary>Build 4 (item 5; v0.1.2 humans W5: the tube's model, held_tube.glb): seconds the tube stays on his shoulder after a rocket (the rules show its reload for
    /// launcher.rocket.reloadShown, 3 s, plus his fumbling); how far off a shouldered tube is still drawn. v0.1.6 (fp, owner: "needs to be held over the shoulder not under the arm
    /// like a rifle"): his tube clips (tools/blender/mixamo_clips.py mode T: soldier_rifle_tube_*) lay the Rifle joint where his left hand holds the tube on his shoulder; the tube's
    /// own middle is TubeBack behind that joint along its bore (mixamo_clips.TUBE_BACK, build_fp.TUBE_BACK). The rifle's kick and the old lift are gone: the clips' fire jolts him.</summary>
    private const float TubeHold = 4.5f, TubeBack = 0.10f, TubeFar = 220;
    /// <summary>Review (v0.1.6 fp): how much later than his Fire act's start the rocket's happening may arrive and still be that Fire's (s; a tick and a half).</summary>
    private const float RocketSlack = 0.075f;
    /// <summary>The launcher's tube slung across his back, warhead over the left shoulder (held_tube.glb's size), as a piece of kit on Spine2: v0.1.5 (fp) names it so the first-person
    /// check (V015FirstPersonTests: nothing of his own in the eye's view) covers it too.</summary>
    public static readonly KitPiece SlungTube = new("tube", "Spine2", new(0.108f, 1.11f, 0.108f), new(-0.2f, 1.2f, 0), new(-0.6f * 180 / MathF.PI, 0, 0), "held_tube");
    private readonly int _tube; private double _tickTime; private int _tubeId = -1;
    private readonly IdleTable _idles; private int[]? _rowOf; private int[] _lead0 = new int[64], _lead1 = new int[64], _groups = new int[64]; private long[] _lead0At = new long[64], _lead1At = new long[64]; private int _groupCount;
    /// <summary>The prop kinds (v0.1.2 humans W5: real models, tools/blender/humans/build_held.py): binoculars, rank bar, the flamer's bottle; -1 when the file is missing (said).</summary>
    private readonly int _glasses, _bar, _bottle;
    /// <summary>v0.1.2 (humans W5, B16 4.2): by role (Battle/State.cs), the crowd's laser he holds on the Rifle joint (held_laser_*.glb), -1 none (the flamer's flamer is on his body, a
    /// worker has none); the officer's. And the kind each kind of soldier is drawn in, by role, when the rules give him the rifleman's body (-1: the rifleman's), and the officer's.</summary>
    private readonly int[] _laserOf = new int[32], _roleKind = new int[32]; private readonly int _officerLaser = -1, _officerKind = -1, _rifleKind = -1, _flameKind = -1;
    /// <summary>v0.3.1 (v031-medbug): the Medbug's crowd kind and its place in the rules' kinds (-1 none), and each rules kind's back point (bodies.json "backs": ahead, up, 0 in its body frame)
    /// where a Medbug clings, the same point the rules keep it at.</summary>
    private readonly int _medbug = -1, _medbugInfo = -1; private readonly Vector3[] _backAt = [];
    /// <summary>v0.3.11 (load): the soldiers' own bodies by name, for <see cref="CrowdAhead"/>.</summary>
    internal static IEnumerable<string> RoleNames => RoleKinds.Select(r => r.Kind);
    /// <summary>The kinds of soldier drawn as their own kind (the officer, the sergeant, the flamer; the marksman, short gun and launcher wear the rifleman's body with their own first person).</summary>
    private static readonly (byte Role, string Kind)[] RoleKinds = [(RoleSergeant, "soldier_sergeant"), (RoleFlamer, "soldier_flame"), (RoleMarksman, "soldier_marksman"), (RoleShortgun, "soldier_shortgun"), (RoleLauncher, "soldier_launcher")];
    /// <summary>Build 5 (item 12): the folding entrenching tool's haft and blade (in the hands of everybody who digs), and the Engineers' kit, a prop kind for each piece (work.json "kit").
    /// By kind: the clip of its own Dig act, or -1; the joint each kit piece rides, -1 when it has none.</summary>
    private readonly int _tool; private readonly int[] _kit; private int[][] _kitJoint = []; private readonly int[] _digClip; private readonly WorkLooks _work;
    /// <summary>Build 5 (fp W1): the driven man's arms and rifle in their own lens (Crowd/HeldView.cs). By kind: its first-person arms (assets/models/&lt;kind&gt;.fp.glb) and its body below
    /// the eye (&lt;kind&gt;.legs.glb), -1 none (then his own crowd body stands in); the head's part bit and the arms' and rifle's (hidden on his own body in first person: his head, and
    /// his arms while the held view shows them).</summary>
    private readonly HeldView _heldView; private int[] _fpOf = [], _legsOf = [], _headBits = [], _armBits = [];
    private static readonly Dirtside.Sim.Battle.BattleData.HeldData HeldNone = new();
    /// <summary>By kind: the head, left upper arm (the orange shoulder), upper back and rifle joints, -1 when it has none.</summary>
    private readonly int[] _jHead, _jArm, _jBack, _jGun; private int[] _loadKind = new int[4096]; private Vector3 _eye;
    // ---- Build 4 (item 6, gore-look): bodies thrown by blasts, and the dead lifted by carriers ----
    /// <summary>By kind: its baked thrown falls in <see cref="ThrownClips.Ways"/> order (back, forward, left, right, spin, skid), -1 each when it has none (bugs).</summary>
    private readonly int[][] _thrownClip;
    /// <summary>Build 5 (gaps; item 5, his legs moving with every move): by kind, its slide clip (feet first), or -1. Played by the driven man while the rules say he slides.</summary>
    private readonly int[] _slideClip;
    /// <summary>v0.1.6 (fp): by kind and clip, the clip played instead while he holds the launcher's tube on his shoulder (his tube clips), or -1: none (the tube is slung then).</summary>
    private readonly int[][] _tubeOf;
    /// <summary>By kind: which of its parts are shell plates (bits), kept on a torn body at Less gore.</summary>
    private readonly int[] _plates;
    /// <summary>STAND-IN look numbers (item 6): how fast a thrown man tumbles (rad/s, least and most), and a bug of half a metre's radius (smaller ones faster);
    /// how quickly the tumble eases back into the death pose on the ground (s); a throw slower than this (m/s) skids rather than flies.</summary>
    private const float SpinManLeast = 3, SpinManMost = 9, SpinBugLeast = 2, SpinBugMost = 12, SpinSettle = 0.12f, SkidBelow = 3f;
    /// <summary>One of the dead lifted by a carrier this tick (where it lay), or a limb a thrown body lost when it landed: for the gore, which ticks after the crowd.</summary>
    public readonly record struct Lifted(int Body, double X, double Z);
    public readonly record struct LostLimb(int Body, int Part);
    private readonly Lifted[] _lifted = new Lifted[256]; private int _liftedCount; private readonly LostLimb[] _shed = new LostLimb[256]; private int _shedCount;
    /// <summary>The dead lifted by carriers this tick.</summary>
    public ReadOnlySpan<Lifted> LiftedNow => _lifted.AsSpan(0, _liftedCount);
    /// <summary>Limbs thrown bodies lost when they landed this tick (bugs, gore on).</summary>
    public ReadOnlySpan<LostLimb> ShedNow => _shed.AsSpan(0, _shedCount);

    public string Name => "crowd";
    public int Order => 20;

    public CrowdPart(LiveContext c)
    {
        _c = c; _infos = [.. c.Sim.Kinds]; _kindOf = new int[_infos.Length]; var kinds = new List<CrowdKind>(); static void Say(string s) => Console.WriteLine($"crowd: {s}"); var made = new CrowdKind?[_infos.Length];
        CrowdKind.BetweenShare = (c.Renderer.Look.Frames ?? Effects.LiveVolumes.DefaultFrames).CrowdBetween; // v0.3.8 (speed back, P4): the battle's own number, before any kind loads
        Parallel.For(0, _infos.Length, i => { if (!_infos[i].IsPlace) made[i] = CrowdKind.Load(_infos[i], Say); });
        for (var i = 0; i < _infos.Length; i++) { _kindOf[i] = made[i] is null ? -1 : kinds.Count; if (made[i] is { } k) { kinds.Add(k); k.Grows = _infos[i].Side == Side.Bugs; } } // v0.3.1 (v031-medbug): bugs' parts grow back
        // Build 5 (item 20): the Sower, a truck the rules mark (BodyView.Look 1), drawn as its own kind with its rack riding it (CrowdPieces.cs), its rods and legs (SowerParts).
        _sowerOf = Array.FindIndex(_infos, k => k.Name == "truck" && !k.IsPlace); if (_sowerOf >= 0) { _sower = kinds.Count; kinds.Add(CrowdKind.Sower(_infos[_sowerOf], Say)); }
        _heap = kinds.Count; var items = c.Sim.Items.Select((name, i) => $"{i}:{name}").ToArray(); kinds.Add(CrowdKind.Bake(new KindInfo("load", Side.Nobody, false, 0.5f, 0.5f, items, []), CrowdKind.Heap() with { Looks = items.ToDictionary(s => s, ItemLook) }, Say));
        // v0.1.2 (humans W5, B4 stand-ins 8, 9, 10): what a man holds and carries, real models (tools/blender/humans/build_held.py): binoculars, a rank bar, the flamer's bottle; the folding
        // tool opened in a digger's hands, the Engineers' kit on the pack (work.json "kit"), the launcher's tube; the crowd's lasers on the Rifle joint. A missing file is said and not
        // drawn: nothing stands in for it (NoStandInsTests keeps every one shipped).
        static CrowdLook Paint(Vector3 c, float rough, float metal) => new(c, rough, metal, c * 1.4f);
        int Held(string name)
        {
            if (!File.Exists(Path.Combine(AssetFolder.Find(), "models", name + ".glb"))) { Say($"MISSING FILE {name}.glb: not drawn"); return -1; }
            try { var made = CrowdKind.Load(new KindInfo(name, Side.Nobody, false, 0.5f, 0.5f, ["plain"], []), Say); kinds.Add(made); return kinds.Count - 1; }
            catch (Exception e) when (e is AssetException or IOException or InvalidOperationException) { Say($"BROKEN FILE {name}: not drawn ({e.Message})"); return -1; }
        }
        (_glasses, _bar, _bottle) = (Held("held_binoculars"), Held("held_rank_bar"), Held("held_bottle"));
        _work = WorkLooks.Load(Path.Combine(AssetFolder.Find(), "anim", "work.json"), Say); var w = _work; _tool = Held(w.ToolModel); _kit = new int[w.Kit.Length];
        var kitOf = new Dictionary<string, int>(); for (var p = 0; p < w.Kit.Length; p++) _kit[p] = kitOf.TryGetValue(w.Kit[p].Model, out var had) ? had : kitOf[w.Kit[p].Model] = Held(w.Kit[p].Model);
        _tube = Held("held_tube"); (_wornMedic, _wornAmmo, _wornWire) = (Held("worn_medic"), Held("worn_ammo"), Held("worn_wire")); // v0.3.9 (v039-signs): who does what, seen on him (CrowdLife.cs)
        (_heldMine, _heldFlare) = (Held("held_mine"), Held("held_flare")); // v0.3.2 (v032-field): a mine in a Biter's jaws, the flare tube in a man's hand (CrowdField.cs)
        (_heldDart, _heldBud) = (Held("held_dart"), Held("held_dart_bud")); // v0.3.10 (v0310-bugs-seen): a Rocket bug's darts (CrowdStems.cs)
        _heldStone = Held("held_stone"); // v0.3.3 (v033-bomber): a Mourner's stone (CrowdMourner.cs)
        var lasers = new Dictionary<string, int>(); int Laser(string kind) => lasers.TryGetValue(kind, out var l) ? l : lasers[kind] = Held("held_laser_" + kind);
        Array.Fill(_laserOf, -1); foreach (var r in (ReadOnlySpan<byte>)[0, 2, 4, RoleLauncher, RoleCrew, RoleEngineer, RoleDriver]) _laserOf[r] = Laser("rifle");
        _laserOf[RoleSergeant] = Laser("pistol"); _laserOf[RoleGunner] = Laser("gun"); _laserOf[RoleShortgun] = Laser("shortgun"); _laserOf[RoleMarksman] = Laser("marksman"); _officerLaser = Laser("pistol");
        // v0.1.2 (humans W5): each kind of soldier in his own body (the rules make them all riflemen): loaded as kinds of their own, with their own first person.
        _medbugInfo = Array.FindIndex(_infos, k => k.Name == "bug_chrism"); _medbug = _medbugInfo >= 0 ? _kindOf[_medbugInfo] : -1; _backAt = new Vector3[_infos.Length]; // v0.3.1 (v031-medbug)
        if (_medbug >= 0) { var backs = Sim.Battle.BattleData.Load().Backs; for (var i = 0; i < _infos.Length; i++) { _backAt[i] = new Vector3(0, -1, 0); foreach (var p in backs) if (p.Name == _infos[i].Name) _backAt[i] = new Vector3(p.Ahead, p.Up, 0); } }
        Array.Fill(_roleKind, -1); _rifleKind = Array.FindIndex(_infos, k => k.Name == "soldier_rifle" && !k.IsPlace) is var ri and >= 0 ? _kindOf[ri] : -1; var extraMen = new List<(int Kind, string Name)>();
        int Man(string name)
        {
            try { var made = CrowdKind.Load(new KindInfo(name, Side.Humans, false, 0.4f, 1.85f, ["standard"], []), Say); kinds.Add(made); extraMen.Add((kinds.Count - 1, name)); return kinds.Count - 1; }
            catch (Exception e) when (e is AssetException or IOException or InvalidOperationException) { Say($"BROKEN FILE {name}: drawn as a rifleman ({e.Message})"); return -1; }
        }
        if (_rifleKind >= 0) { foreach (var (role, name) in RoleKinds) _roleKind[role] = Man(name); _officerKind = Man("soldier_officer"); _flameKind = _roleKind[RoleFlamer]; }
        LoadCrews(kinds, Say); // v0.3.10 (v0310-art-crew): the hangar's labourers and the crews in the aircraft (CrowdCrews.cs)
        // Build 5 (item 20): the Sower's rods (a dark rocket each, an orange-tipped nose would be the model's) and its two legs, STAND-IN boxes.
        (string Name, Vector3 Half, CrowdLook Look)[] sower = [("prop_rod", new(1.0f, 0.065f, 0.065f), Paint(new(0.09f, 0.095f, 0.08f), 0.6f, 0.3f)), ("prop_leg", new(0.11f, 0.55f, 0.11f), Paint(new(0.2f, 0.2f, 0.21f), 0.5f, 0.6f))];
        var first = kinds.Count; foreach (var (name, half, look) in sower) kinds.Add(CrowdKind.Bake(new KindInfo(name, Side.Nobody, false, 0.2f, 0.4f, ["plain"], []), CrowdKind.Prop(name, half, look), Say));
        (_rod, _leg) = (first, first + 1);
        // v0.1.2 (economy W1, B1 2.8): what a labourer carries, one model a good (tools/blender/war/build_goods.py: goods_<good>.glb), drawn on him by the good he holds.
        // In a war the rules' items are the goods (Cargo.Item is the Good). v0.3.7 (F32): in a battle its items are the goods of the same name (its "ammunition" is our
        // cartridge box), and a truck's bed carries these models too, stacked (Carry). A bug carries its own forms of what it digs and grows (bugload_<good>.glb, sap pods and
        // ore packed in paste: tools/blender/build_bugloads.py), never our crates; anything else it picks up is lumps in paste. The coloured heap is left only for a load with no
        // model at all (a missing file, the developer's worlds' own items).
        var n = c.Sim.Items.Count; _goodsProp = new int[n]; _bugLoad = new int[n]; _goodOf = new Good[n]; _goodsBox = new (Vector3, Vector3)[n]; Array.Fill(_goodsProp, -1); Array.Fill(_bugLoad, -1);
        var atWar = c.Sim is Sim.IWar { AtWar: true } && n > (int)Good.Stone; // v0.3.4 (v034-stores): to stone
        var byFile = new Dictionary<string, int>();
        int Carried(string file)
        {
            if (byFile.TryGetValue(file, out var had)) return had; byFile[file] = -1; if (!File.Exists(Path.Combine(AssetFolder.Find(), "models", file + ".glb"))) return -1;
            try { var carried = CrowdKind.Load(new KindInfo(file, Side.Nobody, false, 0.5f, 0.5f, ["plain"], []), Say); kinds.Add(carried); return byFile[file] = kinds.Count - 1; }
            catch (Exception e) when (e is AssetException or IOException or InvalidOperationException) { Say($"BROKEN FILE {file}: not drawn ({e.Message})"); return -1; }
        }
        for (var g = 1; g < n; g++)
        {
            var good = atWar ? g <= (int)Good.Stone ? (Good)g : Good.None : GoodNamed(c.Sim.Items[g]); _goodOf[g] = good; if (good == Good.None) continue;
            _goodsProp[g] = Carried("goods_" + GoodFile(good)); _bugLoad[g] = Carried("bugload_" + GoodFile(good));
            if (_goodsProp[g] >= 0) { var lo = new Vector3(float.MaxValue); var hi = new Vector3(float.MinValue); foreach (var p in kinds[_goodsProp[g]].Lods[0].Points) { lo = Vector3.Min(lo, p.Position); hi = Vector3.Max(hi, p.Position); } _goodsBox[g] = ((lo + hi) / 2, (hi - lo) / 2); }
        }
        _bugLumps = Carried("bugload_lumps"); if (_bugLumps < 0) Say("MISSING FILE bugload_lumps.glb: a bug's load with no model of its own is drawn as the coloured heap");
        _plainLoad = PlainLoads(_goodsProp.Length, c.Sim is Sim.Battle.IChanging { Data: { } live } ? live : null); // v0.3.4 (v034-stores, B24)
        _resin = MarkKind(kinds, "resin_boots", Say); _paste = MarkKind(kinds, "paste_gob", Say); // v0.1.2 (kills W3): the Glue bug's resin, the Builder bug's paste (CrowdKills.cs)
        _idles = IdleTable.Load(Path.Combine(AssetFolder.Find(), "anim", "idles.json"), Say);
        var pieceOf = AddPieces(kinds); /* Build 4: the Ox's turret and gun (CrowdPieces.cs) */ Variants(kinds, ref pieceOf); Wheels(kinds); var before = pieceOf.Length; Array.Resize(ref pieceOf, kinds.Count); for (var k = before; k < pieceOf.Length; k++) pieceOf[k] = -1; _pieceOf = pieceOf; // Build 5: damaged models, wrecks, the Sower's rockets and legs (CrowdVehicles.cs); v0.1.2: the wheel models (CrowdRiding.cs)
        // Build 5 (fp W1): a man's first-person models, when their (owner-approved) files are there: his arms and rifle as the eye sees them, his body below the eye. They play his clips
        // (the same body.json, the same clips in the same order). Without them his own crowd body stands in: its arms and rifle alone in the held view, the rest with its head hidden.
        int[] View(string ending)
        {
            var of = new int[kinds.Count]; Array.Fill(of, -1); var men = Enumerable.Range(0, _infos.Length).Where(k => _kindOf[k] >= 0).Select(k => (Kind: _kindOf[k], Info: _infos[k])).Concat(extraMen.Select(m => (m.Kind, Info: new KindInfo(m.Name, Side.Humans, false, 0.4f, 1.85f, ["standard"], [])))).ToList();
            foreach (var (k, info) in men)
            {
                if (!kinds[k].Human || !File.Exists(Path.Combine(AssetFolder.Find(), "models", info.Name + ending + ".glb"))) continue;
                try { var made = CrowdKind.Load(info with { Name = info.Name + ending }, Say); if (made.Clips.Length == kinds[k].Clips.Length) { of[k] = kinds.Count; kinds.Add(made); } else Say($"BROKEN FILE {info.Name}{ending}: its clips are not its man's"); }
                catch (Exception e) when (e is AssetException or IOException or InvalidOperationException) { Say($"BROKEN FILE {info.Name}{ending}: not drawn ({e.Message})"); }
            }
            return of;
        }
        var fpOf = View(".fp"); var legsOf = View(".legs");
        foreach (var (k, name) in extraMen) if (legsOf[k] < 0 && CrowdKind.SameBody.TryGetValue(name, out var body) && body == "soldier_rifle" && _rifleKind >= 0) legsOf[k] = legsOf[_rifleKind]; // riflemen with another weapon: the rifleman's legs
        _kinds = [.. kinds]; if (c.Sim is IEarthed { Earth: var dug }) foreach (var k in _kinds) k.DigTo(dug.TrenchDepth); /* v0.1.4 (note 8): the Plough's scoop bites the trench's own floor */
        _digClip = new int[_kinds.Length]; _thrownClip = new int[_kinds.Length][]; _plates = new int[_kinds.Length];
        for (var k = 0; k < _kinds.Length; k++) for (var p = 0; p < Math.Min(16, _kinds[k].PartNames.Length); p++) if (_kinds[k].PartNames[p].StartsWith("plate", StringComparison.Ordinal)) _plates[k] |= 1 << p;
        for (var k = 0; k < _kinds.Length; k++) _thrownClip[k] = [.. ThrownClips.Names.Select(n => _kinds[k].Human && _kinds[k].Source.Extra.TryGetValue(n, out var c) ? c : -1)];
        KillTables(); // v0.1.2 (kills W3): each kind's kill, knocked and torn clips (CrowdKills.cs)
        _slideClip = new int[_kinds.Length]; for (var k = 0; k < _kinds.Length; k++) _slideClip[k] = _kinds[k].Human && _kinds[k].Source.Extra.TryGetValue("slide", out var sc) ? sc : -1; // Build 5 (gaps)
        _tubeOf = new int[_kinds.Length][]; for (var k = 0; k < _kinds.Length; k++) _tubeOf[k] = TubeClips(_kinds[k]); // v0.1.6 (fp)
        (_jHead, _jArm, _jBack, _jGun) = (JointOf(_kinds, "Head"), JointOf(_kinds, "LeftArm"), JointOf(_kinds, "Spine2"), JointOf(_kinds, "Rifle"));
        FieldJoints(); // v0.3.2 (v032-field): the right hand, a Biter's jaw (CrowdField.cs)
        StemJoints(); // v0.3.10 (v0310-bugs-seen): a Rocket bug's stems (CrowdStems.cs)
        MournerJoints(); // v0.3.3 (v033-bomber): the Mourner's cradle (CrowdMourner.cs)
        for (var k = 0; k < _kinds.Length; k++) { _digClip[k] = (k < _heap || _kinds[k].Human) && _kinds[k].Source.Acts.TryGetValue("Dig", out var dig) ? dig.Clip : -1; }
        _fpOf = [.. fpOf, .. Enumerable.Repeat(-1, _kinds.Length - fpOf.Length)]; _legsOf = [.. legsOf, .. Enumerable.Repeat(-1, _kinds.Length - legsOf.Length)];
        _kitJoint = new int[_kinds.Length][]; _headBits = new int[_kinds.Length]; _armBits = new int[_kinds.Length];
        for (var k = 0; k < _kinds.Length; k++)
        {
            var names = _kinds[k].Human ? _kinds[k].Source.Model.Skeleton?.Names ?? [] : []; _kitJoint[k] = [.. w.Kit.Select(p => Array.IndexOf(names, p.Joint))];
            var head = Array.IndexOf(_kinds[k].PartNames, "head"); _headBits[k] = head is >= 0 and < 16 ? 1 << head : 0; _armBits[k] = CrowdPass.HeldParts(_kinds[k]);
        }
        _seatAt = new Vector3[]?[_kinds.Length]; for (var k = 0; k < _kinds.Length; k++) if (k < _heap || _kinds[k].IsVehicle) SeatAt(k, 0, out _); LiveRows.Size(LiveFrames(RagdollNumbers(c))); LoadTimes.Lap("bodies"); /* v0.3.11 (load) */ _pass = new CrowdPass(c.Gpu, c.Renderer.Lighting, c.Meshes, _kinds, c.Quality, Say, LiveRows.Frames) { Fill = Fill, Rays = c.Renderer.Rays /* RT */ }; /* v0.3.1 (v031-melee): the live ragdolls' rows (CrowdLive.cs) */ _update = Update; _place = Place; _oldOriginX = c.OriginX; _oldOriginZ = c.OriginZ; Array.Fill(_table, -1);
        LoadTimes.Lap("bodies to the card"); RaysAtLoad(); LoadTimes.Lap("bodies' rays"); // v0.3.3 (v033-perf 4c)
        _heldView = new HeldView(_pass, _kinds, _fpOf, Driven, () => c.Sim is Dirtside.Sim.Battle.IChanging { Data.Steer.Held: { } h } ? h : HeldNone);
        c.Renderer.Opaque.Add(_pass); c.Renderer.Casters.Add(_pass); c.Renderer.Moving.Add(_pass); c.Renderer.Held = _heldView; Current = this;
    }

    public void Dispose()
    {
        _c.Renderer.Opaque.Remove(_pass); _c.Renderer.Casters.Remove(_pass); _c.Renderer.Moving.Remove(_pass); if (_c.Renderer.Held == _heldView) _c.Renderer.Held = null; _pass.Dispose(); LiveEndThread(); /* v0.3.3 (v033-perf C1) */ _live?.Dispose(); _live = null; _liveGo.Dispose(); _liveDone.Dispose(); /* v0.3.1: after the pass (the frame in flight is done) */ if (Current == this) Current = null;
    }

    /// <summary>
    /// v0.3.3 (v033-perf 4c): the ray meshes of every kind a body can be drawn as (the war's own kinds, each role's and the officer's body), made while
    /// the battle loads instead of mid-battle when the first of a kind comes near. Not the first-person views (only the held view draws them). If the
    /// card refuses now, the kinds are simply asked again when first seen, as before.
    /// </summary>
    private void RaysAtLoad()
    {
        if (_pass.RayCrowd is not { } rays) return;
        var kinds = new List<int>(_kindOf.Length + _roleKind.Length + 1);
        foreach (var k in _kindOf) if (k >= 0 && !kinds.Contains(k)) kinds.Add(k);
        foreach (var k in _roleKind) if (k >= 0 && !kinds.Contains(k)) kinds.Add(k);
        if (_officerKind >= 0 && !kinds.Contains(_officerKind)) kinds.Add(_officerKind);
        if (_hangarKind >= 0) kinds.Add(_hangarKind); if (_flyerKind >= 0) kinds.Add(_flyerKind); // v0.3.10 (v0310-art-crew)
        try { rays.BuildAll(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(kinds)); }
        catch (Exception e) { Console.WriteLine($"crowd: rays: the posed meshes could not be made at load; each kind is made when first seen ({e.Message})"); }
    }

    /// <summary>Bodies the camera saw in the last frame.</summary>
    public int InView => _pass.Drawn[0].Bodies;
    /// <summary>RT: the crowd's ray meshes and last frame's counts (for the showcase's numbers; BuildAll makes every kind's posed meshes at once).</summary>
    public Dirtside.Render.Rt.RtCrowd? RayCrowd => _pass.RayCrowd;

    public string? Summary
    {
        get
        {
            var d = _pass.Drawn; return FormattableString.Invariant($"{_used - _freeCount} bodies; tick {_tickMs / Math.Max(1, _ticks):F2} ms, frame: bodies {_fillMs / Math.Max(1, _frames):F2} ms, lists {_listMs / Math.Max(1, _frames):F2} ms; ")
                + $"camera {d[0].Bodies} bodies {d[0].Triangles / 1000}k triangles, shadows {string.Join(" / ", d.Skip(1).Select(x => $"{x.Bodies} {x.Triangles / 1000}k"))}"
                + (_pass.RayCrowd is { } r ? FormattableString.Invariant($"; rays: {r.LastProxies} posed, {r.LastRigid} rigid, {r.LastHeroes} exact ({r.LastHeroTriangles / 1000}k triangles), {r.LastDropped} left out, {r.LastMs:F2} ms, {r.PoseMeshes} posed meshes kept") : "") /* RT */ + LiveTimes; // v0.3.3 (v033-perf C1)
        }
    }

    /// <summary>v0.1.2 (economy W1), by good (the war's Cargo.Item): its carried model's kind, or -1.</summary>
    private int[] _goodsProp = [];
    /// <summary>v0.3.7 (F32), by item: the good it is (a war's items are the goods; a battle's are matched by name), its bug-side load's kind (or -1), and its goods model's
    /// middle and half size at rest (for stacking on a bed); the bugs' lumps in paste for anything else.</summary>
    private Good[] _goodOf = []; private int[] _bugLoad = []; private (Vector3 Mid, Vector3 Half)[] _goodsBox = []; private int _bugLumps = -1;
    /// <summary>v0.3.7 (F32): the good a battle's item is, by its name (the battle's "ammunition" is our cartridges); None: no model.</summary>
    private static Good GoodNamed(string item)
    {
        if (item.Equals("ammunition", StringComparison.OrdinalIgnoreCase)) return Good.Cartridges; var key = item.Replace(" ", "").Replace("_", "");
        foreach (var g in Enum.GetValues<Good>()) if (g != Good.None && g.ToString().Equals(key, StringComparison.OrdinalIgnoreCase)) return g; return Good.None;
    }
    /// <summary>v0.3.4 (v034-stores, B24): by good, what one labourer carries before "Extra carry weight" (war.json carry): a load over it is drawn as two, the second on top.</summary>
    private int[] _plainLoad = [];
    /// <summary>The numbers <see cref="_plainLoad"/> was filled from: the war's own (Settings may change them), else the data file's.</summary>
    private Sim.Battle.BattleData? _plainOf;
    private int[] PlainLoads(int n, Sim.Battle.BattleData? live)
    {
        var a = new int[n]; Array.Fill(a, int.MaxValue); try { var d = live ?? Sim.Battle.BattleData.Load(); FillPlain(a, d.Carry); _plainOf = live; }
        catch (Exception) { } return a; // without the data: never drawn doubled
    }
    /// <summary>Each frame: the war's numbers changed (Settings) since the plain loads were filled: filled again in place, nothing made.</summary>
    private void PlainLoadsLive(object sim) { if (sim is Sim.Battle.IChanging { Data: { } d } && !ReferenceEquals(d, _plainOf)) { _plainOf = d; FillPlain(_plainLoad, d.Carry); } }
    private static void FillPlain(int[] a, Sim.Battle.BattleData.LabourCarryData c)
    {
        foreach (var (g, many) in (ReadOnlySpan<(Good, int)>)[(Good.IronOre, c.IronOre), (Good.Iron, c.Iron), (Good.Copper, c.Copper), (Good.Coal, c.Coal), (Good.Food, c.Food), (Good.Steel, c.Steel), (Good.Stone, c.Stone)]) if ((int)g < a.Length) a[(int)g] = Math.Max(1, many);
    }
    private static string GoodFile(Good g) => g switch { Good.IronOre => "iron_ore", Good.Howitzer => "howitzer", Good.Mortar => "mortar", _ => g.ToString().ToLowerInvariant() };
    /// <summary>Carried on the shoulder (sacks and the mortar), not at the chest.</summary>
    private static bool OnShoulder(int good) => (Good)good is Good.IronOre or Good.Coal or Good.Food or Good.Mortar;

    /// <summary>v0.1.2 (economy W1, B1 2.8): a labourer's load as its own model: a sack on his right shoulder, bars, boxes, shells and rockets at his chest, a howitzer on its poles
    /// in the middle of its team (the leader draws it; his mates hold the poles: Rules TeamSpot). False: no model for it (the coloured heap is drawn).</summary>
    private bool CarryGood(in Slot s, CrowdKind kind, in CrowdPass.Body on)
    {
        var g = s.Load.Item; if (g >= _goodsProp.Length || _goodsProp[g] < 0 || _jBack[s.Kind] < 0) return false; var prop = _goodsProp[g]; var good = _goodOf[g]; // v0.3.7 (F32): the good (a battle's items are numbered their own way)
        if (good == Good.Howitzer) { Loose(prop, new Vector3(-1.2f, 1.45f, 0.65f), in on, in s); return true; } // the middle of the four (place 0 front left: across 0..1.3, along 0..-2.4)
        var at = OnShoulder((int)good) ? new Vector3(0.0f, 1.58f, 0.2f) : new Vector3(0.36f, 1.08f, 0.0f); Prop(prop, kind, _jBack[s.Kind], at, Quaternion.Identity, in on, in s);
        if ((int)good < _plainLoad.Length && s.Load.Amount > _plainLoad[(int)good]) Prop(prop, kind, _jBack[s.Kind], at + new Vector3(0, 0.35f, 0), Quaternion.Identity, in on, in s); // v0.3.4 (v034-stores, B24): Extra carry weight, a second load lashed on top
        return true;
    }

    /// <summary>A model placed off a body's middle (in its own frame: +X front, Y up, +Z right), turning with it, not with a joint.</summary>
    private void Loose(int prop, Vector3 offset, in CrowdPass.Body on, in Slot s)
    {
        var l = Interlocked.Increment(ref _loadCount) - 1; if (l >= _loads.Length) return; var size = s.Size;
        _loads[l] = new CrowdPass.Body
        {
            Place = new Vector4(new Vector3(on.Place.X, on.Place.Y, on.Place.Z) + Vector3.Transform(offset * size, on.Turn), size), Turn = on.Turn,
            OldPlace = new Vector4(new Vector3(on.OldPlace.X, on.OldPlace.Y, on.OldPlace.Z) + Vector3.Transform(offset * size, on.OldTurn), s.Own), OldTurn = on.OldTurn, Look = (uint)_kinds[prop].FirstLook,
        };
        _loadKind[l] = prop;
    }

    /// <summary>Loads are coloured by what they are; unknown ones get a colour of their own from their name.</summary>
    private static CrowdLook ItemLook(string item)
    {
        (string Word, Vector3 C, float Rough, float Metal)[] known =
        [
            ("iron_plate", new(0.20f, 0.20f, 0.21f), 0.4f, 0.8f), ("steel", new(0.25f, 0.26f, 0.28f), 0.35f, 0.9f), ("iron", new(0.17f, 0.07f, 0.045f), 0.8f, 0.1f), ("copper", new(0.10f, 0.17f, 0.12f), 0.7f, 0.2f), ("coal", new(0.018f, 0.018f, 0.02f), 0.6f, 0),
            ("stone", new(0.30f, 0.28f, 0.24f), 0.95f, 0), ("crude", new(0.02f, 0.012f, 0.018f), 0.1f, 0), ("sap", new(0.35f, 0.20f, 0.04f), 0.2f, 0), ("slag", new(0.07f, 0.065f, 0.07f), 0.7f, 0), ("meat", new(0.20f, 0.025f, 0.03f), 0.3f, 0), ("food", new(0.30f, 0.24f, 0.10f), 0.8f, 0), ("shell", new(0.14f, 0.10f, 0.065f), 0.6f, 0), ("wood", new(0.20f, 0.12f, 0.06f), 0.85f, 0),
        ];
        foreach (var k in known) if (item.Contains(k.Word, StringComparison.OrdinalIgnoreCase)) return new CrowdLook(k.C, k.Rough, k.Metal, k.C * 1.6f);
        var d = new Dice(item.Aggregate(17ul, (h, ch) => h * 31 + ch)); var c = new Vector3(d.Range(0.06f, 0.34f), d.Range(0.06f, 0.3f), d.Range(0.04f, 0.24f)); return new CrowdLook(c, 0.8f, 0, c * 1.5f);
    }

    // ---- Each tick --------------------------------------------------------------------------------------------------------

    public void OnTick(LiveContext c)
    {
        if (_ticks == 0) _gore = c.Renderer.Opaque.Any(p => p.GetType().Namespace == "Dirtside.Gore");
        Dt = OneTick * Math.Clamp(c.Span, 1, 64); _paceEase = 1f - MathF.Pow(0.6f, Math.Clamp(c.Span, 1, 64)); _accEase = 1f - MathF.Pow(0.65f, Math.Clamp(c.Span, 1, 64)); _sagEase = 1f - MathF.Pow(0.75f, Math.Clamp(c.Span, 1, 64)); // v0.3.3 (v033-perf 4a): a tick's easing over a batch
        LiveJoin(); // v0.3.3 (v033-perf C1): bodies come and go below (a live slot is let go): the ragdolls' step is done first
        PlainLoadsLive(c.Sim); // v0.3.4 (v034-stores): the war's carry numbers as they are now
        _watch.Restart(); var bodies = c.Sim.Bodies; _bodyCount = bodies.Length; _liftedCount = 0; _shedCount = 0; _goreLevel = _gore ? Gore.GorePart.Level : 0; _heaps.Begin(c.Camera.Focus.X + c.OriginX, c.Camera.Focus.Z + c.OriginZ); _stirredCount = 0; if (_slotOfBody.Length < _bodyCount) Array.Resize(ref _slotOfBody, _bodyCount * 2);
        foreach (ref readonly var m in MovedNow.Of(c.Sim)) { var was = Find(m.Was); if (was >= 0 && Find(m.Now) < 0) Rekey(was, m.Now); } // v0.3.1 (v031-regroup): a body moved to another place keeps its slot
        for (var i = 0; i < _bodyCount; i++)
        {
            ref readonly var b = ref bodies[i]; var s = _slotOfBody[i]; // most bodies stay where they were in the list
            if (s >= _used || _slots[s].Id != b.Id || _slots[s].Seen == 0) { s = Find(b.Id); if (s < 0) s = Add(b.Id); _slotOfBody[i] = s; }
            _slots[s].Seen = c.Sim.Tick; _slots[s].Born = b.Born != 0 ? b.Born : b.Id;
        }
        for (var s = 0; s < _used; s++) if (_slots[s].Seen != 0 && _slots[s].Seen != c.Sim.Tick) Remove(s);
        Rides(bodies); // v0.1.2 (vehiclelook): every living vehicle on its springs (CrowdRiding.cs)
        WrecksNow(c); // Build 5: the band that picks a damaged model, and the wrecks (CrowdVehicles.cs)
        _tickTime = c.TickTime; _tubeId = c.Sim is ICommanded steered && steered.Steering() is { Body: >= 0, Tube: true } held ? held.Body : -1; // the driven launcher raised his tube (BattleSim.Steer.cs StanceTube)
        foreach (ref readonly var h in c.Sim.Happenings)
        {
            if (h.Kind == HappeningKind.Shot && h.What == 2) { if (Find(h.Body) is >= 0 and var r) _slots[r].RocketAt = c.TickTime; continue; } // Build 4: a rocket left his tube
            if (h.Kind == HappeningKind.Death && Find(h.Body) is >= 0 and var d) { _slots[d].TornBy = h.Size; if (h.What == Sim.Battle.BattleSim.ByBolt) Pend(ref _slots[d], c.TickTime + h.At / ISimView.TicksPerSecond).PendCharred = true; } // v0.1.6: charred when the bolt is seen to land // Build 4: how torn, so how many limbs a dead bug sheds; v0.1.2: a bolt's dead are charred
            if (h.Kind == HappeningKind.Bolt && (h.What & Sim.Battle.BattleSim.BoltLanded) != 0 && Find(h.Body) is >= 0 and var bt) Burn(ref _slots[bt], h, c.TickTime + h.At / ISimView.TicksPerSecond); // v0.1.2 (lasers W2): a burn where it struck; v0.1.6 (item 5): at the moment the drawn bolt gets there
            if (h.Kind == HappeningKind.Salve && h.Other >= 0 && Find(h.Other) is >= 0 and var sv) _slots[sv].SalveAt = c.TickTime + h.At / ISimView.TicksPerSecond; // v0.3.1 (v031-medbug): salve on its wounds (crowd.frag)
            if (h.Kind == HappeningKind.Ground) { if (_stirredCount < _stirred.Length) _stirred[_stirredCount++] = (h.X, h.Z, h.Size * 2 + 1); }
            else if (h.Kind == HappeningKind.Death && h.Size > 0.8f && Find(h.Body) is >= 0 and var s && Bug(s)) _slots[s].Torn = true; // a man torn by a blast loses limbs (the rules' PartsLost), he is never taken away
            else if (h.Kind == HappeningKind.Thrown && Find(h.Body) is >= 0 and var t) Landed(ref _slots[t], h);
            else if (h.Kind == HappeningKind.Shot) Fed(h.Body); // Build 4: a round from a rider of an Ox feeds its belt (CrowdPieces.cs)
        }
        Seat(bodies);
        Crush(bodies);
        Leads(bodies, c);
        _strokeCount = 0; _chargeKickCount = 0; fixed (BodyView* p = bodies) { _bodies = p; Parallel.For(0, (_bodyCount + Chunk - 1) / Chunk, _update); _bodies = null; }
        KicksNow(); // v0.1.2 (vehiclelook): what the vehicles throw up, for the effects
        LiveTick(c); // v0.3.1 (v031-melee): the focus, and torn parts of live ragdolls (CrowdLive.cs)
        _tickMs += _watch.Elapsed.TotalMilliseconds; _ticks++;
    }

    /// <summary>Item 9: which man of each squad is its officer this tick (the sergeant, place 0; place 1 when he is dead or asleep), and the idle row of each
    /// kind of building. Nothing is allocated once the arrays are big enough.</summary>
    private void Leads(ReadOnlySpan<BodyView> bodies, LiveContext c)
    {
        if (_rowOf is null && c.Sim is IWar w && w.BuildingKinds.Count > 0)
        {
            var most = 0; foreach (var k in w.BuildingKinds) most = Math.Max(most, k.Number); _rowOf = new int[most + 1]; Array.Fill(_rowOf, 5);
            foreach (var k in w.BuildingKinds) if (k.Number >= 0) _rowOf[k.Number] = _idles.Row(5, k.Does, k.Name);
        }
        var tick = c.Sim.Tick; _groupCount = 0; var cmd = c.Sim as ICommanded;
        for (var i = 0; i < bodies.Length; i++)
        {
            ref readonly var b = ref bodies[i]; _slots[_slotOfBody[i]].Scout = false;
            if (cmd is null || b.Slot > 1 || b.Act == Act.Dead || b.Asleep || b.Role is RoleCrew or RoleHand or RoleDriver || _infos[b.Kind].Side != Side.Humans || _infos[b.Kind].IsPlace) continue;
            var g = cmd.GroupOf(b.Id); if (g < 0) continue;
            if (g >= _lead0.Length) { var n = Math.Max(g + 1, _lead0.Length * 2); Array.Resize(ref _lead0, n); Array.Resize(ref _lead1, n); Array.Resize(ref _lead0At, n); Array.Resize(ref _lead1At, n); }
            if (b.Slot == 0) { _lead0[g] = i; _lead0At[g] = tick + 1; } else { _lead1[g] = i; _lead1At[g] = tick + 1; } // tick + 1: a fresh (zero) entry never counts as this tick
            if (_groupCount == _groups.Length) Array.Resize(ref _groups, _groupCount * 2); _groups[_groupCount++] = g;
        }
        for (var n = 0; n < _groupCount; n++)
        {
            var g = _groups[n]; var i = _lead0At[g] == tick + 1 ? _lead0[g] : _lead1At[g] == tick + 1 ? _lead1[g] : -1;
            if (i >= 0 && bodies[i].Act == Act.Idle) _slots[_slotOfBody[i]].Scout = true;
        }
    }

    /// <summary>Who rides whom, each in a seat it keeps.</summary>
    private void Seat(ReadOnlySpan<BodyView> bodies)
    {
        _riderCount = 0; if (_seats.Length < _slots.Length) Array.Resize(ref _seats, _slots.Length);
        for (var i = 0; i < bodies.Length; i++)
        {
            ref var slot = ref _slots[_slotOfBody[i]]; slot.Holder = -1; if (bodies[i].Carrier < 0 && bodies[i].Killer >= 0 && Find(bodies[i].Killer) is >= 0 and var by && by != _slotOfBody[i]) { slot.Carrier = -1; slot.Holder = by; if (_riderCount == _riders.Length) { Array.Resize(ref _riders, _riderCount * 2); Array.Resize(ref _riderPlace, _riders.Length); } _riderPlace[_riderCount] = 0; _riders[_riderCount++] = _slotOfBody[i]; continue; } // v0.1.2 (kills W3): held by a bug, placed after it
            if (bodies[i].Carrier < 0) { slot.Carrier = -1; if (slot.Seat == FlownSeat) slot.Seat = 255; continue; }
            var on = Find(bodies[i].Carrier); if (on == _slotOfBody[i]) on = -1; if (FlyerCarried(bodies[i], on)) { if (slot.Seat != FlownSeat && _liftedCount < _lifted.Length) { _lifted[_liftedCount++] = new Lifted(bodies[i].Id, slot.X1, slot.Z1); slot.Seat = FlownSeat; } slot.Carrier = -1; continue; } // v0.3.3 (v033-bomber): hung between two Mourners where the rules put it (CrowdMourner.cs); as with any carrier, the gore takes up its pieces once
            if (on != slot.Carrier) { if (on >= 0 && slot.Carrier < 0 && bodies[i].Act == Act.Dead && _liftedCount < _lifted.Length) _lifted[_liftedCount++] = new Lifted(bodies[i].Id, slot.X1, slot.Z1); slot.Carrier = on; slot.Seat = 255; } // Build 4: the remains go with it; the gore takes up its pieces
            if (on < 0) continue; if (bodies[i].Kind == _medbugInfo && _medbugInfo >= 0) slot.Seat = (byte)(BackSeat(_slots[on].Kind) is >= 0 and var bs ? bs : 63); // v0.3.1 (v031-medbug): a Medbug clings at the back point and keeps the seat there (riders never take it or the one beside it: BackSeats)
            if (_riderCount == _riders.Length) { Array.Resize(ref _riders, _riderCount * 2); Array.Resize(ref _riderPlace, _riders.Length); } _riderPlace[_riderCount] = bodies[i].Slot; _riders[_riderCount++] = _slotOfBody[i]; _seats[on] = 0;
        }
        for (var r = 0; r < _riderCount; r++) { ref var s = ref _slots[_riders[r]]; if (s.Carrier >= 0 && s.Seat < 64) _seats[s.Carrier] |= 1ul << s.Seat; }
        for (var r = 0; r < _riderCount; r++) { ref var s = ref _slots[_riders[r]]; if (s.Seat < 64 || s.Carrier < 0) continue; var free = BenchSeat(s.Carrier, _riderPlace[r]) is >= 0 and var bench ? bench : BitOperations.TrailingZeroCount(~(_seats[s.Carrier] | BackSeats(_slots[s.Carrier].Kind))); /* v0.3.1 (v031-medbug): the Medbug's seats on a bug's back are kept free */ /* Build 5: his own seat on the benches */ s.Seat = (byte)Math.Min(free, 63); _seats[s.Carrier] |= 1ul << s.Seat; }
    }

    /// <summary>Big bodies don't stand inside each other: those the rules let overlap are moved apart, in the picture only, by a share of it each tick and
    /// never far. Their backs, and the dead that came to rest, are then something small ones climb over.</summary>
    private void Crush(ReadOnlySpan<BodyView> bodies)
    {
        _big.Clear();
        for (var i = 0; i < bodies.Length; i++)
        {
            ref readonly var b = ref bodies[i]; var info = _infos[b.Kind]; if (info.Side != Side.Bugs || info.IsPlace) continue; var s = _slotOfBody[i]; ref var slot = ref _slots[s];
            if (b.Act == Act.Dead)
            {
                if (slot.Laid || slot.DeadFor - slot.Moved < 1.6f || slot.Torn || slot.Aloft || b.Velocity != default) continue; slot.Laid = true; // Build 4: a thrown body makes a heap where it comes to rest
                _heaps.Put(b.X + slot.Aside.X, b.Z + slot.Aside.Y, b.Yaw, MathF.Max(info.Height * 0.85f, 0.9f), MathF.Max(info.Height * 0.5f, 0.7f), info.Height * (info.Radius < 1 ? 0.30f : 0.42f), true); continue;
            }
            if (info.Radius < 0.85f || b.Carrier >= 0 || b.Act is Act.Emerge or Act.Fly) { slot.Aside *= 0.9f; continue; }
            _big.Add(((float)(b.X - _c.OriginX) + slot.Aside.X, i));
        }
        // Men in a firing line keep an arm's length between them, moved along the line they face from.
        _men.Clear(); for (var i = 0; i < bodies.Length; i++) { ref readonly var b = ref bodies[i]; if (_infos[b.Kind].Side != Side.Humans || _infos[b.Kind].IsPlace) continue; ref var s = ref _slots[_slotOfBody[i]]; if (b.Act is Act.Aim or Act.Fire or Act.Reload or Act.TakeCover or Act.Idle or Act.Throw) _men.Add(((float)(b.Z - _c.OriginZ) + s.Aside.Y, i)); else if (b.Act != Act.Dead) s.Aside *= 0.85f; }
        _men.Sort(static (a, b) => a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.Slot.CompareTo(b.Slot));
        for (var n = 0; n < _men.Count; n++) for (var m = n + 1; m < _men.Count && _men[m].Z - _men[n].Z < 0.95f; m++)
        {
            ref readonly var a = ref bodies[_men[n].Slot]; ref readonly var b = ref bodies[_men[m].Slot]; ref var sa = ref _slots[_slotOfBody[_men[n].Slot]]; ref var sb = ref _slots[_slotOfBody[_men[m].Slot]]; var d = new Vector2((float)(b.X - a.X) + sb.Aside.X - sa.Aside.X, (float)(b.Z - a.Z) + sb.Aside.Y - sa.Aside.Y); var l = d.Length(); if (l >= 0.95f) continue;
            var line = new Vector2(MathF.Cos(a.AimYaw), -MathF.Sin(a.AimYaw)); if (Vector2.Dot(d, line) is var along && (along < 0 || MathF.Abs(along) < 0.01f && a.Id > b.Id)) line = -line; var push = line * MathF.Min(0.05f, (0.95f - l) * 0.2f); sa.Aside -= push; sb.Aside += push;
        }
        foreach (var (_, i) in _men) { ref var s = ref _slots[_slotOfBody[i]]; s.Aside *= 0.99f; if (s.Aside.Length() > 0.85f) s.Aside *= 0.85f / s.Aside.Length(); }
        _big.Sort(static (a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Slot.CompareTo(b.Slot));
        for (var n = 0; n < _big.Count; n++)
        {
            var i = _big[n].Slot; ref readonly var a = ref bodies[i]; ref var sa = ref _slots[_slotOfBody[i]]; var ia = _infos[a.Kind]; var half = ia.Height * 0.46f; var wide = ia.Height * 0.40f;
            for (var m = n + 1; m < _big.Count; m++)
            {
                var j = _big[m].Slot; ref readonly var b = ref bodies[j]; var ib = _infos[b.Kind]; float half2 = ib.Height * 0.46f, wide2 = ib.Height * 0.40f; if (_big[m].X - _big[n].X > half + wide + 8) break; ref var sb = ref _slots[_slotOfBody[j]];
                var dx = (float)(b.X - a.X) + sb.Aside.X - sa.Aside.X; var dz = (float)(b.Z - a.Z) + sb.Aside.Y - sa.Aside.Y; if (dx * dx + dz * dz > (half + wide + half2 + wide2) * (half + wide + half2 + wide2)) continue;
                // Each is two discs, one behind the other.
                Vector2 fa = new(MathF.Sin(sa.Yaw1), MathF.Cos(sa.Yaw1)), fb = new(MathF.Sin(sb.Yaw1), MathF.Cos(sb.Yaw1)), push = default; var room = wide + wide2;
                for (var p = -1; p <= 1; p += 2) for (var q = -1; q <= 1; q += 2) { var d = new Vector2(dx, dz) + fb * (half2 * q) - fa * (half * p); var l = d.Length(); if (l < room) push += (l > 0.05f ? d / l : new Vector2(fa.Y, -fa.X)) * (room - l); }
                if (push == default) continue; var ma = ia.Height * ia.Height * ia.Height; var mb = ib.Height * ib.Height * ib.Height; push *= 0.16f; if (push.Length() > 0.14f) push *= 0.14f / push.Length();
                sa.Aside -= push * (mb / (ma + mb)); sb.Aside += push * (ma / (ma + mb));
            }
        }
        foreach (var (_, i) in _big)
        {
            ref readonly var b = ref bodies[i]; ref var s = ref _slots[_slotOfBody[i]]; var info = _infos[b.Kind]; s.Aside *= 0.985f; var most = info.Height * 0.62f; if (s.Aside.Length() > most) s.Aside *= most / s.Aside.Length();
            if (info.Radius >= 1.3f) _heaps.Put(b.X + s.Aside.X, b.Z + s.Aside.Y, s.Yaw1, info.Height * 0.72f, info.Height * 0.42f, info.Height * 0.80f, false);
        }
    }

    /// <summary>Degrees a second a body may wheel: the larger, the slower; when far off its heading, somewhat faster.</summary>
    private float Wheel(float radius, float gap) => (radius >= 3 ? 12f : radius >= 1.3f ? 45f : radius >= 0.85f ? 95f : 260f) * (1 + 0.5f * MathF.Max(0, gap - 0.8f)) * (MathF.PI / 180) * Dt;

    /// <summary>Whether part <paramref name="part"/> of this body comes off when it falls dead: nearly a third of the legs do, and the more it was torn
    /// (<paramref name="torn"/>, the Death happening's Size) the more legs and arms, up to two thirds of them. The gore throws the same ones.
    /// Build 4 (item 6, "more dismemberment"): was a fifth of the legs whatever tore it.</summary>
    public static bool Sheds(int id, int part, KindInfo info, float torn) => info.Side == Side.Bugs && (uint)part < (uint)info.Parts.Count && (info.Parts[part].StartsWith("leg", StringComparison.Ordinal) && Hash(id, 40 + part) < 0.3f + (torn >= 0.35f ? 0.4f * MathF.Min(torn, 1) : 0)
        || info.Parts[part].StartsWith("arm", StringComparison.Ordinal) && torn >= 0.35f && Hash(id, 40 + part) < 0.5f * MathF.Min(torn, 1));
    private static int Shed(int id, KindInfo info, float torn) { var lost = 0; for (var p = 0; p < info.Parts.Count; p++) if (Sheds(id, p, info, torn)) lost |= 1 << p; return lost; }

    private void Update(int chunk)
    {
        var end = Math.Min(_bodyCount, (chunk + 1) * Chunk); var trolleys = Dirtside.Places.PlacesPart.Current is { TrolleysDrawn: true };
        for (var i = chunk * Chunk; i < end; i++) { ref var s = ref _slots[_slotOfBody[i]]; if (s.Swung != 0 || trolleys && _bodies[i].Job == (byte)BodyJob.LoadingAircraft) StepDrawing(ref s, in _bodies[i]); else Step(ref s, in _bodies[i]); } // v0.3.10 (v0310-picture, CrowdTrolley.cs)
    }

    private void Step(ref Slot s, in BodyView b)
    {
        var info = _infos[b.Kind]; var k = _kindOf[b.Kind]; if (k < 0) { s.Kind = ushort.MaxValue; return; }
        if (b.Kind == _sowerOf && b.Look == 1 && _sower >= 0) { k = _sower; s.Rods = b.Rockets; s.Legs0 = s.Fresh ? b.Legs / 255f : s.Legs1; s.Legs1 = b.Legs / 255f; } // Build 5: a Sower (its rack rides it)
        k = ByHealth(k, in b); // Build 5 (W 7.3): its damaged model when hurt, its wreck when dead (CrowdVehicles.cs)
        if (k == _rifleKind && k >= 0) k = b.Officer && _officerKind >= 0 ? _officerKind : b.Role < _roleKind.Length && _roleKind[b.Role] >= 0 ? _roleKind[b.Role] : k; // v0.1.2 (humans W5): his own body
        if (k == _labourer && _hangarKind >= 0 && Hangs(in s, in b)) k = _hangarKind; // v0.3.10 (v0310-art-crew): the hangar's things on (CrowdCrews.cs)
        if (!s.Fresh && s.Kind != ushort.MaxValue && s.Kind != k && _kinds[s.Kind].Clips.Length != _kinds[k].Clips.Length) { s.Clip = s.OldClip = 0; s.Mix0 = s.Mix1 = 0; s.BetweenLeft = 0; s.BetweenNext = 0; s.ThrownClip = 255; s.UpLeft = 0; s.LifeLeft = 0; } // a new body: his clips start again
        var kind = _kinds[k]; var fresh = s.Fresh; s.Fresh = false; s.Kind = (ushort)k; s.Health = b.Health; s.Look = (byte)Math.Min(b.Look, kind.Looks.Length - 1); s.Load = b.Load; s.Job = b.Job; /* v0.3.2 (v032-field) */ s.High = Math.Abs(b.Lift) > 1; var dead = b.Act == Act.Dead; var human = info.Side == Side.Humans;
        if (fresh)
        {
            s.Own = Hash(s.Born, 1); s.Size = human ? 0.97f + 0.06f * Hash(s.Born, 2) : 0.92f + 0.16f * Hash(s.Born, 2) * (info.Radius < 2 ? 1 : 0.5f); s.Mud = human ? 0.25f + 0.5f * Hash(s.Born, 3) : 0.35f + 0.65f * Hash(s.Born, 3); s.X1 = b.X + s.Aside.X; s.Z1 = b.Z + s.Aside.Y; s.DeadFor = 0;
        }
        // Item 9 (looks only): an idle soldier is never a statue. He takes a pose from the mix for where he stands and looks off his post, changing every
        // few seconds, never with a squad mate on the same tick; the officer sweeps with binoculars. Gun crews, workers and drivers keep their own clips.
        var pose = -1; s.Rank = b.Rank; s.Role = b.Role; s.Charge = b.Charge; s.Glasses = false; s.Team = b.Role == RoleEngineer && b.Slot != 5; // a squad's own engineer stands in place 5; a team of Engineers is places 0..3
        // Build 5 (item 2): out of cover (Where 0) a man shows the ONE pose the rules gave him (BodyView.Pose) until his next order: standing, kneeling or prone, idle or aiming.
        // The picture decides no pose for him: no idle pose mix and no random duck. In cover (a trench, a bank, a bunker) and at buildings the mix stays as it was.
        var kept = human && b.Where == 0 && b.Within < 0 && !b.Asleep && kind.Poses is not null && b.Role is not (RoleCrew or RoleHand or RoleDriver) && b.Act is Act.Idle or Act.Aim or Act.Fire or Act.Reload or Act.TakeCover;
        if (kept)
        {
            var pick = b.Act == Act.Idle ? IdleLooks.Pick(_idles, _idles.Row(0, null, null), s.Born, b.Slot, _c.Sim.Tick, s.Scout) : default; s.Drift = b.Act == Act.Idle ? fresh ? pick.Yaw : s.Drift + (pick.Yaw - s.Drift) * 0.06f : s.Drift * 0.8f; // only where he looks; the officer's binoculars when he stands
            pose = b.Pose switch { BodyPose.Prone => (int)IdlePose.Prone, BodyPose.Crouch => b.Act == Act.Idle ? (int)IdlePose.Crouch : (int)IdlePose.KneelAim, _ => b.Act == Act.Idle ? (int)(pick.Glasses ? IdlePose.Aim : IdlePose.Idle) : b.Act == Act.TakeCover ? (int)IdlePose.Aim : -1 };
            s.Glasses = b.Pose == BodyPose.Stand && b.Act == Act.Idle && pick.Glasses;
        }
        else if (human && b.Act == Act.Idle && !b.Asleep && kind.Poses is not null && b.Role is not (RoleCrew or RoleHand or RoleDriver))
        {
            var row = b.Where == 5 && b.By >= 0 && _rowOf is { } rows && b.By < rows.Length ? rows[b.By] : _idles.Row(b.Where, null, null);
            var pick = IdleLooks.Pick(_idles, row, s.Born, b.Slot, _c.Sim.Tick, s.Scout); pose = (int)pick.Pose; s.Glasses = pick.Glasses; var (off, soon) = LooksAfter(b, pick); s.Drift = fresh ? pick.Yaw : s.Drift + (off - s.Drift) * soon; /* v0.3.10 (v0310-picture): after an aircraft that flies by (CrowdAboard.cs) */
        }
        else s.Drift *= 0.8f;
        // Where it stands.
        s.X0 = s.X1; s.Z0 = s.Z1; s.Y0 = s.Y1; s.Yaw0 = s.Yaw1; s.Up0 = s.Up1; s.X1 = b.X + s.Aside.X; s.Z1 = b.Z + s.Aside.Y;
        // The rules may turn a bug faster than its weight allows: the picture's body follows, the heavier the slower.
        var want = human && b.Act is Act.Aim or Act.Fire or Act.Reload ? b.AimYaw : b.Yaw; if (human || fresh || s.Carrier >= 0) s.Yaw1 = want + (human ? s.Drift : 0); else if (!dead) { var gap = MathF.IEEERemainder(want - s.Yaw1, MathF.Tau); var most = Wheel(info.Radius, MathF.Abs(gap)); s.Yaw1 += Math.Clamp(gap * 0.35f, -most, most); }
        if (_pieceOf[k] >= 0) Aim(ref s, in b, fresh); // Build 4: the Ox's turret and gun (CrowdPieces.cs)
        float dx = (float)(s.X1 - s.X0), dz = (float)(s.Z1 - s.Z0), gone = MathF.Sqrt(dx * dx + dz * dz); if (gone > Math.Max(3, b.Velocity.Length() * Dt * 4)) { s.X0 = s.X1; s.Z0 = s.Z1; gone = 0; fresh = true; s.Drawn = false; } // put somewhere else, not walked there
        if (!human && !dead && s.Shown && (b.Act == Act.Brace && s.Act != Act.Brace || b.Act == Act.Skid || b.Act == Act.Stumble && s.Act != Act.Stumble)) { var n = Interlocked.Increment(ref _chargeKickCount) - 1; if (n < _chargeKicks.Length) _chargeKicks[n] = new ChargeKick(b.X, b.Z, b.Yaw, info.Radius, (byte)(b.Act == Act.Brace ? 0 : b.Act == Act.Skid ? 1 : 2), b.Velocity.Length()); } // v0.3.1 (v031-melee): the charge's dust
        s.SimKind = b.Kind; s.Tip0 = fresh ? b.Tip : s.Tip1; s.Tip1 = float.IsFinite(b.Tip) ? b.Tip : 0; // v0.3.1 (v031-melee): rolled by a charge
        if (!dead && s.Ride > 0 && kind.RidePoints.Length > 0) Ride(ref s, in b, kind, fresh); // v0.1.2 (vehiclelook): on its springs (CrowdRiding.cs)
        else if (!dead || gone > 0.001f || fresh || s.DeadFor < 0.2f || b.Lift != s.LastLift || Stirred(b.X, b.Z, info.Radius)) Stand(ref s, b, info, dead, human, fresh);
        if (fresh) { s.Y0 = s.Y1; s.Yaw0 = s.Yaw1; s.Up0 = s.Up1; }
        var turned = MathF.IEEERemainder(s.Yaw1 - s.Yaw0, MathF.Tau); s.Yaw0 = s.Yaw1 - turned; dx = (float)(s.X1 - s.X0); dz = (float)(s.Z1 - s.Z0);
        if (dead) s.DeadFor += Dt;
        if (dead) Flies(ref s, in b, info, human, k); else { s.Aloft = s.Thrown = false; s.Spin0 = s.Spin1 = s.Moved = 0; s.ThrownClip = 255; s.Extra = 0; s.Landings = 0; s.TornBy = 0; }
        s.Vel = b.Velocity; s.Rise = (b.Lift - s.LastLift) / Dt; s.LiftNow = b.Lift; // v0.3.1 (v031-melee): a live ragdoll's start
        s.LastLift = b.Lift; s.InRoom = b.Where == 6 && b.Within >= 0; s.RoomOf = b.Within; s.RoomLift = b.Lift; // v0.1.2 (cutaway W3)
        s.Lost = (ushort)((_goreLevel == 0 ? human ? b.PartsLost & 1 : dead ? 0 : b.PartsLost : b.PartsLost) /* v0.3.1 (v031-melee, plan 07 B.5): at gore Off a man's limbs and halves are drawn on, living or dead; his snapped weapon (bit 0) stays gone, it isn't gore */ | (dead && !human ? Broken(_goreLevel, s.Torn, Shreds(s.Born, kind.PartNames.Length), Shed(s.Born, info, s.TornBy), s.Extra, _plates[k]) : 0)); // the men's torn pieces are the gore part's
        if (human) s.Lost = Halves(k, s.Lost); // v0.1.2 (kills W3): torn in two, his legs go with the lower half (CrowdKills.cs)
        var grown = b.Grow / 255f; var growing = dead ? (byte)0 : b.GrowPart; s.Grown = fresh || growing != s.GrowPart || growing == 0 ? grown : s.Grown + (grown - s.Grown) * 0.06f; s.GrowPart = growing; // v0.3.1 (v031-medbug): a part growing back, eased between the gobs that grow it
        if (s.GrowPart is > 0 and <= 16) s.Lost &= (ushort)~(1 << (s.GrowPart - 1)); // drawn while it grows, scaled in from its root (crowd_common.glsl crowdGrow), never popped on
        s.Stowed = StowedFor(kind, b.Act);
        var crewing = human && !dead && s.Carrier >= 0 && Inside(s.Carrier); if (crewing && kind.RifleBit is >= 0 and < 16) s.Stowed |= (ushort)(1 << kind.RifleBit); // v0.1.6 (crews): the Ox's gunner works its rail gun, his rifle slung
        // Build 4 (item 5): a launcher who just fired (or whom the player drives with the tube raised) holds the tube on his shoulder and his rifle is stowed; else it is slung.
        // Review: the rules give him back his rifle before TubeHold is out (its reload is shown for 3 s): a Fire that began after his rocket is his rifle's, so the tube is slung
        // then and stays slung (it jolted on his shoulder for every rifle burst). His rocket's own Fire starts with the rocket (ActTime 0, BattleSim.Men.cs); the driven man fires only the tube while it is up.
        if (human && b.Role == RoleLauncher && b.Id != _tubeId && b.Act == Act.Fire && _tickTime - s.RocketAt > b.ActTime + RocketSlack) s.RocketAt = double.NegativeInfinity;
        s.TubeUp = human && !dead && b.Role == RoleLauncher && b.Act != Act.Dig && (_tickTime - s.RocketAt < TubeHold || b.Id == _tubeId);
        if (s.TubeUp && kind.RifleBit is >= 0 and < 16) s.Stowed |= (ushort)(1 << kind.RifleBit);

        if (kind.Stems) { s.Stem = b.Legs; s.Rods = b.Rockets; }
        if (dead && (s.DeadFor <= Dt * 1.5f || s.DropFor != s.Lost)) { s.DropFor = s.Lost; s.Drop = Fallen(kind, s.ThrownClip != 255 ? s.ThrownClip : kind.Acts[(int)Act.Dead] is { Length: > 0 } ways ? ways[Way(kind, s, Act.Dead, ways.Length)].Clip : -1, s.Lost, info.Height) * s.Size; }

        s.Sag0 = s.Sag1; if (!dead && s.Lost != 0 || s.Sag1 != default) s.Sag1 += ((dead ? default : Sag(kind, s.Lost) * s.Size) - s.Sag1) * _sagEase; if (s.Sag1.LengthSquared() < 1e-7f) s.Sag1 = default;
        // What it plays. Walks run on the ground covered, not the clock, so planted feet stay planted.
        var pace = gone * (dx * MathF.Sin(s.Yaw1) + dz * MathF.Cos(s.Yaw1) < -0.3f * gone ? -1 : 1) / Dt; s.Pace = fresh ? pace : s.Pace + (pace - s.Pace) * _paceEase;
        // One who stands at the parapet without a target ducks now and then, or fills his magazine: no two men do it together.
        var act = b.Act; // v0.1.6 (fp): fired from the shoulder he plays his tube's fire (the clip's jolt), then holds the aim
        if (crewing) act = Act.AtPost; // v0.1.6 (crews): at the Ox's rail gun; what he plays there is chosen below (kneeling at its grips), never the rifleman's random duck
        if (human && !kept && !s.TubeUp && act == Act.Aim && b.ActTime > 0.9f) { var turn = Hash(s.Born * 31 + (int)((_c.Sim.Tick + s.Born * 17) / 47), 13); if (turn < 0.26f) act = Act.TakeCover; else if (turn < 0.36f) act = Act.Reload; }
        var plays = kind.Acts[(int)act]; CrowdKind.Play play;
        if (pose >= 0) play = kind.Poses![pose];
        else if (dead && s.ThrownClip != 255) play = new CrowdKind.Play(s.ThrownClip, 0, true); // Build 4: thrown by a blast, he plays the baked fall that matches the way he flew
        else if (plays.Length == 0) play = kind.Acts[(int)Act.Idle][0] with { Speed = 0, Hold = true }; else play = plays[plays.Length == 1 ? 0 : act == Act.Carry && human ? (OnShoulder(b.Load.Item) ? 1 : 0) : Way(kind, s, act, plays.Length)]; // v0.1.2 (economy W1): "Carry" a box at the chest, "Carry2" a sack on the shoulder
        if (!dead && pose < 0 && HeldView.Hands.On && b.Id == HeldView.Hands.Body && HeldView.Hands.Slide > 0 && _slideClip[s.Kind] >= 0) play = new CrowdKind.Play((byte)_slideClip[s.Kind], 0, true); // Build 5 (gaps): he slides, feet first
        // v0.1.2 (B11, looks only): a crouched man walks crouched (Walk is the upright walk); kneeling or prone he fires and reloads in his stance;
        // when the rules change his stance he plays the move between once (stand to kneel, kneel to stand, down to prone, up from prone).
        var between = false;
        if (human && !dead)
        {
            if (pose < 0 && act == Act.Walk && b.Pose == BodyPose.Crouch && kind.CrouchWalk is { } crouched) play = crouched;
            if (pose < 0 && act == Act.Carry && !fresh && MathF.Abs(s.Pace) < 0.05f && (OnShoulder(b.Load.Item) ? kind.CarryIdleSack : kind.CarryIdle) is { } holding) play = holding; // v0.1.2 (economy clips): stopped with his load, he stands holding it (a walk held still froze mid-step)
            if (pose < 0 && act == Act.CrateCarry && !fresh && MathF.Abs(s.Pace) < 0.05f && kind.CrateCarryIdle is { } holdingCrate) play = holdingCrate; // v0.1.2 (Wave 2 join): a crate team stopped stands holding it
            if (b.Carrier >= 0 && act is Act.Aim or Act.Fire && (act == Act.Aim ? kind.RideAim : kind.RideFire) is { } seated) { play = seated; pose = -1; } // v0.1.2 (Wave 4 join): aiming and firing from a transport's bench (armour)
            if (b.Carrier >= 0 && act is Act.Lay or Act.Pull && kind.SeatLay is { } laying) { play = laying; pose = -1; } // v0.1.6 (crews): the howitzer tank's layer lays and fires it from his seat at the sight
            if (act == Act.Wounded && (b.PartsLost & 0x1E) != 0 && ((b.PartsLost & 0x6) != 0 ? kind.WoundedArm : kind.WoundedLeg) is { } torn) { play = torn; pose = -1; } // v0.3.1 (v031-melee, plan 07 D.3): lying with a limb torn off, he clutches the stump
            if ((b.PartsLost & 1) != 0 && b.Role != RoleHand && act is Act.Idle or Act.Aim or Act.TakeCover && kind.UnarmedIdle is { } bare) { play = bare; pose = -1; s.Glasses = false; } // his weapon snapped: empty hands
            else if ((b.PartsLost & 1) != 0 && b.Role != RoleHand && act is Act.Walk or Act.Run && kind.UnarmedRun is { } running) { play = running; pose = -1; }
            if (act == Act.Idle && b.Job == (byte)BodyJob.Boarding && b.Pose == BodyPose.Stand && kind.BoardWait is { } waiting) { play = waiting; pose = -1; s.Glasses = false; } // v0.1.2 (Wave 3 join): waiting his turn at the tailgate
            if (kept && act is Act.Fire or Act.Reload && b.Pose is BodyPose.Crouch or BodyPose.Prone && (b.Pose == BodyPose.Crouch ? act == Act.Fire ? kind.KneelFire : kind.KneelReload : act == Act.Fire ? kind.ProneFire : kind.ProneReload) is { } low) { play = low; pose = -1; }
            if (Motion(kind, ref s, in b, act, pose, fresh, dx, dz, turned, ref play)) pose = -1; // v0.3.9 (v039-motions): steps back and aside, turns, the limp, low throws
            if (kept && !fresh && b.Act == Act.TakeCover && b.Pose == BodyPose.Prone && (BodyPose)s.PoseWas == BodyPose.Stand && !s.TubeUp && kind.Moves is { Dive: >= 0 and var dive }) { s.BetweenClip = (byte)dive; s.BetweenLeft = kind.Clips[dive].Length; s.BetweenNext = 0; } // v0.3.9 (v039-motions): he hits the dirt
            else if (kept && !fresh && b.Pose != (BodyPose)s.PoseWas && IdleTable.Between((BodyPose)s.PoseWas, b.Pose) is var way and >= 0 && kind.Between[way] >= 0)
            {   // review: stand to prone goes down through the kneel, prone to stand up through it (two moves, not a jump)
                s.BetweenClip = (byte)kind.Between[way]; s.BetweenLeft = kind.Clips[kind.Between[way]].Length;
                s.BetweenNext = IdleTable.Then((BodyPose)s.PoseWas, b.Pose) is var then and >= 0 && kind.Between[then] >= 0 ? (byte)(kind.Between[then] + 1) : (byte)0;
            }
            if (!kept) { s.BetweenLeft = 0; s.BetweenNext = 0; }
            if (s.BetweenLeft <= 0 && s.BetweenNext > 0) { s.BetweenClip = (byte)(s.BetweenNext - 1); s.BetweenNext = 0; s.BetweenLeft = s.BetweenClip < kind.Clips.Length ? kind.Clips[s.BetweenClip].Length : 0; }
            if (s.BetweenLeft > 0 && s.BetweenClip < kind.Clips.Length) { play = new CrowdKind.Play(s.BetweenClip, 0, true); pose = -1; between = true; s.BetweenLeft -= Dt; } else s.BetweenLeft = 0;
        }
        // v0.1.6 (crews): the Ox's rail gunner kneels on the back deck with his hands on its grips (they stand 0.74 m over the deck, in front of him): the kneeling aim with the
        // rifle put away, its kick while the gun fires and the kneeling reload while it is reloaded.
        if (crewing && kind.Poses is { } kneels && (b.Act == Act.Fire ? kind.KneelFire : b.Act == Act.Reload ? kind.KneelReload : null) is var working)
        {
            if (working is { } w) { play = w; pose = -1; } else { play = kneels[(int)IdlePose.KneelAim]; pose = (int)IdlePose.KneelAim; }
        }
        s.PoseWas = (byte)b.Pose;
        // v0.1.2 (humans W5): a man a heavy blow knocked down gets up when the rules stand him up (Mixamo's get-ups, the rifle slung meanwhile; the rules hold him knock.getUp s,
        // the clips' length), instead of popping up. Not a man left lying wounded.
        if (human && !dead && b.Move == 0 && b.Act == Act.Idle && s.MoveWas >= KillClips.KnockBase && kind.Source.Extra.TryGetValue(UpFaceDown(in s) /* v0.3.7 (F26): as his ragdoll lies */ ? "up_from_stomach" : "up_from_back", out var up)) { s.UpClip = (byte)up; s.UpLeft = kind.Clips[up].Length; }
        if (s.UpLeft > 0 && human && !dead && b.Move == 0 && s.UpClip < kind.Clips.Length) { play = new CrowdKind.Play(s.UpClip, 0, true); pose = -1; between = true; s.UpLeft -= Dt; if (kind.RifleBit is >= 0 and < 16) s.Stowed |= (ushort)(1 << kind.RifleBit); } else s.UpLeft = 0;
        if (Life(kind, ref s, in b, human && !dead && !fresh && !between, pose, ref play)) { pose = -1; between = true; } // v0.3.9 (v039-signs): he shifts about, checks his rifle
        var killing = KillPlay(ref s, in b, k, dead, ref play); if (killing) { pose = -1; between = false; } // v0.1.2 (kills W3): a kill move's or a knock's clip (CrowdKills.cs)
        var spin = Math.Abs(turned) / Dt * info.Radius * 0.6f;
        if (play.Speed > 0 && (human && !dead ? MathF.Max(s.Foot, Math.Abs(s.Pace)) /* v0.3.9 (v039-motions): going sideways his signed pace passes through 0 */ : Math.Abs(s.Pace)) + spin < (s.Speed > 0 ? 0.10f : 0.22f)) { play = human && b.Pose == BodyPose.Crouch && kind.Poses is { } still ? still[(int)IdlePose.Crouch] : kind.Acts[(int)Act.Idle][0]; if (play.Speed > 0) play = play with { Speed = 0 }; }
        if (s.TubeUp) // v0.1.6 (fp): the tube on his shoulder, carried and fired: each clip's tube twin; a move with none (a throw, a knock, a get-up) and the tube is slung, the rifle out
        {
            var tube = play.Clip < _tubeOf[k].Length ? _tubeOf[k][play.Clip] : -1;
            if (tube >= 0) play = play with { Clip = (byte)tube };
            else { s.TubeUp = false; s.RocketAt = double.NegativeInfinity; s.Stowed = (ushort)(StowedFor(kind, b.Act) | (s.UpLeft > 0 && kind.RifleBit is >= 0 and < 16 ? 1 << kind.RifleBit : 0)); } // review: slung, it stays slung till his next rocket (no shoulder, back, shoulder)
        }
        ref readonly var clip = ref kind.Clips[play.Clip]; var length = Math.Max(clip.Length, 1e-3f); s.T0 = s.T1; s.Old0 = s.Old1; s.Mix0 = s.Mix1;
        var again = !killing && !between && pose < 0 && play.Speed <= 0 && !clip.Loops && b.Act == s.Act && b.ActTime < s.ActTime - 0.5f * OneTick;
        if (fresh || play.Clip != s.Clip || again)
        {
            var wasWalk = s.Speed > 0; var wasLength = fresh ? 1 : Math.Max(kind.Clips[s.Clip].Length, 1e-3f); s.OldClip = s.Clip; s.Old0 = s.T0; s.Mix0 = fresh ? 0 : 1;
            s.T0 = killing ? s.MoveT : between ? 0 : pose >= 0 ? pose == (int)IdlePose.Crouch ? (0.2f + 0.3f * Hash(s.Born, 17)) * length : clip.Loops ? Hash(s.Born, 5) * length : 0 : play.Speed > 0 ? wasWalk && !fresh ? (s.T0 / wasLength - MathF.Floor(s.T0 / wasLength)) * length : Hash(s.Born, 5) * length : clip.Loops && b.Act is not (Act.TurnWinch or Act.PinPlank) /* v0.3.10 (v0310-clips): these keep the rules' time from their start, so a crank, a blow's spark or its sound can too */ ? Hash(s.Born, 5) * length : Math.Max(0, b.ActTime - Dt); s.Clip = play.Clip; s.Hold = play.Hold;
        }
        s.Speed = play.Speed; s.Old1 = s.Old0 + Dt * 0.6f; s.Mix1 = Math.Max(0, s.Mix0 - Dt / Math.Min(0.45f, 0.10f + 0.06f * info.Height));
        if (killing) { s.T1 = MathF.Min(s.MoveT, length); s.T0 = MathF.Min(s.T0, s.T1); }
        else if (play.Speed > 0) { var astern = human && play.Clip < kind.Astern.Length && kind.Astern[play.Clip]; /* v0.3.9 (v039-motions): a step back or aside plays forwards */ var rate = (astern ? s.Foot : Math.Abs(s.Pace) + spin) / (play.Speed * s.Size); s.T1 = s.T0 + Math.Min(rate, 2.4f) * Dt * (astern ? 1 : MathF.Sign(pace == 0 ? 1 : pace)); if (Math.Abs(s.T0) > 8 * length) { var whole = MathF.Floor(s.T0 / length) * length; s.T0 -= whole; s.T1 -= whole; } }
        else if (pose >= 0) { s.T1 = pose == (int)IdlePose.Crouch && s.Hold ? s.T0 : s.T0 + Dt; /* review (B11): the crouch idle breathes; only a held crouch (the old walk held still) is frozen */ if (s.Hold) { s.T0 = MathF.Min(s.T0, length); s.T1 = MathF.Min(s.T1, length); } else if (s.T0 > 8 * length) { var whole = MathF.Floor(s.T0 / length) * length; s.T0 -= whole; s.T1 -= whole; } }
        else if (between) s.T1 = MathF.Min(s.T0 + Dt, length);
        else if (clip.Loops) { s.T1 = s.T0 + (s.TurnsNow ? MathF.Min(3 * Dt, MathF.Abs(turned) / TurnClip * length) /* v0.3.9 (v039-motions): his feet go round with him */ : Dt); if (s.T0 > 8 * length) { var whole = MathF.Floor(s.T0 / length) * length; s.T0 -= whole; s.T1 -= whole; } }
        else s.T1 = plays.Length == 0 ? 0 : Math.Max(b.ActTime * (b.Act == Act.PopUp ? RiseFast : 1) /* v0.3.9 (v039-signs): up from his cover in the rules' moment, not at the drill's pace */, s.T0);
        if (b.Act == Act.Dig && _digClip[k] == play.Clip && s.Shown && s.T1 > s.T0) Stroke(ref s, length);
        s.Act = b.Act; s.ActTime = b.ActTime;
    }

    /// <summary>Build 4 (critic 3.5): what a body has put away now: what its kind always has (the worker's rifle place), and the rifle while he digs (the shovel is in his hands).
    /// Never a wound: it is kept apart from Lost, which is what Sag, Shreds and Fallen read.</summary>
    public static ushort StowedFor(CrowdKind kind, Act act) => (ushort)(kind.StowedAlways | (act is Act.Dig or Act.Work or Act.Lift or Act.Carry or Act.Wounded or Act.DragMan or Act.Dragged or Act.BearFront or Act.BearBack or Act.OnStretcher or Act.CallMedic or Act.Tend or Act.Bandage or Act.Compress /* v0.3.9 (v039-medics) */ or Act.Vault /* (v039-motions): a hand on the bank */ or Act.Emerge or Act.CrateLift or Act.CrateCarry or Act.CrateLower or Act.SetDown or Act.Drag or Act.Board or Act.Loot or Act.Lay or Act.Load or Act.Ears or Act.Pull or Act.Swab or Act.Spot or Act.AtPost or (>= Act.Pilot and <= Act.StretcherHeld) /* v0.3.10 (v0310-clips): air and ground crews, ropes, a stretcher at the ramp */ && kind.RifleBit is >= 0 and < 16 ? 1 << kind.RifleBit : 0)); // v0.1.2 (B11): his hands are busy in those Mixamo moves (treating, lifting, carrying, lying hurt, climbing out)

    /// <summary>A digger whose stroke passed the drive or the throw this tick, near enough to the camera: a stroke for the dirt puffs, where his blade is then (work.json).</summary>
    private void Stroke(ref Slot s, float length)
    {
        var at = new Vector3((float)(s.X1 - _c.OriginX), s.Y1, (float)(s.Z1 - _c.OriginZ)); if (Vector3.DistanceSquared(at, _eye) > _work.PuffFar * _work.PuffFar) return; var loop = MathF.Max(0.1f, _work.Loop);
        static bool Passed(float t0, float t1, float key, float len) => MathF.Floor((t1 - key) / len) > MathF.Floor((t0 - key) / len);
        var turn = Facing(s.Yaw1);
        for (var throwing = 0; throwing < 2; throwing++)
        {
            if (!Passed(s.T0, s.T1, (throwing == 1 ? _work.Throw : _work.Drive) / loop * length, length)) continue;
            // In his own frame (+X ahead, -Z his left): the blade comes up ahead and to his left and the earth flies on that way; at the drive it is in the ground before his feet.
            var blade = Vector3.Transform((throwing == 1 ? new Vector3(1.05f, 0.65f, -0.45f) : new Vector3(0.45f, 0, 0.1f)) * s.Size, turn); /* the folding tool's blade (make_clips.py DIG) */ var way = Vector3.Normalize(Vector3.Transform(throwing == 1 ? new Vector3(0.35f, 0.75f, -0.75f) : new Vector3(0.2f, 1, 0), turn));
            var n = Interlocked.Increment(ref _strokeCount) - 1; if (n < _strokes.Length) _strokes[n] = new DigStroke(s.X1 + blade.X, s.Z1 + blade.Z, blade.Y, way, throwing == 1);
        }
    }

    /// <summary>Whether the ground under a still body changed this tick.</summary>
    private bool Stirred(double x, double z, float radius) { for (var i = 0; i < _stirredCount; i++) { ref var g = ref _stirred[i]; double dx = x - g.X, dz = z - g.Z, r = g.R + radius; if (dx * dx + dz * dz < r * r) return true; } return false; }

    /// <summary>v0.3.10 (v0310-picture): an airstrip's or hangar's planks over the ground there: what stands on them is not up to its ankles in them.</summary>
    private static float Floor(in BodyView b) => Dirtside.Ground.StripGround.Over(b.X, b.Z);

    /// <summary>The ground with those planks on it: what the fallen lie on.</summary>
    private float Under(double x, double z) => _c.Sim.Ground(x, z) + Dirtside.Ground.StripGround.Over(x, z);

    /// <summary>Asking for the ground's height is the dearest thing in a tick. A small body asks three times every other tick (every fourth when
    /// nothing shows it) and walks on along that slope in between; a large one asks five times a tick.</summary>
    private void Stand(ref Slot s, in BodyView b, KindInfo info, bool dead, bool human, bool fresh)
    {
        s.Flies = b.Where == 7 && !dead ? b.Within : 0; if (s.Flies != 0) { Aboard(ref s, b); return; } // v0.3.10 (v0310-picture): aboard an aircraft (CrowdAboard.cs)
        var sim = _c.Sim; var small = info.Radius <= 1; var soft = b.Act == Act.OnStretcher ? 0 /* v0.3.9 (v039-medics): the stretcher is held level */ : human && !dead && b.Act is not (Act.Crawl or Act.Wounded or Act.Dragged or Act.CallMedic) ? 0.12f : 0.9f; float y; var up = s.Up1; Vector2 slope;
        if (small)
        {
            if (!fresh && !dead && !_c.Due(sim.Tick + b.Id, s.Shown ? 2 : 4)) y = /* v0.3.3 (v033-perf 4a): asked again on time over a 2x/4x batch too */ s.Ground + s.Slope.X * (float)(b.X - s.AskedX) + s.Slope.Y * (float)(b.Z - s.AskedZ);
            else { const float reach = 0.5f; y = sim.Ground(b.X, b.Z); s.Ground = y + Floor(b); s.AskedX = b.X; s.AskedZ = b.Z; s.Slope = new Vector2(sim.Ground(b.X + reach, b.Z) - y, sim.Ground(b.X, b.Z + reach) - y) / reach; y = s.Ground; }
            slope = s.Slope;
        }
        else
        {
            var reach = info.Radius * 0.7f; y = sim.Ground(b.X, b.Z); float e = sim.Ground(b.X + reach, b.Z), w = sim.Ground(b.X - reach, b.Z), n = sim.Ground(b.X, b.Z - reach), o = sim.Ground(b.X, b.Z + reach);
            slope = new Vector2(e - w, o - n) / (2 * reach); y = MathF.Min(y + 0.15f * reach, (e + w + n + o) * 0.2f + y * 0.2f) + Floor(b); if (!fresh) y = s.Ground + (y - s.Ground) * (1 - MathF.Exp(-Dt / (0.06f * info.Radius))); s.Ground = y;
        }
        slope *= soft; if (slope.Length() > 1.2f) slope *= 1.2f / slope.Length();
        var target = Vector3.Normalize(new Vector3(-slope.X, 1, -slope.Y)); up = fresh ? target : Vector3.Normalize(Vector3.Lerp(up, target, 1 - MathF.Exp(-Dt / (0.07f + 0.13f * info.Radius))));
        if (!human && small && b.Carrier < 0)
        {
            // Over the dead and over big backs, not through them. The dead lie where they fell.
            var over = dead ? s.Climb * 0.6f : _heaps.At(s.X1, s.Z1); if (fresh) s.Climb = over; else s.Climb += Math.Clamp((over - s.Climb) * 0.30f, -0.30f, 0.22f);
            if (s.Climb > 0.02f && !dead && s.Shown) { const float a = 0.6f; float ex = _heaps.At(s.X1 + a, s.Z1) - _heaps.At(s.X1 - a, s.Z1), ez = _heaps.At(s.X1, s.Z1 + a) - _heaps.At(s.X1, s.Z1 - a); var lean = new Vector3(-Math.Clamp(ex / (2 * a), -0.7f, 0.7f), 1, -Math.Clamp(ez / (2 * a), -0.7f, 0.7f)); up = Vector3.Normalize(Vector3.Lerp(up, Vector3.Normalize(lean), 0.25f)); }
            y += s.Climb;
        }
        if (b.Where == 6 && Dirtside.Places.CutAway.Room(b.Within, b.Lift, out var floorY, out _)) { y = floorY; up = Vector3.UnitY; } // v0.1.2 (cutaway W3): in a room, on its floor (the building's foot + Lift)
        s.Up1 = up; s.Y1 = y + b.Lift - (human ? 0.02f : 0.015f);
        if (b.Act == Act.Emerge && _kinds[s.Kind].Source.Acts.ContainsKey("Emerge") is false) s.Y1 -= info.Height * 1.1f * Math.Max(0, 1 - b.ActTime / 1.2f); // no clip for it: it simply rises out of the ground
    }

    /// <summary>x how far down, y and z the lean forward and to the right: one leg gone it limps over that corner, with three gone it drags its belly.</summary>
    private static Vector3 Sag(CrowdKind kind, ushort lost)
    {
        var gone = 0; var lean = Vector2.Zero; var limbs = lost; var legs = 0;
        for (var p = 0; p < kind.PartNames.Length; p++)
        {
            var leg = kind.PartNames[p].StartsWith("leg", StringComparison.Ordinal); if (leg || kind.PartNames[p].StartsWith("arm", StringComparison.Ordinal) || kind.PartNames[p] == "head") limbs |= (ushort)(1 << p); if (!leg) continue;
            legs++; if ((lost >> p & 1) == 0) continue; gone++; if (kind.PartJoint[p] >= 0) { var at = kind.JointAt[kind.PartJoint[p]]; lean += new Vector2(at.X > kind.JointAt[0].X ? 1 : -1, at.Z > 0 ? 1 : -1); }
        }
        if (gone == 0) return default; ReadOnlySpan<float> down = [0, 0.10f, 0.38f, 0.85f, 1]; ReadOnlySpan<float> tip = [0, 0.11f, 0.12f, 0.10f, 0]; var n = Math.Min(4, gone * 4 / Math.Max(1, legs));
        return new Vector3(down[n] * Rest(kind, kind.Acts[(int)Act.Idle][0].Clip, limbs), lean.X * tip[n], lean.Y * tip[n]);
    }

    /// <summary>How far the dead come down: until the trunk lies, not until a claw's tip touches. Stiff limbs may go into grass and earth by a third of the body's height.</summary>
    private static float Fallen(CrowdKind kind, int clip, ushort lost, float height)
    {
        var limbs = lost; for (var p = 0; p < kind.PartNames.Length; p++) if (kind.PartNames[p].StartsWith("leg", StringComparison.Ordinal) || kind.PartNames[p].StartsWith("arm", StringComparison.Ordinal) || kind.PartNames[p] == "head") limbs |= (ushort)(1 << p);
        var all = Rest(kind, clip, lost); return limbs == lost ? all : MathF.Max(all, MathF.Min(Rest(kind, clip, limbs), all + height * 0.33f));
    }

    /// <summary>The lowest point of what is left of a body at the end of its death clip: it comes down onto that, so one without its plates doesn't hang in the air.</summary>
    private static float Rest(CrowdKind kind, int clip, ushort lost)
    {
        if (clip < 0) return 0; var frame = kind.Clips[clip].First + kind.Clips[clip].Frames - 1; var low = float.MaxValue;
        foreach (ref readonly var p in kind.Lods[^1].Points.AsSpan()) if (!LostPoint(p.Part, lost)) low = MathF.Min(low, kind.At(frame, (int)(p.Joints & 255), p.Position).Y);
        return low == float.MaxValue ? 0 : Math.Clamp(low + 0.03f, -0.15f, 6);
    }

    /// <summary>A body torn to pieces keeps its trunk and a limb or two; the gore part throws the rest about.</summary>
    public static int Shreds(int id, int parts) { var lost = 0; for (var p = 0; p < parts; p++) if (Hash(id, 20 + p) < 0.75f) lost |= 1 << p; return lost; }

    private static float Hash(int id, int what) => (Dice.Mix((ulong)(uint)id * 64 + (uint)what) >> 40) * (1f / 16777216f);

    // ---- Build 4 (item 6, gore-look): thrown bodies ----------------------------------------------------------------------

    /// <summary>A crowd kind of a bug (not a man, a vehicle, a load or a prop).</summary>
    private bool Bug(int slot) => _slots[slot].Kind < _heap && !_kinds[_slots[slot].Kind].Human;

    /// <summary>One tick of a dead body that the rules may be throwing (BattleSim.Thrown.cs: its height in the air is in Lift, its way in Velocity). In the air it tumbles
    /// about an axis across its flight; on the ground the tumble eases back to a whole turn, so it comes to rest in its death pose. A man thrown just as he died plays
    /// the baked fall for the way he flew against the way he faced. Arithmetic only: nothing is allocated.</summary>
    private void Flies(ref Slot s, in BodyView b, KindInfo info, bool human, int k)
    {
        var first = s.DeadFor < Dt * 1.5f; var air = b.Carrier < 0 && (b.Velocity != default || s.Aloft) && (first || MathF.Abs(b.Lift - s.LastLift) > 1e-4f);
        s.Spin0 = s.Spin1;
        if (air)
        {
            if (!s.Aloft)
            {
                // Takes off: mostly head over heels the way it flies, now and then backwards, with a little twist.
                var speed = b.Velocity.Length(); var h = speed > 1e-3f ? b.Velocity / speed : new Vector2(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw)); var way = new Vector3(h.X, 0, h.Y);
                var axis = Vector3.Cross(Vector3.UnitY, way); if (Hash(s.Born, 30 + s.Landings) < 0.3f) axis = -axis; s.SpinAxis = Vector3.Normalize(axis + way * (Hash(s.Born, 31) - 0.5f) * 0.6f);
                var r = Hash(s.Born, 32 + s.Landings); var hard = Math.Clamp(speed / 6f, 0.35f, 1f);
                s.SpinRate = hard * (human && info.Radius < 1 ? SpinManLeast + (SpinManMost - SpinManLeast) * r : Math.Clamp((SpinBugLeast + (SpinBugMost - SpinBugLeast) * r) * MathF.Sqrt(0.5f / MathF.Max(0.15f, info.Radius)), SpinBugLeast, SpinBugMost));
                if (!s.Thrown && s.DeadFor < 0.5f) { s.Thrown = true; var clip = ThrownWay(_thrownClip[k], h, b.Yaw, speed, Hash(s.Born, 33), b.Lift); if (clip >= 0) s.ThrownClip = (byte)clip; }
                s.AloftFor = 0;
            }
            else s.AloftFor += Dt;
            s.Aloft = true; s.Moved += Dt; s.Spin1 += s.SpinRate * Dt; if (s.Spin1 > MathF.Tau) { s.Spin0 -= MathF.Tau; s.Spin1 -= MathF.Tau; }
            return;
        }
        s.Aloft = false; if (b.Carrier < 0 && b.Velocity != default) s.Moved += Dt; // sliding
        if (s.Spin1 == 0) return;
        var whole = MathF.Round(s.Spin1 / MathF.Tau) * MathF.Tau; s.Spin1 = whole + (s.Spin1 - whole) * MathF.Exp(-Dt / SpinSettle);
        if (MathF.Abs(s.Spin1 - whole) < 0.01f) { s.Spin0 -= whole; s.Spin1 = 0; }
    }

    /// <summary>Which baked thrown fall a man plays (a clip of <paramref name="clips"/>, -1 none): slow, he skids; fast, now and then the spin; else back, forward,
    /// left or right by the way he flies (<paramref name="way"/>, flat, unit) against the way he faced (<paramref name="yaw"/>).</summary>
    /// v0.3.1 (v031-melee): <paramref name="lift"/>, how high he started: off a truck's bed (over a metre) he plays a fall off a truck going over; a charge's under-the-feet throw (0.5 m/s,
    /// the rules' own number) is stamped flat; a sideways throw of a charge's speed is flung aside.
    public static int ThrownWay(int[] clips, Vector2 way, float yaw, float speed, float roll, float lift = 0)
    {
        if (clips.Length < ThrownClips.Ways.Length) return -1;
        float ahead = way.X * MathF.Sin(yaw) + way.Y * MathF.Cos(yaw), right = -way.X * MathF.Cos(yaw) + way.Y * MathF.Sin(yaw);
        var pick = lift > 1.0f ? (ahead >= 0 ? speed > 4 ? 13 : 11 : speed > 4 ? 14 : 12) : speed is >= 0.45f and < 0.6f ? 10 : speed < SkidBelow ? 5 : MathF.Abs(right) > MathF.Abs(ahead) * 1.5f && speed is >= 5 and < 11 ? (speed > 8 ? right < 0 ? 8 : 9 : right < 0 ? 6 : 7) : speed > 7f && roll < 0.4f ? 4 : MathF.Abs(ahead) >= MathF.Abs(right) ? ahead < 0 ? 0 : 1 : right < 0 ? 2 : 3;
        if (clips[pick] >= 0) return clips[pick]; foreach (var c in clips) if (c >= 0) return c; return -1;
    }

    /// <summary>A thrown body came down hard (HappeningKind.Thrown): a bug sheds one more leg or arm in the picture, which the gore throws (only with gore on).</summary>
    private void Landed(ref Slot s, in Happening h)
    {
        s.Landings = (byte)Math.Min(255, s.Landings + 1);
        if (_goreLevel == 0 || h.Size < 0.25f || s.Kind >= _heap || _kinds[s.Kind].Human) return;
        var part = ThrownLimb(s.Born, s.Landings, (ushort)(s.Lost | s.Extra), _kinds[s.Kind].PartNames); if (part < 0) return;
        s.Extra |= (ushort)(1 << part); if (s.Live >= 0 && _shedCount < _shed.Length) _shed[_shedCount++] = new LostLimb(s.Id, part); // v0.3.2 (v032-ragdoll): a falling bug's comes off its ragdoll, handed to the gore from there (CrowdLive.Bugs.cs BugLosses)
    }

    /// <summary>The leg or arm a thrown bug loses on its n-th landing, or -1 when none is left. The same body and landing always give the same limb.</summary>
    public static int ThrownLimb(int id, int landing, ushort lost, string[] parts)
    {
        var n = Math.Min(parts.Length, 16); if (n == 0) return -1; var start = (int)(Hash(id, 50 + landing) * n);
        for (var j = 0; j < n; j++) { var p = (start + j) % n; if ((lost >> p & 1) == 0 && (parts[p].StartsWith("leg", StringComparison.Ordinal) || parts[p].StartsWith("arm", StringComparison.Ordinal))) return p; }
        return -1;
    }

    /// <summary>A body torn to pieces is taken away only at Full gore, where its flying carcass stands for it, and never while a carrier holds it (the remains ride
    /// the carrier, so nothing invisible is ever carried). At Off and Less it is drawn: whole at Off, as its trunk at Less.</summary>
    public static bool HidesTorn(bool torn, bool dead, bool carried, int goreLevel) => torn && dead && !carried && goreLevel >= 2;

    /// <summary>The parts of a dead bug the picture leaves out besides what the rules took: none with gore Off; a torn body's shreds, else the legs it shed, and
    /// what it lost landing.
    /// At Less a torn body keeps its shell plates (<paramref name="plates"/>, the gore throws only its limbs and head there), so its trunk has no holes.</summary>
    public static int Broken(int goreLevel, bool torn, int shreds, int shed, ushort extra, int plates = 0) => goreLevel == 0 ? 0 : (torn ? goreLevel == 1 ? shreds & ~plates : shreds : shed) | extra;

    /// <summary>Turns a body by <paramref name="angle"/> about <paramref name="axis"/> (world) round its middle (<paramref name="centre"/>, in its own frame).</summary>
    public static void Tumble(ref Vector3 at, ref Quaternion turn, Vector3 centre, Vector3 axis, float angle)
    {
        var middle = at + Vector3.Transform(centre, turn); turn = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(axis, angle) * turn); at = middle - Vector3.Transform(centre, turn);
    }

    /// <summary>The colour a man's clothes are (linear), for his torn-off limbs: the worker's own smock, else the army's coat. Null: not a man with paint.</summary>
    public Vector3? CoatOf(int simKind, int body)
    {
        var k = (uint)simKind < (uint)_kindOf.Length ? _kindOf[simKind] : -1; if (k < 0 || _kinds[k].Source.Coat is not { } coat) return null;
        if (coat.Own.W > 0) return new Vector3(coat.Own.X, coat.Own.Y, coat.Own.Z);
        var t = PaintSchemes.Table; var i = PaintSchemes.Of(Find(body) is >= 0 and var f ? _slots[f].Born : body) * 8 + 1; /* v0.3.1: by his first Id, as he is drawn */ return i < t.Length ? new Vector3(t[i].X, t[i].Y, t[i].Z) : null;
    }

    /// <summary>v0.1.2 (humans W5): the body file a man is drawn in now (soldier_officer, soldier_flame ...: his gore pieces are cut from it, &lt;name&gt;.gore.glb), or null when unknown.</summary>
    public string? GoreOf(int body)
    {
        var i = Find(body); if (i < 0) return null; var k = _slots[i].Kind; if (k == ushort.MaxValue || !_kinds[k].Human) return null;
        return CrowdKind.ViewOf(Path.GetFileNameWithoutExtension(_kinds[k].Source.Model.Path));
    }

    /// <summary>v0.3.11 (gore): every body a man can be drawn in and its breakable parts, as <see cref="GoreOf"/> will name them, so their gore pieces are read before the battle.</summary>
    public void GoreFiles(List<(string, IReadOnlyList<string>)> into) { foreach (var k in _kinds) if (k.Human && k.PartNames.Length > 0) into.Add((CrowdKind.ViewOf(Path.GetFileNameWithoutExtension(k.Source.Model.Path)), k.PartNames)); }

    /// <summary>A kind's breakable parts as its files list them (a man's: rifle, arm_l, arm_r, leg_l, leg_r, head, halves), or null.</summary>
    public IReadOnlyList<string>? PartsOf(int simKind) => (uint)simKind < (uint)_kindOf.Length && _kindOf[simKind] >= 0 ? _kinds[_kindOf[simKind]].PartNames : null;

    // ---- Each frame -------------------------------------------------------------------------------------------------------

    public void Frame(LiveContext c)
    {
        _blend = c.Between; /* v0.3.3 (v033-perf 4a): from the picture tick before, over a 2x/4x batch */ _still = c.Time == c.PreviousTime; _originStep = new Vector3((float)(_oldOriginX - c.OriginX), 0, (float)(_oldOriginZ - c.OriginZ)); _oldOriginX = c.OriginX; _oldOriginZ = c.OriginZ;
        if (c.Time != _lastTime || !_still || _originStep != default) _pass.ShadowVersion++; _lastTime = c.Time;
        _pass.BugGlow = BugGlow.Of(c); // v0.1.2 bugart: the bugs' night glow dots
        CrewsNow(c); // v0.3.10 (v0310-art-crew)
    }

    /// <summary>Called by the pass once it knows the camera and the sun's cascades.</summary>
    private void Fill(FrameInfo frame)
    {
        // Loads and props share one list after the bodies: a load each, and up to eleven props a man (binoculars, three bars, a kit, the shovel's three boxes, three handles).
        LiveFrame(); // v0.3.1 (v031-melee): the live ragdolls step first (CrowdLive.cs)
        _watch.Restart(); _loadCount = 0; _eye = frame.CameraPosition; if (_loads.Length < _used * 12 + 16 + _wreckN + PieceRoom + MostAboard) { _loads = new CrowdPass.Body[_slots.Length * 12 + 16 + _wrecks.Length + PieceRoom + MostAboard]; _loadKind = new int[_loads.Length]; } _pass.Room(_used + _loads.Length + 1); // and one more: the held view's body (HeldView); v031-ragdoll: and the torn pieces
        if (_loadPiece.Length != _loads.Length) { _loadPiece = new int[_loads.Length]; Array.Fill(_loadPiece, -1); } // v031-ragdoll: which loads are torn pieces (CrowdLive.cs)
        Parallel.For(0, (_used + Chunk - 1) / Chunk, _place);
        for (var r = 0; r < _riderCount; r++) PlaceOne(_riders[r], true);
        PlaceWrecks(); // Build 5 (C11): the wrecks (CrowdVehicles.cs)
        LivePieces(); // v0.3.1 (v031-ragdoll): torn pieces flying alone or at rest (CrowdLive.cs)
        LiveUpload(); // v0.3.1 (v031-melee): this frame's live rows to the card
        LiveStart(); // v0.3.3 (v033-perf C1): every pose is read: the ragdolls' physics steps beside the card (CrowdLive.cs)
        _loadCount = Math.Min(_loadCount, _loads.Length); FillCrews(); /* v0.3.10 (v0310-art-crew) */ for (var l = 0; l < _loadCount; l++) { var shown = _pass.Place(_used + l, _loadKind[l], in _loads[l], true); LivePieceSeen(l, shown); }
        _fillMs += _watch.Elapsed.TotalMilliseconds; _watch.Restart(); _pass.Finish(_used + _loadCount); _listMs += _watch.Elapsed.TotalMilliseconds; _frames++;
    }

    /// <summary>Build 5 (item 20): a Sower's rods, one for each rocket left in its rack (they go as it fires), laid in the rack as the rack lies now, and its two legs, lowered as the rules
    /// say they are. Drawn like the Ox's pieces: one more body each, riding the hull.</summary>
    private void SowerParts(in Slot s, in CrowdPass.Body body)
    {
        var hull = _kinds[s.Kind]; var size = body.Place.W; var b = _blend; var rel = s.Rel0 + (s.Rel1 - s.Rel0) * b; var pitch = s.Pitch0 + (s.Pitch1 - s.Pitch0) * b;
        var at = new Vector3(body.Place.X, body.Place.Y, body.Place.Z); var old = new Vector3(body.OldPlace.X, body.OldPlace.Y, body.OldPlace.Z);
        var steady = s.SteadyWas.LengthSquared() > 0.5f ? s.SteadyWas : body.Turn; // v0.1.2 (vehiclelook): the rack as Pieces laid it, from the ground's plane
        var (_, _, gunAt, gunTurn) = Lay(hull, at, body.Turn, steady, rel, pitch, size); var (_, _, oldGunAt, oldGunTurn) = Lay(hull, old, body.OldTurn, steady, rel, pitch, size);
        if (!SowerRockets(in s, in body, gunAt, gunTurn, oldGunAt, oldGunTurn)) for (var k = 0; k < Math.Min(16, (int)s.Rods); k++) { var off = CrowdKind.SowerRod(k) * size; Piece(_rod, gunAt + Vector3.Transform(off, gunTurn), gunTurn, oldGunAt + Vector3.Transform(off, oldGunTurn), oldGunTurn, size, in body, s.Own); } // Build 5: the model's rockets (CrowdVehicles.cs)
        var info = _infos[_sowerOf]; var down = Math.Clamp(s.Legs0 + (s.Legs1 - s.Legs0) * b, 0, 1); if (SowerLegs(in s, in body, down)) return; var y = 0.55f + (info.Height * 0.42f + 0.25f - 0.55f) * (1 - down);
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f]) { var leg = new Vector3(-info.Radius * 1.55f, y, side * info.Radius * 0.62f) * size; Piece(_leg, at + Vector3.Transform(leg, body.Turn), body.Turn, old + Vector3.Transform(leg, body.OldTurn), body.OldTurn, size, in body, s.Own); }
    }

    /// <summary>v0.1.6 (fp): a kind's tube clips (its body file's extras "tube_*", tools/blender/mixamo_clips.py mode T) by the clip each stands in for, or all -1: the launcher's tube on his
    /// shoulder while he stands, walks, runs, aims, fires and reloads, kneels, crouches and lies prone. Public for the checks.</summary>
    public static int[] TubeClips(CrowdKind kind)
    {
        var of = new int[kind.Clips.Length]; Array.Fill(of, -1); if (!kind.Human) return of; var src = kind.Source;
        void Map(int from, string tube) { if ((uint)from < (uint)of.Length && src.Extra.TryGetValue(tube, out var to) && (uint)to < (uint)of.Length) of[from] = to; }
        void Act(string act, string tube) { if (src.Acts.TryGetValue(act, out var a)) Map(a.Clip, tube); }
        void Extra(string name, string tube) { if (src.Extra.TryGetValue(name, out var e)) Map(e, tube); }
        Act("Idle", "tube_idle"); Act("Walk", "tube_walk"); Act("Run", "tube_run"); Act("Aim", "tube_aim"); Act("Fire", "tube_fire"); Act("Reload", "tube_reload"); Act("TakeCover", "tube_kneel_aim");
        Act("Flinch", "tube_aim"); Act("Flinch2", "tube_aim"); // review: a flinch with the tube up keeps it on his shoulder (it slung and came back within half a second)
        Extra("kneel_aim", "tube_kneel_aim"); Extra("kneel_fire", "tube_kneel_fire"); Extra("kneel_reload", "tube_kneel_reload"); Extra("crouch_idle", "tube_kneel_aim"); Extra("crouch_walk", "tube_crouch_walk");
        Extra("prone_aim", "tube_prone_aim"); Extra("prone_fire", "tube_prone_fire"); Extra("prone_reload", "tube_prone_reload");
        foreach (var b in IdleTable.BetweenClips) Extra(b, "tube_" + b); // review: his stance changes with the tube kept on his shoulder (it went to his back and came out again)
        foreach (var t in IdleTable.TubeClips) Extra(t, t); // already his tube's
        return of;
    }

    /// <summary>v0.1.5 (fp): a joint of every kind of man (-1 for anything else), the kinds of soldier loaded after the heap too: theirs were -1 since v0.1.2, so in first person the
    /// sergeant's, gunner's, flamer's, launcher's, marksman's and short gun's body stood under the eye instead of behind it (his neck and shoulder caps and the sergeant's staff in the
    /// eye's view), and their binoculars, rank bars, slung tubes and folding tools were never drawn.</summary>
    public static int[] JointOf(IReadOnlyList<CrowdKind> kinds, string joint) => [.. kinds.Select(k => k.Human ? Array.IndexOf(k.Source.Model.Skeleton?.Names ?? [], joint) : -1)];

    /// <summary>Build 4, direct control (Play/DirectPart.cs): a body not drawn (a vehicle's gunner whose sight the player looks through), or -1. Build 5: a man driven in first person
    /// is drawn (his legs and body below the eye, head hidden: <see cref="HeldView.Hands"/>), never hidden.</summary>
    public static int HiddenBody { get; set; } = -1;

    /// <summary>Build 5 (fp W1): the driven man's kind, look and lost parts as the crowd draws him, for the held view.</summary>
    private (bool, int, uint, ushort) Driven(int id)
    {
        var i = Find(id); if (i < 0) return (false, -1, 0, 0); ref var s = ref _slots[i]; if (s.Kind == ushort.MaxValue || s.Seen == 0 || s.Act == Act.Dead) return (false, -1, 0, 0); var kind = _kinds[s.Kind];
        var held = s.Kind == _roleKind[RoleLauncher] && !s.TubeUp && _rifleKind >= 0 ? _rifleKind : s.Kind; // v0.1.2 (humans W5): the launcher holds his rifle until he shoulders the tube
        // v0.1.6 (fp, round 13): with the tube up his rifle is slung (Stowed's rifle bit), but in his first-person model the part named "rifle" IS the tube (it rides the Rifle
        // joint): passing that bit on hid the tube, and his hands held nothing. The tube's own part is shown; nothing else of his rifle is in that model.
        var stowed = s.TubeUp && kind.RifleBit is >= 0 and < 16 ? (ushort)(s.Stowed & ~(1 << kind.RifleBit)) : s.Stowed;
        return (true, held, (uint)(kind.FirstLook + s.Look) | (kind.Source.Coat is null ? 0 : (uint)PaintSchemes.Of(s.Born) << 16), (ushort)(s.Lost | stowed));
    }

    /// <summary>Build 5 (fp W1; the owner: arms AND legs): the driven man's own body as the eye sees it. Turned with the look, and set so his head is held.eyeForward behind and
    /// below the eye (the camera never sits inside him), lowered by at most held.bodyDown when a pose holds his head higher than the eye.</summary>
    private (Vector3, Quaternion) Legs(ref Slot s, CrowdKind kind, Vector3 pose, Vector3 at)
    {
        var h = _c.Sim is Dirtside.Sim.Battle.IChanging { Data.Steer.Held: { } held } ? held : HeldNone;
        return LegsPlace(kind, _jHead[s.Kind], pose.X, at, Vector3.Lerp(s.Up0, s.Up1, _blend), s.Size, HeldView.Hands, h, _c.OriginX, _c.OriginZ);
    }

    /// <summary>Where the driven man's own body is drawn and how it is turned (see Legs): from his head joint <paramref name="head"/> at baked <paramref name="frame"/>, the place the rules
    /// give him (<paramref name="at"/>, render space), his ground's up, his size, the hands and the picture's origin. No garbage; never NaN (the rules' place when the numbers fail).</summary>
    public static (Vector3, Quaternion) LegsPlace(CrowdKind kind, int head, float frame, Vector3 at, Vector3 up, float size, in HeldHands hands, Dirtside.Sim.Battle.BattleData.HeldData h, double originX, double originZ)
    {
        up = up.LengthSquared() > 1e-6f && float.IsFinite(up.X + up.Y + up.Z) ? Vector3.Normalize(up) : Vector3.UnitY; var yaw = float.IsFinite(hands.Yaw) ? hands.Yaw : 0;
        var turn = Tilt(up) * Facing(yaw); var eye = new Vector3((float)(hands.EyeX - originX), hands.EyeY, (float)(hands.EyeZ - originZ));
        if (head < 0 || !float.IsFinite(eye.X + eye.Y + eye.Z) || !float.IsFinite(frame)) return (at, turn);
        var top = Vector3.Transform(kind.At(frame, head, kind.JointAt[head]) * size, turn); var flat = new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw)); var back = Math.Clamp(float.IsFinite(h.EyeForward) ? h.EyeForward : 0.12f, 0, 0.5f);
        var want = eye - flat * back - Vector3.UnitY * back; var y = MathF.Max(MathF.Min(at.Y, want.Y - top.Y), at.Y - Math.Clamp(float.IsFinite(h.BodyDown) ? h.BodyDown : 1.2f, 0, 2));
        var place = new Vector3(want.X - top.X, y, want.Z - top.Z); return float.IsFinite(place.X + place.Y + place.Z) ? (place, turn) : (at, turn);
    }

    private void Place(int chunk) { var end = Math.Min(_used, (chunk + 1) * Chunk); for (var i = chunk * Chunk; i < end; i++) PlaceOne(i, false); }

    private void PlaceOne(int i, bool riders)
    {
        ref var s = ref _slots[i]; var legs = HeldView.Hands.On && s.Id == HeldView.Hands.Body && s.Act != Act.Dead;
        if (s.Seen == 0 || s.Kind == ushort.MaxValue || s.Id == HiddenBody && !legs || HidesTorn(s.Torn, s.Act == Act.Dead, s.Carrier >= 0, _goreLevel)
            || s.InRoom && Dirtside.Places.CutAway.Room(s.RoomOf, s.RoomLift, out _, out var aboveCut) && aboveCut || s.Carrier >= 0 && Inside(s.Carrier) && !ShownInside(in s) /* v0.3.4 (v034-thatch): the gunner, the Thatch's spotter */ || Thinned(in s) /* v0.3.10 (v0310-picture) */) { _pass.Skip(i); return; } // v0.1.6 (crews): inside the Ox, out of sight // v0.1.2 (cutaway W3): above a building's cut, not drawn
        if ((s.Carrier >= 0 || s.Holder >= 0) && !riders) return; // after those they ride (v0.1.2: or the bug that holds him)
        var kind = _kinds[s.Kind]; var b = _blend; var (at, turn) = Where(ref s); var pose = PoseOf(kind, in s, b);
        if (s.Carrier >= 0) (at, turn) = Riding(ref s, turn);
        if (s.Holder >= 0) (at, turn) = HeldBy(ref s, at, turn); // v0.1.2 (kills W3, CrowdKills.cs)
        if ((s.Tip0 != 0 || s.Tip1 != 0) && s.Act != Act.Dead && DriveOf(s.SimKind) is { } dk) { var (off, roll) = TipPose(s.Tip0 + (s.Tip1 - s.Tip0) * b, dk); at += Vector3.Transform(off * s.Size, turn); turn = Quaternion.Normalize(turn * roll); } // v0.3.1 (v031-melee, plan 07 A.8): rolled over its far wheels, onto its side or roof
        if (legs && s.Carrier < 0) (at, turn) = Legs(ref s, kind, pose, at);
        if (s.Act == Act.Dead && kind.Acts[(int)Act.Dead].Length == 0 && !((uint)s.Kind < (uint)_isWreck.Length && _isWreck[s.Kind])) // Build 5: a wreck stays upright
        {
            // No death clip: it rolls over and lies on its back or face.
            var t = Math.Clamp((s.DeadFor + (b - 1) * Dt) / 0.5f, 0, 1); t *= t; var over = kind.Centre.Y * s.Size; turn = Quaternion.Normalize(turn * Quaternion.CreateFromAxisAngle(kind.Joints > 1 && kind.Source.Parts.Count == 0 ? Vector3.UnitZ : Vector3.UnitX, -t * (kind.Source.Parts.Count == 0 ? MathF.PI / 2 : 2.9f))); at.Y += t * over * (kind.Source.Parts.Count == 0 ? 0.15f : 1);
        }
        if (s.Live != 0 || s.Still > 0 || s.Out > 0) pose = LivePose(ref s, pose, at, turn); // v0.3.1 (v031-melee, plan 07 D.2): a live ragdoll, a still, or the blend out of one (CrowdLive.cs); v0.3.2: a falling bug's too
        Landed(ref s); // v0.1.6 (item 5): burns whose drawn bolt has now arrived
        if (!s.Drawn || _still) { s.WasAt = at; s.WasTurn = turn; s.WasPose = pose; } else s.WasAt += _originStep;
        if (Quaternion.Dot(s.WasTurn, turn) < 0) s.WasTurn = -s.WasTurn;
        var hurt = kind.Source.Parts.Count > 0 && !kind.Human ? 1 - s.Health : (1 - s.Health) * 0.45f; var work = s.Act is Act.Work or Act.Strike or Act.Fire ? 1f : s.Act == Act.Dead ? Math.Max(0, 0.5f - s.DeadFor * 0.1f) : s.Kind == _medbug && _medbug >= 0 ? 0.15f + 0.85f * s.Charge / 255f : 0.4f; // v0.3.1 (v031-medbug): a Medbug's crop glows with its sac (BodyView.Charge), bright as it spits
        var body = new CrowdPass.Body
        {
            Place = new Vector4(at, s.Size), Turn = turn, OldPlace = new Vector4(s.WasAt, s.Own), OldTurn = s.WasTurn, Pose = new Vector4(pose, s.Mud), OldPose = new Vector4(s.WasPose, Math.Clamp(hurt, 0, 1)), Lost = (uint)(s.Lost | s.Stowed) | (legs ? (uint)(_headBits[s.Kind] | (_heldView.HeldKind(s.Kind, out _) >= 0 ? _armBits[s.Kind] : 0)) : 0), Look = (uint)(kind.FirstLook + s.Look) | (kind.Source.Coat is null ? 0 : (uint)PaintSchemes.Of(s.Born) << 16), Glow = (uint)(work * 255) | ((uint)s.Kind < (uint)_isWreck.Length && _isWreck[s.Kind] ? 0 : Sunk(in s, kind)) | GrowBits(in s), // v0.1.2: a wreck stays where it stands; v0.3.1: a part growing back
            Age = (uint)Math.Min(255, s.DeadFor * 8) | BurnLook(in s) | TrackBits(in s, kind) | SalveBits(in s), // v0.1.2 (lasers W2): the burns' weapon, how cooled, charred; (vehiclelook) the tracks' run (crowd.vert)
        };
        if (s.Burnt != 0) body.Lost |= (uint)(s.Burnt & 0xFFF) << 16; // v0.1.2: the burnt parts, beside the lost ones
        if (_pieceOf[s.Kind] >= 0) Pieces(ref s, ref body); // Build 4: the Ox's turret, gun and belt (CrowdPieces.cs)
        if (kind.WheelPieces.Length > 0 && s.Act != Act.Dead) WheelsOf(in s, kind, in body); // v0.1.2 (vehiclelook): the wheels as pieces (CrowdRiding.cs)
        if ((s.Kind == _sower || s.Kind == _sowerDamaged && _sowerDamaged >= 0) && s.Act != Act.Dead) SowerParts(in s, in body); // Build 5: the Sower's rods and legs
        s.Shown = _pass.Place(i, legs && _legsOf[s.Kind] >= 0 ? _legsOf[s.Kind] : s.Kind, in body, s.High || s.Carrier >= 0); if (s.Load.Any && s.Act != Act.Dead && !MineInJaws(in s, kind, in body) /* v0.3.2 (v032-field) */ && !StoneInCradle(in s, kind, in body) /* v0.3.3 (v033-bomber) */ && !(kind.Human && CarryGood(in s, kind, in body)) && (kind.LoadJoint >= 0 || kind.Source.Painted || kind.Bed)) Carry(in s, kind, in body); // v0.1.2 (economy W1): goods by their own models
        if (kind.Stems && s.Shown) Darts(in s, kind, in body); // v0.3.10 (v0310-bugs-seen): the darts on its stems (CrowdStems.cs)
        if (s.Live > 0) LiveRide(in s, in body); // v0.3.1 (v031-ragdoll): a limb torn off him, flying in his ragdoll (CrowdLive.cs)
        if (s.Shown && kind.Human && s.MoveWas != 0) Marks(in s, kind, in body); // v0.1.2 (kills W3): resin round his boots, paste over his chest (CrowdKills.cs)
        if (s.Shown && kind.Human && !legs) Weapon(in s, kind, in body); // v0.1.2 (humans W5): the laser in his hands, dead or alive (the held view has the driven man's)
        if (s.Shown && kind.Human && s.Act != Act.Dead)
        {
            // The shovel is the whole read of a digger, so it is drawn much further than the other props (work.json shovel.far).
            var far = Vector3.DistanceSquared(at, _eye); var near = far < PropsNear * PropsNear;
            if (s.Act == Act.Dig && far < _work.ToolFar * _work.ToolFar || s.TubeUp && far < TubeFar * TubeFar || near && (s.Glasses || s.Rank > 0 || s.Team || s.Role is RoleFlamer or RoleLauncher) || far < WornFar * WornFar && Worn(in s) >= 0) Props(in s, in body, near, legs);
        }
        s.WasAt = at; s.WasTurn = turn; s.WasPose = pose; s.Drawn = true;
    }

    /// <summary>How far one of the dead has sunk together (each its own share, small ones most), and where the ground is above its place: crowdSunk in the shader.</summary>
    private static uint Sunk(in Slot s, CrowdKind kind)
    {
        if (s.Act != Act.Dead || kind.Human || s.Live != 0) return 0; var t = Math.Clamp((s.DeadFor - (s.Still > 0 ? s.Frozen : s.Moved) - 0.9f) / 5f, 0, 1); t = t * t * (3 - 2 * t); var tall = kind.Centre.Y * 2; var most = tall < 2.2f ? 0.30f + 0.38f * Hash(s.Born, 8) : tall < 4 ? 0.14f + 0.22f * Hash(s.Born, 8) : 0.12f; // v0.3.2 (v032-ragdoll): a falling bug doesn't sink; a frozen one sinks from when it froze
        return (uint)(t * most * 255) << 8 | (uint)Math.Clamp(((s.Still > 0 ? 0 : s.Drop) + 1.015f) * 1000, 0, 65535) << 16; // a still lies as physics left it, not lowered
    }

    private (Vector3, Quaternion) Where(ref Slot s)
    {
        var b = _blend; var at = new Vector3((float)(s.X0 + (s.X1 - s.X0) * b - _c.OriginX), s.Y0 + (s.Y1 - s.Y0) * b, (float)(s.Z0 + (s.Z1 - s.Z0) * b - _c.OriginZ)); var up = Vector3.Normalize(Vector3.Lerp(s.Up0, s.Up1, b));
        if (s.Drop != 0 && s.Live == 0 && s.Still == 0) { var t = Math.Clamp((s.DeadFor - s.Moved + (b - 1) * Dt) / 0.7f, 0, 1); at.Y -= s.Drop * t * t; } // v0.3.1: a live ragdoll or a still lies as physics left it
        var turn = Tilt(up) * Facing(s.Yaw0 + (s.Yaw1 - s.Yaw0) * b); if (s.Flies != 0) Carried(in s, ref at, ref turn); /* v0.3.10 (v0310-picture): as his aircraft carries him (CrowdAboard.cs) */
        if (_kinds[s.Kind].Human && s.Act is Act.Aim or Act.Fire or Act.Reload or Act.TakeCover) { at.Y += (Hash(s.Born, 14) - 0.65f) * 0.20f; turn = Quaternion.Normalize(turn * Quaternion.CreateFromAxisAngle(Vector3.UnitY, (Hash(s.Born, 15) - 0.5f) * 0.30f) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (Hash(s.Born, 16) - 0.5f) * 0.16f)); }
        // No two fall alike: each rolls a little further or less far over, and comes to rest at its own slant.
        if (s.Act == Act.Dead && !_kinds[s.Kind].Human && _kinds[s.Kind].Acts[(int)Act.Dead].Length > 0 && s.Live == 0 && s.Still == 0) // v0.3.2 (v032-ragdoll): a falling or frozen bug lies as physics left it
        {
            var t = Math.Clamp((s.DeadFor - s.Moved + (b - 1) * Dt - 0.25f) / 0.8f, 0, 1); t = t * t * (3 - 2 * t); var much = _kinds[s.Kind].Centre.Y < 1.1f ? 1f : 0.35f;
            turn = Quaternion.Normalize(turn * Quaternion.CreateFromAxisAngle(Vector3.UnitY, (Hash(s.Born, 9) - 0.5f) * 1.3f * t * much) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (Hash(s.Born, 10) - 0.5f) * 0.35f * t * much) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (Hash(s.Born, 11) - 0.5f) * 1.15f * t * much));
        }
        if ((s.Spin0 != 0 || s.Spin1 != 0) && s.Live == 0 && s.Still == 0) Tumble(ref at, ref turn, _kinds[s.Kind].Centre * s.Size, s.SpinAxis, s.Spin0 + (s.Spin1 - s.Spin0) * b);
        if (s.Sag1 == default && s.Sag0 == default || s.Live != 0 || s.Still > 0) return (at, turn); // v0.3.2 (v032-ragdoll): nor does a live ragdoll's or a still's frame sag
        var sag = Vector3.Lerp(s.Sag0, s.Sag1, b); at.Y -= sag.X; return (at, Quaternion.Normalize(turn * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -sag.Y) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, sag.Z)));
    }

    /// <summary>Models face +X; yaw 0 is +Z and grows towards +X.</summary>
    private static Quaternion Facing(float yaw) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw - MathF.PI / 2);
    /// <summary>The shortest turn that takes straight up to this normal.</summary>
    private static Quaternion Tilt(Vector3 up) => Quaternion.Normalize(new Quaternion(up.Z, 0, -up.X, 1 + up.Y));

    private static Vector3 PoseOf(CrowdKind kind, in Slot s, float b)
    {
        var mix = s.Mix0 + (s.Mix1 - s.Mix0) * b; mix = mix * mix * (3 - 2 * mix); // Small dead stop somewhere in the last third of their clip: legs half drawn in, or hardly.
        ref readonly var clip = ref kind.Clips[s.Clip]; var t = s.T0 + (s.T1 - s.T0) * b; if (s.Hold && s.Act == Act.Dead && !kind.Human && kind.Centre.Y < 1.1f) t = MathF.Min(t, clip.Length * (0.68f + 0.32f * Hash(s.Born, 12)));
        return new Vector3(FrameOf(clip, t, s.Hold), mix > 0.002f ? FrameOf(kind.Clips[s.OldClip], s.Old0 + (s.Old1 - s.Old0) * b, false) : 0, mix > 0.002f ? mix : 0);
    }

    private static float FrameOf(in CrowdKind.Baked c, float t, bool hold)
    {
        if (c.Frames < 2) return c.First; var f = t * c.Fps; var last = c.Frames - 1; if (hold) return c.First + Math.Clamp(f, 0, last); f -= MathF.Floor(f / last) * last; return c.First + Math.Clamp(f, 0, last - 0.001f);
    }

    /// <summary>v0.1.6 (crews): whether the body in slot <paramref name="carrier"/> keeps its crew inside, out of sight (the Ox).</summary>
    private bool Inside(int carrier) { var k = _slots[carrier].Kind; return k != ushort.MaxValue && k < _kinds.Length && _kinds[k].CrewInside; }

    /// <summary>On the carrier's "load" socket, in rows behind each other, going with its back.</summary>
    private (Vector3, Quaternion) Riding(ref Slot s, Quaternion own)
    {
        ref var on = ref _slots[s.Carrier]; if (on.Kind == ushort.MaxValue || on.Seen == 0) return Where(ref s);
        var kind = _kinds[on.Kind]; if (s.Kind == _medbug && _medbug >= 0) return Clinging(ref s, ref on, kind, own); // v0.3.1 (v031-medbug): a Medbug on a back
        if (OnBench(ref s, ref on, kind, out var benchAt, out var benchTurn)) return (benchAt, benchTurn); // Build 5: on the truck's benches (CrowdVehicles.cs)
        if (kind.CrewInside && Spotting(ref s, ref on, kind, out var spotAt, out var spotTurn)) return (spotAt, spotTurn); // v0.3.4 (v034-thatch): the Thatch's spotter at the hood's slot (CrowdVehicles.cs)
        if (kind.CrewInside && kind.HasGunner) return (on.WasAt + Vector3.Transform(kind.GunnerAt * on.Size, on.WasTurn), Quaternion.Normalize(on.WasTurn * Quaternion.CreateFromAxisAngle(Vector3.UnitY, kind.GunnerTurn))); // v0.1.6 (crews): the Ox's gunner behind his gun (the rest are not drawn)
        var place = SeatAt(on.Kind, s.Seat, out var joint); var at = on.WasAt + Vector3.Transform(kind.At(on.WasPose.X, joint, place) * on.Size, on.WasTurn);
        return (at, Quaternion.Normalize(on.WasTurn * kind.TurnOf(on.WasPose.X, joint) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, (Hash(s.Born, 6) - 0.5f) * 0.9f)));
    }

    /// <summary>The spot on a kind's back for each seat (64) and, last, for a load: worked out once, from its simplest level of detail.</summary>
    private Vector3 SeatAt(int k, int seat, out int joint)
    {
        var kind = _kinds[k]; joint = Math.Max(0, kind.LoadJoint); if (_seatAt[k] is { } known) return known[seat];
        // The back: plates and trunk, without limbs and head. Seats stand in pairs along the middle of it, from the load socket backwards and then forwards.
        var seats = new Vector3[65]; var back = kind.Lods[^1].Points.Where(v => v.Part == 255 || kind.PartNames[v.Part].StartsWith("plate")).Select(v => v.Position).ToArray(); if (back.Length == 0) back = [.. kind.Lods[^1].Points.Select(v => v.Position)];
        var centre = kind.LoadJoint >= 0 ? kind.JointAt[joint] : new Vector3(0, kind.Centre.Y, 0); float rear = back.Min(v => v.X), front = back.Max(v => v.X), wide = back.Max(v => v.Z), length = front - rear; rear += length * 0.2f; front -= length * 0.2f;
        var gap = Math.Clamp(wide * 0.8f, 0.5f, 1.7f); var rows = Math.Max(1, (int)((front - rear) / (gap * 1.2f)) + 1);
        for (var i = 0; i < 65; i++)
        {
            var row = i / 2 % rows; var again = i / 2 / rows; var p = i == 64 ? centre : new Vector3(rows == 1 ? (rear + front) / 2 : rear + (front - rear) * (row * 2 % rows + (rows % 2 == 0 && row * 2 >= rows ? 1 : 0)) / (rows - 1) + again * gap * 0.4f, 0, ((i & 1) == 0 ? -1 : 1) * gap * 0.55f); var y = centre.Y; var near = i == 64 ? wide * 0.4f : gap * 0.6f;
            foreach (var v in back) if (Math.Abs(v.X - p.X) < near && Math.Abs(v.Z - p.Z) < near && v.Y > y) y = v.Y;
            seats[i] = i == 64 && kind.Bed ? new Vector3(-kind.Radius * 0.35f, kind.Centre.Y * 0.75f, 0) : i == 64 && !kind.Source.Painted ? centre : p with { Y = y - 0.05f };
        }
        if (kind.Seats.Length > 0) { for (var i = 0; i < 64; i++) seats[i] = kind.Seats[i % kind.Seats.Length].At; seats[64] = kind.HasBed ? kind.BedAt : seats[64]; } // Build 5: the sidecar's bench seats and load box
        _seatAt[k] = seats; return seats[seat];
    }

    /// <summary>The load a body carries, where it was and where it is. v0.3.7 (F32): a truck's bed holds a stack of the good's own models (<see cref="Stack"/>); a bug its
    /// own form of the good (sap pods, ore in paste); the coloured heap only a load that has no model at all.</summary>
    private void Carry(in Slot s, CrowdKind kind, in CrowdPass.Body on)
    {
        var item = s.Load.Item; if (kind.Bed && item < _goodsProp.Length && _goodsProp[item] >= 0) { Stack(in s, kind, in on, item); return; }
        var model = kind.Human || kind.Bed ? -1 : item < _bugLoad.Length && _bugLoad[item] >= 0 ? _bugLoad[item] : _bugLumps; if (model < 0) model = _heap;
        var l = Interlocked.Increment(ref _loadCount) - 1; if (l >= _loads.Length) return; _loadKind[l] = model; var joint = Math.Max(0, kind.LoadJoint); var at = _seatAt[s.Kind]![64]; var size = (kind.HasBed ? kind.BedHalf.X * 0.75f : kind.Radius * (kind.Bed ? 0.8f : 0.42f)) * (0.6f + 0.4f * Math.Min(1, s.Load.Amount / 10f)); var own = s.Size; var sit = Quaternion.CreateFromAxisAngle(Vector3.UnitY, s.Own * MathF.Tau);
        Vector3 Spot(Vector4 place, Quaternion turn, float frame) => new Vector3(place.X, place.Y, place.Z) + Vector3.Transform(kind.At(frame, joint, at) * own, turn);
        _loads[l] = new CrowdPass.Body
        {
            Place = new Vector4(Spot(on.Place, on.Turn, on.Pose.X), size), Turn = Quaternion.Normalize(on.Turn * kind.TurnOf(on.Pose.X, joint) * sit), OldPlace = new Vector4(Spot(on.OldPlace, on.OldTurn, on.OldPose.X), s.Own), OldTurn = Quaternion.Normalize(on.OldTurn * kind.TurnOf(on.OldPose.X, joint) * sit),
            Look = model == _heap ? (uint)(_kinds[_heap].FirstLook + Math.Min(s.Load.Item, _kinds[_heap].Looks.Length - 1)) : (uint)_kinds[model].FirstLook,
        };
    }

    /// <summary>v0.3.7 (F32): a bed's load as the good's own models, lying along the bed in rows, two high, as many as its fullness asks (the heap's measure: 10 a full load).</summary>
    private void Stack(in Slot s, CrowdKind kind, in CrowdPass.Body on, int item)
    {
        var prop = _goodsProp[item]; var (mid, half) = _goodsBox[item]; var bed = kind.HasBed ? kind.BedHalf : new Vector3(kind.Radius * 0.3f, 0, kind.Radius * 0.22f); var joint = Math.Max(0, kind.LoadJoint); var seat = _seatAt[s.Kind]![64]; var own = s.Size;
        var across = half.Z > bed.Z && half.X < half.Z; var lie = across ? Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2) : Quaternion.Identity; var hx = across ? half.Z : half.X; var hz = across ? half.X : half.Z;
        int along = Math.Max(1, (int)(2 * bed.X / (2 * hx + 0.04f))), rows = Math.Max(1, (int)(2 * bed.Z / (2 * hz + 0.03f))), layer = along * rows, most = Math.Min(layer * 2, 12);
        var many = Math.Clamp((int)MathF.Round(Math.Min(1, s.Load.Amount / 10f) * most), 1, most); var turnNow = on.Turn * kind.TurnOf(on.Pose.X, joint); var turnWas = on.OldTurn * kind.TurnOf(on.OldPose.X, joint);
        for (var i = 0; i < many; i++)
        {
            var l = Interlocked.Increment(ref _loadCount) - 1; if (l >= _loads.Length) return; _loadKind[l] = prop; var up = i / layer; var a = i % layer / rows; var b = i % rows;
            var spot = seat + new Vector3(-bed.X + hx + a * (2 * hx + 0.04f), half.Y + up * 2 * half.Y, rows == 1 ? 0 : -bed.Z + hz + b * (2 * hz + 0.03f)) - Vector3.Transform(mid, lie);
            _loads[l] = new CrowdPass.Body
            {
                Place = new Vector4(new Vector3(on.Place.X, on.Place.Y, on.Place.Z) + Vector3.Transform(kind.At(on.Pose.X, joint, spot) * own, on.Turn), own), Turn = Quaternion.Normalize(turnNow * lie),
                OldPlace = new Vector4(new Vector3(on.OldPlace.X, on.OldPlace.Y, on.OldPlace.Z) + Vector3.Transform(kind.At(on.OldPose.X, joint, spot) * own, on.OldTurn), s.Own), OldTurn = Quaternion.Normalize(turnWas * lie),
                Look = (uint)_kinds[prop].FirstLook,
            };
        }
    }

    /// <summary>What a man carries (item 9, plan K; v0.1.2 humans W5: real models): binoculars at the head, 0-3 bars on the orange (left) shoulder for his level, the folding tool and the
    /// Engineers' kit, the launcher's tube, the flamer's bottle when he is not drawn in the flamer's own body. Points are in the bind pose (+X forward, -Z left).</summary>
    private void Props(in Slot s, in CrowdPass.Body on, bool near, bool driven = false)
    {
        var k = s.Kind; var kind = _kinds[k];
        if (s.Act == Act.Flare && !driven) FlareInHand(in s, kind, in on); // v0.3.2 (v032-field, G16): the flare tube in his right hand (CrowdField.cs)
        // Build 5 (item 12): the folding entrenching tool out of his pack, opened, along the Rifle joint, which the dig clip keys as the tool (its Y runs from his grip to the blade); the
        // rifle is stowed meanwhile. Everybody who digs uses it: Engineers, workers, riflemen.
        if (s.Act == Act.Dig && _jGun[k] >= 0 && _tool >= 0)
        {
            var j = _jGun[k]; var bind = kind.Bind[j]; var along = Quaternion.CreateFromRotationMatrix(bind); const float Grip = -0.08f;
            Prop(_tool, kind, j, Vector3.Transform(new Vector3(0, Grip, 0.018f), bind), along, in on, s);
        }
        // Build 5 (item 12, V 5h): the Engineers' kit strapped to the pack, never above the shoulders; the folding tool is in his hands while he digs. Never hidden, his own in first person too.
        if (s.Team && near) for (var p = 0; p < _kit.Length; p++)
        {
            var piece = _work.Kit[p]; var j = _kitJoint[k][p]; if (j < 0 || _kit[p] < 0 || s.Act == Act.Dig && piece.Name.StartsWith("tool", StringComparison.Ordinal)) continue;
            Prop(_kit[p], kind, j, piece.At, piece.Turn, in on, s);
        }
        // Build 4 (item 5): the launcher's tube. v0.1.6 (fp): on his right shoulder, where his tube clips hold it (its end behind him, the back-blast's way). Otherwise slung
        // across his back, warhead up over the left shoulder.
        if (s.Role == RoleLauncher && s.Act != Act.Dig && _tube >= 0)
        {
            if (s.TubeUp) // v0.1.5 (fp): the driven man's shouldered tube is the held view's (his first-person launcher), not drawn a second time at his eye
            {
                if (!driven && _jGun[k] >= 0)
                {
                    var j = _jGun[k]; var bind = kind.Bind[j]; var along = Quaternion.CreateFromRotationMatrix(bind);
                    Prop(_tube, kind, j, Vector3.Transform(new Vector3(0, -TubeBack, 0), bind), along, in on, s);
                }
            }
            else if (near && _jBack[k] >= 0) Prop(_tube, kind, _jBack[k], SlungTube.At, SlungTube.Turn, in on, s);
        }
        if (Worn(in s) is var worn and >= 0 && _jBack[k] >= 0) Prop(worn, kind, _jBack[k], Vector3.Zero, Quaternion.Identity, in on, s); // v0.3.9 (v039-signs): made in his own bind pose
        if (!near) return;
        // The driven man's head is the eye and his arms are the held view's: no binoculars or bars floating where they would be. His bottle on the back is gear: it stays.
        if (s.Glasses && _jHead[k] >= 0 && !driven && _glasses >= 0) Prop(_glasses, kind, _jHead[k], new Vector3(0.17f, 1.6f, 0), Quaternion.Identity, in on, s);
        if (_jArm[k] >= 0 && !driven && _bar >= 0) for (var i = 0; i < Math.Min(4, (int)s.Rank); i++) Prop(_bar, kind, _jArm[k], new Vector3(0.085f, 1.48f - i * 0.035f, -0.2f), Quaternion.Identity, in on, s);
        if (s.Role == RoleFlamer && k != _flameKind && _jBack[k] >= 0 && _bottle >= 0) Prop(_bottle, kind, _jBack[k], new Vector3(-0.2f, 1.18f, 0), Quaternion.Identity, in on, s);
    }

    /// <summary>v0.1.2 (humans W5, B16 4.2): his laser on the Rifle joint, in that joint's own frame (the .weapon.json's: bore +Y, top +Z), so the grips and muzzle the moves were made for
    /// hold. Not while the rifle is put away or lost. Its window and the sleeve's holes glow (crowd.frag, the paint.glow material): dimly with what is left in the cartridge, bright
    /// while he fires.</summary>
    private void Weapon(in Slot s, CrowdKind kind, in CrowdPass.Body on)
    {
        var k = s.Kind; var j = _jGun[k]; if (j < 0 || kind.RifleBit is < 0 or >= 16 || ((s.Lost | s.Stowed) & 1 << kind.RifleBit) != 0) return;
        var laser = k == _officerKind ? _officerLaser : s.Role < _laserOf.Length ? _laserOf[s.Role] : -1; if (laser < 0 || k == _flameKind) return;
        var glow = s.Act == Act.Dead ? 0 : s.Act == Act.Fire ? 1f : 0.12f + 0.25f * s.Charge / 255f;
        Prop(laser, kind, j, kind.JointAt[j], Quaternion.CreateFromRotationMatrix(kind.Bind[j]), in on, s, glow);
    }

    private void Prop(int prop, CrowdKind kind, int joint, Vector3 point, Quaternion local, in CrowdPass.Body on, in Slot s, float glow = 0, float scale = 1)
    {
        var l = Interlocked.Increment(ref _loadCount) - 1; if (l >= _loads.Length) return; var size = s.Size;
        _loads[l] = new CrowdPass.Body
        {
            Place = new Vector4(PropAt(kind, joint, point, on.Place, on.Turn, on.Pose.X, size), size * scale), Turn = Quaternion.Normalize(on.Turn * kind.TurnOf(on.Pose.X, joint) * local),
            OldPlace = new Vector4(PropAt(kind, joint, point, on.OldPlace, on.OldTurn, on.OldPose.X, size), s.Own), OldTurn = Quaternion.Normalize(on.OldTurn * kind.TurnOf(on.OldPose.X, joint) * local),
            Look = (uint)_kinds[prop].FirstLook, Glow = (uint)Math.Clamp(glow * 255, 0, 255),
        };
        _loadKind[l] = prop;
    }

    private static Vector3 PropAt(CrowdKind kind, int joint, Vector3 point, Vector4 place, Quaternion turn, float frame, float size) => new Vector3(place.X, place.Y, place.Z) + Vector3.Transform(kind.At(frame, joint, point) * size, turn);

    // ---- For the other parts ----------------------------------------------------------------------------------------------

    /// <summary>Where breakable part <paramref name="part"/>'s joint is in the picture as last drawn (gore starts its flying piece there). False when the body or part is unknown.</summary>
    public bool TryPart(int body, int part, out Vector3 at, out Quaternion turn, out float size)
    {
        at = default; turn = Quaternion.Identity; size = 1; var i = Find(body); if (i < 0) return false; ref var s = ref _slots[i]; if (!s.Drawn || s.Kind == ushort.MaxValue) return false;
        var kind = _kinds[s.Kind]; if ((uint)part >= (uint)kind.PartJoint.Length || kind.PartJoint[part] < 0) return false;
        return Joint(in s, kind, kind.PartJoint[part], out at, out turn, out size);
    }

    /// <summary>Where a named socket (docs/BODIES.md: "load", "mouth"...) is in the picture as last drawn.</summary>
    public bool TrySocket(int body, string socket, out Vector3 at, out Quaternion turn)
    {
        at = default; turn = Quaternion.Identity; var i = Find(body); if (i < 0) return false; ref var s = ref _slots[i]; if (!s.Drawn || s.Kind == ushort.MaxValue) return false;
        var kind = _kinds[s.Kind]; if (!kind.Source.Sockets.TryGetValue(socket, out var name)) return false; var joint = Array.IndexOf(kind.Source.Model.Skeleton?.Names ?? [], name); if (!Joint(in s, kind, joint, out at, out turn, out _)) return false;
        if (kind.Source.Points.TryGetValue(socket, out var p)) at = s.WasAt + Vector3.Transform(kind.At(s.WasPose.X, joint, Vector3.Transform(p, kind.Bind[joint])) * s.Size, s.WasTurn);
        return true;
    }

    private static bool Joint(in Slot s, CrowdKind kind, int joint, out Vector3 at, out Quaternion turn, out float size)
    {
        at = default; turn = Quaternion.Identity; size = s.Size; if (joint < 0) return false;
        at = s.WasAt + Vector3.Transform(kind.At(s.WasPose.X, joint, kind.JointAt[joint]) * s.Size, s.WasTurn); turn = Quaternion.Normalize(s.WasTurn * kind.TurnOf(s.WasPose.X, joint)); return true;
    }

    // ---- Bodies by Id -----------------------------------------------------------------------------------------------------

    private int Home(int id) => (int)((uint)id * 2654435769u >> 7) & _tableMask;

    private int Find(int id) { for (var h = Home(id); ; h = h + 1 & _tableMask) { var s = _table[h]; if (s < 0) return -1; if (_slots[s].Id == id) return s; } }

    private void Enter(int slot) { var h = Home(_slots[slot].Id); while (_table[h] >= 0) h = h + 1 & _tableMask; _table[h] = slot; }

    /// <summary>v0.1.2 (lasers W2, B16 3.4): a bolt struck this body: the part it struck is burnt (a man's hit names no part: his chest). v0.1.6 (item 5): it shows from
    /// <paramref name="lands"/>, the moment the drawn bolt reaches it (the rules decide the hit in the tick it lands in; before, the burn showed from that tick's start, ahead of the
    /// bolt). It glows in the bolt's colour only as a hot hit: when look.bolts.heatHits hits have come close together (Heat); fewer leave the black scorch alone.</summary>
    private void Burn(ref Slot s, in Happening h, double lands)
    {
        var part = h.Size < 12 ? (int)h.Size : BurnPart(s.Kind); if (part < 0 || part >= 12) return;
        var look = Sim.Battle.BattleData.GameLook.Bolts ?? new Sim.Battle.BattleData.BoltsLook();
        s.Heat = s.Heat * MathF.Exp(-MathF.Max(0, (float)(lands - s.HeatAt)) * 1.0986123f / MathF.Max(0.05f, look.HeatFade)) + 1; s.HeatAt = Math.Max(s.HeatAt, lands);
        ref var p = ref Pend(ref s, lands); var hot = s.Heat >= look.HeatHits; if (hot || !p.PendHot) p.PendWeapon = (byte)Effects.FxBolts.WeaponOf(h.What); p.PendBurnt |= (ushort)(1 << part); if (hot) p.PendHot = true;
    }
    /// <summary>v0.1.6: the slot's pending burns, landing no later than <paramref name="lands"/>.</summary>
    private static ref Slot Pend(ref Slot s, double lands) { if (s.PendBurnt == 0 && !s.PendCharred || lands < s.PendAt) s.PendAt = lands; return ref s; }
    /// <summary>v0.1.6 (item 5): the pending burns go on once the picture's clock has reached the moment their bolt lands.</summary>
    private void Landed(ref Slot s)
    {
        if (s.PendBurnt == 0 && !s.PendCharred || _c.Time < s.PendAt) return;
        if (s.PendHot || s.Burnt == 0 && s.PendBurnt != 0) s.BurnWeapon = s.PendWeapon; s.Burnt |= s.PendBurnt; if (s.PendHot) s.BurnAt = s.PendAt; if (s.PendCharred) s.Charred = true; // the glow keeps the colour of the weapon that made it hot: a cold hit doesn't recolour it. v0.3.2 (v032-ragdoll): the charring had fallen inside this comment in v0.1.6, so a bolt's dead never charred
        s.PendBurnt = 0; s.PendHot = s.PendCharred = false;
    }
    private int[] _burnPart = [];
    /// <summary>The part a burn on a man goes on when the rules don't say: his chest or body, by the model's part names.</summary>
    private int BurnPart(int kind)
    {
        if (_burnPart.Length != _kinds.Length) { _burnPart = new int[_kinds.Length]; Array.Fill(_burnPart, int.MinValue); }
        if (_burnPart[kind] == int.MinValue) { var names = _kinds[kind].PartNames; var at = -1; foreach (var want in (string[])["chest", "torso", "body", "spine", "trunk"]) { at = Array.FindIndex(names, n => n.Contains(want, StringComparison.OrdinalIgnoreCase)); if (at >= 0) break; } _burnPart[kind] = at >= 0 ? at : names.Length > 0 ? 0 : -1; }
        return _burnPart[kind];
    }
    /// <summary>v0.1.2 (lasers W2): the burn bits of the instance's Age (above its eighths dead): bits 8-10 the weapon, 11-16 how cooled (0 fresh .. 63 cold, over look.bolts.burnCool),
    /// 17 charred (a bolt killed it).</summary>
    private uint BurnLook(in Slot s)
    {
        if (s.Burnt == 0) return 0; var cool = Sim.Battle.BattleData.GameLook.Bolts?.BurnCool ?? 3; var c = (uint)Math.Clamp((_c.Time - s.BurnAt) / MathF.Max(0.1f, cool) * 63, 0, 63); // v0.1.6: the picture's clock; never hot: cold
        return (uint)(s.BurnWeapon & 7) << 8 | c << 11 | (s.Charred ? 1u << 17 : 0);
    }

    private int Add(int id)
    {
        int s;
        if (_freeCount > 0) s = _free[--_freeCount];
        else
        {
            s = _used++;
            if (_used > _slots.Length)
            {
                Array.Resize(ref _slots, _slots.Length * 2); Array.Resize(ref _free, _slots.Length); _table = new int[_slots.Length * 4]; _tableMask = _table.Length - 1; Array.Fill(_table, -1); for (var i = 0; i < s; i++) if (_slots[i].Seen != 0) Enter(i);
            }
        }
        _slots[s] = new Slot { Id = id, Fresh = true, Carrier = -1, Seat = 255, Up1 = Vector3.UnitY, RocketAt = double.NegativeInfinity, ThrownClip = 255, BurnAt = double.NegativeInfinity, HeatAt = double.NegativeInfinity, SalveAt = double.NegativeInfinity }; Enter(s); return s;
    }

    private void Remove(int slot) { Unlist(slot); GiveRide(ref _slots[slot]); _slots[slot].Seen = 0; _free[_freeCount++] = slot; }

    /// <summary>The slot out of the table of Ids (the slot itself is untouched).</summary>
    private void Unlist(int slot)
    {
        var h = Home(_slots[slot].Id); while (_table[h] != slot) h = h + 1 & _tableMask;
        for (var next = h + 1 & _tableMask; _table[next] >= 0; next = next + 1 & _tableMask)
        {
            var home = Home(_slots[_table[next]].Id); if ((next - home & _tableMask) >= (next - h & _tableMask)) { _table[h] = _table[next]; h = next; }
        }
        _table[h] = -1;
    }

    /// <summary>v0.3.1 (v031-regroup): the body of this slot has moved to another place in the list and has a new Id: the slot goes on under it (its clip, fall, wounds and sinking with it).</summary>
    private void Rekey(int slot, int id) { Unlist(slot); _slots[slot].Id = id; Enter(slot); }
}
