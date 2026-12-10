using System.Buffers.Binary;

namespace Dirtside.Play;

/// <summary>
/// Reads a TrueType font file and makes pictures of its letters. (The Stb package here has no TrueType functions, so this is our own: outlines,
/// the letter table and widths, nothing else.) The font is read from Windows at run time and never copied into the project.
/// </summary>
public sealed class Font
{
    private readonly byte[] _f; private readonly Dictionary<string, (int At, int Length)> _tables = []; private readonly int _loca, _glyf, _hmtx, _widths, _cmap; private readonly bool _long, _wide;
    /// <summary>In font units: the size of the square, how far letters rise above and hang below the line.</summary>
    public readonly int Em, Rise, Hang;
    public string Name { get; }

    public sealed record Picture(int W, int H, int X, int Y, byte[] Cover);

    /// <summary>The first of these that this PC has.</summary>
    public static Font Find()
    {
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts); var tried = new List<string>();
        foreach (var name in (string[])["bahnschrift.ttf", "segoeui.ttf", "tahoma.ttf", "arial.ttf", "verdana.ttf"])
            try { var p = Path.Combine(folder, name); if (File.Exists(p)) return new Font(p); tried.Add(name); } catch (Exception e) { tried.Add($"{name} ({e.Message})"); }
        // None of the usual ones: any that can be read and has letters.
        if (Directory.Exists(folder)) foreach (var p in Directory.EnumerateFiles(folder, "*.ttf").Order(StringComparer.OrdinalIgnoreCase)) try { var f = new Font(p); if (f.Glyph('A') > 0 && f.Glyph('z') > 0 && f.Glyph('0') > 0 && f.Draw(f.Glyph('A'), 20) is not null) return f; } catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
        throw new PlainTrouble("Windows has no font the game can write with. One of these is needed: Segoe UI, Tahoma, Arial, Verdana.", $"No usable font in {folder}. Tried {string.Join(", ", tried)}.");
    }

    /// <summary>The friendly letters (the Keys page's first question, KeysPage.cs): Comic Sans, read from Windows and never shipped; else the next friendliest; else null.</summary>
    public static Font? FindFriendly()
    {
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        foreach (var name in (string[])["comic.ttf", "segoepr.ttf", "segoesc.ttf", "trebuc.ttf", "verdana.ttf"]) try { var p = Path.Combine(folder, name); if (File.Exists(p)) return new Font(p); } catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or IndexOutOfRangeException or ArgumentOutOfRangeException) { }
        return null;
    }

    public Font(string path)
    {
        Name = Path.GetFileNameWithoutExtension(path); _f = File.ReadAllBytes(path); var n = U16(4);
        for (var i = 0; i < n; i++) { var at = 12 + i * 16; _tables[System.Text.Encoding.ASCII.GetString(_f, at, 4)] = (I32(at + 8), I32(at + 12)); }
        int T(string t) => _tables.TryGetValue(t, out var x) ? x.At : throw new InvalidDataException($"{path} has no {t} table");
        var head = T("head"); Em = U16(head + 18); _long = I16(head + 50) != 0; var hhea = T("hhea"); Rise = I16(hhea + 4); Hang = -I16(hhea + 6); _widths = U16(hhea + 34); _hmtx = T("hmtx"); _loca = T("loca"); _glyf = T("glyf");
        var cmap = T("cmap"); for (var i = 0; i < U16(cmap + 2); i++)
        {
            int platform = U16(cmap + 4 + i * 8), kind = U16(cmap + 6 + i * 8), at = cmap + I32(cmap + 8 + i * 8), format = U16(at);
            if (format == 12 && (platform == 0 || platform == 3 && kind == 10)) { _cmap = at; _wide = true; } else if (format == 4 && !_wide && (platform == 0 || platform == 3 && kind == 1)) _cmap = at;
        }
        if (_cmap == 0) throw new InvalidDataException($"{path} has no letter table this can read");
    }

    private int U16(int at) => BinaryPrimitives.ReadUInt16BigEndian(_f.AsSpan(at)); private int I16(int at) => BinaryPrimitives.ReadInt16BigEndian(_f.AsSpan(at)); private int I32(int at) => BinaryPrimitives.ReadInt32BigEndian(_f.AsSpan(at));

    public int Glyph(int c)
    {
        if (_wide) { var n = I32(_cmap + 12); for (var i = 0; i < n; i++) { var g = _cmap + 16 + i * 12; if (c <= I32(g + 4)) return c >= I32(g) ? I32(g + 8) + c - I32(g) : 0; } return 0; }
        var seg = U16(_cmap + 6); for (var i = 0; i < seg; i += 2)
        {
            if (c > U16(_cmap + 14 + i)) continue; var start = U16(_cmap + 16 + seg + i); if (c < start) return 0; var delta = U16(_cmap + 16 + 2 * seg + i); var at = _cmap + 16 + 3 * seg + i; var range = U16(at);
            if (range == 0) return (c + delta) & 0xFFFF; var g = U16(at + range + (c - start) * 2); return g == 0 ? 0 : (g + delta) & 0xFFFF;
        }
        return 0;
    }

    /// <summary>How far the next letter lies, in font units.</summary>
    public int Width(int glyph) => U16(_hmtx + 4 * Math.Min(glyph, _widths - 1));

    private (int From, int To) Where(int g) => _long ? (I32(_loca + 4 * g), I32(_loca + 4 * g + 4)) : (2 * U16(_loca + 2 * g), 2 * U16(_loca + 2 * g + 2));

    private void Outline(int g, float a, float b, float c, float d, float e, float f, List<(float X, float Y, float X2, float Y2)> into, int deep = 0)
    {
        var (from, to) = Where(g); if (to <= from || deep > 5) return; var at = _glyf + from; var contours = I16(at); var p = at + 10;
        if (contours < 0)
        {
            for (int flags; ;)
            {
                flags = U16(p); var part = U16(p + 2); p += 4; float dx, dy, xx = 1, xy = 0, yx = 0, yy = 1; if ((flags & 1) != 0) { dx = I16(p); dy = I16(p + 2); p += 4; } else { dx = (sbyte)_f[p]; dy = (sbyte)_f[p + 1]; p += 2; }
                if ((flags & 2) == 0) dx = dy = 0; float Q() { var v = I16(p) / 16384f; p += 2; return v; }
                if ((flags & 8) != 0) xx = yy = Q(); else if ((flags & 0x40) != 0) { xx = Q(); yy = Q(); } else if ((flags & 0x80) != 0) { xx = Q(); xy = Q(); yx = Q(); yy = Q(); }
                Outline(part, a * xx + c * xy, b * xx + d * xy, a * yx + c * yy, b * yx + d * yy, a * dx + c * dy + e, b * dx + d * dy + f, into, deep + 1); if ((flags & 0x20) == 0) return;
            }
        }
        var ends = new int[contours]; for (var i = 0; i < contours; i++) { ends[i] = U16(p); p += 2; } var n = contours == 0 ? 0 : ends[^1] + 1; p += 2 + U16(p);
        var flag = new byte[n]; for (var i = 0; i < n;) { var v = _f[p++]; flag[i++] = v; if ((v & 8) != 0) for (var r = _f[p++]; r > 0; r--) flag[i++] = v; }
        var xs = new float[n]; var ys = new float[n]; for (int i = 0, v = 0; i < n; i++) { if ((flag[i] & 2) != 0) v += (flag[i] & 16) != 0 ? _f[p++] : -_f[p++]; else if ((flag[i] & 16) == 0) { v += I16(p); p += 2; } xs[i] = v; }
        for (int i = 0, v = 0; i < n; i++) { if ((flag[i] & 4) != 0) v += (flag[i] & 32) != 0 ? _f[p++] : -_f[p++]; else if ((flag[i] & 32) == 0) { v += I16(p); p += 2; } ys[i] = v; }
        for (var i = 0; i < n; i++) (xs[i], ys[i]) = (a * xs[i] + c * ys[i] + e, b * xs[i] + d * ys[i] + f);
        for (int k = 0, first = 0; k < contours; first = ends[k++] + 1)
        {
            var m = ends[k] - first + 1; if (m < 2) continue; bool On(int i) => (flag[first + i % m] & 1) != 0; (float X, float Y) P(int i) => (xs[first + i % m], ys[first + i % m]); static (float X, float Y) Mid((float X, float Y) a, (float X, float Y) b) => ((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            var begin = 0; while (begin < m && !On(begin)) begin++; var now = begin < m ? P(begin) : Mid(P(0), P(m - 1)); if (begin == m) begin = m - 1;
            for (var i = 1; i <= m; i++)
            {
                var q = P(begin + i); if (On(begin + i)) { into.Add((now.X, now.Y, q.X, q.Y)); now = q; continue; }
                var next = On(begin + i + 1) ? P(begin + i + 1) : Mid(q, P(begin + i + 1)); var was = now;
                for (var s = 1; s <= 6; s++) { var t = s / 6f; var u = 1 - t; (float X, float Y) at2 = (u * u * was.X + 2 * u * t * q.X + t * t * next.X, u * u * was.Y + 2 * u * t * q.Y + t * t * next.Y); into.Add((now.X, now.Y, at2.X, at2.Y)); now = at2; }
                if (On(begin + i + 1)) i++;
            }
        }
    }

    /// <summary>The letter at this many pixels to the square: how much of each pixel it covers. X and Y: from the pen to the picture's corner.</summary>
    public Picture? Draw(int glyph, float pixels)
    {
        var s = pixels / Em; var lines = new List<(float X, float Y, float X2, float Y2)>(); Outline(glyph, s, 0, 0, -s, 0, 0, lines); if (lines.Count == 0) return null;
        float l = lines.Min(v => Math.Min(v.X, v.X2)), r = lines.Max(v => Math.Max(v.X, v.X2)), t = lines.Min(v => Math.Min(v.Y, v.Y2)), b = lines.Max(v => Math.Max(v.Y, v.Y2));
        int x0 = (int)MathF.Floor(l), y0 = (int)MathF.Floor(t), w = (int)MathF.Ceiling(r) - x0 + 1, h = (int)MathF.Ceiling(b) - y0 + 1; var sum = new float[w * h + 2];
        // Each edge adds the area it covers to its right; a running sum over a row then gives every pixel's share exactly.
        foreach (var e in lines)
        {
            var (ax, ay, bx, by) = (e.X - x0, e.Y - y0, e.X2 - x0, e.Y2 - y0); if (ay == by) continue; var dir = 1f; if (ay > by) { (ax, ay, bx, by) = (bx, by, ax, ay); dir = -1; } var slope = (bx - ax) / (by - ay); var x = ax;
            for (var y = (int)ay; y < Math.Min(h, (int)MathF.Ceiling(by)); y++)
            {
                var dy = MathF.Min(y + 1, by) - MathF.Max(y, ay); var nx = x + slope * dy; var d = dy * dir; var (p, q) = x < nx ? (x, nx) : (nx, x); x = nx; var row = y * w; int i0 = (int)MathF.Floor(p), i1 = (int)MathF.Ceiling(q);
                if (i1 <= i0 + 1) { var mid = (p + q) / 2 - i0; sum[row + i0] += d * (1 - mid); sum[row + i0 + 1] += d * mid; continue; }
                var k = 1 / (q - p); var f0 = 1 - (p - i0); var a0 = 0.5f * k * f0 * f0; var f1 = q - i1 + 1; var am = 0.5f * k * f1 * f1; sum[row + i0] += d * a0;
                if (i1 == i0 + 2) sum[row + i0 + 1] += d * (1 - a0 - am); else { var a1 = k * (1.5f - (p - i0)); sum[row + i0 + 1] += d * (a1 - a0); for (var i = i0 + 2; i < i1 - 1; i++) sum[row + i] += d * k; sum[row + i1 - 1] += d * (1 - (a1 + (i1 - i0 - 3) * k) - am); }
                sum[row + i1] += d * am;
            }
        }
        var cover = new byte[w * h]; for (var y = 0; y < h; y++) { var a = 0f; for (var i = 0; i < w; i++) { a += sum[y * w + i]; cover[y * w + i] = (byte)(MathF.Min(MathF.Abs(a), 1) * 255 + 0.5f); } } return new Picture(w, h, x0, y0, cover);
    }
}
