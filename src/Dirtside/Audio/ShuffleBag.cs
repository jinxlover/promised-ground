namespace Dirtside.Audio;

/// <summary>
/// Picks a group's next take so the same one never comes twice running: never one of the last <c>noRepeat</c> picks (fewer
/// when the group has few takes: from three takes up two are always left to choose from, or they would go round in one order for ever; v0.3.10). Plain random otherwise. Allocates nothing per pick.
/// <para>v0.3.1 (plan 04, the owner: "raise time allowed before that clip is played after its been played"): a take may also have to rest
/// (<see cref="SoundDef.TakeCooldown"/>): a take picked less than that many seconds ago is not picked again. When every take still rests the sound plays
/// the take that has rested longest (a sound that must play: deaths, the charge's warning) or nothing at all (chitter, hits). The times are kept
/// per group in one array, made when the group is first picked with a rest.</para>
/// </summary>
public sealed class ShuffleBag
{
    private readonly int[] _last = new int[16];
    private int _held;
    /// <summary>v0.3.1: when each take was last picked (scene seconds); empty until a rest is asked for.</summary>
    private double[] _at = [];

    /// <summary>The next take of <paramref name="takes"/>, today's rule (no rest).</summary>
    public int Next(int takes, int noRepeat, Random random) => Next(takes, noRepeat, random, 0, 0, true);

    /// <summary>The next take of <paramref name="takes"/> at scene time <paramref name="now"/>: none of the last <paramref name="noRepeat"/>, and none
    /// picked less than <paramref name="rest"/> seconds ago. -1 when every take rests and <paramref name="mustPlay"/> is false. A clock that went back
    /// (a new battle) counts every take as rested. With no rest it is exactly the old pick (the same random numbers, so offline mixes don't change).</summary>
    public int Next(int takes, int noRepeat, Random random, double now, float rest, bool mustPlay)
    {
        if (rest > 0 && _at.Length < takes)
        {
            var was = _at.Length; Array.Resize(ref _at, takes); // once per group (its take count), never per sound
            for (var i = was; i < takes; i++) _at[i] = double.NegativeInfinity;
        }
        if (takes <= 1)
        {
            if (rest <= 0 || takes < 1) return 0;
            if (!Rested(0, now, rest) && !mustPlay) return -1;
            _at[0] = now; return 0;
        }
        var avoid = Math.Min(Math.Min(noRepeat, Math.Max(1, takes - 2)), Math.Min(_held, _last.Length));
        int pick;
        if (rest <= 0)
        {
            // Choose among the takes not avoided, then walk to it skipping the avoided ones.
            var k = random.Next(takes - avoid);
            pick = 0;
            for (; pick < takes; pick++)
            {
                if (Avoided(pick, avoid))
                    continue;
                if (k-- == 0)
                    break;
            }
            if (pick >= takes) // only if the group shrank between picks
                pick = random.Next(takes);
        }
        else
        {
            // Those that have rested and aren't among the last few; else any that have rested; else the longest rested (or nothing).
            pick = Rested(takes, avoid, random, now, rest);
            if (pick < 0) pick = Rested(takes, 0, random, now, rest);
            if (pick < 0)
            {
                if (!mustPlay) return -1;
                pick = 0; for (var i = 1; i < takes; i++) if (_at[i] < _at[pick]) pick = i;
            }
            _at[pick] = now;
        }
        Array.Copy(_last, 0, _last, 1, _last.Length - 1);
        _last[0] = pick;
        _held = Math.Min(_held + 1, _last.Length);
        return pick;
    }

    /// <summary>One of the takes that has rested and isn't among the last <paramref name="avoid"/>, each as likely; -1 when there is none.</summary>
    private int Rested(int takes, int avoid, Random random, double now, float rest)
    {
        var free = 0;
        for (var t = 0; t < takes; t++) if (!Avoided(t, avoid) && Rested(t, now, rest)) free++;
        if (free == 0) return -1;
        var k = random.Next(free);
        for (var t = 0; t < takes; t++)
        {
            if (Avoided(t, avoid) || !Rested(t, now, rest)) continue;
            if (k-- == 0) return t;
        }
        return -1;
    }

    private bool Rested(int take, double now, float rest) => take >= _at.Length || now - _at[take] >= rest || now < _at[take];

    private bool Avoided(int take, int avoid)
    {
        for (var i = 0; i < avoid; i++)
            if (_last[i] == take)
                return true;
        return false;
    }
}
