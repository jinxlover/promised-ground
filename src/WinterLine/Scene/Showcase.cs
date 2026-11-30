using System.Numerics;

namespace WinterLine.Scene;

/// <summary>
/// Named timelines for captures (--events NAME): "look" is the look-test scene; "single:&lt;munition&gt;[:fuze[:surface]]"
/// is one round landing at <see cref="Spot"/> 0.3 s in (comparison clips put two captures of the same spot side by side);
/// "kill" is the RPG hit and burning wreck at the spot; "set" is every munition type, one after another, along a line.
/// </summary>
public static class Showcase
{
    /// <summary>Open, fairly flat snow in front of the trench (x, z).</summary>
    public static readonly Vector2 Spot = new(6f, 6f);
    public const float At = 0.3f;

    public static Timeline Timeline(string name)
    {
        if (name == "look")
            return Scene.Timeline.Default();
        var parts = name.Split(':');
        switch (parts[0])
        {
            case "single":
            {
                if (parts.Length < 2)
                    throw new ArgumentException("--events single:<munition>[:fuze[:surface]] needs a munition id.");
                var m = Munitions.Get(parts[1]);
                var fuze = parts.Length > 2 ? Enum.Parse<Fuze>(parts[2], ignoreCase: true) : m.DefaultFuze;
                var surface = parts.Length > 3 ? Enum.Parse<Surface>(parts[3], ignoreCase: true) : Surface.SnowOverSoil;
                var lift = surface == Surface.VehicleHull ? 1.3f : 0f;
                var e = m.Fill switch
                {
                    FillType.Fuel => new TimelineEvent(At, EventKind.VehicleKill, new Vector3(Spot.X, 0.8f, Spot.Y), Vector3.Zero, 1f, 42) { Munition = m.Id },
                    FillType.Smoke when m.Kind == "smoke_grenade" => new TimelineEvent(At, EventKind.SmokeGrenade, new Vector3(Spot.X, 0f, Spot.Y), Vector3.Zero, 1f, 28) { Munition = m.Id, Life = 14f },
                    _ => new TimelineEvent(At, EventKind.ShellImpact, new Vector3(Spot.X, lift, Spot.Y), FlightOf(m), 1f, 21)
                    { Munition = m.Id, Fuze = fuze, Surface = surface },
                };
                return new Timeline([e], -0.5f, 16f, -0.5f);
            }
            case "kill":
            {
                var flight = Vector3.Normalize(new Vector3(1f, -0.02f, -0.4f));
                return new Timeline(
                [
                    new TimelineEvent(At, EventKind.ShellImpact, new Vector3(Spot.X, 1.3f, Spot.Y), flight, 1f, 41)
                    { Munition = Munitions.Rpg.Id, Surface = Surface.VehicleHull, Name = "rpg_hit" },
                    new TimelineEvent(At + 0.4f, EventKind.VehicleKill, new Vector3(Spot.X, 0.8f, Spot.Y), Vector3.Zero, 1f, 42)
                    { Munition = Munitions.FuelFire.Id, Name = "kill" },
                ], -0.5f, 20f, -0.5f);
            }
            case "set":
            {
                // Every type, 2.2 s apart, left to right along a line in front of the trench.
                var list = new List<TimelineEvent>();
                var types = new (Munition M, Fuze F, Surface S)[]
                {
                    (Munitions.Grenade, Fuze.PointDetonating, Surface.SnowOverSoil),
                    (Munitions.Autocannon30, Fuze.PointDetonating, Surface.SnowOverSoil),
                    (Munitions.Mortar81, Fuze.PointDetonating, Surface.SnowOverSoil),
                    (Munitions.Rpg, Fuze.PointDetonating, Surface.VehicleHull),
                    (Munitions.TankAp, Fuze.PointDetonating, Surface.VehicleHull),
                    (Munitions.TankHe, Fuze.PointDetonating, Surface.SnowOverSoil),
                    (Munitions.Howitzer155, Fuze.PointDetonating, Surface.SnowOverSoil),
                    (Munitions.Howitzer155, Fuze.Delay, Surface.SnowOverSoil),
                    (Munitions.Howitzer155, Fuze.Airburst, Surface.SnowOverSoil),
                    (Munitions.Mine, Fuze.Delay, Surface.SnowOverSoil),
                    (Munitions.Smoke81, Fuze.PointDetonating, Surface.SnowOverSoil),
                };
                for (var i = 0; i < types.Length; i++)
                {
                    var (m, f, s) = types[i];
                    var x = -26f + 5.2f * i;
                    list.Add(new TimelineEvent(0.3f + 2.2f * i, EventKind.ShellImpact, new Vector3(x, s == Surface.VehicleHull ? 1.3f : 0f, 8f),
                        FlightOf(m), 1f, 60 + i) { Munition = m.Id, Fuze = f, Surface = s });
                }
                list.Add(new TimelineEvent(0.3f, EventKind.SmokeGrenade, new Vector3(-29f, 0f, -6f), Vector3.Zero, 1f, 80) { Munition = Munitions.SmokeGrenade.Id, Life = 30f });
                list.Add(new TimelineEvent(1.0f, EventKind.VehicleKill, new Vector3(27f, 0.8f, -5f), Vector3.Zero, 1f, 81) { Munition = Munitions.FuelFire.Id });
                return new Timeline(list, -0.5f, 30f, -0.5f);
            }
        }
        throw new ArgumentException($"Unknown --events '{name}' (look, single:<munition>[:fuze[:surface]], kill, set).");
    }

    /// <summary>A line of flight from the west at the munition's usual angle.</summary>
    public static Vector3 FlightOf(Munition m)
    {
        var a = m.FallAngleDeg * MathF.PI / 180f;
        return new Vector3(MathF.Cos(a), -MathF.Sin(a), 0f);
    }
}
