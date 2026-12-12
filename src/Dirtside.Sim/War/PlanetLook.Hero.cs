using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.3.8 (contract; the speed track's): planet.json look.hero, the picture only. Every key is needed (a missing one stops the load by name).
    /// The close-up beauty's share follows the zoom: all of it while the view is narrower than Near (m across), none once it is wider than Far, eased between; all of it in first person. Render/HeroShare.cs reads it (frame.hero.x).
    /// First numbers: near 40, far 80. Each has a line in settings.json.</summary>
    public sealed record HeroLook([property: JsonRequired] float Near, [property: JsonRequired] float Far)
    {
        /// <summary>Checked once, when it is read: a number out of range stops the load with its name.</summary>
        [JsonIgnore] public bool Checked { get; } = Check(Near, Far);

        private static bool Check(float near, float far)
        {
            if (!(float.IsFinite(near) && near > 0)) throw new InvalidDataException($"planet.json look.hero.near: {near} is out of range");
            if (!(float.IsFinite(far) && far > 0)) throw new InvalidDataException($"planet.json look.hero.far: {far} is out of range");
            return true;
        }
    }
}
