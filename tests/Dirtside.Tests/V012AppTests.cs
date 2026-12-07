using Dirtside.Play;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.2 (app): crash and break checks only, each seconds long (docs/reports/v012-app.md). A model error doesn't lower the graphics, a card failure does and
/// keeps the player's own to put back; the frame budget caps fast time's ticks; a Hive kill reads won; the new settings survive a save and a load. Each seen failing once.</summary>
public class V012AppTests
{
    [Fact]
    public void A_model_error_keeps_the_graphics_and_a_card_failure_lowers_them()
    {
        var high = new PlaySettings(Quality: "high", FullScreen: true, RenderScale: 1);
        var s = high; Assert.Null(PlayApp.Before(ref s, null)); Assert.Equal("high", s.Quality); // a model error leaves no mark (Trouble unmarks for all but the card's)
        s = high; Assert.Null(PlayApp.Before(ref s, "start")); Assert.Equal("high", s.Quality); // one start that ended without a word
        Assert.False(PlainTrouble.IsCards(new InvalidDataException("bug_porter.glb: a part the game doesn't know")));
        s = high; Assert.NotNull(PlayApp.Before(ref s, "card")); Assert.Equal("low", s.Quality); Assert.False(s.FullScreen); Assert.Equal(new GraphicsWas("high", 1, true), s.Earlier); // kept, to put back
        Assert.NotNull(PlayApp.Before(ref s, "card")); Assert.Null(s.Earlier); Assert.Equal("low", s.Quality); // the card failed twice: Low stays
    }

    [Fact]
    public void The_frame_budget_caps_the_ticks()
    {
        Assert.InRange(PlayApp.Budget, 20, 32); // data/interface.json app.frameBudgetMs, about 25-30 ms
        Assert.True(PlayApp.TicksInBudget(1.2, 400) < 400, "a frame of fast time still runs every tick asked for");
        Assert.True(PlayApp.TicksInBudget(1.2, 400) * 1.2 <= PlayApp.Budget + 1.2);
        Assert.Equal(1, PlayApp.TicksInBudget(500, 400)); // a slow tick: one a frame, never none
    }

    [Fact]
    public void A_Hive_kill_reads_won()
    {
        Assert.Equal("The Hive has fallen", PlayApp.EndWords(BattleEnd.Won)); Assert.Equal("The ship has fallen", PlayApp.EndWords(BattleEnd.Lost));
        Assert.Contains("said so", PlayApp.EndWords(BattleEnd.SaidWon));
    }

    [Fact]
    public void The_settings_survive_a_save_and_a_load()
    {
        var file = Path.Combine(Path.GetTempPath(), $"dirtside-v012app-{Environment.ProcessId}.json");
        try
        {
            var s = new PlaySettings(Quality: "low") { UiSize = 1.25f, Brightness = 1.3f, Vsync = false, FrameLimit = 144, MasterVolume = 0.7f, InterfaceVolume = 0.4f, AmbienceVolume = 0.2f, QuietBehind = true, Colours = "redGreen", Earlier = new GraphicsWas("high", 0.85f, true), CardFails = 1 };
            s.Save(file); var back = PlaySettings.Load(file);
            Assert.Equal(s, back);
            var odd = s with { UiSize = 9, Brightness = float.NaN, FrameLimit = 77, Colours = "pink" }; odd.Save(file); back = PlaySettings.Load(file);
            Assert.Equal((1.5f, 1f, 0, "usual"), (back.UiSize, back.Brightness, back.FrameLimit, back.Colours)); // a hand-edited file comes back inside the limits
        }
        finally { File.Delete(file); }
    }
}
