using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.3.8 (contract; the air track's): planet.json look.air, the picture only. Every key is needed (a missing one stops the load by name).
    /// Dust: a thin dust hanging over the ground up close, its thickness a metre (0: none). It is there only while the view is close (frame.hero.x), thins out
    /// upward over DustHeight metres, and lies only between DustNear and DustFar times the distance from the camera to where it looks, fading in and out softly.
    /// The sun lights it through the shadows, so a low sun throws shafts through it (Render/FogGrid.cs, shaders/fog_inject.comp).
    /// FogEvery: frames between a fog cell's sun rays (1 every frame; 2 every other frame, the frames between keep the cell's last light).
    /// SmallVolume, FarVolume: a cloud narrower than SmallVolume m, or whose middle is farther than FarVolume m from where the camera looks, has its light
    /// grid made at half detail (an eighth of the cells; Render/VolumePass.cs).
    /// First numbers: dust 0.0015, dustHeight 6, dustNear 0.5, dustFar 2, fogEvery 2, smallVolume 8, farVolume 60. Each has a line in settings.json.</summary>
    public sealed record AirLook([property: JsonRequired] float Dust, [property: JsonRequired] float DustHeight, [property: JsonRequired] float DustNear,
        [property: JsonRequired] float DustFar, [property: JsonRequired] int FogEvery, [property: JsonRequired] float SmallVolume, [property: JsonRequired] float FarVolume)
    {
        /// <summary>Checked once, when it is read: a number out of range stops the load with its name.</summary>
        [JsonIgnore] public bool Checked { get; } = Check(Dust, DustHeight, DustNear, DustFar, FogEvery, SmallVolume, FarVolume);

        private static bool Check(float dust, float dustHeight, float dustNear, float dustFar, int fogEvery, float smallVolume, float farVolume)
        {
            if (!(float.IsFinite(dust) && dust >= 0)) throw new InvalidDataException($"planet.json look.air.dust: {dust} is out of range");
            if (!(float.IsFinite(dustHeight) && dustHeight > 0)) throw new InvalidDataException($"planet.json look.air.dustHeight: {dustHeight} is out of range");
            // dustNear above 0 (the band's soft near end is a smoothstep from it to 1.5 times it). The settings keep the two apart (dustNear 0.1 to 1, dustFar
            // 1.1 to 8), so no pair of their values can stop a war from starting.
            if (!(float.IsFinite(dustNear) && dustNear > 0)) throw new InvalidDataException($"planet.json look.air.dustNear: {dustNear} is out of range (above 0)");
            if (!(float.IsFinite(dustFar) && dustFar > dustNear)) throw new InvalidDataException($"planet.json look.air.dustFar: {dustFar} is out of range (more than dustNear)");
            if (fogEvery is < 1 or > 8) throw new InvalidDataException($"planet.json look.air.fogEvery: {fogEvery} is out of range (1 to 8)");
            if (!(float.IsFinite(smallVolume) && smallVolume >= 0)) throw new InvalidDataException($"planet.json look.air.smallVolume: {smallVolume} is out of range");
            if (!(float.IsFinite(farVolume) && farVolume > 0)) throw new InvalidDataException($"planet.json look.air.farVolume: {farVolume} is out of range");
            return true;
        }
    }
}
