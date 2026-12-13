namespace Dirtside.Sim.Battle;

// v0.2.1 (playable bugs; track v021-humanai): the memory of the ship's computer player, in a war the person plays as the bugs (War/BattleSim.War.HumanMind.cs).
// Plain fields and fixed arrays, like AideState (Commander.cs), so it is saved with the battle as the Hive's memory is. Its lookups from names to numbers are not here: they are made
// again from the numbers after a load (BattleSim.War.HumanMind.cs HumanNames).

/// <summary>What the ship's computer player keeps between its thoughts: its seat, and the three errands it runs with one squad each (a scout, a crate for the front, a kit fitting).
/// A squad on an errand is the mind's own (taken back from the AI commander); every other squad of ours that fights is handed to the commander.</summary>
internal sealed class HumanMindState
{
    /// <summary>Its seat at the table: every decision waits war.humanAi.delay seconds and passes the hand limit, as the Hive's do (Seat.cs). Keys: a squad's number for orders about
    /// that squad, 10000 and up for economy decisions (BattleSim.War.HumanMind.cs Key...), so a newer decision replaces an older one about the same thing.</summary>
    public readonly Seat Seat = new();
    /// <summary>Its first thought was had: the names war.json lacks were written in the war's log once.</summary>
    public bool Began;
    /// <summary>The army is told to advance (the commander's Advance), and on what goal; Defend otherwise. New squads are handed over in the same mode, so they never call it off.</summary>
    public bool Attacking; public float AttackX, AttackZ;

    /// <summary>The scout: its squad (-1 none) and that squad's first man's Id (a squad's place is given again when it is spent); Stage: 1 boarding a transport, 2 riding,
    /// 3 walking, 4 getting out; since when; where it goes; the next tick a scout may leave.</summary>
    public int Scout = -1, ScoutId, ScoutStage, ScoutSince, ScoutNext; public float ScoutX, ScoutZ;
    /// <summary>The crate run: its squad (-1 none) and Id; Stage: 1 fetching, 2 carrying to the spot, 3 setting it down; since when; where it goes down.</summary>
    public int Crate = -1, CrateId, CrateStage, CrateSince; public float CrateX, CrateZ;
    /// <summary>The kit fitting: its squad (-1 none) and Id; the kit (its place in war.json kits); the fitting hall (its Number); since when; when it was last sent to the hall.</summary>
    public int Fit = -1, FitId, FitKit = -1, FitHall = -1, FitSince, FitSent;
    /// <summary>v0.3.4 (contract; v034-thatch): the tick ours first saw a flyer or a stone fell near ours (-1: not yet); where and when the last stone fell near ours.</summary>
    [Save.Starts(-1)] public int FlyerAt = -1; public float StoneX, StoneZ; [Save.Starts(-100000)] public int StoneAt = -100000;
    // ---- v0.3.5 (contract, E:/Dirtside-data/v035-prep/contract.md). Each owned by the track named. Saved.
    /// <summary>v035-shipai (C03): the bearing its wall faces, decided once when its first wall is placed (NaN: not yet).</summary>
    [Save.Starts(float.NaN)] public float WallYaw = float.NaN;
    /// <summary>v035-raid (C17): the raid errand: its Clearing squad (-1 none) and that squad's first man's Id; Stage (the raid's own numbering); since when (tick); the next tick a raid may
    /// start; the escort squad that follows it (-1 none).</summary>
    [Save.Starts(-1)] public int Raid = -1; public int RaidId, RaidStage, RaidSince, RaidNext; [Save.Starts(-1)] public int RaidEscort = -1;
    /// <summary>v0310-minds: its aircraft (BattleSim.War.HumanAir.cs). Ticks + 1, 0: none yet. StripLook: places looked at in this round for an airstrip; StripRound: rounds before it; StripBest: how bad the best place is (0: none found),
    /// from StripX, StripZ to StripToX, StripToZ. ...Next: when it may do that again. CraftHad: how many aircraft it had; CraftWaits: since when one waits in the line for goods. MedicTries: orders to go aboard so far.</summary>
    public int StripLook, StripRound, StripNext, CraftNext, CraftHad, CraftWaits, HangarNext, StrikeNext, CoverNext, LiftNext, KeepNext, MedicNext, MedicTries; public float StripBest, StripX, StripZ, StripToX, StripToZ;
    /// <summary>By the aircraft's place in the list: since when no bugs are near its circle (tick + 1, 0: there are some).</summary>
    public readonly int[] CalmAt = new int[64];
}
