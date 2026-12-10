namespace Dirtside.Sim.Battle;

// Build 4 (C0 contract, critic 3.1 and 3.3), the ground track: craters obey the floor (ground.maxDepth below the low ground near by) and slump; on crests they wear the ground down.
// Only Earth.Crater / Earth.Apply change height. All the numbers are in war.json "ground".
public sealed partial class BattleSim
{
    /// <summary>The hole a blast leaves: called by <see cref="Blast"/> after damage and kills, before bodies are thrown and walls are hit.</summary>
    private void CraterAt(float x, float z, float kg, float root, bool inside, float at)
    {
        var gr = _d.Ground; if (_field.Land is { } earth) { earth.Rules = gr; _g.Settle(); }
        if (kg >= gr.CraterFrom && !inside && (_w is null || !_g.Stuck(x, z))) { var hole = MathF.Min(gr.HoleMost, gr.HolePerRoot * root + gr.HoleAdd); GroundCrater(x, z, hole, Side.Nobody); _h.Add(new Happening(HappeningKind.Ground, at, -1, -1, (ushort)GroundShape.Crater, x, z, 0, default, hole)); }
    }
}
