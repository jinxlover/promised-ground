using System.Numerics;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>Build 4, direct control's picture and hands (steer-look track): does-it-crash-or-break checks only. T enters, cycles and leaves with the right PlayContext.Direct and the
/// rules agree; Esc leaves; no key does two things in direct control and its own key never clashes with T; the steer path makes no garbage each frame; the aim arc's numbers.</summary>
public class DirectTests
{
    private sealed class Desk : IDisposable
    {
        public readonly BattleSim Sim = new(new BattleSetup(3, 120, 40, BattleField.Barrows(3), 2) { Gathered = true });
        public readonly PlayContext C; public readonly DirectPart Part; public readonly PlayCamera Camera; public readonly PlayInput In = new() { Dt = 1 / 60f }; private readonly HashSet<int> _chosen = [];
        /// <summary>The body "under the cursor" when T is pressed; -1: nobody, the squad in hand is used.</summary>
        public int Pointed = -1;
        public Desk()
        {
            var camera = new OrbitCamera { ViewWidthMetres = 300 };
            C = new PlayContext
            {
                Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = Sim, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = Sim, Camera = camera, Setup = new PlaySetup(),
                Begin = _ => { }, Quit = () => { }, Ground = _ => null, Pick = (_, _) => Pointed, Chosen = _chosen,
            };
            Camera = new PlayCamera(camera, Sim.Ground, Sim.HalfSize) { Under = _ => null }; Part = new DirectPart(C) { Hand = Camera };
            for (var t = 0; t < 20; t++) Sim.Step();
            var g = new GroupInfo[256]; var n = Sim.CopyGroups(g); _chosen.Add(g[..n].First(x => x.Side == Side.Humans && x.Kind == GroupKind.Squad && x.Able > 2).Number);
        }
        /// <summary>One frame: the keys pressed now, those held, the mouse moved; the hands go to the rules, the rules step, the camera is placed.</summary>
        public void Frame(string[]? pressed = null, string[]? held = null, Vector2 moved = default, bool fire = false, bool step = true)
        {
            In.Pressed.Clear(); if (pressed is not null) In.Pressed.AddRange(pressed); In.Held.Clear(); if (held is not null) foreach (var h in held) In.Held.Add(h); In.MouseMoved = moved; In.LeftDown = fire;
            Part.Steer(C, In); if (step) Sim.Step(); Part.Place(C, 1, In.Dt);
        }
        public void Dispose() { Part.Dispose(); Sim.Dispose(); }
    }

    private static readonly string[] T = ["T"], Esc = ["Escape"];

    [Fact]
    public void TEntersCyclesAndLeavesAndEscLeaves()
    {
        using var d = new Desk(); d.Frame();
        Assert.Equal(DirectView.None, d.C.Direct); Assert.Equal(-1, d.C.DirectBody);
        d.Frame(T); Assert.Equal(DirectView.First, d.C.Direct); Assert.True(d.C.DirectBody >= 0, "T took nobody"); Assert.Equal(d.C.DirectBody, d.Sim.Steering().Body); Assert.True(d.Camera.Held, "first person holds no eye");
        d.Frame(held: ["W"]); Assert.Equal(DirectView.First, d.C.Direct);
        d.Frame(T); Assert.Equal(DirectView.Shoulder, d.C.Direct); Assert.Equal(d.C.DirectBody, d.Sim.Steering().Body); Assert.True(d.Camera.Held);
        d.Frame(T); Assert.Equal(DirectView.None, d.C.Direct); Assert.Equal(-1, d.C.DirectBody); Assert.Equal(-1, d.Sim.Steering().Body); Assert.False(d.Camera.Held, "the commander's view didn't come back");
        d.Frame(T); Assert.Equal(DirectView.First, d.C.Direct); d.Frame(Esc); Assert.Equal(DirectView.None, d.C.Direct); Assert.Equal(-1, d.Sim.Steering().Body); Assert.False(d.Camera.Held);
        d.C.Chosen = []; d.Frame(T); Assert.Equal(DirectView.None, d.C.Direct); // nobody in hand: T takes nobody and says why
    }

    /// <summary>Build 5 (gaps; item 5, hit feedback): the bugs his rocket's blast struck count as his hits (so a kill mark comes), a blast of someone else's doesn't, nor men his blast struck.</summary>
    [Fact]
    public void HisRocketsBlastHitsCountAsHis()
    {
        const int me = 40; var up = Vector3.UnitY; var his = false;
        Happening Blast(int by) => new(HappeningKind.Blast, 0, by, -1, 3, 0, 0, 0, up, 2); Happening Hit(int body, int other, ushort part) => new(HappeningKind.Hit, 0, body, other, part, 0, 0, 1, up, 0.5f);
        Assert.True(DirectPart.Struck(Hit(7, me, 3), me, me, ref his)); Assert.False(DirectPart.Struck(Hit(7, 99, 3), me, me, ref his));
        Assert.False(DirectPart.Struck(Blast(me), me, me, ref his)); Assert.True(DirectPart.Struck(Hit(8, -1, 2), me, me, ref his)); Assert.False(DirectPart.Struck(Hit(9, -1, 255), me, me, ref his));
        Assert.False(DirectPart.Struck(Blast(77), me, me, ref his)); Assert.False(DirectPart.Struck(Hit(10, -1, 2), me, me, ref his));
    }

    /// <summary>Build 5 (gaps; item 24): with a loose man in hand, T takes him, not the first able man of his squad.</summary>
    [Fact]
    public void TTakesTheLooseManInHand()
    {
        using var d = new Desk(); d.Frame(); d.Frame(T); var first = d.Sim.Steering().Body; Assert.True(first >= 0); d.Frame(Esc); Assert.Equal(-1, d.Sim.Steering().Body);
        var kinds = d.Sim.Kinds; var other = -1;
        foreach (var b in d.Sim.Bodies) if (b.Id != first && b.Side == Side.Humans && b.Act != Act.Dead && b.Carrier < 0 && b.Within < 0 && kinds[b.Kind].Name.StartsWith("soldier", StringComparison.Ordinal)) { other = b.Id; break; }
        Assert.True(other >= 0, "no other soldier"); d.C.ChosenMan = other; d.Frame(T); Assert.Equal(other, d.Sim.Steering().Body); Assert.Equal(other, d.C.DirectBody);
    }

    [Fact]
    public void DMovesHimToTheRightOfThePicture()
    {
        using var d = new Desk(); var id = -1; foreach (ref readonly var b in d.Sim.Bodies) if (b.Side == Side.Humans && b.Role == 0 && b.Where == 0 && b.Act != Act.Dead && b.Within < 0) { id = b.Id; break; }
        d.Pointed = id; d.Frame(T); Assert.Equal(id, d.C.DirectBody);
        if (d.Sim.Steering().Word == "In a trench") { d.Frame(["Space"]); for (var f = 0; f < 60; f++) d.Frame(); } Assert.NotEqual("In a trench", d.Sim.Steering().Word); // Space: out of the trench his squad stands in
        Vector2 At() { foreach (ref readonly var b in d.Sim.Bodies) if (b.Id == id) return new((float)b.X, (float)b.Z); return default; }
        var from = At(); string[] right = ["D"]; for (var f = 0; f < 40; f++) d.Frame(held: right); var went = At() - from; var r = d.C.Camera.Right; var ahead = d.C.Camera.Forward;
        Assert.True(went.X * r.X + went.Y * r.Z > 0.5f, $"D took him {went.X:0.0}, {went.Y:0.0}; the picture's right is {r.X:0.0}, {r.Z:0.0}");
        Assert.True(MathF.Abs(went.X * ahead.X + went.Y * ahead.Z) < went.Length() * 0.5f, "D walked him forward or back, not sideways");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoKeyDoesTwoThingsInDirectControl(bool wasd)
    {
        var map = new KeyMap(wasd); var seen = new HashSet<string>();
        foreach (var (key, what) in DirectPart.Own) Assert.True(seen.Add(key), $"{key} does two things in direct control ({what})");
        Assert.DoesNotContain(map["direct"], seen); // T (or the player's own key) only cycles the views
        foreach (var key in KeyMap.DirectKeys) Assert.Contains(key, seen); // every key the contract gives direct control is used by it
        foreach (var key in DirectPart.Through) Assert.True(key == "P" || !seen.Contains(key), $"{key} is both the game's and direct control's");
    }

    [Fact]
    public void TheSteerPathMakesNoGarbageEachFrame()
    {
        using var d = new Desk(); d.Frame(T); Assert.Equal(DirectView.First, d.C.Direct);
        string[] held = ["W", "D"]; var moved = new Vector2(3, -1);
        for (var f = 0; f < 30; f++) d.Frame(held: held, moved: moved, fire: f % 3 == 0, step: f % 3 == 0); // warm: everything has run once
        long Made()
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var f = 0; f < 100; f++) { d.In.Pressed.Clear(); d.In.Held.Clear(); d.In.Held.Add("W"); d.In.Held.Add("D"); d.In.MouseMoved = moved; d.In.LeftDown = f % 4 == 0; d.Part.Steer(d.C, d.In); d.Part.Place(d.C, 0.5f, d.In.Dt); }
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        var first = Made(); d.Frame(T); Assert.Equal(DirectView.Shoulder, d.C.Direct); for (var f = 0; f < 5; f++) d.Frame(held: held, moved: moved); var shoulder = Made();
        Assert.True(first == 0 && shoulder == 0, $"{first} bytes in first person and {shoulder} over the shoulder, in 100 frames of the steer path each");
    }

    [Fact]
    public void TheAimArcMatchesTheRulesFlight()
    {
        Assert.Equal(Planet.Gravity * 100 / 8, DirectAim.Apex(10), 3); Assert.Equal(DirectAim.Muzzle, DirectAim.Lift(0, 10), 3); Assert.Equal(0, DirectAim.Lift(1, 10), 3);
        Assert.Equal(DirectAim.Muzzle / 2 + DirectAim.Apex(10), DirectAim.Lift(0.5f, 10), 2); Assert.Equal(0, DirectAim.Apex(float.NaN));
        Assert.Equal(new Vector2(3, 4), DirectAim.AimAt(null, new Vector2(3, 4))); Assert.Equal(new Vector2(5, 6), DirectAim.AimAt(new Vector2(5, 6), new Vector2(3, 4)));
    }

    /// <summary>Build 5 (fp W1): crouch while sprinting slides him (the rules say "Sliding"), and the slide ends by itself; the recoil of held fire lifts the rules' aim and it comes back
    /// to rest once he stops. Every number stays a number.</summary>
    [Fact]
    public void SlideAndRecoilComeBackToRest()
    {
        using var d = new Desk(); var id = -1; foreach (ref readonly var b in d.Sim.Bodies) if (b.Side == Side.Humans && b.Role == 0 && b.Where == 0 && b.Act != Act.Dead && b.Within < 0) { id = b.Id; break; }
        d.Pointed = id; d.Frame(T); Assert.Equal(DirectView.First, d.C.Direct);
        if (d.Sim.Steering().Word == "In a trench") { d.Frame(["Space"]); for (var f = 0; f < 60; f++) d.Frame(); }
        d.In.Shift = true; string[] run = ["W", "Shift"]; for (var f = 0; f < 20; f++) d.Frame(held: run); // v0.1.1: the sprint key is read from what is held, as the window gives it
        var slid = false; d.Frame(["C"], run); for (var f = 0; f < 6 && !slid; f++) { slid = d.Sim.Steering().Word == "Sliding"; d.Frame(held: run); }
        Assert.True(slid, $"crouch while sprinting gave '{d.Sim.Steering().Word}', not a slide");
        for (var f = 0; f < 40; f++) d.Frame(held: run); Assert.NotEqual("Sliding", d.Sim.Steering().Word); Assert.Equal(0, d.Sim.SteerKick.Slide);
        d.In.Shift = false;
        var most = 0f; var rounds = d.Sim.Steering().Rounds; for (var f = 0; f < 40; f++) { d.Frame(fire: f % 2 == 0); var k = d.Sim.SteerKick; Assert.True(float.IsFinite(k.Pitch) && float.IsFinite(k.Yaw), "the kick is not a number"); most = MathF.Max(most, k.Pitch); }
        Assert.True(most > 0 || rounds == 0, $"firing never lifted the aim (rounds {rounds})");
        for (var f = 0; f < 120; f++) d.Frame(); var rest = d.Sim.SteerKick; Assert.Equal(0, rest.Pitch, 4); Assert.Equal(0, rest.Yaw, 4);
        foreach (ref readonly var b in d.Sim.Bodies) if (b.Id == d.C.DirectBody) Assert.True(float.IsFinite(b.AimPitch) && float.IsFinite(b.AimYaw) && float.IsFinite((float)b.X), "his aim or place is not a number");
    }
}
