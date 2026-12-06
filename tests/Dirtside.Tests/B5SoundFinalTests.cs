using System.Numerics;
using Dirtside.Audio;
using Dirtside.Play;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 5 sound-final: every new sound hook names a sound, every sound has takes or waits silent for the owner's yes, and the hearing
/// picks the Sower's far take over its launches far off. Crash-or-break checks only; nothing is played aloud.</summary>
public class B5SoundFinalTests
{
    private static readonly string[] Hooks = ["sowerRipple", "sowerHowl", "sowerFar", "ploughWork", "ploughBite", "ploughDump", "heaveRumble", "bugGrow"];

    /// <summary>Remembers what the hearing sent, by sound name.</summary>
    private sealed class Rec : ISoundOut
    {
        public readonly List<string> Sent = [], Loops = [];
        public void Add(ReadOnlySpan<Cue> cues) { foreach (var c in cues) Sent.Add(c.Def.Name); }
        public LoopHandle StartLoop(Cue c) { Loops.Add(c.Def.Name); return new LoopHandle(Loops.Count, 1); }
        public void MoveLoop(LoopHandle h, Vector3 position, float gainDb, float pitch) { }
        public void StopLoop(LoopHandle h) { }
        public bool Ui(SoundDef def, float extraDb = 0f) => true;
    }

    private static (Rec, Hearing) Ear()
    {
        var rec = new Rec();
        return (rec, new Hearing(rec, SoundsTests.ClickBank()) { Ears = new Listener(new Vector3(0, 8, 0), Vector3.UnitX, 0.2f) });
    }

    [Fact]
    public void Every_new_hook_resolves_to_a_sound_and_every_sound_to_takes_or_silence()
    {
        var data = AudioData.Current; var bank = SoundBank.Load();
        foreach (var n in Hooks)
        {
            Assert.True(data.Sounds.ContainsKey(n), $"data/audio.json has no sound {n}");
            var d = data.Sound(n);
            Assert.True(bank.Variants(d.Near) > 0 || data.Waiting.Contains(n), $"sound {n}: group {d.Near} has no takes and is not waiting for the owner's yes");
            if (bank.Variants(d.Near) == 0) Assert.Contains(n, bank.Silent); // waiting: silent, never a stand-in
        }
        _ = Ear(); // the hearing finds every one of them
    }

    [Fact]
    public void A_Sower_near_is_heard_launch_by_launch_and_far_off_as_one_far_take_a_ripple()
    {
        var shot = (double x) => new Happening(HappeningKind.Shot, 0, 99, -1, Hearing.SalvoShot, x, 0, 2, Vector3.UnitX, 122);
        var (near, nearEar) = Ear(); var sim = new SoundsTests.Swarm(1, 1);
        sim.H[0] = shot(40);
        nearEar.Tick(sim, 0);
        Assert.Contains("sowerRipple", near.Sent); Assert.Contains("sowerHowl", near.Loops); Assert.DoesNotContain("sowerFar", near.Sent);

        var (far, farEar) = Ear(); sim.H[0] = shot(AudioData.Current.Hooks.SowerFarFrom + 400);
        for (var t = 0; t < 16; t++) farEar.Tick(sim, t * 0.25); // a whole ripple: 16 rockets in 4 s
        Assert.Equal(1, far.Sent.Count(s => s == "sowerFar"));
        Assert.DoesNotContain("sowerRipple", far.Sent); Assert.DoesNotContain("sowerHowl", far.Loops);
        Assert.True(Hearing.SowerHeardFar(AudioData.Current.Hooks.SowerFarFrom + 1, AudioData.Current.Hooks));
    }

    [Fact]
    public void The_Ploughs_arm_and_a_moving_heave_are_heard()
    {
        var (rec, ear) = Ear(); var sim = new SoundsTests.Swarm(1, 5);
        sim.H[0] = new Happening(HappeningKind.Plough, 0, 77, -1, 0, 10, 10, 0, default, 0);
        sim.H[1] = new Happening(HappeningKind.Plough, 0, 77, 0, 1, 12, 10, 0, Vector3.UnitX, 0.8f);
        sim.H[2] = new Happening(HappeningKind.Plough, 0, 77, 0, 2, 9, 12, 2.2f, default, 1.5f);
        sim.H[3] = new Happening(HappeningKind.Heave, 0, -1, -1, 0, -20, 5, 0, Vector3.UnitZ, 4); // on the move
        sim.H[4] = new Happening(HappeningKind.Heave, 0, -1, -1, ushort.MaxValue, -20, 5, 0, default, 0.5f); // a bug's clod: nothing
        ear.Tick(sim, 0);
        Assert.Contains("ploughBite", rec.Sent); Assert.Contains("ploughDump", rec.Sent); Assert.Contains("ploughWork", rec.Loops); Assert.Contains("heaveRumble", rec.Loops);
        Assert.DoesNotContain("heave", rec.Sent);
        ear.StopAll();
    }
}
