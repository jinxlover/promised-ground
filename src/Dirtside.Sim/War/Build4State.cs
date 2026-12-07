namespace Dirtside.Sim.Battle;

// Build 4's new war state, written once by the contracts step (C0) so every track saves into fixed places. Plain numbers in fixed arrays: saved with the war,
// nothing allocated while the war runs. Each track fills its own part; until then everything here stays empty and changes nothing.

// v0.1.2 (C0): the yards, the power net and the sonic fence went with the turn away from belts and power.

/// <summary>A tunnel the Hive digs (owned by the tunnels track; hive.json "tunnel"; War/BattleSim.War.HiveDig.cs). State: 0 none, 1 digging, 2 waiting (the ground heaves), 3 open (pouring),
/// 4 spent (its bugs fight on top), 5 fallen in, 6 going (its nests walk to where they go down).
/// Nest, Second: the nests that ride it (-1 none). From: the bug building it starts at (-1: the open ground). Hole: the bug hole's building number (-1 none yet).
/// Since: when it came to this state. Due: the tick its decided step lands (it passes the Hive's seat). Ways, Way: turning points and the next one (HiveMind.TunnelWayX/Z).
/// X, Z: the head. StartX/Z: where it went down. AimX/Z: what it came for; HoleX/Z: where it comes up. Dug: metres dug. Paid: food paid.
/// MarkX/Z, MarkR, MarkAt: the rough mark our side feels, how far off it may be, when it was put. AtOpen, Lost: bugs inside when it opened, and those of them the Hive has counted lost.
/// Under: it comes up beneath our men (lesson "beneath"). Felt: our side feels it now. Told: the player was told of it. Post: a listening post hears it. Sent: its nests were told to attack. Blocked: it ran into a fence it didn't know.</summary>
internal struct Tunnel
{
    public byte State; public int Nest, Second, From, Hole, Since, Due, Ways, Way, MarkAt, AtOpen, Lost, Paid; public float X, Z, StartX, StartZ, AimX, AimZ, HoleX, HoleZ, Dug, MarkX, MarkZ, MarkR;
    public bool Under, Felt, Told, Post, Sent, Blocked;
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
