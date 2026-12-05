using Dirtside.Live;
using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>
/// Build 4 draw hook (C0 contract), owned by the yards-look track. The yards' belts: painted ground tiles with direction arrows and moving surfaces, Factorio's style in our own drawing, and the items riding them drawn many at once. IWar.CopyYards, CopyLanes, CopyRiders, CopyYardThings.
/// Made by <see cref="WarYard"/> in a war and called once a frame from its <see cref="WarYard.Frame"/>. Empty until its track fills it; it must not allocate per body.
/// </summary>
public sealed class BeltDraw(LiveContext c, IWar war)
{
    private readonly LiveContext _c = c; private readonly IWar _war = war;

    /// <summary>Once a frame.</summary>
    public void Frame(LiveContext c) { }
}
