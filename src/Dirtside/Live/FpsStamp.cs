using System.Globalization;
using Dirtside.Play;

namespace Dirtside.Live;

/// <summary>
/// The film's frame-rate panel, top right, written on the processor straight into a frame's RGBA bytes: it costs the card nothing and shows the very frame it is on.
/// Big number: 1000 / the mean time of the last <see cref="Mean"/> frames. Second line: this frame and the card's own time. Third: the slow motion, while it lasts.
/// </summary>
public sealed class FpsStamp
{
    /// <summary>Frames the big number is the mean of.</summary>
    public const int Mean = 20;

    private readonly int _w, _h; private readonly Font _font; private readonly float _k; private readonly Dictionary<(int Glyph, int Pixels), Font.Picture?> _letters = [];
    private readonly double[] _last = new double[Mean]; private int _n; private readonly char[] _text = new char[64];

    public FpsStamp(int width, int height, Font? font = null)
    {
        _w = width; _h = height; _font = font ?? Font.Find(); _k = height / 1080f;
        int bw = Math.Min(width, (int)(400 * _k)), bh = Math.Min(height, (int)(150 * _k)), margin = Math.Min((int)(24 * _k), Math.Min(width - bw, height - bh));
        Box = (width - margin - bw, margin, bw, bh);
    }

    /// <summary>The only pixels this ever writes: left, top, width, height.</summary>
    public (int X, int Y, int W, int H) Box { get; }

    /// <summary>One more measured frame, in ms.</summary>
    public void Frame(double ms) => _last[_n++ % Mean] = ms;

    /// <summary>Frames a second over the last <see cref="Mean"/> frames (fewer at the very start).</summary>
    public double Fps { get { var n = Math.Min(_n, Mean); if (n == 0) return 0; var sum = 0.0; for (var i = 0; i < n; i++) sum += _last[i]; return sum > 0 ? 1000 * n / sum : 0; } }

    /// <summary>Writes the panel into a frame of the size given at the start.</summary>
    /// <param name="speed">The battle's speed: below 1 the slow-motion line shows.</param>
    public void Draw(Span<byte> rgba, double frameMs, double cardMs, float speed)
    {
        if (rgba.Length < _w * _h * 4) throw new ArgumentException("The frame is smaller than the panel was made for.");
        var (bx, by, bw, bh) = Box; var edge = Math.Max(1, (int)(2 * _k));
        for (var y = by; y < by + bh; y++)
        {
            var row = rgba.Slice((y * _w + bx) * 4, bw * 4);
            for (var x = 0; x < bw; x++)
            {
                var rim = x < edge || x >= bw - edge || y - by < edge || y - by >= bh - edge; var p = row.Slice(x * 4, 4);
                if (rim) { p[0] = 190; p[1] = 190; p[2] = 180; } else { p[0] = (byte)(p[0] * 56 >> 8); p[1] = (byte)(p[1] * 56 >> 8); p[2] = (byte)(p[2] * 56 >> 8); }
                p[3] = 255;
            }
        }
        var fps = Fps; (byte R, byte G, byte B) c = fps >= 59.5 ? ((byte)120, (byte)235, (byte)120) : fps >= 50 ? ((byte)245, (byte)200, (byte)90) : ((byte)245, (byte)105, (byte)90);
        var pad = (int)(22 * _k); var inv = CultureInfo.InvariantCulture; var t = _text.AsSpan();
        Math.Min(fps, 999).TryFormat(t, out var n, "0", inv); var x1 = Write(rgba, t[..n], bx + pad, by + (int)(72 * _k), (int)(74 * _k), c.R, c.G, c.B); Write(rgba, " fps", x1, by + (int)(72 * _k), (int)(36 * _k), 235, 235, 225);
        var at = 0; "frame ".CopyTo(t); at += 6; Math.Min(frameMs, 999.9).TryFormat(t[at..], out n, "0.0", inv); at += n; " ms   card ".CopyTo(t[at..]); at += 11; Math.Min(cardMs, 999.9).TryFormat(t[at..], out n, "0.0", inv); at += n; " ms".CopyTo(t[at..]); at += 3;
        Write(rgba, t[..at], bx + pad, by + (int)(106 * _k), (int)(25 * _k), 235, 235, 225);
        if (speed < 0.995f) { at = 0; "slow motion ".CopyTo(t); at += 12; speed.TryFormat(t[at..], out n, "0.00", inv); at += n; t[at++] = 'x'; Write(rgba, t[..at], bx + pad, by + (int)(136 * _k), (int)(25 * _k), 250, 215, 110); }
    }

    /// <summary>Letters on a line whose foot is at <paramref name="baseline"/>; nothing outside <see cref="Box"/>. Says where the next letter would go.</summary>
    private int Write(Span<byte> rgba, ReadOnlySpan<char> text, int x, int baseline, int pixels, byte r, byte g, byte b)
    {
        var (bx, by, bw, bh) = Box; var pen = (float)x;
        foreach (var ch in text)
        {
            var glyph = _font.Glyph(ch); if (!_letters.TryGetValue((glyph, pixels), out var pic)) _letters[(glyph, pixels)] = pic = _font.Draw(glyph, pixels);
            if (pic is not null)
            {
                int left = (int)MathF.Round(pen) + pic.X, top = baseline + pic.Y;
                for (var py = Math.Max(0, by - top); py < pic.H && top + py < by + bh; py++)
                    for (var px = Math.Max(0, bx - left); px < pic.W && left + px < bx + bw; px++)
                    {
                        var a = pic.Cover[py * pic.W + px]; if (a == 0) continue; var p = rgba.Slice(((top + py) * _w + left + px) * 4, 4);
                        p[0] = (byte)(p[0] + (r - p[0]) * a / 255); p[1] = (byte)(p[1] + (g - p[1]) * a / 255); p[2] = (byte)(p[2] + (b - p[2]) * a / 255);
                    }
            }
            pen += _font.Width(glyph) * (float)pixels / _font.Em;
        }
        return (int)MathF.Round(pen);
    }
}
