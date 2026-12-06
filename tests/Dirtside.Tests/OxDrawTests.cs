using System.Numerics;
using System.Reflection;
using Dirtside.Crowd;
using Dirtside.Gfx;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 4, the Ox in the game (ox track), crash checks only: the battle tank is drawn from the round 2 model with its turret and gun riding it, its paint is the machine's and
/// its belt is known; the turret turns and the gun pitches the right way (up is up); the crowd shaders (machine accent, the belt) still compile.</summary>
public class OxDrawTests
{
    [Fact]
    public void The_battle_tank_is_drawn_from_the_ox_with_its_turret_and_gun()
    {
        var said = new List<string>(); var kind = CrowdKind.Load(new KindInfo("battle_tank", Side.Humans, false, 2.8f, 2.7f, [], []), said.Add);
        Assert.DoesNotContain(said, s => s.Contains("BROKEN"));
        Assert.EndsWith("ox_hull.glb", kind.Source.Model.Path); Assert.Equal(2, kind.Pieces.Length);
        Assert.EndsWith("ox_turret.glb", kind.Pieces[0].Source.Model.Path); Assert.EndsWith("ox_gun.glb", kind.Pieces[1].Source.Model.Path);
        Assert.InRange(kind.TurretAt.Y, 1.2f, 2.0f); Assert.InRange(kind.GunAt.X, 1, 2);
        Assert.True(kind.Source.Coat is { Machine: true }); Assert.All(kind.Pieces, p => Assert.True(p.Source.Coat is { Machine: true }));
        Assert.True(kind.Belt.W > 0 && kind.Belt.X < kind.Belt.Y, "the rail gun's belt wasn't read");
    }

    [Fact]
    public void The_turret_turns_and_the_gun_pitches_up_when_told_up()
    {
        var kind = CrowdKind.Load(new KindInfo("battle_tank", Side.Humans, false, 2.8f, 2.7f, [], []), _ => { });
        var (turretAt, _, gunAt, level) = CrowdPart.Lay(kind, Vector3.Zero, Quaternion.Identity, 0, 0, 1);
        Assert.Equal(kind.TurretAt, turretAt); Assert.Equal(kind.TurretAt + kind.GunAt, gunAt);
        var (_, _, _, up) = CrowdPart.Lay(kind, Vector3.Zero, Quaternion.Identity, 0, 0.2f, 1); Assert.True(Vector3.Transform(Vector3.UnitX, up).Y > 0.15f, "a positive pitch didn't lift the muzzle");
        var (_, _, _, down) = CrowdPart.Lay(kind, Vector3.Zero, Quaternion.Identity, 0, -0.3f, 1); Assert.True(Vector3.Transform(Vector3.UnitX, down).Y < -0.25f, "a negative pitch didn't dip the muzzle");
        var (_, turned, swung, _) = CrowdPart.Lay(kind, Vector3.Zero, Quaternion.Identity, MathF.PI / 2, 0, 1);
        var along = Vector3.Transform(Vector3.UnitX, turned); Assert.True(MathF.Abs(along.Y) < 1e-4f && MathF.Abs(along.X) < 1e-4f, "the turret didn't turn flat by a quarter");
        Assert.True(Vector3.Distance(swung, gunAt) > 1, "the gun didn't go round with the turret"); Assert.Equal(0, Vector3.Transform(Vector3.UnitX, level).Y, 4);
    }

    [Theory, InlineData("crowd.frag"), InlineData("crowd.vert")]
    public void The_crowd_shaders_compile(string name)
    {
        var spirv = typeof(ShaderLoader).GetMethod("Spirv", BindingFlags.NonPublic | BindingFlags.Static)!; object?[] args = [name, null];
        var bytes = (byte[])spirv.Invoke(null, args)!; Assert.True(bytes.Length > 1000);
    }
}
