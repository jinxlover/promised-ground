using System.Numerics;
using Dirtside.Assets;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Flight;

// v0.3.10 (v0310-picture, issue 89, third part): the people of an aircraft and what they work.
// - The door guns, the lamp, the hook and the winch: where each stands comes from the rules (CraftView), how far it goes and its two poses from the aircraft's own file ("door_guns").
// - The crew. They are no bodies of the rules: they are seated here, seat by seat, as the file says ("crew"), and only drawn when one is near enough to see them, its panes left out.
// - The men aboard are bodies (BodyView.Where 7). The rules give each a place on the map and a height over the ground; HullOf says how the aircraft lies in this frame, so that the crowd can put each of them back into
//   his seat, his rack or on his rope whatever way it leans (Crowd/CrowdAboard.cs), with the stretchers and crates (Places/CraftHold.cs).
// Nothing is made per frame.
public sealed partial class AirPart
{
    /// <summary>The aircraft drawn now, or null: none has been made, or its models are missing.</summary>
    public static AirPart? Current { get; private set; }

    /// <summary>How an aircraft lies in the frame being drawn. X, Y, Z: where the rules have the point under its weight, between the two ticks, as Yaw, Nose and Roll; At, Turn: how it is drawn (picture space). Fades: it
    /// is about to pass through the commander's eye, so nobody aboard is drawn.</summary>
    public struct Hull { public int Number; public double X, Z; public float Y, Yaw, Nose, Roll; public Vector3 At; public Quaternion Turn; public bool Fades; }
    private readonly Hull[] _hulls = new Hull[Most]; private int _hullN;

    /// <summary>After this part's Frame, from any thread. False: that aircraft isn't drawn.</summary>
    public bool HullOf(int number, out Hull hull) { for (var i = 0; i < _hullN; i++) if (_hulls[i].Number == number) { hull = _hulls[i]; return true; } hull = default; return false; }

    private void Riders() { _hullN = 0; _lit = default; }

    private void Carries(in Flown f, float t, double x, float y, double z, Vector3 at, Quaternion turn)
    {
        if (_hullN == _hulls.Length) return; var m = ModelOf(f.V.Kind);
        _hulls[_hullN++] = new Hull { Number = f.Number, X = x, Y = y - float.Lerp(f.DeckA, f.DeckB, t), Z = z, Yaw = f.YawA + MathF.IEEERemainder(f.YawB - f.YawA, MathF.Tau) * t, Nose = float.Lerp(f.NoseA, f.NoseB, t), Roll = float.Lerp(f.RollA, f.RollB, t), At = at, Turn = turn,
            Fades = _pass!.Fading(at + Vector3.Transform(m.Middle, turn), Wide(m), !f.Low) || f.Number == HiddenCraft /* the player looks along its gun */ };
    }

    /// <summary>Where the rules have a thing (map metres, height over the sea) becomes its place in the aircraft's own frame: X ahead, Y up from under its skids, Z to its right. The rules lay it out flat and add what nose
    /// and roll lift it by (BattleSim.War.CraftLiftMen.cs: OnField, HullHigh).</summary>
    public static Vector3 InHull(in Hull h, double x, float y, double z)
    {
        var (s, c) = MathF.SinCos(h.Yaw); float dx = (float)(x - h.X), dz = (float)(z - h.Z), f = dx * s + dz * c, r = dz * s - dx * c; return new Vector3(f, y - h.Y - f * MathF.Sin(h.Nose) + r * MathF.Sin(h.Roll), r);
    }
    /// <summary>The turn that lays something upright, facing any way on the map, the way the aircraft leans.</summary>
    public static Quaternion Leans(in Hull h) => Quaternion.Normalize(h.Turn * Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2 - h.Yaw));

    // ---- The guns at its doors, its lamp, its hook

    /// <summary>Degrees a second a door gun swings at most between what the rules say of it; seconds its arm takes out of the hold; seconds the one gunner takes from one gun to the other; seconds a gun shows fire after a round.</summary>
    private const float GunSwings = 240, ArmSwings = 0.8f, Crosses = 1.2f, Shown = 0.25f;

    /// <summary>The state of the door guns, dt seconds on. True: the side doors must be all the way back.</summary>
    private static bool Guns(ref Flown f, AirModel m, float dt)
    {
        f.FireLeft = MathF.Max(0, f.FireLeft - dt); f.FireRight = MathF.Max(0, f.FireRight - dt); var v = f.V; var hangs = v.Ropes && v.Doing == CraftDoing.Ropes; Toward(ref f.Hook, v.Hook, 4 * dt);
        if (!m.Stows) { if (v.DoorYaw != 0) Toward(ref f.GunSide, v.DoorYaw > 0 ? 0 : 1, dt / Crosses); return false; }
        // A gun swings out only when its door is all the way back, and the door shuts only when it is in again.
        var open = hangs || v.Doors >= 1; Toward(ref f.GunOut, open && f.Side >= 1 ? 1 : 0, dt / ArmSwings); return open || f.GunOut > 0;
    }

    /// <summary>One of those pieces: from where it stands (degrees, or metres along) to where it should, no faster than it swings.</summary>
    private static float Hand(in Flown f, AirModel m, in AirJoint o, float now, float dt)
    {
        const float deg = 180 / MathF.PI; var v = f.V; var to = o.Rest;
        switch (o.Move)
        {
            case AirMove.Hook: return Math.Clamp(f.Hook, o.From, o.To);
            case AirMove.Winch: return f.Hook / 0.14f * deg % 360; // the file's own word: 0.14 m of radius
            case AirMove.LampTurn or AirMove.Lamp: if (Searches(v)) to = (o.Move == AirMove.Lamp ? v.GunPitch : v.GunYaw) * deg; break; // the lamp looks where the chin gun does
            case AirMove.DoorArm: return float.Lerp(o.PoseA, o.PoseB, Smooth(f.GunOut));
            case AirMove.DoorTurn or AirMove.DoorGun:
                var left = o.Side < 0;
                if (m.Stows)
                {
                    to = o.PoseB; if (f.GunOut < 1) { to = float.Lerp(o.PoseA, o.PoseB, Smooth(f.GunOut)); break; }
                    if (v.Firing) { if (v.GunYaw == 0 || v.GunYaw > 0 != left) return now; /* the last round was the other gun's: this one stays on its own */ to = o.Move == AirMove.DoorGun ? v.GunPitch * deg : v.GunYaw * deg - m.Joints[o.On].PoseB; } // its turn counts from its arm
                }
                else
                {
                    var his = left ? f.GunSide <= 0 : f.GunSide >= 1; var crosses = f.GunSide is > 0 and < 1; to = left == f.GunSide < 0.5f ? left ? o.PoseA : o.PoseB : left ? o.PoseB : o.PoseA;
                    if (crosses) { if (o.Move == AirMove.DoorGun) to = MathF.Min(o.PoseA, o.PoseB); } // neither grip is in his way while he turns about
                    else if (his && v.DoorYaw != 0 && v.DoorYaw > 0 == left) to = (o.Move == AirMove.DoorGun ? v.DoorPitch : v.DoorYaw) * deg;
                }
                break;
        }
        to = Math.Clamp(to, MathF.Min(o.From, o.To), MathF.Max(o.From, o.To)); Toward(ref now, to, GunSwings * dt); return now;
    }
    private static float Smooth(float t) => t * t * (3 - 2 * t);

    /// <summary>A round left one of the door guns: it shows fire for a moment.</summary>
    private void DoorFires(in Happening h)
    {
        for (var k = 0; k < Most; k++)
        {
            ref var f = ref _flown[k]; if (f.Number == 0 || f.Number != -h.Body) continue; var (s, c) = MathF.SinCos(f.V.Yaw); if (h.From.X * c - h.From.Z * s >= 0) f.FireLeft = Shown; else f.FireRight = Shown; return;
        }
    }

    // ---- Who sits where

    /// <summary>One man of the crew, for whoever draws men: his clip, where he is and was last frame, a number that stays his. Its body is AirPart.Flyers.cs, which is built as soon as the flyers' own file is there
    /// (Crowd/CrowdCrews.cs, the crew's art; Dirtside.csproj).</summary>
    partial void Man(Act act, Vector3 at, Quaternion turn, Vector3 was, Quaternion turnWas, int who);
    /// <summary>Whether somebody draws them. As long as nobody does, the panes stay in: nobody looks into an empty cockpit.</summary>
    static partial void Flyers(ref bool there);
    private static bool Manned { get { var there = false; Flyers(ref there); return there; } }

    /// <summary>The crew, when they can be seen. An aircraft that stands in its bay has nobody in it. Pilot first, then as the files list them: the Sparrow's gunner; the Billygoat's chin gunner, and its one door gunner's two places;
    /// the Lifter Mach 1's two door gunners. No more than its row says it carries (craft.json crew): its fourth seat, beside the pilot, is empty with a crew of three.</summary>
    private void Crew(in Flown f, int k, AirModel m, Vector3 at, Quaternion turn, Vector3 was, Quaternion turnWas)
    {
        if (!Manned || m.Crew.Length == 0 || f.Number == HiddenCraft || f.V.Doing is CraftDoing.Parked or CraftDoing.Readying || !_pass!.Near(at + Vector3.Transform(m.Middle, turn), Wide(m), !f.Low)) return; var number = f.Number; var people = Row(_c, f.V.Kind)?.Crew ?? 3;
        void Sits(int seat, Act act, Vector3 p, Vector3 face) { if (people-- <= 0) return; /* nobody the rules don't count */ var q = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(-face.Z, face.X)); Man(act, at + Vector3.Transform(p, turn), turn * q, was + Vector3.Transform(p, turnWas), turnWas * q, number * 4 + seat); }
        for (var i = 0; i < m.Crew.Length; i++)
        {
            ref readonly var s = ref m.Crew[i]; var ahead = MathF.Abs(s.Face.X) > 0.5f; if (ahead) { Sits(i, f.V.Kind != CraftKind.LifterMach1 && i == 1 ? Act.GunSeat : Act.Pilot, s.At, s.Face); continue; }
            var left = s.Face.Z < 0; if (s.Kneels && (left ? f.GunSide >= 0.5f : f.GunSide < 0.5f)) continue; // one man, two places
            var gun = -1; for (var j = 0; j < m.Joints.Length; j++) if (m.Joints[j].Move == AirMove.DoorGun && m.Joints[j].Side < 0 == left) gun = j; if (gun < 0 || m.Joints[gun].On is not (>= 0 and var swings)) continue;
            // The gun leads, the man follows: he walks round its pin with it, his fists on its grips, and rises and stoops with them.
            ref readonly var pin = ref m.Joints[swings]; var angle = _angle[k * AirModel.MostJoints + swings]; var lift = _angle[k * AirModel.MostJoints + gun]; var p = pin.At; var rest = left ? 90f : -90f; var out1 = 1f;
            if (pin.On >= 0) { ref readonly var arm = ref m.Joints[pin.On]; p = arm.At + Vector3.Transform(pin.At, Quaternion.CreateFromAxisAngle(Vector3.UnitY, arm.PoseB * (MathF.PI / 180))); angle += arm.PoseB; out1 = Smooth(f.GunOut); }
            const float tail = 25, nose = 70, grips = 0.42f; var off = (angle - rest) * (left ? -1 : 1); off = Math.Clamp(off, -tail, nose) * (left ? -1 : 1) * out1; // how far he can go before he is in the wall (docs/reports/v0310-art-air.md)
            var q = Quaternion.CreateFromAxisAngle(Vector3.UnitY, off * (MathF.PI / 180)); var place = p + Vector3.Transform(new Vector3(s.At.X - p.X, 0, s.At.Z - p.Z), q); place.Y = s.At.Y + Math.Clamp(-grips * (MathF.Sin(lift * (MathF.PI / 180)) - MathF.Sin((pin.On < 0 && left ? m.Joints[gun].PoseA : m.Joints[gun].PoseB) * (MathF.PI / 180)) /* as it stands when he is at it and nothing is there */), -0.10f, 0.10f) * out1;
            if (pin.On >= 0) place.Z += (left ? 0.35f : -0.35f) * (1 - out1); /* the gun is stowed, or on its way out: he stands back from it */ var face = Vector3.Transform(s.Face, q); if (s.Kneels) { var turns = (left ? f.GunSide : f.GunSide - 1) * MathF.PI; face = Vector3.Transform(face, Quaternion.CreateFromAxisAngle(Vector3.UnitY, turns)); } // he turns about from one door to the other
            var fires = (left ? f.FireLeft : f.FireRight) > 0; Sits(i, s.Kneels ? fires ? Act.DoorGunLowFire : Act.DoorGunLow : fires ? Act.DoorGunFire : Act.DoorGun, place, face);
        }
    }

    // ---- In its bay

    private readonly HangarNow[] _hangars = new HangarNow[32];

    /// <summary>What the labourers hang under each one that stands in a bay, or take off it, and how far they are.</summary>
    private void Bays(IWar war)
    {
        var n = war.CopyHangars(_hangars); for (var k = 0; k < Most; k++)
        {
            ref var f = ref _flown[k]; if (f.Number == 0 || f.V.Kind != CraftKind.Sparrow) continue; if (f.V.Doing is not (CraftDoing.Readying or CraftDoing.Parked)) { f.Works = f.OldWorks = 0; f.Hanging = CraftLoad.Crew; f.Waits = 0; f.Had = f.V.Passes; continue; }
            sbyte works = 0; var load = CraftLoad.Crew; var part = 0f;
            for (var i = 0; i < n * 2; i++) { var bay = (i & 1) == 0 ? _hangars[i >> 1].Left : _hangars[i >> 1].Right; if (bay.Craft != f.Number) continue; if (bay.Job is BayJob.Hang or BayJob.TakeOff) { works = (sbyte)(bay.Job == BayJob.Hang ? 1 : -1); load = bay.Hangs; part = bay.Part; } f.BaySide = (sbyte)((i & 1) == 0 ? -1 : 1); break; }
            Works(ref f, works, load, part);
        }
    }

    /// <summary>The end of such a piece of work is told twice: in the aircraft's own Passes, and by the hangar, which has gone on to the next thing. Here both come in one tick. An online guest gets the first ten times a second and
    /// the second three times, so either may come first; taken as they come, a bomb too many would show on each hook for a moment, or all of them would go and come back. So: once Passes has changed, the hangar's old news of that
    /// work counts no more; and if the hangar is ahead, what was shown stands until Passes follows, half a second at most (the work may have been stopped).</summary>
    private static void Works(ref Flown f, sbyte works, CraftLoad load, float part)
    {
        if (f.V.Passes != f.Had) { f.Had = f.V.Passes; f.OldWorks = f.Waits == 0 ? f.Works : (sbyte)0; f.OldLoad = f.Hanging; f.OldPart = f.Part; f.Works = 0; f.Waits = 0; }
        if (f.OldWorks != 0) { if (works == f.OldWorks && load == f.OldLoad && part >= f.OldPart) { f.Hanging = CraftLoad.Crew; return; } f.OldWorks = 0; }
        if (f.Works != 0 && (works != f.Works || load != f.Hanging || part < f.Part) && f.Waits < ISimView.TicksPerSecond / 2) { f.Waits++; return; }
        f.Works = works; f.Hanging = load; f.Part = part; f.Waits = 0;
    }

    /// <summary>The share of the work at which hook i is filled. The men (BattleSim.War.HangarLoads.cs, HandPlace) hang the three by the hangar's middle wall from 0.3 to 0.65 of it, then the three on the other side; on each side the middle one
    /// first, where they stand.</summary>
    internal static float HungAt(float side, int i, sbyte bay) => (side > 0 == bay > 0 ? 0.3f : 0.65f) + 0.35f * (i >> 1) switch { 1 => 0.3f, 2 => 0.6f, _ => 0.9f };

    /// <summary>The share of the work at which the big bomb changes from its jacks to its hook, or back (Places/HangarWork.cs has it up there then).</summary>
    internal const float BigAt = 0.9f;

    /// <summary>One of a Sparrow's loads that hangs on nothing: on its trolley, or in two men's hands. at: its middle, or (under) the lowest of it; yaw: the way its nose points.</summary>
    public void Loose(CraftLoad load, Vector3 at, float yaw, bool under)
    {
        if (_pass is null || (int)load >= _loads.Length || _loads[(int)load].Mesh is not (>= 0 and var mesh)) return; if (under) at.Y += _pass.HalfTall(mesh); if (!_pass.Open(at, _pass.RadiusOf(mesh), false)) return; var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw); _pass.Add(mesh, at, turn, at, turn);
    }

    /// <summary>What hangs outside: the passes of its load under a Sparrow (the one it flies now counts until its last bomb has left), the rockets in a Billygoat's tubes.</summary>
    private static int Hung(in CraftView v) => v.Kind == CraftKind.Billygoat ? v.Rockets : v.Passes;

    // ---- What lies in the hold of a Lifter Mach 1, and hangs on its hook

    /// <summary>The h-th aircraft drawn now, and the undersides of the ammunition crates aboard it, in its own frame: on the floor's rollers, or the one that goes down on the hook. packed: how full they are (CraftView.Packed). Gives how many; -1: there is no such aircraft.</summary>
    public int CratesOf(int h, Span<Vector3> at, out Hull hull, out ushort packed)
    {
        hull = default; packed = 0; if ((uint)h >= (uint)_hullN) return -1; hull = _hulls[h]; if (hull.Fades) return 0; var k = 0; while (k < Most && _flown[k].Number != hull.Number) k++; if (k == Most) return 0; ref readonly var f = ref _flown[k]; packed = f.V.Packed; var m = ModelOf(f.V.Kind); var n = Math.Min(Math.Min(f.V.Crates, m.Crates.Length), at.Length); if (n == 0) return 0;
        var hook = -1; for (var j = 0; j < m.Joints.Length; j++) if (m.Joints[j].Move == AirMove.Hook) hook = j; for (var i = 0; i < n; i++) at[i] = m.Crates[m.Crates.Length - 1 - i]; if (hook < 0 || f.Hook <= 0 || f.HookUp) return n; // down with one, up empty
        at[n - 1] = Vector3.Lerp(at[n - 1], m.Joints[hook].At + m.Joints[hook].Axis * f.Hook - new Vector3(0, CrateTall, 0), Math.Min(1, f.Hook / 0.8f)); return n; // off the rollers and out over the ramp as the wire takes it
    }
    /// <summary>An ammunition crate's height, as the rules lower it (BattleSim.War.CraftLiftRoute.cs).</summary>
    private const float CrateTall = 0.8f;

    // ---- The lamp

    private static bool Searches(in CraftView v) => v.Kind == CraftKind.Billygoat && v.Doing is CraftDoing.Circling or CraftDoing.Attacking;

    /// <summary>The lamp of the Billygoat that searches nearest to the middle of the view: where its light leaves it (picture space) and which way. Number 0: none. Whether it is dark enough to burn is the asker's to say.</summary>
    public (int Number, Vector3 At, Vector3 Way) Lamp => _lit;
    private (int Number, Vector3 At, Vector3 Way) _lit;

    private void Shines(in Flown f, AirModel m)
    {
        if (!Searches(f.V)) return; for (var j = 0; j < m.Joints.Length; j++)
        {
            if (m.Joints[j].Move != AirMove.Lamp) continue; var at = _at[j] + Vector3.Transform(m.LampAt, _turn[j]); var focus = _c.Camera.Focus; if (_lit.Number != 0 && Vector3.DistanceSquared(_lit.At, focus) <= Vector3.DistanceSquared(at, focus)) return; _lit = (f.Number, at, Vector3.Transform(Vector3.UnitX, _turn[j])); return;
        }
    }
}
