using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.3.8 (contract; the places track's): planet.json look.walls, the picture only. Every key is needed (a missing one stops the load by name).
    /// PlaceDepth: how deep the buildings' surface relief reads up close, times as made (0: flat).
    /// PlaceNear: the full relief (place.frag marches into the layer's height) where a rendered pixel covers less than this many metres; one offset step
    /// up to twice it, fading out; none beyond.
    /// DetailNear: the close-up detail (paint, cast skin, felt, grit) fades in below this many metres a pixel, full at half of it.
    /// TurfFuzz: the bug turf's velvet sheen at grazing light (0 none).
    /// First numbers: placeDepth 1, placeNear 0.015, detailNear 0.01, turfFuzz 0.5. Each has a line in settings.json.</summary>
    public sealed record WallsLook([property: JsonRequired] float PlaceDepth, [property: JsonRequired] float PlaceNear, [property: JsonRequired] float DetailNear,
        [property: JsonRequired] float TurfFuzz)
    {
        /// <summary>Checked once, when it is read: a number out of range stops the load with its name.</summary>
        [JsonIgnore] public bool Checked { get; } = Check(PlaceDepth, PlaceNear, DetailNear, TurfFuzz);

        private static bool Check(float placeDepth, float placeNear, float detailNear, float turfFuzz)
        {
            if (!(float.IsFinite(placeDepth) && placeDepth >= 0)) throw new InvalidDataException($"planet.json look.walls.placeDepth: {placeDepth} is out of range");
            if (!(float.IsFinite(placeNear) && placeNear >= 0 && placeNear <= 1)) throw new InvalidDataException($"planet.json look.walls.placeNear: {placeNear} is out of range (0 to 1 m)");
            if (!(float.IsFinite(detailNear) && detailNear >= 0 && detailNear <= 1)) throw new InvalidDataException($"planet.json look.walls.detailNear: {detailNear} is out of range (0 to 1 m)");
            if (!(float.IsFinite(turfFuzz) && turfFuzz >= 0 && turfFuzz <= 4)) throw new InvalidDataException($"planet.json look.walls.turfFuzz: {turfFuzz} is out of range (0 to 4)");
            return true;
        }
    }
}
