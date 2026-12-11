using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.4 (v034-garrison, B09; plan E:/Dirtside-data/v034-prep/plan-v034-garrison.md section 1): the gun tower. It is a bunker row (war.json gun_tower, does "bunker") with its places up
// on a platform (ports' "y") and a turning gun ring ("ring", PortSpot.Kind 3) in the middle: the bunker's garrison code holds, feeds, gasses and evicts it as any bunker (Garrison.cs),
// and an empty one does nothing. Here: the squad's lookout up at the roof line while one of its men is inside (TowerEye; a plain bunker's at its roof too, bunker.eyeOver over it,
// because every building stands in the sight's ground at its full height and a lookout inside its own walls saw nothing past 14 m), the height a man inside is drawn at (PortLift),
// and the ring with its gunner for the picture (TowerMounts, MountView Kind 3). Nothing allocated per tick or per body.
public sealed partial class BattleSim
{
    /// <summary>The ring in the player's hands (T on the ring's gunner): the sight's word.</summary>
    private const string NestRing = "On the ring";

    /// <summary>See: a squad told into a standing bunker of ours with one of its men inside: its lookout over the middle of the roof (the row's "eye", or its height and bunker.eyeOver).
    /// See then tells the sight which building it stands in (Footing.EyeIn), so it looks over that building's own walls down to the ground round its foot.</summary>
    partial void TowerEye(Squad q, ref Vector3 eye, ref bool found)
    {
        if (_w is null || q.Enter < 0 || BunkerOf(q) is not { } s || !s.Stands || s.Men is null || s.Side != Side.Humans) return; var d = KindOf(s);
        var up = d.Eye > 0 ? d.Eye : d.Does == Purpose.Bunker ? d.Height + MathF.Max(0, _d.Bunker.EyeOver) : 0; if (up <= 0) return;
        for (var i = q.First; i < q.First + q.Count; i++) { ref readonly var b = ref _b[i]; if (b.Within != s.Number || !b.Alive || b.Gone || b.Where == WhereIs.Room) continue; eye = new Vector3(s.X, _g.Walk(s.X, s.Z) + up, s.Z); found = true; return; }
    }

    /// <summary>ShowBodies: how far above the ground a man inside a bunker stands (his place's floor: a gun tower's platform). 0 for the rest.</summary>
    private float PortLift(int i)
    {
        ref readonly var b = ref _b[i]; var w = _w; if (w is null || b.Where != 3 || b.Within < 0 || b.Port < 0 || (uint)b.Group >= (uint)Infantry || (uint)b.Group >= (uint)_enterSlot.Length) return 0;
        var slot = _enterSlot[b.Group]; if ((uint)slot >= (uint)w.Buildings.Count) return 0; var s = w.Buildings[slot]; if (s.Number != b.Within || s.Men is null) return 0;
        var d = KindOf(s); return d.Ports is null || b.Port >= PlacesIn(d, s.Men.Length) ? 0 : Spot(s, d, b.Port).Up;
    }

    /// <summary>IWar.CopyMounts: each standing gun tower of ours with a man at its ring: the ring turned to where he aims (Kind 3), firing while he fires.</summary>
    partial void TowerMounts(Span<MountView> into, ref int n)
    {
        var w = _w; if (w is null) return;
        foreach (var s in w.Buildings)
        {
            if (n >= into.Length) return; if (s.Side != Side.Humans || !s.Stands || s.Men is not { } men) continue; var d = KindOf(s); if (d.Does != Purpose.Bunker || d.Ports is null) continue;
            if (BugEyes && !StandsSeen(s)) continue; var places = PlacesIn(d, men.Length);
            for (var k = 0; k < places; k++)
            {
                var at = PortIndex(d, k); if (at < 0 || PortKind(d.Ports[at].Kind) != 3) continue; var v = men[k]; var yaw = s.Yaw + d.Ports[at].Yaw; var firing = false;
                if ((uint)v < (uint)_b.Length && _b[v].Within == s.Number && _b[v].Alive && !_b[v].Gone) { ref readonly var b = ref _b[v]; yaw = b.AimYaw; firing = b.Act == Act.Fire && b.ActTime < 0.3f; }
                into[n++] = new MountView(s.Number, 3, yaw, 0, firing); break;
            }
        }
    }
}
