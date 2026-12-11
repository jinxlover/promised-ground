using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.1.2 (crates W2, B2): the squad panel's crate buttons. Get crate, then a click on a supply depot of ours (or a crate on the ground): a team of the squad goes for it. The three
// switches beside it (Cartridges, Shells, Rockets) are the kinds the new crate takes; while the squad carries one they switch that crate. Unload, then a click: where the team sets it down.
// The rules decide everything (War/BattleSim.War.Crates.cs); this only asks.
public sealed partial class Commands
{
    /// <summary>Why Get crate or Unload can't be pressed now, or null. Get crate: a squad in hand with enough men who carries nothing; Unload: one that carries.</summary>
    private string? CrateOff(PlayContext c, string name)
    {
        if (name is not ("order.getcrate" or "order.unload") || _kind != PanelKind.Squad) return null; if (c.War is null) return "Only in a war";
        var team = c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? Math.Clamp(d.Supply.CrateTeam, 1, 4) : 4; bool any = false, men = false, carries = false;
        for (var i = 0; i < _n; i++) { if (!_chosen.Contains(_g[i].Number) || _g[i].Kind != GroupKind.Squad) continue; any = true; if (_g[i].Carrying) carries = true; else if (_g[i].Able - 1 >= team) men = true; }
        if (!any) return name == "order.unload" ? "Nothing carried" : "Too few men";
        return name == "order.unload" ? carries ? null : "Nothing carried" : men ? null : carries ? "Already carrying" : "Too few men";
    }

    /// <summary>A switch is lit while its kind is on (for the next Get crate, and the crate being carried).</summary>
    private bool TakesLit(string name) => name switch { "crate.takes.ammo" => (_takes & 1) != 0, "crate.takes.shells" => (_takes & 2) != 0, "crate.takes.rockets" => (_takes & 4) != 0, _ => false };

    /// <summary>A switch pressed: the kind on or off for the next Get crate, and for the crates the squads in hand carry now.</summary>
    private void TakesClick(PlayContext c, int bit) { _takes ^= bit; for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number) && _g[i].Carrying) Give(c, new Order(OrderKind.Takes, _g[i].Number, What: _takes)); c.Deeds.Did("crate takes"); }

    /// <summary>The keys of Get crate and Unload: as their buttons.</summary>
    private void CrateDeed(PlayContext c, string deed)
    {
        if (deed == "unload" && _kind == PanelKind.Truck) { GiveChosen(c, OrderKind.Unload, 0, "order unload"); return; } // one key, two meanings: a transport's everyone out, as its button
        if (_kind != PanelKind.Squad) return; var why = CrateOff(c, deed == "getcrate" ? "order.getcrate" : "order.unload"); if (why is not null) { Say(why); return; }
        Arm(c, deed == "getcrate" ? OrderKind.Fetch : OrderKind.Unload, "order " + deed);
    }

    /// <summary>Unload's aim: every carrying squad in hand could set its crate down at this spot (else the ring is red; the rules then use the nearest spot it can stand).</summary>
    private bool CrateStandsAt(PlayContext c, Vector2 at)
    {
        if (c.War is not { } w) return true; for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number) && _g[i].Carrying && !w.CrateStands(_g[i].Number, at.X, at.Y)) return false; return true;
    }

    /// <summary>v0.3.5 (v035-raid, C17): why Take alive can't be pressed now, or null: a squad in hand with more men than a carrying team, carrying nothing.</summary>
    private string? TakeOff(PlayContext c)
    {
        if (c.War is null) return "Only in a war"; var team = c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? Math.Clamp(d.Supply.CrateTeam, 1, 4) : 4; bool men = false, carries = false;
        for (var i = 0; i < _n; i++) { if (!_chosen.Contains(_g[i].Number) || _g[i].Kind != GroupKind.Squad) continue; if (_g[i].Carrying) carries = true; else if (_g[i].Able > team) men = true; }
        return men ? null : carries ? "Already carrying" : "Too few men";
    }

    /// <summary>v0.3.5 (v035-raid, C17): the click after Take alive: on a bug Warren we know, the first squad in hand that can goes in to take one young (the rules say why not).</summary>
    private void TakeClick(PlayContext c, Vector2 to)
    {
        var h = Warren(c, to); if (h < 0 || c.War is not { } w || !w.Building(h, out var b) || b.Kind >= w.BuildingKinds.Count || w.BuildingKinds[b.Kind].Does != Purpose.Warren) { Say(NotWarren); return; }
        var team = c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? Math.Clamp(d.Supply.CrateTeam, 1, 4) : 4; var why = "Too few men";
        for (var i = 0; i < _n; i++)
        {
            if (!_chosen.Contains(_g[i].Number) || _g[i].Kind != GroupKind.Squad || _g[i].Carrying || _g[i].Able <= team) continue; Give(c, new Order(OrderKind.TakeAlive, _g[i].Number, What: h));
            if (c.War?.FetchWhy is { Length: > 0 } no) { why = no; continue; } _sent = to; _sentAt = _now; _sentWar = false; Say(TakeSaid); return; // one squad: one young
        }
        Say(why);
    }
    private const string NotWarren = "Click a bug warren", TakeSaid = "Take alive";

    /// <summary>The click after Get crate (on a supply depot or a crate) or Unload (where it goes).</summary>
    private void CrateClick(PlayContext c, OrderKind kind, Vector2 to)
    {
        if (kind == OrderKind.TakeAlive) { TakeClick(c, to); return; } // v0.3.5 (v035-raid)
        if (kind == OrderKind.Fetch)
        {
            var h = House(c, to); var does = h >= 0 && c.War is { } w && w.Building(h, out var b) && b.Kind < w.BuildingKinds.Count ? w.BuildingKinds[b.Kind].Does : (Purpose?)null;
            if (does is not (Purpose.Depot or Purpose.Crate or Purpose.Cradle /* v0.3.5 (v035-raid): a cradle on the ground is got as a crate */)) { Say("Click a supply depot"); return; }
            // v0.1.3 (orders, playtest #15): an order the rules refuse (an empty depot) doesn't look sent: the rules' words instead ("Depot empty").
            var sent = false; var why = "Already carrying"; for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number) && _g[i].Kind == GroupKind.Squad && !_g[i].Carrying) { Give(c, new Order(OrderKind.Fetch, _g[i].Number, _takes, What: h)); if (c.War?.FetchWhy is { Length: > 0 } no) { why = no; continue; } sent = true; if (does is Purpose.Crate or Purpose.Cradle) break; } // one squad for a crate on the ground
            if (sent) { _sent = to; _sentAt = _now; _sentWar = false; Say("Get crate"); } else Say(why); // nobody given it: every squad in hand carries a crate already
            return;
        }
        var any = false; for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number) && _g[i].Carrying) { Give(c, new Order(OrderKind.Unload, _g[i].Number, to.X, to.Y)); any = true; }
        if (any) { _sent = to; _sentAt = _now; _sentWar = false; Say("Unload"); }
    }
}
