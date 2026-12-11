namespace Dirtside.Sim.Battle;

// v034-walls (B01, B02, B07, B08): the solid-line core for both sides (walls and ridges), gates, the bugs' answers. Made by the v0.3.4 contract with the answers that change nothing; owned by
// v034-walls from then on.
public sealed partial class BattleSim
{
    /// <summary>A standing piece of this line kind stops a body of that side: wheels (true) or feet. A wall stops everybody but at an open gate; a Ridge our wheels (and slows our feet).
    /// False until v034-walls fills it.</summary>
    internal static bool LineBlocks(Purpose p, Side side, bool wheels) => false;
}
