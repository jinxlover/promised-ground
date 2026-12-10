namespace Dirtside.Sim.Battle;

/// <summary>v0.1.1 (A6.5, opening W1): the Listening Post's red dots. Every hive.json listen.every seconds each standing, finished post of ours hears every bug group within listen.hear
/// metres (one small dot a group, kind 0) and every colony and the Hive within it (a larger dot, kind 1). Nothing is heard without a post. No markers are given for free.
/// One thread (the war's step); the small map copies them (<see cref="ISimView.CopyHeard"/>).</summary>
public sealed partial class BattleSim
{
    private const int MostHeard = 512, MostPosts = 64;
    [Save.Made("heard again every listen.every seconds")] private readonly HeardDot[] _heard = new HeardDot[MostHeard];
    [Save.Made("heard again every listen.every seconds")] private int _heardN, _listenAt;
    [Save.Made("scratch of one listening")] private readonly float[] _postX = new float[MostPosts], _postZ = new float[MostPosts];
    private static readonly BattleData.ListenData NoListen = new();

    /// <summary>The red dots heard now, for the small map (<see cref="ISimView.CopyHeard"/>).</summary>
    public int CopyHeard(Span<HeardDot> into) { if (BugEyes) return 0; /* v0.2.1: what our posts hear is the humans' own, never the bugs' */ var n = Math.Min(_heardN, into.Length); _heard.AsSpan(0, n).CopyTo(into); return n; }
    internal int HeardCount => _heardN;

    /// <summary>Every tick (it does nothing between listenings): every listen.every seconds, what the posts hear.</summary>
    private void Listen()
    {
        var w = _w!; var ld = _d.Hive.Listen ?? NoListen; if (_tick < _listenAt) return; _listenAt = _tick + Math.Max(1, (int)(ld.Every * ISimView.TicksPerSecond)); _heardN = 0;
        var posts = 0; foreach (var s in w.Buildings) if (s.Side == Side.Humans && s.Stands && KindOf(s).Does == Purpose.Post && posts < MostPosts) { _postX[posts] = s.X; _postZ[posts++] = s.Z; } if (posts == 0) return;
        var reach = PostReach(posts); var far = reach * reach;
        // The colonies and the Hive first, so the larger dots are never crowded out.
        var m = _hive; for (var k = 0; k < m.Places.Count && _heardN < MostHeard; k++) { var p = m.Places[k]; if (p.State != HivePlace.Standing || k == 0 && w.Hive.Ruin) continue; float x = k == 0 ? w.Hive.X : p.X, z = k == 0 ? w.Hive.Z : p.Z; if (Hears(x, z, posts, far)) _heard[_heardN++] = new HeardDot(x, z, 1); }
        // Psybugs running alone first (the ones to hunt), then the groups.
        foreach (ref readonly var g in m.Messengers.AsSpan()) { if (_heardN >= MostHeard) break; if (g.Kind == Messenger.None || (uint)g.Body >= (uint)_b.Length) continue; ref readonly var b = ref _b[g.Body]; if (b.Able && Hears(b.X, b.Z, posts, far)) _heard[_heardN++] = new HeardDot(b.X, b.Z, 2); }
        foreach (var h in _houses) { if (_heardN >= MostHeard) break; if (h.Used == 0 || h.Able == 0 || AllAloft(h) /* v0.3.3 (v033-bomber): a flight in the air is not heard: the posts listen to the ground */) continue; if (Hears(h.X, h.Z, posts, far)) _heard[_heardN++] = new HeardDot(h.X, h.Z, 0); }
    }

    /// <summary>How far each finished post hears with so many finished posts: listen.hear times their number (0 with none).</summary>
    internal float PostReach(int posts) => posts <= 0 ? 0 : MathF.Max(0, (_d.Hive.Listen ?? NoListen).Hear) * posts;

    /// <summary>How far each of our finished Listening Posts hears now (m; 0 with none): what the post's label says ("Hears 12 km").</summary>
    public float PostHears { get { if (_w is not { } w) return 0; var n = 0; foreach (var s in w.Buildings) if (s.Side == Side.Humans && s.Stands && KindOf(s).Does == Purpose.Post) n++; return PostReach(n); } }

    private bool Hears(float x, float z, int posts, float far) { for (var k = 0; k < posts; k++) if ((_postX[k] - x) * (_postX[k] - x) + (_postZ[k] - z) * (_postZ[k] - z) <= far) return true; return false; }
}
