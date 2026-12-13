using System.Globalization;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-bugs-touched, issue 112): F12 Thoughts for a Rocket bug: what it is at, its missiles, and what it would fire at.
public sealed partial class DevPart
{
    /// <summary>From Words only: without a battle of this PC's own (_sim null) the panel's Update and Draw have returned long before.</summary>
    private void SnufferWords(int body)
    {
        if (!_sim!.CopySnufferThought(body, out var t)) return; var said = CultureInfo.InvariantCulture; void Add(string words) => _mindLines.Add(new LabelLine(words, Bone));
        Add("Stage: " + t.Stage switch { 0 => "walking, stalks packed", 1 => "digging in", 2 => "dug in, listening", 3 => "raising its stalks", 4 => "stalks up, aiming", 5 => "letting a missile go", 6 => "packing up", _ => "?" } + (t.Feels ? ". Feels an engine" : ""));
        Add(string.Create(said, $"Missiles: {t.Ready} of {t.Most}{(t.Up > 0 ? $", {t.Up} in the air" : "")}. ") + (t.Ready >= t.Most ? "None growing" : t.NextIn > 0 ? string.Create(said, $"Next in {t.NextIn:0} s{(t.Smokes ? "" : ", stopped: no Smoke hole")}") : t.Smokes ? "None growing: too little coal or food" : "None growing: no Smoke hole"));
        if (t.Craft != 0) Add(string.Create(said, $"Would fire at: {(t.Kind switch { CraftKind.Sparrow => "Sparrow", CraftKind.Billygoat => "Billygoat", _ => "Lifter Mach 1" })}, {t.Far:0} m{(t.Asked ? ", the one you asked for" : "")}")); else if (t.Fire) Add("Would fire at: a fire near its home");
        if (t.Waits > 0 && (t.Craft != 0 || t.Fire)) Add(string.Create(said, $"Waits {t.Waits:0.0} s between missiles"));
    }
}
