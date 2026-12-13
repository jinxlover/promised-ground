namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>v0.1.6 (shells): how the artillery rounds in the air look (planet.json look "rounds"; the rules never read it; Effects/FxRounds.cs draws them). Most: rounds drawn
    /// at once (the oldest left out first). The models are drawn at their true size; so the arc reads from the commander's height each round also draws a faint streak of its
    /// own light behind it, along the path it really flew: TrailSeconds of its flight, TrailWidth metres wide but never thinner than TrailPixels on the screen, as bright as
    /// TrailOurs (our tracers) or TrailBugs (a pod's glow). Tracer: how bright the tracer in our rounds' base burns; PodGlow: how bright a pod's curing skin glows. Spin: turns a
    /// second about its own axis (the shell's driving band, the bomb's canted fins, the pod's threads). Colours, linear rgb, no slider: the tracer's light and the pod's, and
    /// the pods' contents as their skins show them (smoke, gas, crude for a blast, resin).</summary>
    public sealed record RoundsLook(int Most = 1024, float TrailSeconds = 1.2f, float TrailWidth = 0.12f, float TrailPixels = 1.5f, float TrailOurs = 2.5f, float TrailBugs = 1.2f,
        float Tracer = 14, float PodGlow = 2.5f, float SpinShell = 4, float SpinBomb = 1.5f, float SpinPod = 0.6f, float[]? TracerColour = null, float[]? PodColour = null,
        float[]? Smoke = null, float[]? Gas = null, float[]? Crude = null, float[]? Resin = null,
        /* v0.3.2 (contract; v032-orbit): turns a second of the shell from orbit, the flight bomb, the marker canister and a falling drop; the marker's and the orbital rounds' streaks (linear rgb) */
        float SpinOrbit = 0.2f, float SpinFlightBomb = 0, float SpinMarker = 0.5f, float SpinDrop = 0, float[]? MarkerTrail = null, float[]? OrbitTrail = null,
        /* v0.3.10 (v0310-bugs-seen): a Rocket bug's dart: the seconds its steam hangs, metres wide new and old, the thinnest it is drawn (pixels), how thick (0..1); spent darts kept on the ground; the
           hot clinker of our aircraft: lumps in a box, metres they part, how bright, their light (linear rgb) */
        float DartTrailSeconds = 4, float DartTrailWidth = 0.3f, float DartTrailWide = 1.4f, float DartTrailPixels = 1.2f, float DartTrailThick = 0.75f, int DartsSpent = 64,
        int ClinkerLumps = 6, float ClinkerSpread = 1.3f, float ClinkerGlow = 5, float[]? ClinkerColour = null);
}
