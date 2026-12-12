using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.3.8 (the ground track's): planet.json look.soil, the picture only. Every key is needed (a missing one stops the load by name).
    /// Parallax: how deep the ground's relief reads up close, times as made (0: flat). NearDepth: the relief is drawn on the ground within so many metres of the eye
    /// (it fades out before that; 0: none). WetGloss: the roughness of the thin water lying in the low parts of soaked ground (lower: glossier). WetDark: how much
    /// darker soaked ground gets, times as made (0: no darker). FarCalm: from far off, how much of the gap between living and dead ground goes (0: all of it kept,
    /// 1: none left); up close the full contrast stays.
    /// First numbers: parallax 1, nearDepth 40, wetGloss 0.2, wetDark 1, farCalm 0.5. Each has a line in settings.json.</summary>
    public sealed record SoilLook([property: JsonRequired] float Parallax, [property: JsonRequired] float NearDepth, [property: JsonRequired] float WetGloss,
        [property: JsonRequired] float WetDark, [property: JsonRequired] float FarCalm)
    {
        /// <summary>Checked once, when it is read: a number out of range stops the load with its name.</summary>
        [JsonIgnore] public bool Checked { get; } = Check(Parallax, NearDepth, WetGloss, WetDark, FarCalm);

        private static bool Check(float parallax, float nearDepth, float wetGloss, float wetDark, float farCalm)
        {
            if (!(float.IsFinite(parallax) && parallax is >= 0 and <= 3)) throw new InvalidDataException($"planet.json look.soil.parallax: {parallax} is out of range");
            if (!(float.IsFinite(nearDepth) && nearDepth is >= 0 and <= 200)) throw new InvalidDataException($"planet.json look.soil.nearDepth: {nearDepth} is out of range");
            if (!(float.IsFinite(wetGloss) && wetGloss is >= 0.05f and <= 1)) throw new InvalidDataException($"planet.json look.soil.wetGloss: {wetGloss} is out of range");
            if (!(float.IsFinite(wetDark) && wetDark is >= 0 and <= 2)) throw new InvalidDataException($"planet.json look.soil.wetDark: {wetDark} is out of range");
            if (!(float.IsFinite(farCalm) && farCalm is >= 0 and <= 1)) throw new InvalidDataException($"planet.json look.soil.farCalm: {farCalm} is out of range");
            return true;
        }
    }
}
