using System.Numerics;

namespace Dirtside.Sim.Battle;

// Build 4 hook (C0 contract, critic 3.1 and 3.3). Owned by the ground track: craters obey the floor (ground.maxDepth below the Low map) and slump.
// Only Earth.Crater / Earth.Apply change height. The body below is Build 3's crater, unchanged, so the game plays as before until the ground track lands.
public sealed partial class BattleSim
{
    /// <summary>The hole a blast leaves: called by <see cref="Blast"/> after damage and kills, before bodies are thrown and walls are hit.</summary>
    private void CraterAt(float x, float z, float kg, float root, bool inside, float at)
    {
        if (kg >= 0.8f && !inside && (_w is null || !_g.Stuck(x, z))) { var hole = MathF.Min(3.4f, 1.25f * root + 0.25f); _g.Crater(x, z, hole); _h.Add(new Happening(HappeningKind.Ground, at, -1, -1, (ushort)GroundShape.Crater, x, z, 0, default, hole)); }
    }
}
