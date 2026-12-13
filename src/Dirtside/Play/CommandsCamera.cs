using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.1.2 (rtsui; B13 gaps 24, 27, 36, 40): the camera's deeds that look at what the hands hold (Look at selected, Follow), the four camera spots kept with the war, the
// Headquarters key (it opens the ship's panel; twice: only looks), buildings on the number keys, and Alt+number that takes a group off every other number.
public sealed partial class Commands
{
    /// <summary>The four camera spots: x, z, width, turn, and 1 once set (gap 40). Saved with the war.</summary>
    [Kept] private readonly float[][] _spots = [new float[5], new float[5], new float[5], new float[5]];
    /// <summary>Buildings on the number keys (gap 24): their Numbers; empty: none. Saved with the war.</summary>
    [Kept] private readonly int[][] _houses = [[], [], [], [], [], [], [], [], [], []];
    private static readonly string[] SpotDeeds = ["camera.spot1", "camera.spot2", "camera.spot3", "camera.spot4"];
    private static readonly string[] SpotSaid = ["Camera spot 1 kept", "Camera spot 2 kept", "Camera spot 3 kept", "Camera spot 4 kept"], SpotEmpty = ["Ctrl+F5 keeps it", "Ctrl+F6 keeps it", "Ctrl+F7 keeps it", "Ctrl+F8 keeps it"];
    private float _shipAt = -9;

    /// <summary>For the checks: a camera spot's place, width and turn, and whether it is set.</summary>
    public (Vector2 At, float Width, float Yaw, bool Set) Spot(int k) => (new Vector2(_spots[k][0], _spots[k][1]), _spots[k][2], _spots[k][3], _spots[k][4] > 0);
    /// <summary>For the checks: the buildings saved on a number key.</summary>
    public ReadOnlySpan<int> HousesOn(int k) => _houses[k];

    /// <summary>Every frame, before the plain letters: the camera's deeds that need the hands (Look at selected, Follow, the spots) and the Headquarters key.</summary>
    private void CameraDeeds(PlayContext c, PlayInput input, KeyMap m)
    {
        if (c.BarOpen) { if (!input.Ctrl && !input.Alt && input.Take(m["ship"])) Ship(c); return; } // v0.1.3 (playtest #1): the Headquarters key goes to the ship with the build list open too (the list's own letters were taken first)
        for (var k = 0; k < SpotDeeds.Length; k++)
        {
            var key = m[SpotDeeds[k]]; if (!input.Pressed.Contains(key)) continue; input.Take(key);
            if (input.Ctrl) { var s = _spots[k]; s[0] = c.At.X; s[1] = c.At.Y; s[2] = c.Camera.ViewWidthMetres; s[3] = c.Camera.YawDeg; s[4] = 1; Say(SpotSaid[k]); c.Deeds.Did("camera spot"); continue; }
            if (_spots[k][4] <= 0) { Say(SpotEmpty[k]); continue; } var at = new Vector2(_spots[k][0], _spots[k][1]); StopFollow();
            if (c.Hand is { } hand) hand.GoTo(at, _spots[k][2], _spots[k][3]); else c.Go(at, _spots[k][2]);
        }
        if (input.Ctrl || input.Alt) return;
        if (input.Take(m["camera.look"])) LookAtHand(c);
        if (input.Take(m["camera.follow"])) FollowHand(c);
        if (input.Take(m["ship"])) Ship(c);
    }

    /// <summary>Gap 36: the view glides to the middle of whatever is in hand: squads, men, vehicles, trucks, or the chosen building(s).</summary>
    private void LookAtHand(PlayContext c)
    {
        if (HandMiddle(c) is not { } at) { Say("Nobody selected"); return; } StopFollow(); c.Go(at, MathF.Min(c.Camera.ViewWidthMetres, 260)); c.Deeds.Did("look at selected");
    }

    /// <summary>The middle of what is in hand, or null. Over the groups, the men and the buildings: no garbage.</summary>
    private Vector2? HandMiddle(PlayContext c)
    {
        if (_airHand != 0 && CraftSpot(c, _airHand) is { } air) return air; /* v0.3.10 (v0310-hand) */ var sum = Vector2.Zero; var n = 0;
        if (_menN > 0 || _truckN > 0) foreach (ref readonly var b in c.Battle.Bodies) if (b.Act != Act.Dead && (ManAt(b.Id) >= 0 || _truckN > 0 && Array.IndexOf(_trucks, b.Id, 0, _truckN) >= 0)) { sum += new Vector2((float)b.X, (float)b.Z); n++; }
        for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number) && !Partial(_g[i].Number)) { sum += new Vector2(_g[i].X, _g[i].Z); n++; }
        if (n == 0 && c.War is { } w) { if (c.ChosenBuildings.Count > 0) foreach (var h in c.ChosenBuildings) { if (w.Building(h, out var b)) { sum += new Vector2(b.X, b.Z); n++; } } else if (c.ChosenBuilding >= 0 && w.Building(c.ChosenBuilding, out var one)) { sum = new Vector2(one.X, one.Z); n = 1; } }
        return n > 0 ? sum / n : null;
    }

    /// <summary>The Follow deed: the camera follows what is in hand (one man, else the first group); again: it stops.</summary>
    private void FollowHand(PlayContext c)
    {
        if (Following) { StopFollow(); Say("Stopped following"); return; }
        if (_airHand != 0) { FollowCraft(c, _airHand); return; } /* v0.3.10 (v0310-hand) */ if (_menN > 0) { FollowBody(c, ChosenMan()); return; } foreach (var k in _chosen) { FollowGroup(c, k); return; }
        Say("Nobody selected");
    }

    /// <summary>Gap 24: the Headquarters key opens the ship's panel and looks at it; pressed twice it only looks.</summary>
    private void Ship(PlayContext c)
    {
        if (c.War is not { } w || !w.Building(w.War.Ours, out var ship)) return; var twice = _now - _shipAt < DoubleClick; _shipAt = _now; StopFollow();
        if (!twice) { ClearAll(); c.ChosenBuildings.Clear(); c.ChosenBuilding = ship.Number; }
        c.Go(new Vector2(ship.X, ship.Z), Math.Clamp(c.Camera.ViewWidthMetres, 150, 400)); c.Deeds.Did("ship");
    }

    // ---- Number keys: groups, and buildings (gap 24); Alt+number steals (gap 27)

    /// <summary>One number key pressed (1-9, 0). Ctrl: keep what is in hand on it (a building when only a building is chosen); Shift: add to it; Alt: keep it there and take it off
    /// every other number; plain: pick it (twice: look at it).</summary>
    private void NumberKey(PlayContext c, PlayInput input, int k)
    {
        if (input.Ctrl && input.Alt) return; if (_airHand != 0 && (input.Ctrl || input.Alt || input.Shift)) { Say("No numbers for aircraft"); return; } // v0.3.10 (v0310-hand): and the number keeps what is on it
        if (input.Alt) { Steal(c, k); return; }
        if (input.Ctrl)
        {
            if (_menN > 0) { MakeSquad(c, k); _houses[k] = []; return; } // Build 5: on loose men, a new squad (item 24)
            if (_chosen.Count == 0 && c.ChosenBuilding >= 0) { _houses[k] = c.ChosenBuildings.Count > 0 ? [.. c.ChosenBuildings] : [c.ChosenBuilding]; _saved[k] = []; Say(_houses[k].Length == 1 ? $"Building on {k}" : $"{_houses[k].Length} buildings on {k}"); c.Deeds.Did("group save"); return; }
            _saved[k] = [.. _chosen]; _houses[k] = []; c.Deeds.Did("group save"); if (_chosen.Count == 0) Say($"Number {k} is empty now"); return;
        }
        if (input.Shift) { _saved[k] = [.. (_saved[k] ?? []).Union(_chosen)]; c.Deeds.Did("group add"); Say($"Added to {k}"); return; } // Shift+number: the selection is added to the group (CONTROLS.md)
        var twice = _number == k && _now - _lastNumber < DoubleClick; _number = k; _lastNumber = _now;
        if (_saved[k] is { Length: > 0 } kept && AnyAlive(kept)) { ClearAll(); c.ChosenBuildings.Clear(); foreach (var s in kept) if (Find(s) is >= 0 and var i && _g[i].Able > 0) _chosen.Add(s); _seek = true; c.Deeds.Did("group pick"); if (twice) GoSee(c); return; }
        if (HousesAlive(c, k) > 0) { ClearAll(); c.ChosenBuildings.Clear(); foreach (var h in _houses[k]) if (c.War!.Building(h, out var b) && !b.Ruin) { if (c.ChosenBuildings.Count == 0) c.ChosenBuilding = h; c.ChosenBuildings.Add(h); } if (c.ChosenBuildings.Count == 1) c.ChosenBuildings.Clear(); if (twice) LookAtHand(c); c.Deeds.Did("group pick"); return; }
        // v0.3.2 (playtest, item 4): the rule: an empty key keeps the hand. Nothing in hand, no building, nor the camera is touched. A key is emptied only when every group on it is
        // gone (no living man left) and every building on it is a ruin; a squad lying wounded keeps its number and says so (review: Able 0 is not dead).
        var waiting = _saved[k] is { Length: > 0 } held && AnyLiving(c, held);
        if (!waiting && _saved[k] is { Length: > 0 }) _saved[k] = []; if (_houses[k] is { Length: > 0 }) _houses[k] = [];
        Say(waiting ? $"None able on {k}" : $"Nothing on {k}. Ctrl+{k} sets it");
    }
    private bool AnyAlive(int[] kept) { foreach (var s in kept) if (Find(s) is >= 0 and var i && _g[i].Able > 0) return true; return false; }
    /// <summary>v0.3.2 (playtest, review): any group of these still listed with a living man in it (down, asleep or able): once a key press, over the bodies, no garbage.</summary>
    private bool AnyLiving(PlayContext c, int[] kept)
    {
        foreach (ref readonly var b in c.Battle.Bodies) if (b.Act is not Act.Dead && c.Battle.GroupOf(b.Id) is >= 0 and var g && Array.IndexOf(kept, g) >= 0 && Find(g) >= 0) return true;
        return false;
    }
    private int HousesAlive(PlayContext c, int k) { if (c.War is not { } w) return 0; var n = 0; foreach (var h in _houses[k]) if (w.Building(h, out var b) && !b.Ruin) n++; return n; }

    /// <summary>Gap 27: Alt+number keeps what is in hand on that number and takes it off every other number.</summary>
    private void Steal(PlayContext c, int k)
    {
        if (_menN > 0 && !Loose(c, k)) return; if (_chosen.Count == 0) { Say("Nobody selected"); return; }
        for (var n = 0; n < _saved.Length; n++) if (n != k && _saved[n] is { Length: > 0 } other) _saved[n] = Without(other, _chosen); _saved[k] = [.. _chosen]; _houses[k] = []; Say($"Only on {k}"); c.Deeds.Did("group save");
    }
    private static int[] Without(int[] from, SortedSet<int> take) { var n = 0; foreach (var g in from) if (!take.Contains(g)) n++; if (n == from.Length) return from; var r = new int[n]; n = 0; foreach (var g in from) if (!take.Contains(g)) r[n++] = g; return r; }
}
