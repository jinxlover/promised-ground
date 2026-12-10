using System.Numerics;
using Dirtside.Anim;
using Dirtside.Live;
using Pose = Dirtside.Anim.Pose;
using Dirtside.Sim;

namespace Dirtside.Crowd;

/// <summary>
/// v0.3.1, v031-melee (E:/Dirtside-data/v031-prep/07-bug-melee.md D.2): which men are live ragdolls, and drawing them. Picture only: the rules decide every throw, landing and tear;
/// nothing here goes back to them or online, and nothing is saved (after a load men in the air play the baked falls).
/// - Who gets one: a man near the camera's focus (planet.json ragdoll.near) as he dies, as a dead man is thrown (a maul's toss, a blast), or as a blow, a charge or a truck going over
///   knocks him off his feet; on screen before off, nearest first, as many as there are slots (ragdoll.most). Past that, or far away, he plays the baked falls as before (a number, never
///   a switch). Not a man a bug holds (the kill clips are physics bakes of exactly that hold; he becomes live when it throws him), not one diving clear (the dives are clips), carried,
///   riding, inside or driven by the player.
/// - Each frame: the pelvis is pulled to where the rules have him, the ground is put under him, vehicles and buildings near are boxes and standing bodies near are capsules, each its
///   true size (a big bug lies along its heading), that he meets; the world steps;
///   his pose is written into the live rows in his own frame (where the rules place him), so the clip rows, props and rays read it as they read a clip.
/// - A dead man come to rest is frozen into a still (ragdoll.stills) and keeps that pose until he is carried; a living man stays live until the rules stand him up, then blends into
///   his get-up (ragdoll.blend). Tears turn joints off (never at gore Off).
/// One thread for the physics (the frame's Fill, before the bodies are placed); the pose rows are written by each body's own place job.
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
    private readonly (int Id, int Part)[] _liveTears = new (int, int)[256]; private int _liveTearN;
    private int[] _liveCand = []; private float[] _liveScore = []; private Pose? _liveStart, _livePrev;

    /// <summary>Frames of live rows a war's picture holds: three a slot (this frame's, the last, a hold for blending out), then the stills.</summary>
    private static int LiveFrames(Sim.Battle.BattleData.RagdollData n) => Math.Clamp(n.Most, 0, 256) * 3 + Math.Clamp(n.Stills, 0, 8192);

    /// <summary>Live slots in use now (for the frame-time line).</summary>
    public int LiveNow => _live?.InUse ?? 0;

    private static Sim.Battle.BattleData.RagdollData RagdollNumbers(LiveContext c) => c.Sim is Sim.Battle.IChanging { Data: { } d } ? d.Ragdoll : new Sim.Battle.BattleData.RagdollData();

    /// <summary>Made once, on the first frame after load (Jolt is loaded then). With no Jolt every man keeps the baked falls, said once in the log.</summary>
    private void LiveMake()
    {
        if (_liveTried) return; _liveTried = true; var n = RagdollNumbers(_c);
        if (_rifleKind < 0 || _kinds[_rifleKind].Source.Model.Skeleton is not { } skin || skin.Names.Length > LiveRows.Joints || n.Most <= 0) return;
        // Every obstacle size the war has: a box per vehicle kind (its hull) and per building kind of some height (its walls), a capsule per body kind (upright when it stands taller
        // than it is wide, else lying along its heading: a Tunnel bug is long and low).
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
        try { _live = new RagdollLive(skin, n, [.. boxSizes], [.. capSizes]); }
        catch (Exception e) when (e is RagdollUnavailableException or DllNotFoundException or InvalidOperationException or ArgumentException) { Console.WriteLine($"crowd: no live ragdolls ({e.Message}); men fall with the baked falls"); _live = null; return; }
        _liveSkin = skin; _liveRoot = Array.IndexOf(skin.Parents, -1); _liveMost = _live.Most; _liveStills = Math.Max(0, LiveRows.Frames - _liveMost * 3);
        _liveKind = [.. _kinds.Select(k => k.Human && k.Source.Model.Skeleton is { } s && s.Names.SequenceEqual(skin.Names) && s.Parents.SequenceEqual(skin.Parents) && k.Joints <= LiveRows.Joints)];
        _liveOf = new int[_liveMost]; Array.Fill(_liveOf, -1); _liveFree = new float[_liveMost]; _livePoses = new Pose[_liveMost]; _livePalettes = new Matrix4x4[_liveMost][];
        for (var r = 0; r < _liveMost; r++) { _livePoses[r] = new Pose(skin.Names.Length); _livePalettes[r] = new Matrix4x4[skin.Names.Length]; }
        _stillOf = new int[_liveStills]; Array.Fill(_stillOf, -1); _stillAt = new long[_liveStills]; _liveCand = new int[_liveMost * 4]; _liveScore = new float[_liveMost * 4];
        _liveStart = new Pose(skin.Names.Length); _livePrev = new Pose(skin.Names.Length);
    }

    /// <summary>OnTick: where the camera looks, and a living man's torn parts (the joints go in the next frame).</summary>
    private void LiveTick(LiveContext c)
    {
        _liveFocus = new Vector2((float)(c.Camera.Focus.X + c.OriginX), (float)(c.Camera.Focus.Z + c.OriginZ)); if (_live is null || _goreLevel == 0) return;
        foreach (ref readonly var h in c.Sim.Happenings) if (h.Kind == HappeningKind.PartOff && _liveTearN < _liveTears.Length && Find(h.Body) is >= 0 and var i && _slots[i].Live > 0) _liveTears[_liveTearN++] = (h.Body, h.What);
    }

    /// <summary>Each frame, first in Fill (one thread): who starts and stops, the world's step, and the obstacles.</summary>
    private void LiveFrame()
    {
        LiveMake(); if (_live is not { } live) return; live.Tune(RagdollNumbers(_c)); _parity ^= 1; var now = _c.Time; var dt = double.IsNaN(_liveTime) ? 0 : (float)Math.Clamp(now - _liveTime, 0, 0.1); _liveTime = now; _liveDt = dt;
        for (var r = 0; r < _liveMost; r++) if (_liveFree[r] > 0) _liveFree[r] -= dt;
        for (var t = 0; t < _liveTearN; t++) { var i = Find(_liveTears[t].Id); if (i >= 0 && _slots[i].Live > 0) live.Tear(_slots[i].Live - 1, _liveTears[t].Part); } _liveTearN = 0;
        if (_c.Sim.Tick != _liveTick) { _liveTick = _c.Sim.Tick; LiveDecide(live); }
        if (live.InUse == 0) return;
        // Where the rules have each, the ground under him, and what stands near.
        float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue; var b = _blend;
        for (var r = 0; r < _liveMost; r++)
        {
            var i = _liveOf[r]; if (i < 0) continue; ref var s = ref _slots[i]; float x = (float)(s.X0 + (s.X1 - s.X0) * b), z = (float)(s.Z0 + (s.Z1 - s.Z0) * b); var ground = _c.Sim.Ground(x, z);
            live.Follow(r, new Vector3(x, ground, z), MathF.Max(0, s.LiftNow), s.Holder < 0); live.Ground(r, new Vector3(x, ground, z), Vector3.Lerp(s.Up0, s.Up1, b));
            x0 = MathF.Min(x0, x); z0 = MathF.Min(z0, z); x1 = MathF.Max(x1, x); z1 = MathF.Max(z1, z);
        }
        int nb = 0, nc = 0; const float reach = 3f;
        for (var i = 0; i < _used; i++)
        {
            ref readonly var s = ref _slots[i]; if (s.Seen == 0 || s.Kind == ushort.MaxValue || s.Live > 0 || (uint)s.SimKind >= (uint)_infos.Length) continue; float x = (float)s.X1, z = (float)s.Z1; var kind = _kinds[s.Kind];
            var big = kind.IsVehicle ? 6f : _infos[s.SimKind].Radius; if (x < x0 - reach - big || x > x1 + reach + big || z < z0 - reach - big || z > z1 + reach + big) continue;
            if (kind.IsVehicle && s.Act != Act.Dead && DriveOf(s.SimKind) is { } dk && _liveBoxOf[s.SimKind] >= 0 && nb < _liveBoxes.Length)
            {
                var high = dk.OnSide > 0 ? dk.OnSide : 2.6f; var hull = Tilt(s.Up1) * Facing(s.Yaw1); var rot = hull; var centre = new Vector3(0, high * 0.5f, 0); // a hull as the picture turns it, on its side or roof too
                if (s.Tip1 != 0) { var (off, roll) = TipPose(s.Tip1, dk); centre = Vector3.Transform(centre, roll) + off; rot = Quaternion.Normalize(hull * roll); }
                _liveBoxes[nb++] = (new Vector3(x, s.Y1, z) + Vector3.Transform(centre, hull), _liveBoxOf[s.SimKind], rot); continue;
            }
            if (s.Act == Act.Dead || kind.IsVehicle || nc >= _liveCaps.Length || _liveCapOf[s.SimKind] < 0) continue; var info = _infos[s.SimKind]; var lies = _liveCapLies[s.SimKind];
            _liveCaps[nc++] = (new Vector3(x, s.Y1 + MathF.Max(0.1f, info.Height * 0.5f), z), _liveCapOf[s.SimKind], lies ? Quaternion.Normalize(Facing(s.Yaw1) * LaidAlong) : Quaternion.Identity);
        }
        // Buildings near (plan D.2: their walls are boxes): finished places of some height, as their footprint and height say.
        foreach (ref readonly var p in _c.Sim.Places)
        {
            if (nb >= _liveBoxes.Length) break; if (p.Built < 0.5f || p.Kind >= _liveBoxOf.Length || _liveBoxOf[p.Kind] < 0) continue; var info = _infos[p.Kind];
            float x = (float)p.X, z = (float)p.Z, big = MathF.Max(info.Radius, MathF.Max(info.HalfWide, info.HalfDeep)); if (x < x0 - reach - big || x > x1 + reach + big || z < z0 - reach - big || z > z1 + reach + big) continue;
            _liveBoxes[nb++] = (new Vector3(x, _c.Sim.Ground(x, z) + info.Height * 0.5f, z), _liveBoxOf[p.Kind], Facing(p.Yaw));
        }
        live.Obstacles(_liveBoxes.AsSpan(0, nb), _liveCaps.AsSpan(0, nc), dt); live.Step(dt);
    }

    /// <summary>On a new tick: who stops being live (frozen into a still, blended into his get-up, carried, held), and who starts.</summary>
    private void LiveDecide(RagdollLive live)
    {
        var near = MathF.Max(1, RagdollNumbers(_c).Near); var blend = MathF.Max(0.05f, RagdollNumbers(_c).Blend);
        for (var r = 0; r < _liveMost; r++)
        {
            var i = _liveOf[r]; if (i < 0) continue; ref var s = ref _slots[i];
            if (s.Live != r + 1 || s.Seen == 0 || s.Kind == ushort.MaxValue) { live.Release(r); _liveOf[r] = -1; continue; }
            var dead = s.Act == Act.Dead;
            if (s.Carrier >= 0 || s.Holder >= 0 || s.InRoom) { LiveStop(r, ref s, 0); continue; } // carried, held by a bug, or inside: the clips again
            if (dead && !live.Dead(r)) live.Died(r);
            if (!dead && s.MoveWas < KillClips.KnockBase) { LiveStop(r, ref s, blend); continue; } // the rules stand him up: into his get-up
            if (!live.Settled(r)) continue;
            if (dead) { var still = TakeStill(i); if (still >= 0) { LiveRows.CopyFrame(s.LiveFrame, _liveMost * 3 + still); _pass.LiveUpload(_liveMost * 3 + still, 1); s.Still = (short)(still + 1); } LiveStop(r, ref s, 0); }
            else if (live.Age(r) >= RagdollNumbers(_c).Longest) LiveStop(r, ref s, blend);
        }
        // The stills: a corpse carried off, seized, thrown again, or gone gives its still back.
        for (var k = 0; k < _liveStills; k++)
        {
            var i = _stillOf[k]; if (i < 0) continue; ref var s = ref _slots[i];
            if (s.Still != k + 1 || s.Seen == 0 || s.Kind == ushort.MaxValue || s.Act != Act.Dead || s.Carrier >= 0 || s.Holder >= 0 || s.Aloft) { if (s.Still == k + 1) s.Still = 0; _stillOf[k] = -1; } // carried, seized by a wild bug, or thrown: the clips again
        }
        // Who starts: men near the focus going down now.
        var n = 0; var most = _liveCand.Length; var driven = HeldView.Hands.On ? HeldView.Hands.Body : -1;
        for (var i = 0; i < _used; i++)
        {
            ref readonly var s = ref _slots[i]; if (s.Seen == 0 || s.Kind == ushort.MaxValue || s.Live > 0 || (uint)s.Kind >= (uint)_liveKind.Length || !_liveKind[s.Kind]) continue;
            if (s.Carrier >= 0 || s.Holder >= 0 || s.InRoom || s.Id == driven || s.Still > 0) continue; var dead = s.Act == Act.Dead;
            var going = dead ? s.DeadFor < 0.3f || s.Aloft && s.AloftFor < 0.3f /* a maul's toss, a blast */ : s.MoveWas >= KillClips.KnockBase && !KillClips.Dive(s.MoveWas - KillClips.KnockBase) /* the dives are clips (plan D.2) */ && s.MoveT < 0.4f; if (!going) continue;
            float dx = (float)s.X1 - _liveFocus.X, dz = (float)s.Z1 - _liveFocus.Y, d = dx * dx + dz * dz; if (d > near * near) continue;
            var score = d + (s.Shown ? 0 : 1e7f); if (n < most) { _liveCand[n] = i; _liveScore[n++] = score; continue; }
            var worst = 0; for (var k = 1; k < n; k++) if (_liveScore[k] > _liveScore[worst]) worst = k; if (score < _liveScore[worst]) { _liveCand[worst] = i; _liveScore[worst] = score; }
        }
        Array.Sort(_liveScore, _liveCand, 0, n);
        for (var k = 0; k < n; k++)
        {
            var r = TakeLive(live); if (r < 0) break; var i = _liveCand[k]; ref var s = ref _slots[i]; if (!LiveStart(live, r, i, ref s)) continue;
        }
    }

    /// <summary>A free slot: an unused one past its blend, else one whose dead man has come to rest (frozen first), else the farthest one off screen. -1: none (he keeps the baked falls).</summary>
    private int TakeLive(RagdollLive live)
    {
        for (var r = 0; r < _liveMost; r++) if (_liveOf[r] < 0 && _liveFree[r] <= 0 && !live.Used(r)) return r;
        for (var r = 0; r < _liveMost; r++)
        {
            var i = _liveOf[r]; if (i < 0 || !live.Settled(r) || !live.Dead(r)) continue; ref var s = ref _slots[i]; var still = TakeStill(i);
            if (still >= 0) { LiveRows.CopyFrame(s.LiveFrame, _liveMost * 3 + still); _pass.LiveUpload(_liveMost * 3 + still, 1); s.Still = (short)(still + 1); } LiveStop(r, ref s, 0); _liveFree[r] = 0; return r;
        }
        var best = -1; var far = -1f;
        for (var r = 0; r < _liveMost; r++) { var i = _liveOf[r]; if (i < 0 || _slots[i].Shown) continue; float dx = (float)_slots[i].X1 - _liveFocus.X, dz = (float)_slots[i].Z1 - _liveFocus.Y, d = dx * dx + dz * dz; if (d > far) { far = d; best = r; } }
        if (best >= 0) { LiveStop(best, ref _slots[_liveOf[best]], 0); _liveFree[best] = 0; }
        return best;
    }

    /// <summary>A still for the corpse in slot <paramref name="i"/>: a free one, else the oldest whose corpse is off screen (that corpse takes its baked death pose again). -1: none.</summary>
    private int TakeStill(int i)
    {
        for (var k = 0; k < _liveStills; k++) if (_stillOf[k] < 0) { _stillOf[k] = i; _stillAt[k] = ++_stillsMade; return k; }
        var best = -1; var oldest = long.MaxValue; for (var k = 0; k < _liveStills; k++) { var o = _stillOf[k]; if (o >= 0 && !_slots[o].Shown && _stillAt[k] < oldest) { oldest = _stillAt[k]; best = k; } }
        if (best < 0) return -1; ref var was = ref _slots[_stillOf[best]]; if (was.Still == best + 1) was.Still = 0; _stillOf[best] = i; _stillAt[best] = ++_stillsMade; return best;
    }

    /// <summary>Starts slot r on the man of crowd slot i, from the clip he is drawn in, where he is drawn, moving as the rules throw him.</summary>
    private bool LiveStart(RagdollLive live, int r, int i, ref Slot s)
    {
        var kind = _kinds[s.Kind]; if (s.Clip >= kind.Source.Clips.Length || _liveStart is null || _livePrev is null) return false; var clip = kind.Source.Clips[s.Clip];
        var t = Math.Clamp(s.T1, 0, clip.Length); Dirtside.Anim.Pose.Sample(clip, t, _liveStart); Dirtside.Anim.Pose.Sample(clip, Math.Max(0, t - Dt), _livePrev);
        var turn = Tilt(s.Up1) * Facing(s.Yaw1); var model = Matrix4x4.CreateScale(s.Size) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation((float)s.X1, s.Y1, (float)s.Z1);
        var push = new Vector3(s.Vel.X, Math.Clamp(s.Rise, -15, 15), s.Vel.Y); if (!float.IsFinite(push.X + push.Y + push.Z)) push = Vector3.Zero; if (push.Length() > 20) push *= 20 / push.Length(); // the rules' throw, never past the fastest they make
        live.Start(r, _liveStart, _livePrev, Dt, model, push, s.Act == Act.Dead);
        if (_goreLevel > 0) for (var p = 1; p <= 6; p++) if ((s.Lost >> p & 1) != 0) live.Tear(r, p); // what he has already lost
        _liveOf[r] = i; s.Live = (short)(r + 1); s.Out = 0; s.LiveFrame = r * 3 + _parity; return true;
    }

    /// <summary>He stops being live. <paramref name="blend"/> seconds: his last pose is held while his clip comes in over it (the slot waits that long before it is used again).</summary>
    private void LiveStop(int r, ref Slot s, float blend)
    {
        _live?.Release(r); _liveOf[r] = -1;
        if (blend > 0 && s.Live == r + 1 && s.Act != Act.Dead) { var hold = r * 3 + 2; LiveRows.CopyFrame(s.LiveFrame, hold); _pass.LiveUpload(hold, 1); s.OutFrame = hold; s.Out = s.OutAll = blend; _liveFree[r] = blend + 0.1f; }
        s.Live = 0;
    }

    /// <summary>In PlaceOne (a body's own place job): a live man's pose written into this frame's live row, in his own frame (where the rules place him: at, turn); a still's; or the
    /// blend out of his last live pose into his clip. Returns the pose to draw.</summary>
    private Vector3 LivePose(ref Slot s, Vector3 pose, Vector3 at, Quaternion turn)
    {
        if (s.Live > 0 && _live is { } live && _liveSkin is { } skin && s.Live - 1 < _liveMost)
        {
            var r = s.Live - 1; var p = live.Current(r, _livePoses[r]); var origin = new Vector3((float)_c.OriginX, 0, (float)_c.OriginZ); var back = Quaternion.Conjugate(turn); var size = MathF.Max(0.5f, s.Size);
            if ((uint)_liveRoot < (uint)p.Local.Length) { p.Root = Vector3.Transform(p.Root - origin - at, back) / size; p.Local[_liveRoot] = Quaternion.Normalize(back * p.Local[_liveRoot]); }
            if (!float.IsFinite(p.Root.X + p.Root.Y + p.Root.Z)) return pose;
            Dirtside.Anim.Pose.SkinMatrices(skin, p, _livePalettes[r]); var frame = r * 3 + _parity; LiveRows.Write(frame, _livePalettes[r]); s.LiveFrame = frame; return new Vector3(LiveRows.Encode(frame), ClipFrame(pose), 0);
        }
        if (s.Still > 0) return new Vector3(LiveRows.Encode(_liveMost * 3 + s.Still - 1), ClipFrame(pose), 0);
        if (s.Out > 0 && s.OutAll > 0) { var k = Math.Clamp(s.Out / s.OutAll, 0, 1); s.Out = MathF.Max(0, s.Out - _liveDt); k = k * k * (3 - 2 * k); return new Vector3(pose.X, LiveRows.Encode(s.OutFrame), k); } // his clip comes in over his last live pose
        return pose;
    }

    /// <summary>A live or still pose carries, in Y, the clip frame he would be drawn in without it (the shaders and props read only X while Z is 0): the ray tracer's far bodies,
    /// whose meshes are made from clip frames only, cast the shadow of that pose, his fall or death, instead of the clip's first frame (RtCrowd.Fill).</summary>
    private static float ClipFrame(Vector3 pose) { var f = pose.Z > 0.5f ? pose.Y : pose.X; return f >= 0 ? f : MathF.Max(0, pose.X); }

    /// <summary>After the bodies are placed: this frame's live rows go to the card.</summary>
    private void LiveUpload() { if (_live is null) return; for (var r = 0; r < _liveMost; r++) if (_liveOf[r] >= 0) _pass.LiveUpload(r * 3 + _parity, 1); }

    /// <summary>Seconds this frame covers (picture time), for the blends.</summary>
    private float _liveDt;
}
