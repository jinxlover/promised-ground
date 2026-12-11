namespace Dirtside.Sim.Battle;

// v034-sky (B03, B17): the post-crew list (the Sky guns' and Gun nests' crews, squads after the gangs), posting, crew work, supply. Made by the v0.3.4 contract with the answers that change
// nothing; owned by v034-sky from then on (fill the bodies; keep the names and signatures, other files call them).
public sealed partial class BattleSim
{
    /// <summary>A post crew's squad (Infantry + tubes + gangs .. + _postSquads). False until v034-sky raises them.</summary>
    private bool IsPostCrew(Squad q) => false;
    /// <summary>A post crew broken as one (CrewBroken's mirror).</summary>
    private bool PostBroken(Squad q) => false;
    /// <summary>MostOf for a Sky gun (shells) or a Gun nest (cartridges): its stack's room.</summary>
    private int PostRoom(Structure s, Good g) => 0;
    /// <summary>A Sky gun crewman under the hood while the building stands: hidden from the Mourners' eyes (Look skips him).</summary>
    private bool HoodHides(int j) => false;
    /// <summary>CanSteer, a crewman: the post he serves by hand (a Sky gun: SteerMode.Sky; a Gun nest: SteerMode.Nest), or null: not a post crewman.</summary>
    private string? PostFor(int i, out SteerMode mode, out int at, out int group) { mode = SteerMode.None; at = group = -1; return null; }
}
