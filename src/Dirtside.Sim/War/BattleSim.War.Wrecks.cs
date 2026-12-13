using System.Numerics;

namespace Dirtside.Sim.Battle;

// Build 5 (C0, critic C11). OWNER: the vehicles-wire track (wave 4); builders (W2) and place-rules (W3) call AddWreck and ClearWreck.
// A vehicle that is destroyed (truck, Sower, Plough; v0.1.2 armour W4: the Ox and the howitzer tank too) leaves a wreck that stays until it is cleared: by Deconstruct, or by workers sent to it. Wrecks are their own fixed list
// (WarState.Wrecks), so a wreck never holds one of the 80 truck places. A wreck blocks nobody and is never mended (owner, Q4), and since v0.3.9 it is low cover (the owner's G17, BattleSim.War.Shelter.cs); clearing it gives back war.json
// wrecks.ironBack of its price in iron. Nothing here is made while the war runs. One thread.
public sealed partial class BattleSim
{
    /// <summary>A wreck from now on at x, z, facing yaw, giving ironBack iron when cleared. Its number (never given twice), or -1 when every place is taken (then the oldest goes first).</summary>
    /// <param name="lies">v031-melee (plan 07 A.8): how it lies (0 on its wheels, 1 side, 2 roof), with 0x80 set when it rolled to its left (Wreck.Lies, WreckView.Lies).</param>
    /// <param name="bugsSaw">v0.3.10: the bugs saw it come to lie there, though they don't watch the ground.</param>
    internal int AddWreck(float x, float z, float yaw, WreckKind kind, int ironBack, byte lies = 0, bool bugsSaw = false)
    {
        if (_w is not { } w || !float.IsFinite(x + z + yaw)) return -1; var list = w.Wrecks; var at = -1;
        for (var i = 0; i < list.Length && at < 0; i++) if (!list[i].Used) at = i;
        if (at < 0 && kind == WreckKind.Carcass) return -1; // v0.3.5 (v035-bugs review): a big dead bug never pushes a wreck or a ruin out; it rots as any body
        if (at < 0) { var oldest = int.MaxValue; for (var pass = 0; pass < 2 && at < 0; pass++) for (var i = 0; i < list.Length; i++) if ((pass == 1 || list[i].Kind == WreckKind.Carcass) && list[i].Number < oldest) { oldest = list[i].Number; at = i; } w.WreckCount--; ShadowGone(list[at]); } // full: the oldest gives its place (v0.3.4, v034-hive: a ruin's shadow ends its ruin); v0.3.5 (v035-bugs review): the oldest carcass first
        list[at] = new Wreck { Used = true, Number = w.NextWreck++, X = x, Z = z, Yaw = yaw, Kind = kind, IronBack = Math.Max(0, ironBack), Lies = lies, Fell = _tick, BugSaw = bugsSaw || BugsSeated && w.BugSight.Watched(x, z) /* v0.3.10: before their eyes: shown at once */ }; w.WreckCount++; return list[at].Number;
    }

    /// <summary>The wreck of this number is cleared: its iron lies there as a pile for labourers to carry. The iron given back, or -1 when there is no such wreck.</summary>
    internal int ClearWreck(int number)
    {
        if (_w is not { } w) return -1; var list = w.Wrecks;
        for (var i = 0; i < list.Length; i++)
        {
            if (!list[i].Used || list[i].Number != number) continue; var iron = list[i].IronBack; float x = list[i].X, z = list[i].Z; var was = list[i]; list[i] = default; w.WreckCount--; ShadowGone(was); /* v0.3.4 (v034-hive, B15): a cleared ruin's shadow: the ruin is gone first (its block down) */ if (iron > 0) SetDown(x, z, Good.Iron, iron); /* v0.1.2 (B1 2.1): a pile where it lay, never the ship */ return iron;
        }
        return -1;
    }

    /// <summary>The nearest wreck within reach of x, z: its number, or -1.</summary>
    internal int WreckNear(float x, float z, float reach)
    {
        if (_w is not { } w) return -1; var best = -1; var most = float.MaxValue;
        for (var k = 0; k < w.Wrecks.Length; k++) { ref readonly var r = ref w.Wrecks[k]; if (!r.Used) continue; var d = Vector2.DistanceSquared(new(r.X, r.Z), new(x, z)); var h = CarcassHalf(k); if (d < most && d <= MathF.Max(reach * reach, h * h)) { most = d; best = r.Number; } } // v0.3.5 (v035-bugs review): a carcass anywhere on its block
        return best;
    }

    /// <summary>What a truck place's body leaves when it is destroyed: a truck, a Sower (its Shell), a Plough, and (v0.1.2, armour W4; B13 gap 12) the Ox and the howitzer tank; -1: nothing.</summary>
    private int WreckOf(in Body b) => b.Shell == SowerShell ? (int)WreckKind.Sower : _d.Kinds[b.Kind].Name switch
    {
        "truck" => (int)WreckKind.Truck, "plough" => (int)WreckKind.Plough, "battle_tank" => (int)WreckKind.Ox, "howitzer_tank" => (int)WreckKind.HowitzerTank, "thatch" => (int)WreckKind.Thatch /* v0.3.4 (v034-thatch) */, _ => -1,
    };

    /// <summary>The iron clearing a wreck of this kind gives back: war.json wrecks.ironBack of the iron it cost (the truck and Plough at the ship, the Sower at the gun works).</summary>
    private int IronBackOf(WreckKind kind)
    {
        var iron = kind switch
        {
            WreckKind.Truck => MakeOf(Made.Transport)?.Iron ?? 0, WreckKind.Plough => MakeOf(Made.Plough)?.Iron ?? 0,
            WreckKind.Sower => RecipeIron("gun_truck"), WreckKind.Ox => RecipeIron("ox"), WreckKind.HowitzerTank => RecipeIron("gun_tank"), WreckKind.Thatch => RecipeIron("thatch") /* v0.3.4 (v034-thatch) */,
            WreckKind.Sparrow => MakeIron("sparrow"), WreckKind.Billygoat => MakeIron("billygoat"), WreckKind.LifterMach1 => MakeIron("lifter_mach_1"), /* v0.3.10: the hangar's makes (war.json makes, not recipes), by the names in craft.json */ _ => 0,
        };
        return (int)MathF.Round(iron * Math.Clamp(kind is WreckKind.Sparrow or WreckKind.Billygoat or WreckKind.LifterMach1 ? _d.Craft.IronBack /* v0.3.10 (contract) */ : _d.Wrecks.IronBack, 0, 1));
    }
    private int MakeIron(string name) { foreach (var m in _d.Makes) if (m.Name == name) return m.Iron; return 0; }
    private int RecipeIron(string name) { foreach (var r in _d.Recipes) if (r.Name == name) return r.Iron; return 0; }

    /// <summary>Build 5 (C11): truck place <paramref name="truck"/> was destroyed (from <see cref="Thrown"/>, after its riders are out). Any vehicle of ours becomes a wreck where it
    /// stood, and the body is taken away at once, so its place is free for the next truck (FreeTruck, NextTruck) and nothing rots. One thread.</summary>
    private void Wrecked(int truck)
    {
        ref var b = ref _b[truck]; if (b.Act != Act.Dead || b.Gone || _w is null) return; var kind = WreckOf(b); if (kind < 0) return;
        byte lies = 0; if (IsVehicle(truck) && _drive[truck - FirstTruck].Id == b.Id && _drive[truck - FirstTruck].Lies != 0) { ref readonly var d = ref _drive[truck - FirstTruck]; lies = (byte)(d.Lies | (d.Tip < 0 ? 0x80 : 0)); } // v031-melee: a wreck keeps the way it lay
        AddWreck(b.X, b.Z, b.Yaw, (WreckKind)kind, IronBackOf((WreckKind)kind), lies); b.Shell = 0; TakeOff(truck);
    }

    /// <summary>Build 5 (war.json vehicleLooks.wreckAt): a truck, Sower or Plough whose health falls to this share of its full is destroyed (0: when it dies). Twice a second, one thread.</summary>
    private void WreckWorn()
    {
        var at = _d.VehicleLooks.WreckAt; if (at <= 0) return; var first = FirstTruck;
        for (var t = 0; t < TruckSlots; t++) { ref var b = ref _b[first + t]; if (b.Act != Act.Dead && !b.Gone && b.Hp > 0 && b.Hp <= b.Full * at && WreckOf(b) >= 0) Kill(first + t, Vector3.Zero, 0, 0); }
    }

    /// <summary>Every wreck; for the bugs' eyes (v0.3.10) only those they have looked at, so no wreck tells where a strip is, or where one came down behind our lines. Their own big dead they always know.</summary>
    public int CopyWrecks(Span<WreckView> into)
    {
        if (_w is not { } w) return 0; var n = 0;
        for (var k = 0; k < w.Wrecks.Length && n < into.Length; k++) { ref readonly var r = ref w.Wrecks[k]; if (r.Used && (r.BugSaw || r.Kind == WreckKind.Carcass || !BugEyes || ShowAllNow)) into[n++] = new WreckView(r.Number, r.X, r.Z, r.Yaw, r.Kind, r.IronBack, r.Lies, CarcassHalf(k), r.Fell); } // v0.3.5 (v035-bugs review): a carcass's block size
        return n;
    }
}
