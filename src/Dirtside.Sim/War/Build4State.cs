namespace Dirtside.Sim.Battle;

// Build 4's new war state, written once by the contracts step (C0) so every track saves into fixed places. Plain numbers in fixed arrays: saved with the war,
// nothing allocated while the war runs. Each track fills its own part; until then everything here stays empty and changes nothing.

// v0.1.2 (C0): the yards, the power net and the sonic fence went with the turn away from belts and power.

/// <summary>A tunnel of the Hive (owned by the bugs track; hive.json "tunnel"; War/BattleSim.War.HiveDig.cs). v0.1.2 (bugs W1, the owner: the Tunnel bug burrows in itself and comes up at the
/// far end): State 0 none; 6 going (its Tunnel bug walks to where it goes under); 1 digging (the bug is underground, the head travels); 2 waiting (the ground heaves where it comes up);
/// 3 a pair (two holes joined for good: bodies go in one and out of the other); 5 cut (a hole was closed: those still inside come out of the other end, then the slot is free).
/// Bier, BierId: the Tunnel bug (its place in the body list and its Id). Nest: its nest. HoleA, SlotA: the first hole's Number and its place in the war's buildings (-1 none yet);
/// Hole, SlotB: the second's. Since: when it came to this state. Due: the tick its decided step lands (it passes the Hive's seat). Told: the order to dig has reached the Tunnel bug
/// (a Psybug carries it out of the Hive's circle). Ways, Way: turning points and the next one (HiveMind.TunnelWayX/Z). X, Z: the head. StartX/Z: the first hole. AimX/Z: what it came for;
/// HoleX/Z: where it comes up. Dug: metres dug. Paid: food paid. MarkX/Z, MarkR, MarkAt: the rough mark our side feels, how far off it may be, when it was put.
/// Under: it comes up beneath our men (lesson "beneath"). Felt: our side feels it now. Told: the player was told of it. Post: a listening post hears it. Blocked: unused (the fence is gone).</summary>
internal struct Tunnel
{
    public byte State; public int Bier, BierId, Nest, HoleA, SlotA, Hole, SlotB, Since, Due, Ways, Way, MarkAt, Paid; public float X, Z, StartX, StartZ, AimX, AimZ, HoleX, HoleZ, Dug, MarkX, MarkZ, MarkR;
    public bool Under, Felt, Told, Post, Ordered, Blocked;
    /// <summary>v0.2.1: ordered by the person (a war played as the bugs): it goes under and opens without the Hive's seat.</summary>
    public bool Player;
}

/// <summary>A group of what the Hive knows of us (owned by the probes track; R section 6; War/BattleSim.War.HiveProbe.cs): what it saw there and when, its probes and what they found.
/// X, Z: where the first thing it knew there stood (what lies within probe.sectorJoin joins it). SeenAt: the newest sighting. Men, Guns, Lines, Posts: what it knows there now (worked out every
/// two seconds from what it saw, never from where things truly are). Fresh: things seen there lately. Worth: the best thing there (Best its number, HasBest; Wheels: trucks seen).
/// Probes, Sent, Lost, MenSeen, Killed: probes sent there, bugs in them, bugs they lost, the most of ours they saw, ours they killed. ProbeAt: when the newest came back.
/// ShellAnswer, MenAnswer: seconds from first contact to the first shell on the newest probe, and to our men there rising by probe.reactMen (-1: no answer). Answer: the quicker of the two,
/// or the whole probe if none (Answered: known). Reach: the reach it believes we have there. ManScale: what one man of ours is worth there as its probes measured (0: not measured yet).
/// Recent, RecentAt: its probes' weight for confidence, and when that was last set.</summary>
internal struct Sector
{
    public bool Used; public float X, Z; public int SeenAt, Men, Guns, Lines, Posts;
    public int Probes, Sent, Lost, MenSeen, Killed, ProbeAt; public float ShellAnswer, MenAnswer, Reach, ManScale;
    public int Fresh, Best, RecentAt; public bool HasBest, Wheels, Answered; public float Worth, Answer, Recent;
}

/// <summary>The Hive's sectors, 32 fixed slots.</summary>
internal sealed class SectorBook
{
    public const int Slots = 32;
    public readonly Sector[] Sectors = new Sector[Slots]; public int Count;
}
