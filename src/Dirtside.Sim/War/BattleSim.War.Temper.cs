namespace Dirtside.Sim.Battle;

// v0.3.9 (v039-temper, issue 42, N8, the owner's G16): every soldier has a temper of his own, and earns a rank by living through fights.
// Temper (Body.Temper, 1..225; 0 not given yet): steadiness (how much courage he has and how fast fear takes it) and patience (a patient man shoots slower and truer, a hasty one faster and
// wider). It comes from his number, so it never changes and an older save's men get theirs too. Rank (Body.Rank 0..4, the metal bars on his orange shoulder): steps of fights lived through,
// each with a little courage and aim, and it says who takes over when a sergeant falls (Promote). It stands beside experience (Body.Level, war.json veterancy), which comes from kills, wounds
// and seconds in contact. Numbers: tactics.json "temper" and "ranks". Given and counted in the squad's own thinking (Lives, Steady.cs): a few compares a man four times a second.
public sealed partial class BattleSim
{
    private const int TemperSteps = 15;

    /// <summary>-1 (shaky) .. 1 (steady); 0 while he has none yet. Any thread: reads only himself.</summary>
    private static float SteadyOf(in Body b) => b.Temper == 0 ? 0 : ((b.Temper - 1) / TemperSteps - 7) / 7f;
    /// <summary>-1 (hasty) .. 1 (patient).</summary>
    private static float PatienceOf(in Body b) => b.Temper == 0 ? 0 : ((b.Temper - 1) % TemperSteps - 7) / 7f;

    /// <summary>What his number gives him. Each half is the middle of two throws, so most men are ordinary.</summary>
    private static byte TemperFor(int id)
    {
        var m = Dice.Mix((ulong)(uint)id * 6364136223846793005UL ^ 0x7E3FUL); int Throw(int at) => (int)((m >> at & 0xFFFF) % TemperSteps);
        return (byte)(1 + (Throw(0) + Throw(16)) / 2 * TemperSteps + (Throw(32) + Throw(48)) / 2);
    }

    /// <summary>His rank's numbers; null without one.</summary>
    private BattleData.RankData? RankOf(in Body b) { var s = _d.Ranks.Steps; return s is null || b.Rank == 0 || b.Rank > s.Length ? null : s[b.Rank - 1]; }

    /// <summary>Courage his temper and rank add (in a war).</summary>
    private float Heart(in Body b) => _w is null ? 0 : SteadyOf(b) * _d.Temper.Nerve + (RankOf(b)?.Nerve ?? 0);
    /// <summary>Times how fast fear takes his courage.</summary>
    private float Fears(in Body b) => _w is null ? 1 : Math.Clamp(1 - SteadyOf(b) * _d.Temper.Fear, 0.1f, 2);
    /// <summary>Times his pause between bursts: a patient man takes longer over each.</summary>
    private float Takes(in Body b) => _w is null ? 1 : Math.Clamp(1 + PatienceOf(b) * _d.Temper.Pause, 0.2f, 2);
    /// <summary>Times how wide he shoots: his rank's aim, and patience unless he is steered (then the player's hands are the patience).</summary>
    private float Wide(in Body b, bool steered = false) => _w is null ? 1 : (steered ? 1 : Math.Clamp(1 - PatienceOf(b) * _d.Temper.Aim, 0.2f, 2)) * Math.Clamp(RankOf(b)?.Aim ?? 1, 0.1f, 2);

    /// <summary>From Lives, every 5 ticks, for each able man of the squad: his temper the first time, and his fights. A fight is ranks.least seconds or more in contact, over after ranks.calm
    /// seconds without; he has to be on his feet then for it to count.</summary>
    private void Ranked(ref Body b, bool contact)
    {
        if (b.Temper == 0) b.Temper = TemperFor(b.Id); var r = _d.Ranks; var tps = ISimView.TicksPerSecond;
        if (contact) { b.FightFor = Math.Min(b.FightFor + 5, 1_000_000); b.FightAt = (int)_tick; return; } if (b.FightFor == 0 || _tick - b.FightAt < r.Calm * tps) return;
        var counts = b.FightFor >= r.Least * tps; b.FightFor = 0; if (!counts || b.Fights == ushort.MaxValue) return; b.Fights++;
        var s = r.Steps; while (s is not null && b.Rank < Math.Min(4, s.Length) && b.Fights >= s[b.Rank].Fights) b.Rank++;
    }
}
