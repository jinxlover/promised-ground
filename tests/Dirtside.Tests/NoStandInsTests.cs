using Dirtside.Assets;
using Dirtside.Crowd;
using Dirtside.Gore;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.2 (humans W5; the owner: "No placeholders going forward", all 14 stand-ins replaced; B4 stand-in 14): crash checks only, no graphics card, no game. No body a war
/// has is drawn from a stand-in made in code (a "generated:" model: boxes, CrowdInsect), nor said broken; every kind of soldier, every held thing, every piece of the kit and every
/// first-person file loads from its own model; every man's body has his own gore pieces (cut closed in raw flesh) and stump caps; no man's piece is built in code any more.
/// Buildings (WarYard boxes, names.json stand-ins) are NoStandInPlacesTests'. Seen failing once each (docs/reports/v012-humans.md).</summary>
public class NoStandInsTests
{
    private static readonly BattleData Data = BattleData.Load();
    private static string Models => Path.Combine(AssetFolder.Find(), "models");
    /// <summary>Every kind of soldier the crowd draws (CrowdPart RoleKinds and the officer), and the six bodies men are cut from.</summary>
    public static readonly string[] Soldiers = ["soldier_rifle", "soldier_gunner", "soldier_flame", "soldier_sergeant", "soldier_officer", "soldier_marksman", "soldier_shortgun", "soldier_launcher"];
    public static readonly string[] Bodies = ["soldier_rifle", "soldier_gunner", "soldier_flame", "soldier_sergeant", "soldier_officer", "worker"];
    public static readonly string[] Held = ["held_binoculars", "held_rank_bar", "held_bottle", "held_tube", "held_laser_rifle", "held_laser_gun", "held_laser_marksman", "held_laser_shortgun", "held_laser_pistol"];
    private static readonly string[] Pieces = ["arm_l", "arm_r", "leg_l", "leg_r", "head", "halves"];

    private static void Check(List<string> bad, string what, CrowdKind kind, List<string> said)
    {
        if (kind.Source.Model.Path.StartsWith("generated:", StringComparison.Ordinal)) bad.Add($"{what}: drawn as {kind.Source.Model.Path}");
        bad.AddRange(said.Where(s => s.Contains("BROKEN", StringComparison.Ordinal) || s.Contains("stand-in", StringComparison.Ordinal) || s.Contains("MISSING", StringComparison.Ordinal)).Select(s => $"{what}: {s}"));
        if (kind.Lods.Length == 0 || kind.Lods[0].Triangles == 0) bad.Add($"{what}: no triangles");
    }

    /// <summary>Every body in bodies.json (bugs, men, vehicles), the Sower, and every kind of soldier with his first person and legs.</summary>
    public static List<string> BodyProblems()
    {
        var bad = new List<string>();
        foreach (var k in Data.Kinds)
        {
            var said = new List<string>(); var bug = k.Side == "bugs";
            var kind = CrowdKind.Load(new KindInfo(k.Name, bug ? Side.Bugs : Side.Humans, false, k.Radius, k.Height, bug ? StandIn.Shells : ["standard"], bug ? Data.BugParts : []), said.Add);
            Check(bad, k.Name, kind, said);
            if (k.Name == "truck") { var s = new List<string>(); Check(bad, "the Sower", CrowdKind.Sower(new KindInfo("truck", Side.Humans, false, k.Radius, k.Height, [], []), s.Add), s); }
        }
        foreach (var n in Soldiers)
        {
            foreach (var ending in new[] { "", ".fp" })
            {
                var said = new List<string>(); Check(bad, n + ending, CrowdKind.Load(new KindInfo(n + ending, Side.Humans, false, 0.4f, 1.85f, ["standard"], []), said.Add), said);
            }
            if (!CrowdKind.SameBody.ContainsKey(n)) { var said = new List<string>(); Check(bad, n + ".legs", CrowdKind.Load(new KindInfo(n + ".legs", Side.Humans, false, 0.4f, 1.85f, ["standard"], []), said.Add), said); }
        }
        return bad;
    }

    /// <summary>The held things, the opened tool and every kit model: there, loading, made of triangles, never a box made in code.</summary>
    public static List<string> HeldProblems()
    {
        var bad = new List<string>(); var w = WorkLooks.Load(Path.Combine(AssetFolder.Find(), "anim", "work.json"), s => bad.Add("work.json: " + s));
        foreach (var name in Held.Append(w.ToolModel).Concat(w.Kit.Select(p => p.Model)).Distinct())
        {
            if (!File.Exists(Path.Combine(Models, name + ".glb"))) { bad.Add($"{name}.glb is missing"); continue; }
            var said = new List<string>(); Check(bad, name, CrowdKind.Load(new KindInfo(name, Side.Nobody, false, 0.5f, 0.5f, ["plain"], []), said.Add), said);
        }
        return bad;
    }

    /// <summary>Each man's body: a gore file with every piece, each cut closed in raw flesh (u below -0.5), and on his best two levels a stump cap for every piece.</summary>
    public static List<string> GoreProblems()
    {
        var bad = new List<string>();
        foreach (var body in Bodies)
        {
            var path = Path.Combine(Models, body + ".gore.glb"); if (!File.Exists(path)) { bad.Add($"{body}.gore.glb is missing"); continue; }
            var gore = GlbLoader.Load(path);
            foreach (var p in Pieces)
            {
                var node = gore.Nodes.FirstOrDefault(n => n.Name == p); if (node is null || node.Parts.Sum(x => x.Indices.Length) == 0) { bad.Add($"{body}.gore: no {p}"); continue; }
                if (!node.Parts.Any(x => x.Vertices.Any(v => v.Uv.X < -0.5f))) bad.Add($"{body}.gore {p}: its cut is open");
            }
            var kind = CrowdKind.Load(new KindInfo(body, Side.Humans, false, 0.4f, 1.85f, ["standard"], []), _ => { });
            for (var l = 0; l < Math.Min(2, kind.Lods.Length); l++)
                foreach (var p in Pieces)
                {
                    var bit = Array.IndexOf(kind.PartNames, p); if (bit < 0) { bad.Add($"{body}: no part {p}"); continue; }
                    if (!kind.Lods[l].Points.Any(x => x.Part == 16 + bit)) bad.Add($"{body} level {l}: no stump cap where {p} comes off");
                }
        }
        if (new PieceShapes().All.Any(s => s.Name.StartsWith("man_", StringComparison.Ordinal))) bad.Add("a man's piece is still built in code (PieceShapes)");
        return bad;
    }

    [Fact]
    public void No_body_of_a_war_is_drawn_as_a_stand_in() => None(BodyProblems());

    [Fact]
    public void Every_held_thing_and_kit_piece_is_its_own_model() => None(HeldProblems());

    [Fact]
    public void Every_man_has_his_own_gore_pieces_and_stumps() => None(GoreProblems());

    private static void None(List<string> bad) => Assert.True(bad.Count == 0, string.Join("\n", bad));
}
