using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.3.8 (contract; the air track's): planet.json look.air, the picture only. Every key is needed (a missing one stops the load by name).
    /// Dust: a thin dust hanging over the ground up close, its thickness a metre (0: none).
    /// First numbers: dust 0. Each has a line in settings.json.</summary>
    public sealed record AirLook([property: JsonRequired] float Dust)
    {
        /// <summary>Checked once, when it is read: a number out of range stops the load with its name.</summary>
        [JsonIgnore] public bool Checked { get; } = Check(Dust);

        private static bool Check(float dust)
        {
            if (!(float.IsFinite(dust) && dust >= 0)) throw new InvalidDataException($"planet.json look.air.dust: {dust} is out of range");
            return true;
        }
    }
}
