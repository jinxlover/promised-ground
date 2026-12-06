using System.Reflection;
using Dirtside.Gfx;

namespace Dirtside.Tests;

/// <summary>Build 4, the ground track: the ground's colour shader (holes told from worn ground) still compiles, so the game doesn't stop at its first frame. No graphics card needed.</summary>
public class B4GroundShaderTests
{
    [Fact]
    public void TheGroundShaderCompiles()
    {
        var spirv = typeof(ShaderLoader).GetMethod("Spirv", BindingFlags.NonPublic | BindingFlags.Static)!; object?[] args = ["ground.frag", null];
        var bytes = (byte[])spirv.Invoke(null, args)!; Assert.True(bytes.Length > 1000);
    }
}
