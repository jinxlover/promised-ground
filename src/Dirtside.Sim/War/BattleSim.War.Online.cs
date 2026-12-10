using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3 contract (online war; E:/Dirtside-data/mp-prep/00-plan.md 2.4, 2.5; docs/ONLINE.md). Wave 0 wrote these with the right signatures and the simplest behaviour; mp-sim fills them.
// Every member here is called between steps on the stepping thread (PlayApp's StepOnce, or the host's own clock loop), while the window waits for the step: the same rule as ViewAs.
// With Online null (every war but an online one) nothing here changes a war.
public sealed partial class BattleSim
{
    [Save.Made("the window's; set again when an online war is opened")] private IOnlineSeat? _online;
    [Save.Made("made again when the war becomes online; one tick's view")] private SideShown? _farShown;
    [Save.Made("made again when the war becomes online; a rejoin sends the changed pages")] private GroundBook? _groundBook;

    /// <summary>The far player's seat, or null: not an online war. Set once, between steps, before the first online step (NetHost does it); setting it makes the far side's view
    /// buffers and the ground record. Null again ends it.</summary>
    public IOnlineSeat? Online
    {
        get => _online;
        set { _online = value; _farShown = value is null ? null : new SideShown(_b.Length, IWar.MostBuildings + 64); _groundBook = value is null ? null : new GroundBook(); }
    }

    /// <summary>The far side's own view of the last step (ShowFor), or null outside an online war.</summary>
    public SideShown? FarShown => _farShown;
    /// <summary>The ground record for the far side, or null outside an online war.</summary>
    public GroundBook? GroundBook => _groundBook;

    /// <summary>Whether a person plays this side: the person here (<see cref="PlayerSide"/>), or the person far away while they are connected (the computer looks after a side whose
    /// person has left: <see cref="PersonLeft"/>). Every "a person plays the bugs / the computer plays the ship" switch asks this (plan 2.5). Wave 0: the person here only.</summary>
    public bool PlayedByPerson(Side side) => side != Side.Nobody && side == PlayerSide && (side != Side.Bugs || _w is not null);

    /// <summary>An order from the person who plays this side (the far player's, from NetHost). Every field is checked first (kind in range, every index in range and that side's own,
    /// every number finite and inside the map, What and the lesson index in range) and orders come at most online.json match.ordersPerSecond; a failed check drops it.
    /// Returns whether it passed. The answers (BugWhy, FetchWhy, DetachWhy, CopyMade, CopyJoined) are read right after, before any other order.
    /// Wave 0: only the person here's side, through Give.</summary>
    public bool GiveAs(Side side, in Told order) { if (side != PlayerSide) return false; Give(order); return true; }

    /// <summary>That side's person drives a body by hand (each side has its own driven body online). Wave 0: only the person here's side.</summary>
    public void SteerAs(Side side, in Steer steer) { if (side == PlayerSide) Steer(steer); }
    /// <summary>What that side's driven body can do now. Wave 0: only the person here's side.</summary>
    public SteerNow SteeringOf(Side side) => side == PlayerSide ? Steering() : SteerNow.Nobody;

    /// <summary>The person who plays this side has gone: from the next step the computer looks after it (the Hive's own mind, or the ship's HumanMind), taking over in mid-war.
    /// Wave 0: nothing.</summary>
    public void PersonLeft(Side side) { }
    /// <summary>They are back: the computer gives the side back to them. Wave 0: nothing.</summary>
    public void PersonBack(Side side) { }

    /// <summary>The far side's own view of this tick into <paramref name="into"/>: bodies, places, the dead as that side last saw them, and the happenings it may see, through that
    /// side's eyes. Called inside Step, after Show, only in an online war; it writes nothing that Show writes. Wave 0: empty.</summary>
    internal void ShowFor(Side side, SideShown into) => into.Begin(side, _tick);

    /// <summary>The ground an online guest draws, made from the seed alone (plan 2.7): the same as the host's at tick 0. Wave 0: the whole war is made and only its ground kept.</summary>
    public static Earth GroundOf(ulong seed, WarSetup war)
    {
        using var w = NewWar(seed, war); return w.Earth;
    }

    // ---- The questions asked while aiming, through the asker's side (plan 2.4). The answer must not tell that side anything its fog hides (a refusal caused by an enemy
    // building it can't see reads as if the place were free). Wave 0: each answers as the one-side question does.
    public BuildGuess CanBuild(Side side, in Told build) => CanBuild(build);
    public FireGuess Guess(Side side, in Told fire) => Guess(fire);
    public int CopyStakes(Side side, in Told fire, Span<Vector2> into, out FireNow block) => CopyStakes(fire, into, out block);
    public int CopyPosts(Side side, ReadOnlySpan<Told> go, Span<PostGuess> into) => CopyPosts(go, into);
    public EnterGuess CanEnter(Side side, int group, float x, float z) => CanEnter(group, x, z);
    public int LineUp(Side side, ReadOnlySpan<int> groups, in Told click, Span<Told> into) => LineUp(groups, click, into);
    public (bool Can, string Why) CanEntrench(Side side, in Told entrench) => CanEntrench(entrench);
    public DeconstructGuess GuessDeconstruct(Side side, float x, float z, float toX, float toZ, Span<Vector2> at) => GuessDeconstruct(x, z, toX, toZ, at);
    public bool CrateStands(Side side, int squad, float x, float z) => CrateStands(squad, x, z);
    public int DepotFor(Side side, float x, float z) => DepotFor(x, z);
    public string WhyShort(Side side, int group, out bool cut) => WhyShort(group, out cut);
    public string? JoinRefused(Side side, ReadOnlySpan<int> groups) => JoinRefused(groups);
    public bool InNestRange(Side side, float x, float z) => InNestRange(x, z);
    public bool InInfluence(Side side, float x, float z) => InInfluence(x, z);
    public float EdgeDepth(Side side, float x, float z) => EdgeDepth(x, z);

    /// <summary>IWar's lists, fog and words through that side's eyes, for NetHost's panel lists: between ViewFrom(side) and ViewFrom(Side.Nobody) every IWar answer is told as
    /// that side sees it. Only on the stepping thread right after a step, while the window waits for it, and always in try/finally (the same rule as ViewAs).</summary>
    public void ViewFrom(Side side) => ViewAs(side);
}
