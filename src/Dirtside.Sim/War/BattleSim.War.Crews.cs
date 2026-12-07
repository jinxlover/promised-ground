namespace Dirtside.Sim.Battle;

// Build 5 (C0, critic C2 and the owner's Q3; made real by the builders track, wave 2).
// Workers are the manpower pool: every crew comes from idle workers. A rifle squad takes tactics squads.size (11), Engineers war.json crews.engineers (4), a Plough crews.plough (2),
// the Sower crews.sower (3). They are taken when the price is paid ("they go in to be fitted": gone from the field, no body left) and given back when the order is taken back
// (they come out beside the ship). Idle: alive, no works of his own, no line or job, carrying nothing, resting or holding, or walking home to the ship. Workers who already went
// home into the ship (Build 4: idle workers go back after works.idleLeave) count too, and are taken first: they are waiting there (_shipHands).
// A make with too few is refused on its button: "Needs 11 idle workers (6 idle)". One thread; nothing is made while the war runs except those words when the counts change.
public sealed partial class BattleSim
{
    /// <summary>Workers who went back into the ship and wait there: the first taken for a crew.</summary>
    private int _shipHands;
    [Save.Made("words made from numbers when asked")] private string _crewWhy = ""; [Save.Made("words made from numbers when asked")] private int _crewWhyOf = -1;

    /// <summary>The idle workers a make needs as its crew (0: none).</summary>
    internal int CrewOf(Made made) => made switch
    {
        Made.Squad => _d.Squads.Size, Made.Engineers => _d.Crews.Engineers, Made.Plough => _d.Crews.Plough, Made.Sower => _d.Crews.Sower, _ => 0,
    };

    /// <summary>A worker on the field is idle (may be taken for a crew).</summary>
    private bool IdleWorker(int u)
    {
        if (_w is null || (uint)u >= WorkerSlots || _haul.WorksAt.Length <= u) return false; var i = FirstWorker + u; ref var b = ref _b[i];
        return b.Able && b.Role == Role.Hand && b.Load == 0 && _haul.WorksAt[u] < 0 && _handDigs[u] == -1 && !HandCarries(u) && _task[i].Duty is Duty.Rest or Duty.Hold or Duty.Leave; // v0.1.1 (A2): never a man carrying ammunition
    }

    /// <summary>How many workers could be taken for a crew now: those waiting in the ship and the idle ones on the field.</summary>
    internal int IdleWorkers() { if (_w is null) return 0; var n = _shipHands; for (var u = 0; u < WorkerSlots; u++) if (IdleWorker(u)) n++; return n; }

    /// <summary>"" or why a make can't start for want of idle workers ("Needs 11 idle workers (6 idle)"). Words made only when the counts change.</summary>
    private string CrewWhy(Made made) { var need = CrewOf(made); if (need <= 0) return ""; var idle = IdleWorkers(); return idle >= need ? "" : CrewWords(need, idle); }
    private string CrewWords(int need, int idle) { var key = need * 10000 + idle; if (_crewWhyOf != key || _crewWhy.Length == 0) { _crewWhyOf = key; _crewWhy = $"Needs {need} idle labourers ({idle} idle)"; } return _crewWhy; }

    /// <summary>Takes n idle workers to become a crew: first those waiting in the ship, then the idle ones on the field nearest the ship, who are gone at once (no body).
    /// False, with why in a few words, when there are too few; then nobody is taken.</summary>
    internal bool TakeIdleWorkers(int n, out string why)
    {
        why = ""; if (n <= 0 || _w is null) return true; var idle = IdleWorkers(); if (idle < n) { why = CrewWords(n, idle); return false; }
        var fromShip = Math.Min(n, _shipHands); _shipHands -= fromShip; n -= fromShip; var ship = _w.Ship;
        while (n > 0)
        {
            var best = -1; var bd = float.MaxValue; for (var u = 0; u < WorkerSlots; u++) { if (!IdleWorker(u)) continue; ref var b = ref _b[FirstWorker + u]; float dx = b.X - ship.X, dz = b.Z - ship.Z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = u; } }
            if (best < 0) break; var i = FirstWorker + best; var id = _b[i].Id; var group = _b[i].Group; var slot = _b[i].Slot;
            _b[i] = Nobody(id, group, slot, Side.Humans); _s[i].Alive = false; _s[i].Gone = true; _hashCell[i] = -1; _aside[i] = 0; _task[i] = new Task { Duty = Duty.Rest, Node = -1, Other = -1 }; // gone in to be fitted: the place is free
            if ((uint)best < (uint)_haul.Idle.Length) _haul.Idle[best] = 0; n--;
        }
        return true;
    }

    /// <summary>Gives n workers back (a make taken back after it was paid): they come out beside the ship; any with no place left wait in it.</summary>
    internal void GiveBackWorkers(int n)
    {
        if (n <= 0 || _w is null) return; var ship = _w.Ship;
        for (var k = 0; k < n; k++) if (ship.Ruin || !RaiseHand(Trade.Workers, ship.X - 26 - k % 4 * 2, ship.Z - 34 - k / 4 * 2)) _shipHands++;
    }

    /// <summary>A worker walked back into the ship (Build 4, BattleSim.War.Haul.cs GoingHome): he waits there for a crew.</summary>
    private void WentIntoShip() => _shipHands++;
}
