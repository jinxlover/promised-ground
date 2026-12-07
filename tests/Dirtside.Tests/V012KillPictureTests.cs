using System.Numerics;
using Dirtside.Crowd;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.2 kills W3 (B7 4, the window's side): does-it-break checks only, no graphics card. Every fighting bug kind loads with a kill clip for each of its moves, each
/// as long as kills.json says (the rules' beats and the clip agree), and stays under 256 clips (clip numbers are bytes); the two kill marks load as models; a held man is placed at
/// the bug's hold, facing it; the stump caps rule's C# twin shows a cap only with its limb gone. Each was seen failing once (docs/reports/v012-kills.md).</summary>
public class V012KillPictureTests
{
    private static readonly BattleData Data = BattleData.Load();
    public static TheoryData<string> Fighters() { var t = new TheoryData<string>(); foreach (var k in Data.Kills.Moves!.Select(m => m.Bug).Where(b => b.Length > 0).Distinct()) t.Add(k); return t; }

    [Theory, MemberData(nameof(Fighters))]
    public void Every_fighting_bug_loads_its_kill_clips_as_long_as_its_moves(string name)
    {
        var k = Data.Kinds.First(x => x.Name == name); var said = new List<string>();
        var kind = CrowdKind.Load(new KindInfo(name, Side.Bugs, false, k.Radius, k.Height, StandIn.Shells, Data.BugParts), said.Add);
        Assert.DoesNotContain(said, s => s.Contains("BROKEN", StringComparison.Ordinal)); Assert.True(kind.Clips.Length < 256, $"{name}: {kind.Clips.Length} clips");
        foreach (var m in Data.Kills.Moves!.Where(m => m.Bug == name))
        {
            Assert.True(kind.Source.Extra.TryGetValue("kill_" + m.Name, out var c), $"{name}: no clip for {m.Name}");
            Assert.InRange(kind.Clips[c].Length, m.Length - 0.034f, m.Length + 0.034f);
        }
    }

    [Fact]
    public void The_marks_load_the_hold_faces_the_bug_and_a_cap_shows_only_with_its_limb_gone()
    {
        foreach (var file in (string[])["resin_boots", "paste_gob"]) { var said = new List<string>(); var m = CrowdKind.Load(new KindInfo(file, Side.Nobody, false, 0.4f, 0.4f, ["plain"], []), said.Add); Assert.DoesNotContain(said, s => s.Contains("BROKEN", StringComparison.Ordinal)); Assert.False(m.Source.Model.Path.StartsWith("generated:", StringComparison.Ordinal)); }
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.7f); var (at, faces) = CrowdPart.HoldPlace(new Vector3(10, 2, -4), turn, 1.1f, 1.5f, 0.4f, -0.3f);
        var want = new Vector3(10, 2, -4) + Vector3.Transform(new Vector3(1.5f, 0.4f, -0.3f) * 1.1f, turn); Assert.True(Vector3.Distance(at, want) < 1e-4f, $"{at} not {want}");
        var ahead = Vector3.Transform(Vector3.UnitX, faces); var bugAhead = Vector3.Transform(Vector3.UnitX, turn); Assert.True(Vector3.Dot(ahead, bugAhead) < -0.999f, "he doesn't face the bug");
        Assert.True(CrowdPart.LostPoint(3, 1 << 3)); Assert.False(CrowdPart.LostPoint(3, 0)); Assert.True(CrowdPart.LostPoint(16 + 3, 0)); Assert.False(CrowdPart.LostPoint(16 + 3, 1 << 3)); Assert.False(CrowdPart.LostPoint(255, 0xFFFF));
        Assert.Equal(Data.Kills.Moves!.Length + 1, KillClips.KnockBase); Assert.Contains("killed_tunnel_tear", KillClips.Men); Assert.Contains("killed_burning", KillClips.Men); Assert.Contains("torn_lower", KillClips.Men);
    }
}
