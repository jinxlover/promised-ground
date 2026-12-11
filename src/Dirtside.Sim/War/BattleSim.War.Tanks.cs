namespace Dirtside.Sim.Battle;

// Build 4 (C0 contract): vehicles a works raises (recipe "raises"). The gun truck is Build 3's (BattleSim.War.Armed.cs). The howitzer tank (recipe howitzer_tank, war.json "gunTank")
// is the steer-rules track's; the battle tank, the Ox (recipe ox, war.json "battleTank"), the ox track's (BattleSim.War.Tank.cs).
public sealed partial class BattleSim
{
    /// <summary>Why a works can't begin the vehicle its recipe raises now, or "" when it can.</summary>
    private string VehicleWhyNot(string raises) => raises switch
    {
        "gun_truck" => ArmedWhyNot(),
        "howitzer_tank" => GunTankWhyNot(),
        "ox" => OxWhyNot(),
        "thatch" => ThatchWhyNot(), // v0.3.4 (v034-thatch, B04): the Thatch (BattleSim.War.Thatch.cs)
        _ => "Not in this build",
    };

    /// <summary>The works has finished the vehicle its recipe raises: the gun truck (BattleSim.War.Armed.cs), the howitzer tank (BattleSim.War.GunTank.cs) or the Ox (BattleSim.War.Tank.cs). One thread.</summary>
    private void RaiseVehicle(Structure s)
    {
        switch (_d.Recipes[s.Recipe].Raises) { case "howitzer_tank": RaiseGunTank(s); break; case "ox": RaiseOx(s); break; case "thatch": RaiseThatch(s); /* v0.3.4 (v034-thatch) */ break; default: RaiseArmed(s); break; }
    }
}
