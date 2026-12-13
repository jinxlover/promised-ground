using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.3.10 (v0310-picture): planet.json look.craft: how our aircraft look, the picture only. Every key is needed. Near, Middle: an aircraft whose radius is at least so many pixels is drawn at its near
    /// level, its middle level. FadeNear: in flight it fades from the commander's eye inside so many metres. FanTurns: its fans' turns a second. Trails: how many of those nearest the view leave smoke; TrailSeconds:
    /// how long it hangs; TrailWidth, TrailWide: metres wide new and old; TrailPixels: the thinnest it is drawn; TrailThick, TrailHurt: how thick, whole and hurt (0..1); Trail, Burnt: its colour, whole and hurt
    /// (linear rgb). WindLow: under this height (m) the fans and the engine raise dust; WindSeen: that near the middle of the view; WindPuffs: puffs a tick, for all of them. Shake: how far the biggest bomb
    /// shifts the view when it bursts in the middle of it (a share of its width; a small bomb a third of that), ShakeNear: none farther off than this (m), ShakeSeconds: how long it trembles. LooksUp: idle men
    /// this near one that flies by look after it (m).</summary>
    public sealed record CraftLook([property: JsonRequired] float Near, [property: JsonRequired] float Middle, [property: JsonRequired] float FadeNear, [property: JsonRequired] float FanTurns,
        [property: JsonRequired] int Trails, [property: JsonRequired] float TrailSeconds, [property: JsonRequired] float TrailWidth, [property: JsonRequired] float TrailWide, [property: JsonRequired] float TrailPixels,
        [property: JsonRequired] float TrailThick, [property: JsonRequired] float TrailHurt, [property: JsonRequired] float[] Trail, [property: JsonRequired] float[] Burnt,
        [property: JsonRequired] float WindLow, [property: JsonRequired] float WindSeen, [property: JsonRequired] int WindPuffs,
        [property: JsonRequired] float Shake, [property: JsonRequired] float ShakeNear, [property: JsonRequired] float ShakeSeconds, [property: JsonRequired] float LooksUp);
}
