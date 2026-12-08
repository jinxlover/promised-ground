namespace Dirtside.Sim.Battle;

// v0.1.2 (C0 hooks). OWNER: the rooms track (W4): men inside buildings, rooms and windows. The call sites are laid once (Men.cs shot path; every "inside a building" test asks
// InBuilding / WhereIs.InBuilding) so no other track edits them for this; the rooms track fills the bodies here. Filled by rooms W4 (Battle/Rooms.cs). Nothing allocated.
public sealed partial class BattleSim
{
    /// <summary>The body a shot from shooter at target meets when either stands in a room of a building: the room list (the friend check inside walls; a man in a room is met from
    /// the open only at a window or a breach, mostly hidden). Otherwise what the open-ground search found (hit, or -1). From the men's threads: reads only (Battle/Rooms.cs InsideHit).</summary>
    private int InsideShot(int shooter, int target, int hit) => InsideHit(shooter, target, hit);

    /// <summary>Whether a body is inside a building: a bunker or hospital (Where 3) or a room (Where 6, rooms W4). Every such test in the rules asks here.</summary>
    private static bool InBuilding(in Body b) => WhereIs.InBuilding(b.Where);
}
