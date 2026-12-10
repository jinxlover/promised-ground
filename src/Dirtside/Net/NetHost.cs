using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Net;

/// <summary>
/// v0.3: the host's end of an online war (plan 2.4). It is the war's far seat (BattleSim.Online), takes the guest's orders, steering and questions from the pipe and gives them
/// through GiveAs, SteerAs and the side asks; after each step it makes the guest's frame from FarShown, the ground record and the panel lists (ViewFrom), Brotli-packed, and sends
/// it at online.json match.framesPerSecond; it keeps the shared pause, the chat, the drop and rejoin (PersonLeft, PersonBack), the end and Again.
/// The window (mp-warwin) calls BeforeStep and AfterStep around every step, on the stepping thread, and Frame once a frame on the window thread.
/// Wave 0 contract stub: the members and their meaning are fixed; it does nothing yet. mp-netwar fills it.
/// </summary>
public sealed class NetHost : IOnlineSeat, IMatchLink, IDisposable
{
    /// <summary>Becomes the war's far seat at once (war.Online = this). Call between steps, before the first one.</summary>
    public NetHost(BattleSim war, OnlineStart start) { War = war; Start = start; Far = Wire.Other(start.Side); war.Online = this; }

    public BattleSim War { get; }
    public OnlineStart Start { get; }
    /// <summary>The guest's side.</summary>
    public Side Far { get; }

    /// <summary>Whether the war may step now: false while paused, while waiting for the guest to be ready, and once it is over. The host's clock loop asks before each step.</summary>
    public bool MayStep => true;
    /// <summary>Stepping thread, right before a step: the guest's waiting orders and steering go in (GiveAs, SteerAs), their answers are queued.</summary>
    public void BeforeStep() { }
    /// <summary>Stepping thread, right after a step: this tick's view is taken; every match.ticksPerFrame ticks a frame is made and queued.</summary>
    public void AfterStep() { }
    /// <summary>Window thread, once a frame: messages from the pipe that aren't orders (hello, ready, ack, asks, pause, chat, gone, back, again), timers (pause, rejoin), lines.</summary>
    public void Frame(double now) { }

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
