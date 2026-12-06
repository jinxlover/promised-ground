namespace Dirtside.Audio;

/// <summary>
/// Picks a group's next take so the same one never comes twice running: never one of the last <c>noRepeat</c> picks (fewer
/// when the group has fewer takes, so there is always a choice). Plain random otherwise. Allocates nothing per pick.
/// </summary>
public sealed class ShuffleBag
{
    private readonly int[] _last = new int[16];
    private int _held;

    /// <summary>The next take of <paramref name="takes"/>.</summary>
    public int Next(int takes, int noRepeat, Random random)
    {
        if (takes <= 1)
            return 0;
        var avoid = Math.Min(Math.Min(noRepeat, takes - 1), Math.Min(_held, _last.Length));
        // Choose among the takes not avoided, then walk to it skipping the avoided ones.
        var k = random.Next(takes - avoid);
        var pick = 0;
        for (; pick < takes; pick++)
        {
            if (Avoided(pick, avoid))
                continue;
            if (k-- == 0)
                break;
        }
        if (pick >= takes) // only if the group shrank between picks
            pick = random.Next(takes);
        Array.Copy(_last, 0, _last, 1, _last.Length - 1);
        _last[0] = pick;
        _held = Math.Min(_held + 1, _last.Length);
        return pick;
    }

    private bool Avoided(int take, int avoid)
    {
        for (var i = 0; i < avoid; i++)
            if (_last[i] == take)
                return true;
        return false;
    }
}
