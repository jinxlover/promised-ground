namespace Dirtside.Sim.Save;

// The marks a builder may need. Everything without a mark is saved by itself. How to choose: docs/SAVING.md.

/// <summary>Not saved: it is made again when the world is built, or it is only of use within one step. Say how. Never for anything that remembers what happened.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
public sealed class MadeAttribute(string how) : Attribute { public string How => how; }

/// <summary>An array with a place for each of something that may get more kinds later (goods, choices). A save with fewer places still opens; the new ones start as they are built.</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class GrowsAttribute : Attribute;

/// <summary>What a number added later is in saves from before it. Only needed inside structs, and only when nought is wrong.</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class StartsAttribute(object value) : Attribute { public object Value => value; }

/// <summary>A plain number this class or struct had in older saves and no longer needs.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = true)]
public sealed class DroppedAttribute(string name) : Attribute { public string Field => name; }

/// <summary>A large array that is nearly the same as another one of the same object, which is <see cref="MadeAttribute"/>: only the differences are saved.</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class AgainstAttribute(string name) : Attribute { public string Field => name; }

/// <summary>Called once everything that was saved is back, to make again what wasn't.</summary>
public interface ILoaded { void Loaded(); }

/// <summary>
/// A large piece of the world, of which there may be thousands. It isn't copied when the game is saved: another thread takes it a little later. So whoever is about to change one
/// calls <see cref="Touch"/> first. It may hold numbers and arrays of numbers, nothing that others hold too.
/// </summary>
public abstract class SlowPage
{
    [Made("only while a save is being written")] internal SavedState? Waits; [Made("only while a save is being written")] internal Out? Early;
    public void Touch() { if (Volatile.Read(ref Waits) is { } s) s.TakeNow(this); }
}

/// <summary>The marks of what was written before saving existed. New code uses the attributes above. "Type.Field", or a type. A line that fits nothing fails the test: take it out.</summary>
internal static class Marks
{
    public static readonly Dictionary<string, string> Made = new()
    {
        ["BattleData"] = "read from the files, with the changes the save names", ["Crew"] = "threads", ["Finder"] = "scratch of one thread", ["FxList"] = "filled and emptied within one step", ["ILand"] = "made from the seed", ["PlanetLand"] = "made from the seed", ["PlanetMap"] = "made from the seed", ["Overview"] = "made from the seed",
        ["BattleSim._prepare"] = "a method", ["BattleSim._groups"] = "a method", ["BattleSim._bodies"] = "a method", ["BattleSim._look"] = "a method", ["BattleSim._snap"] = "a method", ["BattleSim._kinds"] = "made from the numbers", ["BattleSim._clock"] = "measuring only", ["BattleSim.Door"] = "belongs to the window",
        ["BattleSim.OnlyKnown"] = "belongs to the window", ["BattleSim._land"] = "scratch of one step",
        ["BattleField.Surface"] = "made from the seed", ["BattleField.Drawn"] = "made from the seed", ["BattleField.Trenches"] = "made from the seed", ["BattleField.Blocks"] = "made from the seed", ["BattleField.Items"] = "made from the seed", ["BattleField.OldCraters"] = "made from the seed",
        ["Footing._base"] = "made from the seed", ["Footing._rise0"] = "made from the seed", ["Footing._hop"] = "the trench net is dug before the battle", ["Footing._far"] = "the trench net is dug before the battle", ["Footing.NodeAt"] = "the trench net is dug before the battle",
        ["Earth._base"] = "made from the seed as it is asked for", ["Earth._baseUsed"] = "the same", ["Earth._baseN"] = "the same", ["Earth._baseClock"] = "the same", ["Earth._changes"] = "Earth.Loaded names every page once", ["Earth._trodden"] = "Earth.Loaded", ["Earth._spare"] = "empty pages",
        ["Page.X0"] = "what the picture hasn't asked for yet", ["Page.Z0"] = "the same", ["Page.X1"] = "the same", ["Page.Z1"] = "the same",
    };
    /// <summary>As <see cref="AgainstAttribute"/>.</summary>
    public static readonly Dictionary<string, string> Against = new() { ["Footing._walk"] = "_base", ["Footing._top"] = "_base" };
    /// <summary>As <see cref="GrowsAttribute"/>.</summary>
    public static readonly HashSet<string> Grows = ["Structure.Has", "Structure.Coming", "Structure.Going", "WarState.In", "WarState.Out", "WarState.InWas", "WarState.OutWas", "HiveMind.Owed", "BattleTally.Choices", "BattleTally.StuckBy"];
}
