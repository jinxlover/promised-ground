namespace Dirtside.Sim;

// What a player may tell the rules. The picture reads ISimView and gives Orders; it never changes the battle any other way.

public enum OrderKind : byte
{
    /// <summary>Go to X, Z and fight on the way only if shot at.</summary>
    Move,
    /// <summary>Go to X, Z and fight everything met on the way.</summary>
    Attack,
    /// <summary>Stay here and hold.</summary>
    Hold,
    /// <summary>Fall back to the nearest friendly trench or store.</summary>
    Back,
    /// <summary>The group's guns put a block of shells on the line X, Z to ToX, ToZ. What = <see cref="FireSize"/>.</summary>
    Fire,
    /// <summary>The same, in smoke.</summary>
    Smoke,
    /// <summary>Stop firing.</summary>
    Cease,
    /// <summary>Back to the computer's command.</summary>
    Auto,
}

public enum FireSize { Short, Full, UntilTold }

/// <summary>One order for one group. Orders are part of the battle: same seed and same orders at the same ticks, same battle.</summary>
public readonly record struct Order(OrderKind Kind, int Group, float X = 0, float Z = 0, float ToX = 0, float ToZ = 0, int What = 0);

public enum GroupKind : byte { Squad, Howitzers, Mortars, Household }

/// <summary>A group at a glance, for the player's eye and hand. Ammo, Nerve: 0..1.</summary>
public readonly record struct GroupInfo(int Number, Side Side, GroupKind Kind, float X, float Z, float ToX, float ToZ, int Able, int Full, float Ammo, float Nerve, bool Player, string Doing);

/// <summary>What the player would get from a fire order given now. Seconds until the first salvo lands, how loose it will be, how many of ours are inside.</summary>
public readonly record struct FireGuess(bool Can, string Why, float Seconds, float Spread, int Shells, int Left, int Enemies, int Ours, bool Seen, float Deep, float Wide);

/// <summary>What a battery is doing with its order. Lands: seconds until the next salvo bursts, out of Of. Left: salvos still to come (-1: until told). Seen: somebody watches the place.</summary>
public readonly record struct FireNow(bool Busy, bool Smoke, bool Seen, float X, float Z, float ToX, float ToZ, float Deep, float Lands, float Of, int Left);

/// <summary>A battle somebody can command. Everything here is called between steps, from one thread.</summary>
public interface ICommanded : ISim
{
    void Give(in Order order);
    int CopyGroups(Span<GroupInfo> into);
    /// <summary>The group a body belongs to, or -1.</summary>
    int GroupOf(int body);
    FireGuess Guess(in Order fire);
    /// <summary>Where the first shells of such an order should fall, one for each gun, and the block they fill (it may have been drawn to a crowd close by).</summary>
    int CopyStakes(in Order fire, Span<System.Numerics.Vector2> into, out FireNow block) { block = default; return 0; }
    /// <summary>What a battery's order has come to.</summary>
    FireNow Firing(int group) => default;
}