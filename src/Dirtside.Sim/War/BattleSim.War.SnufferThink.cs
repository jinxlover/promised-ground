namespace Dirtside.Sim.Battle;

/// <summary>v0.3.10 (v0310-bugs-touched): what a Rocket bug has in mind, for F12 Thoughts (this PC's own battle only). Stage: 0 walks, 1 digs in, 2 listens, 3 raises its stalks, 4 aims, 5 fires, 6 packs up.
/// Ready of Most: missiles on its back; NextIn: seconds until the next one is grown (0 none is growing); Smokes: a Smoke hole of theirs stands, so it can grow more; Up: of its own in the air. Craft: the Number
/// of the aircraft it has chosen (0 none), its Kind, Far metres off; Asked: the player asked for that one. Fire: it has chosen a fire instead. Feels: it feels an engine. Waits: seconds until it may let another go.</summary>
public readonly record struct SnufferThought(byte Stage, int Ready, int Most, float NextIn, bool Smokes, int Up, int Craft, CraftKind Kind, float Far, bool Asked, bool Fire, bool Feels, float Waits);

public sealed partial class BattleSim
{
    /// <summary>Between steps. False: no living Rocket bug has this Id. It only reads.</summary>
    public bool CopySnufferThought(int body, out SnufferThought thought)
    {
        thought = default; var i = SlotOf(body); if (i < 0 || _w is null || !SnufferLives(i) || (uint)i >= (uint)_snuff.Length || _snuff[i].Id != _b[i].Id) return false; ref readonly var w = ref _snuff[i]; var k = w.Mark != 0 ? CraftAt(w.Mark) : -1;
        thought = new SnufferThought((byte)w.Phase, w.Darts, Sn.Darts, MathF.Max(0, w.Grow), HearthStands(), DartsUp(body, out _), k >= 0 ? w.Mark : 0, k >= 0 ? _craft[k].Kind : default, k >= 0 ? Dist(_b[i].X, _b[i].Z, _craft[k].X, _craft[k].Z) : 0, k >= 0 && w.Asked == w.Mark, k < 0 && w.Fire, w.Feels, MathF.Max(0, w.Wait)); return true;
    }
}
