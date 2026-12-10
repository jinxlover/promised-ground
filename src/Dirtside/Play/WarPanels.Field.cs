using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.2 (v032-field, G15, G19; contract hooks in WarPanelsV032.cs). The "Fall back here" switch on a finished trench line, bunker or supply depot of ours (one flag for our side: pressing
// it on another moves it, on the flagged one takes it down), and a depot's first line when it runs short of ammunition. Plain words, no pulse, no sound.
public sealed partial class WarPanels
{
    /// <summary>A finished trench line or bunker of ours: the flag switch.</summary>
    partial void FlagRow(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k) { if (b.Side == Side.Humans && k.Does is Purpose.Trench or Purpose.Bunker) FlagButton(c, ui, b); }

    /// <summary>A standing supply depot of ours: "No ammunition" or "Running short", then the flag switch (an ammo crate has neither).</summary>
    partial void DepotRows(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        if (b.Side != Side.Humans || k.Does != Purpose.Depot) return;
        if (b.Supply == 2) ui.Text("No ammunition", Red, 14); else if (b.Supply == 1) ui.Text("Running short", Amber, 14);
        FlagButton(c, ui, b);
    }

    private static void FlagButton(PlayContext c, IUi ui, in BuildingNow b)
    {
        var on = b.FallBack; var words = on ? "[Fall back here]" : "Fall back here"; ui.Call("order.fallflag");
        if (ui is Ui u ? u.IconButton("order.fallflag", words, 180, null, on) : ui.Button(words, 180)) { c.Battle.Give(new Order(OrderKind.FallFlag, b.Number, What: on ? 0 : 1)); c.Deeds.Did("fall flag"); }
    }
}
