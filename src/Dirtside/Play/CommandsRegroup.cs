namespace Dirtside.Play;

/// <summary>
/// v0.3.1 (v031-regroup, plan 02 2.7): a weak household's bugs joined another household. The one they joined takes the weak one's place: in hand, if it was chosen, and in every number
/// group that held it (once, as the line is said: <see cref="BugHands"/>). The commands of the war being played are found through <see cref="Live"/> (PlayApp sets it as it makes the parts).
/// </summary>
public sealed partial class Commands
{
    private static readonly WeakReference<Commands?> _live = new(null);
    /// <summary>The commands of the war being played (weak: a war left behind is not kept alive by it).</summary>
    public static Commands? Live { get => _live.TryGetTarget(out var k) ? k : null; set => _live.SetTarget(value); }

    /// <summary>Household group from has joined group to: to takes its place in hand and in the number groups.</summary>
    public static void HandOver(int from, int to) => Live?.Swap(from, to);

    private void Swap(int from, int to)
    {
        if (from == to) return; if (_chosen.Remove(from)) _chosen.Add(to);
        for (var n = 0; n < _saved.Length; n++)
        {
            if (_saved[n] is not { } kept) continue; var at = Array.IndexOf(kept, from); if (at < 0) continue;
            if (Array.IndexOf(kept, to) < 0) kept[at] = to; else _saved[n] = Array.FindAll(kept, g => g != from); // once a regroup, never per frame
        }
    }
}
