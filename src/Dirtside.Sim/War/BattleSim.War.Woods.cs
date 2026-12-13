namespace Dirtside.Sim.Battle;

/// <summary>A square of wood that fire has been in (v0310-bugs). Seconds: how long in all (0: nothing here). At: the tick of the last second it burned.</summary>
internal struct Smoulder { public int CellX, CellZ, At; public float Seconds; }

// v0.3.10 (v0310-bugs, issue 85, the woods only): fire burns a wood down. Plan 20, section 7.3.
// - Any fire counts, whoever lit it: a Flame bug's, the Sower's, a wreck's, a burning building's, a box of clinker. Once a second each square of ILand.TreeCell metres with a fire burning in it has one second
//   more; after woods.burns seconds in all its trees are burnt for good (BurnWood).
// - A burnt square hides nobody (TreesHide), and those who choose a way count it as open ground (WayMaps.Burnt).
// - The dead trunks are the picture's, from CopyBurntWoods.
// One thread (StepWar). Nothing is made while the war runs.
public sealed partial class BattleSim
{
    /// <summary>The squares fire has been in and that still stand. Full: the one that burned longest ago is forgotten.</summary>
    private readonly Smoulder[] _smoulders = new Smoulder[128];

    private PlanetLand? Woodland => _field.Land?.Land as PlanetLand;

    partial void StepWoods()
    {
        if (_w is not null && !Frozen(Side.Bugs)) StepHiveAir(); /* v0310-minds: what the bugs do about our aircraft (BattleSim.War.HiveAir.cs) */ if (_tick % ISimView.TicksPerSecond != 7 || _fireN == 0 || _w is not { } w || Woodland is not { } land) return; var now = _tick * Dt;
        for (var n = 0; n < _fireN; n++)
        {
            ref readonly var f = ref _fires[n]; if (f.Until <= now) continue; var c = WoodSquare(f.X, f.Z); var at = -1; var old = 0;
            for (var k = 0; k < _smoulders.Length; k++)
            {
                ref readonly var s = ref _smoulders[k]; if (s.Seconds > 0 && s.CellX == c.CellX && s.CellZ == c.CellZ) { at = k; break; }
                if (_smoulders[old].Seconds > 0 && (s.Seconds <= 0 || s.At < _smoulders[old].At)) old = k; // a free one, else the oldest
            }
            if (at >= 0 && _smoulders[at].At == (int)_tick) continue; // two fires in one square burn it no faster
            if (at < 0) { if (!land.Grows(c.CellX, c.CellZ) || WoodBurnt(f.X, f.Z)) continue; at = old; _smoulders[at] = new Smoulder { CellX = c.CellX, CellZ = c.CellZ }; }
            ref var m = ref _smoulders[at]; m.At = (int)_tick; m.Seconds += 1; if (m.Seconds < _d.Woods.Burns) continue; m = default; BurnWood(f.X, f.Z); w.Ways.Burnt((c.CellX + 0.5f) * (float)ILand.TreeCell, (c.CellZ + 0.5f) * (float)ILand.TreeCell);
        }
    }

    /// <summary>Trees cover whoever stands at x, z from eyes in the air: a wood thicker than woods.hides that hasn't burnt. Men on the ground see him all the same. Any thread, while StepWoods doesn't run.</summary>
    private bool TreesHide(float x, float z) => Woodland is { } land && land.Wood(x, z) > _d.Woods.Hides && !WoodBurnt(x, z);
    /// <summary>For the maps of ways: this square burned down.</summary>
    internal bool BurntAt(float x, float z) => WoodBurnt(x, z);
}
