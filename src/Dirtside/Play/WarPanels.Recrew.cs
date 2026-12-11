using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.5 (v035-orders, C11): Crew it again. A silent Sky gun's or Gun nest's panel (its crew all dead or gone: its word "No crew", or why the last press was refused) shows the button; the
// rules pay food and raise a new crew at the ship, who run to the gun (War/BattleSim.War.Recrew.cs). Every chosen post of ours with no crew is told.
public sealed partial class WarPanels
{
    partial void RecrewRow(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        if (b.Side != c.Me || c.Me != Side.Humans || _war is null || k.Does is not (Purpose.SkyGun or Purpose.GunNest) || !Silent(b.Why)) return;
        ui.Call("building.recrew"); if (!(ui is Ui u ? u.IconButton("order.recrew", "Crew it again", 180) : ui.Button("Crew it again", 180))) return;
        foreach (var n in Chosen(c)) if (_war.Building(n, out var one) && one.Side == Side.Humans && Silent(one.Why)) c.Battle.Give(new Order(OrderKind.Recrew, n, one.X, one.Z));
        c.Deeds.Did("recrew");
    }

    /// <summary>The post's word says nobody is at the gun (the rules' words, War/BattleSim.War.Posts.cs and Recrew.cs).</summary>
    private static bool Silent(string why) => why is "No crew" or "Needs homes" or "Not enough food";
}
