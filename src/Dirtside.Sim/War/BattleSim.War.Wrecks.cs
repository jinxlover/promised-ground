using System.Numerics;

namespace Dirtside.Sim.Battle;

// Build 5 (C0, critic C11). OWNER: the vehicles-wire track (wave 4); builders (W2) and place-rules (W3) call AddWreck and ClearWreck.
// A vehicle that is destroyed (truck, Sower, Plough) leaves a wreck that stays until it is cleared: by Deconstruct, or by workers sent to it. Wrecks are their own fixed list
// (WarState.Wrecks), so a wreck never holds one of the 80 truck places. A wreck is not cover, blocks nobody and is never mended (owner, Q4); clearing it gives back war.json
// wrecks.ironBack of its price in iron. Nothing here is made while the war runs. One thread.
public sealed partial class BattleSim
{
    /// <summary>A wreck from now on at x, z, facing yaw, giving ironBack iron when cleared. Its number (never given twice), or -1 when every place is taken (then the oldest goes first).</summary>
    internal int AddWreck(float x, float z, float yaw, WreckKind kind, int ironBack)
    {
        if (_w is not { } w || !float.IsFinite(x + z + yaw)) return -1; var list = w.Wrecks; var at = -1;
        for (var i = 0; i < list.Length && at < 0; i++) if (!list[i].Used) at = i;
        if (at < 0) { var oldest = int.MaxValue; for (var i = 0; i < list.Length; i++) if (list[i].Number < oldest) { oldest = list[i].Number; at = i; } w.WreckCount--; } // full: the oldest gives its place
        list[at] = new Wreck { Used = true, Number = w.NextWreck++, X = x, Z = z, Yaw = yaw, Kind = kind, IronBack = Math.Max(0, ironBack) }; w.WreckCount++; return list[at].Number;
    }

    /// <summary>The wreck of this number is cleared: its iron goes to the ship. The iron given back, or -1 when there is no such wreck.</summary>
    internal int ClearWreck(int number)
    {
        if (_w is not { } w) return -1; var list = w.Wrecks;
        for (var i = 0; i < list.Length; i++)
        {
            if (!list[i].Used || list[i].Number != number) continue; var iron = list[i].IronBack; list[i] = default; w.WreckCount--; if (iron > 0 && !w.Ship.Ruin) w.Ship.Has[(int)Good.Iron] += iron; return iron;
        }
        return -1;
    }

    /// <summary>The nearest wreck within reach of x, z: its number, or -1.</summary>
    internal int WreckNear(float x, float z, float reach)
    {
        if (_w is not { } w) return -1; var best = -1; var most = reach * reach;
        foreach (ref readonly var r in w.Wrecks.AsSpan()) { if (!r.Used) continue; var d = Vector2.DistanceSquared(new(r.X, r.Z), new(x, z)); if (d <= most) { most = d; best = r.Number; } }
        return best;
    }

    public int CopyWrecks(Span<WreckView> into)
    {
        if (_w is not { } w) return 0; var n = 0;
        foreach (ref readonly var r in w.Wrecks.AsSpan()) if (r.Used && n < into.Length) into[n++] = new WreckView(r.Number, r.X, r.Z, r.Yaw, r.Kind, r.IronBack);
        return n;
    }
}
