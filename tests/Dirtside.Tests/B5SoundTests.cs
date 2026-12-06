using System.Text.Json;
using Dirtside.Assets;
using Dirtside.Audio;
using Dirtside.Play;

namespace Dirtside.Tests;

/// <summary>Build 5 sound track (item 18): the owner's picks load, every sound points at files that exist, the pump and the belt play
/// nothing, and the sounds waiting for the owner's yes are silent rather than broken.</summary>
public class B5SoundTests
{
    [Fact]
    public void The_bank_loads_and_every_sound_points_at_files_that_exist()
    {
        var folder = SoundBank.Folder;
        var entries = JsonSerializer.Deserialize<List<SoundBuild.Entry>>(File.ReadAllText(Path.Combine(folder, "bank.json")))!;
        var lost = entries.Where(e => !File.Exists(Path.Combine(folder, e.File))).Select(e => e.File).ToList();
        Assert.True(lost.Count == 0, "bank.json names files that are not there: " + string.Join(", ", lost));
        var bank = SoundBank.Load(); // reads every file: a missing or damaged one throws
        var data = AudioData.Current;
        foreach (var d in data.Sounds.Values)
        {
            if (data.Waiting.Contains(d.Name)) continue;
            foreach (var g in new[] { d.Near, d.Far }.Concat(d.Layers ?? []).OfType<string>())
                Assert.True(bank.Variants(g) > 0, $"sound {d.Name}: group {g} has no takes");
        }
    }

    [Fact]
    public void Pump_and_belt_play_nothing()
    {
        var data = AudioData.Current;
        Assert.False(data.Sounds.ContainsKey("pump"), "data/audio.json still has a pump sound");
        Assert.False(data.Sounds.ContainsKey("belt"), "data/audio.json still has a belt sound");
        var bank = SoundBank.Load();
        Assert.DoesNotContain(bank.Groups, g => g.StartsWith("pump", StringComparison.Ordinal) || g.StartsWith("belt", StringComparison.Ordinal));
        _ = new Hearing(new MixerOut(new Mixer(SoundsTests.ClickBank(), []) { Live = true }), SoundsTests.ClickBank()); // the live game's sounds start without them
    }

    [Fact]
    public void Sounds_waiting_for_the_owners_yes_are_silent()
    {
        var data = AudioData.Current;
        Assert.Subset(data.Sounds.Keys.ToHashSet(), data.Waiting.ToHashSet());
        var bank = SoundBank.Load();
        Assert.Equal(data.Waiting.Order(), bank.Silent.Order());
        foreach (var w in data.Waiting) Assert.Equal(0, bank.Variants(data.Sound(w).Near));
    }
}
