using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Effects;

/// <summary>
/// A range to look at effects on, not a game: nobody in it, only happenings on a schedule (<c>--live range --seed N</c>).
/// 1: one 8 kg shell every twenty seconds at the middle. 2: ten big ones within a third of a second, again every sixteen. 3: fires, smokes,
/// small charges, gunfire. 4: one 40 kg bomb. 5: grenades and mortar bombs.
/// </summary>
public sealed class FxRange(ulong kind, Func<double, double, float> ground) : ISim
{
    private readonly List<Happening> _h = new(64); private Dice _d = new(kind * 77 + 5);
    public long Tick { get; private set; }
    public ulong Seed => kind;
    public double HalfSize => 300;
    public IReadOnlyList<KindInfo> Kinds { get; } = [new("soldier_rifle", Side.Humans, false, 0.4f, 1.8f, ["standard"], [])];
    public IReadOnlyList<string> Items { get; } = ["nothing"];
    public ReadOnlySpan<BodyView> Bodies => [];
    public ReadOnlySpan<PlaceView> Places => [];
    public ReadOnlySpan<Happening> Happenings => System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_h);
    public float Ground(double x, double z) => ground(x, z);

    private void Blast(double x, double z, float kg, float lift = 0)
    {
        _h.Add(new Happening(HappeningKind.Blast, _d.Unit(), -1, -1, 0, x, z, lift, new Vector3(0.3f, -0.9f, 0.1f), kg));
        _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Crater, x, z, 0, default, MathF.Cbrt(kg) * 0.91f));
    }

    public void Step()
    {
        Tick++; _h.Clear(); var t = Tick - 1;
        switch (kind)
        {
            case 1: if (t % 400 == 20) Blast(-25, 0, 8); break;
            case 4: if (t % 400 == 20) Blast(-25, 0, 40); break;
            case 2:
                if (t % 320 is >= 20 and < 27)
                    for (var i = 0; i < 2 && t % 320 - 20 < 5; i++) { var n = (int)(t % 320 - 20) * 2 + i; Blast(-25 + (n % 4 - 1.5) * 16 + _d.Range(-3, 3), (n / 4 - 1) * 15 + _d.Range(-3, 3), n % 3 == 0 ? 20 : 8); }
                break;
            case 5: if (t % 12 == 0) Blast(-25 + _d.Range(-14, 14), _d.Range(-9, 9), _d.Chance(0.4f) ? 1f : _d.Chance(0.5f) ? 0.24f : 0.05f); break;
            default:
                if (t == 2)
                {
                    _h.Add(new Happening(HappeningKind.Fire, 0, -1, -1, 60, -38, -4, 0, default, 2.6f)); _h.Add(new Happening(HappeningKind.Fire, 0, -1, -1, 60, -20, 9, 0, default, 4.5f));
                    _h.Add(new Happening(HappeningKind.Smoke, 0, -1, -1, 60, -10, -8, 0, default, 7f)); _h.Add(new Happening(HappeningKind.Smoke, 0, -1, -1, 60, -34, 12, -0.1f, default, 4f));
                }
                if (t % 30 == 0) Blast(-45 + _d.Range(-10, 10), _d.Range(-14, 14), _d.Chance(0.5f) ? 1f : 0.24f);
                for (var i = 0; i < 12; i++)
                    if (_d.Chance(i < 4 ? 0.5f : 0.06f)) _h.Add(new Happening(HappeningKind.Shot, _d.Unit(), -1, -1, 0, -4, (i - 6) * 2.2, 1.5f, new Vector3(-1, -0.045f + _d.Range(-0.015f, 0.015f), _d.Range(-0.2f, 0.2f)), i < 4 ? 12.7f : 7.6f));
                break;
        }
    }
}
