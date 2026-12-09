using Dirtside.Crowd;
using Dirtside.Play;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 4 contracts (C0), crash checks only: the soldiers' one parts list loads, the tank stand-ins bake, the gore and music settings are kept and clamped.</summary>
public class B4ContractsTests
{
    [Theory, InlineData("howitzer_tank"), InlineData("battle_tank")]
    public void The_tank_stand_ins_bake(string name)
    {
        var kind = CrowdKind.Load(new KindInfo(name, Side.Humans, false, 3.6f, 3.4f, [], []), _ => { });
        Assert.True(kind.Lods[0].Triangles > 0);
    }

    [Fact]
    public void Gore_and_music_are_kept_and_clamped()
    {
        var file = Path.Combine(Path.GetTempPath(), "b4-play-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            Assert.Equal((2, 0.6f), (new PlaySettings().Gore, new PlaySettings().MusicVolume));
            new PlaySettings { Gore = 1, MusicVolume = 0.25f }.Save(file); var back = PlaySettings.Load(file); Assert.Equal((1, 0.25f), (back.Gore, back.MusicVolume));
            new PlaySettings { Gore = 7, MusicVolume = 3 }.Save(file); back = PlaySettings.Load(file); Assert.Equal((2, 1f), (back.Gore, back.MusicVolume));
        }
        finally { File.Delete(file); }
    }
}
