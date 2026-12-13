using System.Numerics;
using Dirtside.Anim;
using Dirtside.Live;
using Pose = Dirtside.Anim.Pose;
using Dirtside.Sim;

namespace Dirtside.Crowd;

/// <summary>
/// v0.3.2 (v032-ragdoll, G17; plan E:/Dirtside-data/v032-prep/plan-v032-ragdoll.md section 4): dead bugs near the camera fall as live ragdolls (Anim/RagdollLive.Bugs.cs). Picture only:
/// the rules decide every death, throw, landing and torn limb (BattleSim.Thrown.cs); nothing here goes back to them or online, and nothing is saved (after a load a dead bug lies in
/// its death clip's pose).
/// - Pools: one per bug model (kinds that share a model share its slots), ragdoll.bugSlots slots for a small model, ragdoll.bugSlotsBig for one of 1.2 m or more (the Bier, the Hive
///   guard, the Tunnel bug), built at ragdoll.bugSizeBands sizes over the drawn bugs' spread; a start takes a free slot of the nearest size.
/// - Who gets one: a dead bug within ragdoll.bugNear of the camera's focus going down now (just dead, or thrown again by a later blast), not carried, not inside, not hidden (torn
///   apart at Full gore); thrown first, then on screen before off, then nearest; at most ragdoll.bugMost falling at once. Past that it dies as before (its clip and tumble).
/// - It starts from the pose it is drawn in (thrown again from where it lay: that still's pose), moving as the rules throw it, and its joints curl toward the pose its death clip
///   holds (the legs fold in under it; burnt ones tighter). Each limb or head it loses while it falls leaves its ragdoll and is handed to the gore from where the ragdoll has it.
/// - Come to rest it is frozen into a still of the bugs' own (ragdoll.bugStills) and its bodies stay in the world as still obstacles until the slot is wanted again, so the dead pile
///   up; carried, thrown again or gone, the still is given back and the bodies leave with it. The men's dead rest the same way (one path).
/// Nothing is allocated per frame: every list, pose and row is made when the war's picture starts.
/// </summary>
public sealed partial class CrowdPart
{
    /// <summary>Frames of live rows a bug's slot holds: this frame's and last (by parity). No hold, no pieces.</summary>
    private const int BugRows = 2;
    /// <summary>Parts a falling bug can hand to the gore (four legs, two arms, the head).</summary>
    private const int BugParts = 9; // v0.3.3 (v033-bomber): legs, arms, head, and a Mourner's two wings
    /// <summary>A still kept for a body thrown again until the pass that may start its ragdoll is over.</summary>
    private const int Reserved = int.MinValue;

    /// <summary>The pools planned as the crowd was made: a bug model's kinds, its slots, the spread of its drawn sizes; and each plan's pool in the live world (-1: its fit failed).</summary>
    private (string Model, int[] Kinds, int Slots, float Least, float Most, bool Big)[] _bugPlan = []; /* v0.3.7 (F34): Big, a big bug's model (its ground is finer) */ private int[] _planLive = [];
    private int _bugMost, _bugStills, _bugFrame0, _stillFrame0;
    /// <summary>By bug slot: its crowd slot (-1 none), the parts already out of its ragdoll, whether its pose was written since it started.</summary>
    private int[] _bugOf = []; private ushort[] _bugLost = []; private bool[] _bugDrawn = [];
    /// <summary>By crowd kind: its pool (-1 none). By pool: the parts with a body of their own (a leg, an arm, the head), and scratch poses for a start and the curl's target.</summary>
    private int[] _bugPool = []; private ushort[] _bugLimbBits = []; private Pose[] _bugStart = [], _bugPrev = [], _bugAim = [];
    /// <summary>By bug slot: its pose and palette (its model's skeleton).</summary>
    private Pose[] _bugPoses = []; private Matrix4x4[][] _bugPalettes = [];
    private readonly int[] _bugCand = new int[1024]; private readonly float[] _bugScore = new float[1024]; private int _bugCandN;
    /// <summary>Resting bodies (plan 4e). By still: the slot whose bodies rest for it (men's r, bugs' men + r; -1 none). By slot: the still it rests for, where its body lay, since when.</summary>
    private int[] _stillRest = [], _restFor = []; private Vector2[] _restAt = []; private long[] _restSince = []; private long _restsMade;
    /// <summary>Stills given back this tick to bodies thrown again: a ragdoll started for one starts from its pose.</summary>
    private readonly (int Slot, int Still)[] _again = new (int, int)[256]; private int _againN;

    /// <summary>The live frame of still <paramref name="k"/> (the men's first, then the bugs').</summary>
    private int StillFrame(int k) => _stillFrame0 + k;
    /// <summary>Bug slot <paramref name="r"/>'s live frame of parity <paramref name="parity"/>.</summary>
    private int BugFrame(int r, int parity) => _bugFrame0 + r * BugRows + parity;

    /// <summary>The bugs' pools, as the crowd is made (before the live rows are sized): every bug kind whose skeleton the bug rig fits, by model. Returns their slots.</summary>
    private int BugPlan(Sim.Battle.BattleData.RagdollData n)
    {
        var plan = new List<(string, int[], int, float, float, bool)>(); var seen = new Dictionary<string, List<int>>();
        for (var k = 0; k < _kinds.Length && k < _heap; k++)
        {
            var kind = _kinds[k]; if (kind.Human || kind.Stems /* v0.3.10 (v0310-bugs-seen): a Rocket bug dies by its clips: its four stalks fall by them, no ragdoll body carries them */ || kind.Source.Painted || !BugRagdoll.Fits(kind.Source.Model.Skeleton) || kind.Lods.Length == 0) continue;
            var path = kind.Source.Model.Path; if (!seen.TryGetValue(path, out var list)) seen[path] = list = []; list.Add(k);
        }
        foreach (var (path, kinds) in seen)
        {
            float radius = 0; var small = false;
            for (var sk = 0; sk < _infos.Length && sk < _kindOf.Length; sk++) if (_kindOf[sk] >= 0 && kinds.Contains(_kindOf[sk])) { radius = MathF.Max(radius, _infos[sk].Radius); small |= _infos[sk].Radius < 2; }
            var slots = radius >= 1.2f ? Math.Clamp(n.BugSlotsBig, 0, 32) : Math.Clamp(n.BugSlots, 0, 64); if (slots == 0) continue;
            plan.Add((path, [.. kinds], slots, 0.92f, small || radius == 0 ? 1.08f : 1.0f, radius >= 1.2f)); // the drawn sizes: CrowdPart.Step's s.Size
        }
        _bugPlan = [.. plan]; return plan.Sum(p => p.Item3);
    }

    /// <summary>Each planned pool's rig, fitted to its model's mesh (its first level of detail: each point's place and the joint that carries it most), at ragdoll.bugSizeBands sizes.</summary>
    private List<(RagdollRig, int)> BugRigs(Sim.Battle.BattleData.RagdollData n)
    {
        var rigs = new List<(RagdollRig, int)>(); _planLive = new int[_bugPlan.Length]; Array.Fill(_planLive, -1); var bands = Math.Clamp(n.BugSizeBands, 1, 8);
        for (var p = 0; p < _bugPlan.Length; p++)
        {
            var (model, kinds, slots, least, most, big) = _bugPlan[p]; var kind = _kinds[kinds[0]]; if (kind.Source.Model.Skeleton is not { } skeleton) continue; var points = kind.Lods[0].Points;
            var at = new List<Vector3>(points.Length); var joint = new List<byte>(points.Length);
            foreach (ref readonly var pt in points.AsSpan())
            {
                if (pt.Part is >= 16 and < 48) continue; // a stump's cap, seen only once a part is gone
                int best = 0, weight = -1; for (var i = 0; i < 4; i++) { var w = (int)(pt.Weights >> i * 8 & 255); if (w > weight) { weight = w; best = (int)(pt.Joints >> i * 8 & 255); } }
                at.Add(pt.Position); joint.Add((byte)best);
            }
            try
            {
                var rig = BugRagdoll.Fit(Path.GetFileNameWithoutExtension(model), skeleton, [.. at], [.. joint], kind.PartNames, n.BugLeastMass);
                rig.Bands = [.. Enumerable.Range(0, bands).Select(b => least + (most - least) * (b + 0.5f) / bands)]; rig.Big = big; _planLive[p] = rigs.Count; rigs.Add((rig, slots));
            }
            catch (ArgumentException e) { Console.WriteLine($"crowd: no bug ragdolls for {Path.GetFileName(model)} ({e.Message}); they die as before"); }
        }
        return rigs;
    }

    /// <summary>Where the bugs' rows and the stills begin, once the live world is made; the stills get what the rows have room for.</summary>
    private void BugFrames(RagdollLive live, Sim.Battle.BattleData.RagdollData n)
    {
        _bugMost = live.BugMost; _bugFrame0 = _liveMost * PerSlot; _stillFrame0 = _bugFrame0 + _bugMost * BugRows; var room = Math.Max(0, LiveRows.Frames - _stillFrame0);
        _liveStills = Math.Min(Math.Clamp(n.Stills, 0, 8192), room); _bugStills = _bugMost > 0 ? Math.Min(Math.Clamp(n.BugStills, 0, 8192), room - _liveStills) : 0;
    }

    /// <summary>The bugs' slots, poses and the resting bodies' books, made with the live world.</summary>
    private void BugMake(RagdollLive live, Sim.Battle.BattleData.RagdollData n)
    {
        _bugOf = new int[_bugMost]; Array.Fill(_bugOf, -1); _bugLost = new ushort[_bugMost]; _bugDrawn = new bool[_bugMost]; _bugPoses = new Pose[_bugMost]; _bugPalettes = new Matrix4x4[_bugMost][];
        for (var r = 0; r < _bugMost; r++) { var bones = live.BugRig(r)!.Skeleton.Names.Length; _bugPoses[r] = new Pose(bones); _bugPalettes[r] = new Matrix4x4[bones]; }
        var pools = live.BugPools; _bugLimbBits = new ushort[pools]; _bugStart = new Pose[pools]; _bugPrev = new Pose[pools]; _bugAim = new Pose[pools];
        for (var p = 0; p < pools; p++)
        {
            var (first, count) = live.BugPool(p); if (count == 0 || live.BugRig(first) is not { } rig) { _bugStart[p] = _bugPrev[p] = _bugAim[p] = new Pose(1); continue; } var bones = rig.Skeleton.Names.Length;
            _bugStart[p] = new Pose(bones); _bugPrev[p] = new Pose(bones); _bugAim[p] = new Pose(bones); for (var b = 0; b < Math.Min(16, rig.PartBody.Length); b++) if (rig.PartBody[b] >= 0) _bugLimbBits[p] |= (ushort)(1 << b);
        }
        _bugPool = new int[_kinds.Length]; Array.Fill(_bugPool, -1);
        for (var p = 0; p < _bugPlan.Length && p < _planLive.Length; p++) { if (_planLive[p] < 0 || live.BugPool(_planLive[p]).Count == 0) continue; foreach (var k in _bugPlan[p].Kinds) _bugPool[k] = _planLive[p]; }
        _stillRest = new int[_stillOf.Length]; Array.Fill(_stillRest, -1); _restFor = new int[_liveMost + _bugMost]; Array.Fill(_restFor, -1); _restAt = new Vector2[_restFor.Length]; _restSince = new long[_restFor.Length];
        var say = _bugPlan.Length == 0 ? "none" : string.Join(", ", Enumerable.Range(0, pools).Select(p => (p, live.BugPool(p))).Where(x => x.Item2.Count > 0).Select(x => $"{live.BugRig(x.Item2.First)!.Name} {x.Item2.Count}"));
        Console.WriteLine($"crowd: bug ragdolls: {say}; {_bugStills} bug stills");
    }

    // ---- Resting bodies (shared with the men) ----------------------------------------------------------------------

    /// <summary>A dead man come to rest: frozen into a still (if one is free) and his bodies rest where they lie; else he goes back to his death clip's pose as before.</summary>
    private void FreezeMan(int r, int i, ref Slot s)
    {
        var still = TakeStill(i); if (still >= 0) { LiveRows.CopyFrame(s.LiveFrame, StillFrame(still)); _pass.LiveUpload(StillFrame(still), 1); s.Still = (short)(still + 1); }
        var x = (float)s.X1; var z = (float)s.Z1; LiveStop(r, ref s, 0, false, still >= 0);
        if (still >= 0 && _live is { } live && live.Resting(r)) MarkRest(r, still, x, z);
    }

    private void MarkRest(int u, int still, float x, float z)
    {
        if ((uint)u >= (uint)_restFor.Length || (uint)still >= (uint)_stillRest.Length) return; ForgetRest(u); _restFor[u] = still; _stillRest[still] = u; _restAt[u] = new Vector2(x, z); _restSince[u] = ++_restsMade;
    }

    /// <summary>Slot <paramref name="u"/> is taken again (its bodies leave as it starts): it no longer rests for any still.</summary>
    private void ForgetRest(int u)
    {
        if ((uint)u >= (uint)_restFor.Length || _restFor[u] < 0) return; var k = _restFor[u]; if ((uint)k < (uint)_stillRest.Length && _stillRest[k] == u) _stillRest[k] = -1; _restFor[u] = -1;
    }

    /// <summary>Still <paramref name="k"/> is given back (or taken for another): the bodies resting for it leave the world.</summary>
    private void Unrest(int k)
    {
        if ((uint)k >= (uint)_stillRest.Length || _stillRest[k] is not (>= 0 and var u)) return; _stillRest[k] = -1; if (_restFor[u] != k) return; _restFor[u] = -1; if (_live is not { } live) return;
        if (u < _liveMost) { if (live.Resting(u)) live.Release(u); } else if (live.BugResting(u - _liveMost)) live.ReleaseBug(u - _liveMost);
    }

    /// <summary>The still crowd slot <paramref name="i"/> lay in until it was thrown again this tick, or -1.</summary>
    private int Again(int i) { for (var a = 0; a < _againN; a++) if (_again[a].Slot == i) return _again[a].Still; return -1; }

    private static void Copy(Pose from, Pose into) { into.Root = from.Root; Array.Copy(from.Local, into.Local, Math.Min(from.Local.Length, into.Local.Length)); into.Translation = null; }

    // ---- Who falls, and when it stops -------------------------------------------------------------------------------

    /// <summary>In LiveDecide's pass over the bodies: a dead bug of a pooled kind going down now near the focus is a candidate (thrown first, then on screen, then nearest).</summary>
    private void BugCandidate(int i, in Slot s, int driven)
    {
        if (_bugMost == 0 || s.Act != Act.Dead || s.Carrier >= 0 || s.InRoom || s.Holder >= 0 || s.Id == driven || HidesTorn(s.Torn, true, false, _goreLevel)) return;
        if (!(s.DeadFor < 0.3f || s.Aloft && s.AloftFor < 0.3f)) return; // just dead, or thrown again (a blast, a fall off a back)
        var n = RagdollNumbers(_c); var near = MathF.Max(1, n.BugNear); float dx = (float)s.X1 - _liveFocus.X, dz = (float)s.Z1 - _liveFocus.Y, d = dx * dx + dz * dz; if (d > near * near) return;
        var score = d + (s.Shown ? 0 : 1e7f) - (s.Aloft ? 1e8f : 0); var most = Math.Min(_bugCand.Length, Math.Max(4, Math.Clamp(n.BugMost, 0, 256) * 4));
        if (_bugCandN < most) { _bugCand[_bugCandN] = i; _bugScore[_bugCandN++] = score; return; }
        var worst = 0; for (var k = 1; k < _bugCandN; k++) if (_bugScore[k] > _bugScore[worst]) worst = k; if (score < _bugScore[worst]) { _bugCand[worst] = i; _bugScore[worst] = score; }
    }

    /// <summary>The candidates start, best first, while fewer than ragdoll.bugMost fall.</summary>
    private void BugStarts(RagdollLive live)
    {
        if (_bugCandN == 0) return; Array.Sort(_bugScore, _bugCand, 0, _bugCandN); var most = Math.Clamp(RagdollNumbers(_c).BugMost, 0, 256);
        for (var k = 0; k < _bugCandN; k++)
        {
            if (live.BugInUse >= most) break; var i = _bugCand[k]; ref var s = ref _slots[i]; if (s.Live != 0 || s.Kind >= _bugPool.Length || _bugPool[s.Kind] < 0 || s.Clip >= _kinds[s.Kind].Source.Clips.Length) continue; // drawn from a clip of its own (not the bare rest pose)
            var r = TakeBug(live, _bugPool[s.Kind], s.Size); if (r < 0) continue; LiveStartBug(live, r, i, ref s);
        }
        _bugCandN = 0;
    }

    /// <summary>A slot of pool <paramref name="pool"/> for a bug drawn at <paramref name="size"/>: a free one of the nearest size, else one resting the longest (its bodies leave), else
    /// one come to rest (frozen now), else the farthest off screen (it goes back to its clip). -1: none (it dies as before).</summary>
    private int TakeBug(RagdollLive live, int pool, float size)
    {
        var (first, count) = live.BugPool(pool); if (count == 0 || live.BugRig(first) is not { } rig) return -1; var want = rig.BandOf(size); var best = -1; var bestScore = double.MaxValue;
        for (var r = first; r < first + count; r++)
        {
            if (_bugOf[r] >= 0 || live.BugUsed(r)) continue; var resting = live.BugResting(r);
            var score = (resting ? 1e15 : 0) + Math.Abs(live.BugBand(r) - want) * 1e13 + (resting ? _restSince[_liveMost + r] : 0); if (score < bestScore) { bestScore = score; best = r; }
        }
        if (best >= 0) { ForgetRest(_liveMost + best); return best; }
        for (var r = first; r < first + count; r++)
        {
            if (_bugOf[r] < 0 || !live.BugSettled(r)) continue; var score = (double)Math.Abs(live.BugBand(r) - want); if (score < bestScore) { bestScore = score; best = r; }
        }
        if (best >= 0) { BugFreeze(live, best, ref _slots[_bugOf[best]]); ForgetRest(_liveMost + best); return best; }
        var far = -1f;
        for (var r = first; r < first + count; r++) { var i = _bugOf[r]; if (i < 0 || _slots[i].Shown) continue; float dx = (float)_slots[i].X1 - _liveFocus.X, dz = (float)_slots[i].Z1 - _liveFocus.Y, d = dx * dx + dz * dz; if (d > far) { far = d; best = r; } }
        if (best >= 0) BugStop(live, best, ref _slots[_bugOf[best]]);
        return best;
    }

    /// <summary>Starts bug slot r on the dead bug of crowd slot i: from the pose it is drawn in (thrown again from a still: that still's pose), where it is drawn, moving as the rules
    /// throw it; its joints curl toward its death clip's held pose; the parts it already lost (the gore threw them then) leave its ragdoll.</summary>
    private void LiveStartBug(RagdollLive live, int r, int i, ref Slot s)
    {
        var kind = _kinds[s.Kind]; var pool = _bugPool[s.Kind]; if (live.BugRig(r) is not { } rig || s.Clip >= kind.Source.Clips.Length) { live.ReleaseBug(r); return; } var start = _bugStart[pool]; var prev = _bugPrev[pool];
        Vector3 at; Quaternion turn; var b = _blend;
        if (Again(i) is >= 0 and var lay && Dirtside.Anim.Pose.FromSkin(rig.Skeleton, StillFrame(lay), start))
        {
            // From the still it lay in: drawn in its plain frame (no drop, slant or tumble), so the frame is the one the still was drawn in.
            Copy(start, prev); at = new Vector3((float)(s.X0 + (s.X1 - s.X0) * b - _c.OriginX), s.Y0 + (s.Y1 - s.Y0) * b, (float)(s.Z0 + (s.Z1 - s.Z0) * b - _c.OriginZ));
            turn = Tilt(Vector3.Normalize(Vector3.Lerp(s.Up0, s.Up1, b))) * Facing(s.Yaw0 + (s.Yaw1 - s.Yaw0) * b);
        }
        else
        {
            // From its clip as drawn (PoseOf's time: small dead stop in the last third of it).
            var clip = kind.Source.Clips[s.Clip]; var t = s.T0 + (s.T1 - s.T0) * b; if (s.Hold && kind.Centre.Y < 1.1f) t = MathF.Min(t, kind.Clips[s.Clip].Length * (0.68f + 0.32f * Hash(s.Born, 12)));
            t = Math.Clamp(t, 0, clip.Length); Dirtside.Anim.Pose.Sample(clip, t, start); Dirtside.Anim.Pose.Sample(clip, MathF.Max(0, t - OneTick), prev); (at, turn) = Where(ref s);
        }
        var push = new Vector3(s.Vel.X, Math.Clamp(s.Rise, -15, 15), s.Vel.Y); if (!float.IsFinite(push.X + push.Y + push.Z)) push = Vector3.Zero; if (push.Length() > 20) push *= 20 / push.Length();
        live.StartBug(r, start, prev, OneTick, at + new Vector3((float)_c.OriginX, 0, (float)_c.OriginZ), turn, push);
        // The curl: toward the pose its death clip holds, where PoseOf holds it.
        var n = RagdollNumbers(_c); var ways = kind.Acts[(int)Act.Dead];
        if (ways.Length > 0 && ways[Way(kind, s, Act.Dead, ways.Length)].Clip is var dc && dc < kind.Source.Clips.Length)
        {
            var held = kind.Clips[dc].Length * (kind.Centre.Y < 1.1f ? 0.68f + 0.32f * Hash(s.Born, 12) : 1f); Dirtside.Anim.Pose.Sample(kind.Source.Clips[dc], held, _bugAim[pool]);
            live.CurlBug(r, _bugAim[pool], MathF.Max(0, n.BugCurl) * (s.Charred || s.PendCharred ? Math.Clamp(n.BugCharCurl, 1, 5) : 1));
        }
        _bugLost[r] = 0; for (var p = 0; p < 16; p++) if ((_bugLimbBits[pool] >> p & 1) != 0 && (s.Lost >> p & 1) != 0) { live.DropBug(r, p); _bugLost[r] |= (ushort)(1 << p); }
        _bugOf[r] = i; _bugDrawn[r] = false; s.Live = (short)-(r + 1); s.LiveFrame = BugFrame(r, _parity);
    }

    /// <summary>On a new tick: falling bugs gone, carried, inside, hidden or set whole again at gore Off go back to their clips; those come to rest are frozen into stills.</summary>
    private void BugStops(RagdollLive live)
    {
        for (var r = 0; r < _bugMost; r++)
        {
            var i = _bugOf[r]; if (i < 0) continue; ref var s = ref _slots[i];
            if (!live.BugUsed(r)) { if (s.Live == -(r + 1)) s.Live = 0; _bugOf[r] = -1; continue; } // the world let them go (a Jolt error): the clips again
            if (s.Live != -(r + 1) || s.Seen == 0 || s.Kind == ushort.MaxValue) { live.ReleaseBug(r); _bugOf[r] = -1; continue; } // its body is gone
            if (s.Act != Act.Dead || s.Carrier >= 0 || s.InRoom || s.Holder >= 0 || HidesTorn(s.Torn, true, false, _goreLevel) || _goreLevel == 0 && _bugLost[r] != 0) { BugStop(live, r, ref s); continue; }
            if (live.BugSettled(r)) BugFreeze(live, r, ref s);
        }
    }

    /// <summary>Come to rest: its pose is kept as a still of the bugs' own (it sinks from now: Slot.Frozen) and its bodies rest where they lie; no still free, it goes back to its clip.</summary>
    private void BugFreeze(RagdollLive live, int r, ref Slot s)
    {
        var i = _bugOf[r]; var still = _bugDrawn[r] ? TakeStill(i, true) : -1;
        if (still >= 0)
        {
            LiveRows.CopyFrame(s.LiveFrame, StillFrame(still)); _pass.LiveUpload(StillFrame(still), 1); s.Still = (short)(still + 1); s.Frozen = s.DeadFor;
            live.RestBug(r); MarkRest(_liveMost + r, still, (float)s.X1, (float)s.Z1);
        }
        else live.ReleaseBug(r);
        s.Live = 0; _bugOf[r] = -1;
    }

    /// <summary>In the stills pass, each tick: a frozen bug sinks (Sunk; crowdSunk in the shader), and the bodies resting for it sink with it, so what falls on it lands on what is drawn.</summary>
    private void BugSink(RagdollLive live, int r, in Slot s)
    {
        if ((uint)s.Kind >= (uint)_kinds.Length || (uint)s.Kind < (uint)_isWreck.Length && _isWreck[s.Kind]) return; var bits = Sunk(in s, _kinds[s.Kind]);
        live.SinkBug(r, (bits >> 8 & 255) / 255f, s.Y1 + ((bits >> 16) * 0.001f - 1f)); // the share and the height it sinks toward, decoded as the shader does (the place's height plus the ground's)
    }

    /// <summary>It stops falling live without a still: its bodies leave, it is drawn from its clip again.</summary>
    private void BugStop(RagdollLive live, int r, ref Slot s) { live.ReleaseBug(r); if (s.Live == -(r + 1)) s.Live = 0; _bugOf[r] = -1; }

    // ---- Each frame ------------------------------------------------------------------------------------------------

    /// <summary>Limbs and heads a falling bug has lost since the last frame (torn off by the next shell, shed on a hard landing): each leaves its ragdoll and goes to the gore as its rigid
    /// piece, where the ragdoll last had it, moving as it moved. Not drawn yet: the gore throws it from where the rules have the bug.</summary>
    private void BugLosses(RagdollLive live)
    {
        var origin = LastOrigin;
        for (var r = 0; r < _bugMost; r++)
        {
            var i = _bugOf[r]; if (i < 0 || !live.BugUsed(r)) continue; ref var s = ref _slots[i]; if (s.Live != -(r + 1) || s.Kind >= _bugPool.Length || _bugPool[s.Kind] < 0) continue;
            var fresh = (ushort)(s.Lost & _bugLimbBits[_bugPool[s.Kind]] & ~_bugLost[r]); if (fresh == 0) continue; var kind = _kinds[s.Kind];
            for (var p = 0; p < 16; p++)
            {
                if ((fresh >> p & 1) == 0) continue; var body = live.BugPartBody(r, p); var speed = live.BugVelocity(r, body);
                if (_goreLevel > 0)
                {
                    if (_bugDrawn[r] && s.Drawn && p < kind.PartJoint.Length && kind.PartJoint[p] is >= 0 and var j && _restN < _rest.Length)
                    {
                        var turn = Quaternion.Normalize(s.WasTurn * LiveRows.TurnOf(s.LiveFrame, j)); var at = s.WasAt + origin + Vector3.Transform(LiveRows.Posed(s.LiveFrame, j, Vector3.Zero) * s.Size, s.WasTurn);
                        if (float.IsFinite(at.X + at.Y + at.Z)) _rest[_restN++] = new RestingPiece(s.Kind, s.SimKind, s.Born, p, at, turn, s.Size, speed, s.Look); else Untorn(s.Id, p);
                    }
                    else Untorn(s.Id, p);
                }
                live.DropBug(r, p); _bugLost[r] |= (ushort)(1 << p);
            }
        }
    }

    /// <summary>Where the rules have each falling bug (its thorax is pulled there), and the box and cells round the ragdolls that obstacles are looked for in.</summary>
    private void BugFollow(RagdollLive live, ref float x0, ref float z0, ref float x1, ref float z1)
    {
        var b = _blend;
        for (var r = 0; r < _bugMost; r++)
        {
            var i = _bugOf[r]; if (i < 0) continue; ref readonly var s = ref _slots[i]; float x = (float)(s.X0 + (s.X1 - s.X0) * b), z = (float)(s.Z0 + (s.Z1 - s.Z0) * b);
            live.FollowBug(r, new Vector3(x, _c.Sim.Ground(x, z), z), MathF.Max(0, s.LiftNow));
            x0 = MathF.Min(x0, x - 2); z0 = MathF.Min(z0, z - 2); x1 = MathF.Max(x1, x + 2); z1 = MathF.Max(z1, z + 2); CellAdd(x, z);
        }
    }

    /// <summary>In PlaceOne: a falling bug's pose written into this frame's row, in its own frame (where the rules place it: at, turn); returns the pose to draw.</summary>
    private Vector3 BugPose(ref Slot s, Vector3 pose, Vector3 at, Quaternion turn)
    {
        var r = -s.Live - 1; if (_live is not { } live || (uint)r >= (uint)_bugMost || !live.BugUsed(r) || live.BugRig(r) is not { } rig) return pose;
        var p = live.CurrentBug(r, _bugPoses[r]); var origin = new Vector3((float)_c.OriginX, 0, (float)_c.OriginZ); var back = Quaternion.Conjugate(turn); var size = MathF.Max(0.3f, s.Size);
        p.Root = Vector3.Transform(p.Root - origin - at, back) / size; p.Local[0] = Quaternion.Normalize(back * p.Local[0]); if (!float.IsFinite(p.Root.X + p.Root.Y + p.Root.Z)) return pose;
        var frame = BugFrame(r, _parity); Dirtside.Anim.Pose.SkinMatrices(rig.Skeleton, p, _bugPalettes[r]); LiveRows.Write(frame, _bugPalettes[r]); s.LiveFrame = frame; _bugDrawn[r] = true;
        return new Vector3(LiveRows.Encode(frame), ClipFrame(pose), 0);
    }

    /// <summary>After the bodies are placed: the falling bugs' rows of this frame go to the card.</summary>
    private void BugUpload() { for (var r = 0; r < _bugMost; r++) if (_bugOf[r] >= 0) _pass.LiveUpload(BugFrame(r, _parity), 1); }

    // ---- Cells: obstacles are looked for near a ragdoll, not anywhere in the box round them all (plan 4d) ------------

    private const float Cell = 8f;
    private readonly long[] _cellKey = new long[1024]; private readonly bool[] _cellOn = new bool[1024]; private readonly int[] _cellUsed = new int[512]; private int _cellN; private bool _cellAll;

    private void CellsClear() { for (var k = 0; k < _cellN; k++) _cellOn[_cellUsed[k]] = false; _cellN = 0; _cellAll = false; }

    private static long CellKey(int cx, int cz) => (long)cx << 32 | (uint)cz;
    private static int CellSlot(long key) => (int)((ulong)(key * unchecked((long)0x9E3779B97F4A7C15)) >> 54) & 1023;

    /// <summary>A ragdoll is in the cell of (x, z). More cells than the table holds: every body in the box counts (as before).</summary>
    private void CellAdd(float x, float z)
    {
        if (!float.IsFinite(x + z)) return; var key = CellKey((int)MathF.Floor(x / Cell), (int)MathF.Floor(z / Cell)); var h = CellSlot(key);
        while (_cellOn[h]) { if (_cellKey[h] == key) return; h = (h + 1) & 1023; }
        if (_cellN >= _cellUsed.Length) { _cellAll = true; return; } _cellOn[h] = true; _cellKey[h] = key; _cellUsed[_cellN++] = h;
    }

    /// <summary>Whether a ragdoll's cell lies within <paramref name="pad"/> m (x and z) of (x, z).</summary>
    private bool CellNear(float x, float z, float pad)
    {
        if (_cellAll || _cellN == 0 || !float.IsFinite(x + z + pad)) return true; int ax = (int)MathF.Floor((x - pad) / Cell), bx = (int)MathF.Floor((x + pad) / Cell), az = (int)MathF.Floor((z - pad) / Cell), bz = (int)MathF.Floor((z + pad) / Cell);
        if (bx - ax > 16 || bz - az > 16) return true;
        for (var cx = ax; cx <= bx; cx++)
            for (var cz = az; cz <= bz; cz++)
            {
                var key = CellKey(cx, cz); var h = CellSlot(key); while (_cellOn[h]) { if (_cellKey[h] == key) return true; h = (h + 1) & 1023; }
            }
        return false;
    }
}
