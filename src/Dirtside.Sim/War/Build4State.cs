namespace Dirtside.Sim.Battle;

// Build 4's new war state, written once by the contracts step (C0) so every track saves into fixed places. Plain numbers in fixed arrays: saved with the war,
// nothing allocated while the war runs. Each track fills its own part; until then everything here stays empty and changes nothing.

/// <summary>The factory's yards (owned by the yards track): squares of the ground where belts, arms, boxes and electric machines stand on a grid.
/// Only the yard records live here; the grid and its belts are the yards track's to add (in this class, fixed, saved).</summary>
internal sealed partial class YardBook
{
    /// <summary>Yards a side may have (works.json yards.most 8; the array is the most the file may ask for).</summary>
    public const int Most = 8;
    /// <summary>By yard: its number, the middle, half its width in metres, its side, and whether it is used.</summary>
    public readonly Yard[] Yards = new Yard[Most]; public int Count;
}

internal struct Yard { public int Number; public float X, Z, Half; public Side Side; public bool Used; }

/// <summary>The war's power net (owned by the power track; contract in EXEC4.md section 0; rules in War/BattleSim.War.Power.cs). Poles are war-level, not buildings and not in yards.
/// Two poles link when each is within the other's wire reach; linked poles form one grid. Grids are formed again only when a pole is added or lost (<see cref="Version"/>), never each tick.
/// Plain numbers in fixed arrays: saved with the war, nothing allocated while it runs.</summary>
internal sealed class PowerNet
{
    public const int Poles = 2000, Links = 8000, Grids = 512, Steam = 512, Buckets = 4096, Cell = 32;
    /// <summary>By pole: where, size (0 small, 1 medium, 2 big), side, its grid (-1 none), whether it stands. Used: the slot holds a pole (standing, or still rising: Built below 1).
    /// Kind: its building row (war.json small_pole...). Wires: how many wires leave it.</summary>
    public readonly float[] PoleX = new float[Poles], PoleZ = new float[Poles]; public readonly byte[] PoleSize = new byte[Poles]; public readonly Side[] PoleSide = new Side[Poles];
    public readonly int[] PoleGrid = Minus(Poles); public readonly bool[] PoleUp = new bool[Poles]; public int PoleN;
    public readonly bool[] PoleUsed = new bool[Poles]; public readonly float[] PoleBuilt = new float[Poles]; public readonly int[] PoleKind = new int[Poles]; public readonly byte[] PoleWires = new byte[Poles];
    /// <summary>Wires: the two poles of each.</summary>
    public readonly int[] LinkA = new int[Links], LinkB = new int[Links]; public int LinkN;
    /// <summary>By grid: what its engines gave and its machines asked for over the last half second (kW), and the share everything on it runs at (0..1). Poles: how many stand in it.
    /// Asked: what things that are not buildings (belt runs, arms) asked for since the last half second (<c>AskPowerAt</c>), added to the next count.</summary>
    public readonly float[] Supply = new float[Grids], Demand = new float[Grids], Share = new float[Grids], Asked = new float[Grids]; public readonly int[] GridPoles = new int[Grids]; public int GridN;
    /// <summary>The steam chain's pieces (pump, pipe, boiler, engine): the building's number and place in the war's list, which grid its engine feeds (-1 none), and which steam net it is in.
    /// Water and steam are sums per half second. Sig: what the pieces were when the nets were last formed.</summary>
    public readonly int[] SteamBuilding = new int[Steam], SteamGrid = Minus(Steam), SteamSlot = new int[Steam], SteamNet = new int[Steam]; public int SteamN, SteamNets, SteamSig = -1;
    /// <summary>By steam net, this half second: water pumped, steam the fed boilers could make, steam the engines could use, steam used; fed boilers in it; the steam engines get (0..1).</summary>
    public readonly float[] NetWater = new float[Steam], NetBoil = new float[Steam], NetEngine = new float[Steam], NetUsed = new float[Steam], NetRatio = new float[Steam]; public readonly int[] NetBoilers = new int[Steam], NetHas = new int[Steam];
    /// <summary>By building place in the war's list: the grid a powered building is on (-1 none), as the last half second found it.</summary>
    public readonly int[] BuildingGrid = Minus(WarState.Most + 64);
    /// <summary>Grows when a pole is added or lost: the grids are formed again then.</summary>
    public int Version, FormedVersion = -1;
    /// <summary>The poles by place: the first pole in each bucket of <see cref="Cell"/> m squares, and the next in the same bucket (-1: none). Made again with the grids.</summary>
    public readonly int[] Head = Minus(Buckets), Next = Minus(Poles);
    /// <summary>Scratch while grids are formed: each pole's root, and each root's grid.</summary>
    public readonly int[] Up = new int[Poles], Named = new int[Poles];
    private static int[] Minus(int n) { var a = new int[n]; Array.Fill(a, -1); return a; }
}

/// <summary>The sonic fence (owned by the fence track, War/BattleSim.War.Fence.cs): its thump posts, and the bands between two working posts that bugs can't tunnel under.
/// Formed again from the fence buildings every half second (after the power step); what a post keeps (its beat, its hurt) is carried over by building and post.</summary>
internal sealed class FenceBook
{
    public const int Most = 1024, MostPosts = 2048;
    /// <summary>By stretch: the fence building (its Number), the two posts' places, and whether both posts work now.</summary>
    public readonly FenceBand[] Bands = new FenceBand[Most]; public int Count; public int Version;
    /// <summary>Every post of every fence of ours that isn't a ruin, in the order of the buildings, post by post along each line.</summary>
    public readonly FencePost[] Posts = new FencePost[MostPosts]; public int PostN;
    /// <summary>Scratch while the posts are formed again: the posts as they were.</summary>
    [Save.Made("scratch, filled before each use")] public readonly FencePost[] Was = new FencePost[MostPosts];
}

internal struct FenceBand { public int Building; public float AX, AZ, BX, BZ; public bool Working; }

/// <summary>A thump post. Building: the fence's Number; Slot: its place in WarState.Buildings; K: which post along the line (0 at its start). Share: the power it gets (0..1).
/// Beat: 0..1 towards its next thump. Hurt: what enemy blasts did to it since the fence was last mended whole. Up: the fence stands. Broken: hurt past fence.postHp. Works: up, not broken, powered.</summary>
internal struct FencePost { public int Building, Slot, K; public float X, Z, Share, Beat, Hurt; public bool Up, Broken, Works; }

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
