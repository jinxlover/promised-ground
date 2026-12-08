using System.Numerics;
using Dirtside.Crowd;
using Dirtside.Gfx;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.5 (v015-fp): first person, crash and shape checks only. Nothing of the driven man's own body crosses the eye's view (the sergeant's staff and number board, standing
/// up from his back, were a long dark bar down the left of the screen), nor the launcher's slung tube.</summary>
public class V015FirstPersonTests
{
    private static CrowdKind Load(string name) => CrowdKind.Load(new KindInfo(name, Side.Humans, false, 0.4f, 1.85f, ["standard"], []), s => Assert.DoesNotContain("BROKEN", s));

    /// <summary>The clips the driven man's body plays in first person (CrowdPart: his acts while steered; the slide; crouched and kneeling).</summary>
    private static readonly string[] Driven = ["idle", "aim", "fire", "reload", "walk", "run", "crouch_walk", "crouch_idle", "kneel_aim", "kneel_fire", "slide"];

    /// <summary>In the legs view (his own body below the eye, CrowdPart.LegsPlace; the head and, when the held view has them, the arms and rifle hidden) every point of every man's
    /// first-person body, and the launcher's slung tube, stays out of the view looking straight ahead in every frame of the clips he plays in first person: looking ahead, nothing
    /// of his own is in front of his face.</summary>
    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_flame"), InlineData("soldier_sergeant"), InlineData("soldier_officer")]
    public void Nothing_of_his_own_is_in_front_of_his_eye(string name)
    {
        var kind = Load(name); var legs = Load(name + ".legs"); var names = kind.Source.Model.Skeleton!.Names; var head = Array.IndexOf(names, "Head"); var back = Array.IndexOf(names, "Spine2");
        var hidden = CrowdPass.HeldParts(legs) | 1 << Array.IndexOf(legs.PartNames, "head"); var h = new BattleData.HeldData(); var bad = new List<string>();
        var hands = new HeldHands { On = true, Body = 1, EyeX = 0, EyeY = 1.65f, EyeZ = 0 }; var eye = new Vector3(0, 1.65f, 0); var tube = CrowdPart.SlungTube;
        // Looking straight ahead through the driven view's lens (steer.json fov, 16:9): what is inside it is seen.
        var st = BattleData.Load().Steer; var tall = MathF.Tan(st.Fov * MathF.PI / 360); var wide = tall * 16 / 9;
        void Check(string clip, int f, string what, Vector3 p)
        {
            var d = p - eye; var front = d.Z; if (front > 0.02f && MathF.Abs(d.Y) < front * tall && MathF.Abs(d.X) < front * wide)
                bad.Add($"{clip} frame {f}: {what} is in sight, {front:0.00} m ahead, {d.X:+0.00;-0.00} m aside, {d.Y:+0.00;-0.00} m up");
        }
        for (var ci = 0; ci < kind.Source.Clips.Length; ci++)
        {
            var clipName = kind.Source.Clips[ci].Name; if (!Driven.Any(d => clipName.EndsWith("_" + d, StringComparison.Ordinal))) continue; ref readonly var clip = ref kind.Clips[ci];
            for (var f = 0; f < clip.Frames; f += 2)
            {
                var frame = clip.First + f; var (at, turn) = CrowdPart.LegsPlace(kind, head, frame, Vector3.Zero, Vector3.UnitY, 1, hands, h, 0, 0); var before = bad.Count;
                foreach (ref readonly var p in legs.Lods[0].Points.AsSpan())
                {
                    if (p.Part < 16 && (hidden >> (int)p.Part & 1) != 0 || p.Part is >= 16 and < 32 && (hidden >> (int)(p.Part - 16) & 1) == 0) continue; // hidden in first person; a stump cap shows when its part is lost, as the hidden ones are (255: the body)
                    Check(clipName, f, "his body", at + Vector3.Transform(legs.At(frame, (int)(p.Joints & 255), p.Position), turn)); if (bad.Count > before) break;
                }
                var centre = at + Vector3.Transform(kind.At(frame, back, tube.At), turn); var all = Quaternion.Normalize(turn * kind.TurnOf(frame, back) * tube.Turn);
                for (var c = 0; c < 8 && bad.Count == before; c++) Check(clipName, f, "the slung tube", centre + Vector3.Transform(new Vector3((c & 1) - 0.5f, (c >> 1 & 1) - 0.5f, (c >> 2 & 1) - 0.5f) * tube.Size, all));
            }
        }
        Assert.True(bad.Count == 0, $"{bad.Count} frames, e.g.\n" + string.Join("\n", bad.Take(8)));
    }

    /// <summary>Every kind of man finds his head, back, arm and rifle joints wherever he stands in the crowd's list of kinds: the kinds of soldier are loaded after the heap and props
    /// (CrowdPart), and before v0.1.5 theirs were -1, so their body in first person stood under the eye and their props were never drawn.</summary>
    [Fact]
    public void Every_kind_of_man_finds_his_joints_after_the_props()
    {
        var prop = CrowdKind.Load(new KindInfo("held_tube", Side.Nobody, false, 0.5f, 0.5f, ["plain"], []), s => Assert.DoesNotContain("BROKEN", s));
        CrowdKind[] kinds = [Load("soldier_rifle"), prop, Load("soldier_sergeant"), Load("soldier_launcher"), Load("soldier_gunner")];
        foreach (var joint in new[] { "Head", "LeftArm", "Spine2", "Rifle" })
        {
            var of = CrowdPart.JointOf(kinds, joint); Assert.Equal(-1, of[1]);
            for (var k = 0; k < kinds.Length; k++) if (k != 1) Assert.True(of[k] >= 0, $"{kinds[k].Name} has no {joint}");
        }
    }
}
