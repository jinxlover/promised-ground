using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Net;

/// <summary>
/// v0.3: the guest's war (plan 2.4): it holds no rules, only its own side's view as the host sends it, and answers every question the window asks of a war from that.
/// Its Step takes the next tick from a short buffer that follows the host's ticks (online.json match.bufferMs; holds the last when dry, steps twice when too full). Orders, steering
/// and questions go to the host (Order, Steer, Ask frames); answers come about one round trip late. Its ground is made from the seed and mended by the host's ground record and pages.
/// mp-netwar makes it every IWar / ICommanded / IBugWar / ISideWar / IChanging member (in RemoteWar*.cs files, its own); it checks every count and index of every frame.
/// The window (mp-warwin) makes it with <see cref="Make"/> off the window thread, as it makes a BattleSim, steps it in StepOnce, and calls Frame once a frame.
/// Wave 0 contract stub: the members here and their meaning are fixed; it shows an empty war on the agreed ground. mp-netwar fills it.
/// </summary>
public sealed partial class RemoteWar : ISim, IEarthed, ISideWar, IMatchLink, IDisposable
{
    private RemoteWar(OnlineStart start, Earth earth) { Start = start; Earth = earth; HalfSize = start.War().Half; Seed = start.Seed; }

    /// <summary>The guest's war for this start: the ground made from the seed (BattleSim.GroundOf), nothing else yet. Blocks for as long as making a war's ground takes.</summary>
    public static RemoteWar Make(OnlineStart start) => new(start, BattleSim.GroundOf(start.Seed, start.War()));

    public OnlineStart Start { get; }
    public Earth Earth { get; }

    // ---- ISimView
    public long Tick { get; private set; }
    public IReadOnlyList<KindInfo> Kinds => [];
    public IReadOnlyList<string> Items => [];
    public ReadOnlySpan<BodyView> Bodies => default;
    public ReadOnlySpan<PlaceView> Places => default;
    public ReadOnlySpan<Happening> Happenings => default;
    public float Ground(double x, double z) => Earth.Height(x, z);
    public double HalfSize { get; }
    public ulong Seed { get; }
    /// <summary>The next tick from the buffer (window's stepping, as BattleSim.Step).</summary>
    public void Step() { }

    // ---- ISideWar: this PC's side; the host already looked through its eyes.
    public Side PlayerSide => Start.Side;
    public Side Viewer => Start.Side;
    public bool HivePlayed => Start.Side == Side.Bugs;
    public bool PlayedByPerson(Side side) => side == Side.Humans || side == Side.Bugs;

    /// <summary>Window thread, once a frame: messages from the pipe, timers, lines.</summary>
    public void Frame(double now) { }

    // ---- IMatchLink
    public MatchState State => MatchState.Waiting;
    public Side PausedBy => Side.Nobody; public float PauseLeft => 0; public int MyPausesLeft => 0; public int TheirPausesLeft => 0;
    public bool WishPause(bool pause) => false;
    public float GoneLeft => 0;
    public int CopyChat(Span<ChatLine> into) => 0; public int ChatVersion => 0;
    public bool Say(string text) => false;
    public Side Winner => Side.Nobody; public EndWhy EndWhy => EndWhy.Won;
    public void Leave() { }
    public void WantAgain(bool wants) { }
    public bool IWantAgain => false; public bool TheyWantAgain => false; public OnlineStart? Next => null;
    public (float Up, float Down) Rate => (0, 0);

    public void Dispose() { }
}
