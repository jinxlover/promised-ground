using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.3.8 (contract; the shore track's): planet.json look.shore, the picture only. Every key is needed (a missing one stops the load by name).
    /// PlantSway: how far plants and grass sway in the wind, times as made (0: still).
    /// First numbers: plantSway 1. Each has a line in settings.json.</summary>
    public sealed record ShoreLook([property: JsonRequired] float PlantSway)
    {
        /// <summary>Checked once, when it is read: a number out of range stops the load with its name.</summary>
        [JsonIgnore] public bool Checked { get; } = Check(PlantSway);

        private static bool Check(float plantSway)
        {
            if (!(float.IsFinite(plantSway) && plantSway >= 0)) throw new InvalidDataException($"planet.json look.shore.plantSway: {plantSway} is out of range");
            return true;
        }
    }
}
