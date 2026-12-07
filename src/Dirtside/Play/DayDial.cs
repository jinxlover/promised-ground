using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>v0.1.2 (C0 hook). OWNER: the night track (W1). The sun and moon dial on the top bar (the owner: yes), drawn from <see cref="IWar.DayAt"/>, the same clock the rules keep.
/// PlayApp calls it once a frame after the top bar. Today it draws nothing; the night track draws it. Nothing allocated per frame.</summary>
public static class DayDial
{
    /// <summary>Draws the dial for this war (null: not at war, nothing drawn).</summary>
    public static void Draw(IUi ui, IWar? war) { }
}
