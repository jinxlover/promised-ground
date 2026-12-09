using System.Numerics;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

/// <summary>The balance panel played without a window: a pretend interface notes what was drawn and answers like a player would.</summary>
public sealed class SettingsTests : IDisposable
{
    private sealed class Pretend : IUi
    {
        public readonly List<string> Drawn = []; public readonly Dictionary<string, float> Sliders = []; public string? Click; public readonly Dictionary<string, float> Drag = []; public readonly Dictionary<string, string> Type = [];
        public Vector2 Size => new(1600, 900);
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) { Drawn.Add(title); return true; }
        public void EndPanel() { }
        public void Text(string text, Vector4? colour = null, float size = 15) => Drawn.Add(text);
        public bool Button(string text, float width = 0) { Drawn.Add(text); if (Click != text) return false; Click = null; return true; }
        public bool Toggle(string text, ref bool on) { if (Click != text) return false; Click = null; on = !on; return true; }
        public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) { Drawn.Add(text); Assert.InRange(value, least - 0.001f, most + 0.001f); Sliders[id] = value; if (!Drag.Remove(id, out var v)) return false; value = v; return true; }
        public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) { for (var i = 0; i < names.Length; i++) if (Click == names[i]) { Click = null; chosen = i; return true; } return false; }
        public bool TextBox(string id, ref string text, float width = 0) { if (!Type.Remove(id, out var t)) return false; text = t; return true; }
        public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) => Drawn.Add(text);
        public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { } public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { }
        public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) { }
    }

    private sealed class Battle(BattleSim s) : ICommanded, IChanging
    {
        public BattleData Data => s.Data; public void Change(BattleData to) => s.Change(to); public void Step() => s.Step(); public long Tick => s.Tick; public IReadOnlyList<KindInfo> Kinds => s.Kinds; public IReadOnlyList<string> Items => s.Items; public ReadOnlySpan<BodyView> Bodies => s.Bodies; public ReadOnlySpan<PlaceView> Places => s.Places;
        public ReadOnlySpan<Happening> Happenings => s.Happenings; public float Ground(double x, double z) => s.Ground(x, z); public double HalfSize => s.HalfSize; public ulong Seed => s.Seed; public void Give(in Order order) { } public int CopyGroups(Span<GroupInfo> into) => 0; public int GroupOf(int body) => -1; public FireGuess Guess(in Order fire) => default;
    }

    private readonly string _home = Path.Combine(Path.GetTempPath(), "dirtside-test-" + Guid.NewGuid().ToString("N")), _was = SettingsState.Usual; private readonly Func<string, bool> _copy = SettingsClipboard.Copy; private string _copied = ""; private PlaySetup? _wanted;
    public SettingsTests() { SettingsState.Usual = _home; SettingsClipboard.Copy = t => { _copied = t; return true; }; }
    public void Dispose() { SettingsState.Usual = _was; SettingsClipboard.Copy = _copy; if (Directory.Exists(_home)) Directory.Delete(_home, true); }

    private PlayContext Context(PlaySetup setup) => new() { Live = null!, Battle = new Battle(new BattleSim(new BattleSetup(setup.Seed, setup.Bugs, setup.Men, BattleField.Barrows(setup.Seed), 3) { Gathered = true, Data = setup.Data is { } d ? BattleData.Load(d) : null })), Camera = new OrbitCamera(), Ground = _ => null, Pick = (_, _) => -1, Begin = s => _wanted = s, Setup = setup, Quit = () => { } };

    [Fact]
    public void ChangeCompareResetSaveLoadAndStartAgain()
    {
        var c = Context(new PlaySetup(5, 900, 120)); var data = (IChanging)c.Battle; var own = BattleData.Load(); var ui = new Pretend(); var p = new SettingsPart(c) { Open = false };
        void Frame(string? click = null, string? held = null) { var i = new PlayInput { Dt = 0.05f }; if (held is not null) i.Held.Add(held); p.Update(c, i); ui.Click = click; ui.Drawn.Clear(); ui.Sliders.Clear(); p.Draw(c, ui); Assert.Null(ui.Click); p.Update(c, new PlayInput { Dt = 0.05f, Held = { held ?? "" } }); c.Battle.Step(); p.OnTick(c); }
        var key = new PlayInput(); key.Pressed.Add("F1"); p.Update(c, key); Assert.True(p.Open); Assert.Empty(key.Pressed);

        // A number, at once; held back while comparing; and its arrow.
        Frame("Weapons"); ui.Drag["weapons.rifle.damage"] = 54; Frame(); Assert.Equal(54, data.Data.Rifle.Damage); Frame(); Assert.Equal(54, ui.Sliders["weapons.rifle.damage"]); Frame(null, "F2"); Assert.Equal(own.Rifle.Damage, data.Data.Rifle.Damage); Frame(); Assert.Equal(54, data.Data.Rifle.Damage);
        // A handle moves many on top of it, and its list says how.
        ui.Drag["handle guns"] = 200; Frame(); Assert.Equal(108, data.Data.Rifle.Damage); Assert.Equal(own.Gun.Damage * 2, data.Data.Gun.Damage); Frame("+"); Frame(); Assert.Contains("    Rifle damage: 27 -> 108", ui.Drawn); ui.Drag["handle guns"] = 100; Frame(); Assert.Equal(54, data.Data.Rifle.Damage);
        // What needs a new battle waits and says so.
        Frame("Battle size"); ui.Drag["tactics.squads.size"] = 8; Frame(); Frame(); Assert.Equal(own.Squads.Size, data.Data.Squads.Size); Assert.Equal(1, p.Waiting); Assert.Contains("1 change needs a restart.", ui.Drawn);
        // Search finds it in any tab. Copy says it in words.
        ui.Type["find"] = "rifle dam"; Frame(); Frame(); Assert.Equal("weapons.rifle.damage", ui.Sliders.Keys.First(k => !k.StartsWith("handle"))); Assert.DoesNotContain("weapons.gun.damage", ui.Sliders.Keys); Frame("Clear"); Frame("Copy my changes"); Assert.Contains("Rifle damage: 27 -> 54", _copied); Assert.Contains("Soldiers in a squad: 11 -> 8", _copied);

        // Saved, all reset, loaded again.
        Frame("Save as..."); ui.Type["save name"] = "Loud: rifles"; ui.Type["save note"] = "for Tuesday"; Frame(); Frame("Save"); var file = Assert.Single(Directory.GetFiles(Path.Combine(_home, "presets"))); Assert.EndsWith("Loud- rifles.json", file); Assert.DoesNotContain("weapons.gun.damage", File.ReadAllText(file));
        Frame("Reset all"); Frame("Yes, reset all"); Assert.Equal(own.Rifle.Damage, data.Data.Rifle.Damage); Assert.Empty(p.State.Changed); Frame("Load"); Frame(); Assert.Contains(ui.Drawn, d => d.EndsWith("for Tuesday")); Frame("Loud- rifles"); Assert.Equal(54, data.Data.Rifle.Damage);
        Frame("Weapons"); Frame("Reset this tab"); Assert.Equal(own.Rifle.Damage, data.Data.Rifle.Damage); Frame("Battle size"); ui.Drag["weapons.rifle.damage"] = 60; Frame("Weapons"); Frame(); Assert.Equal(60, data.Data.Rifle.Damage);

        // Again with these: same seed, the new battle has them all, and the panel remembers.
        Frame("Start again with these"); Assert.NotNull(_wanted); Assert.Equal(5ul, _wanted!.Seed); p.Dispose(); var c2 = Context(_wanted); var d2 = ((IChanging)c2.Battle).Data; Assert.Equal(60, d2.Rifle.Damage); Assert.Equal(8, d2.Squads.Size);
        var p2 = new SettingsPart(c2); Assert.Equal(0, p2.Waiting); Assert.Equal(60, ((IChanging)c2.Battle).Data.Rifle.Damage); Assert.Equal(8, ((IChanging)c2.Battle).Data.Squads.Size); var last = SettingsState.LastUsed(new PlaySetup(9)); Assert.Equal((9ul, _wanted.Bugs, _wanted.Men), (last.Seed, last.Bugs, last.Men)); Assert.Equal(60, BattleData.Load(last.Data!).Rifle.Damage);
    }

    [Fact]
    public void CountsAddUp()
    {
        using var s = new BattleSim(new BattleSetup(5, 900, 120, BattleField.Barrows(5), 4) { Gathered = true }); var k = new SettingsCounts(); for (var i = 0; i < 2400 && !(i >= 600 && s.Tally.ByRounds > 80); i++) { s.Step(); k.Tick(s); } // v0.1.5: stops once enough have fallen to count (it ran 2,400 ticks)
        Assert.Equal(s.Tally.BugsLost, k.Bugs.Sum()); Assert.Equal(s.Tally.MenLost, k.Men.Sum()); Assert.Equal(s.Tally.BugsLost + s.Tally.MenLost, k.Lost.Sum()); var rounds = k.Bugs[(int)SettingsCounts.Cause.Rifles] + k.Bugs[(int)SettingsCounts.Cause.MachineGuns] + k.Bugs[(int)SettingsCounts.Cause.Bled];
        Assert.True(rounds > 50 && Math.Abs(rounds - s.Tally.ByRounds) <= 2 + s.Tally.ByRounds / 50, $"{rounds} by rounds, the rules say {s.Tally.ByRounds}"); Assert.True(Math.Abs(k.Bugs[(int)SettingsCounts.Cause.CloseUp] - s.Tally.ByBlade) <= 3 + s.Tally.ByBlade / 10, $"{k.Bugs[(int)SettingsCounts.Cause.CloseUp]} close up, the rules say {s.Tally.ByBlade}"); Assert.True(k.Shells > 0 && k.Bombs > 0);
    }
}
