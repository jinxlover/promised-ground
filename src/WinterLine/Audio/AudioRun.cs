using System.Globalization;
using System.Numerics;
using WinterLine.Render;
using WinterLine.Scene;

namespace WinterLine.Audio;

/// <summary>
/// Command-line sound modes (no window, no GPU, nothing played aloud):
/// <c>--build-sounds STAGE_DIR</c> writes assets/audio from the staged sources;
/// <c>--audio-mix OUT.wav [--from S] [--to S] [--view NAME | --focus X,Z,WIDTH[,YAW]] [--events NAME] [--volume PERCENT] [--only CATEGORY]</c>
/// writes the offline mix of the scene for that time range, heard from that camera (24-bit stereo 48 kHz).
/// </summary>
public static class AudioRun
{
    public sealed record MixOptions(string OutPath, float From, float To, string View, Vector3? Focus, float? FocusYaw, string Events, float Volume, SoundCategory? Only = null);

    public static bool Handles(string[] args) => args.Length > 0 && args[0] is "--build-sounds" or "--audio-mix";

    public static int Run(string[] args)
    {
        if (args[0] == "--build-sounds")
        {
            if (args.Length != 2)
                throw new ArgumentException("--build-sounds needs the staging folder (see tools/audio/README.md).");
            return SoundBuild.Run(args[1], SoundBank.Folder);
        }
        var o = ParseMix(args);
        return Mix(o);
    }

    public static MixOptions ParseMix(string[] args)
    {
        var o = new MixOptions("", Timeline.SceneStart, Timeline.SceneEnd, "wide", null, null, "look", Mixer.DefaultVolume);
        for (var i = 0; i < args.Length; i += 2)
        {
            if (i + 1 >= args.Length)
                throw new ArgumentException($"{args[i]} needs a value.");
            var v = args[i + 1];
            o = args[i] switch
            {
                "--audio-mix" => o with { OutPath = v },
                "--from" => o with { From = Number(args[i], v) },
                "--to" => o with { To = Number(args[i], v) },
                "--view" => o with { View = v },
                "--events" => o with { Events = v },
                "--volume" => o with { Volume = Number(args[i], v) is var pct and >= 0f and <= 100f
                    ? pct / 100f : throw new ArgumentException($"--volume must be a number from 0 to 100, not '{v}'.") },
                "--focus" => Focus(o, v),
                "--only" => o with { Only = Enum.TryParse<SoundCategory>(v, true, out var c) ? c : throw new ArgumentException($"--only must be one of {string.Join(", ", Enum.GetNames<SoundCategory>())}, not '{v}'.") },
                _ => throw new ArgumentException($"Unknown option {args[i]} for --audio-mix."),
            };
        }
        if (!(o.To > o.From))
            throw new ArgumentException($"--to ({o.To}) must be after --from ({o.From}).");
        return o;
    }

    static MixOptions Focus(MixOptions o, string value)
    {
        var parts = value.Split(',');
        var p = new float[parts.Length];
        var ok = parts.Length is 3 or 4;
        for (var i = 0; ok && i < parts.Length; i++)
            ok = float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out p[i]) && float.IsFinite(p[i]);
        if (!ok || p[2] <= 0f)
            throw new ArgumentException($"--focus must be X,Z,WIDTH[,YAW], not '{value}'.");
        return o with { Focus = new Vector3(p[0], p[1], p[2]), FocusYaw = p.Length == 4 ? p[3] : null };
    }

    static float Number(string flag, string v) =>
        float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && float.IsFinite(x)
            ? x : throw new ArgumentException($"{flag} must be a number, not '{v}'.");

    public static OrbitCamera CameraFor(MixOptions o)
    {
        var camera = OrbitCamera.Preset(o.View);
        if (o.Focus is { } f)
            camera = new OrbitCamera
            {
                MinWidth = MathF.Min(camera.MinWidth, f.Z), Focus = new Vector3(f.X, 0f, f.Y),
                YawDeg = o.FocusYaw ?? camera.YawDeg, PitchDeg = camera.PitchDeg, ViewWidthMetres = f.Z,
            };
        return camera;
    }

    static int Mix(MixOptions o)
    {
        var bank = SoundBank.Load();
        var assets = LookTestAssets.Load(events: o.Events);
        var camera = CameraFor(o);
        camera.Ground = assets.Terrain.CameraHeight;
        var listener = Listener.From(camera, 16f / 9f);
        var cues = OfflineMix.CuesOf(assets).Where(c => o.Only is null || c.Def.Category == o.Only).ToList();
        var result = OfflineMix.Render(bank, cues, _ => listener, o.From, o.To, o.Volume);
        Wav.Write(o.OutPath, result.Sound, 24);
        var seconds = o.To - o.From;
        Console.WriteLine(FormattableString.Invariant(
            $"Mix: {seconds:F1} s of scene time {o.From}..{o.To}, {result.Cues} cues, {result.Stats.Started} voices started, ") +
            FormattableString.Invariant($"{result.Stats.Stolen} gave way, {result.Stats.Dropped} dropped, at most {result.Stats.PeakVoices} at once; ") +
            FormattableString.Invariant($"listener at ({listener.Position.X:F1}, {listener.Position.Y:F1}, {listener.Position.Z:F1}), zoom {listener.Zoom:F2}, volume {o.Volume:P0}"));
        Console.WriteLine(FormattableString.Invariant(
            $"Audio CPU: {result.CpuSeconds:F2} s for {seconds:F1} s of sound ({result.CpuSeconds / seconds * 1000:F1} ms per second of sound, one thread); bank {bank.Bytes / 1048576.0:F0} MB in memory"));
        Console.WriteLine(FormattableString.Invariant($"Limiter: lowest gain {result.LimiterMinGain:F3} ({Db.FromGain(result.LimiterMinGain):F1} dB)"));
        Console.WriteLine($"Wrote {Path.GetFullPath(o.OutPath)}");
        return 0;
    }
}
