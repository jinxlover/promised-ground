using Dirtside.Live;
using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>
/// Build 4 draw hook (C0 contract), owned by the power track. The power net: poles as stand-ins with their wires, and (with Alt, or while a power thing is the tool or selected) each pole's supply square and wire reach. IWar.CopyPoles, CopyPowerLinks, CopyGrids, CopySteam.
/// Made by <see cref="WarYard"/> in a war and called once a frame from its <see cref="WarYard.Frame"/>. Empty until its track fills it; it must not allocate per body.
/// </summary>
public sealed class PowerDraw(LiveContext c, IWar war)
{
    private readonly LiveContext _c = c; private readonly IWar _war = war;

    /// <summary>Once a frame.</summary>
    public void Frame(LiveContext c) { }
}
