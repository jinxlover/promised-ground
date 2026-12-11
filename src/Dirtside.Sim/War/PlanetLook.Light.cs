using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.3.8 (contract; the light track's): planet.json look.light, the picture only. Every key is needed (a missing one stops the load by name).
    /// SunDisc: the sun's size as the shadows see it, the tangent of its half angle (frame.sunDirection.w; larger: softer sun shadows). Moved from FrameRenderer, where it was 0.012.
    /// First numbers: sunDisc 0.012. Each has a line in settings.json.</summary>
    public sealed record LightLook([property: JsonRequired] float SunDisc)
    {
        /// <summary>Checked once, when it is read: a number out of range stops the load with its name.</summary>
        [JsonIgnore] public bool Checked { get; } = Check(SunDisc);

        private static bool Check(float sunDisc)
        {
            if (!(float.IsFinite(sunDisc) && sunDisc > 0 && sunDisc < 0.2f)) throw new InvalidDataException($"planet.json look.light.sunDisc: {sunDisc} is out of range");
            return true;
        }
    }
}
