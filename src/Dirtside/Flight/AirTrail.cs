using System.Numerics;
using Dirtside.Effects;
using Dirtside.Gfx;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Flight;

/// <summary>
/// v0.3.10 (v0310-picture, plan 20 section 8.5): the smoke an aircraft leaves: one ribbon each, brown, black while it is hurt, carried off by the wind, never puffs. Kept as the places it passed, each with its
/// moment (as a Rocket bug's missiles are, FxRounds.Darts.cs), so it goes on hanging after its aircraft is down or out of sight. Only those nearest the view are drawn. Nothing is made per tick or frame.
/// </summary>
internal sealed class AirTrail : IDisposable
{
    private const int Most = 64, Spots = 64;
    /// <summary>A place it passed (map metres, seconds of battle). Cut: there is no smoke between this one and the one before it.</summary>
    private struct Spot { public double X, Z, At; public float Y; public bool Burnt, Cut; }
    /// <summary>Number 0: free. N of its Spots are filled, the newest at Last. Up: it leaves smoke now; Head: where its chimney is this frame (picture space).</summary>
    private struct Line { public int Number, N, Last; public bool Up, HasHead; public Vector3 Head; }

    private readonly Line[] _lines = new Line[Most]; private readonly Spot[] _spots = new Spot[Most * Spots]; private readonly int[] _near = new int[Most]; private readonly float[] _off = new float[Most];
    public FxSmokeTrails Ribbons { get; }
    public AirTrail(GpuContext gpu, FrameLighting frame) => Ribbons = new FxSmokeTrails(gpu, frame, Most * Spots);

    public void Clear() => Array.Clear(_lines);

    /// <summary>After a tick: each aircraft that smokes puts down the place it is at, often enough for a smooth bend and seldom enough that the ribbon's end has faded before its places run out.</summary>
    public void Tick(LiveContext c, BattleData.CraftLook look, int crafts, AirPart part)
    {
        var gap = MathF.Max(0.5f, look.TrailSeconds) / (Spots - 4); var now = c.TickTime + 1.0 / ISimView.TicksPerSecond; for (var k = 0; k < Most; k++) _lines[k].Up = false;
        for (var i = 0; i < crafts; i++)
        {
            if (!part.Smoking(i, out var number, out var x, out var y, out var z, out var burnt)) continue; var at = Of(number, now); if (at < 0) continue; ref var l = ref _lines[at]; l.Up = true; var since = l.N > 0 ? now - _spots[at * Spots + l.Last].At : double.MaxValue;
            if (since < gap) continue; l.Last = (l.Last + 1) % Spots; if (l.N < Spots) l.N++; _spots[at * Spots + l.Last] = new Spot { X = x, Y = y, Z = z, At = now, Burnt = burnt, Cut = since > 2 * gap + 0.4 };
        }
    }

    /// <summary>The ribbon of an aircraft, or a new one: an empty place, else the one whose smoke is oldest of those whose aircraft is gone.</summary>
    private int Of(int number, double now)
    {
        var free = -1; var old = -1; var oldest = now;
        for (var k = 0; k < Most; k++)
        {
            ref readonly var l = ref _lines[k]; if (l.Number == number) return k; if (l.Number == 0) { if (free < 0) free = k; } else if (!l.Up && l.N > 0 && _spots[k * Spots + l.Last].At < oldest) { oldest = _spots[k * Spots + l.Last].At; old = k; }
        }
        if (free < 0) free = old; if (free >= 0) _lines[free] = new Line { Number = number }; return free; // N 0: the last one's places count for nothing
    }

    public void Head(int number, Vector3 at) { for (var k = 0; k < Most; k++) if (_lines[k].Number == number) { _lines[k].Head = at; _lines[k].HasHead = true; return; } }

    public void Frame(LiveContext c, BattleData.CraftLook look)
    {
        Ribbons.Begin(look.TrailPixels); var now = c.Time; var lasts = MathF.Max(0.5f, look.TrailSeconds); var wind = WindNow.High; var size = new Vector4(MathF.Max(0.05f, look.TrailWidth), MathF.Max(0.05f, look.TrailWide), lasts, 0); var n = 0;
        for (var k = 0; k < Most; k++)
        {
            ref var l = ref _lines[k]; if (l.Number == 0) continue; if (!l.Up && (l.N == 0 || now - _spots[k * Spots + l.Last].At > lasts)) { l = default; continue; } if (l.N == 0) continue;
            ref readonly var s = ref _spots[k * Spots + l.Last]; _near[n] = k; _off[n++] = Vector3.DistanceSquared(new Vector3((float)(s.X - c.OriginX), s.Y, (float)(s.Z - c.OriginZ)), c.Camera.Focus);
        }
        Array.Sort(_off, _near, 0, n); Vector4 brown = new(look.Trail[0], look.Trail[1], look.Trail[2], Math.Clamp(look.TrailThick, 0, 1)), black = new(look.Burnt[0], look.Burnt[1], look.Burnt[2], Math.Clamp(look.TrailHurt, 0, 1)); var most = Math.Min(n, look.Trails);
        for (var i = 0; i < n; i++)
        {
            var k = _near[i]; ref var l = ref _lines[k]; var head = l.Up && l.HasHead; l.HasHead = false; if (i >= most) continue;
            var back = 0; while (back < l.N && Place(k, back).At > now) back++; if (back >= l.N) continue; // places of a moment not drawn yet: the picture is up to a tick behind
            Vector4 next; bool cut; if (head) { next = new Vector4(l.Head, 0); cut = false; } else { next = Hung(c, Place(k, back), now, wind); cut = Place(k, back).Cut; back++; }
            for (var ahead = next; back < l.N; back++)
            {
                ref readonly var s = ref Place(k, back); var here = Hung(c, s, now, wind); var behind = back + 1 < l.N && !s.Cut ? Hung(c, Place(k, back + 1), now, wind) : here; if (!cut) Ribbons.Add(ahead, next, here, behind, s.Burnt ? black : brown, size);
                ahead = cut ? here : next; next = here; cut = s.Cut; if (here.W > lasts) break;
            }
        }
    }

    private ref readonly Spot Place(int line, int back) => ref _spots[line * Spots + (_lines[line].Last - back + Spots) % Spots];
    private static Vector4 Hung(LiveContext c, in Spot s, double now, Vector3 wind) { var age = (float)Math.Max(0, now - s.At); return new((float)(s.X - c.OriginX) + wind.X * age, s.Y + 0.1f * age, (float)(s.Z - c.OriginZ) + wind.Z * age, age); }

    public void Dispose() => Ribbons.Dispose();
}
