using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The Hive: what it digs, grows and wants. It speaks to its households only through orders they obey anywhere on the map (GiveHouse: Move, Attack, Back). TRACK "hive" OWNS THIS FILE AND MAY SPLIT IT.
// STAND-IN so far: it wakes all at once and then sends three nests at the ship every so often; it grows nothing.
// Real already: passive until hurt, and the orders.
public sealed partial class BattleSim
{
    private int _sentAt;

    /// <summary>One of ours hurt one of this household. They answer at once, whoever they are. One thread.</summary>
    private void Stung(Household h, int by) { if (!h.Awake) { h.Awake = true; h.AbleThen = h.Fighters; } h.StungAt = _tick; Woken(h.X, h.Z); }

    /// <summary>The first blood, or the first damage to a building of theirs. From here on it is war for good.</summary>
    private void Woken(float x, float z) { var w = _w!; if (w.WokenAt >= 0) return; w.WokenAt = _tick; Tell(NewsKind.Alarm, "The Hive is awake", x, z); }

    /// <summary>One of theirs has died. One thread.</summary>
    private void Fallen(int body) { }
    /// <summary>A bearer has come home with a body, theirs or ours. One thread.</summary>
    private void BroughtHome(int bearer, int body) { }

    /// <summary>What a worker of the Hive is asked to do (its household's thinking). True: it has been given something, and isn't a bearer now.</summary>
    private bool Employs(Household h, int i, ref Body b, ref Task k) => false;
    /// <summary>One worker bug for one tick: digging, carrying (writes only itself and its deeds). True: that was its tick.</summary>
    private bool Toils(int i, ref Body b, Household h, ref Task t, BattleData.KindData k, float pace, FxList fx) => false;
    /// <summary>A <see cref="FxKind.Toil"/> is carried out. One thread.</summary>
    private void Toiled(in Fx f) { }

    private void StepHive()
    {
        var w = _w!; if (w.WokenAt < 0 || _tick % 20 != 0 || (_tick - w.WokenAt) * Dt < _d.Hive.Wake) return; foreach (var h in _houses) if (h.Able > 0) h.Awake = true; if ((_tick - _sentAt) * Dt < _d.Hive.Between) return; _sentAt = _tick;
        for (var n = 0; n < 3; n++)
        {
            Household? best = null; var bd = 1e9f; foreach (var h in _houses) { if (h.Able == 0 || h.Able < h.Start * 0.6f || h.Plan != Plan.Mass) continue; var d = Vector2.Distance(new(h.X, h.Z), new(w.Ship.X, w.Ship.Z)); if (d < bd) { bd = d; best = h; } }
            if (best is null) return; GiveHouse(best, new Told(OrderKind.Attack, 0, w.Ship.X, w.Ship.Z));
        }
    }

    public int CopyLinks(Span<LinkNow> into) { if (_w is not { } w) return 0; var n = 0; foreach (var s in w.Buildings) { if (n == into.Length) break; if (s.Side != Side.Bugs || !s.Stands || !s.Known && !ShowAll) continue; var d = KindOf(s); if (d.Does is Purpose.Headquarters or Purpose.Tower) into[n++] = new LinkNow(s.Number, s.X, s.Z, d.Does == Purpose.Tower ? d.Reach : _d.Hive.Link); } return n; }
    /// <summary>STAND-IN: it has no thoughts yet.</summary>
    public int CopyThoughts(Span<News> into) => 0;

    /// <summary>Which way a waiting household looks: towards our ship.</summary>
    private Vector3 Facing(Household h) => new(_w!.Ship.X, 0, _w.Ship.Z);
    /// <summary>Where a household goes that is called back: home, each to its own place round the Hive.</summary>
    private void RetreatWar(Household h) { var a = h.I * 2.399f; var r = 120 + h.I % 4 * 40; h.GoX = _w!.Hive.X + r * MathF.Cos(a); h.GoZ = _w.Hive.Z + r * MathF.Sin(a); NewGoal(h, _g.CellAt(h.GoX, h.GoZ)); }
}
