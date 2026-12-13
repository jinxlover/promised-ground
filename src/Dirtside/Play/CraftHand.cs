using System.Numerics;
using System.Runtime.CompilerServices;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 5.6): the one aircraft in the player's hand, for everybody who asks: the commands take and move it (CommandsCraft.cs), the panel shows it (WarPanels.Craft.cs),
// direct control takes its gun (DirectPart.Air.cs), the maps draw its circle stronger. Aircraft are called, not herded: one at a time, no box, no group number. Named by its Number, which is never used again.
public sealed class CraftHand
{
    private static readonly ConditionalWeakTable<PlayContext, CraftHand> Each = new();
    public static CraftHand Of(PlayContext c) => Each.GetOrCreateValue(c);

    /// <summary>The aircraft in hand, and the one under the mouse (0 none). The commands keep both, each frame.</summary>
    public int Chosen, Over;
    /// <summary>Somebody else wants this one taken in hand (a row of the hangar's panel); the commands take it in the next frame and clear this.</summary>
    public int Want;

    private static readonly string[] Names = ["Sparrow", "Billygoat", "Lifter Mach 1"], Icons = ["craft.sparrow", "craft.billygoat", "craft.lifter"];
    public static string Name(CraftKind kind) => Names[Math.Min((int)kind, Names.Length - 1)];
    public static string Icon(CraftKind kind) => Icons[Math.Min((int)kind, Icons.Length - 1)];

    /// <summary>The aircraft with this Number, as the player's side sees it. False: it is gone (lost: its wreck is no aircraft).</summary>
    public static bool Find(PlayContext c, IWar war, int number, out CraftView craft)
    {
        if (number > 0) foreach (ref readonly var a in AirBook.Of(c).Craft(war)) if (a.Number == number) { craft = a; return true; } craft = default; return false;
    }

    /// <summary>The bay it lives in. False: none any more (its hangar fell), or one is being found.</summary>
    public static bool Bay(PlayContext c, IWar war, int number, out HangarNow hangar, out BayNow bay)
    {
        if (number > 0) foreach (ref readonly var h in StripBook.Of(c).Hangars(war)) { if (h.Left.Craft != number && h.Right.Craft != number) continue; hangar = h; bay = h.Left.Craft == number ? h.Left : h.Right; return true; } hangar = default; bay = default; return false;
    }

    /// <summary>It stands under its hangar's roof: there the hangar answers the mouse, and its row in the panel stands for it.</summary>
    public static bool Roofed(PlayContext c, IWar war, in CraftView a)
    {
        return a.Doing is CraftDoing.Parked or CraftDoing.Readying && Bay(c, war, a.Number, out var h, out _) && war.Building(h.Number, out var b) && c.Sight?.Kinds is { } kinds /* kept there: asked each frame, and the war makes the whole list anew each time */ && (uint)b.Kind < (uint)kinds.Count && Footprint.Holds(b, kinds[b.Kind], new Vector2(a.ToX, a.ToZ), 0.5f);
    }

    /// <summary>How long it is (m): the battle's own number, else the first one (an online guest holds no battle data).</summary>
    public static float Long(PlayContext c, CraftKind kind) => c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } && (int)kind < d.Aircraft.Length ? d.Aircraft[(int)kind].Long : FirstLong[Math.Min((int)kind, FirstLong.Length - 1)];
    private static readonly float[] FirstLong = [12, 11, 15];

    /// <summary>Where it is drawn now, between the last two ticks: its middle, Y above sea level.</summary>
    public static Vector3 Drawn(in CraftView a, float blend) => Vector3.Lerp(new Vector3(a.X, a.Y, a.Z), new Vector3(a.ToX, a.ToY, a.ToZ), Math.Clamp(blend, 0, 1));

    /// <summary>It has a circle it keeps to; its far end can be moved (a route). Nothing else of it moves by a right click.</summary>
    public static bool Circles(in CraftView a) => a.Task is CraftTask.CircleAt or CraftTask.CircleOver;
}
