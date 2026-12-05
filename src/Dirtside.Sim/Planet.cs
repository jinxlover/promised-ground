namespace Dirtside.Sim;

/// <summary>The planet itself. Rules, effects, gore and shaders all take these from here (ShaderLoader hands GRAVITY to every shader).</summary>
public static class Planet
{
    /// <summary>Metres a second, each second: 0.9 of Earth's.</summary>
    public const float Gravity = 8.83f;
}
