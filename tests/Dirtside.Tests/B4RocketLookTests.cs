using System.Numerics;
using System.Reflection;
using Dirtside.Effects;
using Dirtside.Gfx;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>Build 4, item 5 (the rocket look): crash and break checks only. Each was seen failing once (docs/reports/b4-rocket-look.md says how).</summary>
public class B4RocketLookTests
{
    /// <summary>Three hundred rockets in ten seconds: the list never holds more than its 64, and all of them together never ask for more than their 192 blocks a frame.</summary>
    [Fact]
    public void Rocket_caps_hold_with_many_rockets()
    {
        var r = new FxRockets(); var plan = new FxRockets.Planned[FxRockets.EachMost]; var m = RocketMotor.Pg7; var most = 0; var fired = 0;
        for (var frame = 0; frame < 600; frame++)
        {
            var now = frame / 60.0;
            for (; fired < 300 && fired * (10.0 / 300) <= now; fired++) r.Add(new Vector3(fired % 40, 1.5f, 0), Vector3.Normalize(new Vector3(0.1f, 0.03f, 1)), m, fired, now, 1 + fired);
            var alive = 0; for (var i = 0; i < FxRockets.Max; i++) if (r.Alive(i, now)) alive++;
            var each = Math.Min(FxRockets.EachMost, FxRockets.MostBlocks / Math.Max(1, alive)); var blocks = 0;
            for (var i = 0; i < FxRockets.Max; i++) if (r.Alive(i, now)) { var n = r.Plan(i, now, each, false, plan); for (var b = 0; b < n; b++) Assert.InRange((int)plan[b].Count, 1, 64); blocks += n; }
            Assert.InRange(alive, 0, FxRockets.Max); Assert.InRange(blocks, 0, FxRockets.MostBlocks); most = Math.Max(most, blocks);
        }
        Assert.True(r.Lost > 0, "300 rockets in 10 s must overflow the 64 places (the check would test nothing)");
        Assert.True(most > FxRockets.MostBlocks / 2, $"the trails were never drawn ({most} blocks at most)");
    }

    /// <summary>A rocket's burst ends the drawn one where it burst, and a near one lays its whole trail (one puff each half metre it flew while the motor burned).</summary>
    [Fact]
    public void A_rocket_ends_in_its_burst()
    {
        var r = new FxRockets(); var m = RocketMotor.Pg7; var from = new Vector3(3, 1.4f, -2); var dir = Vector3.Normalize(new Vector3(0, 0.02f, 1));
        var i = r.Add(from, dir, m, 77, 10, 5); Assert.Equal(-1, r.End(78, from, 10.3));
        var burst = RocketPath.At(m, from, dir, 0.5f) + new Vector3(0, -1.2f, 0); // a trench's depth off: the picture bends its path onto the burst
        Assert.Equal(i, r.End(77, burst, 10.5));
        Assert.True(Vector3.Distance(r.Head(i, 10.5), burst) < 0.01f); Assert.True(Vector3.Distance(r.Head(i, 12), burst) < 0.01f);
        Assert.Equal((int)((m.BurnEndMetres - m.Coast) / 0.5f) + 1, r.Puffs(i, 10.5 + 0.0001, 1));
        Assert.Equal(0, r.Puffs(i, 10 + m.CoastSeconds + m.Burn + FxRockets.SmokeLife + 0.1, 1));
        Assert.False(r.Alive(i, 10 + r.Life(i) + 0.01));
    }

    /// <summary>Review: two of one man's rockets are up and the later one bursts first (it struck something near): the burst ends the later one, the earlier flies on.</summary>
    [Fact]
    public void A_burst_ends_the_right_one_of_his_rockets()
    {
        var r = new FxRockets(); var m = RocketMotor.Pg7; var from = new Vector3(0, 1.5f, 0);
        var far = r.Add(from, Vector3.Normalize(new Vector3(0, 0.02f, 1)), m, 9, 10, 1); var near = r.Add(from, Vector3.Normalize(new Vector3(1, 0.02f, 0)), m, 9, 10.2, 2);
        var burst = RocketPath.At(m, from, Vector3.Normalize(new Vector3(1, 0.02f, 0)), 0.3f);
        Assert.Equal(near, r.End(9, burst, 10.5)); Assert.True(r.Alive(far, 10.6)); Assert.True(double.IsPositiveInfinity(r[far].End));
    }

    /// <summary>Nothing the picture does for rockets each frame makes garbage (one frame of a hundred rockets, after the first).</summary>
    [Fact]
    public void Rocket_frames_make_no_garbage()
    {
        var r = new FxRockets(); var plan = new FxRockets.Planned[FxRockets.EachMost]; var m = RocketMotor.Pg7;
        void Frame(double now, int n)
        {
            for (var k = 0; k < n; k++) { var i = r.Add(new Vector3(k, 1, 0), Vector3.UnitZ, m, k, now, k + 1); r.End(k - 3, Vector3.Zero, now); r.Expire(i, now + 5); }
            for (var i = 0; i < FxRockets.Max; i++) { if (!r.Alive(i, now)) continue; r.Plan(i, now, 3, i % 2 == 0, plan); r.Head(i, now); r.Burning(i, now, out _); }
            EffectsPart.Judge(true, Side.Bugs, 1, "iron", 0, 0.5f); EffectsPart.Judge(false, Side.Nobody, 0, "", 1, 2);
        }
        Frame(0, 100); var before = GC.GetAllocatedBytesForCurrentThread();
        for (var f = 1; f < 200; f++) Frame(f / 60.0, 2);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    /// <summary>Every blast looks at what it struck: a bug's shell, an armoured bug or a truck, a man, a wall, the air, the ground.</summary>
    [Fact]
    public void A_blast_judges_what_it_struck()
    {
        Assert.Equal(EffectsPart.Struck.Shell, EffectsPart.Judge(true, Side.Bugs, 0.8f, "plain", 0, 0.4f));
        Assert.Equal(EffectsPart.Struck.Metal, EffectsPart.Judge(true, Side.Bugs, 0.8f, "iron", 0, 0.4f));
        Assert.Equal(EffectsPart.Struck.Metal, EffectsPart.Judge(true, Side.Humans, 2.4f, "", 0, 1f));
        Assert.Equal(EffectsPart.Struck.Man, EffectsPart.Judge(true, Side.Humans, 0.3f, "", 0, 1f));
        Assert.Equal(EffectsPart.Struck.Hard, EffectsPart.Judge(false, Side.Nobody, 0, "", 1, 1f));
        Assert.Equal(EffectsPart.Struck.Shell, EffectsPart.Judge(false, Side.Nobody, 0, "", 2, 0.2f));
        Assert.Equal(EffectsPart.Struck.Air, EffectsPart.Judge(false, Side.Nobody, 0, "", 0, 3f));
        Assert.Equal(EffectsPart.Struck.Ground, EffectsPart.Judge(false, Side.Nobody, 0, "", 0, 0.1f));
    }

    /// <summary>The effects' shaders still compile (a broken fx.comp would take every explosion, shot and rocket away). No graphics card needed.</summary>
    [Theory]
    [InlineData("fx.comp")]
    [InlineData("fx.vert")]
    [InlineData("fx.frag")]
    public void The_effect_shaders_compile(string name)
    {
        var spirv = typeof(ShaderLoader).GetMethod("Spirv", BindingFlags.NonPublic | BindingFlags.Static)!;
        var args = new object?[] { name, null }; var bytes = (byte[])spirv.Invoke(null, args)!;
        Assert.True(bytes.Length > 100 && BitConverter.ToUInt32(bytes) == 0x07230203);
    }
}
