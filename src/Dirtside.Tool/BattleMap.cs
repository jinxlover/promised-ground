using System.Buffers.Binary;
using System.IO.Compression;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tool;

/// <summary>The battle from above: shaded ground, bodies by kind, rounds and bursts of the last second, and what each group is about.</summary>
internal sealed class BattleMap(BattleSim sim, float fx, float fz, float width)
{
    private const int W = 1500, H = 1150; private readonly byte[] _p = new byte[W * H * 3]; private readonly float _scale = W / width; private readonly List<(long T, float X, float Z, float X2, float Z2, float Size)> _marks = []; private readonly GroupView[] _groups = new GroupView[400];

    public void Tick()
    {
        foreach (var h in sim.Happenings) if (h.Kind == HappeningKind.Shot && h.Size < 50 && h.From.X * h.From.X + h.From.Z * h.From.Z > 0.1) _marks.Add((sim.Tick, (float)h.X, (float)h.Z, (float)h.X + h.From.X * 45, (float)h.Z + h.From.Z * 45, 0)); else if (h.Kind == HappeningKind.Blast) _marks.Add((sim.Tick, (float)h.X, (float)h.Z, 0, 0, h.Size)); else if (h.Kind == HappeningKind.Spray && h.Body < 0) _marks.Add((sim.Tick, (float)h.X, (float)h.Z, 0, 0, -1));
        _marks.RemoveAll(m => sim.Tick - m.T > (m.Size == 0 ? 5 : 40));
    }

    public string Plans() { var n = sim.CopyGroups(_groups); return string.Join(" ", _groups.Take(n).Where(g => g.Able > 0 && g.Doing != "Guns").GroupBy(g => g.Doing).Select(g => $"{g.Key}:{g.Count()}")); }

    public void Save(string path)
    {
        for (var y = 0; y < H; y++) for (var x = 0; x < W; x++)
        {
            float wx = (x - W / 2) / _scale + fx, wz = (y - H / 2) / _scale + fz; if (Math.Abs(wx) > sim.HalfSize - 1 || Math.Abs(wz) > sim.HalfSize - 1) { Dot(x, y, 20, 20, 20); continue; } var h = sim.Ground(wx, wz); var e = sim.Ground(wx + 0.7f, wz + 0.7f); var light = Math.Clamp(0.62f + (h - e) * 0.5f, 0.2f, 1.15f); var tall = Math.Clamp(h * 9 + 112, 60, 160) * light; var seen = sim.SeenFrom(wx, wz); Dot(x, y, tall * (seen == 0 ? 0.75f : 1), tall, tall * (seen == 0 ? 1.25f : seen < 4 ? 0.95f : 0.72f));
        }
        foreach (var m in _marks) if (m.Size == 0) Line(m.X, m.Z, m.X2, m.Z2, 255, 225, 120, 0.35f); else if (m.Size < 0) Disc(m.X, m.Z, 2.6f, 120, 220, 60, 0.35f); else Disc(m.X, m.Z, MathF.Cbrt(m.Size) * 2.3f, 255, 150, 40, 0.55f);
        foreach (var dead in (bool[])[true, false]) foreach (ref readonly var b in sim.Bodies)
        {
            if (b.Act == Act.Dead != dead) continue; var r = MathF.Max(sim.Kinds[b.Kind].Radius, 0.5f); if (dead) { if (b.Side == Side.Bugs) Disc((float)b.X, (float)b.Z, r * 0.8f, 62, 22, 40, 0.8f); else Disc((float)b.X, (float)b.Z, 0.8f, 150, 0, 0, 1); continue; }
            var (cr, cg, cb) = b.Kind switch { 0 => (35, 18, 12), 1 => (120, 30, 20), 2 => (170, 40, 150), 5 => (0, 190, 160), 6 => (150, 200, 30), 7 => (210, 190, 160), _ => b.Act == Act.Wounded ? (255, 120, 160) : b.Act == Act.Crawl ? (255, 120, 160) : b.Kind == 4 ? (40, 90, 255) : (110, 190, 255) }; Disc((float)b.X, (float)b.Z, r, cr, cg, cb, 1); if (b.Kind is 1 or 2) Line((float)b.X, (float)b.Z, (float)b.X + MathF.Sin(b.Yaw) * r * 1.5f, (float)b.Z + MathF.Cos(b.Yaw) * r * 1.5f, 255, 220, 200, 1);
        }
        foreach (var p in sim.Places) Disc((float)p.X, (float)p.Z, 1.2f, 250, 250, 250, 0.9f); var n = sim.CopyGroups(_groups);
        for (var k = 0; k < n; k++) { var g = _groups[k]; if (g.Able == 0 || g.Doing == "Guns") continue; var bug = g.Side == Side.Bugs; if (g.Doing is "Attack" or "Counter" or "Reinforce" or "FallBack" or "Mass" or "Probe") Line(g.X, g.Z, g.ToX, g.ToZ, bug ? 255 : 80, bug ? 60 : 160, bug ? 40 : 255, 0.5f); if (bug || g.Doing != "Hold") Text((int)((g.X - fx) * _scale) + W / 2 - 18, (int)((g.Z - fz) * _scale) + H / 2, $"{g.Number} {g.Doing} {g.Able}", bug ? (byte)255 : (byte)190, 255, bug ? (byte)190 : (byte)255); }
        Text(8, 8, $"{sim.Tick / 20} S  MEN {sim.Tally.Men}+{sim.Tally.Down}  BUGS {sim.Tally.Bugs}", 255, 255, 255); Write(path);
    }

    private void Dot(int x, int y, float r, float g, float b, float a = 1) { if ((uint)x >= W || (uint)y >= H) return; var i = (y * W + x) * 3; _p[i] = (byte)(_p[i] + (Math.Clamp(r, 0, 255) - _p[i]) * a); _p[i + 1] = (byte)(_p[i + 1] + (Math.Clamp(g, 0, 255) - _p[i + 1]) * a); _p[i + 2] = (byte)(_p[i + 2] + (Math.Clamp(b, 0, 255) - _p[i + 2]) * a); }
    private void Disc(float x, float z, float r, int cr, int cg, int cb, float a) { float px = (x - fx) * _scale + W / 2, py = (z - fz) * _scale + H / 2, pr = MathF.Max(1.1f, r * _scale); for (var y = (int)(py - pr); y <= py + pr; y++) for (var q = (int)(px - pr); q <= px + pr; q++) if ((q - px) * (q - px) + (y - py) * (y - py) <= pr * pr) Dot(q, y, cr, cg, cb, a); }
    private void Line(float x, float z, float x2, float z2, int r, int g, int b, float a) { float ax = (x - fx) * _scale + W / 2, ay = (z - fz) * _scale + H / 2, bx = (x2 - fx) * _scale + W / 2, by = (z2 - fz) * _scale + H / 2; var n = (int)MathF.Max(1, MathF.Max(MathF.Abs(bx - ax), MathF.Abs(by - ay))); for (var i = 0; i <= n; i++) Dot((int)(ax + (bx - ax) * i / n), (int)(ay + (by - ay) * i / n), r, g, b, a); }

    // Letters three by five, as bits, A to Z then 0 to 9.
    private static readonly int[] Font = [0x2BED, 0x6BAE, 0x3923, 0x6B6E, 0x79A7, 0x79A4, 0x396B, 0x5BED, 0x7497, 0x126A, 0x5BAD, 0x4927, 0x5FED, 0x6B6D, 0x2B6A, 0x6BA4, 0x2B73, 0x6BAD, 0x388E, 0x7492, 0x5B6F, 0x5B6A, 0x5BFD, 0x5AAD, 0x5A92, 0x72A7, 0x7B6F, 0x2C97, 0x73E7, 0x73CF, 0x5BC9, 0x79CF, 0x79EF, 0x7292, 0x7BEF, 0x7BCF];
    private void Text(int x, int y, string s, byte r, byte g, byte b)
    {
        foreach (var ch in s.ToUpperInvariant()) { var k = ch is >= 'A' and <= 'Z' ? ch - 'A' : ch is >= '0' and <= '9' ? ch - '0' + 26 : -1; if (k >= 0) for (var v = 0; v < 5; v++) for (var u = 0; u < 3; u++) if ((Font[k] >> (14 - v * 3 - u) & 1) != 0) for (var q = 0; q < 4; q++) Dot(x + u * 2 + (q & 1), y + v * 2 + (q >> 1), r, g, b); else for (var q = 0; q < 4; q++) Dot(x + u * 2 + (q & 1), y + v * 2 + (q >> 1), 0, 0, 0, 0.35f); x += 8; }
    }

    private void Write(string path) => Png(path, W, H, _p);
    /// <summary>Three bytes a pixel.</summary>
    internal static void Png(string path, int w, int h, byte[] rgb)
    {
        using var f = File.Create(path); f.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]); Span<byte> head = stackalloc byte[13]; BinaryPrimitives.WriteInt32BigEndian(head, w); BinaryPrimitives.WriteInt32BigEndian(head[4..], h); head[8] = 8; head[9] = 2; Chunk(f, "IHDR"u8, head);
        using var m = new MemoryStream(); using (var z = new ZLibStream(m, CompressionLevel.Fastest, true)) for (var y = 0; y < h; y++) { z.WriteByte(0); z.Write(rgb, y * w * 3, w * 3); } Chunk(f, "IDAT"u8, m.ToArray()); Chunk(f, "IEND"u8, []);
        static void Chunk(Stream f, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data) { Span<byte> n = stackalloc byte[4]; BinaryPrimitives.WriteInt32BigEndian(n, data.Length); f.Write(n); f.Write(type); f.Write(data); var crc = 0xFFFFFFFFu; Add(type, ref crc); Add(data, ref crc); BinaryPrimitives.WriteUInt32BigEndian(n, ~crc); f.Write(n); }
        static void Add(ReadOnlySpan<byte> d, ref uint crc) { foreach (var b in d) { crc ^= b; for (var k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1; } }
    }
}
