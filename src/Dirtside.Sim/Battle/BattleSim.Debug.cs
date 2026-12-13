using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>Something on its way: where it will burst, in how many seconds, what it is and how much.</summary>
public readonly record struct ShellView(float X, float Z, float Seconds, string What, float Kg);

/// <summary>What one body is about, for lines on the ground. Target, Leader: places in the list or -1 (Leader: for a bug, the Psybug it hears best).</summary>
public readonly record struct BodyMind(int Id, Side Side, float X, float Z, float Radius, float GoX, float GoZ, int Group, bool HasTarget, float TargetX, float TargetZ, bool Seen, bool HasLeader, float LeaderX, float LeaderZ);

// Looking inside, for the developer panel. Call between steps. Nothing here changes the battle.
public sealed partial class BattleSim
{
    /// <summary>The picture is given only those bugs our side sees now. The battle is the same.</summary>
    public bool OnlyKnown { get; set; }
    /// <summary>Shells and deeds that found no room in their lists, so never happened.</summary>
    public int ShellsLost { get; private set; }
    public long DeedsLost { get { var n = 0L; foreach (var f in _bodyFx) n += f.Lost; foreach (var f in _groupFx) n += f.Lost; return n; } }
    /// <summary>All places for bodies, taken or not.</summary>
    public int Capacity => _b.Length;
    public int FlyingNow => _flyN;
    public int SmokeNow { get { var n = 0; for (var i = 0; i < _cloudN; i++) if (_clouds[i].Until > _tick * Dt && _clouds[i].Kind == 0) n++; return n; } }

    private bool Known(in Body b)
    {
        if (!b.InTrench) return Watched(b.X, b.Z); for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Able > 0 && (q.X - b.X) * (q.X - b.X) + (q.Z - b.Z) * (q.Z - b.Z) < 20 * 20) return true; } return false;
    }

    /// <summary>The number of the group a decision was made by or in, as in <see cref="GroupInfo.Number"/>; -1 when it was everybody's commander.</summary>
    public int GroupOf(in Decision d) => !d.Group ? GroupOf(d.Who) : d.Side == Side.Bugs ? Infantry + _batteries.Length + d.Who : d.Who < Infantry ? d.Who : -1;
    public int FirstHousehold => Infantry + _batteries.Length;
    public int Squads => Infantry;
    public string DoingOf(int group) => group < 0 ? "" : group < Infantry ? Doing(_squads[group], Standing(_squads[group])) : group < FirstHousehold ? Doing(_batteries[group - Infantry], 2, 1) : group - FirstHousehold < _houses.Length ? Doing(_houses[group - FirstHousehold]) : "";

    /// <summary>Where a group wants to be. False: it stays.</summary>
    public bool Wants(int group, out Vector2 from, out Vector2 to)
    {
        from = to = default; if (group < 0) return false;
        if (group < Infantry) { var q = _squads[group]; from = new(q.X, q.Z); to = q.Count == 0 ? from : new(q.PostX[0], q.PostZ[0]); return q.Able > 0 && Vector2.DistanceSquared(from, to) > 64; }
        if (group < FirstHousehold) { var y = _batteries[group - Infantry]; var t = _tubes[y.First]; from = new(t.X, t.Z); to = y.Firing ? y.Plan.Mid : t.Busy ? new(t.AimX, t.AimZ) : from; return y.Firing || t.Busy; }
        var h = _houses[group - FirstHousehold]; from = new(h.X, h.Z); if (h.Able == 0) return false; if (h.Plan is Plan.Attack or Plan.Probe && !h.Player && h.Target >= 0) to = new(_g.Lookout[h.Target].X, _g.Lookout[h.Target].Z); else to = new(h.GoX, h.GoZ); return Vector2.DistanceSquared(from, to) > 64;
    }

    /// <summary>The way a body goes from here, as the rules have worked it out: along the trench, down its household's map of dangers, or straight.</summary>
    public int CopyWay(int body, Span<Vector2> into)
    {
        body = SlotOf(body); if (body < 0 || into.Length < 2) return 0; ref var b = ref _b[body]; if (!b.Alive || b.Gone) return 0; ref var t = ref _task[body]; var n = 0; into[n++] = new(b.X, b.Z); var to = new Vector2(t.X, t.Z);
        if (b.Side == Side.Humans && b.InTrench && b.Node >= 0 && t.Node >= 0 && _g.PathLength(b.Node, t.Node) < 1e5f) { for (var at = b.Node; at != t.Node && n < into.Length;) { at = _g.StepTo(at, t.Node); into[n++] = _g.Node[at]; } return n; }
        if (b.Side == Side.Bugs && _houses[b.Group] is { FieldGoal: >= 0 } h && Vector2.Distance(into[0], to) > 14) n = Down(h, into, n); if (n < into.Length) into[n++] = to; return n;
    }

    private int Down(Household h, Span<Vector2> into, int n)
    {
        var c = _g.CellAt(into[n - 1].X, into[n - 1].Y); var c0 = _g.C; while (n < into.Length - 1) { var best = c; int cx = c % c0, cz = c / c0; for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) { if ((uint)(cx + ox) >= c0 || (uint)(cz + oz) >= c0) continue; var o = c + oz * c0 + ox; if (h.Field[o] < h.Field[best]) best = o; } if (best == c) break; c = best; into[n++] = _g.CellMiddle(c); } return n;
    }

    /// <summary>The way of a whole group: of a household by its map, of a squad by its leader.</summary>
    public int CopyGroupWay(int group, Span<Vector2> into)
    {
        if (!Wants(group, out var from, out var to) || into.Length < 2) return 0; if (group < Infantry) return _squads[group].Leader is >= 0 and var l && _b[l].Able ? CopyWay(_b[l].Id, into) : 0; if (group < FirstHousehold) return 0; var h = _houses[group - FirstHousehold]; into[0] = from; var n = h.FieldGoal >= 0 ? Down(h, into, 1) : 1; if (n < into.Length) into[n++] = to; return n;
    }

    /// <summary>The living within some metres of a place.</summary>
    public int CopyMinds(float x, float z, float r, Span<BodyMind> into)
    {
        var n = 0; for (var i = 0; i < _b.Length && n < into.Length; i++)
        {
            ref var b = ref _b[i]; if (b.Gone || !b.Alive || !Within(b, x, z, r)) continue; ref var t = ref _task[i]; var at = b.Threat >= 0 ? b.Threat : b.Target; var has = at >= 0 && at < _b.Length && _b[at].Alive && !_b[at].Gone; var lead = b.Side == Side.Bugs ? Beadle(i) : _squads[b.Group].Leader; if (lead == i) lead = -1; var led = lead >= 0 && _b[lead].Able;
            into[n++] = new BodyMind(b.Id, b.Side, b.X, b.Z, _d.Kinds[b.Kind].Radius, t.X, t.Z, GroupOf(b.Id), has, has ? _b[at].X : 0, has ? _b[at].Z : 0, b.Side == Side.Humans || Known(b), led, led ? _b[lead].X : 0, led ? _b[lead].Z : 0);
        }
        return n;
    }

    private int Beadle(int i) { var h = _houses[_b[i].Group]; var best = -1; var bd = 1e9f; for (var k = h.First; k < h.First + h.Count; k++) { ref var b = ref _b[k]; if (!b.Able || b.Role != Role.Beadle) continue; var d = (b.X - _b[i].X) * (b.X - _b[i].X) + (b.Z - _b[i].Z) * (b.Z - _b[i].Z); if (d < bd) { bd = d; best = k; } } return best; }

    public int CopyShells(Span<ShellView> into)
    {
        var n = 0; for (var i = 0; i < _flyN && n < into.Length; i++) { ref var f = ref _fly[i]; var kg = f.What switch { Howitzer => f.At > 0 ? f.At : _d.Howitzer.Kg, Mortar => _d.Mortar.Kg, Grenade => _d.Grenade.Kg, Rocket => _d.Launcher.Kg, Resin or SmokeShell or BugSmoke or BugGas => 0, _ => f.At }; into[n++] = new ShellView(f.X, f.Z, f.Due - _tick * Dt, f.What switch { SmokeShell => "smoke", Howitzer => "shell", Mortar => "mortar", Grenade => "grenade", Rocket => "rocket", Resin => "glue", BugSmoke => "bug smoke", BugGas => "bug gas", BugHe => "bug grenade", _ => "bursting bug" }, kg); }
        return n;
    }

    // The trench net: points and up to four links each.
    public int TrenchPoints => _g.Nodes;
    public Vector2 TrenchPoint(int i) => _g.Node[i];
    public int TrenchLink(int i, int k) => _g.Links[i * 4 + k];
    public int TrenchLine(int i) => _g.Line[i];

    public const float SquareSize = Footing.Cell;
    /// <summary>The ground as the bugs fear it, for the 4 m square a place is in. Eyes: how many lookouts see it (0: cover for them). Died: how freshly and how many of them died there, by those who remember it best.</summary>
    public (int Eyes, float Died, bool Closed) Fear(float x, float z) { var died = 0f; if (_w is not null) return (Many(_g.Seen(x, z)), 0, _g.Stuck(x, z)); var c = _g.CellAt(x, z); var at = HeatAt(x, z); foreach (var h in _houses) if (h.Able > 0) died = MathF.Max(died, h.Heat[at]); return (BitOperations.PopCount(_g.SeenBy[c]), died, _g.Rough[c] == 255); }
    /// <summary>Whether this squad sees this square now.</summary>
    public bool Sees(int group, float x, float z) { if ((uint)group >= (uint)Infantry) return false; var q = _squads[group]; if (q.Able == 0) return false; float dx = q.X - x, dz = q.Z - z, d2 = dx * dx + dz * dz; return (d2 <= 14 * 14 || (OwnEyes(q) is { } own ? own[_g.CellAt(x, z)] : (_g.Seen(x, z) & EyeBit(q)) != 0) && NightSees(MathF.Sqrt(d2), _d.Kinds[Rifleman].Sight, x, z)) && (_cloudN == 0 || !Smoked(q.X, q.Z, x, z)); } // v0.1.3 (look, playtest #47): the night's cut too, as the rules' own eyes (BattleSim.Orders.cs)
    /// <summary>v0.1.3 (look, playtest #47): for the "what the chosen squads see" view: where a squad stands and how far it sees now (the night cuts it) and by day; false: no such squad.</summary>
    public bool SightOf(int group, out float x, out float z, out float now, out float day)
    {
        x = z = now = day = 0; if ((uint)group >= (uint)Infantry) return false; var q = _squads[group]; if (q.Able == 0) return false;
        x = q.X; z = q.Z; day = _d.Kinds[Rifleman].Sight; now = NightReach(day); return true;
    }
    /// <summary>In a war: how much of the planet's ground, ways and footprints is kept just now.</summary>
    public string Ground() => _w is not { } w ? "" : $"pages {_g.PagesLive}, earth {_field.Land!.PageCount}, ways {w.Ways.PiecesLive}";
    /// <summary>Milliseconds since the start in: table, groups, bodies, what they did, the view.</summary>
    public void CopyClock(Span<double> into) { for (var i = 0; i < _clock.Length && i < into.Length; i++) into[i] = _clock[i] * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }

    /// <summary>Everything about one body, a line each, for a reader who doesn't know the code.</summary>
    public void Tell(int body, List<string> into)
    {
        into.Clear(); body = SlotOf(body); if (body < 0) { into.Add("Nobody"); return; } ref var b = ref _b[body]; ref var t = ref _task[body]; var inv = System.Globalization.CultureInfo.InvariantCulture; string N(float v, string f = "0.#") => v.ToString(f, inv);
        into.Add($"Number {b.Id}, {TradeOf(b.Role)}, {(b.Side == Side.Bugs ? "nest " + (b.Group + 1) + ", shell: " + _d.Shells[b.Shell].Name : b.Group < Infantry ? "squad " + (b.Group + 1) : "gun crew")}"); if (b.Gone) { into.Add(b.Act == Act.Dead ? "No longer in the battle" : b.Under > 0 ? "In its burrow; may come out again" : "Gone home"); return; } if (b.Act == Act.Dead) { into.Add($"Dead for {N(b.ActTime)} s{(b.Carrier >= 0 ? ", being carried by " + _b[b.Carrier].Id : "")}"); return; }
        into.Add($"Now: {Spaced(b.Act.ToString())} for {N(b.ActTime)} s at {N(b.X)}, {N(b.Z)}, {N(MathF.Sqrt(b.VX * b.VX + b.VZ * b.VZ))} m/s{(b.InTrench ? ", in the trench" : "")}{(b.Where == WhereIs.Aircraft ? ", in aircraft " + b.Within : b.Riding && b.Carrier >= 0 ? ", riding on " + _b[b.Carrier].Id : "")}{(b.Climb > 0 ? ", climbing" : "")}");
        into.Add($"Health {N(b.Hp, "0")} of {N(b.Full, "0")}{(b.Down ? b.Asleep ? ", asleep from gas (until carried)" : b.Stable ? ", down, bandaged" : $", down, bleeding, {N(b.Bleed, "0")} s to live" : b.Bleed > 0 ? $", bleeding {N(b.Bleed)} a second" : "")}{(b.PartsLost != 0 ? $", {BitOperations.PopCount(b.PartsLost)} parts lost" : "")}");
        var way = Vector2.Distance(new(b.X, b.Z), new(t.X, t.Z)); into.Add($"Asked to: {Duty_(t.Duty)}, at {N(t.X)}, {N(t.Z)} ({N(way, "0")} m away){(t.Why != Why.None ? ", because: " + Spaced(t.Why.ToString()) : "")}"); if (t.Other >= 0 && t.Other < _b.Length) into.Add($"To do with: number {_b[t.Other].Id}, {TradeOf(_b[t.Other].Role)}");
        if (b.Target >= 0) into.Add($"Aims at number {_b[b.Target].Id}, {TradeOf(_b[b.Target].Role)}, {N(Vector2.Distance(new(b.X, b.Z), new(_b[b.Target].X, _b[b.Target].Z)), "0")} m"); if (b.Threat >= 0) into.Add($"Danger close: number {_b[b.Threat].Id}, {TradeOf(_b[b.Threat].Role)}, {N(Distance(ref b, b.Threat))} m"); if (b.SinceMoved > 1) into.Add($"Hasn't got on for {N(b.Held)} s");
        if (b.Side == Side.Humans)
        {
            var q = _squads[b.Group]; into.Add($"Courage {N(b.Nerve, "0")} (shaken below {N(_d.People.Shaken, "0")}, runs below {N(_d.People.Broken, "0")}){(b.Broken ? ", RUNNING" : "")}. Pinned {N(b.Press, "0.00")} of {N(_d.People.Pinned, "0.00")}. Skill {N(b.Skill, "0.00")}"); into.Add($"Temper: steadiness {N(SteadyOf(b), "0.0")}, patience {N(PatienceOf(b), "0.0")}. Rank {b.Rank}, {b.Fights} fights lived through"); /* v039-temper */ into.Add($"{b.Rounds} shots loaded, {b.Mags} magazines, {b.Grenades} grenades{(b.Role == Role.Launcher ? $", {b.Mounds} rockets" : "")}{(b.Reload > 0 ? $", reloading, {N(b.Reload)} s more" : "")}{(b.Cool > 0 ? $", next shot in {N(b.Cool)} s" : "")}");
            if (b.Group < Infantry) into.Add($"Squad: {Spaced(q.Order.ToString())}, {q.Able} can fight, sees {q.SeenN}, {q.Near} near, {q.Inside} inside, hears {q.Heard}{(q.Player ? ", yours" : ", the computer's")}"); return;
        }
        var h = _houses[b.Group]; into.Add($"Nest: {Doing(h).ToLowerInvariant()} for {N((_tick - h.Since) * Dt, "0")} s, {h.Fighters} fighters of {h.Start}, {h.Beadles} Psybugs, agreement {N(h.Accord, "0.00")} (attacks at {N(_d.Bugs.AccordForAttack, "0.00")}), gives up after losing {N(h.Nerve * 100, "0")} %{(h.Player ? ", yours" : "")}"); if (_tick < h.Shock) into.Add($"Stunned by a Psybug's death for {N((h.Shock - _tick) * Dt)} s"); if (h.Target >= 0) into.Add($"They want the place at {N(_g.Lookout[h.Target].X, "0")}, {N(_g.Lookout[h.Target].Z, "0")}, nearest of them {N(h.Front, "0")} m off"); into.Add($"{SeenFrom(b.X, b.Z)} lookouts see this place. {(b.Rushed ? "Rushing. " : "")}{(Known(b) ? "Our side sees it." : "Our side doesn't see it.")}");
    }

    private static string TradeOf(Role r) => r switch { Role.Leader => "sergeant", Role.Gunner => "machine gunner", Role.Assistant => "gunner's mate", Role.Launcher => "rocket soldier", Role.Crew => "gun crew", Role.Hand => "worker", Role.Driver => "truck", Role.Swarm => "Blade bug", Role.Shield => "Shield bug", Role.Bier => "Tunnel bug", Role.Beadle => "Psybug", Role.Censer => "Glue bug", Role.Porter => "Basket bug", Role.Taper => "Flame bug", Role.Mason => "Builder bug", Role.Biter => "Biter", Role.Chrism => "Medbug", _ => r.ToString().ToLowerInvariant() };
    private static string Duty_(Duty d) => d switch { Duty.Hold => "hold a place", Duty.Go => "go, fighting", Duty.Fast => "run", Duty.Help => "help somebody", Duty.Fetch => "fetch ammunition", Duty.Rest => "wait", Duty.Mass => "gather", Duty.Back => "fall back", Duty.Carry => "carry a body", Duty.Leave => "go home", _ => d.ToString().ToLowerInvariant() };
    /// <summary>"FriendsTooNear" to "friends too near".</summary>
    public static string Spaced(string name) { var s = new System.Text.StringBuilder(name.Length + 8); for (var i = 0; i < name.Length; i++) { if (i > 0 && char.IsUpper(name[i])) s.Append(' '); s.Append(char.ToLowerInvariant(name[i])); } return s.Replace("beadle", "Psybug").ToString(); }
}
