using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.3.8 (contract; the ground track's): planet.json look.soil, the picture only. Every key is needed (a missing one stops the load by name).
    /// Parallax: how deep the ground's relief reads up close, times as made (0: flat).
    /// First numbers: parallax 1. Each has a line in settings.json.</summary>
    public sealed record SoilLook([property: JsonRequired] float Parallax)
    {
        /// <summary>Checked once, when it is read: a number out of range stops the load with its name.</summary>
        [JsonIgnore] public bool Checked { get; } = Check(Parallax);

        private static bool Check(float parallax)
        {
            if (!(float.IsFinite(parallax) && parallax >= 0)) throw new InvalidDataException($"planet.json look.soil.parallax: {parallax} is out of range");
            return true;
        }
    }
}
