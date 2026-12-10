using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.3 (v033-playtest, P5 and H11): the landing's number keys. At the start of a war played as the humans, the rifle squads that land go on one number key and the
// Engineers on another (interface.json rts.landingSquads 1, rts.landingEngineers 2), so the army is a key away from the first second. Done once, within rts.landingWithin
// seconds of the war's start and only on keys still empty: a save from the first minute keeps its own keys, an older save gets none. The "1" and "2" on the squads'
// cards and tags say it; no words on the screen. Window state only: never sent, never saved beyond the keys themselves (Commands._saved is already kept).
public sealed partial class Commands
{
    /// <summary>The landing's keys are given (or there is nothing to give them to).</summary>
    private bool _landed;

    /// <summary>Each frame until it is done: put the landing's squads and Engineers on their keys.</summary>
    private void Landing(PlayContext c)
    {
        var look = InterfaceData.Now.Rts;
        if (c.War is null || c.Me != Side.Humans || c.Battle.Tick > look.LandingWithin * ISimView.TicksPerSecond) { _landed = true; return; } // the bug player has households, not squads
        int squads = 0, engineers = 0;
        for (var i = 0; i < _n; i++)
        {
            if (_g[i].Side != Side.Humans) continue;
            if (_g[i].Kind == GroupKind.Squad) squads++; else if (_g[i].Kind == GroupKind.Engineers) engineers++;
        }
        if (squads + engineers == 0) return; // the ship has not put them down yet (or the guest's war has not sent them): next frame
        PutOn(look.LandingSquads, GroupKind.Squad, squads); PutOn(look.LandingEngineers, GroupKind.Engineers, engineers); _landed = true;
    }

    /// <summary>Every group of ours of that kind on key k, if k is a key (1-9, 0) and nothing is on it yet.</summary>
    private void PutOn(int k, GroupKind kind, int count)
    {
        if (k is <= 0 or > 9 || count == 0 || _saved[k] is { Length: > 0 } || _houses[k] is { Length: > 0 }) return; // 0 or below in the data: no key for that kind; a key already set keeps what it has
        var on = new int[count]; var n = 0;
        for (var i = 0; i < _n && n < count; i++) if (_g[i].Side == Side.Humans && _g[i].Kind == kind) on[n++] = _g[i].Number;
        _saved[k] = on;
    }
}
