using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.3.8 (contract; the shore track's): planet.json look.shore, the picture only. Every key is needed (a missing one stops the load by name).
    /// PlantSway: how far plants and grass sway in the wind, times as made (0: still).
    /// SunDiscGlow: how bright the sun's disc is in the drawn sky (mirrors show the sun as their own highlight instead), a share of the sun's own light (its size is look.light.sunDisc, the shadows' own sun).
    /// MirrorReach: how far (m) water and pools mirror what stands round them, close up, on a card with rays (0: they mirror the sky only).
    /// GrassThrough: how much of a low sun shows through grass blades seen against it.
    /// Scum: how strong the pale band at the water's edge is (0: none).
    /// First numbers: plantSway 1, sunDiscGlow 0.5, mirrorReach 60, grassThrough 0.5, scum 0.6. Each has a line in settings.json.</summary>
    public sealed record ShoreLook([property: JsonRequired] float PlantSway, [property: JsonRequired] float SunDiscGlow, [property: JsonRequired] float MirrorReach,
        [property: JsonRequired] float GrassThrough, [property: JsonRequired] float Scum)
    {
        /// <summary>Checked once, when it is read: a number out of range stops the load with its name.</summary>
        [JsonIgnore] public bool Checked { get; } = Check(PlantSway, SunDiscGlow, MirrorReach, GrassThrough, Scum);

        private static bool Check(float plantSway, float sunDiscGlow, float mirrorReach, float grassThrough, float scum)
        {
            if (!(float.IsFinite(plantSway) && plantSway >= 0 && plantSway <= 3)) throw new InvalidDataException($"planet.json look.shore.plantSway: {plantSway} is out of range");
            if (!(float.IsFinite(sunDiscGlow) && sunDiscGlow >= 0 && sunDiscGlow <= 4)) throw new InvalidDataException($"planet.json look.shore.sunDiscGlow: {sunDiscGlow} is out of range");
            if (!(float.IsFinite(mirrorReach) && mirrorReach >= 0 && mirrorReach <= 200)) throw new InvalidDataException($"planet.json look.shore.mirrorReach: {mirrorReach} is out of range");
            if (!(float.IsFinite(grassThrough) && grassThrough >= 0 && grassThrough <= 2)) throw new InvalidDataException($"planet.json look.shore.grassThrough: {grassThrough} is out of range");
            if (!(float.IsFinite(scum) && scum >= 0 && scum <= 1)) throw new InvalidDataException($"planet.json look.shore.scum: {scum} is out of range");
            return true;
        }
    }
}
