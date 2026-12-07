using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.1.2 (artillery W2; B13 gap 14, the owner's board q44): gun pits move. Pack up (the panel's button or its key): the gun pit clicked, or every gun of the battery in hand; Set up:
// every packed gun of the battery where it stands. A right click (or Move) with a battery in hand drags its packed guns there (Walkers takes a battery with packed guns). Tow (the
// vehicle's button or its key, then a click on the gun), or a vehicle right-clicked onto a packed gun: it drives there and hooks the gun on. The rules decide (War/BattleSim.War.Tow.cs).
public sealed partial class Commands
{
    /// <summary>Pack up: for each battery in hand, the gun of the pit chosen with it, else all its guns.</summary>
    private void PackUpChosen(PlayContext c)
    {
        var any = false; for (var i = 0; i < _n; i++) { if (!Guns(_g[i]) || !_chosen.Contains(_g[i].Number)) continue; Give(c, new Order(OrderKind.PackUp, _g[i].Number, What: ChosenGun(c, _g[i].Kind) + 1)); any = true; }
        if (any) { Say("Pack up"); c.Deeds.Did("order packup"); }
    }

    /// <summary>Set up: every packed gun of each battery in hand, where it stands.</summary>
    private void SetUpChosen(PlayContext c)
    {
        var any = false; for (var i = 0; i < _n; i++) { if (!Guns(_g[i]) || !_chosen.Contains(_g[i].Number)) continue; Give(c, new Order(OrderKind.SetUp, _g[i].Number)); any = true; }
        if (any) { Say("Set up"); c.Deeds.Did("order setup"); }
    }

    /// <summary>Tow: the next click on a packed gun hooks it to the vehicle in hand (a transport: it is sent there, and the rules hook the gun on when it arrives).</summary>
    private void TowArm(PlayContext c)
    {
        var any = _truckN > 0; for (var i = 0; i < _n && !any; i++) any = _g[i].Kind == GroupKind.Vehicle && _chosen.Contains(_g[i].Number); if (!any) return; // review: only with a vehicle in hand
        _hand = Hand.Move; _armedKind = OrderKind.Tow; _then = false; _saidUntil = 0; c.Deeds.Did("order tow");
    }

    /// <summary>Review: cargo trucks in hand with Tow armed: each is told to tow the packed gun nearest the click (the rules give each truck a different gun, or none).</summary>
    private void TrucksTow(PlayContext c, Vector2 to)
    {
        for (var k = 0; k < _truckN; k++) { var o = new Order(OrderKind.Tow, -1, to.X, to.Y, Man: _trucks[k]); c.Battle.Give(o); LastOrder = o; }
        _sent = to; _sentAt = _now; _sentWar = false; _hand = Hand.Free;
    }

    /// <summary>The place number of the gun in the pit the player chose (c.ChosenBuilding), of this kind; -1: none (then every gun of the battery).</summary>
    private static int ChosenGun(PlayContext c, GroupKind kind)
    {
        if (c.ChosenBuilding < 0) return -1; Vector2? pit = null; var places = c.Battle.Places;
        foreach (ref readonly var p in places) if (p.Id == c.ChosenBuilding && GunKind(c, p) is null) { pit = new Vector2((float)p.X, (float)p.Z); break; }
        if (pit is not { } at) return -1; foreach (ref readonly var p in places) if (GunKind(c, p) == kind && Vector2.DistanceSquared(new Vector2((float)p.X, (float)p.Z), at) < 2.5f * 2.5f) return p.Id; return -1;
    }
}
