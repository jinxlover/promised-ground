using System.Numerics;
using Dirtside.Live;
using Dirtside.Sim;

namespace Dirtside.Effects;

// v0.3.10 (v0310-bugs-seen, issue 112): what a Rocket bug's darts do beside flying (RoundsPart draws the flight). They burn two liquids that go off as steam and carry wet salt: no flash, no fire, no thrown earth.
public sealed partial class EffectsPart
{
    /// <summary>The Shot's and the Blast's What of a Rocket bug's dart (the rules' SnufferDart). A Blast of nobody's (Body -1) is its own bladders boiling over.</summary>
    private const ushort DartWhat = 29;
    private static readonly Vector3 Steam = new(0.80f, 0.81f, 0.82f), Salt = new(0.74f, 0.73f, 0.70f);

    /// <summary>A dart leaves its stalk: steam out sideways from the slits below it, and the hiss of white it stands on.</summary>
    private void DartShot(LiveContext c, in Happening h, double at, ReadOnlySpan<BodyView> bodies)
    {
        _shots++; double x = h.X, z = h.Z; var side = Vector3.UnitX; var i = Find(h.Body, bodies); if (i >= 0)
        {
            // The stalk that fires (BodyView.Legs, 0 its far left): they stand 1.4 m behind its middle, half a metre apart.
            ref readonly var b = ref bodies[i]; float s = MathF.Sin(b.Yaw), o = MathF.Cos(b.Yaw), off = -0.75f + 0.5f * Math.Min((int)b.Legs, 3); side = new Vector3(-o, 0, s); x += -1.4 * s + side.X * off; z += -1.4 * o + side.Z * off;
        }
        var slit = c.Place(x, z, MathF.Max(1, h.Lift - 2.4f)); var drift = new Vector3(Wind.X, 0, Wind.Z) * 0.1f;
        for (var n = 0; n < 8; n++) { var dir = Vector3.Normalize(side * ((n & 1) == 0 ? 1 : -1) + new Vector3(_d.Range(-.4f, .4f), _d.Range(-.2f, .3f), _d.Range(-.4f, .4f)) + drift); _particles.Small(2, slit + dir * 0.2f, dir, 1.0f + 0.5f * _d.Unit(), 1.6f, 0, Steam * _d.Range(.92f, 1.08f), at + n * 0.015, ref _d); }
        for (var n = 0; n < 4; n++) _particles.Small(2, slit + new Vector3(0, 0.6f * n, 0), Vector3.Normalize(Vector3.UnitY + drift), 0.9f, 2.0f, 0, Steam, at + 0.03 + n * 0.02, ref _d);
    }

    /// <summary>It bursts: wet salt thrown about and a puff of steam. Into an engine, the same.</summary>
    private void DartSplash(LiveContext c, in Happening h, double at)
    {
        _blasts++; var place = c.Place(h.X, h.Z, h.Lift); if (h.Body < 0) { BoilsOver(place, at); return; } var high = h.Lift > 3; var low = high ? -0.8f : 0.2f;
        for (var n = 0; n < 12; n++) { var dir = Vector3.Normalize(new Vector3(_d.Range(-1, 1), _d.Range(low, 1), _d.Range(-1, 1))); _particles.Small(4, place, dir, 0.8f + 0.5f * _d.Unit(), 1.0f, 0, Salt * _d.Range(.9f, 1.1f), at + _d.Range(0, .03f), ref _d); }
        for (var n = 0; n < 7; n++) { var dir = Vector3.Normalize(new Vector3(_d.Range(-.8f, .8f), _d.Range(high ? -.5f : .3f, 1), _d.Range(-.8f, .8f))); _particles.Small(2, place + dir * 0.3f, dir, 1.3f + 0.7f * _d.Unit(), 1.8f, 0, Steam * _d.Range(.9f, 1.05f), at + _d.Range(0, .05f), ref _d); }
    }

    /// <summary>Its bladders were hit from behind with the stalks up: a gush of steam over the few metres it scalds.</summary>
    private void BoilsOver(Vector3 place, double at)
    {
        for (var n = 0; n < 22; n++) { var a = n * 2.3999632f; var dir = Vector3.Normalize(new Vector3(MathF.Cos(a), _d.Range(.05f, .9f), MathF.Sin(a))); _particles.Small(2, place + dir * _d.Range(.2f, 2.4f), dir, 1.6f + 1.0f * _d.Unit(), 2.6f, 0, Steam * _d.Range(.9f, 1.05f), at + n * 0.02, ref _d); }
    }
}
