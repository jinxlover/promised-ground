namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.1.2 (vehiclelook, plan B12 2.8): what our vehicles throw up as the picture draws it (planet.json look "kicks"; the rules never read it). Most: puffs all vehicles
    /// together may start a tick (the oldest go first when the effects' list is full); Near: only vehicles this close to the camera throw anything (m). Dust off dry ground by
    /// speed, mud off soft ground by speed and slip, a splash of blood or bug juice through a pool (at gore Off: mud), white spray through water, exhaust thicker under load:
    /// each a share of its first amount (0 none). Life: seconds a dust puff hangs.</summary>
    public sealed record KicksLook(int Most = 40, float Near = 280, float Dust = 1, float Mud = 1, float Splash = 1, float Spray = 1, float Exhaust = 1, float Life = 2.4f);

    /// <summary>v0.1.6 (items 3, 6, 7): the smoke that lingers after a cloud is gone (planet.json look "linger"; Render/FogGrid.cs). Each blast, fire or bug-hole cloud leaves a thin
    /// puff that drifts and thins out. Thick, ThickWhite, ThickDust: how thick it is at its middle (1/m) after a blast or fire, white smoke, dust; Blast, Lasting, Dust: seconds it
    /// lasts after a blast, after a fire or smoke that burned on, after dust; Width, WidthDust: its radius as a share of its cloud's width; FadeIn: seconds it takes to come in;
    /// Keep: share of the last frame's puffs kept each frame, so cells and steps blend (0..0.97). Smoke grenades leave none: their own cloud shows all of it.</summary>
    public sealed record LingerLook(float Thick = 0.015f, float ThickWhite = 0.027f, float ThickDust = 0.009f, float Blast = 14, float Lasting = 9, float Dust = 7, float Width = 0.152f,
        float WidthDust = 0.12f, float FadeIn = 3, float Keep = 0.9f);

    /// <summary>v0.1.7 (item 6): the one wind over the field (planet.json look "wind"; Render/WindNow.cs), the picture only. Turn: seconds of war for its way to come full circle
    /// (the owner: 4 hours); From: the way it blows at the war's start (degrees, 0 toward +x, 90 toward +z); Differs: how far that start differs from map to map (degrees,
    /// from the map's seed); Speed: m/s near the ground (smoke, haze, fire, dust, gas); High: m/s up where chimneys' smoke rises.</summary>
    public sealed record WindLook(float Turn = 14400, float From = 26.6f, float Differs = 360, float Speed = 1.68f, float High = 2.33f);
}
