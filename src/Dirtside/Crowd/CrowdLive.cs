using System.Numerics;
using Dirtside.Anim;
using Dirtside.Live;
using Pose = Dirtside.Anim.Pose;
using Dirtside.Sim;

namespace Dirtside.Crowd;

/// <summary>
/// v0.3.1, v031-melee (E:/Dirtside-data/v031-prep/07-bug-melee.md D.2), built in full by v031-ragdoll: which men are live ragdolls, and drawing them. Picture only: the rules decide every
/// throw, landing, hold and tear; nothing here goes back to them or online, and nothing is saved (after a load men in the air play the baked falls).
/// - Who gets one: a man near the camera's focus (planet.json ragdoll.near) held by a bug (first: they are the show), dying, thrown dead (a maul's toss, a blast), or knocked off his feet
///   by a blow, a charge or a truck going over; on screen before off, nearest first, as many as there are slots (ragdoll.most). Past that, or far away, he plays the baked falls and the
///   baked kill holds as before (a number, never a switch). Not one diving clear (the dives are clips), carried, riding, inside or driven by the player.
/// - Held (v031-ragdoll): the bug's grip and jaw sockets, as the bug is drawn, drive his pins (Anim/KillPins.cs, the bake's own table): from the move's grip beat until the rules let him
///   go, so he swings and thrashes with the bite and the shake. A pack move's partners hold with their own grips. A bug's striking limbs (a stamp, a swat) are boxes that strike him.
///   The bug that holds him is no obstacle meanwhile (he is in its jaws). Let go, he falls live, thrown as the rules throw him.
/// - Each frame: his middle is pulled to where the rules have him (not while held), his ground is the drawn ground's height field (Anim/RagdollLive.cs), vehicles and buildings near are
///   boxes and standing bodies near are capsules, each its true size, that he meets; the world steps; his pose is written into the live rows in his own frame (where the rules place
///   him), so the clip rows, props and rays read it as they read a clip.
/// - A tear (v031-ragdoll): the limb, head or legs-and-hips come away in his ragdoll and fly as their own ragdoll piece, drawn as a second body of his kind showing only those parts
///   (CrowdPass.PieceBit: crowd_common.glsl crowdLost), so the gore throws no rigid piece for it (GorePart.PartOff asks <see cref="TornLive"/>). The piece rides his poses while he is live;
///   when he stops it flies on alone until it comes to rest, then keeps its last pose as a still. A still given back (off screen only) hands the piece to the gore at rest, as a rigid
///   piece from his gore file, so it stays on the field. Never at gore Off.
/// - A dead man come to rest is frozen into a still (ragdoll.stills) and keeps that pose until he is carried; a living man stays live until the rules stand him up, then blends into
///   his get-up (ragdoll.blend).
/// - v0.3.2 (v032-ragdoll): dead bugs near the camera fall as live ragdolls too (CrowdLive.Bugs.cs); a frozen dead man's (and bug's) bodies rest in the world as still obstacles
///   until the still is given back or the slot taken, so the dead pile up; a body thrown again from a still starts from the pose it lay in.
/// One thread for the physics (the frame's Fill, before the bodies are placed); a man's pose rows are written by his own place job; the pieces alone are written in Fill.
/// Everything is made when the war's picture starts; nothing is allocated per frame.
/// </summary>
public sealed partial class CrowdPart
{
    private RagdollLive? _live; private bool _liveTried; private Skeleton? _liveSkin; private bool[] _liveKind = []; private int _liveRoot;
    private int _liveMost, _liveStills; private int[] _liveOf = []; private float[] _liveFree = []; private Pose[] _livePoses = []; private Matrix4x4[][] _livePalettes = [];
    private int[] _stillOf = []; private long[] _stillAt = []; private long _stillsMade;
    private int _parity; private double _liveTime = double.NaN; private long _liveTick = -1; private Vector2 _liveFocus;
    private readonly (Vector3, int, Quaternion)[] _liveBoxes = new (Vector3, int, Quaternion)[256]; private readonly (Vector3, int, Quaternion)[] _liveCaps = new (Vector3, int, Quaternion)[512];
    /// <summary>By sim kind: its box in the live world's sizes (a vehicle's hull, a building's walls; -1 none), its capsule (a body's; -1 none), whether that capsule lies along its heading.</summary>
    private int[] _liveBoxOf = [], _liveCapOf = []; private bool[] _liveCapLies = [];
    private static readonly Quaternion LaidAlong = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI / 2); // a capsule's up turned to its body's ahead (+X)
    /// <summary>Tears waiting for the next frame: room for every part of every live man (ragdoll.most x 6), so none is ever turned away.</summary>
    private (int Id, int Part, Vector3 Push)[] _liveTears = []; private int _liveTearN;
    private int[] _liveCand = []; private float[] _liveScore = []; private Pose? _liveStart, _livePrev;

    // ---- v031-ragdoll: holds, pieces, ground -------------------------------------------------------------------------------
    /// <summary>By live slot: whether a bug held him last frame, the pieces torn off him (-1 none), a pack move's two partners (crowd slots).</summary>
    private int[] _slotPiece = [], _livePartner = []; private bool[] _liveHeld = [];
    /// <summary>By live slot: the parts (rules bits 1..6) he had lost before he became live, whose bodies are out of his ragdoll: a later tear's piece never shows them.</summary>
    private ushort[] _liveLostBefore = [];
    /// <summary>By kill move: its pins (his ragdoll body, the socket: 0..2 the bug's own grip_l, grip_r, jaw; 3 the partner's grip_l, 4 the second partner's grip_r) and its striking limbs
    /// (the joint's name, the box shape in the live world's sizes); by move and crowd kind, the striking joint's place in that kind's skeleton (-2 not looked up yet).</summary>
    private (int Body, int Socket)[][] _movePins = []; private (string Joint, int Shape)[][] _moveStrikes = []; private int[][] _strikeJoint = [];
    /// <summary>By crowd kind: its grip_l, grip_r and jaw sockets' joints (-1 none) and points (bind space).</summary>
    private int[][] _sockJoint = []; private Vector3[][] _sockPoint = [];
    /// <summary>Bugs in a move near the focus this tick (partners are found among them), and the bodies that are no obstacle this frame (a held man's bug and its partners).</summary>
    private readonly int[] _movers = new int[128]; private int _moverN; private int[] _noCap = []; private int _noCapN;
    /// <summary>The ground changed (a crater, a trench dug) since the last frame: where and how far; more than the list holds, every ground in use is filled again.</summary>
    private readonly (float X, float Z, float R)[] _liveDug = new (float, float, float)[128]; private int _liveDugN; private bool _liveDugAll;

    /// <summary>A torn limb (or head, or legs and hips) drawn as a ragdoll piece: while <see cref="Riding"/> it shares its man's live slot and frame; alone it has live slot
    /// <see cref="Slot"/> to itself; at rest it keeps still <see cref="Still"/>. Its frame (where its poses are measured from) is the man's as last drawn: X, Y, Z (the world's), Turn, Size.</summary>
    private struct LivePiece
    {
        public bool Used, Riding, Shown; public int Slot, Still, Man, SimKind, Born; public ushort Kind, Mask; public uint Look, Burnt, Age; public float Size, Own, Mud, Hurt, Y; public double X, Z;
        public Quaternion Turn; public Vector3 WasPose;
    }
    private LivePiece[] _pieces = []; private int[] _loadPiece = [];
    /// <summary>By live slot: its torn piece's palette (his own, but the joints outside the piece that its seam leans on follow the piece). By crowd kind and part bit: those seam joints.</summary>
    private Matrix4x4[][] _piecePalettes = []; private int[][][] _seams = [];
    /// <summary>Pieces handed to the gore (at rest, or still flying when their slot was taken), and tears no live piece could take (the gore throws its rigid piece); GorePart takes both,
    /// as many as it has room for a frame, the rest the next. Made at war start with room for every part of every piece and of every live man's tears, so none is ever dropped.</summary>
    private RestingPiece[] _rest = []; private int _restN; private LostLimb[] _untorn = []; private int _untornN;
    /// <summary>By crowd kind: the file its gore pieces are cut from (&lt;name&gt;.gore.glb), null for none.</summary>
    private string?[] _goreName = [];

    /// <summary>A torn piece the gore takes over: the man's kind (crowd and rules), his first Id, the rules part, where that part's joint is and how it is turned (the world's: a bind-space
    /// point p of the part is at At + Turn * (p * Size)), how fast it moves.</summary>
    /// v0.3.2 (v032-ragdoll): and its look (a bug's shell colour comes from it).
    public readonly record struct RestingPiece(int Kind, int SimKind, int Born, int Part, Vector3 At, Quaternion Turn, float Size, Vector3 Speed, byte Look = 0);

    /// <summary>Parts a man can lose as pieces (the rules' bits 1..6: two arms, two legs, the head, the halves).</summary>
    private const int TornParts = 6;

    /// <summary>Frames of live rows a slot holds: his this frame's and last (by parity), a hold for blending out, and his torn piece's this frame's and last (v031-ragdoll: the piece's own
    /// palette, whose seam joints follow the piece, so nothing stretches back to him).</summary>
    private const int PerSlot = 5, PieceRows = 3;
    /// <summary>Frames of live rows a war's picture holds: <see cref="PerSlot"/> a man's slot, v0.3.2 (v032-ragdoll): <see cref="BugRows"/> a bug's slot, then the men's stills, then
    /// the bugs' (CrowdLive.Bugs.cs). Called once, as the crowd is made (the bugs' pools are planned then).</summary>
    private int LiveFrames(Sim.Battle.BattleData.RagdollData n) => Math.Clamp(n.Most, 0, 256) * PerSlot + BugPlan(n) * BugRows + Math.Clamp(n.Stills, 0, 8192) + (_bugPlan.Length > 0 ? Math.Clamp(n.BugStills, 0, 8192) : 0);

    /// <summary>Live slots in use now (for the frame-time line).</summary>
    public int LiveNow => _live is { } live ? live.InUse + live.BugInUse : 0;

    /// <summary>Room the pieces need among the loads each frame.</summary>
    private int PieceRoom => _pieces.Length;

    private static Sim.Battle.BattleData.RagdollData RagdollNumbers(LiveContext c) => c.Sim is Sim.Battle.IChanging { Data: { } d } ? d.Ragdoll : NoRagdolls;
    /// <summary>v0.3.3 (v033-perf C6): the numbers of a war that has none of its own, made once (they were made new on every call, each frame).</summary>
    private static readonly Sim.Battle.BattleData.RagdollData NoRagdolls = new();

    /// <summary>Made once, on the first frame after load (Jolt is loaded then). With no Jolt every man keeps the baked falls, said once in the log.</summary>
    private void LiveMake()
    {
        if (_liveTried) return; _liveTried = true; var n = RagdollNumbers(_c);
        if (_rifleKind < 0 || _kinds[_rifleKind].Source.Model.Skeleton is not { } skin || skin.Names.Length > LiveRows.Joints || n.Most <= 0 && _bugPlan.Length == 0) return;
        // Every obstacle size the war has: a box per vehicle kind (its hull) and per building kind of some height (its walls), a capsule per body kind (upright when it stands taller
        // than it is wide, else lying along its heading: a Tunnel bug is long and low), and a box per striking limb's size (KillPins).
        var boxSizes = new List<Vector3>(); var capSizes = new List<Vector2>(); _liveBoxOf = new int[_infos.Length]; _liveCapOf = new int[_infos.Length]; _liveCapLies = new bool[_infos.Length];
        for (var k = 0; k < _infos.Length; k++)
        {
            var info = _infos[k]; _liveBoxOf[k] = _liveCapOf[k] = -1;
            if (DriveOf(k) is { } dk) { var high = dk.OnSide > 0 ? dk.OnSide : 2.6f; _liveBoxOf[k] = boxSizes.Count; boxSizes.Add(new Vector3(dk.Long * 0.5f, high * 0.5f, dk.Wide * 0.5f)); }
            else if (info.IsPlace) { if (info.Height >= 1) { _liveBoxOf[k] = boxSizes.Count; boxSizes.Add(new Vector3(info.HalfDeep > 0 ? info.HalfDeep : info.Radius, info.Height * 0.5f, info.HalfWide > 0 ? info.HalfWide : info.Radius)); } }
            else if (info.Radius > 0)
            {
                var half = MathF.Max(0.1f, info.Height * 0.5f); _liveCapOf[k] = capSizes.Count; _liveCapLies[k] = half < info.Radius;
                capSizes.Add(_liveCapLies[k] ? new Vector2(half, info.Radius - half) : new Vector2(info.Radius, half - info.Radius));
            }
        }
        var moves = KillClips.Moves; _movePins = new (int, int)[moves.Length][]; _moveStrikes = new (string, int)[moves.Length][]; _strikeJoint = new int[moves.Length][];
        for (var m = 0; m < moves.Length; m++)
        {
            var way = KillPins.Of(moves[m].Name);
            _movePins[m] = [.. way.Pins.Select(p => (RagdollLive.BodyOfBone(p.Bone), p.Socket switch { "grip_l" => 0, "grip_r" => 1, "jaw" => 2, "partner" => 3, "partner2" => 4, _ => -1 })).Where(p => p.Item1 >= 0 && p.Item2 >= 0).Take(KillPins.Most)];
            _moveStrikes[m] = [.. way.Strike.Select(s => { var at = boxSizes.IndexOf(new Vector3(s.Half)); if (at < 0) { at = boxSizes.Count; boxSizes.Add(new Vector3(s.Half)); } return (s.Joint, at); })];
            _strikeJoint[m] = new int[_moveStrikes[m].Length * _kinds.Length]; Array.Fill(_strikeJoint[m], -2);
        }
        _sockJoint = new int[_kinds.Length][]; _sockPoint = new Vector3[_kinds.Length][];
        for (var k = 0; k < _kinds.Length; k++)
        {
            var kind = _kinds[k]; _sockJoint[k] = [-1, -1, -1]; _sockPoint[k] = new Vector3[3]; var names = kind.Source.Model.Skeleton?.Names; if (names is null || kind.Human) continue;
            for (var i = 0; i < 3; i++)
            {
                if (!kind.Source.Sockets.TryGetValue(KillPins.Sockets[i], out var joint) || Array.IndexOf(names, joint) is not (>= 0 and var j) || j >= kind.Bind.Length) continue;
                _sockJoint[k][i] = j; _sockPoint[k][i] = kind.Source.Points.TryGetValue(KillPins.Sockets[i], out var p) ? Vector3.Transform(p, kind.Bind[j]) : kind.JointAt[j];
            }
        }
        var bugs = BugRigs(n); // v0.3.2 (v032-ragdoll): each bug model's rig, fitted to its mesh (CrowdLive.Bugs.cs)
        _liveKind = [.. _kinds.Select(k => k.Human && k.Source.Model.Skeleton is { } s && s.Names.SequenceEqual(skin.Names) && s.Parents.SequenceEqual(skin.Parents) && k.Joints <= LiveRows.Joints)];
        var men = ManFits(skin); // v0.3.7 (F15): each man kind's shapes, fitted to its own mesh
        try { _live = new RagdollLive(skin, n, [.. boxSizes], [.. capSizes], bugs, men) { Ground = _c.Sim.Ground }; }
        catch (Exception e) when (e is RagdollUnavailableException or DllNotFoundException or InvalidOperationException or ArgumentException) { Console.WriteLine($"crowd: no live ragdolls ({e.Message}); men fall with the baked falls"); _live = null; _liveKind = []; return; }
        _liveSkin = skin; _liveRoot = Array.IndexOf(skin.Parents, -1); _liveMost = _live.Most; BugFrames(_live, n); // v0.3.2 (v032-ragdoll): where the bugs' rows and both kinds of still begin
        _goreName = [.. _kinds.Select(k => k.Human ? CrowdKind.ViewOf(Path.GetFileNameWithoutExtension(k.Source.Model.Path)) : null)];
        _liveOf = new int[_liveMost]; Array.Fill(_liveOf, -1); _liveFree = new float[_liveMost]; _livePoses = new Pose[_liveMost]; _livePalettes = new Matrix4x4[_liveMost][];
        for (var r = 0; r < _liveMost; r++) { _livePoses[r] = new Pose(skin.Names.Length); _livePalettes[r] = new Matrix4x4[skin.Names.Length]; }
        _piecePalettes = new Matrix4x4[_liveMost][]; for (var r = 0; r < _liveMost; r++) _piecePalettes[r] = new Matrix4x4[skin.Names.Length];
        _seams = [.. _kinds.Select((k, i) => _liveKind[i] ? Seams(k) : [])];
        _slotPiece = new int[_liveMost]; Array.Fill(_slotPiece, -1); _livePartner = new int[_liveMost * 2]; Array.Fill(_livePartner, -1); _liveHeld = new bool[_liveMost]; _liveLostBefore = new ushort[_liveMost];
        _noCap = new int[_liveMost * PerSlot]; _pieces = new LivePiece[Math.Clamp(n.Pieces, 0, 2048)];
        _liveTears = new (int, int, Vector3)[_liveMost * TornParts]; _untorn = new LostLimb[_liveTears.Length * 2]; _rest = new RestingPiece[(_pieces.Length + _liveMost) * TornParts + _bugMost * BugParts]; // every part each could ever hold (v0.3.2: and each falling bug's limbs and head)
        _stillOf = new int[_liveStills + _bugStills]; Array.Fill(_stillOf, -1); _stillAt = new long[_stillOf.Length]; _liveCand = new int[_liveMost * 4]; _liveScore = new float[_liveMost * 4];
        BugMake(_live, n); // v0.3.2 (v032-ragdoll): the bugs' slots, poses and resting bodies
        _liveStart = new Pose(skin.Names.Length); _livePrev = new Pose(skin.Names.Length);
        _upOn = new bool[_liveMost]; _upWrote = new bool[_liveMost]; _upBorn = new int[_liveMost]; _upTurn = new float[_liveMost]; _upFrom = new Pose[_liveMost]; for (var r = 0; r < _liveMost; r++) _upFrom[r] = new Pose(skin.Names.Length); // v0.3.7 (F26)
        _upHips = Array.IndexOf(skin.Names, "Hips"); _upChest = Array.IndexOf(skin.Names, "Spine2"); _upQ = new Quaternion[skin.Names.Length]; _upP = new Vector3[skin.Names.Length];
    }

    /// <summary>v0.3.7 (F15): by crowd kind, the live world's shape set its men take (their capsules fitted to that kind's own mesh; one set per model).</summary>
    private int[] _liveShapeOf = [];
    /// <summary>v0.3.7 (F26): by live slot, a living man getting up from it: easing (on), whose (his Born), how far his get-up is turned at its start to lie as his ragdoll lay (radians,
    /// eased back to the rules' heading over the clip), his last live pose (blended out of), written this frame; his hips and chest bones; scratch for the clip's joints.</summary>
    private bool[] _upOn = [], _upWrote = []; private int[] _upBorn = []; private float[] _upTurn = []; private Pose[] _upFrom = []; private int _upHips = -1, _upChest = -1; private Quaternion[] _upQ = []; private Vector3[] _upP = [];
    /// <summary>v0.3.7 (F18): the last frame's game time was more than the live world's steps can cover (fast time): new deaths take the baked falls (a rule, not a setting). Behind: a
    /// frame of more than 1.5 times what its steps cover (the falls would run at under two thirds of the game's speed: 16x and 64x, or a frame rate under about 10 at 1x; 4x at 55
    /// frames a second still falls live, at nine tenths of its speed).</summary>
    private bool _liveBehind; private const float Behind = 1.5f;

    /// <summary>v0.3.7 (F15): each live man kind's ragdoll shapes, fitted to its first level of detail (Ragdoll.Fit), one set per model, the rifleman's first (the slots are made with
    /// it). A kind whose fit fails takes the first set; none fitted at all: null (the hand-made shapes). At load only.</summary>
    private List<Ragdoll.Capsule[][]>? ManFits(Skeleton skin)
    {
        var sets = new List<Ragdoll.Capsule[][]>(); var byModel = new Dictionary<string, int>(); _liveShapeOf = new int[_kinds.Length];
        var order = Enumerable.Range(0, _kinds.Length).OrderBy(k => k == _rifleKind ? 0 : 1).ThenBy(k => k);
        foreach (var k in order)
        {
            if (k >= _liveKind.Length || !_liveKind[k]) continue; var kind = _kinds[k]; var path = kind.Source.Model.Path;
            if (!byModel.TryGetValue(path, out var at))
            {
                at = 0; var points = kind.Lods[0].Points; var where = new List<Vector3>(points.Length); var joint = new List<byte>(points.Length);
                foreach (ref readonly var pt in points.AsSpan())
                {
                    if (pt.Part is >= 16 and < 48) continue; // a stump's cap, seen only once a part is gone
                    int best = 0, weight = -1; for (var i = 0; i < 4; i++) { var w = (int)(pt.Weights >> i * 8 & 255); if (w > weight) { weight = w; best = (int)(pt.Joints >> i * 8 & 255); } }
                    where.Add(pt.Position); joint.Add((byte)best);
                }
                try { var fit = Ragdoll.Fit(skin, [.. where], [.. joint]); at = sets.Count; sets.Add(fit); }
                catch (ArgumentException e) { Console.WriteLine($"crowd: {Path.GetFileName(path)}'s ragdoll shapes could not be fitted ({e.Message}); it takes the first man's"); }
                byModel[path] = at;
            }
            _liveShapeOf[k] = at;
        }
        return sets.Count > 0 ? sets : null;
    }

    /// <summary>OnTick: where the camera looks, a living man's torn parts (the joints go in the next frame), and where the ground changed.</summary>
    private void LiveTick(LiveContext c)
    {
        _liveFocus = new Vector2((float)(c.Camera.Focus.X + c.OriginX), (float)(c.Camera.Focus.Z + c.OriginZ)); if (_live is null) return;
        foreach (ref readonly var h in c.Sim.Happenings)
        {
            if (h.Kind == HappeningKind.Ground) { if (_liveDugN < _liveDug.Length) _liveDug[_liveDugN++] = ((float)h.X, (float)h.Z, h.Size * 2.2f); else _liveDugAll = true; continue; }
            if (h.Kind != HappeningKind.PartOff || _goreLevel == 0 || Find(h.Body) is not (>= 0 and var i) || _slots[i].Live <= 0) continue;
            if (_liveTearN >= _liveTears.Length) { Untorn(h.Body, h.What); continue; } // too many at once: the gore throws this one
            var strength = h.From.Length(); var dir = Vector3.Zero; if (strength > 1e-3f) { var d = h.From / strength; d.Y = Math.Clamp(d.Y, -0.15f, 0.8f); dir = Vector3.Normalize(d); }
            _liveTears[_liveTearN++] = (h.Body, h.What, dir * MathF.Min(strength, 14f) * 0.35f + Vector3.UnitY * 2.5f); // the gore's own push for a torn limb (GorePart.PartOff)
        }
    }

    /// <summary>v031-ragdoll: whether a man's part torn now (a PartOff) comes away in his live ragdoll as a piece the crowd draws, so the gore throws no rigid one. The same test the crowd
    /// makes as it takes the tear (<see cref="LiveTick"/>); a tear it then can't make is handed back (<see cref="TakeUntorn"/>).</summary>
    public bool TornLive(int body) { LiveJoin(); return _live is not null && _goreLevel > 0 && Find(body) is >= 0 and var i && _slots[i].Live > 0; }

    /// <summary>v0.3.2 (v032-ragdoll): the same for any body and part: a man's as <see cref="TornLive(int)"/>; a falling bug's limb or head that is still in its ragdoll comes away from where
    /// the ragdoll has it (the crowd hands it to the gore: <see cref="TakeRest"/>), so the gore throws none from where the rules have the bug.</summary>
    public bool TornLive(int body, int part)
    {
        LiveJoin(); if (_live is not { } live || _goreLevel == 0 || Find(body) is not (>= 0 and var i)) return false; ref readonly var s = ref _slots[i];
        if (s.Live > 0) return true; if (s.Live == 0) return false; var r = -s.Live - 1; return live.BugHas(r, live.BugPartBody(r, part));
    }

    /// <summary>v031-ragdoll: the pieces handed to the gore since it last asked (it throws each as a rigid piece where it lies or flies).</summary>
    public int TakeRest(Span<RestingPiece> into) => Take(_rest, ref _restN, into);

    /// <summary>v031-ragdoll: tears a live ragdoll could not take after all (he stopped being live first, or no piece was free): the gore throws their rigid pieces.</summary>
    public int TakeUntorn(Span<LostLimb> into) => Take(_untorn, ref _untornN, into);

    /// <summary>As many of a list as fit, from its front; the rest move up and wait for the next take.</summary>
    private static int Take<T>(T[] list, ref int count, Span<T> into)
    {
        var n = Math.Min(count, into.Length); list.AsSpan(0, n).CopyTo(into); if (n < count) list.AsSpan(n, count - n).CopyTo(list); count -= n; return n;
    }

    /// <summary>v031-ragdoll: the file a crowd kind's gore pieces are cut from, or null.</summary>
    public string? GoreName(int kind) => (uint)kind < (uint)_goreName.Length ? _goreName[kind] : null;

    private void Untorn(int body, int part) { if (_untornN < _untorn.Length) _untorn[_untornN++] = new LostLimb(body, part); }

    /// <summary>The bodies' last drawn places are still measured from the last frame's origin while the live world steps (before this frame places them).</summary>
    private Vector3 LastOrigin => new((float)(_c.OriginX + _originStep.X), 0, (float)(_c.OriginZ + _originStep.Z));

    /// <summary>Each frame, first in Fill (one thread): who starts and stops, the tears, the holds, the obstacles and the world's step.</summary>
    private void LiveFrame()
    {
        LiveJoin(); LiveMake(); if (_live is not { } live) { _liveTearN = 0; _liveDugN = 0; _liveDugAll = false; return; } live.Tune(RagdollNumbers(_c)); _parity ^= 1; var now = _c.Time; var dt = double.IsNaN(_liveTime) ? 0 : (float)Math.Clamp(now - _liveTime, 0, 0.1); _liveBehind = !double.IsNaN(_liveTime) && now - _liveTime > live.MostAFrame * Behind; /* v0.3.7 (F18) */ _liveTime = now; _liveDt = dt;
        for (var r = 0; r < _liveMost; r++) if (_liveFree[r] > 0) _liveFree[r] -= dt;
        for (var d = 0; d < _liveDugN; d++) live.Changed(_liveDug[d].X, _liveDug[d].Z, _liveDug[d].R); _liveDugN = 0; if (_liveDugAll) { live.ChangedAll(); _liveDugAll = false; }
        if (_goreLevel == 0) PiecesOff(live); // gore Off: no torn piece is drawn or kept (the men are drawn whole)
        // The tears: each comes away in his ragdoll as a piece (drawn with the parts he lost), else the gore throws it.
        for (var t = 0; t < _liveTearN; t++)
        {
            var (id, part, push) = _liveTears[t]; var i = Find(id);
            if (i < 0 || _slots[i].Live <= 0 || _goreLevel == 0 || !live.Used(_slots[i].Live - 1)) { Untorn(id, part); continue; }
            var r = _slots[i].Live - 1; var had = _slotPiece[r] >= 0; var p = PieceFor(r, i); if (p < 0) { Untorn(id, part); continue; }
            if (live.Tear(r, part, push)) _pieces[p].Mask |= (ushort)(PieceBits(_slots[i].Kind, part) & ~_liveLostBefore[r]); else if (!had) { _pieces[p].Used = false; _slotPiece[r] = -1; } // never a part he had lost before (its bodies are out of his ragdoll)
        }
        _liveTearN = 0;
        BugLosses(live); // v0.3.2 (v032-ragdoll): limbs a falling bug lost since the last frame leave its ragdoll, handed to the gore from where they are
        if (_c.Sim.Tick != _liveTick) { _liveTick = _c.Sim.Tick; LiveDecide(live); }
        if (live.InUse + live.BugInUse == 0) return;
        // Where the rules have each, whether a bug holds him (his pins on its sockets), and what stands near.
        float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue; var b = _blend; int nb = 0, nc = 0; _noCapN = 0; var origin = LastOrigin; var moves = KillClips.Moves; CellsClear(); // v0.3.2: the cells the ragdolls are in
        for (var r = 0; r < _liveMost; r++)
        {
            var i = _liveOf[r]; if (i < 0) continue; ref var s = ref _slots[i]; float x = (float)(s.X0 + (s.X1 - s.X0) * b), z = (float)(s.Z0 + (s.Z1 - s.Z0) * b); var ground = _c.Sim.Ground(x, z);
            var held = s.Holder >= 0 && s.MoveWas >= 1 && s.MoveWas <= moves.Length && _slots[s.Holder].Seen != 0 && _slots[s.Holder].Kind != ushort.MaxValue;
            if (held) nb = Hold(live, r, ref s, moves[s.MoveWas - 1], s.MoveWas - 1, origin, nb);
            else
            {
                for (var p = 0; p < KillPins.Most; p++) live.Unpin(r, p);
                if (_liveHeld[r]) live.Throw(r, new Vector3(s.Vel.X, Math.Clamp(s.Rise, -15, 15), s.Vel.Y)); // let go: thrown as the rules throw him
            }
            _liveHeld[r] = held; live.Held(r, held);
            live.Follow(r, new Vector3(x, ground, z), MathF.Max(0, s.LiftNow), !held);
            x0 = MathF.Min(x0, x); z0 = MathF.Min(z0, z); x1 = MathF.Max(x1, x); z1 = MathF.Max(z1, z); CellAdd(x, z);
        }
        BugFollow(live, ref x0, ref z0, ref x1, ref z1); // v0.3.2 (v032-ragdoll): the falling bugs, where the rules have them
        // Pieces alone: what stands near them counts too.
        for (var p = 0; p < _pieces.Length; p++)
        {
            ref readonly var q = ref _pieces[p]; if (!q.Used || q.Riding || q.Slot < 0) continue; float x = (float)q.X, z = (float)q.Z;
            x0 = MathF.Min(x0, x - 4); z0 = MathF.Min(z0, z - 4); x1 = MathF.Max(x1, x + 4); z1 = MathF.Max(z1, z + 4); CellAdd(x, z);
        }
        const float reach = 3f;
        for (var i = 0; i < _used; i++)
        {
            ref readonly var s = ref _slots[i]; if (s.Seen == 0 || s.Kind == ushort.MaxValue || s.Live != 0 || (uint)s.SimKind >= (uint)_infos.Length) continue; float x = (float)s.X1, z = (float)s.Z1; var kind = _kinds[s.Kind];
            var big = kind.IsVehicle ? 6f : _infos[s.SimKind].Radius; if (x < x0 - reach - big || x > x1 + reach + big || z < z0 - reach - big || z > z1 + reach + big || !CellNear(x, z, reach + big + 4)) continue; // v0.3.2: and near one of them, not only inside the box round them all
            if (kind.IsVehicle && s.Act != Act.Dead && DriveOf(s.SimKind) is { } dk && _liveBoxOf[s.SimKind] >= 0 && nb < _liveBoxes.Length)
            {
                var high = dk.OnSide > 0 ? dk.OnSide : 2.6f; var hull = Tilt(s.Up1) * Facing(s.Yaw1); var rot = hull; var centre = new Vector3(0, high * 0.5f, 0); // a hull as the picture turns it, on its side or roof too
                if (s.Tip1 != 0) { var (off, roll) = TipPose(s.Tip1, dk); centre = Vector3.Transform(centre, roll) + off; rot = Quaternion.Normalize(hull * roll); }
                _liveBoxes[nb++] = (new Vector3(x, s.Y1, z) + Vector3.Transform(centre, hull), _liveBoxOf[s.SimKind], rot); continue;
            }
            if (s.Act == Act.Dead || kind.IsVehicle || nc >= _liveCaps.Length || _liveCapOf[s.SimKind] < 0 || Array.IndexOf(_noCap, i, 0, _noCapN) >= 0) continue; // a held man's bug is no obstacle: he is in its grip
            var info = _infos[s.SimKind]; var lies = _liveCapLies[s.SimKind];
            _liveCaps[nc++] = (new Vector3(x, s.Y1 + MathF.Max(0.1f, info.Height * 0.5f), z), _liveCapOf[s.SimKind], lies ? Quaternion.Normalize(Facing(s.Yaw1) * LaidAlong) : Quaternion.Identity);
        }
        // Buildings near (plan D.2: their walls are boxes): finished places of some height, as their footprint and height say.
        foreach (ref readonly var p in _c.Sim.Places)
        {
            if (nb >= _liveBoxes.Length) break; if (p.Built < 0.5f || p.Kind >= _liveBoxOf.Length || _liveBoxOf[p.Kind] < 0) continue; var info = _infos[p.Kind];
            float x = (float)p.X, z = (float)p.Z, big = MathF.Max(info.Radius, MathF.Max(info.HalfWide, info.HalfDeep)); if (x < x0 - reach - big || x > x1 + reach + big || z < z0 - reach - big || z > z1 + reach + big || !CellNear(x, z, reach + big + 4)) continue;
            _liveBoxes[nb++] = (new Vector3(x, _c.Sim.Ground(x, z) + info.Height * 0.5f, z), _liveBoxOf[p.Kind], Facing(p.Yaw));
        }
        live.Obstacles(_liveBoxes.AsSpan(0, nb), _liveCaps.AsSpan(0, nc), dt); _liveDue = live.StepPrepare(dt); // v0.3.3 (v033-perf C1): the world's steps run beside the card (LiveStart)
    }

    // ---- v0.3.3 (v033-perf C1): the ragdolls' physics step beside the card. The frame reads every pose and uploads the rows first (Fill), then the step runs on its own thread while
    // the card draws; the next call into the world waits for it (LiveJoin): this frame's OnTick, LiveFrame, the gore's TornLive, Dispose. Ragdolls are drawn a frame behind their physics
    // (the picture only: the rules never read them). Any new entry into _live must call LiveJoin first.

    private Thread? _liveThread; private readonly AutoResetEvent _liveGo = new(false); private readonly ManualResetEventSlim _liveDone = new(true);
    private volatile bool _liveQuit; private bool _liveDue, _liveRunning; private Exception? _liveError; private double _liveStepMs, _liveWaitMs; private int _liveRuns;

    /// <summary>After the frame has read the poses and uploaded the rows: the step prepared in LiveFrame starts on the ragdolls' thread (made once, the first time).</summary>
    private void LiveStart()
    {
        if (!_liveDue || _live is null) { _liveDue = false; return; } _liveDue = false;
        if (_liveThread is null) { _liveThread = new Thread(LiveLoop) { IsBackground = true, Name = "ragdolls" }; _liveThread.Start(); }
        _liveDone.Reset(); _liveRunning = true; _liveGo.Set();
    }

    private void LiveLoop()
    {
        while (true)
        {
            _liveGo.WaitOne(); if (_liveQuit) return;
            try { _live?.StepRun(); } catch (Exception e) { _liveError = e; } finally { _liveDone.Set(); }
        }
    }

    /// <summary>Waits for the step under way, if any (on the picture's thread). A step that failed lets every ragdoll go here: the men keep their baked falls.</summary>
    private void LiveJoin()
    {
        if (!_liveRunning) return; var t = System.Diagnostics.Stopwatch.GetTimestamp(); _liveDone.Wait(); _liveRunning = false;
        _liveWaitMs += System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds; _liveRuns++; if (_live is not { } live) return; _liveStepMs += live.LastStepMs;
        var why = _liveError is { } e ? $"live ragdolls: the step failed ({e.GetType().Name}: {e.Message}); they are let go" : live.TakeFailure(); _liveError = null;
        if (why is not null) { Console.WriteLine($"crowd: {why}"); live.ReleaseAll(); }
    }

    /// <summary>The ragdolls' thread ends (the crowd goes): after the last step.</summary>
    private void LiveEndThread()
    {
        LiveJoin(); if (_liveThread is { } t) { _liveQuit = true; _liveGo.Set(); t.Join(2000); _liveThread = null; }
    }

    /// <summary>v0.3.7: for the measuring line (the pace track prints it in the smoke state line): the ragdolls' step beside the card and how long the frame waited for it, ms a step on
    /// average since the war's picture began, the last step's ms, and the steps so far (all 0 before the first).</summary>
    public (double StepMs, double WaitMs, double LastMs, int Steps) RagdollTimes => _liveRuns == 0 ? default : (_liveStepMs / _liveRuns, _liveWaitMs / _liveRuns, _live?.LastStepMs ?? 0, _liveRuns);

    /// <summary>For the frame-time line: the step's own time beside the card and how long the frame waited for it, a step on average; v0.3.7 (join): the last step and the
    /// steps so far (<see cref="RagdollTimes"/>), so the smoke state line, which prints each part's line, carries all of it.</summary>
    private string LiveTimes => _liveRuns == 0 ? "" : FormattableString.Invariant($"; ragdolls: step {_liveStepMs / _liveRuns:F2} ms beside the card, waited {_liveWaitMs / _liveRuns:F2} ms, last {_live?.LastStepMs ?? 0:F2} ms, {_liveRuns} steps");

    /// <summary>A man a bug holds in kill move <paramref name="m"/> (number <paramref name="mi"/>): his pins follow the bug's sockets (its partners' for a pack move) from the grip beat until
    /// the release; the bug's striking limbs are boxes; the bug and its partners are no obstacles. Returns the boxes used so far.</summary>
    private int Hold(RagdollLive live, int r, ref Slot s, Sim.Battle.BattleData.KillMove m, int mi, Vector3 origin, int nb)
    {
        var pins = _movePins[mi]; var grip = KillPins.Grip(m); var release = KillPins.Release(m); var holder = s.Holder;
        if (_noCapN < _noCap.Length) _noCap[_noCapN++] = holder;
        for (var k = 0; k < 2; k++) if (_livePartner[r * 2 + k] is >= 0 and var pt && _slots[pt].Seen != 0 && _slots[pt].MoveWas == s.MoveWas) { if (_noCapN < _noCap.Length) _noCap[_noCapN++] = pt; } else _livePartner[r * 2 + k] = -1;
        for (var p = 0; p < KillPins.Most; p++)
        {
            if (p >= pins.Length) { live.Unpin(r, p); continue; }
            var (body, socket) = pins[p]; var by = socket < 3 ? holder : _livePartner[r * 2 + socket - 3]; var which = socket < 3 ? socket : socket - 3; // a partner holds with its own grip_l (the first) or grip_r (the second)
            if (s.MoveT < grip || s.MoveT >= release || by < 0 || !SocketNow(by, which, origin, out var at)) { live.Unpin(r, p); continue; }
            if (live.Pinned(r, p) == body) live.PinTo(r, p, at); else live.Pin(r, p, body, at);
        }
        // The bug's striking limbs (a stamp, a swat, a head's crush): boxes of their size on its joints, while the move lasts.
        var strikes = _moveStrikes[mi]; ref readonly var bug = ref _slots[holder]; if (strikes.Length == 0 || s.MoveT >= m.Length || bug.Kind >= _kinds.Length) return nb; var kind = _kinds[bug.Kind];
        for (var k = 0; k < strikes.Length && nb < _liveBoxes.Length; k++)
        {
            ref var joint = ref _strikeJoint[mi][k * _kinds.Length + bug.Kind]; if (joint == -2) joint = Array.IndexOf(kind.Source.Model.Skeleton?.Names ?? [], strikes[k].Joint); // looked up once per kind
            if (joint < 0 || !Joint(in bug, kind, joint, out var at, out var turn, out _)) continue; _liveBoxes[nb++] = (at + origin, strikes[k].Shape, turn);
        }
        return nb;
    }

    /// <summary>Where socket <paramref name="which"/> (0 grip_l, 1 grip_r, 2 jaw) of the bug in crowd slot <paramref name="i"/> is, as it was last drawn (the world's: + <paramref name="origin"/>).</summary>
    private bool SocketNow(int i, int which, Vector3 origin, out Vector3 at)
    {
        at = default; if ((uint)i >= (uint)_used) return false; ref readonly var bug = ref _slots[i]; if (!bug.Drawn || bug.Kind >= _sockJoint.Length) return false;
        var j = _sockJoint[bug.Kind][which]; if (j < 0) return false; var kind = _kinds[bug.Kind];
        at = bug.WasAt + Vector3.Transform(kind.At(bug.WasPose.X, j, _sockPoint[bug.Kind][which]) * bug.Size, bug.WasTurn) + origin; return float.IsFinite(at.X + at.Y + at.Z);
    }

    /// <summary>On a new tick: who stops being live (frozen into a still, blended into his get-up, carried), whose pieces have come to rest, and who starts.</summary>
    private void LiveDecide(RagdollLive live)
    {
        var near = MathF.Max(1, RagdollNumbers(_c).Near); var blend = MathF.Max(0.05f, RagdollNumbers(_c).Blend); var moves = KillClips.Moves;
        for (var r = 0; r < _liveMost; r++)
        {
            var i = _liveOf[r];
            if (i < 0) { if (live.Alone(r) && live.Settled(r)) { if (_slotPiece[r] >= 0) PieceStill(_slotPiece[r], PieceFrameNow(live, r, _slotPiece[r])); live.Release(r); _slotPiece[r] = -1; } continue; } // pieces alone, come to rest
            ref var s = ref _slots[i];
            if (!live.Used(r)) { if (s.Live == r + 1) s.Live = 0; _liveOf[r] = -1; _liveHeld[r] = false; if (_slotPiece[r] >= 0) { _pieces[_slotPiece[r]].Used = false; _slotPiece[r] = -1; } continue; } // the world let them go (a Jolt error): the clips again
            if (s.Live != r + 1 || s.Seen == 0 || s.Kind == ushort.MaxValue) { LiveEnd(r, false); continue; } // gone: his pieces fly on
            var dead = s.Act == Act.Dead;
            if (s.Carrier >= 0 || s.InRoom) { LiveStop(r, ref s, 0); continue; } // carried or inside: the clips again
            if (dead && !live.Dead(r)) live.Died(r);
            if (!dead && s.Holder < 0 && s.MoveWas < KillClips.KnockBase) { LiveStop(r, ref s, blend); continue; } // the rules stand him up (or let him go alive): into his clip
            if (!live.Settled(r)) continue;
            if (dead) FreezeMan(r, i, ref s); // v0.3.2: frozen into a still, his bodies resting where they lie
            else if (live.Age(r) >= RagdollNumbers(_c).Longest) LiveStop(r, ref s, blend);
        }
        BugStops(live); // v0.3.2 (v032-ragdoll): the falling bugs: gone, carried, or come to rest (frozen into a still)
        // The stills: a corpse carried off, seized, thrown again, or gone gives its still back; a piece's is its own until it is taken for another. v0.3.2 (v032-ragdoll): the bugs' stills
        // too; the bodies resting for a still given back leave the world (nothing invisible is left standing), and so do those of a corpse the rules have moved since; a corpse thrown
        // again keeps its still's rows until this pass is over, so a ragdoll started for it starts from the pose it lay in.
        _againN = 0;
        for (var k = 0; k < _stillOf.Length; k++)
        {
            var i = _stillOf[k]; if (i == -1 || i == Reserved) continue;
            if (i <= -2) { ref readonly var q = ref _pieces[-2 - i]; if (!q.Used || q.Still != k) _stillOf[k] = -1; continue; }
            ref var s = ref _slots[i];
            if (s.Still != k + 1 || s.Seen == 0 || s.Kind == ushort.MaxValue || s.Act != Act.Dead || s.Carrier >= 0 || s.Holder >= 0 || s.Aloft || HidesTorn(s.Torn, true, false, _goreLevel)) // carried, seized by a wild bug, or thrown: the clips again (v0.3.2: or hidden, torn apart at Full gore: no unseen body rests there)
            {
                var again = s.Still == k + 1 && s.Aloft && s.Seen != 0 && s.Kind != ushort.MaxValue && s.Act == Act.Dead && s.Carrier < 0 && s.Holder < 0;
                if (s.Still == k + 1) s.Still = 0; Unrest(k);
                if (again && _againN < _again.Length) { _again[_againN++] = (i, k); _stillOf[k] = Reserved; } else _stillOf[k] = -1;
                continue;
            }
            if (_stillRest[k] >= 0 && _restFor[_stillRest[k]] == k && MathF.Abs((float)s.X1 - _restAt[_stillRest[k]].X) + MathF.Abs((float)s.Z1 - _restAt[_stillRest[k]].Y) > 0.5f) Unrest(k); // the rules moved it
            else if (_stillRest[k] is var u && u >= _liveMost && _restFor[u] == k) BugSink(live, u - _liveMost, in s); // a frozen bug's resting bodies sink with its still
            else if (_stillRest[k] is var w && w >= 0 && w < _liveMost && _restFor[w] == k && !_liveBehind && _liveOf[w] < 0 && live.TakeShaken(w)) WakeMan(live, w, i, k, ref s); // v0.3.7 (F25): the ground under him changed: thrown again where he lies
        }
        // Who starts: men near the focus going down now, and men a bug has taken (first: they are the show). Bugs in a move near are noted (a pack move's partners).
        var n = 0; var most = _liveCand.Length; var driven = HeldView.Hands.On ? HeldView.Hands.Body : -1; _moverN = 0; var far = near + 10; _bugCandN = 0;
        for (var i = 0; i < _used; i++)
        {
            ref readonly var s = ref _slots[i]; if (s.Seen == 0 || s.Kind == ushort.MaxValue) continue;
            if (s.MoveWas >= 1 && s.MoveWas <= moves.Length && !_kinds[s.Kind].Human && _moverN < _movers.Length && MathF.Abs((float)s.X1 - _liveFocus.X) < far && MathF.Abs((float)s.Z1 - _liveFocus.Y) < far) _movers[_moverN++] = i;
            if (s.Live == 0 && s.Still == 0 && (uint)s.Kind < (uint)_bugPool.Length && _bugPool[s.Kind] >= 0) { BugCandidate(i, in s, driven); continue; } // v0.3.2 (v032-ragdoll): a dead bug going down
            if (s.Live > 0 || (uint)s.Kind >= (uint)_liveKind.Length || !_liveKind[s.Kind]) continue;
            if (s.Carrier >= 0 || s.InRoom || s.Id == driven || s.Still > 0 || KillClips.Pit(s.MoveWas)) continue; var dead = s.Act == Act.Dead; // v0.3.3 (v033-pit): a man in a Lych's pit plays his clip (he sinks below the ground)
            var held = s.Holder >= 0 && s.MoveWas >= 1 && s.MoveWas <= moves.Length; // v031-ragdoll: held by a bug, at any beat of the move (until he is live he plays the hold's own bake)
            var going = held || (dead ? s.DeadFor < 0.3f || s.Aloft && s.AloftFor < 0.3f /* a maul's toss, a blast */ : s.MoveWas >= KillClips.KnockBase && !KillClips.Dive(s.MoveWas - KillClips.KnockBase) /* the dives are clips (plan D.2) */ && s.MoveT < 0.4f); if (!going) continue;
            float dx = (float)s.X1 - _liveFocus.X, dz = (float)s.Z1 - _liveFocus.Y, d = dx * dx + dz * dz; if (d > near * near) continue;
            if (most == 0) continue; var score = d + (s.Shown ? 0 : 1e7f) - (held ? 1e8f : 0); if (n < most) { _liveCand[n] = i; _liveScore[n++] = score; continue; }
            var worst = 0; for (var k = 1; k < n; k++) if (_liveScore[k] > _liveScore[worst]) worst = k; if (score < _liveScore[worst]) { _liveCand[worst] = i; _liveScore[worst] = score; }
        }
        if (_liveBehind) { n = 0; _bugCandN = 0; } // v0.3.7 (F18): the live world can't keep up with the game's clock (fast time): this tick's dead take the baked falls, which run at game speed
        Array.Sort(_liveScore, _liveCand, 0, n);
        for (var k = 0; k < n; k++)
        {
            var r = TakeLive(live); if (r < 0) break; var i = _liveCand[k]; ref var s = ref _slots[i]; if (!LiveStart(live, r, i, ref s)) continue;
        }
        BugStarts(live); // v0.3.2 (v032-ragdoll)
        for (var a = 0; a < _againN; a++) if (_stillOf[_again[a].Still] == Reserved) _stillOf[_again[a].Still] = -1; _againN = 0; // the stills of the thrown are free again
        Partners();
    }

    /// <summary>A pack move's partners for each held live man: the bugs in the same move nearest the spots the rules walk them to (kills.json partnerAhead/Aside, partner2Ahead/Aside).</summary>
    private void Partners()
    {
        var moves = KillClips.Moves;
        for (var r = 0; r < _liveMost; r++)
        {
            _livePartner[r * 2] = _livePartner[r * 2 + 1] = -1; var i = _liveOf[r]; if (i < 0) continue; ref readonly var s = ref _slots[i]; if (s.Holder < 0 || s.MoveWas < 1 || s.MoveWas > moves.Length) continue;
            var wants = false; foreach (var p in _movePins[s.MoveWas - 1]) if (p.Socket >= 3) wants = true; if (!wants) continue;
            var m = moves[s.MoveWas - 1]; ref readonly var bug = ref _slots[s.Holder];
            for (var k = 0; k < 2; k++)
            {
                var spot = bug.WasAt + Vector3.Transform(new Vector3(k == 0 ? m.PartnerAhead : m.Partner2Ahead, 0, k == 0 ? m.PartnerAside : m.Partner2Aside) * bug.Size, bug.WasTurn); var best = -1; var bestD = 36f; // within 6 m of its spot
                for (var j = 0; j < _moverN; j++)
                {
                    var o = _movers[j]; if (o == s.Holder || o == _livePartner[r * 2] || _slots[o].MoveWas != s.MoveWas) continue; var d = Vector3.DistanceSquared(_slots[o].WasAt, spot); if (d < bestD) { bestD = d; best = o; }
                }
                _livePartner[r * 2 + k] = best;
            }
        }
    }

    /// <summary>A free slot: an unused one past its blend, else one whose dead man has come to rest (frozen first), else the farthest one off screen (its pieces go to the gore as they fly).
    /// -1: none (he keeps the baked falls).</summary>
    private int TakeLive(RagdollLive live)
    {
        for (var r = 0; r < _liveMost; r++) if (_liveOf[r] < 0 && _liveFree[r] <= 0 && !live.Used(r) && !live.Resting(r)) return r;
        var rested = -1; for (var r = 0; r < _liveMost; r++) if (_liveOf[r] < 0 && _liveFree[r] <= 0 && live.Resting(r) && (rested < 0 || _restSince[r] < _restSince[rested])) rested = r; // v0.3.2: the longest at rest, whose bodies then leave
        if (rested >= 0) { ForgetRest(rested); return rested; }
        for (var r = 0; r < _liveMost; r++)
        {
            var i = _liveOf[r]; if (i < 0 || !live.Settled(r) || !live.Dead(r)) continue; ref var s = ref _slots[i]; FreezeMan(r, i, ref s); _liveFree[r] = 0;
            if (!live.Used(r)) { ForgetRest(r); return r; }
        }
        var best = -1; var far = -1f;
        for (var r = 0; r < _liveMost; r++) { var i = _liveOf[r]; if (i < 0 || _slots[i].Shown) continue; float dx = (float)_slots[i].X1 - _liveFocus.X, dz = (float)_slots[i].Z1 - _liveFocus.Y, d = dx * dx + dz * dz; if (d > far) { far = d; best = r; } }
        if (best >= 0) { LiveStop(best, ref _slots[_liveOf[best]], 0, true); _liveFree[best] = 0; }
        return best;
    }

    /// <summary>A still for owner <paramref name="owner"/> (a corpse's crowd slot, or -2 - a piece): a free one, else the oldest whose owner is off screen (a corpse takes its baked death pose
    /// again; a piece is handed to the gore where it lies). -1: none.</summary>
    /// v0.3.2 (v032-ragdoll): <paramref name="bug"/>, from the bugs' own stills (ragdoll.bugStills), so a swarm's dead never push the men's fallen poses out. A still taken from another
    /// lets its resting bodies go.
    private int TakeStill(int owner, bool bug = false)
    {
        int from = bug ? _liveStills : 0, to = bug ? _liveStills + _bugStills : _liveStills;
        for (var k = from; k < to; k++) if (_stillOf[k] == -1) { _stillOf[k] = owner; _stillAt[k] = ++_stillsMade; return k; }
        var best = -1; var oldest = long.MaxValue;
        for (var k = from; k < to; k++) { var o = _stillOf[k]; if (o == -1 || o == Reserved || (o >= 0 ? _slots[o].Shown : _pieces[-2 - o].Shown) || _stillAt[k] >= oldest) continue; oldest = _stillAt[k]; best = k; }
        if (best < 0) return -1; var was = _stillOf[best]; Unrest(best);
        if (was >= 0) { if (_slots[was].Still == best + 1) _slots[was].Still = 0; }
        else { var p = -2 - was; if (_pieces[p].Used && _pieces[p].Still == best) { HandOver(p, StillFrame(best), -1); _pieces[p].Used = false; } }
        _stillOf[best] = owner; _stillAt[best] = ++_stillsMade; return best;
    }

    /// <summary>Starts slot r on the man of crowd slot i, from the clip he is drawn in, where he is drawn, moving as the rules throw him.</summary>
    private bool LiveStart(RagdollLive live, int r, int i, ref Slot s)
    {
        var kind = _kinds[s.Kind]; if (s.Clip >= kind.Source.Clips.Length || _liveStart is null || _livePrev is null) return false; var clip = kind.Source.Clips[s.Clip];
        var t = Math.Clamp(s.T0 + (s.T1 - s.T0) * _blend, 0, clip.Length); Dirtside.Anim.Pose.Sample(clip, t, _liveStart); Dirtside.Anim.Pose.Sample(clip, Math.Max(0, t - OneTick), _livePrev); // v0.3.7 (F23): the clip time he is drawn at (as PoseOf), not the newest tick's
        if (Again(i) is >= 0 and var lay && _liveSkin is { } laid && Dirtside.Anim.Pose.FromSkin(laid, StillFrame(lay), _liveStart)) Copy(_liveStart, _livePrev); // v0.3.2 (v032-ragdoll): thrown again from where he lay: from that pose, not his clip's
        Matrix4x4 model;
        if (s.Holder >= 0 && s.Drawn) { var (at, turn) = HeldBy(ref s, s.WasAt, s.WasTurn); model = Matrix4x4.CreateScale(s.Size) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(at + LastOrigin); } // v031-ragdoll: at the move's hold, where the bug was last drawn (his kill clip is measured from there)
        else if (Again(i) >= 0) { var b = _blend; var turn = Tilt(Vector3.Normalize(Vector3.Lerp(s.Up0, s.Up1, b))) * Facing(s.Yaw0 + (s.Yaw1 - s.Yaw0) * b); model = Matrix4x4.CreateScale(s.Size) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation((float)(s.X0 + (s.X1 - s.X0) * b), s.Y0 + (s.Y1 - s.Y0) * b, (float)(s.Z0 + (s.Z1 - s.Z0) * b)); } // v0.3.7 (F23): thrown again from a still: the plain frame the still was drawn in
        else { var (at, turn) = Where(ref s); model = Matrix4x4.CreateScale(s.Size) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(at + new Vector3((float)_c.OriginX, 0, (float)_c.OriginZ)); } // v0.3.7 (F23): where and how he is drawn now (the blend of the last two ticks), not the newest tick's place
        var push = new Vector3(s.Vel.X, Math.Clamp(s.Rise, -15, 15), s.Vel.Y); if (!float.IsFinite(push.X + push.Y + push.Z)) push = Vector3.Zero; if (push.Length() > 20) push *= 20 / push.Length(); // the rules' throw, never past the fastest they make
        live.Start(r, _liveStart, _livePrev, OneTick, model, push, s.Act == Act.Dead, s.Kind < _liveShapeOf.Length ? _liveShapeOf[s.Kind] : 0); /* v0.3.7 (F15): his kind's own shapes */ _slotPiece[r] = -1; _liveHeld[r] = false; _livePartner[r * 2] = _livePartner[r * 2 + 1] = -1;
        _liveLostBefore[r] = 0; if (_goreLevel > 0) for (var p = 1; p <= TornParts; p++) if ((s.Lost >> p & 1) != 0) { live.Drop(r, p); _liveLostBefore[r] |= (ushort)(1 << p); } // what he lost before (the gore threw it then): out of his ragdoll
        _liveOf[r] = i; s.Live = (short)(r + 1); s.Out = 0; s.LiveFrame = r * PerSlot + _parity; _upOn[r] = false; return true;
    }

    /// <summary>v0.3.7 (F25): a dead man resting in slot r whose ground changed is thrown again from where he lies (RagdollLive.Wake: his own slot, no other is taken): live again, his
    /// still given back.</summary>
    private void WakeMan(RagdollLive live, int r, int i, int k, ref Slot s)
    {
        if (!live.Wake(r)) return; ForgetRest(r); if (_stillOf[k] == i) _stillOf[k] = -1; if (s.Still == k + 1) s.Still = 0;
        _liveOf[r] = i; s.Live = (short)(r + 1); s.Out = 0; s.LiveFrame = r * PerSlot + _parity; _slotPiece[r] = -1; _liveHeld[r] = false; _livePartner[r * 2] = _livePartner[r * 2 + 1] = -1; _liveFree[r] = 0; _upOn[r] = false;
    }

    /// <summary>v0.3.7 (F26): whether a knocked man about to get up lies face down: as his live ragdoll lies, else as the knock threw him.</summary>
    private bool UpFaceDown(in Slot s) => s.Live > 0 && _live is { } live && live.Lying(s.Live - 1, out var down, out _) ? down : KillClips.OnFace(s.MoveWas - KillClips.KnockBase);

    /// <summary>v0.3.7 (F26): as a living man's ragdoll stops for his get-up: the get-up is turned to lie the way his ragdoll lies (hips to chest along the ground), the turn eased back to
    /// the rules' heading over the clip (GetUp), and his last live pose kept to blend out of; so he neither spins round nor rolls over as he rises.</summary>
    private void UpStart(int r, ref Slot s, float blend)
    {
        _upOn[r] = false; var kind = _kinds[s.Kind];
        if (blend <= 0 || s.UpLeft <= 0 || s.UpClip >= kind.Source.Clips.Length || _live is not { } live || _liveSkin is not { } skin || _livePrev is null || _upHips < 0 || _upChest < 0 || !live.Lying(r, out _, out var along)) return;
        var clip = kind.Source.Clips[s.UpClip]; Dirtside.Anim.Pose.Sample(clip, 0, _livePrev); Ragdoll.WorldJoints(skin, _livePrev, _upQ, _upP); var lies = _upP[_upChest] - _upP[_upHips]; // how the clip lies as it begins (model space)
        var drawn = Vector3.Transform(lies, Facing(s.Yaw0 + (s.Yaw1 - s.Yaw0) * _blend)); if (new Vector2(drawn.X, drawn.Z).LengthSquared() < 1e-6f) return;
        var turn = MathF.Atan2(along.X, along.Y) - MathF.Atan2(drawn.X, drawn.Z); turn -= MathF.Tau * MathF.Round(turn / MathF.Tau); if (!float.IsFinite(turn)) return; // Facing's heading: (sin, cos) of the yaw
        var from = _livePoses[r]; var keep = _upFrom[r]; keep.Root = from.Root; Array.Copy(from.Local, keep.Local, Math.Min(from.Local.Length, keep.Local.Length)); keep.Translation = null;
        _upOn[r] = true; _upBorn[r] = s.Born; _upTurn[r] = turn;
    }

    /// <summary>v0.3.7 (F26): a man getting up out of live slot r: his get-up clip as drawn now, turned by what is left of the start's turn (eased out over the clip) and blended out of his
    /// last live pose, written as this frame's live row of the slot. The frame, or -1 (draw his clip).</summary>
    private int GetUp(ref Slot s, int r)
    {
        var kind = _kinds[s.Kind]; if (_liveSkin is not { } skin || s.Clip >= kind.Source.Clips.Length || (uint)_liveRoot >= (uint)skin.Names.Length) return -1; var clip = kind.Source.Clips[s.Clip]; var p = _livePoses[r];
        var t = Math.Clamp(s.T0 + (s.T1 - s.T0) * _blend, 0, clip.Length); Dirtside.Anim.Pose.Sample(clip, t, p); var done = clip.Length > 0 ? Math.Clamp(t / clip.Length, 0, 1) : 1; var ease = 1 - done * done * (3 - 2 * done);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, _upTurn[r] * ease); p.Root = Vector3.Transform(p.Root, turn); p.Local[_liveRoot] = Quaternion.Normalize(turn * p.Local[_liveRoot]);
        if (s.Out > 0 && s.OutAll > 0) { var k = Math.Clamp(s.Out / s.OutAll, 0, 1); s.Out = MathF.Max(0, s.Out - _liveDt); k = k * k * (3 - 2 * k); Dirtside.Anim.Pose.Blend(p, _upFrom[r], k, p); } // his last live pose going out over ragdoll.blend
        if (!float.IsFinite(p.Root.X + p.Root.Y + p.Root.Z)) return -1;
        var frame = r * PerSlot + _parity; Dirtside.Anim.Pose.SkinMatrices(skin, p, _livePalettes[r]); LiveRows.Write(frame, _livePalettes[r]); _upWrote[r] = true; return frame;
    }

    /// <summary>The live slot's man is gone (his body left, or he goes back to his clips): his pieces fly on alone, or keep their last pose if they are at rest; <paramref name="steal"/>: the
    /// slot is wanted for another man, so his pieces go to the gore as they are.</summary>
    private void LiveEnd(int r, bool steal, bool rest = false)
    {
        _liveOf[r] = -1; _liveHeld[r] = false; if (_live is not { } live) return; var p = _slotPiece[r];
        if (p < 0) { if (rest && live.Dead(r)) live.Rest(r); else live.Release(r); return; } // v0.3.2: frozen dead, his bodies rest where they lie
        var frame = PieceFrameNow(live, r, p); ref var q = ref _pieces[p]; q.Riding = false; q.Man = -1; q.Slot = r;
        if (steal) { if (frame >= 0) HandOver(p, frame, r); q.Used = false; live.Release(r); _slotPiece[r] = -1; }
        else if (live.Settled(r) || !live.Leave(r)) { PieceStill(p, frame); live.Release(r); _slotPiece[r] = -1; }
    }

    /// <summary>He stops being live. <paramref name="blend"/> seconds: his last pose is held while his clip comes in over it (the slot waits that long before it is used again).</summary>
    private void LiveStop(int r, ref Slot s, float blend, bool steal = false, bool rest = false)
    {
        if (s.Live == r + 1 && s.Act != Act.Dead) UpStart(r, ref s, blend); else _upOn[r] = false; // v0.3.7 (F26): read his ragdoll before it is let go
        LiveEnd(r, steal, rest);
        if (blend > 0 && s.Live == r + 1 && s.Act != Act.Dead) { var hold = r * PerSlot + 2; LiveRows.CopyFrame(s.LiveFrame, hold); _pass.LiveUpload(hold, 1); s.OutFrame = hold; s.Out = s.OutAll = blend; _liveFree[r] = blend + 0.1f; if (_upOn[r]) _liveFree[r] = MathF.Max(blend, s.UpLeft) + 0.1f; } // v0.3.7 (F26): the slot's rows stay his through his get-up
        s.Live = 0;
    }

    // ---- Pieces (v031-ragdoll) ------------------------------------------------------------------------------------------

    /// <summary>The parts a tear takes with it, as the picture hides them: torn in two, his legs go with the halves (CrowdKills.cs Halves).</summary>
    private ushort PieceBits(int kind, int part) => part == Sim.Battle.BattleSim.ManHalves ? Halves(kind, (ushort)(1 << part)) : (ushort)(1 << part);

    /// <summary>The piece record of live slot r's man (crowd slot i), taken now if he has none. -1: none free (the tear goes to the gore).</summary>
    private int PieceFor(int r, int i)
    {
        if (_slotPiece[r] >= 0) return _slotPiece[r];
        for (var p = 0; p < _pieces.Length; p++)
        {
            if (_pieces[p].Used) continue; ref readonly var s = ref _slots[i]; var at = s.WasAt + LastOrigin; var kind = _kinds[s.Kind];
            _pieces[p] = new LivePiece
            {
                Used = true, Riding = true, Shown = true, Slot = r, Still = -1, Man = i, SimKind = s.SimKind, Born = s.Born, Kind = s.Kind, Look = (uint)(kind.FirstLook + s.Look) | (kind.Source.Coat is null ? 0 : (uint)PaintSchemes.Of(s.Born) << 16),
                Size = s.Size, Own = s.Own, Mud = s.Mud, X = at.X, Y = at.Y, Z = at.Z, Turn = s.WasTurn, WasPose = s.WasPose,
            };
            _slotPiece[r] = p; return p;
        }
        return -1;
    }

    /// <summary>Gore Off: every torn piece goes, riding, flying alone or kept as a still (the men are drawn whole at gore Off, as the gore drops its own pieces then). A riding piece's
    /// bodies leave his ragdoll; a slot holding only pieces is freed; a still is given back (LiveDecide frees it).</summary>
    private void PiecesOff(RagdollLive live)
    {
        for (var p = 0; p < _pieces.Length; p++)
        {
            ref var q = ref _pieces[p]; if (!q.Used) continue; q.Used = false;
            if (q.Slot >= 0 && q.Slot < _liveMost && _slotPiece[q.Slot] == p) { live.DropPieces(q.Slot); _slotPiece[q.Slot] = -1; }
        }
    }

    /// <summary>A piece comes to rest: its pose (live frame <paramref name="frame"/>) is kept as a still of its own, else it goes to the gore where it lies.</summary>
    private void PieceStill(int p, int frame)
    {
        ref var q = ref _pieces[p]; q.Riding = false; q.Man = -1; q.Slot = -1; if (q.Mask == 0 || frame < 0) { q.Used = false; return; }
        var still = TakeStill(-2 - p); if (still < 0) { HandOver(p, frame, -1); q.Used = false; return; }
        LiveRows.CopyFrame(frame, StillFrame(still)); _pass.LiveUpload(StillFrame(still), 1); q.Still = still;
    }

    /// <summary>A piece goes to the gore as the rigid piece of each part it holds (torn in two: the halves, legs and all), where live frame <paramref name="frame"/> has it, moving as live
    /// slot <paramref name="r"/>'s bodies move (-1: at rest).</summary>
    private void HandOver(int p, int frame, int r)
    {
        ref readonly var q = ref _pieces[p]; if (q.Mask == 0 || q.Kind >= _kinds.Length) return; var kind = _kinds[q.Kind]; var halves = (q.Mask >> Sim.Battle.BattleSim.ManHalves & 1) != 0;
        var at = new Vector3((float)q.X, q.Y, (float)q.Z);
        for (var part = 1; part <= Sim.Battle.BattleSim.ManHalves; part++)
        {
            if ((q.Mask >> part & 1) == 0 || halves && part != Sim.Battle.BattleSim.ManHalves && (_legBits[q.Kind] >> part & 1) != 0 || part >= kind.PartJoint.Length || kind.PartJoint[part] < 0 || _restN >= _rest.Length) continue; // torn in two: one piece, legs and all
            var j = kind.PartJoint[part]; var turn = Quaternion.Normalize(q.Turn * LiveRows.TurnOf(frame, j)); var origin = at + Vector3.Transform(LiveRows.Posed(frame, j, Vector3.Zero) * q.Size, q.Turn);
            var speed = r >= 0 && _live is { } live ? live.Velocity(r, RagdollLive.PieceBody(part)) : Vector3.Zero;
            if (float.IsFinite(origin.X + origin.Y + origin.Z)) _rest[_restN++] = new RestingPiece(q.Kind, q.SimKind, q.Born, part, origin, turn, q.Size, speed);
        }
    }

    /// <summary>In PlaceOne, right after a live man: the piece torn off him, drawn from his own pose as a second body showing only the parts he lost there. Its frame is kept as his.</summary>
    private void LiveRide(in Slot s, in CrowdPass.Body on)
    {
        if (_goreLevel == 0 || s.Live <= 0 || s.Live - 1 >= _slotPiece.Length || _slotPiece[s.Live - 1] is not (>= 0 and var p)) return; ref var q = ref _pieces[p]; if (!q.Riding || q.Mask == 0) return;
        q.X = on.Place.X + _c.OriginX; q.Y = on.Place.Y; q.Z = on.Place.Z + _c.OriginZ; q.Turn = on.Turn; q.Size = on.Place.W; q.Look = on.Look; q.Own = on.OldPlace.W; q.Mud = on.Pose.W; q.Hurt = on.OldPose.W; q.Age = on.Age;
        q.Burnt = on.Lost & 0x0FFF0000u; var r = s.Live - 1; var frame = r * PerSlot + PieceRows + _parity; if (_live is not { } live || _liveSkin is not { } skin || !WritePiece(live, skin, r, p, new Vector3(on.Place.X, on.Place.Y, on.Place.Z), on.Turn, on.Place.W, frame)) return;
        var pose = new Vector3(LiveRows.Encode(frame), 0, 0);
        var l = Interlocked.Increment(ref _loadCount) - 1; if (l < _loads.Length) { _loads[l] = on with { Pose = new Vector4(pose, on.Pose.W), OldPose = new Vector4(q.WasPose, on.OldPose.W), Lost = q.Mask | q.Burnt | CrowdPass.PieceBit, Glow = 0 }; _loadKind[l] = s.Kind; _loadPiece[l] = p; }
        q.WasPose = pose;
    }

    /// <summary>In Fill, after the bodies: the pieces alone (their rows written from their slot, in their own frame) and at rest (their stills).</summary>
    private void LivePieces()
    {
        if (_live is not { } live || _goreLevel == 0) return;
        for (var p = 0; p < _pieces.Length; p++)
        {
            ref var q = ref _pieces[p]; if (!q.Used || q.Riding) continue; var at = new Vector3((float)(q.X - _c.OriginX), q.Y, (float)(q.Z - _c.OriginZ)); Vector3 pose;
            if (q.Slot >= 0)
            {
                if (!live.Alone(q.Slot)) { q.Used = false; continue; } // its slot was let go (a Jolt error)
                var frame = PieceFrameNow(live, q.Slot, p); if (frame < 0) continue; _pass.LiveUpload(frame, 1); pose = new Vector3(LiveRows.Encode(frame), 0, 0);
            }
            else if (q.Still >= 0) pose = new Vector3(LiveRows.Encode(StillFrame(q.Still)), 0, 0);
            else { q.Used = false; continue; }
            var l = Interlocked.Increment(ref _loadCount) - 1; if (l >= _loads.Length) return;
            _loads[l] = new CrowdPass.Body { Place = new Vector4(at, q.Size), Turn = q.Turn, OldPlace = new Vector4(at, q.Own), OldTurn = q.Turn, Pose = new Vector4(pose, q.Mud), OldPose = new Vector4(q.WasPose, q.Hurt), Lost = q.Mask | q.Burnt | CrowdPass.PieceBit, Look = q.Look, Age = q.Age };
            _loadKind[l] = q.Kind; _loadPiece[l] = p; q.WasPose = pose;
        }
    }

    /// <summary>Live slot r's pose now as skin matrices (into <paramref name="palette"/>), in the frame of a body drawn at <paramref name="at"/> (render space) turned <paramref name="turn"/>:
    /// his own (<paramref name="pieces"/> false: what was torn off him kept on him), or his pieces' (every body where it flies).</summary>
    private bool PoseLive(RagdollLive live, Skeleton skin, int r, Vector3 at, Quaternion turn, float size, bool pieces, Matrix4x4[] palette)
    {
        var p = live.Current(r, _livePoses[r], pieces); var origin = new Vector3((float)_c.OriginX, 0, (float)_c.OriginZ); var back = Quaternion.Conjugate(turn); size = MathF.Max(0.5f, size);
        if ((uint)_liveRoot < (uint)p.Local.Length) { p.Root = Vector3.Transform(p.Root - origin - at, back) / size; p.Local[_liveRoot] = Quaternion.Normalize(back * p.Local[_liveRoot]); }
        if (!float.IsFinite(p.Root.X + p.Root.Y + p.Root.Z)) return false;
        Dirtside.Anim.Pose.SkinMatrices(skin, p, palette); return true;
    }

    /// <summary>Piece <paramref name="p"/>'s rows from live slot r, in the frame at <paramref name="at"/> turned <paramref name="turn"/>: every body where it flies, and the joints outside its
    /// parts that its seam leans on turned with the part they hold, so its edge never stretches back to where he is. Written as live frame <paramref name="frame"/>.</summary>
    private bool WritePiece(RagdollLive live, Skeleton skin, int r, int p, Vector3 at, Quaternion turn, float size, int frame)
    {
        var palette = _piecePalettes[r]; if (!PoseLive(live, skin, r, at, turn, size, true, palette)) return false;
        ref readonly var q = ref _pieces[p]; var kind = _kinds[q.Kind]; var seams = (uint)q.Kind < (uint)_seams.Length ? _seams[q.Kind] : [];
        for (var part = 0; part < seams.Length && part < kind.PartJoint.Length; part++)
        {
            if ((q.Mask >> part & 1) == 0 || kind.PartJoint[part] is not (>= 0 and var root) || root >= palette.Length) continue;
            var list = seams[part]; for (var k = 0; k < list.Length; k++) { var j = list[k] & 0xFF; var owner = list[k] >> 8; if (owner < 16 && (q.Mask >> owner & 1) != 0 || j >= palette.Length) continue; palette[j] = palette[root]; }
        }
        LiveRows.Write(frame, palette); return true;
    }

    /// <summary>Piece <paramref name="p"/> of live slot r posed now (its own frame: where its man was last drawn), written as this frame's piece rows; the frame, or -1.</summary>
    private int PieceFrameNow(RagdollLive live, int r, int p)
    {
        if (_liveSkin is not { } skin || p < 0) return -1; ref readonly var q = ref _pieces[p]; var at = new Vector3((float)(q.X - _c.OriginX), q.Y, (float)(q.Z - _c.OriginZ));
        var frame = r * PerSlot + PieceRows + _parity; return WritePiece(live, skin, r, p, at, q.Turn, q.Size, frame) ? frame : -1;
    }

    /// <summary>For each part bit of a man's kind, the joints outside that part its points lean on (a seam's weights), each packed with its own part bit above it (255 none).</summary>
    private static int[][] Seams(CrowdKind kind)
    {
        var names = kind.Source.Model.Skeleton?.Names ?? []; var partOf = new int[Math.Max(1, kind.Joints)]; Array.Fill(partOf, 255);
        foreach (var (name, joints) in kind.Source.Parts) { var bit = Array.IndexOf(kind.PartNames, name); if (bit is < 0 or > 15) continue; foreach (var j in joints) if (Array.IndexOf(names, j) is >= 0 and var at && at < partOf.Length) partOf[at] = bit; }
        var sets = Enumerable.Range(0, 16).Select(_ => new HashSet<int>()).ToArray();
        foreach (var lod in kind.Lods) foreach (ref readonly var pt in lod.Points.AsSpan())
        {
            var part = pt.Part < 16 ? (int)pt.Part : pt.Part is >= 32 and < 48 ? (int)pt.Part - 32 : -1; if (part < 0) continue; // a part's own points, and its turned cap (held to the piece too)
            for (var i = 0; i < 4; i++) { if ((pt.Weights >> i * 8 & 255) == 0) break; var j = (int)(pt.Joints >> i * 8 & 255); if (j < partOf.Length && partOf[j] != part) sets[part].Add(j | partOf[j] << 8); }
        }
        return [.. sets.Select(x => x.ToArray())];
    }

    /// <summary>In PlaceOne (a body's own place job): a live man's pose written into this frame's live row, in his own frame (where the rules place him: at, turn); a still's; or the
    /// blend out of his last live pose into his clip. Returns the pose to draw.</summary>
    private Vector3 LivePose(ref Slot s, Vector3 pose, Vector3 at, Quaternion turn)
    {
        if (s.Live < 0) return BugPose(ref s, pose, at, turn); // v0.3.2 (v032-ragdoll): a falling bug (CrowdLive.Bugs.cs)
        if (s.Live > 0 && _live is { } live && _liveSkin is { } skin && s.Live - 1 < _liveMost)
        {
            var r = s.Live - 1; var frame = r * PerSlot + _parity; if (!PoseLive(live, skin, r, at, turn, s.Size, false, _livePalettes[r])) return pose; LiveRows.Write(frame, _livePalettes[r]);
            s.LiveFrame = frame; return new Vector3(LiveRows.Encode(frame), ClipFrame(pose), 0);
        }
        if (s.Still > 0) return new Vector3(LiveRows.Encode(StillFrame(s.Still - 1)), ClipFrame(pose), 0);
        if (s.UpLeft > 0 && s.Clip == s.UpClip && s.OutFrame >= 0 && s.OutFrame / PerSlot is var up && up < _liveMost && _upOn[up] && _upBorn[up] == s.Born && GetUp(ref s, up) is var f and >= 0) return new Vector3(LiveRows.Encode(f), ClipFrame(pose), 0); // v0.3.7 (F26): getting up, turned as his ragdoll lay
        if (s.Out > 0 && s.OutAll > 0) { var k = Math.Clamp(s.Out / s.OutAll, 0, 1); s.Out = MathF.Max(0, s.Out - _liveDt); k = k * k * (3 - 2 * k); return new Vector3(pose.X, LiveRows.Encode(s.OutFrame), k); } // his clip comes in over his last live pose
        return pose;
    }

    /// <summary>A live or still pose carries, in Y, the clip frame he would be drawn in without it (the shaders and props read only X while Z is 0): the ray tracer's far bodies,
    /// whose meshes are made from clip frames only, cast the shadow of that pose, his fall or death, instead of the clip's first frame (RtCrowd.Fill).</summary>
    private static float ClipFrame(Vector3 pose) { var f = pose.Z > 0.5f ? pose.Y : pose.X; return f >= 0 ? f : MathF.Max(0, pose.X); }

    /// <summary>After the bodies are placed: this frame's live rows go to the card.</summary>
    private void LiveUpload()
    {
        if (_live is null) return; BugUpload(); // v0.3.2 (v032-ragdoll)
        for (var r = 0; r < _liveMost; r++) if (_upWrote[r]) { _upWrote[r] = false; _pass.LiveUpload(r * PerSlot + _parity, 1); } // v0.3.7 (F26): a man getting up
        for (var r = 0; r < _liveMost; r++) if (_liveOf[r] >= 0) { _pass.LiveUpload(r * PerSlot + _parity, 1); if (_slotPiece[r] >= 0 && _pieces[_slotPiece[r]].Riding) _pass.LiveUpload(r * PerSlot + PieceRows + _parity, 1); } // v031-ragdoll: and the piece riding his pose
    }

    /// <summary>A load just placed: if it is a piece, whether it was seen (a still is given back only off screen). The list is left clear for the next frame.</summary>
    private void LivePieceSeen(int l, bool shown) { if ((uint)l >= (uint)_loadPiece.Length || _loadPiece[l] is not (>= 0 and var p)) return; if ((uint)p < (uint)_pieces.Length) _pieces[p].Shown = shown; _loadPiece[l] = -1; }

    /// <summary>Seconds this frame covers (picture time), for the blends.</summary>
    private float _liveDt;
}
