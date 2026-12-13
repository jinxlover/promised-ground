using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.3.10 (v0310-picture): planet.json look.strip: how airstrips and hangars look, the picture only. Every key is needed. Near: a holed or mended piece closer to the eye than this (m) is drawn cell by
    /// cell, its holes where the craters are; farther off as one model. Trolleys: a hangar's trolleys are drawn this near (m). Hurt: a hangar under this share of its health is drawn hurt.
    /// v0.3.11: LampLow: how bright the edge lamps of a whole or mended piece burn by night while no aircraft needs it, a share of their full light (0: dark until then). LampLight: how strongly
    /// they light the planks round them.</summary>
    public sealed record StripLook([property: JsonRequired] float Near, [property: JsonRequired] float Trolleys, [property: JsonRequired] float Hurt,
        [property: JsonRequired] float LampLow, [property: JsonRequired] float LampLight);
}
