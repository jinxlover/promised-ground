namespace Dirtside.Sim.Battle;

// Ore nobody has seen is on no map. Whoever of ours comes near finds it: squads and Engineers, and everybody in a building's yard.
public sealed partial class BattleSim
{
    /// <summary>Each group looks about once a second. One thread; a field once found stays found.</summary>
    private void FindOre()
    {
        var w = _w!; if (w.Planet.Map is null) return; for (var k = _tick % 20; k < Infantry; k += 20) { var q = _squads[k]; if (q.Able > 0) FindNear(q.X, q.Z); }
        for (var k = (int)(_tick % 20); k < w.Buildings.Count; k += 20) { var s = w.Buildings[k]; if (s.Side == Side.Humans && s.Stands) FindNear(s.X, s.Z); }
    }

    private void FindNear(float x, float z)
    {
        var reach = _d.Planet.Fields.Finds; foreach (var p in _w!.Planet.Patches) { if (p.Found) continue; float dx = p.X - x, dz = p.Z - z, r = reach + p.Radius; if (dx * dx + dz * dz > r * r) continue; p.Found = true; Tell(NewsKind.Good, $"Found: {NameOf(p.Good)}", p.X, p.Z); }
    }
}
