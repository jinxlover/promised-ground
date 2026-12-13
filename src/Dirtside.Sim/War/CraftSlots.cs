namespace Dirtside.Sim.Battle;

// v0.3.10 contract (issue 74, docs/reports/v0310-contract.md): what the war keeps of aircraft, strips, hangars, darts and the one request. Plain structs in fixed lists (BattleSim.V0310.cs), all
// saved by themselves. In every one nought means "nothing": a slot set to default is free, and a new field must keep to that (a number that may be 0 is kept + 1). Each struct belongs to the
// track named from now on: that track may add fields at its end. BattleSim.V0310.cs clears whole slots, so a field added here is cleared too.

/// <summary>One aircraft of ours (v0310-craft). Number 0: the slot is free. X, Y, Z: where its middle is now, Y metres above sea level; Was: the same a tick ago.</summary>
internal struct CraftSlot
{
    public int Number; public CraftKind Kind; public CraftDoing Doing; public float X, Y, Z, WasX, WasY, WasZ, Yaw, Nose, Roll, Speed, Hp, Wheels, Doors;
    /// <summary>EnginesOut: a bit for each engine that is out. Load: what hangs under it. Boxes: boxes left.</summary>
    public byte EnginesOut; public bool Firing; public CraftLoad Load; public int Boxes;
    /// <summary>Hangar, Strip: the buildings' Numbers (0 none); Bay: 0 or 1. Medics: the Medic team aboard, its squad + 1 (0 none).</summary>
    public int Hangar, Strip, Medics; public byte Bay;
    // ---- v0310-craft (BattleSim.War.Craft.cs, CraftFly.cs)
    /// <summary>What it is told (CraftAim) and where; Leg: how far it has come with it. ThenX, ThenZ: where it goes once it has left the ground.</summary>
    public CraftAim Aim; public byte Leg; public float AimX, AimZ, AimToX, AimToZ, ThenX, ThenZ;
    /// <summary>High: metres over the ground it flies at (0: craft.cruise); Round: its circle; Rise: m/s upwards; Top: the highest thing ahead of it, above sea level (0: not looked yet).</summary>
    public float High, Round, Rise, Top;
    /// <summary>Home: it is on its way home; Why: the reason; Wait: why it isn't down yet.</summary>
    public bool Home; public CraftWhy Why, Wait;
    /// <summary>v0310-down: how it falls (Doing Falling); Aim is then where its glide ends.</summary>
    public CraftFall Fall;
    /// <summary>v0310-down: the tick from which it may look again for ground to set down on (0: it hasn't looked).</summary>
    public int LookAgain;
    // ---- issue 102: what it was told to do, for the view (CraftView). Strike, cover, lift, medics' lifter and asks fill these; HomeCraft and FreeCraft empty them.
    /// <summary>Task, where, and how far round; TaskSquad1: the squad it is for, + 1 (0 none). Call: the Serial of the call it flies (0 none).</summary>
    public CraftTask Task; public float TaskX, TaskZ, TaskToX, TaskToZ, TaskReach; public int TaskSquad1, Call;
    /// <summary>Ropes: they hang out. GunYaw, GunPitch: where its gun points, from its own nose (radians).</summary>
    public bool Ropes; public float GunYaw, GunPitch;
    /// <summary>v0310-rocket-bug: it breaks away from a dart along BreakYaw, until this tick at least (0: it doesn't).</summary>
    public int Breaks; public float BreakYaw;
}

/// <summary>One strip (v0310-strip). Number: its building's (0: free). Height, ToHeight: the levelled plane at its two ends, metres above sea level. Laid, Broken: a bit for each piece from X, Z on.
/// Longest: its longest sound run (m), worked out only when a bit changes. Rolls: the Number of the aircraft that has it (0 none). KeepUp: how many Sparrows circle.</summary>
internal struct StripSlot { public int Number; public float X, Z, ToX, ToZ, Height, ToHeight, Longest; public uint Laid, Broken; public StripState State; public int Rolls; public byte KeepUp; }

/// <summary>One hangar (v0310-hangar). Number, Strip: the buildings' (0: free, none). Its two bays are places 2k and 2k + 1 of the bays' list.</summary>
internal struct HangarSlot { public int Number, Strip; }

/// <summary>One bay (v0310-hangar). Craft: the Number of the aircraft that lives in it (0 none). Left: seconds until it is ready. Fixed: the load the player fixed (Crew: the crew choose).</summary>
internal struct BaySlot { public int Craft; public BayState State; public CraftLoad Load, Fixed; public float Left; }

/// <summary>One dart in the air (v0310-rocket-bug). Number 0: free. From: the Id of the Rocket bug that fired it; Target: the Number of the aircraft it follows (0: it lost it).</summary>
internal struct DartSlot
{
    public int Number, From, Target; public float X, Y, Z, VX, VY, VZ, Age;
    /// <summary>v0310-rocket-bug. Serial: its number among the rounds shown (RoundView). Far: metres flown. Hot: it goes for a fire, at HotX, HotY, HotZ (Target is 0 then).</summary>
    public int Serial; public float Far; public bool Hot; public float HotX, HotY, HotZ;
    /// <summary>The falling clinker it goes for, by its Serial among the rounds (0: none).</summary>
    public int Clinker;
}

/// <summary>The one request (v0310-asks). Number 0: none. Squad1: the squad that asks, + 1. Who: the sergeant's first number (Body.Born, or his Id when that is 0), which he keeps when he changes squads.
/// Since, Until: battle seconds.</summary>
internal struct AskSlot { public int Number, Squad1, Who; public AskWhat What; public float X, Z, ToX, ToZ, Since, Until; public AskState State; }
