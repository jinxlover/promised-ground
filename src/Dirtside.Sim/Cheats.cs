namespace Dirtside.Sim;

// The developer panel's way into the rules. Like an Order, a Cheat is given between steps and is part of the battle: same seed, orders, cheats and numbers at the same ticks, same battle.

public enum CheatKind : byte
{
    // Switches. What = 1 on, 0 off.
    OursLive, TheirsLive, OneHit, EndlessAmmo, NoReload, NoPanic, NoStun,
    /// <summary>The player's guns: shells without end, no wait, no least distance.</summary>
    ArtilleryNow,
    FreezeBugs, FreezeOurs,
    /// <summary>Households take the player's orders.</summary>
    CommandBugs,
    // Once, at X, Z.
    /// <summary>All switches off.</summary>
    AllOff,
    /// <summary>What = place in <see cref="ICheatable.Puttable"/>, Many = how many.</summary>
    Put,
    /// <summary>Size = kg of explosive.</summary>
    Burst,
    // Everybody within Size metres.
    Kill, Hurt, Heal,
    /// <summary>The group What stands at X, Z at once.</summary>
    Bring,
    ClearDead, Win, Lose,
    /// <summary>The Hive learns lesson What at once (its place in hive.json "lessons"), and those it needs first (Build 3, item 2). Last, so the numbers above keep their meaning.</summary>
    Teach,
    // ---- v0.3.3 (contract; v033-ages, H02). Appended. Until the track fills them they say "Not built yet".
    /// <summary>The colony's next age step is known now (out of the queue, nothing paid back) and its section falls.</summary>
    AgeUp,
    /// <summary>The Hive's next growth work stands now, finished and unpaid, in its ring, and counts at once.</summary>
    HiveGrows,
    // ---- v0.3.10 (v0310-hand). Appended.
    /// <summary>An airstrip from X, Z, finished, with two hangars and four aircraft ready, and the research for them (War/BattleSim.War.AirfieldCheat.cs).</summary>
    Airfield,
}

public readonly record struct Cheat(CheatKind Kind, int What = 0, int Many = 0, float X = 0, float Z = 0, float Size = 0);

/// <summary>A battle that can be cheated in. Called between steps, from one thread.</summary>
public interface ICheatable
{
    /// <summary>Does it, now or at the start of the next step, and says in plain words what came of it.</summary>
    string Do(in Cheat cheat);
    bool On(CheatKind switched);
    /// <summary>What can be put into the battle. Kind: the name of the kind of body, or "" for a mixed group.</summary>
    IReadOnlyList<(string Name, string Kind, Side Side)> Puttable { get; }
    /// <summary>How many more bodies of a side fit.</summary>
    int Room(Side side);
}

/// <summary>Stands at the one door through which a battle is changed from outside, writes down what comes, and says whether it may pass.</summary>
public interface IDoor
{
    bool Pass(long tick, in Order order);
    bool Pass(long tick, in Cheat cheat);
    bool Pass(long tick, Battle.BattleData numbers);
}
