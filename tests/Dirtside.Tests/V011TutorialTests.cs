using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.1, track tutorial: crash and break checks only, on the rules, never the game. Every step can pass in a tutorial war with the starter kit (the old "wait" step
/// never ended: item 14); time goes back to 1x when a step ends and stays there after a pause (A3 note 22). Each was seen failing once (docs/reports/v011-tutorial.md).</summary>
public class V011TutorialTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private static (PlayContext C, Tutorial T) Context(BattleSim war)
    {
        var camera = new OrbitCamera { ViewWidthMetres = 300 };
        var c = new PlayContext
        {
            Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = war, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = war, Camera = camera, Setup = new PlaySetup { Tutorial = true },
            Begin = _ => { }, Quit = () => { }, Ground = _ => null, Pick = (_, _) => -1,
        };
        return (c, new Tutorial(c));
    }

    private static int Group(BattleSim war, GroupKind kind)
    {
        var g = new GroupInfo[512]; var n = war.CopyGroups(g); for (var i = 0; i < n; i++) if (g[i].Side == Side.Humans && g[i].Kind == kind && g[i].Able > 0) return g[i].Number; return -1;
    }
    private static BuildingInfo Kind(BattleSim war, string name) => war.BuildingKinds.First(k => k.Name == name);
    private static BuildingNow? Ours(BattleSim war, string name)
    {
        var k = Kind(war, name).Number; var all = new BuildingNow[2000]; var n = war.CopyBuildings(all); for (var i = 0; i < n; i++) if (all[i].Side == Side.Humans && all[i].Kind == k && !all[i].Ruin) return all[i]; return null;
    }
    /// <summary>Orders the Engineers to build it at the first place near this point where the rules let it stand.</summary>
    private static void Build(BattleSim war, string name, Vector2 near)
    {
        var k = Kind(war, name).Number; var eng = Group(war, GroupKind.Engineers);
        for (var r = 10f; r < 400; r += 6) for (var a = 0f; a < MathF.Tau; a += 6 / r)
            { var p = near + r * new Vector2(MathF.Cos(a), MathF.Sin(a)); var o = new Order(OrderKind.Build, eng, p.X, p.Y, p.X, p.Y + 10, k); if (war.CanBuild(o) is { Can: true }) { war.Give(o); return; } }
        Assert.Fail($"nowhere for a {name}");
    }

    /// <summary>A tutorial war on the small proving ground, with the starter kit, walked from the first step to the last by a player's deeds and orders. Each step must pass:
    /// the ones with a Next button by Next, the rest by doing what they ask (the "wait" step by the rules building the hospital).</summary>
    [Fact]
    public void Every_step_can_pass_in_a_tutorial_war()
    {
        using var war = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 2, Bugs: 0) { Colonies = 0 }); for (var i = 0; i < 20; i++) war.Step();
        var (c, t) = Context(war); using var held = t; using var sight = new WarSight(c);
        void Frame() { var input = new PlayInput { Dt = 0.05f }; sight.Update(c, input); t.Update(c, input); }
        void Ticks(int n) { for (var i = 0; i < n; i++) { war.Step(); t.OnTick(c); if (i % 20 == 0) Frame(); } }
        var next = (System.Collections.IList)typeof(Tutorial).GetField("_steps", Any)!.GetValue(t)!; bool IsNext(int i) => (bool)next[i]!.GetType().GetProperty("Next")!.GetValue(next[i])!;
        Frame(); Assert.True(t.On && t.Now == "welcome", $"the tutorial didn't start: {t.Now}");
        war.Building(war.War.Ours, out var ship); var home = new Vector2(ship.X, ship.Z); var squad = Group(war, GroupKind.Squad); var eng = Group(war, GroupKind.Engineers);
        Assert.True(squad >= 0 && eng >= 0, "no squad or no Engineers");
        foreach (var kit in (string[])["farm", "hand_furnace", "depot", "ammo_works"]) Assert.True(Ours(war, kit) is { Built: >= 1 }, $"the starter kit has no finished {kit}");

        var walked = 0;
        while (t.On && walked++ < 60)
        {
            Frame(); var at = t.At; var id = t.Now; if (!t.On) break; // the step begins (Enter) before the player acts
            if (IsNext(at) || t.OffersNext) t.Skip(false); // Next (v011b: also a step already done when it began)
            else switch (id)
            {
                case "look": c.Camera.Focus += new Vector3(40, 0, 0); break;
                case "turn": c.Camera.YawDeg += 30; break;
                case "zoom": c.Camera.ViewWidthMetres *= 2; break;
                case "select": c.Chosen = [squad]; break;
                case "move": war.Give(new Order(OrderKind.Move, squad, home.X + 40, home.Y + 40)); c.Deeds.Did("order move"); break;
                case "engineers": c.Chosen = [eng]; break;
                case "bar": c.BarOpen = true; break;
                case "hospital": Build(war, "hospital", home + new Vector2(-60, -40)); Ticks(10); c.BarOpen = false; break;
                case "wait": c.Chosen = []; for (var k = 0; k < 600 && Ours(war, "hospital") is not { Built: >= 1 }; k++) Ticks(40); break;
                case "recipe":
                    {
                        var works = Ours(war, "ammo_works")!.Value; c.ChosenBuilding = works.Number; war.Give(new Order(OrderKind.Switch, works.Number, What: war.Recipes.First(r => r.Shown == "Rounds").Number)); Ticks(5);
                        for (var f = 0; f < 80; f++) Frame(); Assert.True(t.Now == "recipe", "the recipe step passed without the player's click on Rounds"); // v011b note 15: the kit's works may make Rounds already
                        c.Deeds.Did("recipe rounds"); break;
                    }
                case "ship": c.ChosenBuilding = war.War.Ours; break;
                case "squad":
                    {
                        // As a player: Workers while Rifle squad is grey, then Rifle squad (WarPanels: the button orders only when it isn't grey).
                        c.Deeds.Did("group save"); c.Deeds.Did("make squad"); for (var f = 0; f < 10; f++) Frame(); Assert.True(t.Now == "squad", "Ctrl+number passed the Rifle squad step"); // review: not a squad ordered
                        var worker = war.Makes.First(m => m.Name == "worker").Number;
                        for (var k = 0; k < 40 && war.Makes.First(m => m.Name == "squad").Why != ""; k++) { if (k % 6 == 0) war.Give(new Order(OrderKind.Make, war.War.Ours, What: worker)); Ticks(100); }
                        var rifle = war.Makes.First(m => m.Name == "squad"); Assert.True(rifle.Why == "", $"Rifle squad stayed grey: {rifle.Why}"); war.Give(new Order(OrderKind.Make, war.War.Ours, What: rifle.Number)); c.Deeds.Did("make squad"); break;
                    }
                case "crate":
                    {
                        c.ChosenBuilding = -1; c.Chosen = [eng]; var g = new GroupInfo[512]; var n = war.CopyGroups(g); var s = g.Take(n).First(x => x.Number == squad);
                        Build(war, "crate", new Vector2(s.X, s.Z)); Ticks(10); break;
                    }
                case "read": c.ChosenBuilding = Ours(war, "depot")!.Value.Number; break;
                case "attack": c.Chosen = [squad]; c.Deeds.Did("order attack"); break;
                case "stop": c.Deeds.Did("order stop"); break;
                case "hold": c.Deeds.Did("order hold"); break;
                case "back": c.Deeds.Did("order back"); break;
                case "queue": c.Deeds.Did("order queued"); break;
                case "ghosts": c.Deeds.Did("ghosts"); break;
                case "formations": c.Deeds.Did("formation line"); break;
                case "men":
                    {
                        // v011b note 38: Ctrl+number is not this step; one man ordered alone is.
                        c.Deeds.Did("group save"); c.Deeds.Did("make squad"); for (var f = 0; f < 80; f++) Frame(); Assert.True(t.Now == "men", "Ctrl+number passed the one-man step");
                        c.ChosenMan = 0; c.Deeds.Did("order move"); break;
                    }
                case "split": c.ChosenMan = -1; c.Deeds.Did("make squad"); break;
                case "hold fire": c.Deeds.Did("order holdfire"); c.Deeds.Did("order holdfire"); break;
                default: Assert.Fail($"the check doesn't know step \"{id}\""); break;
            }
            for (var f = 0; f < 200 && t.On && t.At == at; f++) Frame(); // a step done at once stays a moment (leastSeconds)
            Assert.True(!t.On || t.At != at, $"step {at + 1} \"{id}\" did not pass");
        }
        Assert.False(t.On); Assert.Equal(1, c.Deeds.Times("tutorial done"));
    }

    /// <summary>A3 note 22: at 16x, a step that ends brings time back to 1x, and a pause then comes back to 1x, not 16x; also when the step ends while paused at 16x.</summary>
    [Fact]
    public void Time_goes_back_to_1x_when_a_step_ends_and_stays_after_a_pause()
    {
        using var war = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 2, Bugs: 0) { Colonies = 0 }); for (var i = 0; i < 20; i++) war.Step();
        var (c, t) = Context(war); using var held = t;
        var app = (PlayApp)RuntimeHelpers.GetUninitializedObject(typeof(PlayApp)); var was = typeof(PlayApp).GetField("_was", Any)!;
        var slow = typeof(PlayApp).GetMethod("SlowDown", Any)!; var pause = typeof(PlayApp).GetMethod("Pause", Any)!;
        void Frame() => slow.Invoke(app, [c]); void Pause() => pause.Invoke(app, [c]);

        c.Speed = 16; was.SetValue(app, 1f); t.Update(c, new PlayInput { Dt = 0.05f }); Assert.Equal("welcome", t.Now);
        t.Skip(false); Frame(); Assert.Equal(1f, c.Speed); Pause(); Assert.Equal(0f, c.Speed); Pause(); Assert.Equal(1f, c.Speed);
        // Paused at 16x when the step ends: unpausing gives 1x.
        c.Speed = 16; Pause(); Assert.Equal(16f, (float)was.GetValue(app)!); t.Skip(false); Frame(); Assert.Equal(0f, c.Speed); Pause(); Assert.Equal(1f, c.Speed);
    }
}
