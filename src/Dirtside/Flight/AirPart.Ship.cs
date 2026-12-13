using System.Numerics;
using System.Text.Json;
using Dirtside.Assets;
using Dirtside.Effects;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Flight;

// v0.3.2 (v032-orbit, G01), made again for v0.3.10 (v0310-art-ship): the ship's own bombing craft on a run, drawn from the call alone (CallNow: the run's line, the second the lead craft is over its
// start, its speed and height; the rest from war.json overhead). They come down from orbit along the line from flightIn before its start, level off at flightHeight before the first bomb leaves, fly the
// line, and climb out to flightOut after its end. The rules never move them (nothing ticks for them); the bombs leave from where the craft are (BattleSim.War.Overhead.cs). They were drawn with the
// rounds (Effects/FxRounds.cs); here they get the army's paint, three levels and doors that move. Nothing is kept between frames and nothing is made per frame.
public sealed partial class AirPart
{
    /// <summary>The craft as its sidecar has it (assets/models/flight_craft.vehicle.json). Its axes are a round's: +Z front, +Y up; the origin in the middle of its hull.</summary>
    private readonly record struct ShipCraft(int Hull, int Bomb, AirJoint[] Doors, Vector3[] Hooks);

    /// <summary>Over how many metres of its way the bay's doors open before the first bomb and shut after the last, and how far from the bomb they stand wide open.</summary>
    private const float DoorsTake = 100, DoorsEarly = 45;

    private static readonly BattleData.OverheadData NoOverhead = new();
    private readonly CallNow[] _runs = new CallNow[16]; private readonly ShipCraft _ship;

    private static ShipCraft ShipOf(string folder, AirPass pass)
    {
        var path = Path.Combine(folder, "flight_craft.vehicle.json");
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path)); var root = doc.RootElement; var bombs = root.GetProperty("bombs"u8);
            return new ShipCraft(pass.Load(root.GetProperty("pieces"u8).GetProperty("Hull"u8).GetString()!), pass.Load(bombs.GetProperty("piece"u8).GetString()!),
                [.. root.GetProperty("moving"u8).EnumerateObject().Select(d => new AirJoint { Name = d.Name, Mesh = pass.Load(d.Value.GetProperty("piece"u8).GetString()!), On = -1, At = AirModel.V(d.Value.GetProperty("at"u8)), Axis = AirModel.V(d.Value.GetProperty("axis"u8)), To = d.Value.GetProperty("to"u8).GetSingle() })],
                [.. bombs.GetProperty("at"u8).EnumerateArray().Select(AirModel.V)]);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IOException) { throw new AssetException(path, e.Message, e); }
    }

    private void Ships(LiveContext c)
    {
        if (c.Sim is not IWar war) return; var n = war.CopyCalls(_runs); if (n == 0) return; var data = (c.Sim as IChanging)?.Data; var o = data?.Overhead ?? NoOverhead; var now = c.Time; var before = Math.Min(c.PreviousTime, now); var pass = _pass!;
        for (var i = 0; i < n; i++)
        {
            ref readonly var call = ref _runs[i]; if (call.Kind != CallKind.Bombing || call.Stage is not (CallStage.Coming or CallStage.Landing) || call.Over <= 0) continue;
            float dx = call.ToX - call.X, dz = call.ToZ - call.Z, len = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)); var along = new Vector2(dx / len, dz / len); var across = new Vector2(along.Y, -along.X);
            var craft = Math.Max(1, o.FlightCraft); var speed = MathF.Max(10, call.Speed); var high = MathF.Max(5, call.Height); var lead = MathF.Sqrt(2 * high / Dirtside.Sim.Planet.Gravity) * speed; // how far before its burst a bomb is let go
            var all = data?.Calls is { } rows && (uint)call.Number < (uint)rows.Length ? Math.Clamp(rows[call.Number].Rounds, 1, 64) : 12;
            for (var k = 0; k < craft; k++)
            {
                var m = k - (craft - 1) * 0.5f; var side = m * o.FlightGap; var behind = MathF.Abs(m) * o.FlightGap * 0.8f;
                var s = (float)(now - call.Over) * speed - behind; var sWas = (float)(before - call.Over) * speed - behind; if (s < -o.FlightIn || s > len + o.FlightOut) continue;
                var at = ShipAt(c, call, along, across, side, s, len, high, lead, o); var was = ShipAt(c, call, along, across, side, sWas, len, high, lead, o);
                var turn = RoundsPart.Turn(ShipAt(c, call, along, across, side, s + 2, len, high, lead, o) - at, 0); var turnWas = RoundsPart.Turn(ShipAt(c, call, along, across, side, sWas + 2, len, high, lead, o) - was, 0);
                if (!pass.Open(at, pass.RadiusOf(_ship.Hull) + 1, true)) return; pass.Add(_ship.Hull, at, turn, was, turnWas);
                // The rules' own sum: its bomb j leaves when it is lead before the j-th of as many even steps of the line (BattleSim.War.Overhead.cs).
                var each = all / craft + (k < all % craft ? 1 : 0); var step = len / Math.Max(1, each); float first = step * 0.5f - lead, last = len - step * 0.5f - lead;
                float open = Opened(s), openWas = Opened(sWas); float Opened(float p) { var w = Math.Clamp(MathF.Min(p - (first - DoorsEarly - DoorsTake), last + DoorsEarly + DoorsTake - p) / DoorsTake, 0, 1); return w * w * (3 - 2 * w); }
                foreach (ref readonly var d in _ship.Doors.AsSpan())
                    pass.Add(d.Mesh, at + Vector3.Transform(d.At, turn), turn * Quaternion.CreateFromAxisAngle(d.Axis, d.To * open * (MathF.PI / 180)), was + Vector3.Transform(d.At, turnWas), turnWas * Quaternion.CreateFromAxisAngle(d.Axis, d.To * openWas * (MathF.PI / 180)));
                if (open <= 0) continue; var gone = s < first ? 0 : Math.Min(each, (int)((s - first) / step) + 1); // what still hangs: seen only through open doors
                for (var h = Math.Max(0, gone - Math.Max(0, each - _ship.Hooks.Length)); h < Math.Min(each, _ship.Hooks.Length); h++) pass.Add(_ship.Bomb, at + Vector3.Transform(_ship.Hooks[h], turn), turn, was + Vector3.Transform(_ship.Hooks[h], turnWas), turnWas, 0, 1);
            }
        }
    }

    /// <summary>Where a craft is s metres along its run (negative: before the start), side metres across: pulling out of its dive before the first bomb leaves, climbing out after the end, each in a curve.</summary>
    private static Vector3 ShipAt(LiveContext c, in CallNow call, Vector2 along, Vector2 across, float side, float s, float len, float high, float lead, BattleData.OverheadData o)
    {
        var p = new Vector2(call.X, call.Z) + along * s + across * side; var level = -lead - 40; var dive = MathF.Max(0, o.FlightDive);
        var t = s < level ? (level - s) / MathF.Max(1, o.FlightIn + level) : s > len + 40 ? (s - len - 40) / MathF.Max(1, o.FlightOut - 40) : 0; var up = dive * t * t;
        var half = c.Sim.HalfSize; var ground = c.Sim.Ground(Math.Clamp(p.X, -half, half), Math.Clamp(p.Y, -half, half));
        return new Vector3((float)(p.X - c.OriginX), MathF.Max(ground + 20, c.Sim.Ground(call.X, call.Z) + high) + up, (float)(p.Y - c.OriginZ));
    }
}
