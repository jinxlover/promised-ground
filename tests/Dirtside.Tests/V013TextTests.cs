using System.Numerics;
using System.Text.RegularExpressions;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.3, track text: does-it-crash-or-break checks only, each seconds long; how it reads is the owner's to see. Each was seen failing once (docs/reports/v013-text.md).</summary>
public class V013TextTests
{
    private sealed class Paper : IUi
    {
        public readonly List<string> Words = []; public readonly List<(Vector2 A, Vector2 B)> Segments = []; public Vector2 Size => new(1920, 1080);
        public void Figure(Vector2 at, float yaw, float tall, Vector4 colour) { }
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) => true; public void EndPanel() { } public void Text(string text, Vector4? colour = null, float size = 15) => Words.Add(text); public bool Button(string text, float width = 0) => false; public bool Toggle(string text, ref bool on) => false;
        public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false; public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false; public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) => Words.Add(text); public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { } public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) => Assert.True(float.IsFinite(a.X + a.Y + b.X + b.Y));
        public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { Assert.True(float.IsFinite(a.X + a.Y + b.X + b.Y)); Segments.Add((a, b)); } public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) => Assert.True(float.IsFinite(middle.X + middle.Y + radius + part)); public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) => Words.Add(text);
    }

    /// <summary>A battle seen from straight above, one pixel a quarter of a metre (as CommandTests), the camera's view as wide as asked.</summary>
    private sealed class Desk : IDisposable
    {
        public readonly BattleSim Sim = new(new BattleSetup(5, 300, 200, BattleField.Barrows(5), 6) { Gathered = true }); public readonly PlayContext C; public readonly Commands Hands; public readonly Paper Paper = new(); private readonly PlayInput _i = new() { Dt = 0.05f };
        public Desk(float view)
        {
            var camera = new OrbitCamera { ViewWidthMetres = view }; C = new PlayContext
            {
                Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = Sim, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = Sim, Camera = camera, Setup = new PlaySetup(), Begin = _ => { }, Quit = () => { }, Ground = p => Map(p),
                Pick = (p, within) => { var m = Map(p); var best = -1; var bd = within * 0.25; foreach (ref readonly var b in Sim.Bodies) { var d = Math.Sqrt((b.X - m.X) * (b.X - m.X) + (b.Z - m.Y) * (b.Z - m.Y)); if (b.Act != Act.Dead && d < bd) { bd = d; best = b.Id; } } return best; },
            }; Hands = new Commands(C);
        }
        public static Vector2 Map(Vector2 p) => (p - new Vector2(960, 480)) * 0.25f; public static Vector2 Pixel(float x, float z) => new(x * 4 + 960, z * 4 + 480);
        public GroupInfo[] Groups() { var g = new GroupInfo[200]; var n = Sim.CopyGroups(g.AsSpan()); return g[..n]; }
        public void Frame(Vector2 mouse, bool left = false, bool shift = false)
        {
            _i.Mouse = mouse; _i.Shift = shift; _i.LeftPressed = left && !_i.LeftDown; _i.LeftReleased = !left && _i.LeftDown; _i.LeftDown = left; _i.RightPressed = _i.RightReleased = _i.RightDown = false; _i.Pressed.Clear();
            Hands.Update(C, _i); Sim.Step(); Paper.Words.Clear(); Paper.Segments.Clear(); Hands.Draw(C, Paper);
        }
        public void Click(int group, bool shift) { var man = Sim.Bodies.ToArray().First(b => b.Act != Act.Dead && Sim.GroupOf(b.Id) == group); var at = Pixel((float)man.X, (float)man.Z); Frame(at, true, shift); Frame(at, false, shift); for (var i = 0; i < 4; i++) Frame(at); }
        public void Dispose() => Sim.Dispose();
    }

    private static readonly Regex Count = new(@"\d+ left|\d+ ?/ ?\d+|\d+ of \d+", RegexOptions.CultureInvariant);

    /// <summary>#18, #39: no squad tag or label says how many men it has, one squad in hand (the long label) or many (the short tags).</summary>
    [Fact]
    public void SquadTagsCarryNoCount()
    {
        using var d = new Desk(600); var squads = d.Groups().Where(g => g.Kind == GroupKind.Squad && g.Side == Side.Humans && g.Able > 0).Select(g => g.Number).Take(3).ToArray(); Assert.Equal(3, squads.Length);
        d.Click(squads[0], false); Assert.Contains(d.Paper.Words, w => w.Contains("Squad", StringComparison.Ordinal)); Assert.DoesNotContain(d.Paper.Words, w => Count.IsMatch(w));
        d.Click(squads[1], true); d.Click(squads[2], true); Assert.Equal(3, d.Hands.Chosen.Count); Assert.Contains(d.Paper.Words, w => w.StartsWith($"{squads[2] + 1}: ", StringComparison.Ordinal)); Assert.DoesNotContain(d.Paper.Words, w => Count.IsMatch(w));
    }

    /// <summary>#20: close in, a squad's line to a far place is short (rts.leadReach of the view) and ends at the place.</summary>
    [Fact]
    public void OrderLinesStayShortCloseIn()
    {
        const float view = 50; using var d = new Desk(view); var g = d.Groups().First(x => x.Kind == GroupKind.Squad && x.Side == Side.Humans && x.Able > 0); d.Click(g.Number, false);
        var to = new Vector2(g.X > 0 ? g.X - 110 : g.X + 110, g.Z); d.Sim.Give(new Order(OrderKind.Move, g.Number, to.X, to.Y)); d.Frame(new Vector2(5, 5)); d.Frame(new Vector2(5, 5));
        var now = d.Groups().First(x => x.Number == g.Number); var target = new Vector2(now.ToX, now.ToZ); Assert.True(Vector2.Distance(new(now.X, now.Z), target) > view, "the squad isn't far from where it goes");
        Assert.NotEmpty(d.Paper.Segments); var reach = view * InterfaceData.Now.Rts.LeadReach + 0.05f;
        foreach (var (a, b) in d.Paper.Segments) Assert.True(Vector2.Distance(a, b) <= reach, $"a line {Vector2.Distance(a, b):0} m long in a view {view} m wide");
        Assert.Contains(d.Paper.Segments, s => Vector2.Distance(s.B, target) < 0.05f);
    }

    /// <summary>#19: the aim's one line; #43: the rules' words for a squad that shoots.</summary>
    [Fact]
    public void AimAndWarningWords()
    {
        Assert.Equal("12 s", Commands.AimWords(12.3f, true, false)); Assert.Equal("12 s, unseen", Commands.AimWords(12.3f, false, false)); Assert.Equal("Ours inside", Commands.AimWords(12, true, true));
        Assert.Equal("Next", Commands.AimWords(-1, true, false)); Assert.Equal("Next, unseen", Commands.AimWords(-1, false, false)); Assert.Equal("0 s", Commands.AimWords(float.NaN, true, false)); Assert.Equal("999 s", Commands.AimWords(1e9f, true, false));
        foreach (var w in (string[])["Firing", "Attacking, firing", "On watch, firing"]) Assert.True(Commands.Fires(w), w);
        foreach (var w in (string[])["Holding", "Digging in", "Moving", "Attacking", "On watch", ""]) Assert.False(Commands.Fires(w), w);
    }
}
