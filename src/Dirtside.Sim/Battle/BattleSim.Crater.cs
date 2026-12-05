namespace Dirtside.Sim.Battle;

// Build 4 hook (C0 contract, critic 3.1 and 3.3). Owned by the ground track: craters obey the floor (ground.maxDepth below the Low map) and slump.
// Only Earth.Crater / Earth.Apply change height. The body below is Build 3's crater (its numbers now in war.json "ground"), so the game plays as before until the ground track lands.
public sealed partial class BattleSim
{
    /// <summary>The hole a blast leaves: called by <see cref="Blast"/> after damage and kills, before bodies are thrown and walls are hit.</summary>
    private void CraterAt(float x, float z, float kg, float root, bool inside, float at)
    {
        var gr = _d.Ground; if (kg >= gr.CraterFrom && !inside && (_w is null || !_g.Stuck(x, z))) { var hole = MathF.Min(gr.HoleMost, gr.HolePerRoot * root + gr.HoleAdd); _g.Crater(x, z, hole); _h.Add(new Happening(HappeningKind.Ground, at, -1, -1, (ushort)GroundShape.Crater, x, z, 0, default, hole)); }
    }
}
