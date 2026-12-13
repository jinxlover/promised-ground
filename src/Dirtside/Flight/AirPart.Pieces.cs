using System.Numerics;
using System.Text.Json;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Flight;

// v0.3.10 (v0310-picture): how an aircraft's pieces move, what hangs under it, and how its wreck lies.
public sealed partial class AirPart
{
    /// <summary>What a Sparrow hangs: its model (-1: nothing to see), and how far its middle lies under its hook (m).</summary>
    private readonly record struct Load(int Mesh, float Hang);

    /// <summary>By CraftLoad, from Bombs to BigBomb (the cannon's belts are inside the hull).</summary>
    private static Load[] LoadsOf(string folder, AirPass pass)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "round_air.json"))); var root = doc.RootElement; Load L(string name) => new(pass.Load(name), root.GetProperty(name).GetProperty("hang"u8).GetSingle()); var none = new Load(-1, 0);
        return [none, none, L("round_air_bomb"), L("round_air_basket"), L("round_air_firebomb"), L("round_air_smoke"), L("round_air_rocket"), L("round_air_bigbomb")];
    }

    /// <summary>The ramp with its lip on the ground (degrees); in the air it goes on to the end of its range (lifter.vehicle.json, ramp).</summary>
    private const float RampDown = 63;

    private static void Toward(ref float v, float to, float step) => v = v < to ? MathF.Min(to, v + step) : MathF.Max(to, v - step);

    /// <summary>The pieces of one aircraft, <paramref name="dt"/> seconds on: from what it is doing to each joint's degrees (or metres).</summary>
    private void Pieces(ref Flown f, int k, float dt)
    {
        var v = f.V; var m = ModelOf(v.Kind); var gains = (v.Speed - f.SpeedWas) * ISimView.TicksPerSecond / Math.Max(1, _c.Span); var slows = v.Speed > 1 && gains < -1.5f;
        // The fans blow down to hover and are tilted ahead by how fast it flies; a little back to brake.
        Toward(ref f.Arm, slows ? -0.15f : Math.Clamp(v.Speed / MathF.Max(1, Row(_c, v.Kind)?.Speed ?? 40), 0, 1), 0.7f * dt);
        Toward(ref f.Flap, v.Doing switch { CraftDoing.Landing => 1, CraftDoing.Rolling or CraftDoing.Climbing or CraftDoing.Attacking => 0.5f, _ => 0 }, 0.35f * dt); Toward(ref f.Brake, v.Doing == CraftDoing.Landing && slows ? 1 : 0, 2 * dt);
        Toward(ref f.Bay, f.Works != 0 && f.Hanging == CraftLoad.BigBomb ? 1 : v.Doors, 2 * dt); /* on the ground its bay stands open while the big bomb goes in or comes out */ var open = Guns(ref f, m, dt); Toward(ref f.Side, open ? 1 : v.Doors, dt); var lowers = !f.Low && (v.Hook > 0 || f.Hook > 0.02f || v.Doing == CraftDoing.Ropes && v.Crates > 0); /* v0.3.10: something goes down on the hook: the ramp hangs straight down, out of its way */ Toward(ref f.Ramp, lowers ? 120 / RampDown : v.Doing == CraftDoing.Landed ? v.Doors : 0, (lowers ? 1.1f : 0.7f) * dt); var hangs = v.Ropes && v.Doing == CraftDoing.Ropes; /* Ropes says how they will get down, Doing that they do */ Toward(ref f.Rope, hangs ? 1 : 0, (hangs ? 0.9f : 0.5f) * dt);
        if (f.Clinker > 0) f.Clinker = MathF.Max(0, f.Clinker - dt / 1.5f); // a box fell: its flap drops open and shuts again
        if (f.Low) f.Rolled = (f.Rolled + v.Speed * MathF.Min(dt, 1) / m.WheelRadius) % MathF.Tau;
        var runs = v.Doing switch { CraftDoing.Parked => 0f, CraftDoing.Landed => 0.45f, CraftDoing.Readying => 0.6f, _ => 1f }; var turns = Look(_c).FanTurns * 360;
        for (var e = 0; e < 4; e++)
        {
            var dead = v.Kind == CraftKind.Billygoat ? (v.EnginesOut & 3) == 3 /* one shaft joins both: either engine turns both fans (plan 20) */ : (v.EnginesOut >> e & 1) != 0; ref var rate = ref _rate[k * 4 + e]; Toward(ref rate, dead ? f.Low ? 0 : 0.12f : runs, dt / 4); ref var s = ref _spin[k * 4 + e]; s = (s + rate * turns * MathF.Min(dt, 1)) % 360; // a dead fan turns slowly in the wind
        }
        var a = _angle.AsSpan(k * AirModel.MostJoints, m.Joints.Length); const float deg = 180 / MathF.PI;
        for (var j = 0; j < a.Length; j++)
        {
            ref readonly var o = ref m.Joints[j]; a[j] = o.Move switch
            {
                AirMove.Arm => f.Arm >= 0 ? o.From * f.Arm : o.To * MathF.Min(1, -f.Arm / 0.15f), AirMove.Fan => _spin[k * 4 + Math.Min(3, o.Engine)] * o.Spins, AirMove.Flap => o.To * f.Flap, AirMove.Brake => o.To * f.Brake, AirMove.Bay => o.To * f.Bay,
                AirMove.SideDoor => o.To * f.Side, AirMove.Clinker => o.To * MathF.Min(1, 3 * f.Clinker), AirMove.Leg => o.To * (1 - Math.Clamp(v.Wheels, 0, 1)), AirMove.Wheel => -f.Rolled * deg, AirMove.Ramp => MathF.Min(o.To, RampDown * f.Ramp),
                AirMove.Turret => Math.Clamp(v.GunYaw * deg, o.From, o.To), AirMove.Gun => Math.Clamp(v.GunPitch * deg, o.From, o.To), AirMove.LampTurn or AirMove.Lamp or AirMove.DoorArm or AirMove.DoorTurn or AirMove.DoorGun or AirMove.Hook or AirMove.Winch => Hand(f, m, o, a[j], dt), _ => o.Rest,
            };
        }
    }

    /// <summary>Every joint's place and turn for a hull at <paramref name="at"/>, carriers before what rides on them.</summary>
    private static void Pose(AirModel m, ReadOnlySpan<float> angle, Vector3 at, Quaternion turn, Vector3[] places, Quaternion[] turns)
    {
        for (var j = 0; j < m.Joints.Length; j++)
        {
            ref readonly var o = ref m.Joints[j]; var (p, q) = o.On < 0 ? (at, turn) : (places[o.On], turns[o.On]);
            places[j] = p + Vector3.Transform(o.Slide ? o.At + o.Axis * angle[j] : o.At, q); turns[j] = o.Slide ? q : q * Quaternion.CreateFromAxisAngle(o.Axis, angle[j] * (MathF.PI / 180));
        }
    }

    private static readonly Quaternion Ahead = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2); // a load points along +Z, an aircraft along +X

    /// <summary>v0310-hand (Play/DirectPart.Air.cs): the aircraft whose gun the player looks along, by its Number, 0 none: only its shadow is drawn, as of a vehicle whose sight he looks through.</summary>
    public static int HiddenCraft { get; set; }

    private void Draw(in Flown f, int k, AirModel m, Vector3 at, Quaternion turn, Vector3 was, Quaternion turnWas)
    {
        var pass = _pass!; var n = m.Joints.Length; if (!pass.Open(at + Vector3.Transform(m.Middle, turn), Wide(m), !f.Low, f.Number == HiddenCraft)) return; pass.Add(Hurt(f.V) ? m.Hurt : m.Hull, at, turn, was, turnWas); pass.Add(m.Glass, at, turn, was, turnWas, 1, 1); // near, its panes are left out: the crew sit behind them
        Pose(m, _angle.AsSpan(k * AirModel.MostJoints, n), at, turn, _at, _turn); Pose(m, _angleWas.AsSpan(k * AirModel.MostJoints, n), was, turnWas, _was, _turnWas);
        for (var j = 0; j < n; j++) pass.Add(m.Joints[j].Mesh, _at[j], _turn[j], _was[j], _turnWas[j], 0, m.Joints[j].Far ? 2 : 1);
        if (!Manned) pass.Add(m.Glass, at, turn, was, turnWas, 0, 0); // nobody draws its crew: its panes stay in near too, so nobody looks into an empty cockpit
        if (f.Rope > 0.02f) foreach (var r in m.Ropes)
        {
            pass.Add(m.Rope, at + Vector3.Transform(r, turn), turn, was + Vector3.Transform(r, turnWas), turnWas, 0, 1, f.Rope); var foot = r - Vector3.UnitY * (m.RopeLong * f.Rope); pass.Add(m.RopeEnd, at + Vector3.Transform(foot, turn), turn, was + Vector3.Transform(foot, turnWas), turnWas, 0, 1);
        }
        if (f.Hook > 0.02f) pass.Add(m.Cable, at + Vector3.Transform(m.CableAt, turn), turn, was + Vector3.Transform(m.CableAt, turnWas), turnWas, 0, 1, f.Hook / m.CableLong);
        Hangs(f, m, at, turn, was, turnWas); Crew(f, k, m, at, turn, was, turnWas); Shines(f, m);
    }

    /// <summary>The radius of a sphere round an aircraft, whatever its pieces do.</summary>
    private float Wide(AirModel m) => _pass!.RadiusOf(m.Hull) + 4;

    /// <summary>What still hangs under a Sparrow, and the rockets still in a Billygoat's tubes.</summary>
    private void Hangs(in Flown f, AirModel m, Vector3 at, Quaternion turn, Vector3 was, Quaternion turnWas)
    {
        var pass = _pass!; void Hang(int mesh, Vector3 place) => pass.Add(mesh, at + Vector3.Transform(place, turn), turn * Ahead, was + Vector3.Transform(place, turnWas), turnWas * Ahead, 0, 1);
        if (f.V.Kind == CraftKind.Billygoat) { for (var i = Math.Max(0, m.Tubes.Length - Hung(f.V)); i < m.Tubes.Length; i++) Hang(_tip, m.Tubes[i] - new Vector3(pass.Nose(_tip), 0, 0)); return; }
        if (f.V.Kind != CraftKind.Sparrow) return; var load = (int)(Hung(f.V) > 0 || f.Works != 1 ? f.V.Load : f.Hanging); var has = load < _loads.Length && _loads[load].Mesh >= 0; var what = has ? _loads[load] : default; var works = has && (int)f.Hanging == load ? f.Works : 0; // 1: another pass of it goes on, hook by hook, as the men hang it; -1: one comes off in the same way
        if (load == (int)CraftLoad.BigBomb) { if (m.Bay is { } bay && (Hung(f.V) > 0 ? f.Let == 0 && !(works < 0 && f.Part >= BigAt) : works > 0 && f.Part >= BigAt)) Hang(what.Mesh, bay - new Vector3(0, what.Hang, 0)); return; }
        if (!has && f.Baskets == 0) return; var count = has && (_c.Sim as IChanging)?.Data.CraftLoads is { } rows && load - 1 < rows.Length ? rows[load - 1].Count : 24; var hooks = m.Racks.Length; var small = load == (int)CraftLoad.SmallBombs || !has; var each = small ? Math.Max(1, count / Math.Max(1, hooks)) : 1; var n = 0; // how many leave each hook in a pass
        for (var i = 0; i < hooks; i++)
        {
            if (!small && count <= hooks - 2 && i is 2 or 3) continue; /* four hang on the outer and the inner hooks, six on all of them */ var left = f.Let >= ++n * each ? 1 : 0; // they leave in the hooks' order, the outer pair first
            var full = has ? Math.Max(0, Hung(f.V) - left + (works != 0 && f.Part >= HungAt(m.Racks[i].Z, i, f.BaySide) ? works : 0)) : 0; var empty = small ? f.Baskets + left : 0; // a basket stays on its hook when it is empty
            for (var j = 0; j < full + empty && j < 4; j++) { var mesh = j < full ? what.Mesh : _basketEmpty; var down = j < full || has ? what.Hang : _loads[(int)CraftLoad.SmallBombs].Hang; Hang(mesh, m.Racks[i] - new Vector3(0, down, 0) + Bunch(j) * (2.05f * pass.HalfTall(mesh))); }
        }
    }

    /// <summary>A pass takes one from each hook, so a hook carries as many as there are passes: the first close under it, the next two below it side by side, as a bunch. In their own widths.</summary>
    private static Vector3 Bunch(int j) => j switch { 1 => new(0, -0.87f, -0.5f), 2 => new(0, -0.87f, 0.5f), 3 => new(0, -1.73f, 0), _ => default };

    /// <summary>What left a Sparrow this tick: a bomb by where it left, a rocket's Shot by whose it is. The view says how many passes hang (CraftView.Passes); this counts what is gone of the one it flies.</summary>
    private void LetGo(LiveContext c)
    {
        var n = c.Sim.CopyRounds(_rounds); var last = _lastRound; for (var i = 0; i < n; i++)
        {
            ref readonly var r = ref _rounds[i]; if (r.Serial <= last || r.Kind == RoundKind.Dart) continue; _lastRound = Math.Max(_lastRound, r.Serial);
            if (!_begun || r.Kind is not (RoundKind.FlightBomb or RoundKind.SmallBomb or RoundKind.FireCan or RoundKind.SmokeCan or RoundKind.BigBomb)) continue; var k = Near(r.FromX, r.FromY, r.FromZ); if (k >= 0 && !_flown[k].Spent) _flown[k].Let++;
        }
        foreach (ref readonly var h in c.Sim.Happenings) { if (h.Kind != HappeningKind.Shot || h.Body >= 0 /* a man's, a truck's */) continue; if (h.What == 1 /* the squads' machine gun: a door gun's */) { DoorFires(h); continue; } if (h.What != 11 /* the rules' SalvoShot */) continue; for (var k = 0; k < Most; k++) if (_flown[k].Number == -h.Body) { if (!_flown[k].Spent) _flown[k].Let++; break; } }
    }

    private int Near(double x, double y, double z)
    {
        var best = -1; var off = double.MaxValue; for (var k = 0; k < Most; k++)
        {
            ref readonly var f = ref _flown[k]; if (f.Number == 0 || f.V.Kind != CraftKind.Sparrow) continue; var reach = 12 + f.V.Speed / ISimView.TicksPerSecond; double dx = f.V.ToX - x, dy = f.V.ToY - y, dz = f.V.ToZ - z; var d = dx * dx + dy * dy + dz * dz;
            if (d < reach * reach && d < off) { off = d; best = k; }
        }
        return best;
    }

    // ---- Wrecks

    private void Wrecks(LiveContext c, IWar war)
    {
        var n = war.CopyWrecks(_all); for (var k = 0; k < _wreckN; k++) _wrecks[k].Here = false;
        for (var i = 0; i < n; i++)
        {
            ref readonly var w = ref _all[i]; if (w.Kind is < WreckKind.Sparrow or > WreckKind.LifterMach1) continue; var k = 0; while (k < _wreckN && _wrecks[k].Number != w.Number) k++;
            if (k == _wreckN) { if (k == _wrecks.Length) continue; _wrecks[_wreckN++] = new Lying { Number = w.Number, Since = _begun ? c.TickTime - w.Age(c.Sim.Tick) : double.NegativeInfinity }; }
            ref var o = ref _wrecks[k]; o.Here = true; o.V = w; o.Y = c.Sim.Ground(w.X, w.Z) + Dirtside.Ground.StripGround.Over(w.X, w.Z); o.Up = UpAt(c, w.X, w.Z);
        }
        var keep = 0; for (var k = 0; k < _wreckN; k++) if (_wrecks[k].Here) _wrecks[keep++] = _wrecks[k]; _wreckN = keep;
    }

    /// <summary>Each wreck where it lies: flat if it came down gliding, its nose in the ground if it spun in. What tore off it flies out and stays where it fell, the same way each time the war is loaded.</summary>
    private void DrawWrecks(LiveContext c)
    {
        for (var k = 0; k < _wreckN; k++)
        {
            ref readonly var w = ref _wrecks[k]; var m = _models[w.V.Kind - WreckKind.Sparrow]; var at = new Vector3((float)(w.V.X - c.OriginX), w.Y, (float)(w.V.Z - c.OriginZ)); var turn = Stand(w.Up, w.V.Yaw); if (w.V.Lies == 1) { turn = Quaternion.Normalize(turn * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -0.3f)); at.Y += 0.6f; }
            if (!_pass!.Open(at, Wide(m), false)) return; _pass.Add(m.Wreck, at, turn, at, turn);
            for (var i = 0; i < m.Thrown.Length; i++)
            {
                const float flies = 1.5f; var seed = (uint)(w.Number * 31 + i * 7) * 2654435761u / 4294967296f; seed -= MathF.Floor(seed); var way = w.V.Yaw + (i % 2 == 0 ? 1 : -1) * (0.9f + 0.8f * seed); var far = 9 + 7 * seed;
                var s = (float)Math.Clamp((c.Time - w.Since) / flies, 0, 1); var sWas = (float)Math.Clamp((c.PreviousTime - w.Since) / flies, 0, 1); var end = c.Place(w.V.X + MathF.Sin(way) * far, w.V.Z + MathF.Cos(way) * far, 0.8f * _pass.HalfTall(m.Thrown[i])); var spin = new Vector3(0.4f, way, 3 + 4 * seed);
                var now = Vector3.Lerp(at, end, s) + Vector3.UnitY * (14 * s * (1 - s)); if (!_pass.Open(now, 4, false)) return; _pass.Add(m.Thrown[i], now, Torn(spin, 1 - s), Vector3.Lerp(at, end, sWas) + Vector3.UnitY * (14 * sWas * (1 - sWas)), Torn(spin, 1 - sWas));
            }
        }
    }
    private static Quaternion Torn(Vector3 spin, float left) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, spin.Y) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, spin.X + spin.Z * left) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 2 * spin.Z * left);
}
