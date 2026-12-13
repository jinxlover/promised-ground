using System.Globalization;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90): the Field book's cards of the aircraft, what a Sparrow carries, the airstrip and the Rocket bug: a few numbers after their words. All from the battle's files; the words of the loads are in
// data/interface.json app.fieldBook, by craft.json's names. Made once, with the rest of the book.
public sealed partial class FieldBook
{
    /// <summary>The lines of numbers after a card's words, "" for what isn't an aircraft, an airstrip or a Rocket bug.</summary>
    private static string AirFacts(BattleData d, string name, Purpose? does = null)
    {
        if (does == Purpose.Airstrip) return string.Create(CultureInfo.InvariantCulture, $"\nLight loads from {d.Airstrip.Light:0} m, full loads from {d.Airstrip.Full:0} m.");
        if (name == "bug_snuffer") return string.Create(CultureInfo.InvariantCulture, $"\n{d.Snuffer.Darts} missiles, {d.Snuffer.Reach:0} m.");
        foreach (var a in d.Aircraft) if (a.Name == name) return string.Create(CultureInfo.InvariantCulture, $"\nHealth {a.Health:0}. Speed {a.Speed:0} m/s. Crew {a.Crew}."); return "";
    }

    /// <summary>One card for each load of a Sparrow: what it is for, its passes, how near it is dangerous to ours, and the price of one pass.</summary>
    private static void Loads(List<Entry> l, BattleData d, IReadOnlyDictionary<string, BookWords> words)
    {
        for (var k = 0; k < d.CraftLoads.Length; k++)
        {
            var r = d.CraftLoads[k]; var facts = string.Create(CultureInfo.InvariantCulture, $"{r.Passes} {(r.Passes == 1 ? "pass" : "passes")}.{(r.Danger > 0 ? $" Danger to ours {r.Danger:0} m." : "")}"); var does = words.GetValueOrDefault(r.Name)?.Does ?? "";
            l.Add(new Entry(Shelf.Units, r.Name, CallAim.LoadIcon((CraftLoad)(k + 1)), r.Shown, does == "" ? facts : does + "\n" + facts, new Cost(r.Iron, 0, r.Coal, 0, Rockets: r.Rockets, Shells: r.Shells), 0, 0, -1));
        }
    }
}
