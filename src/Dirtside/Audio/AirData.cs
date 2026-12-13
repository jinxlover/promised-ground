namespace Dirtside.Audio;

/// <summary>v0.3.10 (issue 92): how our aircraft, what they drop, the strip, the hangars and the Rocket bug are turned into sound (data/audio.json "air"; Play/PlayAirSound.cs).
/// What each number does is said in the file. Missing numbers take these first values.</summary>
public sealed record AirData
{
    // how many, how far, how fast
    public int Crafts { get; init; } = 3;
    public float Within { get; init; } = 2500;
    public float WideView { get; init; } = 600;
    public float WorkWithin { get; init; } = 60;
    public float LoopsBelow { get; init; } = 8;
    // engines
    public float StartRise { get; init; } = 8;
    public float StartDb { get; init; } = -14;
    public float StandsOff { get; init; } = 4;
    public float GroundDb { get; init; } = -5;
    public float GroundPitch { get; init; } = 0.93f;
    public float RunDb { get; init; } = -8;
    public float WashHigh { get; init; } = 30;
    public float WashWithin { get; init; } = 60;
    public float WashDb { get; init; } = -12;
    public float WheelsFull { get; init; } = 25;
    public float WheelsDb { get; init; } = -12;
    public float ClimbAgain { get; init; } = 8;
    // passes
    public float PassLead { get; init; } = 5.5f;
    public float PassWithin { get; init; } = 600;
    public float PassFansWithin { get; init; } = 250;
    public float PassLeast { get; init; } = 20;
    public float PassTurn { get; init; } = 0.08f;
    public float PassLow { get; init; } = 35;
    public float PassCross { get; init; } = 150;
    public float PassAgain { get; init; } = 5;
    public float PassJump { get; init; } = 150;
    public float PassLoopDb { get; init; } = -8;
    // hurt and lost
    public float HurtBelow { get; init; } = 0.5f;
    public float BurnsBelow { get; init; } = 0.3f;
    public float BurnDb { get; init; } = -5;
    public float HitLeast { get; init; } = 0.015f;
    public float HitAgain { get; init; } = 0.6f;
    public float SettleLeast { get; init; } = 8;
    public float SettleMost { get; init; } = 20;
    public float SettleFor { get; init; } = 90;
    // guns and loads
    public float CannonEvery { get; init; } = 1.25f;
    public float ChinEvery { get; init; } = 1.45f;
    public float StrikesEvery { get; init; } = 0.3f;
    public float TurnWithin { get; init; } = 35;
    public float TurnLeast { get; init; } = 0.3f;
    public int Rockets { get; init; } = 4;
    public float DropEvery { get; init; } = 0.3f;
    public float FallBefore { get; init; } = 2.2f;
    public float FallEvery { get; init; } = 0.7f;
    public float CrackleEvery { get; init; } = 1.6f;
    public float CrackleWithin { get; init; } = 70;
    public float Held { get; init; } = 2.5f;
    public float HeldWithin { get; init; } = 250;
    public float RainAfter { get; init; } = 1.2f;
    public float FireJoin { get; init; } = 45;
    // ropes, strip, hangars
    public float RopeAfter { get; init; } = 0.5f;
    public float WinchEvery { get; init; } = 7.5f;
    public float TrolleyDb { get; init; } = -6;
    public float LayEvery { get; init; } = 8;
    public float LayGap { get; init; } = 1.5f;
    public int Hangars { get; init; } = 2;
    // the Rocket bug and its missile
    public int Darts { get; init; } = 4;
    public float DartWithin { get; init; } = 1200;
    public float DartClimb { get; init; } = 0.45f;
    public float DartClimbFrom { get; init; } = 500;
    public float DartPass { get; init; } = 60;
    public float DartGroundDb { get; init; } = -6;
    public int Breaths { get; init; } = 2;
    public float BreathWithin { get; init; } = 70;
    public float BreathWalkDb { get; init; } = -4;
}
