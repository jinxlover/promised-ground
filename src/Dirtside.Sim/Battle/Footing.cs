using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>
/// The ground as the battle uses it: heights on a 1 m grid (craters and banks included) that walking, rounds, blasts and eyes all share; the trench
/// as a net of points; and for up to 128 lookouts (a battle: 64) which 4 m squares each can see. A battle has it all in one piece; a war, on a planet, in pages (Footing.Pages.cs).
/// </summary>
internal sealed partial class Footing : Save.ILoaded
{
    public const int Nowhere = 0xFFFF; public const float NodeStep = 1.5f; private const int Fine = 2;
    public readonly int N; public readonly float Half; private readonly int _n2; private readonly float[] _base, _walk, _top, _delta; private readonly BattleField _f; private readonly bool _war;
    private readonly bool[] _solid;
    // Trench net.
    public readonly Vector2[] Node; public readonly byte[] Line; public readonly int[] Links; private readonly ushort[] _hop, _far; public readonly ushort[] NodeAt; public readonly int Nodes;
    // 4 m squares.
    public const float Cell = 4; public readonly int C; public readonly ulong[] SeenBy; public readonly byte[] Rough; public Vector3[] Lookout = []; private int _refresh;

    public Footing(BattleField f)
    {
        _f = f; Half = f.HalfSize; N = (int)(2 * Half) + 1; C = (int)MathF.Ceiling(2 * Half / Cell); _war = f.Planet is not null; if (_war) { _base = _walk = _top = _delta = []; _solid = []; Node = []; Line = []; Links = []; _hop = _far = NodeAt = []; SeenBy = []; Rough = []; BeginPages(1500); return; }
        _base = new float[N * N]; _walk = new float[N * N]; _top = new float[N * N]; _solid = new bool[N * N]; _n2 = (int)(2 * Half) * Fine + 1; _delta = f.Land is null ? new float[_n2 * _n2] : [];
        Parallel.For(0, N, z => { for (var x = 0; x < N; x++) _base[z * N + x] = f.Surface(x - Half, z - Half); }); _base.CopyTo(_walk, 0); _base.CopyTo(_top, 0);
        foreach (var block in f.Blocks)
        {
            if (block.Stops) Fill(block);
        }
        if (f.Blocks.Any(b => b.Stops)) _corners = FindCorners(Everywhere(), true);
        // The trench net.
        var p = new List<Vector2>(); var line = new List<byte>(); var link = new List<int[]>(); var t = 0;
        foreach (var path in f.Trenches)
        {
            var first = p.Count; var walked = 0f; var want = 0f;
            for (var i = 0; i + 1 < path.Count; i++)
            {
                var len = Vector2.Distance(path[i], path[i + 1]);
                while (want <= walked + len && len > 0)
                {
                    var q = Vector2.Lerp(path[i], path[i + 1], (want - walked) / len); want += NodeStep; if (MathF.Abs(q.X) > Half - 3 || MathF.Abs(q.Y) > Half - 3) continue;
                    p.Add(q); line.Add((byte)t); link.Add([-1, -1, -1, -1]); var k = p.Count - 1; if (k > first && Vector2.Distance(p[k - 1], q) < NodeStep * 2) { Join(link, k - 1, k); }
                }
                walked += len;
            }
            if (p.Count > first && t > 0) foreach (var end in (ReadOnlySpan<int>)[first, p.Count - 1])
            {
                var best = -1; var bd = 4.5f; for (var i = 0; i < first; i++) { var dd = Vector2.Distance(p[i], p[end]); if (dd < bd) { bd = dd; best = i; } }
                if (best >= 0) Join(link, best, end);
            }
            t++;
        }
        Node = p.ToArray(); Line = line.ToArray(); Nodes = Node.Length; Links = new int[Nodes * 4]; for (var i = 0; i < Nodes; i++) for (var k = 0; k < 4; k++) Links[i * 4 + k] = link[i][k];
        _hop = new ushort[Nodes * Nodes]; _far = new ushort[Nodes * Nodes]; Array.Fill(_hop, (ushort)Nowhere); Array.Fill(_far, (ushort)Nowhere);
        Parallel.For(0, Nodes, g =>
        {
            // From every point, the next step towards g.
            var queue = new int[Nodes]; int head = 0, tail = 0; queue[tail++] = g; _far[g * Nodes + g] = 0; _hop[g * Nodes + g] = (ushort)g;
            while (head < tail) { var a = queue[head++]; for (var k = 0; k < 4; k++) { var b = Links[a * 4 + k]; if (b < 0 || _far[g * Nodes + b] != Nowhere) continue; _far[g * Nodes + b] = (ushort)(_far[g * Nodes + a] + 1); _hop[g * Nodes + b] = (ushort)a; queue[tail++] = b; } }
        });
        NodeAt = new ushort[N * N]; Array.Fill(NodeAt, (ushort)Nowhere); var near = new float[N * N]; Array.Fill(near, 2.2f);
        for (var i = 0; i < Nodes; i++) for (var dz = -3; dz <= 3; dz++) for (var dx = -3; dx <= 3; dx++)
        {
            int x = (int)MathF.Round(Node[i].X + Half) + dx, z = (int)MathF.Round(Node[i].Y + Half) + dz; if ((uint)x >= N || (uint)z >= N) continue;
            var dd = Vector2.Distance(Node[i], new Vector2(x - Half, z - Half)); if (dd < near[z * N + x]) { near[z * N + x] = dd; NodeAt[z * N + x] = (ushort)i; }
        }
        SeenBy = new ulong[C * C]; Rough = new byte[C * C]; for (var i = 0; i < C * C; i++) Roughen(i);
        if (f.Land is { } land) { _rise0 = new float[N * N]; Parallel.For(0, N, z => { for (var x = 0; x < N; x++) { land.Look(x - Half, z - Half, out var rise, out _); _rise0[z * N + x] = rise; } }); }
    }

    /// <summary>One number for the ground as it is now.</summary>
    public ulong Hash() { if (_war) return _sum; var h = 1UL; foreach (var v in _walk) h = (h ^ BitConverter.SingleToUInt32Bits(v)) * 0x100000001B3; return h; }

    // With a shared Earth: how much it had risen where no shell has fallen yet (parapets), which riflemen look over rather than into.
    private float[]? _rise0;

    /// <summary>Takes heights again from the shared Earth round a change. The rules leave the trench's parapet out: men stand on a step behind it.</summary>
    private void Resample(float x, float z, float reach)
    {
        _sum = Dice.Mix(_sum ^ BitConverter.SingleToUInt32Bits(x) ^ (ulong)BitConverter.SingleToUInt32Bits(z) << 32); if (_war) { ResamplePages(x, z, reach); return; } var e = _f.Land!; int x0 = Math.Max(0, (int)(x - reach + Half)), x1 = Math.Min(N - 1, (int)(x + reach + Half) + 1), z0 = Math.Max(0, (int)(z - reach + Half)), z1 = Math.Min(N - 1, (int)(z + reach + Half) + 1);
        for (var iz = z0; iz <= z1; iz++) for (var ix = x0; ix <= x1; ix++)
        {
            var i = iz * N + ix; var raised = _top[i] - _walk[i]; e.Look(ix - Half, iz - Half, out var rise, out _); _walk[i] = _base[i] + rise - _rise0![i]; _top[i] = _walk[i] + raised;
        }
        Roughen(x, z, reach);
    }

    private static void Join(List<int[]> l, int a, int b) { Add(l[a], b); Add(l[b], a); static void Add(int[] k, int v) { for (var i = 0; i < 4; i++) { if (k[i] == v) return; if (k[i] < 0) { k[i] = v; return; } } } }

    public int At(float x, float z) => Math.Clamp((int)(z + Half + 0.5f), 0, N - 1) * N + Math.Clamp((int)(x + Half + 0.5f), 0, N - 1);
    public int CellAt(float x, float z) => Math.Clamp((int)((z + Half) / Cell), 0, C - 1) * C + Math.Clamp((int)((x + Half) / Cell), 0, C - 1);
    public Vector2 CellMiddle(int c) => new((c % C + 0.5f) * Cell - Half, (c / C + 0.5f) * Cell - Half);

    /// <summary>Walking height without trenches, smooth.</summary>
    public float Walk(float x, float z)
    {
        if (_war) return WalkFar(x, z);
        x = Math.Clamp(x + Half, 0, N - 1.001f); z = Math.Clamp(z + Half, 0, N - 1.001f); int ix = (int)x, iz = (int)z; float u = x - ix, v = z - iz; var i = iz * N + ix;
        var a = _walk[i] + (_walk[i + 1] - _walk[i]) * u; var b = _walk[i + N] + (_walk[i + N + 1] - _walk[i + N]) * u; return a + (b - a) * v;
    }

    /// <summary>The ground for the picture: trenches, craters, banks.</summary>
    public float Drawn(float x, float z) => _f.Land is { } e ? e.Height(x, z) : (_f.Drawn is { } d ? d(x, z) : _f.Surface(x, z) - Cut(x, z)) + Change(x, z);

    /// <summary>How deep the trench is cut here (0 outside it).</summary>
    public float Cut(float x, float z)
    {
        if (_f.Land is { } e) return e.Roofed(x, z) - e.Height(x, z);
        var d = TrenchDistance(x, z, out _); const float batter = 0.24f; return d >= _f.TrenchHalf + batter ? 0 : _f.TrenchDepth * (1 - Math.Clamp((d - _f.TrenchHalf) / batter, 0, 1));
    }

    public float TrenchDistance(float x, float z, out int node)
    {
        node = NodeOn(x, z); if (node == Nowhere) return 99; var p = new Vector2(x, z); var best = Vector2.Distance(p, Node[node]);
        for (var k = 0; k < 4; k++)
        {
            var o = Links[node * 4 + k]; if (o < 0) continue; var ab = Node[o] - Node[node]; var t = Math.Clamp(Vector2.Dot(p - Node[node], ab) / ab.LengthSquared(), 0, 1); best = MathF.Min(best, Vector2.Distance(p, Node[node] + ab * t));
        }
        return best;
    }

    private float Change(float x, float z)
    {
        x = Math.Clamp((x + Half) * Fine, 0, _n2 - 1.001f); z = Math.Clamp((z + Half) * Fine, 0, _n2 - 1.001f); int ix = (int)x, iz = (int)z; float u = x - ix, v = z - iz; var i = iz * _n2 + ix;
        var a = _delta[i] + (_delta[i + 1] - _delta[i]) * u; var b = _delta[i + _n2] + (_delta[i + _n2 + 1] - _delta[i + _n2]) * u; return a + (b - a) * v;
    }

    public int StepTo(int from, int to) => _hop[to * Nodes + from];
    /// <summary>Metres along the trench, or a very large number if the two aren't joined.</summary>
    public float PathLength(int a, int b) => _far[b * Nodes + a] == Nowhere ? 1e6f : _far[b * Nodes + a] * NodeStep;

    /// <summary>Digs a shell hole: a bowl 0.3 r deep with a raised rim. Holes deepen each other, to a limit.</summary>
    /// <remarks>Build 5: blood or juice lying in the new hole is thrown to its rim and runs back in (Liquid.Crater).</remarks>
    public void Crater(float x, float z, float r, float age = 0) { if (_f.Land is { } e) { e.Crater(x, z, r, age); Resample(x, z, r * 3.2f + Earth.SlumpMargin + 0.5f); Lowered(x, z); e.Liquid.Crater(x, z, r, r * 3.2f + Earth.SlumpMargin + 0.5f); } else Stamp(x, z, r * 1.7f, r, 0); }

    /// <summary>The shared Earth, or null in the old battle.</summary>
    public Earth? Earth => _f.Land;

    /// <summary>Once a tick (and before a crater): slumps that had to wait are done, and the heights round each are taken again. One thread.</summary>
    public void Settle()
    {
        if (_f.Land is not { } e) return; e.Settle(); while (e.TakeSettled(out var x, out var z, out var reach)) { Resample(x, z, reach + 0.5f); Lowered(x, z); e.Liquid.Reground(x, z, reach + 0.5f); Settled?.Invoke(x, z, reach); }
    }

    /// <summary>v0.3 (online): told of each slump that waited and is done now (x, z, reach), so the far player's ground does it too (BattleSim's ground record). Null: nobody listens.</summary>
    [Save.Made("set by the battle when the war goes online")] internal Action<float, float, float>? Settled;

    /// <summary>Where the ground was dug or slid since the long ways last asked (<see cref="TakeLowered"/>), so they can cost lowered ground again.</summary>
    private readonly Vector2[] _lowered = new Vector2[256]; private int _loweredN;
    private void Lowered(float x, float z) { if (_war && _loweredN < _lowered.Length) _lowered[_loweredN++] = new Vector2(x, z); }
    /// <summary>The places noted since the last call, at most into.Length; the rest are dropped. Returns how many. One thread.</summary>
    public int TakeLowered(Span<Vector2> into) { var n = Math.Min(_loweredN, into.Length); _lowered.AsSpan(0, n).CopyTo(into); _loweredN = 0; return n; }

    /// <summary>In a war: true where a trench line (or a foxhole) has been dug, on its floor, whether flooded or not. The builders' IsDug may ask this one.</summary>
    public bool Dug(float x, float z) => _war && Mark(x, z) < Earth.FloorHalf + 0.25f;

    /// <summary>In a war: how far x, z is from the middle of a dug line: a cut trench (Earth's trench mark) or a foxhole being dug whose scoop is deep enough to be cover
    /// (v0.1.8 round 2 fix, <see cref="Scoop"/>). Earth.NoTrench where neither is near. Any thread.</summary>
    private float Mark(float x, float z) => MathF.Min(_f.Land is { } e && e.Look(x, z, out _, out var t) ? t : Earth.NoTrench, ScoopDistance(x, z));

    /// <summary>v0.1.8 (round 2 fix): foxholes being dug whose scoop has reached digIn.scoopCover of full depth: their lines, so <see cref="Dug"/>, <see cref="DugIn"/> and
    /// <see cref="Lip"/> find their floor as they find a cut trench's (a scoop has no trench mark). Few at once; the arrays grow only when full, never each tick.</summary>
    private Vector2[] _scoopA = new Vector2[16], _scoopB = new Vector2[16]; private int _scoopN;

    private float ScoopDistance(float x, float z)
    {
        var n = _scoopN; if (n == 0 || _scoopA is not { } sa || _scoopB is not { } sb) return Earth.NoTrench; var p = new Vector2(x, z); var best = Earth.NoTrench;
        for (var i = 0; i < n && i < sa.Length && i < sb.Length; i++)
        {
            var a = sa[i]; var ab = sb[i] - a; var l2 = ab.LengthSquared(); var t = l2 > 1e-6f ? Math.Clamp(Vector2.Dot(p - a, ab) / l2, 0, 1) : 0;
            var d = Vector2.Distance(p, a + ab * t); if (d < best) best = d;
        }
        return best;
    }

    /// <summary>The scoop from a to b counts as dug (cover) or no longer does. One thread.</summary>
    private void ScoopCovers(Vector2 a, Vector2 b, bool cover)
    {
        _scoopA ??= new Vector2[16]; _scoopB ??= new Vector2[16]; var at = -1; for (var i = 0; i < _scoopN; i++) if (_scoopA[i] == a && _scoopB[i] == b) { at = i; break; }
        if (cover)
        {
            if (at >= 0) return; if (_scoopN == _scoopA.Length) { Array.Resize(ref _scoopA, _scoopN * 2); Array.Resize(ref _scoopB, _scoopN * 2); }
            _scoopA[_scoopN] = a; _scoopB[_scoopN] = b; _scoopN++; return;
        }
        if (at < 0) return; _scoopN--; _scoopA[at] = _scoopA[_scoopN]; _scoopB[at] = _scoopB[_scoopN];
    }

    /// <summary>In a war: true where a trench line has been dug (on its floor) and it isn't <see cref="Flooded"/>. The war's trenches have no net of points like the old battle's; who stands here is still protected (BattleSim.Fight.cs).
    /// Build 5: a flooded trench is no cover, so hits, flame and blasts, posts, cover scores and the bugs' choices all treat it as open ground.</summary>
    public bool DugIn(float x, float z) => Dug(x, z) && !Wet(x, z);

    /// <summary>Liquid stands over liquid.flooded metres at x, z (dug or not). v0.1.8 (round 2 review): the floor test is the caller's (<see cref="Dug"/>), so a foxhole's scoop, which has no trench mark, floods too. Any thread.</summary>
    private bool Wet(float x, float z) => _f.Land is { } e && e.Liquid.Any && e.Liquid.Depth(x, z) > e.Liquid.Rules.Flooded;

    /// <summary>v0.1.1 (item 18): how far from a trench's middle its lip and heaped earth reach (Earth's parapet ends there).</summary>
    public const float LipOut = 3.1f;
    /// <summary>In a war: true on a trench's lip: off its floor but within <see cref="LipOut"/> of it, on the edge and the heaped earth. Nobody is posted here (v0.1.1, item 18). Any thread.</summary>
    public bool Lip(float x, float z) { if (!_war) return false; var t = Mark(x, z); return t >= Earth.FloorHalf + 0.25f && t < LipOut; }

    /// <summary>A piece of trench dug along a straight line, in a war (the old battle's trenches are dug when the field is made). Only on the shared Earth; elsewhere nothing.</summary>
    public void Trench(float x0, float z0, float x1, float z1, bool bare = false) { if (_f.Land is not { } e) return; e.Dig(x0, z0, x1, z1, bare); /* v0.3.4 (v034-walls): bare, a wall's ditch */ var reach = MathF.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0)) / 2 + 4; Resample((x0 + x1) / 2, (z0 + z1) / 2, reach); e.Liquid.Reground((x0 + x1) / 2, (z0 + z1) / 2, reach); }

    /// <summary>v0.1.8 (round 2, item 2): a foxhole being dug, deepened by a share <paramref name="by"/> of the trench's depth along a straight line (negative: taken back when
    /// its cut goes in). Only on the shared Earth; elsewhere nothing. Cover: the scoop is now deep enough to count as dug (digIn.scoopCover), its floor found by <see cref="Dug"/>.</summary>
    public void Scoop(float x0, float z0, float x1, float z1, float by, bool cover) { if (_f.Land is not { } e) return; if (_war) ScoopCovers(new Vector2(x0, z0), new Vector2(x1, z1), cover); if (by == 0) return; e.Scoop(x0, z0, x1, z1, by); var reach = MathF.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0)) / 2 + 4; Resample((x0 + x1) / 2, (z0 + z1) / 2, reach); e.Liquid.Reground((x0 + x1) / 2, (z0 + z1) / 2, reach); }

    /// <summary>A pushed-up bank of earth.</summary>
    /// <remarks>Build 5: a bank stands in liquid by its height, so a spoil bank dams it.</remarks>
    public void Mound(float x, float z, float r, float height) { if (_f.Land is { } e) { e.Mound(x, z, r, height); Resample(x, z, r * 1.5f); e.Liquid.Reground(x, z, r * 1.5f + 0.5f); } else Stamp(x, z, r, r, height); }

    /// <summary>v0.1.1 (track bugrules): a bug dig cut into the shared Earth (<see cref="Earth.Spiral"/>). Only in a war's Earth; elsewhere nothing.</summary>
    public void Spiral(float x, float z, float yaw, float r, float depth, float turns, int steps, float under) { if (_f.Land is not { } e) return; e.Spiral(x, z, yaw, r, depth, turns, steps, under); Resample(x, z, r + 1); Lowered(x, z); e.Liquid.Reground(x, z, r + 1); }

    /// <summary>v0.1.1 (track bugrules): earth put back (<see cref="Earth.Fill"/>): a bug hole filled by Engineers. Only in a war's Earth; elsewhere nothing.</summary>
    public void Fill(float x, float z, float r, bool turf = false) { if (_f.Land is not { } e) return; e.Fill(x, z, r, turf); Resample(x, z, r + 2.5f); e.Liquid.Reground(x, z, r + 2.5f); } // v0.3.3 (v033-hill): turf, a Hill bug's ground

    /// <summary>v0.3.10 (v0310-strip): a piece of ground levelled to a plane (<see cref="Earth.Level"/>). Only in a war's Earth; elsewhere nothing.</summary>
    public void Level(float x0, float z0, float x1, float z1, float half, float h0, float h1, float side)
    {
        if (_f.Land is not { } e) return; e.Level(x0, z0, x1, z1, half, h0, h1, side); var reach = MathF.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0)) / 2 + half + side + 1;
        Resample((x0 + x1) / 2, (z0 + z1) / 2, reach); e.Liquid.Reground((x0 + x1) / 2, (z0 + z1) / 2, reach);
    }

    private static float Dig(float d, float s, float r)
    {
        var t = s / r; var bowl = t < 1 ? -0.3f * r * (1 - t * t) * (1 - t * t) : 0; var k = (t - 1.05f) / 0.28f;
        return MathF.Max(d + bowl, MathF.Min(d, -0.34f * r - 0.5f)) + (d < 0.4f ? 0.09f * r * MathF.Exp(-k * k) : 0);
    }
    private static float Heap(float d, float s, float r, float height) { var t = s / r; return t >= 1 ? d : MathF.Max(d, MathF.Min(d + height * (1 - t * t), height)); }

    private void Stamp(float x, float z, float reach, float r, float heap)
    {
        int x0 = Math.Max(0, (int)((x - reach + Half) * Fine)), x1 = Math.Min(_n2 - 1, (int)((x + reach + Half) * Fine) + 1), z0 = Math.Max(0, (int)((z - reach + Half) * Fine)), z1 = Math.Min(_n2 - 1, (int)((z + reach + Half) * Fine) + 1);
        for (var iz = z0; iz <= z1; iz++) for (var ix = x0; ix <= x1; ix++)
        {
            float dx = ix / (float)Fine - Half - x, dz = iz / (float)Fine - Half - z, s = MathF.Sqrt(dx * dx + dz * dz); if (s > reach) continue; ref var d = ref _delta[iz * _n2 + ix]; d = heap > 0 ? Heap(d, s, r, heap) : Dig(d, s, r);
        }
        for (var iz = z0 / Fine; iz <= Math.Min(N - 1, z1 / Fine + 1); iz++) for (var ix = x0 / Fine; ix <= Math.Min(N - 1, x1 / Fine + 1); ix++)
        {
            var i = iz * N + ix; var raised = _top[i] - _walk[i]; _walk[i] = _base[i] + _delta[iz * Fine * _n2 + ix * Fine]; _top[i] = _walk[i] + raised;
        }
        Roughen(x, z, reach);
    }

    private void Roughen(float x, float z, float reach)
    {
        var c = (int)(reach / Cell) + 1; var m = CellAt(x, z); for (var dz = -c; dz <= c; dz++) for (var dx = -c; dx <= c; dx++) { int cx = m % C + dx, cz = m / C + dz; if ((uint)cx < C && (uint)cz < C) Roughen(cz * C + cx); }
    }

    /// <summary>What crossing a 4 m square costs beyond its length, from steepness and things in the way (0..200; 255 shut).</summary>
    private void Roughen(int c)
    {
        int x0 = (int)(c % C * Cell), z0 = (int)(c / C * Cell); float lo = 1e9f, hi = -1e9f; var shut = 0;
        for (var z = z0; z <= Math.Min(N - 1, z0 + 4); z++) for (var x = x0; x <= Math.Min(N - 1, x0 + 4); x++) { var i = z * N + x; lo = MathF.Min(lo, _walk[i]); hi = MathF.Max(hi, _walk[i]); if (_solid[i]) shut++; }
        Rough[c] = shut > 9 ? (byte)255 : (byte)Math.Clamp(MathF.Max(0, hi - lo - 0.5f) * 5 + shut * 8, 0, 200);
    }

    /// <summary>Whether nothing but air lies between two points. The last part of the way is let off, so a body standing on a lip is not hidden by its own feet.</summary>
    public bool Clear(float ax, float ay, float az, float bx, float by, float bz, float letOff = 0.9f)
    {
        float dx = bx - ax, dz = bz - az, len = MathF.Sqrt(dx * dx + dz * dz); if (len < 2) return true;
        var step = 1.4f / len; var dy = by - ay; float end = 1 - letOff / len; if (_war) return ClearFar(ax, ay, az, dx, dy, dz, len, end);
        for (var t = 1.1f / len; t < end; t += step) if (_top[At(ax + dx * t, az + dz * t)] > ay + dy * t) return false;
        return true;
    }

    /// <summary>How far a round flies before it meets the ground or a block.</summary>
    public float Strike(float x, float y, float z, Vector3 dir, float most)
    {
        for (var t = 1.2f; t < most; t += 1.1f) { float px = x + dir.X * t, pz = z + dir.Z * t; if (MathF.Abs(px) >= Half || MathF.Abs(pz) >= Half) return t; if (Top(px, pz) > y + dir.Y * t) return t; }
        return most;
    }

    public float Top(float x, float z) => _war ? TopFar(x, z) : _top[At(x, z)];

    /// <summary>Works out again what one lookout can see (a body 0.9 m high, up to 200 m away).</summary>
    public void Look(int k)
    {
        // Only the squares it can reach, and those it could reach from where it stood the last time.
        var eye = Lookout[k]; if (_lookedFrom is null || _lookedFrom.Length != Lookout.Length) Interlocked.CompareExchange(ref _lookedFrom, new Vector3[Lookout.Length], _lookedFrom); if (_war) { LookFar(k); return; } var bit = 1UL << k; var was = _lookedFrom![k]; _lookedFrom[k] = eye;
        if (was != eye && was != default) { var (a0, a1, b0, b1) = Round(was, 204); for (var z = b0; z <= b1; z++) for (var x = a0; x <= a1; x++) if ((SeenBy[z * C + x] & bit) != 0) Interlocked.And(ref SeenBy[z * C + x], ~bit); }
        var (x0, x1, z0, z1) = Round(eye, 204); for (var cz = z0; cz <= z1; cz++) for (var cx = x0; cx <= x1; cx++)
        {
            var c = cz * C + cx; var m = CellMiddle(c); float dx = m.X - eye.X, dz = m.Y - eye.Z; var sees = dx * dx + dz * dz < 200 * 200 && Clear(eye.X, eye.Y, eye.Z, m.X, _walk[At(m.X, m.Y)] + 0.9f, m.Y, 2.5f);
            if (sees) Interlocked.Or(ref SeenBy[c], bit); else Interlocked.And(ref SeenBy[c], ~bit);
        }
    }

    private Vector3[]? _lookedFrom;
    /// <summary>v0.3.4 (v034-garrison, review 1): for each lookout, the building it looks out from up on its roof (its Slot + 1; 0: none). LookFar looks over that building's own walls,
    /// as a man at its parapet does, so a gun tower or a bunker never hides the ground round its own foot from its own squad. Made once; each lookout writes only its own entry.</summary>
    private int[]? _ownEye;
    /// <summary>The lookout k stands up in the building with this Slot (-1: none). Any thread, for its own lookout, before Look(k).</summary>
    public void EyeIn(int k, int slot)
    {
        var o = _ownEye; if (o is null || o.Length != Lookout.Length) { if (slot < 0 && o is null) return; Interlocked.CompareExchange(ref _ownEye, new int[Lookout.Length], o); o = _ownEye!; }
        if ((uint)k < (uint)o.Length) o[k] = slot < 0 ? 0 : slot + 1;
    }
    private (int, int, int, int) Round(Vector3 p, float r) => (Math.Clamp((int)((p.X - r + Half) / Cell), 0, C - 1), Math.Clamp((int)((p.X + r + Half) / Cell), 0, C - 1), Math.Clamp((int)((p.Z - r + Half) / Cell), 0, C - 1), Math.Clamp((int)((p.Z + r + Half) / Cell), 0, C - 1));

    /// <summary>The next lookout to work out again, since craters change what is seen.</summary>
    public int NextLook() { if (Lookout.Length == 0) return -1; _refresh = (_refresh + 1) % Lookout.Length; return _refresh; }

    /// <summary>Build 5 (C3): a dug place (trench or foxhole floor) standing under war.json liquid.flooded metres of blood or bug juice (Earth/Liquid.cs). Flooded: not cover (<see cref="DugIn"/> is false
    /// there), posts skip it, nobody digs in there. Men leave it by self-care (men W2), so under Hold they stay. The ground's own dug test; the war only.</summary>
    public bool Flooded(float x, float z) => _war && Wet(x, z) && Dug(x, z); // v0.1.8 (round 2 review): Dug, so a scoop deep enough to be cover floods as a trench does
}
