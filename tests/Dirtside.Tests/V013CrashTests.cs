using System.Numerics;
using System.Reflection;
using Dirtside.Audio;
using Dirtside.Live;
using Dirtside.Places;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.3, final pass: the window side's one crash check (the owner: only test for things that crash or break the program). One small war driven by the real hands,
/// each changed behaviour once: Home with the build list open (#1), a transport's map sign clicked (#3), a known Warren chosen and its floors stepped (#7), and the mixer under a
/// barrage's load (#36, #46). The rules side is Dirtside.Sim.Tests.V013CrashTests. The top bar under the wheel (#4) lives in the window's Ui, which needs the graphics card.</summary>
public class V013CrashTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private sealed class Paper : IUi
    {
        public Vector2 Size => new(1920, 1080);
        public void Call(string name) { } public void Call(string name, Vector2 at, Vector2 size) { } public bool Button(string text, float width = 0) => false;
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) => true; public void EndPanel() { } public void Text(string text, Vector4? colour = null, float size = 15) { }
        public bool Toggle(string text, ref bool on) => false; public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false; public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false;
        public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) => Assert.True(float.IsFinite(at.X + at.Y), $"\"{text}\" drawn at NaN");
        public bool Icon(string name, Vector2 at, float size, Vector4? tint = null) => true;
        public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { } public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { }
        public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) { }
    }

    [Fact]
    public void The_hands_and_the_mixer_take_every_v013_change()
    {
        using var sim = BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1000, Squads: 2, Bugs: 0, Stock: 10) { Colonies = 0 },
            BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = 1, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0 }));
        for (var t = 0; t < 20; t++) sim.Step();
        Assert.True(sim.Building(sim.War.Ours, out var ship)); var home = new Vector2(ship.X, ship.Z); var mid = new Vector2(900, 500); Vector2? went = null; var camera = new OrbitCamera { ViewWidthMetres = 300 };
        var c = new PlayContext
        {
            Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = sim, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = sim, Camera = camera, Setup = new PlaySetup(),
            Begin = _ => { }, Quit = () => { }, Ground = m => home + new Vector2(200, 200) + (m - mid) * 0.25f, Pick = (_, _) => -1, Go = (at, _) => went = at,
        };
        var hand = new PlayCamera(camera, (_, _) => 0f, 2000) { Under = _ => null }; var input = new PlayInput { Dt = 0.05f }; var paper = new Paper(); IMarks? marks = null;
        using var sight = new WarSight(c); using var bar = new WarBar(c); using var hands = new Commands(c) { CameraHand = hand }; var floors = new CutAwayKeys(c);
        var mouse = mid; void Frame(bool press = false, bool release = false, params string[] keys)
        {
            input.Mouse = mouse; input.Pressed.Clear(); input.Pressed.AddRange(keys); input.OverPanel = false; input.LeftPressed = press; input.LeftDown = press; input.LeftReleased = release;
            sight.Update(c, input); bar.Update(c, input); if (marks is not null) c.Marks = marks; hands.Update(c, input); floors.Update(c, input); bar.Draw(c, paper); hands.Draw(c, paper); sim.Step();
        }

        // #1: Home with the build list open goes to the ship.
        Frame(); Frame(keys: c.Map["build"]); Frame(); Assert.True(c.BarOpen, "the build list didn't open");
        went = null; Frame(keys: c.Map["ship"]); Assert.True(went is { } h && Vector2.Distance(h, home) < 1, $"Home with the list open went to {went}"); Frame(keys: "Escape"); c.BarOpen = false;

        // #3: a cargo truck's sign under the mouse, clicked: the truck is in hand.
        var truckKind = Enumerable.Range(0, sim.Kinds.Count).FirstOrDefault(k => sim.Kinds[k].Name == "truck", -1); var truck = -1;
        foreach (ref readonly var b in sim.Bodies) if (b.Kind == truckKind && b.Side == Side.Humans && (int)b.Role == 15 && b.Look != 1 && b.Act != Act.Dead && sim.GroupOf(b.Id) < 0) { truck = b.Id; break; }
        Assert.True(truck >= 0, "no cargo truck in the war"); // the CX-12 the war starts with
        {
            var m = (WarMarks)Activator.CreateInstance(typeof(WarMarks), true)!; typeof(WarMarks).GetMethod("Put", Any)!.Invoke(m, [false, 0f, 0f, -1, true, truck]); typeof(WarMarks).GetMethod("JoinNow", Any)!.Invoke(m, [800f, 2f]); marks = m;
            mouse = Vector2.Zero; Assert.Equal(1, m.TrucksUnder(mouse, [])); Frame(press: true); Frame(release: true); mouse = mid; Assert.Contains(truck, hands.Trucks.ToArray()); marks = null; c.Marks = null; Frame(keys: "Escape");
        }

        // #7: a Warren made known beside the ship is chosen by the hands' rule; Floor up and down step within its floors.
        var war = typeof(BattleSim).GetField("_w", Any)!.GetValue(sim)!; var place = typeof(BattleSim).GetMethods(Any).Single(x => x.Name == "Place" && x.GetParameters().Length == 5);
        var warrenKind = sim.Data.Buildings.ToList().FindIndex(k => k.Name == "warren_mid"); var wpos = home + new Vector2(120, 60);
        var warren = place.Invoke(sim, [warrenKind, wpos.X, wpos.Y, 0.3f, 1f])!; warren.GetType().GetField("Known", Any)!.SetValue(warren, true); var number = (int)warren.GetType().GetField("Number", Any)!.GetValue(warren)!;
        Frame(); Assert.Equal(number, Commands.Warren(c, wpos)); c.ChosenBuilding = number; Frame();
        Assert.True(sim.Building(number, out var wn) && wn.Floors > 0, "the Warren has no floors");
        for (var k = 0; k < wn.Floors + 3; k++) Frame(keys: c.Map["floorup"]); Assert.Equal(wn.Floors, CutAway.Steps);
        for (var k = 0; k < 2 * wn.Floors + 3; k++) Frame(keys: c.Map["floordown"]); Assert.Equal(-wn.Floors, CutAway.Steps);
        _ = war;

        // #36, #46: the mixer under a barrage: volleys merged, far shells, the voices capped, nothing throws, the output stays finite.
        var s = new float[SoundBank.Rate / 2]; s[0] = 1f; for (var i = 1; i < 64; i++) s[i] = 0.5f;
        var mixer = new Mixer(new SoundBank(SoundTable.Groups().ToDictionary(g => g, _ => new[] { s })), []) { Live = true }; var ears = new Listener(Vector3.Zero, Vector3.UnitZ, 0f); mixer.Seek(0f, ears);
        var defs = SoundTable.Weapons.Values.Select(x => x.Shot).Concat(SoundTable.Munitions.Values).ToArray(); var rng = new Random(3); var block = new float[Mixer.Block * 2];
        for (var step = 0; step < 40; step++)
        {
            for (var k = 0; k < 150; k++) mixer.Add(new Cue(defs[rng.Next(defs.Length)], mixer.SceneTime, new Vector3(rng.NextSingle() * 2000 - 1000, 0, rng.NextSingle() * 2000 - 1000), step * 1000 + k, "load"));
            for (var r = 0; r < 4; r++) { mixer.Render(block, 1f, ears); foreach (var v in block) Assert.True(float.IsFinite(v), "the mixer's output went to NaN"); }
            Assert.True(mixer.ActiveVoices <= Mixer.MaxVoices, $"{mixer.ActiveVoices} voices");
        }
    }
}
