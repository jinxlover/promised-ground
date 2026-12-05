using System.Numerics;

namespace Dirtside.Play;

/// <summary>
/// What the player has done, by name, for the tutorial and for whoever else must know: "press build.mine", "select squad", "order attack". Names: docs/CONTRACTS.md.
/// Whoever does it on the player's behalf says so (<see cref="Did"/>); who waits for it compares <see cref="Times"/> with what it was. Kept for one war, in the window only.
/// </summary>
public sealed class Deeds
{
    private readonly Dictionary<string, int> _times = [];
    /// <summary>The last one, for a log and for tests.</summary>
    public string Last { get; private set; } = "";
    public void Did(string what) { _times[what] = _times.GetValueOrDefault(what) + 1; Last = what; }
    public int Times(string what) => _times.GetValueOrDefault(what);
}

/// <summary>One thing that can be pointed at: a button, a panel. In points of the window.</summary>
public readonly record struct UiPlace(Vector2 At, Vector2 Size);
