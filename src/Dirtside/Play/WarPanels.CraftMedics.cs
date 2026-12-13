using System.Globalization;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-medics-lifter, issue 83; docs/v0310/20-aircraft-plan.md 5.7): what a Lifter Mach 1 with a Medic team says of its own work. The words are kept: none is made in a frame.
public sealed partial class WarPanels
{
    private static readonly string[] FetchWords = [.. Enumerable.Range(0, 33).Select(n => n == 0 ? "Fetching wounded" : string.Create(CultureInfo.InvariantCulture, $"Fetching {n} wounded"))], BringWords = [.. Enumerable.Range(0, 33).Select(n => string.Create(CultureInfo.InvariantCulture, $"Bringing {n} in"))];

    /// <summary>Task Wounded: how many are still to be brought in (TaskReach), or, once it has left them, how many it brings.</summary>
    private static string MedicWords(in CraftView a) { var left = (int)MathF.Max(0, a.TaskReach); return left == 0 && a.Wounded > 0 ? BringWords[Math.Min(a.Wounded, BringWords.Length - 1)] : FetchWords[Math.Min(left, FetchWords.Length - 1)]; }

    /// <summary>It stands in its bay with its team aboard and leaves wounded men alone for now: Why says what keeps it in, not how its last flight ended (the rules see to that, BattleSim.War.CraftMedics.cs).</summary>
    private static bool StaysFor(in CraftView a) => a.Medics >= 0 && a.Why is CraftWhy.TooFar or CraftWhy.BugsNearThem or CraftWhy.RocketNearThem or CraftWhy.OurFireThere;
}
