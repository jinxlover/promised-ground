using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>A battle nobody can command, so the window works before (or without) the orders part: takes orders and does nothing with them.</summary>
public sealed class StandInOrders(ISim battle) : ICommanded
{
    public void Step() => battle.Step(); public long Tick => battle.Tick; public IReadOnlyList<KindInfo> Kinds => battle.Kinds; public IReadOnlyList<string> Items => battle.Items; public ReadOnlySpan<BodyView> Bodies => battle.Bodies; public ReadOnlySpan<PlaceView> Places => battle.Places;
    public ReadOnlySpan<Happening> Happenings => battle.Happenings; public float Ground(double x, double z) => battle.Ground(x, z); public double HalfSize => battle.HalfSize; public ulong Seed => battle.Seed;
    public void Give(in Order order) { } public int CopyGroups(Span<GroupInfo> into) => 0; public int GroupOf(int body) => -1; public FireGuess Guess(in Order fire) => default;
}
