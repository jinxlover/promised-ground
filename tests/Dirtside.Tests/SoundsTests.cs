using System.Numerics;
using Dirtside.Audio;
using Dirtside.Play;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 4 sounds track: the bank has real takes for every live sound, and a huge tick of bugs stays inside the limits without allocating.</summary>
public class SoundsTests
{
    [Fact]
    public void Every_group_in_audio_json_has_its_own_takes_in_the_bank()
    {
        var bank = SoundBank.Load();
        var missing = new List<string>();
        foreach (var d in AudioData.Current.Sounds.Values.Where(d => !AudioData.Current.Waiting.Contains(d.Name)))
        {
            foreach (var g in new[] { d.Near, d.Far }.Concat(d.Layers ?? []))
                if (g is not null && !bank.Has(g)) missing.Add($"{d.Name}: {g}");
            if (d.Standing) missing.Add($"{d.Name}: still on its fallback {d.Group}");
        }
        Assert.Equal(AudioData.Current.Waiting.Order(), bank.Silent.Order()); // only the sounds waiting for the owner's yes are silent (Build 5)
        Assert.True(missing.Count == 0, "no takes for " + string.Join("; ", missing));
        // Frequent sounds vary: several takes each.
        foreach (var n in new[] { "rifle", "machine_gun", "hit_body", "hit_bug", "bug_chitter", "bug_death", "dig", "ui_click" })
            Assert.True(bank.Variants(AudioData.Current.Sound(n).Near) >= 5, $"{n} has fewer than 5 takes");
    }

    /// <summary>Every group named anywhere, as short clicks (no files read).</summary>
    internal static SoundBank ClickBank()
    {
        var s = new float[SoundBank.Rate / 5]; s[0] = 1f;
        var groups = SoundTable.Groups().ToHashSet();
        foreach (var d in AudioData.Current.Sounds.Values) { groups.Add(d.Near); if (d.Far is { } f) groups.Add(f); foreach (var l in d.Layers ?? []) groups.Add(l); }
        return new SoundBank(groups.ToDictionary(g => g, _ => new[] { s, s, s }));
    }

    internal sealed class Swarm : ISimView
    {
        public readonly BodyView[] B; public readonly Happening[] H; public long Tick { get; set; }
        public Swarm(int bugs, int happenings)
        {
            B = new BodyView[bugs + 2]; var r = new Random(3);
            for (var i = 0; i < bugs; i++) B[i] = new BodyView { Id = i, Kind = (ushort)(i % 7 == 0 ? 1 : 0), Side = Side.Bugs, X = r.NextDouble() * 160 - 80, Z = r.NextDouble() * 160 - 80, Health = 1, Act = Act.Walk };
            B[bugs] = new BodyView { Id = bugs, Kind = 2, Side = Side.Humans, X = 5, Z = 5, Health = 1, Within = -1, Velocity = new Vector2(6, 0) };
            B[bugs + 1] = new BodyView { Id = bugs + 1, Kind = 3, Side = Side.Humans, X = -3, Z = 2, Health = 1, Within = -1, Act = Act.Dig };
            H = new Happening[happenings];
            for (var i = 0; i < happenings; i++)
            {
                var kind = (i % 5) switch { 0 => HappeningKind.Death, 1 => HappeningKind.Hit, 2 => HappeningKind.Shot, 3 => HappeningKind.Spray, _ => HappeningKind.Blast };
                H[i] = new Happening(kind, (i % 20) / 20f, i % bugs, -1, (ushort)(kind == HappeningKind.Shot ? 5 : kind == HappeningKind.Blast ? 5 : 0), B[i % bugs].X, B[i % bugs].Z, 0.5f, Vector3.UnitX, kind == HappeningKind.Blast ? 0.2f : 1f);
            }
        }
        public IReadOnlyList<KindInfo> Kinds { get; } = [new("bug_hurrier", Side.Bugs, false, 0.5f, 0.6f, [], []), new("bug_beadle", Side.Bugs, false, 0.5f, 0.6f, [], []),
            new("truck", Side.Humans, false, 2, 2, [], []), new("worker", Side.Humans, false, 0.4f, 1.8f, [], []), new("psy_tower", Side.Bugs, true, 3, 12, [], [])];
        public IReadOnlyList<string> Items { get; } = [];
        public ReadOnlySpan<BodyView> Bodies => B;
        public ReadOnlySpan<PlaceView> Places => [];
        public ReadOnlySpan<Happening> Happenings => H;
        public float Ground(double x, double z) => 0;
        public double HalfSize => 1000;
        public ulong Seed => 1;
    }

    [Fact]
    public void Ten_thousand_bug_happenings_in_a_tick_stay_inside_the_voice_limits_without_allocation()
    {
        var mixer = new Mixer(ClickBank(), []) { Live = true };
        var ears = new Listener(new Vector3(0, 8, 0), Vector3.UnitX, 0.2f);
        mixer.Seek(0, ears);
        var output = new MixerOut(mixer);
        var hearing = new Hearing(output, ClickBank()) { Ears = ears };
        var sim = new Swarm(10_000, 10_000);
        var block = new float[Mixer.Block * 2];
        var k = AudioData.Current.Hooks; var most = k.Shots + k.Blasts * 2 + k.Hits + AudioData.Current.Swarm.DeathsPerTick * 2 + 12 + 1; // the pools, and one chitter
        long before = 0, heard = 0; var peakLoops = 0; var peakVoices = 0; var peakSent = 0L;
        for (var tick = 0; tick < 300; tick++)
        {
            if (tick == 150) before = GC.GetAllocatedBytesForCurrentThread();
            hearing.Tick(sim, tick * 0.05);
            peakSent = Math.Max(peakSent, output.Sent - heard); heard = output.Sent; // everything sent this tick, the bugs' chitter too
            peakLoops = Math.Max(peakLoops, hearing.Loops);
            while (mixer.SceneTime < (tick + 1) * 0.05f) mixer.Render(block, 1f, ears); // the mixer keeps time with the battle
            peakVoices = Math.Max(peakVoices, mixer.ActiveVoices);
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(peakVoices <= Mixer.MaxVoices, $"{peakVoices} one-shots at once");
        Assert.True(peakSent <= most, $"{peakSent} sounds sent in one tick (the most is {most})");
        Assert.True(peakLoops <= Mixer.MaxLoops, $"{peakLoops} loops kept");
        Assert.True(allocated < 1024, $"{allocated} bytes allocated in 150 ticks after warm-up");
        // The swarm is heard as beds (one per grid cell, not per bug) and some chitter; the link (a Psybug), the truck and the digger too.
        Assert.InRange(hearing.Bugs.Loops, 2, AudioData.Current.Swarm.Grid * AudioData.Current.Swarm.Grid + k.Links);
        Assert.True(mixer.Stats.Started > 0);
    }

    [Fact]
    public void Smoke_shells_and_the_bugs_gas_are_heard()
    {
        var mixer = new Mixer(ClickBank(), []) { Live = true };
        var ears = new Listener(new Vector3(0, 8, 0), Vector3.UnitX, 0.2f);
        mixer.Seek(0, ears);
        var output = new MixerOut(mixer);
        var hearing = new Hearing(output, ClickBank()) { Ears = ears };
        var sim = new Swarm(1, 2);
        sim.H[0] = new Happening(HappeningKind.Smoke, 0, -1, -1, 30, 4, 4, 0.3f, default, 6);
        sim.H[1] = new Happening(HappeningKind.Gas, 0, -1, -1, 30, -4, 4, 0.1f, default, 3);
        sim.B[2] = new BodyView { Id = 2, Kind = 3, Side = Side.Humans, X = -3, Z = 2, Health = 1, Within = -1, Act = Act.Idle }; // no shovel this time
        hearing.Tick(sim, 0);
        Assert.Equal(2, output.Sent - hearing.Bugs.Chitters); // the one bug may chitter too
    }

    [Fact]
    public void A_click_is_heard_while_the_battle_is_paused()
    {
        var bank = ClickBank();
        var mixer = new Mixer(bank, []) { Live = true, Interface = new UiVoices(bank) };
        var ears = new Listener(Vector3.Zero, Vector3.UnitX, 0f);
        mixer.Seek(0, ears);
        var block = new float[Mixer.Block * 2];
        for (var b = 0; b < 4; b++) mixer.Render(block, 0f, ears); // paused: the effects are silent
        Assert.True(mixer.Interface!.Play(AudioData.Current.Sound("ui_click")));
        mixer.Render(block, 0f, ears);
        Assert.Contains(block, x => MathF.Abs(x) > 1e-4f);
    }
}
