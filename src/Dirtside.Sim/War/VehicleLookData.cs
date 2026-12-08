namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.1.2 (vehiclelook, plan B12 2.8): what our vehicles throw up as the picture draws it (planet.json look "kicks"; the rules never read it). Most: puffs all vehicles
    /// together may start a tick (the oldest go first when the effects' list is full); Near: only vehicles this close to the camera throw anything (m). Dust off dry ground by
    /// speed, mud off soft ground by speed and slip, a splash of blood or bug juice through a pool (at gore Off: mud), white spray through water, exhaust thicker under load:
    /// each a share of its first amount (0 none). Life: seconds a dust puff hangs.</summary>
    public sealed record KicksLook(int Most = 40, float Near = 280, float Dust = 1, float Mud = 1, float Splash = 1, float Spray = 1, float Exhaust = 1, float Life = 2.4f);
}
