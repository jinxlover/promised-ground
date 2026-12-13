using System.Numerics;
using System.Runtime.CompilerServices;
using Dirtside.Sim;
using AirstripData = Dirtside.Sim.Battle.BattleData.AirstripData;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90): what the window knows of the airstrips, asked once for everybody who shows or clicks them: the strip in hand (StripTool.cs), the strip's panel (WarPanels.Strip.cs),
// both maps (WarMap.Strip.cs), the hands (Commands.cs). Only what the rules say (IWar.CopyStrips, CopyHangars), and its words. One for each battle; nothing here decides anything or makes garbage in a frame.
public sealed class StripBook
{
    private static readonly ConditionalWeakTable<PlayContext, StripBook> Each = new(); private static readonly AirstripData First = new();
    public static StripBook Of(PlayContext c) => Each.GetOrCreateValue(c);

    private const int Every = 5; // ticks between two questions
    private readonly StripNow[] _strips = new StripNow[16]; private readonly HangarNow[] _hangars = new HangarNow[32]; private int _n, _h; private long _at = long.MinValue;

    /// <summary>The strips of ours; through the bugs' eyes, those their bugs saw, as they saw them.</summary>
    public ReadOnlySpan<StripNow> Strips(IWar war)
    {
        if (_at > war.Tick || war.Tick - _at >= Every || _at < 0) { _at = war.Tick; _n = war.CopyStrips(_strips); _h = war.CopyHangars(_hangars); } return _strips.AsSpan(0, _n);
    }
    /// <summary>Asked afresh the next time (something was ordered).</summary>
    public void Stale() => _at = long.MinValue;

    /// <summary>The strip that is this building. False: there is none.</summary>
    public bool Find(IWar war, int number, out StripNow strip)
    {
        foreach (ref readonly var s in Strips(war)) if (s.Number == number) { strip = s; return true; } strip = default; return false;
    }
    /// <summary>The strip whose levelled ground lies under this place, or -1.</summary>
    public int Under(PlayContext c, Vector2 at)
    {
        if (c.War is not { } war) return -1; var half = Numbers(c).Level / 2;
        foreach (ref readonly var s in Strips(war)) { From(s, at, out var metre, out var aside, out var length); if (metre >= -1 && metre <= length + 1 && MathF.Abs(aside) <= half) return s.Number; } return -1;
    }
    /// <summary>A hangar stands beside it: it can't be taken down.</summary>
    public bool Held(IWar war, int number) { Strips(war); for (var i = 0; i < _h; i++) if (_hangars[i].Strip == number) return true; return false; }
    public const string HeldWords = "Hangar on it";
    /// <summary>Why Deconstruct marks nothing here (a strip with a hangar beside it), or null.</summary>
    public static string? Refuses(PlayContext c, Vector2 at) { if (c.War is not { } war) return null; var book = Of(c); return book.Under(c, at) is >= 0 and var n && book.Held(war, n) ? HeldWords : null; }
    /// <summary>That building is a strip with a hole in laid plate: who is sent there mends it.</summary>
    public static bool Mends(PlayContext c, int number) => c.War is { } war && Of(c).Find(war, number, out var s) && (s.Broken & s.Laid) != 0;
    /// <summary>A strip that is finished is no place to send men into: ground, like any other.</summary>
    public static int NotStrip(PlayContext c, int number) => number >= 0 && c.War is { } war && Of(c).Find(war, number, out _) && war.Building(number, out var b) && b.Built >= 1 ? -1 : number;

    /// <summary>The strip's numbers: as the battle goes by them now (settings), else the first ones (an online guest holds no battle data).</summary>
    public static AirstripData Numbers(PlayContext c) => c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Airstrip : First;

    // ---- Its shape

    public static Vector2 Home(in StripNow s) => new(s.X, s.Z); public static Vector2 Far(in StripNow s) => new(s.ToX, s.ToZ);
    public static float Long(in StripNow s) => Vector2.Distance(Home(s), Far(s));
    public static int Pieces(in StripNow s) => Math.Clamp((int)MathF.Round(Long(s) / MathF.Max(1, s.PieceLong)), 1, 32);
    /// <summary>Where a place lies on it: metres from its home end, to its right, and its length.</summary>
    public static void From(in StripNow s, Vector2 at, out float metre, out float aside, out float length)
    {
        var a = Home(s); var d = Far(s) - a; length = MathF.Max(0.1f, d.Length()); d /= length; at -= a; metre = Vector2.Dot(at, d); aside = at.X * d.Y - at.Y * d.X;
    }

    // ---- Its words: short, and made only when what they say changes

    public const string Holed = "Strip cut";
    /// <summary>What it can carry, from its longest whole run (m).</summary>
    public static string Loads(AirstripData a, float metres) => metres >= a.Full - 0.5f ? "full loads" : metres >= a.Light - 0.5f ? "light loads" : "no Sparrows";
    /// <summary>What it is doing or can do, in two or three words.</summary>
    public static string State(in StripNow s) => s.State switch { StripState.Levelling => "Levelling", StripState.Laying => "Laying planks", StripState.Light => "Light loads", StripState.Full => "Full loads", _ => Holed };
    /// <summary>Why no aircraft can use it now; "": none asked, or it can.</summary>
    public static string Says(StripSays says) => says switch
    {
        StripSays.NoStrip => "No strip", StripSays.Short => "Strip too short", StripSays.Cut => Holed, StripSays.Blocked => "Ends blocked", StripSays.Bugs => "Bugs on the strip", StripSays.People => "Men on the strip", StripSays.Taken => "Strip in use",
        StripSays.Wreck => "Wreck on the strip", _ => "",
    };
}
