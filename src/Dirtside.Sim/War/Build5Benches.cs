namespace Dirtside.Sim.Battle;

/// <summary>Build 5 (item 7, vehicles-wire W4): the truck's benches, from bodies.json "benches". Read in BattleData.Load.</summary>
public sealed partial class BattleData
{
    public required BenchesData Benches;

    /// <summary>Seats in a truck (a squad), how many of them are on the right bench (seat 0, the sergeant, sits last on it, by the tailgate; the rest of the right bench from the front,
    /// then the left bench from the front); the front seat's distance ahead of the truck's middle, seat to seat, each bench out from the middle (m); and where men climb in over the
    /// tailgate, this far behind the middle. The truck model's own seat list (truck.vehicle.json "seats") is the same 11 seats.</summary>
    public sealed record BenchesData(int Seats = 11, int Right = 5, float Front = -0.05f, float Pitch = 0.6f, float Side = 0.95f, float Door = 3.9f);
}
