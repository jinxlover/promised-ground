using Dirtside.Live;
using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>
/// Build 4 draw hook (C0 contract), owned by the tunnels track. Bug holes and tremors: the heave before a hole opens (Heave happenings), the hole itself, and the rough tremor marks our side feels. IWar.CopyTremors.
/// Made by <see cref="WarYard"/> in a war and called once a frame from its <see cref="WarYard.Frame"/>. Empty until its track fills it; it must not allocate per body.
/// </summary>
public sealed class HoleDraw(LiveContext c, IWar war)
{
    private readonly LiveContext _c = c; private readonly IWar _war = war;

    /// <summary>Once a frame.</summary>
    public void Frame(LiveContext c) { }
}
