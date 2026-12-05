namespace Dirtside.Sim.Battle;

// Build 4, direct control (C0 contract, critic 3.2 and 3.13). Owned by the steer-rules track (wave 1), then blast-rules (rockets, wave 2) and ox (the battle tank, wave 3).
// The player drives one body by hand: ICommanded.Steer each frame, ICommanded.Steering for the sight and panel. Firing by hand goes through FireAlong, which dispatches by
// role to the same shots the AI fires, with the same spread, fear and back-blast rules. Every body below is a stub that changes nothing until its track fills it.
public sealed partial class BattleSim
{
    /// <summary>The player's hands on one body (<see cref="Sim.Steer"/>); Body -1 lets go. Default: nothing happens.</summary>
    public void Steer(in Steer steer) { }

    /// <summary>What the driven body can do now. Default: nobody is driven.</summary>
    public SteerNow Steering() => SteerNow.Nobody;

    /// <summary>Body <paramref name="i"/> (a place in the body list) fires by hand along yaw and pitch (radians). Dispatches by role. Returns whether a shot left.</summary>
    private bool FireAlong(int i, float yaw, float pitch) => _b[i].Role switch
    {
        Role.Launcher => RocketAlong(i, yaw, pitch),
        Role.Flamer => FlameAlong(i, yaw, pitch),
        Role.Crew or Role.Driver => CannonAlong(i, yaw, pitch),
        _ => ShotAlong(i, yaw, pitch), // rifleman, sergeant, gunner, Engineer, marksman, short gun, medic
    };

    /// <summary>A rifle or machine gun round along yaw and pitch (split from the AI's Shot by the steer-rules track).</summary>
    private bool ShotAlong(int i, float yaw, float pitch) => false;
    /// <summary>A rocket from the launcher's tube (the blast-rules track: RocketPath, back-blast).</summary>
    private bool RocketAlong(int i, float yaw, float pitch) => false;
    /// <summary>A gout of flame (the steer-rules track).</summary>
    private bool FlameAlong(int i, float yaw, float pitch) => false;
    /// <summary>A grenade thrown along yaw and pitch (the steer-rules track; G while driving).</summary>
    private bool GrenadeAlong(int i, float yaw, float pitch) => false;
    /// <summary>A tank round: the battle tank (the ox track) or the howitzer tank (the steer-rules track).</summary>
    private bool CannonAlong(int i, float yaw, float pitch) => false;

    // Taking a squad in hand takes it back from the AI commander, as any order does (critic 3.13): call TakeBack(group) (War/BattleSim.War.Aide.cs) when Steer
    // first takes a body of that squad. The commander never picks a driven squad.
}
