using System.Numerics;
using System.Text.Json;
using Dirtside.Anim;
using Dirtside.Assets;
using Dirtside.Crowd;
using Dirtside.Sim;
using Xunit;
using Xunit.Abstractions;

namespace Dirtside.Tests;

/// <summary>
/// B11 step 2 (v0.1.2, every man's moves from Mixamo, tools/blender/mixamo_clips.py): crash checks only. Every act the rules give a man has its own
/// clip (none falls back to the idle), moving clips carry their speed (Mixamo's walks come in place), a soldier has his crouched walk, his low-stance
/// fire and reload and the moves between stances, deaths carry the body at most 1 m, loops close, and every move in tools/mixamo/clips.json was
/// written for every man. Each was seen failing once (docs/reports/v012-mixamo.md).
/// </summary>
public class B11ClipTests(ITestOutputHelper output)
{
    private static readonly string[] Soldiers = ["soldier_rifle", "soldier_gunner", "soldier_flame", "soldier_sergeant"];
    // The acts the rules give each (BattleSim.Men.cs, War.Haul.cs, War.Medics.cs, Household*.cs; B11 critic 2c).
    private static readonly Act[] SoldierActs = [Act.Idle, Act.Walk, Act.Run, Act.Crawl, Act.TakeCover, Act.Aim, Act.Fire, Act.Reload, Act.Throw, Act.Strike, Act.Work, Act.Lift, Act.Carry, Act.Emerge, Act.Flinch, Act.Wounded, Act.Dead, Act.Ride, Act.Dig, Act.SetDown, Act.CrateLift, Act.CrateCarry, Act.CrateLower, Act.Drag]; // v0.1.2 Wave 2 join: crates (War.Crates.cs) and artillery (War.Tow.cs)
    private static readonly Act[] WorkerActs = [Act.Idle, Act.Walk, Act.Run, Act.Crawl, Act.TakeCover, Act.Strike, Act.Work, Act.Lift, Act.Carry, Act.Feed, Act.Emerge, Act.Flinch, Act.Wounded, Act.Dead, Act.Ride, Act.Dig];

    private static CrowdKind Load(string name) => CrowdKind.Load(new KindInfo(name, Side.Humans, false, 0.4f, 1.85f, ["standard"], []), _ => { });
    private static string Anim(string file) => Path.Combine(AssetFolder.Find(), "anim", file + ".wlanim");

    [Fact]
    public void Every_act_the_rules_give_a_man_plays_his_own_clip()
    {
        foreach (var (name, acts) in Soldiers.Select(s => (s, SoldierActs)).Append(("worker", WorkerActs)))
        {
            var kind = Load(name);
            foreach (var act in acts)
            {
                Assert.True(kind.Source.Acts.TryGetValue(act.ToString(), out var own), $"{name}: no clip for {act} in its body.json (it would fall back to another act's)");
                Assert.Equal(own.Clip, kind.Acts[(int)act][0].Clip);
            }
        }
    }

    [Fact]
    public void Moving_clips_carry_their_speed_and_the_body_file_says_the_same()
    {
        foreach (var name in Soldiers.Append("worker"))
        {
            var kind = Load(name); var src = kind.Source;
            foreach (var act in new[] { "Walk", "Run", "Crawl", "Carry" })
            {
                var play = src.Acts[act]; var clip = src.Clips[play.Clip];
                Assert.True(clip.GroundSpeed > 0.05f, $"{name}: {act} travels {clip.GroundSpeed:F3} m/s (an in-place clip: code divides by this)");
                Assert.True(clip.CycleOffset.X > 0.95f * clip.CycleOffset.Length(), $"{name}: {act} does not travel forward (+X)");
                Assert.InRange(play.Speed, clip.GroundSpeed * 0.95f, clip.GroundSpeed * 1.05f);
            }
            if (name != "worker") Assert.True(kind.CrouchWalk is { Speed: > 0.05f }, $"{name}: the crouched walk has no speed");
        }
    }

    [Fact]
    public void A_soldier_has_his_crouched_walk_low_stance_fire_and_reload_and_the_moves_between_stances()
    {
        foreach (var name in Soldiers)
        {
            var kind = Load(name);
            Assert.NotNull(kind.CrouchWalk); Assert.NotEqual(kind.Acts[(int)Act.Walk][0].Clip, kind.CrouchWalk!.Value.Clip);   // upright and crouched are two walks
            Assert.NotNull(kind.KneelFire); Assert.NotNull(kind.KneelReload); Assert.NotNull(kind.ProneFire); Assert.NotNull(kind.ProneReload); Assert.NotNull(kind.CrateCarryIdle);
            Assert.NotNull(kind.BoardWait); Assert.NotEmpty(kind.Acts[(int)Act.Board]);   // v0.1.2 (Wave 3 join): drive's boarding moves
            Assert.NotNull(kind.RideAim); Assert.NotNull(kind.RideFire);   // v0.1.2 (Wave 4 join): armour's aim and fire from a bench
            Assert.All((string[])["Stack", "EnterRoom", "WindowAim", "Ramp"], a => Assert.True(kind.Source.Acts.ContainsKey(a), $"{name}: rooms' act {a} has no clip of its own"));   // v0.1.2 (Wave 4 join)
            Assert.All(KillClips.Men, n => Assert.True(kind.Source.Extra.ContainsKey(n), $"{name}: the man's clip {n} did not load"));   // kills' baked and Mixamo clips
            Assert.All(kind.Between, c => Assert.True(c >= 0, $"{name}: a move between stances did not load"));
            Assert.Equal(kind.Source.Extra["crouch_idle"], kind.Poses![(int)IdlePose.Crouch].Clip);   // not the walk held still any more
            Assert.False(kind.Poses![(int)IdlePose.Crouch].Hold, $"{name}: the crouch idle is held (the picture freezes a held crouch pose on one frame)");
            Assert.All(kind.Between, c => Assert.False(kind.Clips[c].Loops));
        }
        Assert.Equal(0, IdleTable.Between(BodyPose.Stand, BodyPose.Crouch)); Assert.Equal(1, IdleTable.Between(BodyPose.Crouch, BodyPose.Stand));
        Assert.Equal(0, IdleTable.Between(BodyPose.Stand, BodyPose.Prone)); Assert.Equal(2, IdleTable.Then(BodyPose.Stand, BodyPose.Prone)); Assert.Equal(1, IdleTable.Then(BodyPose.Prone, BodyPose.Stand)); Assert.Equal(-1, IdleTable.Then(BodyPose.Stand, BodyPose.Crouch)); Assert.Equal(3, IdleTable.Between(BodyPose.Prone, BodyPose.Crouch)); Assert.Equal(-1, IdleTable.Between(BodyPose.Prone, BodyPose.Prone));
    }

    [Fact]
    public void Deaths_carry_the_body_at_most_a_metre()
    {
        foreach (var name in Soldiers.Append("worker"))
        {
            var src = Load(name).Source;
            foreach (var (act, play) in src.Acts.Where(a => a.Key.StartsWith("Dead", StringComparison.Ordinal)))
            {
                var c = src.Clips[play.Clip]; var d = new Vector2(c.Root[^1].X - c.Root[0].X, c.Root[^1].Z - c.Root[0].Z).Length();
                Assert.True(d <= 1.001f, $"{name}: {act} carries him {d:F2} m (the owner: about 1 m at most)");
                Assert.False(c.Loops, $"{name}: {act} loops");
            }
        }
    }

    [Fact]
    public void Every_loop_ends_where_it_began()
    {
        foreach (var name in Soldiers.Append("worker"))
        {
            var src = Load(name).Source; var n = 0;
            foreach (var c in src.Clips.Where(c => c.Loops))
            {
                var joints = c.Bones.Length;
                for (var j = 0; j < joints; j++)
                {
                    var a = c.Local[j]; var b = c.Local[(c.FrameCount - 1) * joints + j];
                    var deg = 2 * MathF.Acos(Math.Min(1, MathF.Abs(Quaternion.Dot(a, b)))) * 180 / MathF.PI;
                    Assert.True(deg < 5, $"{name}: a loop of {c.FrameCount} frames jumps {deg:F1} degrees at joint {c.Bones[j]} where it starts again");
                }
                n++;
            }
            output.WriteLine($"{name}: {n} loops close");
        }
    }

    [Fact]
    public void Every_Mixamo_move_in_the_list_was_written_for_every_man()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetFolder.Find(), "..", "tools", "mixamo", "clips.json")));
        foreach (var (who, kinds) in new[] { ("soldier", Soldiers), ("worker", new[] { "worker" }) })
            foreach (var e in doc.RootElement.GetProperty(who).EnumerateObject().Where(e => e.Value.TryGetProperty("seq"u8, out _)))
                foreach (var kind in kinds)
                {
                    if (e.Name == "burst" && kind != "soldier_gunner" || e.Name == "fire" && kind == "soldier_gunner") continue;   // the gunner fires bursts only
                    var path = Anim($"{kind}_{e.Name}");
                    Assert.True(File.Exists(path), $"{kind}: {e.Name} (Mixamo {e.Value.GetProperty("seq"u8).GetInt32()}) was never written");
                    Assert.True(AnimClip.Load(path).FrameCount >= 9, path);
                }
    }
}
