using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.3.8 (contract; the light track's): planet.json look.light, the picture only. Every key is needed (a missing one stops the load by name).
    /// Each has a line in settings.json (group "Light"). Render/LookSlots.Light.cs puts the shading numbers in frame.lookLight and lookLight2; the rest go to their passes.
    /// <list type="bullet">
    /// <item>SunDisc: the sun's size as the shadows see it, the tangent of its half angle (frame.sunDirection.w; larger: softer sun shadows). 0.006 (the owner's answer, Q5; was 0.012).</item>
    /// <item>SheenFrom, SheenTo: rough surfaces (soil, cloth, paste) lose their shine to a low sun from this roughness, all of it by the second. Plate, iron and shell (0.4 to 0.65) keep theirs.</item>
    /// <item>SkySide: how much more of the sky's fill comes from the sun's side of the sky (0 even all round; the average stays the same).</item>
    /// <item>NightFar: how many times stronger our men's night light is once a man is about a pixel across (1 close up).</item>
    /// <item>Through, ThroughPower, ThroughDepth: light through thin things (caps, fronds, wet shells) with the sun behind them: how strong, how tight round the sun, and how
    /// far past the surface the sun's shadow is asked for it (m: the far side's own shadow counts, not the thing's own).</item>
    /// <item>Coat: the clear coat on a living bug's shell (0 none).</item>
    /// <item>ContactReach (m), ContactSteps, ContactThick (m), ContactShade: the small shadows close up: how far toward the sun they look, in how many steps (times the
    /// quality's step scale), how thick a thing in the depth picture is taken to be, and how much they darken the shade as well as the sun.</item>
    /// <item>LocalContrast: the most (stops) wide bright and dark areas are brought together, keeping fine detail. AdaptStops, AdaptSeconds, AdaptNight, AdaptKey: the eye
    /// adapts to the frame's brightness by at most AdaptStops by day (AdaptNight at night), over about AdaptSeconds, toward AdaptKey (the frame's mean, after the hour's exposure).</item>
    /// <item>Bloom: how much of the glow round bright things is mixed into the picture (0 none).</item>
    /// <item>DofSmall: where the film blur is narrower than this many pixels it takes a quarter of its samples. FocusEase: seconds the focus takes to move to a new distance.</item>
    /// </list></summary>
    public sealed record LightLook([property: JsonRequired] float SunDisc, [property: JsonRequired] float SheenFrom, [property: JsonRequired] float SheenTo,
        [property: JsonRequired] float SkySide, [property: JsonRequired] float NightFar, [property: JsonRequired] float Through, [property: JsonRequired] float ThroughPower,
        [property: JsonRequired] float ThroughDepth, [property: JsonRequired] float Coat, [property: JsonRequired] float ContactReach, [property: JsonRequired] float ContactSteps,
        [property: JsonRequired] float ContactThick, [property: JsonRequired] float ContactShade, [property: JsonRequired] float LocalContrast, [property: JsonRequired] float AdaptStops,
        [property: JsonRequired] float AdaptSeconds, [property: JsonRequired] float AdaptNight, [property: JsonRequired] float AdaptKey, [property: JsonRequired] float Bloom,
        [property: JsonRequired] float DofSmall, [property: JsonRequired] float FocusEase)
    {
        /// <summary>Checked once, when it is read: a number out of range stops the load with its name.</summary>
        [JsonIgnore] public bool Checked { get; } = Check(SunDisc, SheenFrom, SheenTo, SkySide, NightFar, Through, ThroughPower, ThroughDepth, Coat, ContactReach, ContactSteps,
            ContactThick, ContactShade, LocalContrast, AdaptStops, AdaptSeconds, AdaptNight, AdaptKey, Bloom, DofSmall, FocusEase);

        private static bool Check(float sunDisc, float sheenFrom, float sheenTo, float skySide, float nightFar, float through, float throughPower, float throughDepth, float coat,
            float contactReach, float contactSteps, float contactThick, float contactShade, float localContrast, float adaptStops, float adaptSeconds, float adaptNight, float adaptKey,
            float bloom, float dofSmall, float focusEase)
        {
            static void In(string name, float v, float lo, float hi) { if (!(float.IsFinite(v) && v >= lo && v <= hi)) throw new InvalidDataException($"planet.json look.light.{name}: {v} is out of range"); }
            if (!(float.IsFinite(sunDisc) && sunDisc > 0 && sunDisc < 0.2f)) throw new InvalidDataException($"planet.json look.light.sunDisc: {sunDisc} is out of range");
            In("sheenFrom", sheenFrom, 0, 1); In("sheenTo", sheenTo, 0, 1);
            // sheenTo at or below sheenFrom is allowed (the settings let a player set it): the shine then goes all at once at sheenFrom (Render/LookSlots.Light.cs).
            In("skySide", skySide, 0, 1); In("nightFar", nightFar, 1, 10); In("through", through, 0, 4); In("throughPower", throughPower, 1, 64); In("throughDepth", throughDepth, 0, 2);
            In("coat", coat, 0, 2); In("contactReach", contactReach, 0.1f, 10); In("contactSteps", contactSteps, 2, 64); In("contactThick", contactThick, 0.01f, 3); In("contactShade", contactShade, 0, 1);
            In("localContrast", localContrast, 0, 2); In("adaptStops", adaptStops, 0, 3); In("adaptSeconds", adaptSeconds, 0.05f, 60); In("adaptNight", adaptNight, 0, 3);
            In("adaptKey", adaptKey, 0.01f, 2); In("bloom", bloom, 0, 1); In("dofSmall", dofSmall, 0, 40); In("focusEase", focusEase, 0, 5);
            return true;
        }
    }
}
