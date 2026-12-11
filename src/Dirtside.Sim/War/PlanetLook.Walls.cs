using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.3.8 (contract; the places track's): planet.json look.walls, the picture only. Every key is needed (a missing one stops the load by name).
    /// PlaceDepth: how deep the buildings' surface relief reads up close, times as made (0: flat).
    /// First numbers: placeDepth 1. Each has a line in settings.json.</summary>
    public sealed record WallsLook([property: JsonRequired] float PlaceDepth)
    {
        /// <summary>Checked once, when it is read: a number out of range stops the load with its name.</summary>
        [JsonIgnore] public bool Checked { get; } = Check(PlaceDepth);

        private static bool Check(float placeDepth)
        {
            if (!(float.IsFinite(placeDepth) && placeDepth >= 0)) throw new InvalidDataException($"planet.json look.walls.placeDepth: {placeDepth} is out of range");
            return true;
        }
    }
}
