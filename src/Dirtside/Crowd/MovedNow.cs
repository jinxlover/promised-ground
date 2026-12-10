using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Crowd;

/// <summary>
/// v0.3.1 (v031-regroup, plan 02 step 0): the bodies that moved to another place in the list since the picture last ticked: a weak household's bugs joining another, the corpses swapped
/// for them, men split off into a new squad. Each such body has a new Id (Was to Now); the parts that keep something per body (the crowd's slots, the gore's bleeders and carcasses) take
/// it over to the new Id, so the same body is drawn on: no pop in size or mud, no fall played again, no corpse rising out of the ground.
/// Asked once per tick of the picture and shared by every part: the first part to ask that tick takes the list from the rules, the others get the same list.
/// This PC's own war (BattleSim.TakeMoved) gives every move since the last ask, so the several steps of fast time lose none; a guest's war (RemoteWar.CopyMoved) gives the frame's moves
/// on its last tick. Window thread only, between steps; nothing allocated.
/// </summary>
public static class MovedNow
{
    private static readonly Moved[] _list = new Moved[4096]; private static int _n; private static long _tick = long.MinValue; private static readonly WeakReference<ISimView?> _sim = new(null); // weak: a war left behind is not kept alive by this

    /// <summary>The moves for this tick of the picture (empty: none).</summary>
    public static ReadOnlySpan<Moved> Of(ISimView sim)
    {
        if (!_sim.TryGetTarget(out var was) || !ReferenceEquals(sim, was) || sim.Tick != _tick)
        {
            _sim.SetTarget(sim); _tick = sim.Tick; _n = sim is BattleSim own ? own.TakeMoved(_list) : sim.CopyMoved(_list);
        }
        return _list.AsSpan(0, _n);
    }
}
