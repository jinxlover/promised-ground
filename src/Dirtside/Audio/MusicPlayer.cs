using Dirtside.Assets;
using NVorbis;

namespace Dirtside.Audio;

/// <summary>
/// One song read from its OGG Vorbis file a block at a time (NVorbis), never loaded whole: stereo 48 kHz floats.
/// A missing or damaged file gives a message in plain words, never a crash.
/// </summary>
public sealed class OggSong : IDisposable
{
    private readonly VorbisReader _reader;
    private float[] _read = new float[Mixer.Block * 2];
    public string Path { get; }
    public int Channels { get; }
    /// <summary>Seconds in the song.</summary>
    public double Seconds { get; }
    /// <summary>Set when reading failed part-way (the song then ends there).</summary>
    public string? Problem { get; private set; }
    public bool Ended { get; private set; }

    private OggSong(VorbisReader reader, string path)
    {
        _reader = reader;
        Path = path;
        Channels = reader.Channels;
        Seconds = reader.TotalSamples > 0 ? reader.TotalSamples / (double)reader.SampleRate : reader.TotalTime.TotalSeconds;
    }

    /// <summary>Opens a song; null with <paramref name="why"/> when it is missing, damaged or not 48 kHz mono or stereo.</summary>
    public static OggSong? Open(string path, out string? why)
    {
        why = null;
        if (!File.Exists(path))
        {
            why = $"the music file {path} is missing";
            return null;
        }
        VorbisReader? reader = null;
        try
        {
            reader = new VorbisReader(path);
            if (reader.SampleRate != Mixer.Rate)
                why = $"the music file {path} is {reader.SampleRate} Hz; it should be {Mixer.Rate} Hz";
            else if (reader.Channels is not (1 or 2))
                why = $"the music file {path} has {reader.Channels} channels; it should be mono or stereo";
            if (why is null)
                return new OggSong(reader, path);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            why = $"the music file {path} could not be read as OGG Vorbis: {e.Message}";
        }
        reader?.Dispose();
        return null;
    }

    /// <summary>Seconds left to play.</summary>
    public double Left => Ended ? 0 : Math.Max(0, Seconds - _reader.SamplePosition / (double)Mixer.Rate);

    /// <summary>Reads up to <paramref name="frames"/> stereo frames into <paramref name="stereo"/>; fewer (the rest silent) at the end.</summary>
    public int Read(Span<float> stereo, int frames)
    {
        stereo[..(frames * 2)].Clear();
        if (Ended)
            return 0;
        var want = frames * Channels;
        if (_read.Length < want)
            _read = new float[want];
        int got;
        try
        {
            got = 0;
            while (got < want)
            {
                var n = _reader.ReadSamples(_read, got, want - got);
                if (n <= 0)
                    break;
                got += n;
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Problem = $"the music file {Path} stopped reading part-way: {e.Message}";
            Ended = true;
            return 0;
        }
        var read = got / Channels;
        if (Channels == 2)
            _read.AsSpan(0, read * 2).CopyTo(stereo);
        else
            for (var f = 0; f < read; f++)
                stereo[2 * f] = stereo[2 * f + 1] = _read[f];
        if (read < frames)
            Ended = true;
        return read;
    }

    public void Dispose() => _reader.Dispose();
}

/// <summary>
/// The soundtrack, mixed by the sound thread inside <see cref="Mixer.Render"/>: the <see cref="Playlist"/> says which song,
/// two decks cross-fade from one song to the next, each song streams from disk a block at a time (<see cref="OggSong"/>).
/// The level is gentle (data/audio.json music.musicDb, quieter on the main menu, menuDb), each song has its own trim, the
/// music ducks under big blasts, and the player's Music slider (0..1, 0.6 the usual) sets it apart from the effects. A song
/// that can't be played is named once on the console and skipped.
/// </summary>
public sealed class MusicPlayer : IDisposable
{
    private sealed class Deck
    {
        public OggSong? Song;
        public float Gain, Target, PerBlock, Trim = 1;
        public Playlist.Mood Mood;
        public int Index;
        public bool On => Song is not null;
        public void Close() { Song?.Dispose(); Song = null; }
    }

    /// <summary>The Music slider's usual place: it plays at the data's levels there.</summary>
    public const float UsualVolume = 0.6f;
    private const float Seconds = Mixer.Block / (float)Mixer.Rate;
    private readonly string _folder;
    private Deck _now = new(), _old = new();
    private readonly float[] _buf = new float[Mixer.Block * 2];
    private float _level;
    private readonly HashSet<string> _told = [];

    public Playlist List { get; }
    /// <summary>The war is not quiet (posted by the game).</summary>
    public bool Fighting { get; set; }
    /// <summary>The main menu is up: calm songs only, quieter.</summary>
    public bool Menu { get; set; }
    /// <summary>The player's Music slider, 0..1.</summary>
    public float Volume { get; set; } = UsualVolume;
    /// <summary>Messages about songs that could not be played.</summary>
    public List<string> Problems { get; } = [];
    public string? Playing => _now.Song is { } s ? System.IO.Path.GetFileName(s.Path) : null;
    /// <summary>v0.1.2 (app; issue 17): told each time a song starts (the game writes it in its log).</summary>
    public Action<string>? Changed { get; set; }

    public MusicPlayer(MusicData music, string? folder = null)
    {
        _folder = folder ?? AssetFolder.Find();
        List = new Playlist(music);
    }

    /// <summary>Adds one block of music to <paramref name="mix"/> (interleaved stereo, <see cref="Mixer.Block"/> frames).</summary>
    public void Render(float[] mix, bool muted, float duckDb)
    {
        var m = List.Music;
        var left = _now.Song is { } s ? (float)s.Left : 0f;
        // v0.1.2 (app; 3-hour run issue 17): the next song is opened on another thread, never here (this runs inside the sound lock the game waits on);
        // the playing song goes on meanwhile, and the playlist waits for it.
        if (_opening is { } open)
        {
            if (open.IsCompleted) { _opening = null; Opened(_openingChange, open.Result.Song, open.Result.Why); }
        }
        else if (List.Step(Seconds, Fighting, Menu, left) is { } change)
            Begin(change);
        var target = muted ? 0f : Db.ToGain((Menu ? m.MenuDb : m.MusicDb) + duckDb) * Math.Clamp(Volume, 0f, 1f) / UsualVolume;
        var from = _level;
        // Level changes (menu, slider, duck) glide over about 50 ms.
        _level += (target - _level) * 0.25f;
        Play(_now, mix, from);
        Play(_old, mix, from);
        if (_now.Song is { Ended: true } done)
        {
            Tell(done.Problem);
            if (done.Problem is not null) List.Bad(_now.Mood, _now.Index);
            _now.Close();
        }
    }

    private void Play(Deck d, float[] mix, float levelFrom)
    {
        if (d.Song is null)
            return;
        var read = d.Song.Read(_buf, Mixer.Block);
        var g0 = d.Gain * d.Trim * levelFrom;
        d.Gain = d.PerBlock <= 0 ? d.Target : d.Target > d.Gain ? MathF.Min(d.Target, d.Gain + d.PerBlock) : MathF.Max(d.Target, d.Gain - d.PerBlock);
        var g1 = d.Gain * d.Trim * _level;
        for (var f = 0; f < read; f++)
        {
            var g = g0 + (g1 - g0) * (f + 1) / Mixer.Block;
            mix[2 * f] += _buf[2 * f] * g;
            mix[2 * f + 1] += _buf[2 * f + 1] * g;
        }
        if (d == _old && (d.Gain <= 0f || d.Song.Ended))
            d.Close();
    }

    private Task<(OggSong? Song, string? Why)>? _opening; private Playlist.Change _openingChange;
    /// <summary>Opens the change's song on the thread pool (reading its head from disk is slow); <see cref="Render"/> starts it once it is open.</summary>
    private void Begin(Playlist.Change c)
    {
        var song = (c.Mood == Playlist.Mood.Calm ? List.Music.Calm : List.Music.Battle)[c.Song];
        var path = System.IO.Path.Combine(_folder, song.File); _openingChange = c;
        _opening = Task.Run(() => { var s = OggSong.Open(path, out var why); return (s, why); });
    }

    /// <summary>For tests and for leaving: waits for a song being opened, and starts it.</summary>
    public void Settle() { if (_opening is { } open) { _opening = null; var (s, why) = open.GetAwaiter().GetResult(); Opened(_openingChange, s, why); } }

    private void Opened(Playlist.Change c, OggSong? opened, string? why)
    {
        var song = (c.Mood == Playlist.Mood.Calm ? List.Music.Calm : List.Music.Battle)[c.Song];
        if (opened is not null) Changed?.Invoke($"{c.Mood} music: {song.File}");
        if (opened is null)
        {
            Tell(why);
            List.Bad(c.Mood, c.Song);
            return;
        }
        var perBlock = c.Fade > 0 ? Seconds / c.Fade : 0f;
        _old.Close();
        (_old, _now) = (_now, _old);
        _old.Target = 0f;
        _old.PerBlock = perBlock;
        _now.Song = opened;
        _now.Mood = c.Mood;
        _now.Index = c.Song;
        _now.Trim = Db.ToGain(song.TrimDb);
        _now.Gain = perBlock > 0 ? 0f : 1f;
        _now.Target = 1f;
        _now.PerBlock = perBlock;
    }

    private void Tell(string? why)
    {
        if (why is null || !_told.Add(why))
            return;
        Problems.Add(why);
        Console.Error.WriteLine($"Music: {why}");
    }

    public void Dispose()
    {
        try { _opening?.GetAwaiter().GetResult().Song?.Dispose(); } catch (Exception) { /* the song never opened: nothing to close */ } _opening = null;
        _now.Close();
        _old.Close();
    }
}
