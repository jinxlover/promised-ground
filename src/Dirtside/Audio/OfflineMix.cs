using System.Diagnostics;
using Dirtside.Render;

namespace Dirtside.Audio;

/// <summary>
/// The offline mix for captures: the same cues and the same <see cref="Mixer"/> as the live window, rendered for any
/// scene time range from a camera, deterministic (the same range always gives the same samples), aligned so sample 0
/// is scene time <c>from</c> (the limiters' look-ahead is taken out).
/// </summary>
public static class OfflineMix
{
    public sealed record Result(PcmSound Sound, MixStats Stats, double CpuSeconds, int Cues, float LimiterMinGain, string Limits);

    /// <summary>Cues of a loaded scene: its timeline, vehicles and footprints.</summary>
    public static IReadOnlyList<Cue> CuesOf(LookTestAssets assets) =>
        SoundSchedule.Build(assets.Timeline, assets.Terrain.HeightFunc, assets.Vehicles, assets.Terrain.Marks?.Marks);

    public static Result Render(SoundBank bank, IReadOnlyList<Cue> cues, Func<float, Listener> listener, float from, float to,
        float volume = Mixer.DefaultVolume)
    {
        if (!(to > from))
            throw new ArgumentException($"the mix needs an end after its start ({from} .. {to})");
        var watch = Stopwatch.StartNew();
        var mixer = new Mixer(bank, cues) { Volume = volume };
        mixer.Seek(from, listener(from));
        var frames = (int)MathF.Round((to - from) * Mixer.Rate);
        var total = frames + Mixer.Late;
        var blocks = (total + Mixer.Block - 1) / Mixer.Block;
        var all = new float[blocks * Mixer.Block * 2];
        for (var b = 0; b < blocks; b++)
            mixer.Render(all.AsSpan(b * Mixer.Block * 2, Mixer.Block * 2), 1f, listener(mixer.SceneTime));
        var output = all.AsSpan(Mixer.Late * 2, frames * 2).ToArray();
        return new Result(new PcmSound(Mixer.Rate, 2, output), mixer.Stats, watch.Elapsed.TotalSeconds, cues.Count, mixer.LimiterMinGain, mixer.Limits());
    }
}
