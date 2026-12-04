using System.Globalization;
using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Gore;

/// <summary>
/// For looking at one thing at a time: DIRTSIDE_GORE_DEMO="time,x,z,kind,torn[,fromX,fromY,fromZ];..." plays those deaths and ignores the battle's.
/// Use it with --bugs 1 --men 1. Not the game.
/// </summary>
public sealed class GoreDemo
{
    private readonly List<(long Tick, Happening H)> _all = []; private readonly List<Happening> _now = [];

    public GoreDemo(string text)
    {
        foreach (var item in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var n = item.Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray(); var from = n.Length > 7 ? new Vector3(n[5], n[6], n[7]) : new Vector3(-7, 3, 1);
            _all.Add(((long)MathF.Round(n[0] * ISimView.TicksPerSecond), new Happening(HappeningKind.Death, 0, -1 - (int)n[3], (int)(Math.Abs(n[1]) * 71) % 628, 0, n[1], n[2], 0, from, n[4])));
        }
    }

    public List<Happening> At(long tick) { _now.Clear(); foreach (var (t, h) in _all) if (t == tick) _now.Add(h); return _now; }
}
