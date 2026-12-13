using System.Diagnostics;
using System.Runtime.InteropServices;
using Brutal.OpenAlApi;

namespace Dirtside.Audio;

/// <summary>
/// The live window's sound: a thread renders the <see cref="Mixer"/> a few blocks ahead and streams it to OpenAL (one
/// stereo streaming source, four 1024-frame buffers, about 85 ms). The window only posts the scene clock and the
/// camera each frame (<see cref="Update"/>); a loop wrap, a replay or a jump bumps the epoch, which the thread turns
/// into one <see cref="Mixer.Seek"/> (a clean cut). Pause is scene rate 0, speed changes are the scene rate.
/// <para>With <c>silent</c> (the smoke test and other automated runs) the stream goes to an OpenAL loopback device that
/// this thread drains itself: the whole path runs and nothing reaches the speakers.</para>
/// </summary>
public sealed class LiveAudio : IDisposable
{
    const int BufferFrames = 1024, Buffers = 4;
    /// <summary>How far ahead of the picture the sound is rendered (it plays that much later).</summary>
    public const float Latency = BufferFrames * Buffers / (float)Mixer.Rate;

    private readonly Mixer _mixer;
    private readonly bool _silent;
    private readonly Thread _thread;
    private readonly object _gate = new();
    private volatile bool _stop;
    private (float Time, float Rate, int Epoch, Listener Listener, long Stamp) _posted;
    private int _epochSeen = -1;
    public string? Failure { get; private set; }
    public string Device { get; private set; } = "";
    public int Underruns { get; private set; }
    public double RenderSeconds { get; private set; }
    public int BlocksRendered { get; private set; }

    public float Volume
    {
        get { lock (_gate) return _mixer.Volume; }
        set { lock (_gate) _mixer.Volume = Math.Clamp(value, 0f, 1f); }
    }

    public bool Muted
    {
        get { lock (_gate) return _mixer.Muted; }
        set { lock (_gate) _mixer.Muted = value; }
    }

    private LiveAudio(Mixer mixer, bool silent)
    {
        _mixer = mixer;
        _silent = silent;
        _thread = new Thread(Run) { IsBackground = true, Name = "Dirtside audio", Priority = ThreadPriority.AboveNormal };
    }

    /// <summary>Starts the sound thread. A machine without a sound device gets a message and a silent game.</summary>
    public static LiveAudio Start(SoundBank bank, IReadOnlyList<Cue> cues, Listener listener, float sceneTime, bool silent,
        float volume, bool muted, bool live = false, MusicPlayer? music = null)
    {
        var audio = new LiveAudio(new Mixer(bank, cues, Environment.TickCount) { Volume = volume, Muted = muted, Live = live, Music = music, Interface = live ? new UiVoices(bank) : null }, silent);
        audio._posted = (sceneTime, 0f, 0, listener, Stopwatch.GetTimestamp());
        audio._thread.Start();
        return audio;
    }

    /// <summary>The window's frame: scene time, scene rate (0 paused), epoch (bumped on every cut) and the ears.</summary>
    public void Update(float sceneTime, float rate, int epoch, Listener listener)
    {
        lock (_gate)
            _posted = (sceneTime, rate, epoch, listener, Stopwatch.GetTimestamp());
    }

    /// <summary>Things that have just happened in a live battle.</summary>
    public void Add(ReadOnlySpan<Cue> cues)
    {
        lock (_gate)
            foreach (var c in cues)
                _mixer.Add(c);
    }

    /// <summary>An interface sound (a click, an order's answer) now, heard even while the battle is paused (<see cref="UiVoices"/>).</summary>
    public bool Ui(SoundDef def, float extraDb = 0f)
    {
        lock (_gate)
            return _mixer.PlayInterface(def, extraDb);
    }

    /// <summary>A live loop (engine, fire, swarm bed) starts now; see <see cref="Mixer.StartLoop"/>.</summary>
    public LoopHandle StartLoop(Cue c)
    {
        lock (_gate)
            return _mixer.StartLoop(c);
    }

    /// <summary>A one-shot that rides on something moving, or a recorded pass; see <see cref="Mixer.Ride"/>.</summary>
    public LoopHandle Ride(Cue c)
    {
        lock (_gate)
            return _mixer.Ride(c);
    }

    public void MoveLoop(LoopHandle h, System.Numerics.Vector3 position, float gainDb = 0f, float pitch = 1f, System.Numerics.Vector3 velocity = default, float at = float.NaN)
    {
        lock (_gate)
            _mixer.MoveLoop(h, position, gainDb, pitch, velocity, at);
    }

    public void StopLoop(LoopHandle h)
    {
        lock (_gate)
            _mixer.StopLoop(h);
    }

    /// <summary>It is still to come or is heard (<see cref="Mixer.Sounding"/>).</summary>
    public bool Sounding(LoopHandle h)
    {
        lock (_gate)
            return _mixer.Sounding(h);
    }

    /// <summary>v0.1.2 (app): the player's Master, Interface, Ambience and (v0.3.10) Aircraft levels (0..1), once a frame.</summary>
    public void Levels(float master, float face, float ambience, float aircraft)
    {
        lock (_gate) { _mixer.Master = Math.Clamp(master, 0f, 1f); _mixer.InterfaceLevel = Math.Clamp(face, 0f, 1f); _mixer.AmbienceLevel = Math.Clamp(ambience, 0f, 1f); _mixer.AircraftLevel = Math.Clamp(aircraft, 0f, 1f); }
    }

    /// <summary>The soundtrack's signals, once a frame: the war is not quiet, the main menu is up, the Music slider.</summary>
    public void Music(bool fighting, bool menu, float volume)
    {
        lock (_gate)
            if (_mixer.Music is { } m)
                (m.Fighting, m.Menu, m.Volume) = (fighting, menu, Math.Clamp(volume, 0f, 1f));
    }

    /// <summary>The song playing and any songs that could not be played (reports).</summary>
    public (string? Playing, string? Problem) MusicState()
    {
        lock (_gate)
            return _mixer.Music is { } m ? (m.Playing, m.Problems.Count > 0 ? m.Problems[^1] : null) : (null, null);
    }

    /// <summary>What plays now (cue index, label), for checks: nothing stuck or doubled after a cut.</summary>
    public List<(int Cue, string Label)> Playing()
    {
        lock (_gate)
            return _mixer.Playing.ToList();
    }

    public (float SceneTime, int Seeks, int Voices, MixStats Stats) State()
    {
        lock (_gate)
            return (_mixer.SceneTime, _mixer.Stats.Seeks, _mixer.ActiveVoices, _mixer.Stats);
    }

    private void Run()
    {
        try
        {
            if (_silent)
            {
                using var loop = LoopbackDevice.Open();
                using var context = loop.CreateContext(new Context.CreateInfo
                {
                    Attributes = [(AlcContextAttribute.Frequency, Mixer.Rate),
                        (AlcContextAttribute.FormatChannels, (int)AlcChannelLayout.Stereo),
                        (AlcContextAttribute.FormatType, (int)AlcSampleType.Short)],
                });
                Device = "OpenAL loopback (silent)";
                Stream(context, loop);
            }
            else
            {
                using var device = Alc.OpenDevice();
                using var context = device.CreateContext();
                Device = device.Specifier ?? "default";
                Stream(context, null);
            }
        }
        catch (Exception e)
        {
            Failure = e.Message;
            Console.Error.WriteLine($"Sound is off: {e.Message}");
        }
    }

    private void Stream(Context context, LoopbackDevice? loop)
    {
        context.MakeThreadCurrent();
        var buffers = new AlBuffer[Buffers];
        for (var i = 0; i < Buffers; i++)
            buffers[i] = Al.GenBuffer();
        var source = Al.GenSource();
        var pcm = new short[BufferFrames * 2];
        var block = new float[Mixer.Block * 2];
        var drain = new short[BufferFrames * 2];
        var watch = Stopwatch.StartNew();
        var drained = 0L;
        try
        {
            foreach (var b in buffers)
            {
                Fill(pcm, block);
                b.SetData(AlFormat.Stereo16, MemoryMarshal.AsBytes<short>(pcm), Mixer.Rate);
            }
            source.QueueBuffers(buffers);
            source.Play();
            var one = new AlBuffer[1];
            while (!_stop)
            {
                if (loop is not null)
                {
                    // The loopback device plays nothing by itself: pull its output at real-time pace and throw it away.
                    var due = (long)(watch.Elapsed.TotalSeconds * Mixer.Rate / BufferFrames);
                    for (; drained < due; drained++)
                        loop.Render(drain, BufferFrames);
                }
                var processed = source.BuffersProcessed;
                for (var p = 0; p < processed; p++)
                {
                    source.UnqueueBuffers(one);
                    Fill(pcm, block);
                    one[0].SetData(AlFormat.Stereo16, MemoryMarshal.AsBytes<short>(pcm), Mixer.Rate);
                    source.QueueBuffers(one);
                }
                if (source.State != AlSourceState.Playing)
                {
                    Underruns++;
                    source.Play();
                }
                Thread.Sleep(4);
            }
            source.Stop();
        }
        finally
        {
            Al.DeleteSources([source]);
            Al.DeleteBuffers(buffers);
            Context.MakeThreadCurrent(null);
        }
    }

    /// <summary>A posted clock older than this (a minimised window, a title-bar drag or resize holding the event loop, a
    /// long hitch) is treated as paused: the sound fades out and freezes instead of running ahead and re-seeking.</summary>
    public const float StaleSeconds = 0.2f;
    /// <summary>Drift (scene seconds) past which a running clock is re-seeked.</summary>
    public const float MaxDrift = 0.3f;

    /// <summary>How the sound follows the picture's clock for one block (pure; tested): seek to a time (a cut, or a big
    /// drift on a live clock) or not, and the scene rate to render at (0 = fade out and freeze).</summary>
    public static (float? SeekTo, float Rate) Follow(float mixerTime, float postedTime, float postedRate, bool newEpoch, float since)
    {
        var stale = since > StaleSeconds;
        var rate = stale ? 0f : postedRate;
        var target = postedTime + MathF.Min(since, StaleSeconds) * rate + Latency * rate;
        if (newEpoch)
            return (target, rate);
        if (rate <= 0f)
            return (null, 0f); // paused or stale: hold still, never seek (no restarting sounds)
        if (MathF.Abs(mixerTime - target) > MaxDrift)
            return (target, rate);
        return (null, rate * (1f + Math.Clamp((target - mixerTime) * 0.5f, -0.05f, 0.05f)));
    }

    /// <summary>Renders one buffer, following the posted clock (<see cref="Follow"/>).</summary>
    private void Fill(short[] pcm, float[] block)
    {
        var start = Stopwatch.GetTimestamp();
        lock (_gate)
        {
            for (var k = 0; k < BufferFrames / Mixer.Block; k++)
            {
                var (time, rate, epoch, listener, stamp) = _posted;
                var since = (float)Stopwatch.GetElapsedTime(stamp).TotalSeconds;
                var (seekTo, steer) = Follow(_mixer.SceneTime, time, rate, epoch != _epochSeen, since);
                _epochSeen = epoch;
                if (seekTo is { } t)
                    _mixer.Seek(t, listener);
                _mixer.Render(block, steer, listener);
                for (var i = 0; i < block.Length; i++)
                    pcm[k * Mixer.Block * 2 + i] = (short)MathF.Round(Math.Clamp(block[i], -1f, 1f) * 32767f);
                BlocksRendered++;
            }
        }
        RenderSeconds += Stopwatch.GetElapsedTime(start).TotalSeconds;
    }

    public void Dispose()
    {
        _stop = true;
        if (_thread.IsAlive)
            _thread.Join(2000);
        lock (_gate)
            _mixer.Music?.Dispose();
    }
}
