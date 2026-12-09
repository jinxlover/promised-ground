using System.Numerics;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Render;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Crowd;

/// <summary>
/// Build 5 (fp W1, items 5 and answer 9): what the driven man's hands are doing this frame. Play/DirectPart.cs fills <see cref="HeldView.Hands"/> once a frame, after the rules
/// have stepped; the crowd reads it (his own body below the eye, the legs view) and so does <see cref="HeldView"/> (his arms and rifle in their own lens). Picture only.
/// </summary>
public struct HeldHands
{
    /// <summary>First person on foot: his arms and rifle are held, his body is drawn below the eye without its head.</summary>
    public bool On;
    /// <summary>The driven body (its Id).</summary>
    public int Body;
    /// <summary>The eye, in battle metres (the camera is held there), and the look: yaw 0 along +Z growing towards +X, pitch up +, recoil and shake included.</summary>
    public double EyeX, EyeZ; public float EyeY, Yaw, Pitch;
    /// <summary>Right held: aiming down the sights. Sprint: Shift held while moving forward.</summary>
    public bool Ads, Sprint;
    /// <summary>His speed over the ground (m/s), the share of a slide still to go, of a reload done (0: not reloading).</summary>
    public float Speed, Slide, Reload;
    /// <summary>Rounds he has fired since the hand was taken (the picture counts the rules' shots): each new one kicks the rifle.</summary>
    public int Shots;
    /// <summary>v0.1.6 (fp, review of round 14): the eye is at a scope's eyepiece (the marksman's tube sight, fully up): what he sees is the lens's picture, the world drawn
    /// closer (steer.scopeFov) inside the eyepiece's round edge (the HUD's), and nothing of the rifle, which is behind the eyepiece. The held view is not drawn.</summary>
    public bool Eyepiece;
}

/// <summary>Where a held kind's rifle is in its reference pose (the first frame of its aim clip): what the held view lines up with the eye. Made once a kind, never a frame.</summary>
public sealed class HeldRig
{
    /// <summary>The joint the rifle rides (Rifle, else the right hand).</summary>
    public int Joint { get; private init; } = -1;
    /// <summary>The reference frame, the grip (the joint's place), the barrel's way, its up and its right (the body's own frame), and how far the muzzle is ahead of the grip.</summary>
    public float Frame { get; private init; }
    public Vector3 Grip { get; private init; }
    public Vector3 Forward { get; private init; }
    public Vector3 Up { get; private init; }
    public Vector3 Right { get; private init; }
    public float Muzzle { get; private init; }
    /// <summary>The clips it plays: aim (the hip and the sights), fire, reload, run (sprint), as the kind's acts give them.</summary>
    public CrowdKind.Play Aim, Fire, Reload, Run;
    /// <summary>The grip in the run clip's first frame: sprinting, his body keeps the aim's turn but is lifted so the run clip's grip comes to the hip spot (else the rifle he carries
    /// low across him running would hang out of sight): the sprint pose of the arms.</summary>
    public Vector3 RunGrip { get; private init; }
    /// <summary>v0.1.5: the weapon's way, up and right in the run clip's first frame. Sprinting, the weapon is turned by its carry in the run clip (then held.sprintTurn on the look),
    /// not by the aim's: turned by the aim's, the rifle he carries across him running pointed across the eye and filled the screen.</summary>
    public Vector3 RunForward { get; private init; }
    public Vector3 RunUp { get; private init; }
    public Vector3 RunRight { get; private init; }
    /// <summary>v0.1.5 (fp): the weapon's own sights, when its first-person model says where they are (body.json "sight", the middle of the rear sight, and "sight_front", the tip of
    /// the front post, on the Rifle joint): how far the rear sight is ahead of the grip, above it and to its right, and how far the front post is ahead. Down the sights the eye is put
    /// on that line, so each weapon lines up by its own iron, not by one number for all.</summary>
    public bool HasSight { get; private init; }
    public float SightAhead { get; private init; }
    public float SightUp { get; private init; }
    public float SightRight { get; private init; }
    /// <summary>Where the front post's tip is in the reference frame (the body's own space), and the sight line's own frame (along it from the rear ring to the post, its up and right):
    /// down the sights the weapon is turned by that line, not by the bore (a rifle held canted, or a sight line not quite along the bore, still lines up).</summary>
    public Vector3 FrontAt { get; private init; }
    public Vector3 SightForward { get; private init; }
    public Vector3 SightUp3 { get; private init; }
    public Vector3 SightRight3 { get; private init; }

    /// <summary>v0.1.6 (fp): it plays its own held clips (the launcher's tube on his shoulder): held.tubeHip, no hip or sprint turn.</summary>
    public bool Own { get; private init; }

    public bool Ok => Joint >= 0;

    /// <summary>The rig of a kind, or one that is not <see cref="Ok"/> (no rifle joint and no right hand: nothing to hold).</summary>
    public static HeldRig Of(CrowdKind kind)
    {
        var names = kind.Source.Model.Skeleton?.Names ?? []; var joint = Array.IndexOf(names, "Rifle"); if (joint < 0) joint = Array.IndexOf(names, "RightHand");
        if (joint < 0 || !kind.Human) return new HeldRig();
        CrowdKind.Play First(Act a, CrowdKind.Play or) => kind.Source.Held.TryGetValue(a.ToString(), out var own) && (uint)own < (uint)kind.Clips.Length ? new CrowdKind.Play((byte)own, kind.Acts[(int)a] is { Length: > 0 } same ? same[0].Speed : 0, !kind.Clips[own].Loops) // v0.1.6 (fp): his own held clips (the launcher's tube), at the act's pace
            : kind.Acts[(int)a] is { Length: > 0 } p ? p[0] : or;
        var aim = First(Act.Aim, First(Act.Idle, default)); var run = First(Act.Run, aim); if (kind.Source.SprintOnAim) run = aim with { Speed = run.Speed }; /* v0.1.8 round 2: the pistol sprints with both hands where the aim has them */ var frame = (float)kind.Clips[aim.Clip].First;
        // The barrel runs along the joint's own Y (the muzzle socket, when there is one, is further along it).
        var bind = kind.Bind[joint]; var along = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitY, bind)); var muzzleAt = kind.JointAt[joint] + along * 0.66f;
        if (kind.Source.Points.TryGetValue("muzzle", out var m)) muzzleAt = Vector3.Transform(m, bind);
        (Vector3 Grip, Vector3 Forward, Vector3 Up, Vector3 Right, float Length) At(float f)
        {
            var grip = kind.At(f, joint, kind.JointAt[joint]); var muzzle = kind.At(f, joint, muzzleAt); var forward = muzzle - grip; var length = forward.Length();
            if (!(length > 0.05f) || !float.IsFinite(length)) { forward = Vector3.Transform(along, kind.TurnOf(f, joint)); length = 0.66f; } else forward /= length;
            var right = Vector3.Cross(forward, Vector3.UnitY); right = right.LengthSquared() > 1e-6f ? Vector3.Normalize(right) : Vector3.UnitZ; return (grip, forward, Vector3.Cross(right, forward), right, length);
        }
        var a = At(frame); var r = At(kind.Clips[run.Clip].First);
        var sight = kind.Source.Points.TryGetValue("sight", out var rear) & kind.Source.Points.TryGetValue("sight_front", out var front);
        Vector3 Off(Vector3 p) => kind.At(frame, joint, Vector3.Transform(p, bind)) - a.Grip; var o = sight ? Off(rear) : default; var fo = sight ? Off(front) : default;
        sight &= float.IsFinite(o.X + o.Y + o.Z + fo.X + fo.Y + fo.Z) && Vector3.Dot(fo - o, a.Forward) > 0.05f;
        var sf = sight ? Vector3.Normalize(fo - o) : a.Forward; var sr = Vector3.Cross(sf, Vector3.UnitY); sr = sr.LengthSquared() > 1e-6f ? Vector3.Normalize(sr) : a.Right; var su = Vector3.Cross(sr, sf);
        return new HeldRig { Own = kind.Source.Held.Count > 0, Joint = joint, Frame = frame, Grip = a.Grip, Forward = a.Forward, Up = a.Up, Right = a.Right, Muzzle = a.Length, Aim = aim, Fire = First(Act.Fire, aim), Reload = First(Act.Reload, aim), Run = run,
            RunGrip = r.Grip, RunForward = r.Forward, RunUp = r.Up, RunRight = r.Right, HasSight = sight, SightAhead = sight ? Vector3.Dot(o, sf) : 0, SightUp = sight ? Vector3.Dot(o, su) : 0, SightRight = sight ? Vector3.Dot(o, sr) : 0,
            FrontAt = a.Grip + fo, SightForward = sf, SightUp3 = su, SightRight3 = sr };
    }
}

/// <summary>The held view's own easing between frames (one per view; no garbage).</summary>
public struct HeldFeel
{
    public float Ads, Sprint, Kick, Bob, Time, LagYaw, LagPitch, LastYaw, LastPitch, ClipT, OldT, Mix, FireFor;
    public int Shots, Clip, OldClip;
    public bool Started;
}

/// <summary>
/// Build 5 (fp W1; V 5c as the owner widened it: the AAA feel, arms AND legs). The driven man's arms and rifle in first person, drawn in the renderer's held-view slot
/// (<see cref="IHeldPass"/>, C0's hook) through their own lens (steer.json held.viewFov, held.near) with the depth squeezed into the nearest sliver, so they never cut into a trench wall.
/// The model is our own: assets/models/&lt;kind&gt;.fp.glb when it is there (the first-person art, owner-approved), else his own crowd body's arms and rifle alone (the stand-in: every triangle
/// of a man belongs to one part, CrowdLod.Pack). It plays his own clips: aim (hip and sights), fire, reload, run (the sprint pose of the arms). Feel, picture only: the sights ease in
/// over held.adsTime, a walking bob tied to his real speed, breath when still, the arms trailing the mouse (held.lag), each shot kicking the rifle back and up and settling
/// (held.settle), the sprint drop and tilt. The aim the rules fire along is moved by the recoil in the rules themselves (BattleSim.Steer.cs), never here.
/// </summary>
public sealed class HeldView : IHeldPass
{
    /// <summary>What the hands are doing this frame (Play/DirectPart.cs writes it; <see cref="HeldHands.On"/> false: nothing held).</summary>
    public static HeldHands Hands;

    private readonly CrowdPass _pass; private readonly CrowdKind[] _kinds; private readonly HeldRig?[] _rigs; private readonly int[] _fpOf; private readonly Func<int, (bool Ok, int Kind, uint Look, ushort Lost)> _driven;
    private readonly Func<BattleData.HeldData> _numbers; private HeldFeel _feel; private int _body = -1; private float _lastTime = float.NaN;
    /// <summary>v0.1.8 (fp): by kind, the bit of its "cell" part (the weapon's cell, CrowdSource.PartMaterials), 0 when it has none.</summary>
    private readonly ushort[] _cellBit;
    /// <summary>The held view's depth is squeezed into this much of the nearest end (reversed depth: 1 is the near plane), in front of the whole world.</summary>
    public const float Sliver = 0.995f; // RT: the ambient rays skip this stretch of depth (Render/Rt/RtAmbientPass.cs)

    /// <summary>Whether the arms were held last frame (the crowd hides the arms of his body only then).</summary>
    public bool Holding { get; private set; }
    /// <summary>v0.1.2 (humans W5, B16 4.2): where the held weapon's front sight was drawn last (picture place): the driven man's bolts leave from there (EffectsPart), not from the
    /// rules' muzzle. The held view of the running picture, or null.</summary>
    public Vector3 Sight { get; private set; }
    public static HeldView? Current { get; private set; }

    /// <param name="fpOf">By kind: its first-person arms' kind (assets/models/&lt;kind&gt;.fp.glb), or -1.</param>
    /// <param name="driven">The driven body's kind, look and lost parts, as the crowd draws it.</param>
    public HeldView(CrowdPass pass, CrowdKind[] kinds, int[] fpOf, Func<int, (bool, int, uint, ushort)> driven, Func<BattleData.HeldData> numbers)
    {
        _pass = pass; _kinds = kinds; _fpOf = fpOf; _driven = driven; _numbers = numbers; _rigs = new HeldRig?[kinds.Length];
        for (var k = 0; k < kinds.Length; k++) if (kinds[k].Human && (Array.IndexOf(fpOf, k) >= 0 || CrowdPass.HeldParts(kinds[k]) != 0)) { var r = HeldRig.Of(kinds[k]); if (r.Ok) _rigs[k] = r; }
        _cellBit = new ushort[kinds.Length]; for (var k = 0; k < kinds.Length; k++) if (Array.IndexOf(kinds[k].PartNames, "cell") is var b and >= 0 and < 16) _cellBit[k] = (ushort)(1 << b);
    }

    /// <summary>v0.1.8 (fp, round 15: the rifle's reload showed no cell change): between held.cellOut and held.cellIn of the reload the cell is out of the weapon and in his right hand
    /// (its part is taken off the weapon; the hand's cell shows only while it is off). The first-person reload clip pulls it and strikes the fresh one home at those shares.</summary>
    public static ushort CellOut(ushort bit, float reload, BattleData.HeldData h) => bit != 0 && reload > 0 && reload >= h.CellOut && reload < h.CellIn ? bit : (ushort)0;

    /// <summary>The kind drawn in the held view for a man of this kind, and whether all of it is drawn (the first-person model) or its arms and rifle alone; -1 none.</summary>
    public int HeldKind(int kind, out bool whole)
    {
        whole = false; if ((uint)kind >= (uint)_kinds.Length) return -1;
        if (kind < _fpOf.Length && _fpOf[kind] is var fp and >= 0 && _rigs[fp] is not null) { whole = true; return fp; } // his first-person arms (V 5c: the rifleman's, from his own model)
        return _rigs[kind] is not null && _pass.CanHold(kind, false) ? kind : -1;
    }

    public void Prepare(in FrameInfo frame)
    {
        Holding = false; var hands = Hands; if (!hands.On) { _body = -1; return; } if (hands.Eyepiece) return; // at the scope's eyepiece: the lens's picture, not the tube (HeldHands.Eyepiece)
        var (ok, kind, look, lost) = _driven(hands.Body); if (!ok) return; var held = HeldKind(kind, out var whole); if (held < 0) return;
        if (hands.Body != _body) { _feel = default; _body = hands.Body; }
        var h = _numbers(); var forward = frame.Forward.LengthSquared() > 0.5f ? Vector3.Normalize(frame.Forward) : DirectForward(hands.Yaw, hands.Pitch);
        var dt = float.IsFinite(_lastTime) && _feel.Started ? Math.Clamp(frame.Time - _lastTime, 0, 0.1f) : 0; _lastTime = frame.Time;
        if (!Pose(_kinds[held], _rigs[held]!, h, hands, ref _feel, frame.CameraPosition, forward, dt, out var body, out var sight)) return; Sight = sight; Current = this;
        body.Look = held == kind ? look : (uint)_kinds[held].FirstLook | look & 0xFFFF0000u; body.Lost = (ushort)(lost | CellOut(_cellBit[held], hands.Reload, h)); body.OldPlace.W = 0.5f;
        var aspect = frame.ScreenWidth / (float)Math.Max(1, frame.ScreenHeight); var vp = Lens(frame.CameraPosition, forward, aspect, h);
        Holding = _pass.Hold(held, whole, body, Jittered(vp, frame), Sliver);
    }

    public void Draw(CommandBuffer commands, in FrameInfo frame) { if (Holding) _pass.DrawHeld(commands, frame); }

    /// <summary>The held lens: the eye looking along <paramref name="forward"/> through held.viewFov, near held.near, reversed depth with no far plane (as every lens).</summary>
    public static Matrix4x4 Lens(Vector3 eye, Vector3 forward, float aspect, BattleData.HeldData h)
    {
        var up = MathF.Abs(forward.Y) > 0.999f ? Vector3.UnitZ : Vector3.UnitY;
        return Matrix4x4.CreateLookAt(eye, eye + forward, up) * OrbitCamera.Projection(MathF.Max(0.1f, aspect), new Dirtside.Scene.Lens(Math.Clamp(h.ViewFov, 10, 150), Math.Clamp(h.Near, 0.001f, 0.5f), float.PositiveInfinity));
    }

    /// <summary>The frame's sub-pixel jitter (TAA) put on the held lens too, so the hands are smoothed as the world is.</summary>
    private static Matrix4x4 Jittered(Matrix4x4 vp, in FrameInfo frame)
    {
        if (frame.ViewProjNoJitter == default) return vp;
        var p = new Vector4(frame.CameraPosition + frame.Forward * 10, 1); var a = Vector4.Transform(p, frame.ViewProj); var b = Vector4.Transform(p, frame.ViewProjNoJitter);
        if (MathF.Abs(a.W) < 1e-6f || MathF.Abs(b.W) < 1e-6f) return vp; var j = Matrix4x4.Identity; j.M41 = a.X / a.W - b.X / b.W; j.M42 = a.Y / a.W - b.Y / b.W;
        return float.IsFinite(j.M41) && float.IsFinite(j.M42) ? vp * j : vp;
    }

    /// <summary>Direct control's look as a direction (yaw 0 along +Z, growing towards +X; pitch up +).</summary>
    public static Vector3 DirectForward(float yaw, float pitch) => new(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));

    /// <summary>
    /// The held body this frame: which clip it plays and where it stands so its rifle sits at the hip or on the sights in front of <paramref name="eye"/>, looking along
    /// <paramref name="forward"/>, with the bob, breath, lag, kick and sprint of the feel on top. <paramref name="frontSight"/>: where the front sight is (world), for the checks.
    /// No garbage. False when the numbers give nothing finite (nothing is drawn then).
    /// </summary>
    public static bool Pose(CrowdKind kind, HeldRig rig, BattleData.HeldData h, in HeldHands hands, ref HeldFeel feel, Vector3 eye, Vector3 forward, float dt, out CrowdPass.Body body, out Vector3 frontSight)
    {
        body = default; frontSight = default; if (!rig.Ok || !float.IsFinite(dt)) return false;
        var f = forward; if (!(f.LengthSquared() > 1e-6f) || !float.IsFinite(f.X + f.Y + f.Z)) f = DirectForward(hands.Yaw, 0); f = Vector3.Normalize(f);
        var right = Vector3.Cross(f, Vector3.UnitY); right = right.LengthSquared() > 1e-6f ? Vector3.Normalize(right) : new Vector3(-MathF.Cos(hands.Yaw), 0, MathF.Sin(hands.Yaw)); var up = Vector3.Cross(right, f);
        var yaw = MathF.Atan2(f.X, f.Z); var pitch = MathF.Asin(Math.Clamp(f.Y, -1, 1));
        if (!feel.Started) { feel.Started = true; feel.LastYaw = yaw; feel.LastPitch = pitch; feel.Shots = hands.Shots; feel.Clip = rig.Aim.Clip; feel.OldClip = rig.Aim.Clip; }

        // The easing: the sights (held.adsTime, never while sprinting or sliding), the sprint, the kick of new shots settling over held.settle.
        var sprinting = hands.Sprint && hands.Speed > 0.5f && hands.Slide <= 0 && hands.Reload <= 0; var adsWant = hands.Ads && !sprinting && hands.Slide <= 0 && hands.Reload <= 0 ? 1f : 0f; /* v0.1.7 review: off the sights while reloading, so the reload's lift and turn never sweep the stock through the eye */
        feel.Ads = Toward(feel.Ads, adsWant, dt / MathF.Max(0.01f, h.AdsTime)); feel.Sprint = Toward(feel.Sprint, sprinting ? 1 : 0, dt / 0.2f);
        if (hands.Shots != feel.Shots) { if (hands.Shots > feel.Shots) { feel.Kick = 1; feel.FireFor = 0.3f; } feel.Shots = hands.Shots; }
        feel.Kick *= MathF.Exp(-dt / MathF.Max(0.01f, h.Settle)); feel.FireFor = MathF.Max(0, feel.FireFor - dt);
        var ads = feel.Ads * feel.Ads * (3 - 2 * feel.Ads); var sprint = feel.Sprint * feel.Sprint * (3 - 2 * feel.Sprint);

        // The arms trail the mouse: turned by how fast the look turns times held.lag, eased, never more than 7 degrees.
        var dy = MathF.IEEERemainder(yaw - feel.LastYaw, MathF.Tau); var dp = pitch - feel.LastPitch; feel.LastYaw = yaw; feel.LastPitch = pitch;
        if (dt > 1e-4f) { const float Most = 0.12f; var k = 1 - MathF.Exp(-dt * 20); feel.LagYaw += (Math.Clamp(dy / dt * h.Lag, -Most, Most) - feel.LagYaw) * k; feel.LagPitch += (Math.Clamp(-dp / dt * h.Lag, -Most, Most) - feel.LagPitch) * k; }
        var still = 1 - ads * 0.6f;

        // The clip: reload (its progress), a shot, the run while sprinting, else the aim held.
        var running = hands.Reload <= 0 && feel.FireFor <= 0 && sprint > 0.5f; var play = hands.Reload > 0 ? rig.Reload : feel.FireFor > 0 ? rig.Fire : running ? rig.Run : rig.Aim; /* v0.1.8 review: the run's pace by this, not by its clip (the sergeant's run is his aim clip) */
        if (play.Clip != feel.Clip) { feel.OldClip = feel.Clip; feel.OldT = feel.ClipT; feel.Mix = 1; feel.Clip = play.Clip; feel.ClipT = 0; }
        ref readonly var clip = ref kind.Clips[Math.Min(play.Clip, kind.Clips.Length - 1)];
        feel.ClipT = hands.Reload > 0 ? hands.Reload * clip.Length : feel.ClipT + dt * (running && play.Speed > 0 ? Math.Clamp(hands.Speed / play.Speed, 0.5f, 2) : 1);
        feel.Mix = MathF.Max(0, feel.Mix - dt / 0.15f); var oldClip = kind.Clips[Math.Min(feel.OldClip, kind.Clips.Length - 1)];
        var now = FrameOf(clip, feel.ClipT, play.Hold || hands.Reload > 0 || play.Clip == rig.Fire.Clip && play.Clip != rig.Aim.Clip);
        var old = feel.OldClip == rig.Aim.Clip && ads > 0.5f ? rig.Frame : FrameOf(oldClip, feel.OldT, false);

        // The offset from the eye (right, up, ahead): the hip or the sights, the bob and breath, the kick back, the sprint's drop.
        // Down the sights: the weapon's own rear sight held.eyeRelief in front of the eye, on its line (else the one held.sights for all).
        var hip = rig.Own && h.TubeHip is { Length: >= 3 } ? V(h.TubeHip, new Vector3(0.25f, -0.21f, 0.25f)) : V(h.Hip, new Vector3(0.18f, -0.2f, 0.35f)); /* v0.1.6 (fp): the tube on his shoulder; v0.1.7b (round 15 and its review): lower, on the shoulder, and 20 cm further ahead, so the warhead sits about a metre off in the lower right and looks a fifth smaller (the tube runs along the look: its size on the screen is set by the ahead number) */ var sights = rig.HasSight ? new Vector3(-rig.SightRight, -rig.SightUp, h.EyeRelief - rig.SightAhead) : V(h.Sights, new Vector3(0, -0.08f, 0.25f)); var o = Vector3.Lerp(hip, sights, ads);
        var pace = Math.Clamp(hands.Speed / 1.7f, 0, 1.6f); feel.Bob += dt * MathF.Tau * hands.Speed / 1.6f; feel.Bob = MathF.IEEERemainder(feel.Bob, MathF.Tau * 64);
        o.X += h.BobSide * MathF.Sin(feel.Bob) * pace * still * (1 - ads * 0.5f); o.Y += h.BobHeight * MathF.Cos(feel.Bob * 2) * pace * still * (1 - ads * 0.5f);
        feel.Time += dt; var breath = h.Breath * (1 - Math.Clamp(pace, 0, 1)) * (1 - ads * 0.5f); o.Y += breath * MathF.Sin(feel.Time * 1.4f); o.X += breath * 0.5f * MathF.Sin(feel.Time * 0.9f + 1);
        o.Z -= (ads > 0.5f ? h.KickBackSights : h.KickBack) * feel.Kick; o.Y -= h.SprintDrop * sprint;
        var slide = Math.Clamp(hands.Slide, 0, 1); o.Y -= 0.4f * h.SprintDrop * slide;

        // The turn: the rig's reference rifle onto the look, then (in the look's own axes: ahead, up, right) the kick up, the lag, the sprint's and the slide's tilt.
        var deg = MathF.PI / 180; var lift = h.KickUp * deg * feel.Kick - feel.LagPitch; /* sprinting, the run clip carries the rifle low by itself */ var aside = feel.LagYaw; var roll = rig.Own ? 0 : (h.SprintTilt * sprint + h.SprintTilt * 0.4f * slide) * deg; /* review: the tube on his shoulder is not canted running or sliding */
        var hipTurn = (rig.Own ? Vector3.Zero : V(h.HipTurn, Vector3.Zero)) * deg * (1 - ads); lift += hipTurn.Y; aside += hipTurn.X; roll += hipTurn.Z; // at the hip the rifle points a little in and is canted (held.hipTurn)
        var local = Turn(lift, aside, roll);
        var sprintTurn = (rig.Own ? Vector3.Zero : V(h.SprintTurn, Vector3.Zero)) * deg; /* v0.1.6 (fp): the tube stays on his shoulder running */ var sprintLocal = Turn(lift + sprintTurn.Y, aside + sprintTurn.X, roll + sprintTurn.Z); // held.sprintTurn: the carry low and across
        var v = new Matrix4x4(f.X, f.Y, f.Z, 0, up.X, up.Y, up.Z, 0, right.X, right.Y, right.Z, 0, 0, 0, 0, 1); // (ahead, up, right) -> world
        static Matrix4x4 Body(Vector3 fw, Vector3 u, Vector3 r) => new(fw.X, u.X, r.X, 0, fw.Y, u.Y, r.Y, 0, fw.Z, u.Z, r.Z, 0, 0, 0, 0, 1); // body -> (ahead, up, right)
        var turn = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(Body(rig.Forward, rig.Up, rig.Right) * local * v));
        if (sprint > 0) // sprinting the weapon is turned by its carry in the run clip, so it comes down and across, not into the eye
        {
            var run = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(Body(rig.RunForward, rig.RunUp, rig.RunRight) * sprintLocal * v)); turn = Quaternion.Normalize(Quaternion.Slerp(turn, run, sprint));
        }
        if (rig.HasSight && ads > 0) // toward the sights the weapon turns onto its own sight line
        {
            var onSights = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(Body(rig.SightForward, rig.SightUp3, rig.SightRight3) * local * v)); turn = Quaternion.Normalize(Quaternion.Slerp(turn, onSights, ads));
        }
        var at = eye + f * o.Z + up * o.Y + right * o.X - Vector3.Transform(Vector3.Lerp(rig.Grip, rig.RunGrip, sprint), turn);
        frontSight = rig.HasSight ? at + Vector3.Transform(rig.FrontAt, turn) // the front post where the model has it
            : eye + f * (o.Z + rig.Muzzle) + up * (o.Y - sights.Y * ads) + right * o.X; // on the sights, the front sight is on the eye's line (sights.Y below it is the barrel)
        if (!float.IsFinite(at.X + at.Y + at.Z) || !float.IsFinite(turn.X + turn.Y + turn.Z + turn.W)) return false;
        // v0.1.5: down the sights the aim clip eases onto the frame the weapon is lined up by (its sway threw the sights 2 cm off); at the hip it plays, so the
        // idle moves stay, and so does every act that borrows the aim clip. The breath and the bob still move the sights.
        var pose = feel.Mix > 0.002f ? new Vector3(now, old, feel.Mix * feel.Mix * (3 - 2 * feel.Mix)) : play.Clip == rig.Aim.Clip && ads > 0 ? new Vector3(now, rig.Frame, ads) : new Vector3(now, 0, 0);
        body = new CrowdPass.Body { Place = new Vector4(at, 1), Turn = turn, OldPlace = new Vector4(at, 0.5f), OldTurn = turn, Pose = new Vector4(pose, 0), OldPose = new Vector4(pose, 0) };
        return true;
    }

    private static Vector3 V(float[]? a, Vector3 or) => a is { Length: >= 3 } && float.IsFinite(a[0] + a[1] + a[2]) ? new Vector3(a[0], a[1], a[2]) : or;
    private static float Toward(float x, float want, float step) => !float.IsFinite(x) ? want : x < want ? MathF.Min(want, x + step) : MathF.Max(want, x - step);

    /// <summary>A turn in the look's own axes (ahead, up, right; row vectors): <paramref name="lift"/> raises the muzzle, <paramref name="aside"/> swings it right, <paramref name="roll"/> cants it.</summary>
    private static Matrix4x4 Turn(float lift, float aside, float roll)
    {
        float c = MathF.Cos(lift), s = MathF.Sin(lift); var m = new Matrix4x4(c, s, 0, 0, -s, c, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
        c = MathF.Cos(aside); s = MathF.Sin(aside); m *= new Matrix4x4(c, 0, s, 0, 0, 1, 0, 0, -s, 0, c, 0, 0, 0, 0, 1);
        c = MathF.Cos(roll); s = MathF.Sin(roll); return m * new Matrix4x4(1, 0, 0, 0, 0, c, s, 0, 0, -s, c, 0, 0, 0, 0, 1);
    }

    /// <summary>The baked frame at <paramref name="t"/> seconds into a clip: held at its end, or looped.</summary>
    public static float FrameOf(in CrowdKind.Baked c, float t, bool hold)
    {
        if (c.Frames < 2 || !float.IsFinite(t)) return c.First; var x = t * c.Fps; var last = c.Frames - 1; if (hold) return c.First + Math.Clamp(x, 0, last);
        x -= MathF.Floor(x / last) * last; return c.First + Math.Clamp(x, 0, last - 0.001f);
    }
}
