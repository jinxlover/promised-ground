namespace Dirtside.Audio;

/// <summary>
/// What the soundtrack plays next (pure decisions, tested): the calm songs in turn, each cross-fading into the next; the
/// battle song when the war stops being quiet, back to calm after <see cref="MusicData.CalmAfter"/> seconds of quiet; a
/// battle song that ends mid-fight cross-fades into its own start (or the next battle song, if there are several). The main
/// menu plays only calm songs. A song that can't be played is skipped; with none left, the music is silent.
/// </summary>
public sealed class Playlist(MusicData music)
{
    public enum Mood { Calm, Battle }

    /// <summary>Start song <paramref name="Song"/> of <paramref name="Mood"/>, cross-fading over <paramref name="Fade"/> seconds.</summary>
    public readonly record struct Change(Mood Mood, int Song, float Fade);

    private readonly bool[] _badCalm = new bool[music.Calm.Length], _badBattle = new bool[music.Battle.Length];
    private int _calmNext, _battleNext;
    private float _quiet = float.PositiveInfinity, _silence;

    public MusicData Music => music;
    /// <summary>The mood playing now.</summary>
    public Mood Now { get; private set; } = Mood.Calm;
    /// <summary>The song playing now (index in its mood's list), or -1 (nothing yet, a silence between songs, or nothing playable).</summary>
    public int Song { get; private set; } = -1;
    /// <summary>Seconds since the last fighting.</summary>
    public float Quiet => _quiet;

    public Song? Playing => Song < 0 ? null : (Now == Mood.Calm ? music.Calm : music.Battle)[Song];

    /// <summary>One step of <paramref name="dt"/> seconds: <paramref name="fighting"/> is the war's "not quiet", <paramref name="menu"/>
    /// the main menu, <paramref name="left"/> the seconds left in the song playing. Returns the song to start, if any.</summary>
    public Change? Step(float dt, bool fighting, bool menu, float left)
    {
        if (fighting && !menu)
            _quiet = 0;
        else
            _quiet += dt;
        var want = menu ? Mood.Calm : fighting ? Mood.Battle : Now == Mood.Battle && Song >= 0 && _quiet < music.CalmAfter ? Mood.Battle : Mood.Calm;
        if (Song < 0)
        {
            if (_silence > 0 && want == Now)
            {
                _silence -= dt;
                if (_silence > 0)
                    return null;
            }
            _silence = 0;
            return Begin(want, music.Fade);
        }
        if (want != Now)
            return Begin(want, music.Fade);
        if (left > music.Fade)
            return null;
        if (Now == Mood.Calm && music.SilenceBetween > 0)
        {
            // Let the song end by itself, then wait.
            if (left <= 0)
            {
                Song = -1;
                _silence = music.SilenceBetween;
            }
            return null;
        }
        return Begin(Now, music.Fade);
    }

    /// <summary>The song could not be opened or read: skip it from now on.</summary>
    public void Bad(Mood mood, int song)
    {
        var bad = mood == Mood.Calm ? _badCalm : _badBattle;
        if (song >= 0 && song < bad.Length)
            bad[song] = true;
        if (mood == Now && song == Song)
            Song = -1;
    }

    private Change? Begin(Mood mood, float fade)
    {
        var song = Next(mood);
        if (song < 0)
        {
            // Nothing playable in that mood: the other one, or silence.
            mood = mood == Mood.Calm ? Mood.Battle : Mood.Calm;
            song = Next(mood);
        }
        if (song < 0)
        {
            Song = -1;
            return null;
        }
        Now = mood;
        Song = song;
        return new Change(mood, song, fade);
    }

    /// <summary>The next playable song of a mood in turn, or -1.</summary>
    private int Next(Mood mood)
    {
        var bad = mood == Mood.Calm ? _badCalm : _badBattle;
        ref var next = ref mood == Mood.Calm ? ref _calmNext : ref _battleNext;
        for (var k = 0; k < bad.Length; k++)
        {
            var i = (next + k) % bad.Length;
            if (bad[i])
                continue;
            next = (i + 1) % bad.Length;
            return i;
        }
        return -1;
    }
}
