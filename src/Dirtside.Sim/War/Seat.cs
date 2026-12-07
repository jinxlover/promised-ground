namespace Dirtside.Sim.Battle;

// A seat at the table: how a computer player gives its orders (Build 3, item 4). The Hive sits in one; the AI commander (wave 3) sits in another, at the Hive's chosen delay.
// Every decision waits Delay seconds before it lands (the only difference between Recruit and Expert), and no more than Hand orders land in any Per seconds, at every level.
// Fixed arrays only: nothing grows per tick. Saved with whoever owns it (every field is plain). One thread.

/// <summary>An order decided but not yet given: for which group (a nest, a squad), what, and the tick it lands. Group -1: replaced or dropped.</summary>
internal struct PendingOrder { public int Group, Due; public Dirtside.Sim.Order Order; /* v0.1.2 (bugs W1): decided where the group is (its own circle or its Psybugs), not by the Hive: no messenger needed */ public bool Here; }

internal sealed class Seat
{
    /// <summary>How many orders may wait at once; how many landed orders are remembered for the hand limit. v0.1.2 (bugs W1, B9 critic 4): the "since" clocks are as many as the owner
    /// asks for (<see cref="Size"/>; the Hive: three a place), 256 until then.</summary>
    public const int Ring = 1024, Hands = 256;
    public int Clocks => Since.Length;
    /// <summary>Orders waiting, oldest first, in a ring: Head is the oldest, Count how many places are used (some may be replaced, Group -1).</summary>
    public readonly PendingOrder[] Pending = new PendingOrder[Ring]; public int Head, Count;
    /// <summary>The ticks the last orders landed, in a ring of <see cref="Hands"/>; Landed: how many ever landed.</summary>
    public readonly int[] LandedAt = new int[Hands]; public int Landed;
    /// <summary>Since when each condition has held (-1: it doesn't). What each clock means is up to the owner of the seat.</summary>
    public int[] Since = Fresh(256);
    /// <summary>Seconds every decision waits, and the hand limit: at most Hand orders in any Per seconds. Set by the owner before it decides.</summary>
    public float Delay; public int Hand = 22; public float Per = 5;

    private static int[] Fresh(int n) { var a = new int[Math.Max(0, n)]; Array.Fill(a, -1); return a; }

    /// <summary>So many "since" clocks, every one not holding. Called once, before any decision.</summary>
    public void Size(int clocks) { if (clocks != Since.Length) Since = Fresh(clocks); }

    private int DelayTicks => (int)MathF.Round(MathF.Max(0, Delay) * ISimView.TicksPerSecond);

    /// <summary>A decision about one group: its order lands Delay seconds from now. A newer order for the same group replaces the older one and keeps its place in the line.
    /// False: the ring is full and the order is dropped (never more than one waits for each group, so only a seat with more than <see cref="Ring"/> groups gets here).</summary>
    public bool Decide(int group, in Dirtside.Sim.Order o, int tick, bool here = false)
    {
        for (var k = 0; k < Count; k++) { ref var p = ref Pending[(Head + k) % Ring]; if (p.Group == group) { p.Order = o; p.Here = here; return true; } }
        if (Count == Ring) { Squeeze(); if (Count == Ring) return false; }
        Pending[(Head + Count) % Ring] = new PendingOrder { Group = group, Due = tick + DelayTicks, Order = o, Here = here }; Count++; return true;
    }

    /// <summary>Whether one more order may land now under the hand limit.</summary>
    public bool HandFree(int tick)
    {
        var hand = Math.Clamp(Hand, 1, Hands); if (Landed < hand) return true; var window = (int)MathF.Round(MathF.Max(0, Per) * ISimView.TicksPerSecond); return tick - LandedAt[(Landed - hand) % Hands] >= window;
    }

    /// <summary>The next order that is due and may land now, taken out of the line. False: none.</summary>
    public bool Next(int tick, out PendingOrder order)
    {
        while (Count > 0 && Pending[Head].Group < 0) { Head = (Head + 1) % Ring; Count--; }
        order = default; if (Count == 0 || Pending[Head].Due > tick || !HandFree(tick)) return false;
        order = Pending[Head]; Pending[Head].Group = -1; Head = (Head + 1) % Ring; Count--; LandedAt[Landed % Hands] = tick; Landed++; return true;
    }

    /// <summary>Every waiting order is forgotten (the player has taken the bugs, F12).</summary>
    public void Clear() { Head = Count = 0; }

    /// <summary>The order waiting for one group is forgotten (it died, or went wild).</summary>
    public void Forget(int group) { for (var k = 0; k < Count; k++) { ref var p = ref Pending[(Head + k) % Ring]; if (p.Group == group) p.Group = -1; } }

    /// <summary>A condition has held, or not, this look. True while it has held for Delay seconds (at delay 0: at once); once it fails the clock starts again.</summary>
    public bool Noticed(int clock, bool holds, int tick)
    {
        if ((uint)clock >= (uint)Since.Length) return holds; ref var since = ref Since[clock]; if (!holds) { since = -1; return false; } if (since < 0) since = tick; return tick - since >= DelayTicks;
    }

    /// <summary>Replaced orders taken out of the ring, the rest kept in order.</summary>
    private void Squeeze() { var n = 0; for (var k = 0; k < Count; k++) { var p = Pending[(Head + k) % Ring]; if (p.Group >= 0) Pending[(Head + n++) % Ring] = p; } Count = n; }

    /// <summary>How many orders wait now (for tests and tools).</summary>
    public int Waiting { get { var n = 0; for (var k = 0; k < Count; k++) if (Pending[(Head + k) % Ring].Group >= 0) n++; return n; } }
}
