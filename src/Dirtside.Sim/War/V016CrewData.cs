namespace Dirtside.Sim.Battle;

/// <summary>v0.1.6 (crews, plan item 9): where a gun's crew stand and how long each part of their work takes (war.json "gunCrew"; BattleSim.GunCrew.cs).</summary>
public sealed partial class BattleData
{
    public required GunCrewData GunCrew;

    /// <summary>Posts in the gun's own frame, turning with it: [left, ahead, turn] (m to the gun's left, m ahead of its axle, degrees he faces to the left of the barrel), in job
    /// order (<see cref="GunCrewData.Layer"/> ..): layer, loader, ammo carrier, commander, and the hand-over spot. Ready: seconds the crew make ready before each shot leaves (the layer
    /// pulls the lanyard, a mortar's loader lets the bomb go, the rest duck), counted out of the reload. Seconds after a shot: Ears (all stay ducked), Pull (the layer's follow-through),
    /// Swab (the loader at the breech), Lift (the carrier takes a shell), Carry (he brings it over), Load (the loader rams it home), Spot (the commander points).</summary>
    public sealed record GunCrewData(float[][]? Howitzer = null, float[][]? Mortar = null, float Ready = 1.0f, float Ears = 0.6f, float Pull = 0.5f, float Swab = 3.6f, float Lift = 2.0f, float Carry = 2.4f,
        float Load = 1.8f, float Spot = 3.0f, /* v0.3.1 (contract) */ float BreakAt = 40, float QuietBack = 20, /* v0.3.1 (infantry review) */ float DragBack = 6, float RescueCalm = 2)
    {
        public const int Layer = 0, Loader = 1, Ammo = 2, Commander = 3, HandOver = 4, Jobs = 4;
        /// <summary>The posts of a gun kind; a missing or short list falls back to standing round the axle.</summary>
        public float[][] PostsOf(bool mortar) => (mortar ? Mortar : Howitzer) is { Length: > HandOver } p ? p : mortar ? OwnMortar : OwnHowitzer;
        private static readonly float[][] OwnHowitzer = [[-1.1f, -1.1f, 37], [-0.5f, -1.7f, 35], [-1.5f, -2.15f, 0], [1.9f, -1.4f, 0], [-1.3f, -2.0f, 69]];
        private static readonly float[][] OwnMortar = [[-0.5f, 0, 90], [0.45f, 0.4f, -114], [1.3f, -0.35f, -90], [-0.6f, -1.3f, 0], [1.0f, 0.4f, -90]];
    }
}
