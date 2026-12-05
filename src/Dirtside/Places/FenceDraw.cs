using Dirtside.Live;
using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>
/// Build 4 draw hook (C0 contract), owned by the fence track. The sonic fence: posts, the thin line between them, and the thump's ring and dust (from Thump happenings). IWar.CopyFence.
/// Made by <see cref="WarYard"/> in a war and called once a frame from its <see cref="WarYard.Frame"/>. Empty until its track fills it; it must not allocate per body.
/// </summary>
public sealed class FenceDraw(LiveContext c, IWar war)
{
    private readonly LiveContext _c = c; private readonly IWar _war = war;

    /// <summary>Once a frame.</summary>
    public void Frame(LiveContext c) { }
}
