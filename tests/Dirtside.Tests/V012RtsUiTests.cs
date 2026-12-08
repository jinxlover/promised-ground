using System.Numerics;
using Dirtside.Play;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>v0.1.2 (rtsui): crash and break checks only, each seconds long (docs/reports/v012-rtsui.md). Every job has hover words; a small-map click with attack armed gives an
/// attack-move; many squads from one click get distinct places, facing the way they go; the edge-pan lock lets go on Esc (the menu); the shade and the line make no garbage.
/// Each seen failing once.</summary>
public class V012RtsUiTests
{
    private static string Repo() { var d = AppContext.BaseDirectory; while (!File.Exists(Path.Combine(d, "Dirtside.sln"))) d = Path.GetDirectoryName(d)!; return d; }

    [Fact]
    public void Every_job_has_hover_words()
    {
        var words = HoverLabel.JobWords(InterfaceData.Read(File.ReadAllText(Path.Combine(Repo(), "data", "interface.json"))));
        foreach (var job in Enum.GetValues<BodyJob>()) if (job != BodyJob.None) Assert.False(string.IsNullOrWhiteSpace(words[(int)job]), $"data/interface.json jobs has no words for {job}");
        Assert.Equal("Hauling iron", HoverLabel.Fill(words[(int)BodyJob.Carrying], "Iron", "")); Assert.Equal("Crew: Ore Mine", HoverLabel.Fill(words[(int)BodyJob.Crew], "", "Ore Mine"));
    }

    [Fact]
    public void A_small_map_click_with_attack_armed_gives_an_attack_move()
    {
        Assert.Equal((OrderKind.Attack, false), Commands.MapOrder(true, OrderKind.Attack, false, false));
        Assert.Equal((OrderKind.Attack, true), Commands.MapOrder(true, OrderKind.Attack, true, false)); // Shift queues it
        Assert.Equal((OrderKind.Move, false), Commands.MapOrder(false, OrderKind.Attack, false, false)); // nothing armed: a plain move
        Assert.Equal((OrderKind.Move, true), Commands.MapOrder(false, OrderKind.Move, true, false));
        Assert.Equal((OrderKind.Move, false), Commands.MapOrder(true, OrderKind.FireMission, false, false)); // a fire mission is no walking order
    }

    [Fact]
    public void Many_squads_from_one_click_take_distinct_places_facing_the_way_they_go()
    {
        Span<(Vector2 A, Vector2 B)> line = stackalloc (Vector2, Vector2)[3]; ReadOnlySpan<float> widths = [12, 20, 8];
        var from = new Vector2(0, 0); var to = new Vector2(100, 40); Assert.Equal(3, SquadLine.Lay(from, to, widths, 6, line)); var way = Vector2.Normalize(to - from);
        for (var i = 0; i < 3; i++)
        {
            var d = line[i].B - line[i].A; Assert.Equal(widths[i], d.Length(), 2); var face = Vector2.Normalize(new Vector2(-d.Y, d.X)); Assert.True(Vector2.Dot(face, way) > 0.99f, "a squad faces off the way it goes");
            for (var j = 0; j < i; j++) Assert.True(Vector2.Distance((line[i].A + line[i].B) / 2, (line[j].A + line[j].B) / 2) >= (widths[i] + widths[j]) / 2 + 5.9f, "two squads stand on one another");
        }
        var across = new Vector2(-way.Y, way.X); for (var i = 1; i < 3; i++) Assert.True(Vector2.Dot((line[i].A + line[i].B) / 2 - (line[i - 1].A + line[i - 1].B) / 2, across) > 0, "squads cross over each other's way");
        Assert.True(Vector2.Distance((line[0].B + line[2].A) / 2, to) < 1, "the line isn't round the click");
    }

    [Fact]
    public void The_edge_pan_lock_lets_go_on_Esc_the_menu_and_another_window()
    {
        Assert.True(EdgeLock.Wanted(atWar: true, edgePan: true, focused: true, menuOpen: false, caught: false, scripted: false));
        Assert.False(EdgeLock.Wanted(true, true, true, menuOpen: true, false, false)); // Esc opens the menu
        Assert.False(EdgeLock.Wanted(true, true, focused: false, false, false, false)); // Alt+Tab
        Assert.False(EdgeLock.Wanted(true, edgePan: false, true, false, false, false)); // the player turned edge panning off
        Assert.False(EdgeLock.Wanted(atWar: false, true, true, false, false, false));
        using var lockNow = new EdgeLock(); lockNow.Keep(null, true); Assert.False(lockNow.Held); lockNow.Free(); // no window: nothing held, nothing breaks
    }

    [Fact]
    public void The_shade_and_the_line_make_no_garbage()
    {
        const int side = IWar.SeenSide; var seen = new byte[side * side]; var shade = new byte[side * side]; for (var i = 0; i < seen.Length; i += 3) seen[i] = 255;
        Func<float, float, bool> watched = static (x, z) => x > 0; var look = new SightLook(); Span<(Vector2 A, Vector2 B)> line = stackalloc (Vector2, Vector2)[8]; ReadOnlySpan<float> widths = [10, 10, 10, 10];
        WarSight.ShadeInto(seen, shade, 1000, watched, look); SquadLine.Lay(Vector2.Zero, Vector2.One * 50, widths, 6, line);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var n = 0; n < 4; n++) { WarSight.ShadeInto(seen, shade, 1000, watched, look); SquadLine.Lay(Vector2.Zero, Vector2.One * 50, widths, 6, line); _ = Commands.MapOrder(true, OrderKind.Attack, false, false); }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(0, shade[side * 10 + 1]); // never seen stays dark
        var dimmed = shade[side * 3 + 3]; var near = shade[side * 3 + side - 4]; Assert.True(dimmed is > 0 and < 255, "land seen before is not dimmed"); Assert.Equal(255, near);
    }
}
