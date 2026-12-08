using Dirtside.Play;

namespace Dirtside.Tests;

/// <summary>v0.1.2, final pass: the window side's one crash check. The menu has no battle modes left (the owner: "New battle" and "Play this battle" go, no tutorial in v0.1.2):
/// no page leads to them and no button names them. The rules side is Dirtside.Sim.Tests.V012CrashTests.</summary>
public class V012CrashTests
{
    [Fact]
    public void The_menu_has_no_battle_modes()
    {
        Assert.Equal(["None", "NewWar", "Load", "Save", "Graphics", "Sound", "Keys", "Credits", "Book"], Enum.GetNames<PlayMenu.Page>());
        var play = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Dirtside", "Play");
        foreach (var file in Directory.GetFiles(play, "*.cs"))
        {
            var code = string.Join(Environment.NewLine, File.ReadLines(file).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal))); // comments may name what went
            foreach (var gone in (string[])["\"New battle\"", "\"Play this battle\"", "\"Tutorial\"", "\"New war\""]) Assert.False(code.Contains(gone, StringComparison.OrdinalIgnoreCase), $"{Path.GetFileName(file)} still says {gone}");
        }
    }
}
