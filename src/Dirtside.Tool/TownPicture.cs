using System.IO.Compression;
using Dirtside.Sim;
using Dirtside.Sim.Factory;

namespace Dirtside.Tool;

/// <summary>The factory map from straight above, as a PNG: for judging layouts, not for looking good.</summary>
public sealed class TownPicture(int w, int h)
{
    public readonly int W = w, H = h; private readonly byte[] _p = new byte[w * h * 3];

    public static void Save(FactorySim sim, string path, double cx, double cz, double wide, int px = 1800, int py = 1200, bool labels = true)
    {
        var t = new TownPicture(px, py); t.Draw(sim, cx, cz, px / wide, labels); t.Write(path);
    }

    private static int Hash(string s) { var h = 17; foreach (var c in s) h = h * 31 + c; return h & 0x7fffffff; }
    private static (byte, byte, byte) ItemColour(string n) => n switch
    {
        "Iron ore" => (120, 150, 175), "Iron" or "Iron slab" => (205, 215, 225), "Coal" => (25, 25, 28), "Copper ore" => (200, 110, 60), "Copper" or "Copper slab" => (240, 140, 80), "Stone" or "Limestone" => (160, 155, 140), "Timber" => (70, 110, 45), "Boards" => (200, 160, 95), "Brick" => (185, 75, 55),
        "Grain" => (225, 200, 80), "Flax" => (130, 150, 220), "Linen" => (235, 230, 215), "Water" => (70, 130, 220), "Bread" => (215, 165, 90), "Cog" => (150, 160, 150), "Slag" => (85, 75, 75), "Sand" => (225, 205, 150), "Charcoal" => (60, 45, 45), "Powder" => (90, 90, 110), "Barrow earth" => (120, 85, 60),
        "Sap" => (240, 190, 70), "Shell" => (225, 205, 175), "Barrow salt" => (240, 240, 250), "Steel" => (120, 190, 230), "Nitre" => (200, 230, 200), "Lime" => (245, 245, 235), "Rope" => (170, 140, 90), _ => ((byte)(90 + Hash(n) % 140), (byte)(90 + Hash(n) / 7 % 140), (byte)(90 + Hash(n) / 53 % 140)),
    };

    private void Draw(FactorySim sim, double cx, double cz, double s, bool labels)
    {
        var m = sim.Map; double X(double wx) => (wx - cx) * s + W / 2.0; double Z(double wz) => (wz - cz) * s + H / 2.0; var tile = Map.Tile * s;
        for (var j = 0; j < H; j++) for (var i = 0; i < W; i++)
        {
            double wx = (i - W / 2.0) / s + cx, wz = (j - H / 2.0) / s + cz; if (Math.Abs(wx) >= m.HalfSize || Math.Abs(wz) >= m.HalfSize) continue; var t = m.At(m.Tx(wx), m.Tx(wz)); var n = (Hash("" + m.Tx(wx) * 7 + m.Tx(wz)) % 7) - 3; (byte, byte, byte) c = ((byte)(104 + n), (byte)(98 + n), (byte)(78 + n));
            if (m.Water[t]) c = (58, 92, 120); else if (m.Ore[t] != 0) { var o = ItemColour(sim.Items[m.Ore[t]]); var f = Math.Min(0.75, 0.35 + m.OreLeft[t] / 900.0); c = ((byte)(c.Item1 * (1 - f) + o.Item1 * f), (byte)(c.Item2 * (1 - f) + o.Item2 * f), (byte)(c.Item3 * (1 - f) + o.Item3 * f)); }
            Set(i, j, c);
        }
        if (sim.Rules.Works is { } w)
        {
            var things = w.Things;
            foreach (var pass in new[] { 0, 1, 2, 3 }) for (var id = 0; id < things.Length; id++)
            {
                ref var t = ref things[id]; if (t.Gone) continue; var b = w.Of(id); var layer = b.Does == Does.Pipe ? 0 : b.Does is Does.Belt or Does.BridgeIn or Does.BridgeOut or Does.Splitter ? 1 : b.Does is Does.Arm or Does.Post ? 3 : 2; if (layer != pass) continue;
                double x0 = X(m.Wx(t.X)), z0 = Z(m.Wx(t.Z)), x1 = X(m.Wx(t.X + t.W)), z1 = Z(m.Wx(t.Z + t.H)); if (x1 < 0 || z1 < 0 || x0 > W || z0 > H) continue;
                if (!t.Live) { Frame(x0, z0, x1, z1, (250, 250, 120)); continue; }
                int dx = t.Dir == 0 ? 1 : t.Dir == 2 ? -1 : 0, dz = t.Dir == 1 ? 1 : t.Dir == 3 ? -1 : 0; double mx = (x0 + x1) / 2, mz = (z0 + z1) / 2;
                switch (b.Does)
                {
                    case Does.Pipe: Fill(mx - tile * .18, mz - tile * .18, mx + tile * .18, mz + tile * .18, (70, 120, 200)); foreach (var (ax, az) in new[] { (1, 0), (0, 1) }) { var o = m.PipeAt[m.At(t.X + ax, t.Z + az)]; if (o > 0) Fill(mx - tile * .1, mz - tile * .1, mx + tile * (.1 + ax), mz + tile * (.1 + az), (70, 120, 200)); } break;
                    case Does.Belt: Fill(x0, z0, x1, z1, (62, 62, 66)); Line(mx - dx * tile * .25 - dz * tile * .2, mz - dz * tile * .25 - dx * tile * .2, mx + dx * tile * .15, mz + dz * tile * .15, (120, 120, 90)); Line(mx - dx * tile * .25 + dz * tile * .2, mz - dz * tile * .25 + dx * tile * .2, mx + dx * tile * .15, mz + dz * tile * .15, (120, 120, 90)); break;
                    case Does.Splitter: Fill(x0, z0, x1, z1, (190, 150, 40)); break;
                    case Does.BridgeIn: if (t.Partner >= 0) { var q = things[t.Partner]; Wide(mx, mz, X(m.Wx(q.X + .5)), Z(m.Wx(q.Z + .5)), tile * .5, (40, 40, 52)); } Fill(x0 + 1, z0 + 1, x1 - 1, z1 - 1, (210, 190, 70)); break;
                    case Does.BridgeOut: Fill(x0 + 1, z0 + 1, x1 - 1, z1 - 1, (130, 170, 70)); break;
                    case Does.Arm: { var r = b.Reach; Line(mx - dx * tile * r * .8, mz - dz * tile * r * .8, mx + dx * tile * r * .8, mz + dz * tile * r * .8, (235, 200, 60)); Fill(mx + dx * tile * r * .8 - 1, mz + dz * tile * r * .8 - 1, mx + dx * tile * r * .8 + 2, mz + dz * tile * r * .8 + 2, (255, 90, 50)); break; }
                    case Does.Post: Fill(mx - 2, mz - 2, mx + 2, mz + 2, (230, 230, 255)); break;
                    default:
                    {
                        (byte, byte, byte) c = b.Does switch { Does.House => (150, 110, 90), Does.Extractor => (95, 125, 105), Does.Engine => (70, 70, 95), Does.Store => (140, 120, 80), Does.Mess or Does.Study or Does.Armoury or Does.Aid => (120, 130, 160), _ => (110, 110, 118) }; if (b.Name == "field") c = t.Param == w.Cat.Item("Grain") ? ((byte)170, (byte)155, (byte)70) : ((byte)105, (byte)125, (byte)160);
                        Fill(x0, z0, x1, z1, c); Frame(x0, z0, x1, z1, (30, 30, 32)); var view = sim.World.Places.Of(t.Place);
                        if (b.Does is Does.Machine) { var mc = w.Machines[t.Slot]; (byte, byte, byte) lamp = mc.State switch { Doing.Working => (60, 230, 80), Doing.Full => (80, 140, 250), Doing.Starved => (240, 200, 50), _ => (250, 50, 50) }; Fill(x0 + 2, z0 + 2, x0 + 6, z0 + 6, lamp); }
                        if (b.Does is Does.Extractor) { var e = w.Extractors[t.Slot]; (byte, byte, byte) lamp = e.State switch { Doing.Working => (60, 230, 80), Doing.Full => (80, 140, 250), _ => (250, 50, 50) }; Fill(x0 + 2, z0 + 2, x0 + 6, z0 + 6, lamp); }
                        if (b.Does is Does.Store && view.Holds.Any) { var k = ItemColour(sim.Items[view.Holds.Item]); var hh = (z1 - z0 - 4) * view.Full; Fill(x0 + 2, z1 - 2 - hh, x1 - 2, z1 - 2, k); }
                        var name = b.Does == Does.Machine ? w.Cat.Recipes[t.Param].Name.Replace("~", "") : b.Does == Does.Extractor ? sim.Items[t.Param] : b.Name; if (labels && x1 - x0 > 18) Text(x0 + 3, (z0 + z1) / 2 - 2, name.Length > (int)(x1 - x0 - 4) / 4 ? name[..Math.Max(1, (int)(x1 - x0 - 4) / 4)] : name, (255, 255, 255)); break;
                    }
                }
            }
            var ride = new Riding[200000]; var n = w.Riders(cx - W / s / 2, cz - H / s / 2, cx + W / s / 2, cz + H / s / 2, ride); var rs = Math.Max(1, tile * .22); for (var i = 0; i < n; i++) { var r = ride[i]; double x = X(r.X), z = Z(r.Z) - r.Lift * .6; Fill(x - rs / 2, z - rs / 2, x + rs / 2, z + rs / 2, ItemColour(sim.Items[r.Item])); }
        }
        DrawBugs(sim, X, Z, s, labels);
        foreach (ref readonly var b in sim.Bodies)
        {
            double x = X(b.X), z = Z(b.Z); var k = sim.Kinds[b.Kind]; if (x < 0 || z < 0 || x >= W || z >= H) continue; var human = b.Side == Side.Humans; var r = Math.Max(human ? 1.6 : 1.4, k.Radius * s * (human ? 1 : .8));
            (byte, byte, byte) c = b.Look switch { 1 => (80, 30, 25), 2 => (50, 110, 80), 3 => (20, 20, 22), 4 => (150, 150, 145), 5 => (230, 160, 40), 6 => (40, 50, 110), _ => (120, 75, 35) };
            if (human) c = (255, 240, 210); if (human && k.Name == "soldier_rifle") c = (255, 70, 70); if (b.Act == Act.Dead) c = (120, 20, 20);
            if (!human) Disc(x, z, r + 1, (20, 12, 8)); Disc(x, z, r, c); if (!human) Line(x, z, x + Math.Sin(b.Yaw) * r * 1.7, z + Math.Cos(b.Yaw) * r * 1.7, (230, 210, 170)); if (b.Load.Any) Disc(x, z - r, Math.Max(1.2, r * .6), ItemColour(sim.Items[b.Load.Item]));
        }
    }

    private void DrawBugs(FactorySim sim, Func<double, double> X, Func<double, double> Z, double s, bool labels)
    {
        for (var pass = 0; pass < 3; pass++) foreach (ref readonly var p in sim.Places)
        {
            if (p.Side != Side.Bugs) continue; var k = sim.Kinds[p.Kind]; double x = X(p.X), z = Z(p.Z), r = k.Radius * s; var small = k.Name is "bug_trail" ? 0 : k.Name.StartsWith("bug_", StringComparison.Ordinal) ? 2 : 1; if (small != pass) continue;
            if (small == 0) { var f = p.Full; Disc(x, z, r * (.6 + .9 * f), ((byte)(96 - 30 * f), (byte)(86 - 34 * f), (byte)(64 - 30 * f))); continue; }
            if (small == 2) { if (k.Name == "bug_pile") { if (p.Full > 0) Disc(x, z, Math.Max(1.5, r * Math.Sqrt(p.Full)), ItemColour(sim.Items[p.Holds.Item])); } else if (k.Name == "bug_mark") Disc(x, z, 1.5, (220, 220, 235)); else { Disc(x, z, Math.Max(2, r), (70, 45, 35)); Disc(x, z, Math.Max(1.4, r * .75), p.Holds.Any ? ItemColour(sim.Items[p.Holds.Item]) : ((byte)235, (byte)215, (byte)170)); } continue; }
            (byte, byte, byte) c = k.Name switch { "seam" => (70, 55, 42), "spring" => (58, 92, 120), "garden" => (170, 180, 120), "hearth" => (130, 60, 40), "muster" => (92, 78, 60), "nursery" => (190, 150, 120), "moulting_hall" => (120, 85, 95), "cistern" => (90, 110, 130), "larder" => (165, 125, 60), "turning_place" => (150, 140, 160), _ => (125, 105, 85) };
            if (p.Built < 1) { Ring(x, z, r, (250, 250, 120)); Disc(x, z, r * p.Built * .9, c); } else { Disc(x, z, r, c); Ring(x, z, r, (30, 22, 16)); if (p.Busy > 0) Disc(x, z - r * .6, 3, (60, 230, 80)); } if (labels) Text(x - k.Name.Length * 2, z - 2, k.Name, (255, 255, 255));
        }
    }

    // ---- pixels ----
    private void Set(int x, int y, (byte R, byte G, byte B) c) { if ((uint)x >= (uint)W || (uint)y >= (uint)H) return; var i = (y * W + x) * 3; _p[i] = c.R; _p[i + 1] = c.G; _p[i + 2] = c.B; }
    private void Fill(double x0, double y0, double x1, double y1, (byte, byte, byte) c) { for (var y = Math.Max(0, (int)Math.Round(y0)); y < Math.Min(H, Math.Max((int)Math.Round(y0) + 1, (int)Math.Round(y1))); y++) for (var x = Math.Max(0, (int)Math.Round(x0)); x < Math.Min(W, Math.Max((int)Math.Round(x0) + 1, (int)Math.Round(x1))); x++) Set(x, y, c); }
    private void Frame(double x0, double y0, double x1, double y1, (byte, byte, byte) c) { Line(x0, y0, x1 - 1, y0, c); Line(x0, y1 - 1, x1 - 1, y1 - 1, c); Line(x0, y0, x0, y1 - 1, c); Line(x1 - 1, y0, x1 - 1, y1 - 1, c); }
    private void Line(double x0, double y0, double x1, double y1, (byte, byte, byte) c) { var n = (int)Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) + 1; for (var i = 0; i <= n; i++) Set((int)Math.Round(x0 + (x1 - x0) * i / n), (int)Math.Round(y0 + (y1 - y0) * i / n), c); }
    private void Wide(double x0, double y0, double x1, double y1, double w, (byte, byte, byte) c) => Fill(Math.Min(x0, x1) - w / 2, Math.Min(y0, y1) - w / 2, Math.Max(x0, x1) + w / 2, Math.Max(y0, y1) + w / 2, c);
    private void Disc(double x, double y, double r, (byte, byte, byte) c) { for (var j = (int)(y - r); j <= y + r; j++) for (var i = (int)(x - r); i <= x + r; i++) if ((i - x) * (i - x) + (j - y) * (j - y) <= r * r) Set(i, j, c); }
    private void Ring(double x, double y, double r, (byte, byte, byte) c) { var n = (int)(r * 7) + 8; for (var i = 0; i < n; i++) Set((int)(x + Math.Cos(i * 6.2832 / n) * r), (int)(y + Math.Sin(i * 6.2832 / n) * r), c); }
    private const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
    private static readonly int[] Font = [0b010101111101101, 0b110101110101110, 0b011100100100011, 0b110101101101110, 0b111100110100111, 0b111100110100100, 0b011100101101011, 0b101101111101101, 0b111010010010111, 0b001001001101010, 0b101101110101101, 0b100100100100111, 0b101111111101101, 0b110101101101101, 0b010101101101010, 0b110101110100100, 0b010101101111011, 0b110101110101101, 0b011100010001110, 0b111010010010010, 0b101101101101111, 0b101101101101010, 0b101101111111101, 0b101101010101101, 0b101101010010010, 0b111001010100111,
        0b111101101101111, 0b010110010010111, 0b111001111100111, 0b111001111001111, 0b101101111001001, 0b111100111001111, 0b111100111101111, 0b111001001001001, 0b111101111101111, 0b111101111001111];
    public void Text(double x, double y, string s, (byte, byte, byte) c)
    {
        var px = (int)x; foreach (var ch in s.ToUpperInvariant()) { var g = Letters.IndexOf(ch); if (g >= 0) for (var b = 0; b < 15; b++) if ((Font[g] >> (14 - b) & 1) != 0) { Set(px + b % 3 + 1, (int)y + b / 3 + 1, (0, 0, 0)); Set(px + b % 3, (int)y + b / 3, c); } px += 4; }
    }
    public void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!); using var f = File.Create(path); f.Write([137, 80, 78, 71, 13, 10, 26, 10]); var head = new byte[13]; Big(head, 0, W); Big(head, 4, H); head[8] = 8; head[9] = 2; Chunk(f, "IHDR", head);
        using var ms = new MemoryStream(); using (var z = new ZLibStream(ms, CompressionLevel.Fastest, true)) for (var y = 0; y < H; y++) { z.WriteByte(0); z.Write(_p, y * W * 3, W * 3); }
        Chunk(f, "IDAT", ms.ToArray()); Chunk(f, "IEND", []);
        static void Big(byte[] b, int at, int v) { b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v; }
        static void Chunk(Stream f, string type, byte[] data)
        {
            var b = new byte[data.Length + 12]; Big(b, 0, data.Length); for (var i = 0; i < 4; i++) b[4 + i] = (byte)type[i]; data.CopyTo(b, 8); var crc = 0xffffffffu; for (var i = 4; i < data.Length + 8; i++) { crc ^= b[i]; for (var k = 0; k < 8; k++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xedb88320u : crc >> 1; } Big(b, data.Length + 8, (int)~crc); f.Write(b);
        }
    }
}
