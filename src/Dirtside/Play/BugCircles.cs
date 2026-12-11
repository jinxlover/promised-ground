using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// v0.2.1 (track v021-bugui): the bug player's circles on the ground, in a war played as the bugs. The link's circles (the Great Comb's and every standing Comb's, <see cref="IWar.CopyLinks"/>):
/// inside them every household takes orders. Each household with a Beadle carries its own small circle (hive.json linkPsybug): it takes orders anywhere. Over each chosen household
/// that has no Beadle, a dim ring: it refuses an order outside the circles. While an order waits for its click, or such a household is chosen, the point under the mouse shows red
/// where it lies outside every circle (<see cref="IBugWar.InNestRange"/>).
/// </summary>
public sealed class BugCircles : IPlayPart
{
    /// <summary>The link's colour (v0.3.4, v034-hand: also the bug player's meeting place and the place ring by a Grow card's ghost).</summary>
    internal static readonly Vector4 LinkInk = new(0.62f, 0.02f, 0.42f, 0.55f);
    private static readonly Vector4 BeadleInk = new(0.86f, 0.70f, 0.30f, 0.55f), BareInk = new(0.50f, 0.48f, 0.43f, 0.55f), Out = new(0.95f, 0.10f, 0.05f, 0.9f);
    private readonly IWar? _war; private readonly LinkNow[] _links = new LinkNow[256]; private readonly NestNow[] _nests = new NestNow[2048]; private int _linksN, _nestsN; private long _asked = -100;
    private Vector2? _mouse;

    public string Name => "Bug circles";
    /// <summary>Drawn early, under the panels and the words.</summary>
    public int Order => 45;

    public BugCircles(PlayContext c) => _war = c.War;

    public void Update(PlayContext c, PlayInput input) => _mouse = _war is not null && !input.OverPanel ? c.Ground(input.Mouse) : null;

    public void Draw(PlayContext c, IUi ui)
    {
        if (_war is not { } w || !BugUi.Playing(c) || c.MapOpen || c.Direct != DirectView.None || c.Battle is not IBugWar bugs) return;
        if (w.Tick - _asked >= 10 || w.Tick < _asked) { _asked = w.Tick; _linksN = w.CopyLinks(_links); _nestsN = bugs.CopyNests(_nests); }
        for (var i = 0; i < _linksN; i++) ui.Ring(new Vector2(_links[i].X, _links[i].Z), _links[i].Reach, LinkInk, 2.5f);
        var own = c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Hive.LinkPsybug : 80f; var bareChosen = false;
        for (var i = 0; i < _nestsN; i++)
        {
            ref var h = ref _nests[i]; var at = new Vector2(h.X, h.Z); var chosen = c.Chosen.Contains(h.Group);
            if (h.Psybugs > 0 && own > 0) ui.Ring(at, own, chosen ? BeadleInk with { W = 0.9f } : BeadleInk, chosen ? 2.5f : 1.5f);
            else if (chosen && !h.Wild) { ui.Ring(at, 6, BareInk, 2); bareChosen = true; }
        }
        if ((bareChosen || BugHands.ArmedNow != BugHands.Hand.None || c.Armed) && _mouse is { } m && !bugs.InNestRange(m.X, m.Y))
        {
            ui.Ring(m, 3, Out, 2.5f); ui.Line(m - new Vector2(2.2f, 2.2f), m + new Vector2(2.2f, 2.2f), Out, 2.5f); ui.Line(m + new Vector2(-2.2f, 2.2f), m + new Vector2(2.2f, -2.2f), Out, 2.5f);
        }
    }

    public void Dispose() { }
}
