using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>v0.1.6 (shells): where and when an artillery round left its muzzle, and what it looks like. Kind None: not drawn in flight.</summary>
internal readonly record struct RoundFrom(float X, float Y, float Z, float Left, RoundKind Kind);

// v0.1.6 (shells, plan item 11): the rounds in the air. Before, a gun only booked a burst (a place and a second, Flying) and nothing flew. Now each artillery round keeps its
// muzzle and the moment it left, taken from the Shot the gun sends as it fires (or the Glue bug's mouth when it spits resin at a light), and the height it bursts at; between
// them it flies RoundPath, a plain fall under the planet's gravity, so the picture draws the rules' own flight and the round meets its burst there and then. Nothing here is
// made per tick: the rounds live in the fixed list of everything in the air (_fly), and CopyRounds fills the picture's own span.
public sealed partial class BattleSim
{
    /// <summary>Rounds put in the air so far (each one's Serial; never reused in a game).</summary>
    private int _roundsUp;

    /// <summary>The round a gun is firing now leaves from its Shot, the happening the gun has just sent (muzzle, its height above the ground there, its moment in the tick).
    /// <paramref name="munition"/>: what it carries (Howitzer, Mortar, SmokeShell or a Glue bug's grenade). Default when no Shot came just before.</summary>
    private RoundFrom Muzzle(int munition)
    {
        if (_h.Count == 0 || _h[^1].Kind != HappeningKind.Shot) return default; var h = _h[^1];
        var kind = (h.What, munition) switch
        {
            (3, SmokeShell) => RoundKind.ShellSmoke, (3, _) => RoundKind.Shell, (4, SmokeShell) => RoundKind.BombSmoke, (4, _) => RoundKind.Bomb,
            (5, BugGas) => RoundKind.PodGas, (5, BugHe) => RoundKind.PodCrude, (5, _) => RoundKind.Pod, _ => RoundKind.None,
        };
        float x = (float)h.X, z = (float)h.Z; return new RoundFrom(x, _g.Drawn(x, z) + h.Lift, z, (_tick - 1 + h.At) * Dt, kind);
    }

    /// <summary>A Glue bug's resin at a spotlight leaves its mouth (as its grenades do, BattleSim.Fight.cs Lob): 0.8 m ahead of it towards X, Z, 1.2 m up, at <paramref name="at"/>.</summary>
    private RoundFrom Mouth(int i, float x, float z, float at)
    {
        ref var b = ref _b[i]; float dx = x - b.X, dz = z - b.Z, d = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)); float mx = b.X + dx / d * 0.8f, mz = b.Z + dz / d * 0.8f;
        return new RoundFrom(mx, _g.Drawn(mx, mz) + 1.2f, mz, (_tick - 1 + at) * Dt, RoundKind.PodResin);
    }

    /// <summary>The round just booked flies from <paramref name="from"/>: it bursts 0.1 m above the ground at its spot (as Blast does), at its Due. The gun's Shot (its flash and
    /// smoke) is turned to the way the round really leaves, so the flash points along its flight.</summary>
    private void Flies(ref Flying f, in RoundFrom from)
    {
        f.Round = from.Kind; f.Serial = ++_roundsUp; f.FromX = from.X; f.FromY = from.Y; f.FromZ = from.Z; f.Left = MathF.Min(from.Left, f.Due - 0.05f); f.ToY = _g.Drawn(f.X, f.Z) + 0.1f;
        if (_h.Count > 0 && _h[^1] is { Kind: HappeningKind.Shot } shot && (float)shot.X == from.X && (float)shot.Z == from.Z)
            _h[^1] = shot with { From = Vector3.Normalize(RoundPath.Way(new Vector3(f.FromX, f.FromY, f.FromZ), new Vector3(f.X, f.ToY, f.Z), f.Due - f.Left, 0)) };
    }

    /// <summary>The angle above level (radians) a round leaves at from X, Z to burst at ToX, ToZ when it flies arc times the root of the range in seconds (the guns' own sum):
    /// what the howitzer tank's barrel is shown laid at.</summary>
    private float LaunchPitch(float x, float z, float toX, float toZ, float arc)
    {
        float dx = toX - x, dz = toZ - z, d = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)), flight = MathF.Max(0.5f, arc * MathF.Sqrt(d)), rise = _g.Drawn(toX, toZ) - _g.Drawn(x, z);
        return MathF.Atan2(rise + 0.5f * global::Dirtside.Sim.Planet.Gravity * flight * flight, d);
    }

    /// <summary>The artillery rounds in the air now, oldest first (<see cref="ISimView.CopyRounds"/>).</summary>
    public int CopyRounds(Span<RoundView> into)
    {
        var n = 0;
        for (var i = 0; i < _flyN && n < into.Length; i++)
        {
            ref readonly var f = ref _fly[i]; if (f.Round == RoundKind.None) continue;
            into[n++] = new RoundView(f.Serial, f.Round, f.Round is >= RoundKind.Pod and <= RoundKind.PodResin or RoundKind.Stone /* v0.3.3 (v033-bomber): a Mourner's stone */ or RoundKind.Dart /* v0.3.10 (contract) */ ? Side.Bugs : Side.Humans /* v0.3.2 (contract): the kinds after the pods are the ship's (orbit) */, f.FromX, f.FromY, f.FromZ, f.X, f.ToY, f.Z, f.Left, f.Due);
        }
        if (_w is not null) DartsOut(into, ref n); // v0.3.10 (v0310-rocket-bug)
        return n;
    }
}
