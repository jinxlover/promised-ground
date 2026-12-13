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
    /// <summary>Ropes: its men go down by rope (they hang out while Doing is Ropes). GunYaw, GunPitch: where its gun points, from its own nose (radians).</summary>
    public bool Ropes; public float GunYaw, GunPitch;
    /// <summary>v0310-rocket-bug: it breaks away from a dart along BreakYaw, until this tick at least (0: it doesn't).</summary>
    public int Breaks; public float BreakYaw;
    /// <summary>v0310-hangar: where on its way to its bay it is, over the ground (Nowhere: it isn't). Whoever gives it another way over the ground sets this to Nowhere first.</summary>
    public CraftGoes Goes;
    /// <summary>v0310-hangar, second half. Passes: how many passes of Load hang under it; Belts: for how many its cannon has shells; Coal: it has coal for a flight (the flight takes it all); Rounds, Rockets: what a
    /// Billygoat's gun and pods hold. Who fires takes from these, and sets Load to Crew with the last pass.</summary>
    public byte Passes, Belts; public bool Coal; public int Rounds, Rockets;
    /// <summary>v0310-hangar: Held: the seconds it has waited its turn to come down. On its way out (Goes): Called, for something the player ordered; Beside, only to wait beside the strip; OutSince, the battle second it
    /// was sent; RunX, RunZ, where its run begins, or where it waits beside the strip (Beside, ToBeside), RunBack: toward the home end.</summary>
    public float Held, OutSince, RunX, RunZ; public bool Called, Beside, RunBack;
    /// <summary>v0310-hangar: it leaves a strip that isn't its own only to fly to the one its bay is at (FliesOver); its next second in the air ends this.</summary>
    public bool Over;
    /// <summary>v0310-lift. Flown: metres flown since it was coaled. GunAt: the battle second its door guns fire next; GunLeft, GunRight: the bug each fires at, its Id + 1 (0 none).</summary>
    public float Flown, GunAt; public int GunLeft, GunRight;
    /// <summary>v0310-hangar: the tick from which it may try its way to its bay again: it couldn't get on and made room for the others (GivesUpIn), or stands as well as it can (StepsAside).</summary>
    public int InAgain;
}

/// <summary>One strip (v0310-strip). Number: its building's (0: free). Height, ToHeight: the levelled plane at its two ends, metres above sea level. Laid, Broken: a bit for each piece from X, Z on.
/// Longest: its longest sound run (m), worked out only when a bit changes. Rolls: the Number of the aircraft that has it (0 none). KeepUp: how many Sparrows circle.
/// v0310-strip: Levelled, Stoned, Paid: a bit for each piece whose ground is levelled, whose stone lies, that was paid for. Piece: how long one piece is (m; kept, as strip.json's may change).
/// With Rolls only: DueAt, the battle second it begins to roll or touches down; DueFrom, DueTo, the metres of the strip it needs.</summary>
internal struct StripSlot { public int Number; public float X, Z, ToX, ToZ, Height, ToHeight, Longest; public uint Laid, Broken; public StripState State; public int Rolls; public byte KeepUp;
    public uint Levelled, Stoned, Paid; public float Piece, DueAt, DueFrom, DueTo;
    /// <summary>A bit for each piece. Filled: its hole is filled, the rest of its mending isn't done. MendPaid: its mending was paid for. Bare: its planks were carried off. Shut: bugs stand in it.
    /// Right, Left: the lane beside it is levelled on that side (looking from the home end); RightHoles, LeftHoles: with a hole in it.</summary>
    public uint Filled, MendPaid, Bare, Shut, Right, Left, RightHoles, LeftHoles;
    /// <summary>Stood: something of it was laid once. Whole: it was finished at this length. Afford: what it can pay for, a bit each (1 mending, 2 planks, 4 a new piece). Open: the air before its
    /// ends is clear (1 the home end, 2 the far end). Until: the second the aircraft that has it is off the plate; NextAt: from when the next may have it; RedUntil, RedFrom, RedTo: the lamps for one
    /// that gave way to the next while it still rolled. Says, SaysAt: the last answer an aircraft got, and when.</summary>
    public bool Stood, Whole; public byte Afford, Open; public float Until, NextAt, RedUntil, RedFrom, RedTo; public StripSays Says; public float SaysAt;
    /// <summary>What the bugs last saw of each piece (read only where a person plays them).</summary>
    public StripSeen Seen; }

/// <summary>An airstrip's bits as the bugs last saw each piece (v0310-strip). As in <see cref="StripSlot"/>.</summary>
internal struct StripSeen { public uint Laid, Broken, Levelled, Stoned, Right, Left, RightHoles, LeftHoles; }

/// <summary>One hangar (v0310-hangar). Number, Strip: the buildings' (0: free, none). Its two bays are places 2k and 2k + 1 of the bays' list.</summary>
internal struct HangarSlot
{
    public int Number, Strip;
    /// <summary>At: the building's place in the list (its Number is asked too); X, Z, Yaw: where it stands, its front toward the strip. Earth: team-seconds of work its ground takes. Levelled: that is done.</summary>
    public int At; public float X, Z, Yaw, Earth; public bool Levelled;
}

/// <summary>One bay (v0310-hangar). Craft: the Number of the aircraft that lives in it (0 none). Left: seconds until it is ready. Fixed: the load the player fixed (Crew: the crew choose).
/// State Building: one is being made there, paid by the hangar's line; Craft is 0 until it is done.</summary>
internal struct BaySlot
{
    public int Craft; public BayState State; public CraftLoad Load, Fixed; public float Left;
    /// <summary>Second half. Job: what the labourers do to it now; Done of Time: the seconds of it; Paid: its goods were taken from the store. Hangs: the load the crew chose for it; Want: one asked for once, until it
    /// flies (a strike). Wait: why nothing goes on.</summary>
    public BayJob Job; public float Done, Time; public bool Paid; public CraftLoad Hangs, Want; public BayWait Wait;
    /// <summary>v0310-trolley: who works at it: the place among the labourers + 1, 0 nobody. Hand0 leads: he fetches and brings the trolley; Hand1 is his mate, who lifts with him; Hand2 helps. Late: the seconds in a row that
    /// Done stood still because they weren't where the work is; Sent: somebody else was sent meanwhile. Holds: Hand0 has the trolley of this work in his hands. Cart0 to Cart3: where the man behind each trolley of this bay
    /// (a wing's loads, belts, coal, the big bomb) stood when it was left, in the hangar's frame (Spot); 0: it is at the store. They belong to the bay, and stay when its aircraft changes.</summary>
    public int Hand0, Hand1, Hand2; public float Late; public bool Sent, Holds; public int Cart0, Cart1, Cart2, Cart3;
}

/// <summary>Why a bay stands still (v0310-hangar). Kept in saves: append only.</summary>
internal enum BayWait : byte { None, Hands, Shells, Coal, Rockets, Iron, Fire }

/// <summary>One dart in the air (v0310-rocket-bug). Number 0: free. From: the Id of the Rocket bug that fired it; Target: the Number of the aircraft it follows (0: it lost it).</summary>
internal struct DartSlot
{
    public int Number, From, Target; public float X, Y, Z, VX, VY, VZ, Age;
    /// <summary>v0310-rocket-bug. Serial: its number among the rounds shown (RoundView). Far: metres flown. Hot: it goes for a fire, at HotX, HotY, HotZ (Target is 0 then).</summary>
    public int Serial; public float Far; public bool Hot; public float HotX, HotY, HotZ;
    /// <summary>The falling clinker it goes for, by its Serial among the rounds (0: none).</summary>
    public int Clinker;
    /// <summary>It has bent over from its stalk: what it was raised for has been in front of it, and it chooses for itself.</summary>
    public bool Bent;
}

/// <summary>The one request (v0310-asks). Number 0: none. Squad1: the squad that asks, + 1. Who: the sergeant's first number (Body.Born, or his Id when that is 0), which he keeps when he changes squads.
/// Since, Until: battle seconds.</summary>
internal struct AskSlot { public int Number, Squad1, Who; public AskWhat What; public float X, Z, ToX, ToZ, Since, Until; public AskState State;
    /// <summary>Load: what he would have dropped (Crew: no Sparrow is asked for). For: what troubles them. Own1: the very squad he leads, + 1 (Squad1 is the first of those joined with it). Calm: the seconds its trouble has
    /// been gone. Covered: a Billygoat's circle lay there already when he asked for bombs, so that is no answer.</summary>
    public CraftLoad Load; public AskFor For; public int Own1, Calm; public bool Covered;
    /// <summary>The Number of the Warren he wants bombed (0: it is something else).</summary>
    public int Of; }
