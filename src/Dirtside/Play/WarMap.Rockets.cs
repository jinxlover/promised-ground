using System.Globalization;
using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-bugs-touched, issue 112): Rocket bugs on both maps. Our side: each one known of, its picture and a dashed ring as wide as its missiles reach, fainter the longer ago it was seen; only
// heard, the ring has fewer dashes and the words say "near here". The bug player: the same ring round his own, while its household is in hand.
public sealed partial class WarMap
{
    private readonly RocketMarkNow[] _rocketsOnMap = new RocketMarkNow[16]; private readonly (int Seconds, bool Rough, string Words)[] _rocketSaid = new (int, bool, string)[16];

    private void RocketRings(PlayContext c, IUi ui, IWar war, bool big, float k)
    {
        if (Bugs) { OwnRockets(c, ui, k); return; } if (!Shows(MapLayer.Bugs)) return; var n = war.CopyRocketMarks(_rocketsOnMap); var now = war.Tick / (float)ISimView.TicksPerSecond;
        for (var i = 0; i < n; i++)
        {
            ref readonly var m = ref _rocketsOnMap[i]; var old = MathF.Max(0, now - m.Seen); var ink = Red with { W = Math.Clamp(1 - old / MathF.Max(1, m.Lasts), 0.3f, 1) }; var q = OnWindow(new(m.X, m.Z)); Dashes(ui, q, m.Ring / _scale, ink, 1.6f * k, m.Rough ? 4 : 2);
            var half = 6.5f * k; if (!Inside(q, half)) continue; if (ui is Ui real) real.Icon("mark.snuffer", q - new Vector2(half), 2 * half, new Vector4(1, 1, 1, ink.W)); if (!big) continue;
            ref var said = ref _rocketSaid[i]; var seconds = old < 10 ? 0 : (int)(old / 10) * 10; if (said.Words is null || said.Seconds != seconds || said.Rough != m.Rough) said = (seconds, m.Rough, (m.Rough ? "Rocket bug near here" : "Rocket bug") + (seconds > 0 ? ", " + seconds.ToString(CultureInfo.InvariantCulture) + " s ago" : "")); // made once every ten seconds
            var wide = ui is Ui mu ? mu.Measure(said.Words, 13) : said.Words.Length * 7; var at = new Vector2(q.X + half + 4, q.Y - 8); if (at.X + wide + 2 > _at.X + _size.X) at.X = q.X - half - 4 - wide; ui.TextAt(at, said.Words, ink with { W = MathF.Max(0.6f, ink.W) }, 13);
        }
    }

    /// <summary>The bug player's: how far its missiles reach, for each one of his in hand.</summary>
    private void OwnRockets(PlayContext c, IUi ui, float k)
    {
        if (c.Chosen.Count == 0 || SnufferPlay.Reach(c) is not (> 0 and var reach)) return; var kind = SnufferPlay.Kind(c); if (kind < 0) return;
        foreach (ref readonly var b in c.Battle.Bodies) if (b.Kind == kind && b.Act != Act.Dead && c.Chosen.Contains(c.Battle.GroupOf(b.Id))) Dashes(ui, OnWindow(new((float)b.X, (float)b.Z)), reach / _scale, Link, 1.6f * k, 2);
    }

    /// <summary>A dashed ring, cut at the frame. every: one piece in so many is drawn.</summary>
    private void Dashes(IUi ui, Vector2 q, float r, Vector4 ink, float width, int every)
    {
        if (r < 3 || q.X + r < _at.X || q.Y + r < _at.Y || q.X - r > _at.X + _size.X || q.Y - r > _at.Y + _size.Y) return; var n = Math.Clamp((int)(r * 0.5f) / 4 * 4, 24, 96);
        for (var i = 0; i < n; i += every) { float a = i * MathF.Tau / n, b = (i + 1) * MathF.Tau / n; Stroke(ui, q + r * new Vector2(MathF.Cos(a), MathF.Sin(a)), q + r * new Vector2(MathF.Cos(b), MathF.Sin(b)), ink, width); }
    }
}
