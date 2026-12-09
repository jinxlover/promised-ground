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
    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_flame"), InlineData("soldier_sergeant"), InlineData("soldier_officer"), InlineData("soldier_marksman"), InlineData("soldier_shortgun"), InlineData("soldier_launcher")]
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

    /// <summary>Down the sights each weapon lines up by its own iron (the first-person model's "sight" and "sight_front", HeldRig): through the held lens both the middle of the rear
    /// ring and the tip of the front post are on the middle of a 1920 x 1080 picture, whatever the look.</summary>
    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_sergeant"), InlineData("soldier_marksman"), InlineData("soldier_shortgun"), InlineData("soldier_officer")]
    public void Down_the_sights_the_weapon_lines_up_by_its_own_iron(string name)
    {
        var kind = Load(name + ".fp"); var rig = HeldRig.Of(kind); Assert.True(rig.HasSight, $"{name}.fp has no sights in its body file"); var h = new BattleData.HeldData(Breath: 0, Lag: 0); var feel = new HeldFeel();
        var eye = new Vector3(3, 2, 5); var fwd = Vector3.Normalize(new Vector3(0.4f, -0.2f, 1)); var hands = new HeldHands { On = true, Ads = true, Yaw = MathF.Atan2(fwd.X, fwd.Z), Pitch = MathF.Asin(fwd.Y) };
        CrowdPass.Body body = default; for (var f = 0; f < 60; f++) HeldView.Pose(kind, rig, h, hands, ref feel, eye, fwd, 1 / 60f, out body, out _);
        var bind = kind.Bind[rig.Joint]; var lens = HeldView.Lens(eye, fwd, 16 / 9f, h);
        foreach (var point in new[] { "sight", "sight_front" })
        {
            var local = Vector3.Transform(kind.Source.Points[point], bind); var posed = Vector3.Lerp(kind.At(body.Pose.X, rig.Joint, local), kind.At(body.Pose.Y, rig.Joint, local), body.Pose.Z); // as the shader blends the two frames
            var at = new Vector3(body.Place.X, body.Place.Y, body.Place.Z) + Vector3.Transform(posed, body.Turn);
            var clip = Vector4.Transform(new Vector4(at, 1), lens); var px = new Vector2(clip.X / clip.W * 960, clip.Y / clip.W * 540);
            Assert.True(clip.W > 0 && px.Length() <= 1.5f, $"{name}: the {point} is {px.X:0.0}, {px.Y:0.0} pixels from the middle");
        }
    }

    /// <summary>In the aim clip's first frame (the frame the held view lines the weapon up by), as the game poses his first-person model: the right hand is round the pistol grip and
    /// the left on the fore-end (each within 2 cm of the weapon's own grip points), not near them (tools/blender/humans/fp_grip.py); v0.1.5 round 11: the flamer and the launcher too.</summary>
    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_sergeant"), InlineData("soldier_flame"), InlineData("soldier_launcher")]
    public void The_hands_hold_the_weapon(string name)
    {
        var kind = Load(name + ".fp"); var rig = HeldRig.Of(kind); var names = kind.Source.Model.Skeleton!.Names; var rifle = rig.Joint; var frame = rig.Frame; var bind = kind.Bind[rifle];
        // On the weapon's own grip and fore-end (fp_grip.GRIPS): the flamer's slanted grip and its barrel; the launcher's front grip and the tube, lifted as build_fp.held lifts it.
        var (g, f) = name switch { "soldier_flame" => (new Vector3(0, -0.03f, -0.07f), new Vector3(0, 0.345f, 0)), "soldier_launcher" => (new Vector3(0, 0, -0.072f), new Vector3(0, 0.285f, -0.029f)), "soldier_sergeant" => (new Vector3(0, 0, -0.05f), new Vector3(0, 0.18f, -0.03f)), _ => (new Vector3(0, 0, -0.05f), new Vector3(0, 0.29f, -0.03f)) };
        var lift = name == "soldier_launcher" ? new Vector3(0, 0.09f, 0) : Vector3.Zero; var grip = kind.At(frame, rifle, Vector3.Transform(g, bind) + lift); var fore = kind.At(frame, rifle, Vector3.Transform(f, bind) + lift);
        float Nearest(string side, Vector3 to)
        {
            var joints = new[] { "Hand", "HandIndex1", "HandIndex2", "HandMiddle1", "HandMiddle2", "HandThumb1", "HandThumb2" }.Select(j => Array.IndexOf(names, side + j)).ToHashSet(); var best = float.MaxValue;
            foreach (ref readonly var p in kind.Lods[0].Points.AsSpan()) if (joints.Contains((int)(p.Joints & 255))) best = MathF.Min(best, Vector3.Distance(kind.At(frame, (int)(p.Joints & 255), p.Position), to));
            return best;
        }
        var right = Nearest("Right", grip); var left = Nearest("Left", fore);
        Assert.True(right < 0.02f && left < 0.035f, $"{name}: the right hand is {right * 100:0.0} cm from the grip, the left {left * 100:0.0} cm from the fore-end");
    }

    /// <summary>Through his whole first-person reload the left hand's fingers stay closed as they hold the fore-end (each within 8 degrees of its hold at every frame): round 10's reload opened
    /// them flat in the air beside it (tools/blender/humans/fp_clips.py).</summary>
    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_sergeant"), InlineData("soldier_flame"), InlineData("soldier_launcher")]
    public void Reloading_the_left_hand_stays_closed_on_the_weapon(string name)
    {
        var kind = Load(name + ".fp"); var rig = HeldRig.Of(kind); var names = kind.Source.Model.Skeleton!.Names; var clip = kind.Clips[rig.Reload.Clip]; var hand = Array.IndexOf(names, "LeftHand");
        Quaternion Curl(float f, int j) => Quaternion.Normalize(Quaternion.Conjugate(kind.TurnOf(f, hand)) * kind.TurnOf(f, j));
        foreach (var finger in new[] { "LeftHandIndex2", "LeftHandMiddle2", "LeftHandThumb2" })
        {
            var j = Array.IndexOf(names, finger); var held = Curl(rig.Frame, j); var worst = 0f; var at = 0;
            for (var f = clip.First; f < clip.First + clip.Frames; f++) { var d = Quaternion.Dot(held, Curl(f, j)); var angle = 2 * MathF.Acos(Math.Clamp(MathF.Abs(d), 0, 1)) * 180 / MathF.PI; if (angle > worst) { worst = angle; at = f - clip.First; } }
            Assert.True(worst < 8, $"{name}: reloading, his {finger} opens {worst:0} degrees from its hold at frame {at} of {clip.Frames}");
        }
    }

    /// <summary>Round 12: each hand lies on the weapon, not beside it. Half of each hand's points (palm and fingers, in the aim's frame) are within 2 cm of the weapon's own surface
    /// (sampled every centimetre): the launcher's left hand was made round a tube 6.7 cm to the side of where the tube is drawn (fp_grip.build dropped the lift's sideways part),
    /// which the nearest-point check above let through.</summary>
    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_sergeant"), InlineData("soldier_flame"), InlineData("soldier_launcher"), InlineData("soldier_marksman"), InlineData("soldier_shortgun"), InlineData("soldier_officer")]
    public void The_hands_lie_on_the_weapon(string name)
    {
        var kind = Load(name + ".fp"); var rig = HeldRig.Of(kind); var model = kind.Source.Model; var names = model.Skeleton!.Names; var rifle = rig.Joint; var frame = rig.Frame;
        var surface = new List<Vector3>();
        foreach (var part in model.Lods[0].Parts)
        {
            if (part.Skin is null || part.Indices.Length == 0 || part.Skin[part.Indices[0]].Joint0 != rifle) continue;
            for (var t = 0; t + 2 < part.Indices.Length; t += 3)
            {
                var a = kind.At(frame, rifle, part.Vertices[part.Indices[t]].Position); var b = kind.At(frame, rifle, part.Vertices[part.Indices[t + 1]].Position); var c = kind.At(frame, rifle, part.Vertices[part.Indices[t + 2]].Position);
                var n = Math.Clamp((int)MathF.Ceiling(MathF.Max(Vector3.Distance(a, b), MathF.Max(Vector3.Distance(b, c), Vector3.Distance(c, a))) / 0.01f), 1, 200);
                for (var i = 0; i <= n; i++) for (var j = 0; i + j <= n; j++) surface.Add(a + (b - a) * (i / (float)n) + (c - a) * (j / (float)n));
            }
        }
        Assert.True(surface.Count > 100, $"{name}: no weapon surface");
        var cells = surface.GroupBy(p => (Cell(p.X), Cell(p.Y), Cell(p.Z))).ToDictionary(g => g.Key, g => g.ToArray());
        static int Cell(float v) => (int)MathF.Floor(v / 0.02f);
        float Near(Vector3 p) { var best = float.MaxValue; for (var x = -1; x <= 1; x++) for (var y = -1; y <= 1; y++) for (var z = -1; z <= 1; z++) if (cells.TryGetValue((Cell(p.X) + x, Cell(p.Y) + y, Cell(p.Z) + z), out var q)) foreach (var s in q) best = MathF.Min(best, Vector3.Distance(s, p)); return best; }
        foreach (var side in new[] { "Left", "Right" })
        {
            var hand = new[] { "Hand", "HandIndex1", "HandIndex2", "HandMiddle1", "HandMiddle2", "HandThumb1", "HandThumb2" }.Select(j => Array.IndexOf(names, side + j)).ToHashSet();
            var d = kind.Lods[0].Points.Where(p => hand.Contains((int)(p.Joints & 255))).Select(p => Near(kind.At(frame, (int)(p.Joints & 255), p.Position))).OrderBy(v => v).ToArray();
            var on = d.Count(v => v < 0.02f) / (float)d.Length;
            Assert.True(on >= 0.5f, $"{name}: only {on:P0} of his {side.ToLowerInvariant()} hand lies within 2 cm of the weapon (middle {(d[d.Length / 2] > 1 ? "over 4" : (d[d.Length / 2] * 100).ToString("0.0"))} cm)");
        }
    }

    /// <summary>Round 10's complaint itself: reloading, the weapon tipped up and to the left and the left hand left the fore-end. Through every frame of his first-person reload the
    /// weapon's barrel stays within 20 degrees of its way in the aim's frame (the frame the held view lines it up by), and his left hand stays within 5 cm of the fore-end it holds
    /// (the same places as <see cref="The_hands_hold_the_weapon"/>). The finger check above passes by construction once fp_clips.py made the clip; this one measures the hold.</summary>
    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_sergeant"), InlineData("soldier_flame"), InlineData("soldier_launcher")]
    public void Reloading_the_weapon_stays_in_his_hands(string name)
    {
        var kind = Load(name + ".fp"); var rig = HeldRig.Of(kind); var names = kind.Source.Model.Skeleton!.Names; var rifle = rig.Joint; var bind = kind.Bind[rifle]; var clip = kind.Clips[rig.Reload.Clip];
        Assert.EndsWith("fp_reload", kind.Source.Clips[rig.Reload.Clip].Name);
        var f = Fore(name); var lift = name == "soldier_launcher" ? new Vector3(0, 0.09f, 0) : Vector3.Zero; var fore = Vector3.Transform(f, bind) + lift; var grip = Vector3.Transform(Vector3.Zero, bind) + lift; var ahead = Vector3.Transform(new Vector3(0, 0.5f, 0), bind) + lift;
        var left = new[] { "Hand", "HandIndex1", "HandIndex2", "HandMiddle1", "HandMiddle2", "HandThumb1", "HandThumb2" }.Select(j => Array.IndexOf(names, "Left" + j)).ToHashSet();
        var points = kind.Lods[0].Points.Where(p => left.Contains((int)(p.Joints & 255))).ToArray();
        Vector3 Way(float at) => Vector3.Normalize(kind.At(at, rifle, ahead) - kind.At(at, rifle, grip));
        var aim = Way(rig.Frame); float worstTurn = 0, worstGap = 0; int turnAt = 0, gapAt = 0;
        for (var fr = clip.First; fr < clip.First + clip.Frames; fr++)
        {
            var turn = MathF.Acos(Math.Clamp(Vector3.Dot(aim, Way(fr)), -1, 1)) * 180 / MathF.PI; if (turn > worstTurn) { worstTurn = turn; turnAt = fr - clip.First; }
            var at = kind.At(fr, rifle, fore); var gap = points.Min(p => Vector3.Distance(kind.At(fr, (int)(p.Joints & 255), p.Position), at)); if (gap > worstGap) { worstGap = gap; gapAt = fr - clip.First; }
        }
        Assert.True(worstTurn < 20 && worstGap < 0.05f, $"{name}: reloading, the barrel turns {worstTurn:0} degrees from the aim's way (frame {turnAt} of {clip.Frames}) and the left hand comes {worstGap * 100:0.0} cm off the fore-end (frame {gapAt})");
    }

    /// <summary>Where the left hand holds each weapon (fp_grip.GRIPS fore), on the Rifle joint.</summary>
    private static Vector3 Fore(string name) => name switch { "soldier_flame" => new Vector3(0, 0.345f, 0), "soldier_launcher" => new Vector3(0, 0.285f, -0.029f), "soldier_sergeant" => new Vector3(0, 0.18f, -0.03f), _ => new Vector3(0, 0.29f, -0.03f) };

    /// <summary>Round 12: every weapon held in first person wears its own baked sets (own.&lt;set&gt;@&lt;weapon&gt;, every map there), never a plain library paint nor his body's sheet:
    /// the launcher's tube wore five plain paints and the flamer's flamer his body sheet's black iron.</summary>
    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_flame"), InlineData("soldier_sergeant"), InlineData("soldier_officer"), InlineData("soldier_marksman"), InlineData("soldier_shortgun"), InlineData("soldier_launcher")]
    public void The_held_weapon_wears_its_own_sheets(string name)
    {
        var kind = Load(name + ".fp"); var model = kind.Source.Model; var rifle = Array.IndexOf(model.Skeleton!.Names, "Rifle"); var seen = 0;
        foreach (var part in model.Lods[0].Parts)
        {
            if (part.Skin is null || part.Indices.Length == 0 || part.Skin[part.Indices[0]].Joint0 != rifle) continue;
            var mat = model.Materials[part.Material].Name; var set = Dirtside.Render.MeshPass.OwnSetName(mat); seen++;
            Assert.True(set is not null && set.Contains('@'), $"{name}: the held weapon's part wears '{mat}', not its own sheet");
            var folder = Dirtside.Render.MeshPass.OwnSetFolder(model, set!); foreach (var map in Dirtside.Render.MeshPass.Maps) Assert.True(File.Exists(Path.Combine(folder, map + ".png")), $"{folder}: no {map}.png");
        }
        Assert.True(seen > 0, $"{name}: no part of his held weapon found");
    }

    /// <summary>Bare hands wear their own skin sheet (own.skin@fp_hands: tools/blender/humans/fp_skin.py), with all three of its maps, on the hand's joints only; the flamer's gloves keep his own.</summary>
    [Theory, InlineData("soldier_rifle", true), InlineData("soldier_gunner", true), InlineData("soldier_sergeant", true), InlineData("soldier_officer", true), InlineData("soldier_launcher", true), InlineData("soldier_flame", false)]
    public void Bare_hands_wear_their_own_skin(string name, bool bare)
    {
        var kind = Load(name + ".fp"); var model = kind.Source.Model; var skin = model.Materials.ToList().FindIndex(m => m.Name == "own.skin@fp_hands");
        Assert.Equal(bare, skin >= 0); if (!bare) return;
        var folder = Dirtside.Render.MeshPass.OwnSetFolder(model, "skin@fp_hands"); foreach (var map in Dirtside.Render.MeshPass.Maps) Assert.True(File.Exists(Path.Combine(folder, map + ".png")), $"{folder}: no {map}.png");
        Assert.Contains(model.Lods[0].Parts, p => p.Material == skin && p.Indices.Length > 300);
    }

    /// <summary>The hands on the weapon are shaded where the weapon and the other fingers shut off the sky (fp_grip.contact_shade, in colour.b, which crowd.frag reads as
    /// occlusion: the held view traces no light), and nowhere worn to grey (colour.a 1). Round 10 had none (all 1).</summary>
    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_flame"), InlineData("soldier_launcher")]
    public void The_held_hands_are_shaded_where_they_touch(string name)
    {
        var kind = Load(name + ".fp"); var model = kind.Source.Model; var names = kind.Source.Model.Skeleton!.Names; var hand = Enumerable.Range(0, names.Length).Where(j => names[j].StartsWith("LeftHand") || names[j].StartsWith("RightHand")).ToHashSet();
        var b = new List<float>(); var a = new List<float>();
        foreach (var part in model.Lods[0].Parts) { if (part.Skin is null) continue; foreach (var i in part.Indices.Distinct()) if (hand.Contains(part.Skin[i].Joint0)) { b.Add(part.Vertices[i].Color.Z); a.Add(part.Vertices[i].Color.W); } }
        b.Sort(); Assert.True(b.Count > 200, $"{name}: {b.Count} hand points");
        float At(float q) => b[(int)(q * (b.Count - 1))];
        Assert.True(At(0.1f) < 0.75f && At(0.5f) > 0.45f && At(0.95f) > 0.95f, $"{name}: the hands' occlusion runs {At(0.1f):0.00} / {At(0.5f):0.00} / {At(0.95f):0.00} (10th, middle, 95th)");
        Assert.True(a.Min() > 0.99f, $"{name}: a hand point is worn ({a.Min():0.00})");
    }

    /// <summary>At the hip the aim clip plays (its idle moves stay); only down the sights is it eased onto the frame the weapon is lined up by.</summary>
    [Fact]
    public void At_the_hip_the_aim_clip_plays()
    {
        var kind = Load("soldier_rifle.fp"); var rig = HeldRig.Of(kind); var h = new BattleData.HeldData(); var feel = new HeldFeel(); var eye = new Vector3(0, 1.65f, 0);
        var hands = new HeldHands { On = true }; var seen = new HashSet<float>(); CrowdPass.Body body = default;
        for (var f = 0; f < 120; f++) { HeldView.Pose(kind, rig, h, hands, ref feel, eye, Vector3.UnitZ, 1 / 30f, out body, out _); seen.Add(body.Pose.X); Assert.Equal(0, body.Pose.Z); }
        Assert.True(seen.Count > 10, $"at the hip the aim clip shows {seen.Count} frames in 4 s");
        hands.Ads = true; for (var f = 0; f < 60; f++) HeldView.Pose(kind, rig, h, hands, ref feel, eye, Vector3.UnitZ, 1 / 60f, out body, out _);
        Assert.Equal((rig.Frame, 1f), (body.Pose.Y, body.Pose.Z));
    }

    /// <summary>Sprinting, the weapon is carried low and across (its run clip's carry, held.sprintTurn): the muzzle points below the look, the grip is in the lower half of the
    /// picture. Before, turned by the aim's turn, the rifle he carries across him running pointed across the eye and filled the screen (round 9, r9_sprint).</summary>
    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_sergeant")]
    public void Sprinting_the_weapon_is_carried_low(string name)
    {
        var kind = Load(name + ".fp"); var rig = HeldRig.Of(kind); var h = BattleData.Load().Steer.Held ?? new BattleData.HeldData(); var feel = new HeldFeel(); var eye = new Vector3(0, 1.65f, 0);
        var hands = new HeldHands { On = true, Sprint = true, Speed = 5 }; CrowdPass.Body body = default;
        for (var f = 0; f < 60; f++) HeldView.Pose(kind, rig, h, hands, ref feel, eye, Vector3.UnitZ, 1 / 60f, out body, out _);
        var muzzle = Vector3.Transform(rig.RunForward, body.Turn); var grip = new Vector3(body.Place.X, body.Place.Y, body.Place.Z) + Vector3.Transform(rig.RunGrip, body.Turn);
        var clip = Vector4.Transform(new Vector4(grip, 1), HeldView.Lens(eye, Vector3.UnitZ, 16 / 9f, h));
        Assert.True(muzzle.Y < -0.1f, $"{name}: sprinting the muzzle points {muzzle.Y:+0.00;-0.00} up");
        Assert.True(clip.W > 0 && clip.Y / clip.W > 0, $"{name}: sprinting the grip is {-clip.Y / clip.W:+0.00;-0.00} of the way up the picture"); // Vulkan clip space: y down
    }

    /// <summary>The key hint's glyphs are under the squad's boxes, not through them, and still on the screen. Measured where the glyphs really start:
    /// a middle line is lifted by Ui.MiddleLift (the reviewer's round: the old check compared the line's middle only and passed while the text cut into the boxes).</summary>
    [Fact]
    public void The_key_hint_runs_under_the_squad_boxes()
    {
        var top = Dirtside.Play.DirectHud.HintTop; var bottom = top - Dirtside.Play.DirectHud.HintSize * 1.2f; // with room for g, p and y
        Assert.True(top + 2 <= Dirtside.Play.DirectHud.BoxesEnd, $"the hint's glyphs start {top:0.0} pt up, the squad's boxes end {Dirtside.Play.DirectHud.BoxesEnd} pt up");
        Assert.True(bottom >= 0, $"the hint's glyphs run {-bottom:0.0} pt off the bottom of the screen");
    }
}
