using System.Numerics;
using Dirtside.Play;
using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>v0.3.10 (v0310-hand, issue 90): the ghost of the airstrip in hand, on the FINISHED ground: the plane the rules would level (StripGuess.Height to ToHeight), not the land as it is, so one sees
/// where it cuts in and where it is filled up. Plank by plank, its shoulders beside them; each new piece green, red where its ground won't do, amber while the goods aren't there. Pieces that lie already have no
/// ghost. <see cref="StripTool"/> writes it, <see cref="PlacesPart"/> draws it, <see cref="GhostHand.Clear"/> takes it away. Two lots, made once; nothing is made in a frame.</summary>
public static class StripGhost
{
    private static StripGuess _now; private static float _wide, _level; private static bool _on;
    private static readonly BoxLot Good = new(), Bad = new();

    public static void Set(in StripGuess guess, float wide, float level) { _now = guess; _wide = wide; _level = level; _on = guess.Pieces > 0 && guess.Long > 1; }
    public static void Clear() => _on = false;

    /// <summary>Into the ghost pass's batch, in the colours every ghost has.</summary>
    public static void Draw(GhostBatch batch, double originX, double originZ, Vector4 good, Vector4 refused, Vector4 waiting)
    {
        if (!_on) return; ref readonly var g = ref _now; var look = InterfaceData.Now.Airstrip; var a = new Vector2(g.X, g.Z); var d = (new Vector2(g.ToX, g.ToZ) - a) / g.Long; var right = new Vector2(d.Y, -d.X); var yaw = MathF.Atan2(d.X, d.Y);
        Begin(Good, g); Begin(Bad, g); var piece = g.Long / g.Pieces; var planks = Math.Clamp((int)MathF.Round(piece / MathF.Max(1, look.Plank)), 1, 30); var each = piece / planks; var half = MathF.Max(0.2f, each / 2 - look.PlankGap / 2);
        var iron = new Vector3(0.30f, 0.29f, 0.27f); var stone = new Vector3(0.24f, 0.21f, 0.17f); var side = MathF.Max(0.2f, (_level - _wide) / 4); var thick = MathF.Max(0.02f, look.PlankThick);
        for (var k = 0; k < g.Pieces; k++)
        {
            if ((g.New >> k & 1) == 0) continue; var into = !g.Outside && (g.Good >> k & 1) != 0 ? Good : Bad;
            for (var p = 0; p < planks; p++) { var m = (k + (p + 0.5f) / planks) * piece; Put(into, d * m, Up(g, m), _wide / 2, thick, half, iron, yaw); }
            for (var s = -1; s <= 1; s += 2) for (var p = 0; p < 3; p++) { var m = (k + (p + 0.5f) / 3) * piece; Put(into, d * m + right * (s * (_wide / 2 + side)), Up(g, m), side, thick * 0.6f, piece / 6, stone, yaw); }
        }
        var whole = !g.Can && (g.New & ~g.Good) == 0; // every piece would do, but not the strip (its ends are blocked): all of it red
        if (Good.Boxes.Count > 0) batch.AddLot(Good, originX, originZ, whole ? refused : g.CanPay ? good : waiting, 0, 0); if (Bad.Boxes.Count > 0) batch.AddLot(Bad, originX, originZ, refused, 0, 0);
    }
    /// <summary>The plane at so many metres from the home end, above the home end.</summary>
    private static float Up(in StripGuess g, float metre) => (g.ToHeight - g.Height) * metre / g.Long;
    private static void Begin(BoxLot lot, in StripGuess g) { lot.Boxes.Clear(); lot.X = g.X; lot.Z = g.Z; lot.Y = g.Height; lot.Height = 1; lot.Radius = g.Long; }
    private static void Put(BoxLot lot, Vector2 at, float y, float wide, float high, float deep, Vector3 colour, float yaw) => lot.Boxes.Add(new Box { At = new Vector4(at.X, y, at.Y, yaw), Half = new Vector4(wide, high, deep, 0), Colour = new Vector4(colour, 1) });
}
