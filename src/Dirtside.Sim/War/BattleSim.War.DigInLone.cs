using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.1.2 (entrench W2, plan B6 section 6, board q23: "any lone soldier digs a foxhole"). A man picked out of his squad and told Entrench (Order.Man) digs a foxhole where he
// stands: one trench_line digIn.foxhole metres long across the way he faces, him in the middle (Structure.Fox = his squad, Structure.FoxMan = his body Id). Only when told:
// he holds there (his Alone.Go 3) and digs it with his own hands (LoneDig, from AloneTask: any thread, writes only his task). It is laid once a second by StepLone (one thread).
// Told anything else, back in his squad's order, or dead: an unfinished foxhole goes; what is dug of it stays as plain trench. Finished: plain trench, he stays in it.
public sealed partial class BattleSim
{
    /// <summary>A foxhole fits where man i stands: its two ends, across the way he faces. False: he stands in a trench already, or the ground won't take it. Reads only.</summary>
    private bool LoneFits(int i, out Vector2 a, out Vector2 b)
    {
        ref var m = ref _b[i]; var yaw = (uint)i < (uint)_alone.Length && _alone[i].Id == m.Id && !float.IsNaN(_alone[i].Yaw) ? _alone[i].Yaw : m.Yaw;
        var across = new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw)); var half = MathF.Max(0.5f, _d.DigIn.Foxhole) / 2; var p = new Vector2(m.X, m.Z); a = p - across * half; b = p + across * half;
        if (TrenchKind() < 0 || IsDug(p.X, p.Y) || m.Group >= Infantry || OnOutline(p, 0.6f, m.Group)) return false;
        return CanBuild(new Told(OrderKind.Build, -1, a.X, a.Y, b.X, b.Y, What: TrenchKind())).Can;
    }

    /// <summary>A man told alone to dig in: his work at his foxhole once it is laid (his group's thinking; any thread, writes only his task). False: nothing to dig.</summary>
    private bool LoneDig(int i, ref Task t)
    {
        ref var a = ref _alone[i]; ref var b = ref _b[i]; if (b.Job == BodyJob.Entrenching) b.Job = BodyJob.None;
        if (!a.Dig || a.Fox <= 0 || a.Go != 3 || HeldBuilding(a.Fox - 1, a.FoxSlot) is not { } s || s.Built >= 1) return false;
        t.Duty = Duty.Build; t.Other = s.Slot; t.X = a.X; t.Z = a.Z; t.Node = -1; t.Way = 0; t.Why = Why.Ordered; b.Job = BodyJob.Entrenching; b.JobOf = 0; return true;
    }

    /// <summary>Once a second, one thread (from StepDigIn): foxholes are laid for men told to dig who stand where they were told; finished ones become plain trench; one whose man no
    /// longer digs it (told otherwise, back in his squad, dead) goes, what is dug of it staying.</summary>
    private void StepLone()
    {
        var w = _w!; var kind = TrenchKind();
        for (var i = 0; i < _alone.Length && i < _b.Length; i++)
        {
            ref var a = ref _alone[i]; if (!a.Dig || a.Id != _b[i].Id) continue; ref var b = ref _b[i];
            if (!IsAlone(i) || a.Go != 3 || !b.Able || b.Group >= Infantry) { a.Dig = false; continue; } // dropped below
            if (a.Fox == 0)
            {
                if ((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z) > 2.5f * 2.5f) continue; // still on his way there
                if (CountFox() >= _d.DigIn.Most || !Room() || !LoneFits(i, out var e0, out var e1)) { a.Dig = false; continue; }
                var c = (e0 + e1) / 2; var dir = Vector2.Normalize(e1 - e0); var s = Place(kind, c.X, c.Y, MathF.Atan2(dir.X, dir.Y), 0); if (s is null) { a.Dig = false; continue; }
                s.Long = Vector2.Distance(e0, e1); s.Fox = b.Group; s.FoxMan = b.Id; s.Why = ""; s.Asked = false; Pieces(s); a.Fox = s.Number + 1; a.FoxSlot = s.Slot; a.X = c.X; a.Z = c.Y; a.Node = -1;
                if (float.IsNaN(a.Yaw)) a.Yaw = b.Yaw; w.CoverVersion++; continue;
            }
            if (HeldBuilding(a.Fox - 1, a.FoxSlot) is not { } h) { a.Dig = false; a.Fox = 0; continue; }
            if (h.Built >= 1) { h.Fox = -1; h.FoxMan = -1; a.Dig = false; a.Fox = 0; w.CoverVersion++; } // dug: plain trench, he stays in it
        }
        var all = w.Buildings;
        for (var k = 0; k < all.Count; k++)
        {
            var s = all[k]; if (s.FoxMan < 0 || s.Ruin) continue; var i = SlotOf(s.FoxMan);
            var digs = i >= 0 && i < _alone.Length && _alone[i].Id == s.FoxMan && _alone[i].Dig && _alone[i].Fox == s.Number + 1 && IsAlone(i);
            if (digs) continue; if (s.Built < 1) KeepLaid(s); else { s.Fox = -1; s.FoxMan = -1; } w.CoverVersion++;
        }
    }
}
