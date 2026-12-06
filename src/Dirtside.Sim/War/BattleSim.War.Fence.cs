using System.Numerics;

namespace Dirtside.Sim.Battle;

// Build 4 sonic fence (item 9's counter; the owner: "At set distances a thumper pole thumps the ground hard, with visible shockwaves and a puff of dust on every thump. Bugs can't tunnel
// under that stretch of fence, but they can tunnel around it."). Owned by the fence track. A line building (war.json "sonic_fence", priced per metre like the other lines), laid on the
// ground: nothing is dug or heaped, it gives no cover, men step past its posts. A thump post stands every fence.poleEvery metres, both ends included (FencePosts in BattleSim.War.Power.cs).
// Posts run on the factory's power (the owner, no coal): each asks fence.kw on the grid whose pole's square holds it (the power step counts that). A post works while its fence stands,
// it has power and it isn't broken; with less power than asked it thumps more slowly. A working post thumps every fence.thumpEvery seconds (a Thump happening: the ring and dust are the
// picture's, the sound the sounds track's). A stretch between two working posts is a band fence.bandHalf metres either side that no tunnel goes under (BandBlocks, which the tunnels
// ask); a post without power, or broken, opens its two stretches: a gap. A closed ring stops tunnels completely: they come up outside it (BattleSim.War.HiveDig.cs routes round the
// ends it knows). The Hive hears a working post within tunnel.heard (HiveDig.cs HearPosts). Enemy blasts hurt the post nearest them; past fence.postHp it breaks, until Engineers
// mend the fence whole. Posts and bands are formed again every half second, after the power step, from the fence buildings; nothing here allocates once the war runs.
public sealed partial class BattleSim
{
    /// <summary>Each tick, from the building step: every half second (just after the power step) the posts and bands are formed again; then working posts beat towards their thump.</summary>
    private void StepFence()
    {
        if (_w is null) return; if (_tick % 10 == 6) FormFence(); Thumps();
    }

    /// <summary>The posts of every fence of ours, and the bands between them, from the buildings as they are now. A post keeps its beat and its hurt (carried over by fence and post);
    /// a fence mended whole forgets its posts' hurt. Its words say how many posts work.</summary>
    private void FormFence()
    {
        var f = _w!.Fence; var fd = _d.Fence; var net = P; Array.Copy(f.Posts, f.Was, f.PostN); var wasN = f.PostN; int j = 0, n = 0, bands = 0; var changed = false;
        foreach (var s in _w.Buildings)
        {
            if (s.Side != Side.Humans || s.Ruin || s.Long <= 0 || KindOf(s).Does != Purpose.Fence) continue;
            var count = FencePosts(s); var mended = s.Stands && !Wants(s); int works = 0, broken = 0;
            for (var k = 0; k < count && n < FenceBook.MostPosts; k++)
            {
                while (j < wasN && (f.Was[j].Slot < s.Slot || f.Was[j].Slot == s.Slot && (f.Was[j].Building != s.Number || f.Was[j].K < k))) j++;
                FencePost p; if (j < wasN && f.Was[j].Building == s.Number && f.Was[j].K == k) p = f.Was[j++]; else p = new FencePost { Beat = k * 0.1f % 1 }; // a new post: they ripple along the line
                var at = FencePost(s, k, count); p.Building = s.Number; p.Slot = s.Slot; p.K = k; p.X = at.X; p.Z = at.Y; p.Up = s.Stands; if (mended) p.Hurt = 0; p.Broken = p.Hurt >= fd.PostHp;
                var g = p.Up ? GridTouching(at.X, at.Y, 0.6f, 0.6f) : -1; p.Share = (uint)g < (uint)net.GridN ? net.Share[g] : 0; // the same square the power step counts its demand on
                var on = p.Up && !p.Broken && p.Share > 0.001f; if (on != p.Works) changed = true; p.Works = on; if (on) works++; else if (p.Broken) broken++;
                if (k > 0 && bands < FenceBook.Most) { ref readonly var a = ref f.Posts[n - 1]; f.Bands[bands++] = new FenceBand { Building = s.Number, AX = a.X, AZ = a.Z, BX = p.X, BZ = p.Z, Working = a.Works && on }; }
                f.Posts[n++] = p;
            }
            if (s.Stands) FenceWords(s, works, count, broken);
        }
        if (n != f.PostN || bands != f.Count) changed = true; f.PostN = n; f.Count = bands; if (changed) f.Version++;
    }

    /// <summary>Working posts beat towards their thump: every fence.thumpEvery seconds at full power, more slowly with less. Each thump is a happening at the post's foot.</summary>
    private void Thumps()
    {
        var f = _w!.Fence; if (f.PostN == 0) return; var every = MathF.Max(0.2f, _d.Fence.ThumpEvery); var ring = MathF.Max(0, _d.Fence.RingReach);
        for (var i = 0; i < f.PostN; i++)
        {
            ref var p = ref f.Posts[i]; if (!p.Works) continue; p.Beat += Dt * MathF.Min(1, p.Share) / every; if (p.Beat < 1) continue; p.Beat -= MathF.Floor(p.Beat);
            _h.Add(new Happening(HappeningKind.Thump, 0, -1, p.Building, (ushort)p.K, p.X, p.Z, 0, default, ring));
        }
    }

    /// <summary>Whether a working fence band lies across the way from (x0, z0) to (x1, z1): it comes within fence.bandHalf of a stretch between two working posts, and nearer than
    /// it began (a head already inside a band, as when a fence goes up over a tunnel, may dig out of it, never deeper in). The tunnels ask it for each step of a head.</summary>
    private bool BandBlocks(float x0, float z0, float x1, float z1)
    {
        if (_w is null) return false; var f = _w.Fence; var half = _d.Fence.BandHalf; if (half <= 0) return false;
        for (var k = 0; k < f.Count; k++)
        {
            ref readonly var b = ref f.Bands[k]; if (!b.Working) continue; var gap = SegmentGap(x0, z0, x1, z1, b.AX, b.AZ, b.BX, b.BZ); if (gap >= half) continue;
            if (gap < SegmentGap(x0, z0, x0, z0, b.AX, b.AZ, b.BX, b.BZ) - 0.01f) return true;
        }
        return false;
    }

    /// <summary>A burst beside a fence hurts the posts near it (the line between them is only a wire on the ground), the nearer the worse, as walls are hurt.</summary>
    private void BlastPosts(Structure s, float x, float z, float damage, float pen, float near, int by, float at)
    {
        var f = _w!.Fence; var d = KindOf(s); var half = MathF.Max(d.HalfWide, d.HalfDeep);
        for (var i = 0; i < f.PostN && !s.Ruin; i++)
        {
            ref readonly var p = ref f.Posts[i]; if (p.Slot != s.Slot || p.Building != s.Number) continue; var e = MathF.Max(0, MathF.Sqrt((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z)) - half);
            if (e < near) HurtWall(s.Slot, damage * (1 - 0.65f * e / near), p.X, p.Z, pen, by, at);
        }
    }

    /// <summary>The fence took this much where (x, z): the post nearest there takes it. Past fence.postHp it breaks (it stops at once; its stretches open at the next forming).</summary>
    private void HurtPost(Structure s, float x, float z, float hurt)
    {
        var f = _w!.Fence; var best = -1; var bd = float.MaxValue;
        for (var i = 0; i < f.PostN; i++) { ref readonly var p = ref f.Posts[i]; if (p.Slot != s.Slot || p.Building != s.Number) continue; var d = (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z); if (d < bd) { bd = d; best = i; } }
        if (best < 0) return; ref var q = ref f.Posts[best]; q.Hurt += MathF.Max(0, hurt); if (q.Broken || q.Hurt < _d.Fence.PostHp) return;
        q.Broken = true; q.Works = false; Tell(NewsKind.Bad, PostBroken, q.X, q.Z);
    }

    private const string PostBroken = "A thump post is broken: the fence has a gap. Engineers mend it", PostsWorking = "Thump posts working: ";
    /// <summary>"Thump posts working: 3 of 9 ...", made once each so the half-second step allocates nothing after the first time.</summary>
    private static readonly string?[] PostWordsMade = new string?[65 * 65 * 2];

    /// <summary>The fence's words: how many posts work, and why the others don't. Only its own, empty or power words are replaced (the power step's words name only its first post).</summary>
    private static void FenceWords(Structure s, int works, int count, int broken)
    {
        var mine = s.Why.StartsWith(PostsWorking, StringComparison.Ordinal); if (s.Why != "" && !PowerWords(s.Why) && !mine) return; if (works >= count) { if (mine) s.Why = ""; return; }
        int w = Math.Clamp(works, 0, 64), c = Math.Clamp(count, 0, 64), k = (w * 65 + c) * 2 + (broken > 0 ? 1 : 0);
        s.Why = PostWordsMade[k] ??= $"{PostsWorking}{w} of {c}. {(broken > 0 ? "Broken posts wait for Engineers" : "Each post needs a pole's square on it")}";
    }

    /// <summary>The posts of our fences for the picture: where, whether each thumps now, the stretch to the next post of its line and the band it holds there (0: none).</summary>
    public int CopyFence(Span<FenceView> into)
    {
        if (_w is null) return 0; var f = _w.Fence; var half = _d.Fence.BandHalf; var n = Math.Min(f.PostN, into.Length);
        for (var i = 0; i < n; i++)
        {
            ref readonly var p = ref f.Posts[i]; var next = i + 1 < f.PostN && f.Posts[i + 1].Building == p.Building ? i + 1 : -1; float tx = next >= 0 ? f.Posts[next].X : p.X, tz = next >= 0 ? f.Posts[next].Z : p.Z;
            into[i] = new FenceView(p.Building, p.X, p.Z, p.Works, p.X, p.Z, tx, tz, next >= 0 && p.Works && f.Posts[next].Works ? half : 0, p.Broken);
        }
        return n;
    }
}
