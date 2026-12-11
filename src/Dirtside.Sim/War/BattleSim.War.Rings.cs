namespace Dirtside.Sim.Battle;

// v034-hand (B18): reach rings. Made by the v0.3.4 contract answering none; owned by v034-hand from then on (read only: it changes nothing in the rules).
public sealed partial class BattleSim
{
    /// <summary>What a kind's gun reaches, its least range and its arc (degrees either side of its front, 0 all round), from weapons.json by the row's "fires" (BuildingKinds fills BuildingInfo).
    /// "howitzer", "mortar": the tube's reach and least range; "gun": the machine gun's most (the row's arc); "sky": nothing here (BuildingInfo.SkyReach carries the sky ring). A spotlight
    /// (no "fires") gives its beam's reach and arc (war.json light), so its ghost shows the fan it lights. The window draws them; the online guest has no battle data, so they ride on BuildingInfo.</summary>
    private (float Fire, float Least, float Arc) RingsOf(BattleData.BuildingData b) => b.Fires switch
    {
        "howitzer" => (_d.Howitzer.Reach, _d.Howitzer.Least, b.Arc),
        "mortar" => (_d.Mortar.Reach, _d.Mortar.Least, b.Arc),
        "gun" => (_d.Gun.Most, 0, b.Arc),
        _ => b.Does == Purpose.Light ? (_d.Light.Reach, 0, _d.Light.Arc) : (0, 0, 0),
    };
}
