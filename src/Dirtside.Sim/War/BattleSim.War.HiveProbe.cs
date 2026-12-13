using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The Hive probes before it attacks (Build 4, item 10; R-tunnels-probes.md 6; TRACK "probes"). The owner's reading: it launches a great attack when it believes its force can beat the
// defences it has seen. It groups what it knows of us into sectors (HiveMind.Sectors, 32 slots). A probe is one small nest sent to a sector it knows little about: it waits probe.edge metres
// off, then hits, and is called back when it has lost probe.probeLoss, after probe.probeTime seconds of contact, or when our men there rise by probe.reactMen. What it brings back:
// how many bugs one man of ours there costs (ManScale), how quickly guns or men answered, and confidence.
// What it believes a place needs: probe.base + perMan * men seen * ManScale + perGun * guns seen + perLine * trenches, banks and fences seen. Confidence = 1 - e^-(recent probes + sightings).
// It attacks only when its free strength >= need * (rMin + (rMax - rMin) * (1 - confidence)): unprobed it wants three times, well probed 1.2 times. It picks worth over need, with a bonus
// (probe.slowReact) where the answer was slow.
// FAIR: everything here reads only what its bodies saw and felt: _hive.Buildings (Know), the seen squares (MenNear), the stings and shells on its own nests (StungAt, ShelledAt) and our men
// its bugs downed (MeleeWon). Never our squads, our bodies or our buildings as they truly are. Every probe, retarget and call-back is an order through the Seat (Decide), or a tunnel (DigTunnel).
public sealed partial class BattleSim
{
    private static readonly BattleData.ProbeData NoProbe = new();
    private BattleData.ProbeData Pd => _d.Hive.Probe ?? NoProbe;

    /// <summary>Probes that may be out at once at most (probe.probes is kept to this).</summary>
    internal const int ProbesMost = 10;
    /// <summary>The probes out now (State 0: free).</summary>
    private readonly HiveProbe[] _probes = new HiveProbe[ProbesMost];
    /// <summary>Probes sent in this war (their numbers in its thoughts); our men its bugs had downed at the last step (what the probes in contact share); when it last said why it waits.</summary>
    private int _probeN, _probeWon, _probeSaidAt = -100000;

    // ---- Sectors: what it knows, grouped. Every two seconds, from what it saw.

    /// <summary>The sector within probe.sectorJoin of (x, z), or a new one there (make), or -1.</summary>
    private int SectorAt(float x, float z, bool make)
    {
        var b = _hive.Sectors; var join = Pd.SectorJoin; var best = -1; var bd = join * join; var free = -1;
        for (var k = 0; k < SectorBook.Slots; k++) { ref readonly var s = ref b.Sectors[k]; if (!s.Used) { if (free < 0) free = k; continue; } var d = (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z); if (d <= bd) { bd = d; best = k; } }
        if (best >= 0 || !make) return best;
        if (free < 0) { bd = float.MaxValue; for (var k = 0; k < SectorBook.Slots; k++) { ref readonly var s = ref b.Sectors[k]; var d = (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z); if (d < bd) { bd = d; best = k; } } return best; } // full: the nearest takes it
        b.Sectors[free] = new Sector { Used = true, X = x, Z = z, ShellAnswer = -1, MenAnswer = -1 }; b.Count++; return free;
    }

    /// <summary>Every two seconds: what it knows of us, sector by sector. Only what it saw (its list of our buildings, the seen squares). No allocation.</summary>
    private void KnowSectors(int strength)
    {
        var m = _hive; var b = m.Sectors.Sectors; var pd = Pd; var fresh = (int)(120 * ISimView.TicksPerSecond);
        for (var k = 0; k < SectorBook.Slots; k++) { ref var s = ref b[k]; s.Men = s.Guns = s.Lines = s.Posts = s.Fresh = 0; s.Worth = 0; s.HasBest = false; s.Wheels = false; }
        foreach (var k in m.Mind.Buildings) // v0.1.2 (bugs W1): only what reached the Hive
        {
            if (k.Gone) continue; var n = SectorAt(k.X, k.Z, true); if (n < 0) continue; ref var s = ref b[n]; var d = _d.Buildings[k.Kind];
            if (IsGroundGun(d.Does) /* v0.3.4 (contract; v034-sky, v034-thatch): a Gun nest too, never a Sky gun */) s.Guns++; if (d.Does.IsLine()) s.Lines++;
            var w = WorthOf(k, strength); if (w > s.Worth) { s.Worth = w; s.Best = k.Number; s.HasBest = true; }
            if (_tick - k.Tick < fresh) s.Fresh++; s.SeenAt = Math.Max(s.SeenAt, k.Tick);
        }
        var mind = m.Mind; for (var q = 0; q < mind.At.Length; q++)
        {
            if (mind.At[q] == 0 || _tick - mind.At[q] > Stale || mind.Men[q] == 0) continue; var n = SectorAt(mind.X[q], mind.Z[q], true); if (n < 0) continue; ref var s = ref b[n];
            s.Men += mind.Men[q]; s.Wheels |= mind.Wheels[q]; if (_tick - mind.At[q] < fresh) s.Fresh++; s.SeenAt = Math.Max(s.SeenAt, mind.At[q]); var w = mind.Wheels[q] ? 2.2f : 1.2f; if (w > s.Worth && !s.HasBest) s.Worth = w;
        }
        // A sector where it knows of nothing any more is let go (unless a probe is out there).
        for (var k = 0; k < SectorBook.Slots; k++) { ref var s = ref b[k]; if (!s.Used || s.Men > 0 || s.Worth > 0 || s.Guns + s.Lines > 0 || ProbingSector(k)) continue; s = default; m.Sectors.Count--; }
        for (var k = 0; k < SectorBook.Slots; k++) { ref var s = ref b[k]; if (s.Used) s.Reach = KnownReach(s.X, s.Z); }
    }

    private bool ProbingSector(int n) { foreach (ref readonly var p in _probes.AsSpan()) if (p.State != 0 && p.Sector == n) return true; return false; }

    // ---- What it believes, and how sure it is.

    /// <summary>What it believes a place needs: probe.base + perMan * men seen * what its probes measured there + perGun * guns seen + perLine * trenches, banks and fences seen. Seen only.</summary>
    private float Believed(float x, float z, out int men, out int guns, out int sector)
    {
        var pd = Pd; men = MenNear(x, z, pd.MenWithin, Stale, out _, out _); guns = GunsNear(x, z, pd.GunsWithin); var lines = LinesNear(x, z, pd.LinesWithin); sector = SectorAt(x, z, false);
        var scale = sector >= 0 && _hive.Sectors.Sectors[sector].ManScale > 0 ? _hive.Sectors.Sectors[sector].ManScale : 1;
        var need = MathF.Max(1, pd.Base + pd.PerMan * men * scale + pd.PerGun * guns + pd.PerLine * lines + Wd.Need * DefencesNear(x, z, pd.LinesWithin, Purpose.Wire) + Trd.Need * DefencesNear(x, z, pd.LinesWithin, Purpose.Traps) + Wl.Need * DefencesNear(x, z, pd.LinesWithin, Purpose.Wall)); /* v0.3.4 (v034-walls): a known wall (walls.need) */ // v0.1.2 (defences W3): known wire and traps (wire.need, traps.need)
        if (_dark > 0.001f && Nd.Bold < 1 && !LightKnownNear(x, z)) need = MathF.Max(1, need * (1 + (Math.Clamp(Nd.Bold, 0, 1) - 1) * _dark)); // night.bold: it knows our men are half blind, unless it knows a spotlight watches there
        return need;
    }

    /// <summary>v0.1.2 (defences W3): wire or trap lines it has seen within so far.</summary>
    private int DefencesNear(float x, float z, float far, Purpose does) { var n = 0; foreach (var k in _hive.Mind.Buildings) { if (k.Gone || _d.Buildings[k.Kind].Does != does) continue; if ((k.X - x) * (k.X - x) + (k.Z - z) * (k.Z - z) < far * far) n++; } return n; }
    /// <summary>v0.1.2 (defences W3): a spotlight it knows of within light.reach of a place (at night it shines).</summary>
    private bool LightKnownNear(float x, float z) { var r = MathF.Max(1, Ld.Reach); foreach (var k in _hive.Mind.Buildings) if (!k.Gone && _d.Buildings[k.Kind].Does == Purpose.Light && (k.X - x) * (k.X - x) + (k.Z - z) * (k.Z - z) < r * r) return true; return false; }

    /// <summary>Dug lines (trenches, banks) it has seen within so far; wire and traps are counted apart.</summary>
    private int LinesNear(float x, float z, float far)
    {
        var n = 0; foreach (var k in _hive.Mind.Buildings) { if (k.Gone) continue; var d = _d.Buildings[k.Kind].Does; if (!d.IsDug()) continue; /* v0.1.2: wire and traps count apart (Believed) */ if ((k.X - x) * (k.X - x) + (k.Z - z) * (k.Z - z) < far * far) n++; } return n;
    }

    /// <summary>The weight of its probes there now: full for probe.strikeWithin seconds after the newest, then fading over probe.remember seconds.</summary>
    private float ProbeWeight(in Sector s)
    {
        if (s.Recent <= 0) return 0; var pd = Pd; var age = (_tick - s.RecentAt) * Dt; return age <= pd.StrikeWithin ? s.Recent : s.Recent * MathF.Exp(-(age - pd.StrikeWithin) / MathF.Max(1, pd.Remember));
    }

    /// <summary>How sure it is of what it believes there, 0..1: 1 - e^-(its probes' weight + what fresh sightings add, at most probe.sightMost). Sightings only sharpen what its probes began:
    /// a place it never probed is 0% sure, so it wants probe.rMax times what it believes (the owner: "unprobed they want three times").</summary>
    private float Confidence(int sector)
    {
        if (sector < 0) return 0; var pd = Pd; ref readonly var s = ref _hive.Sectors.Sectors[sector]; var w = ProbeWeight(s); if (w <= 0) return 0; return 1 - MathF.Exp(-(w + MathF.Min(pd.SightMost, pd.SightWorth * s.Fresh)));
    }

    /// <summary>Times what it believes it needs that it wants before it attacks: probe.rMax knowing nothing, probe.rMin when sure.</summary>
    private float Margin(float confidence) { var pd = Pd; return pd.RMin + (pd.RMax - pd.RMin) * (1 - Math.Clamp(confidence, 0, 1)); }

    /// <summary>Its probes there found the answer slow (guns and men came later than probe.slowAfter seconds after contact).</summary>
    private bool SlowThere(int sector) => sector >= 0 && _hive.Sectors.Sectors[sector].Answered && _hive.Sectors.Sectors[sector].Answer > Pd.SlowAfter;

    /// <summary>An offensive it would make but for its doubt: said in its thoughts once a minute at most.</summary>
    private void Doubts(string what, float need, float want, float confidence, int strength, float x, float z)
    {
        if (_tick - _probeSaidAt < 60 * ISimView.TicksPerSecond) return; _probeSaidAt = _tick;
        Think($"Believes the {what} needs {need:F0}; it is {(confidence < 0.3f ? "unsure" : "not sure enough")} ({confidence * 100:F0}%), so it wants {want:F0} and has {strength}: it probes first", x, z);
    }

    // ---- Probes.

    private static readonly string[] Ways = ["north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west"];
    /// <summary>Which way a place lies from the Hive, for its thoughts.</summary>
    private string WayOf(float x, float z) { var h = _w!.Hive; var a = MathF.Atan2(x - h.X, z - h.Z); var n = (int)MathF.Round(a / (MathF.PI / 4)); return Ways[(n % 8 + 8) % 8]; }

    /// <summary>The name of what is in a sector, for its thoughts.</summary>
    private string SectorWhat(in Sector s)
    {
        if (s.HasBest) foreach (var k in _hive.Mind.Buildings) if (k.Number == s.Best) return _d.Buildings[k.Kind].Shown.ToLowerInvariant(); return s.Wheels ? "road" : "camp";
    }

    /// <summary>Where a probe goes in a sector: the best thing it knows there, or the middle.</summary>
    private (float, float) SectorAim(in Sector s)
    {
        if (s.HasBest) foreach (var k in _hive.Mind.Buildings) if (k.Number == s.Best && !k.Gone) return (k.X, k.Z); return (s.X, s.Z);
    }

    /// <summary>Each think while no offensive gathers: up to probe.probes small nests go out, each to a different sector, the most worth with the least fresh knowledge first.</summary>
    private void SendProbes()
    {
        var pd = Pd; var most = Math.Min(pd.Probes, ProbesMost); if (most <= 0) return; var busy = 0; foreach (ref readonly var p in _probes.AsSpan()) if (p.State != 0) busy++; if (busy >= most) return;
        var m = _hive; var b = m.Sectors.Sectors; var hd = _d.Hive; var pick = -1; var ps = 0f;
        for (var k = 0; k < SectorBook.Slots; k++)
        {
            ref readonly var s = ref b[k]; if (!s.Used || s.Worth <= 0 || ProbingSector(k)) continue; if (s.Probes > 0 && (_tick - s.ProbeAt) * Dt < pd.Again) continue;
            var own = false; foreach (var pl in m.Places) if (pl.State == HivePlace.Standing && (pl.X - s.X) * (pl.X - s.X) + (pl.Z - s.Z) * (pl.Z - s.Z) < hd.Guard * hd.Guard) { own = true; break; } if (own) continue; // beside its own place: that is defence
            var score = s.Worth / (1 + ProbeWeight(s) + MathF.Min(pd.SightMost, pd.SightWorth * s.Fresh)); if (score > ps) { ps = score; pick = k; }
        }
        if (pick < 0) return;
        // The smallest free nest goes (a probe is cheap; the offensive needs the great ones).
        Household? nest = null; foreach (var h in _houses) { if (!Free(h) || h.Plan == Plan.Attack || Held(h.I) || KeptOut(h) /* v0.3.3 (contract): a flight or a Verger household is never picked for this (KeptOut) */) continue; if (nest is null || h.Fighters < nest.Fighters) nest = h; } if (nest is null) return;
        var slot = -1; for (var n = 0; n < ProbesMost; n++) if (_probes[n].State == 0) { slot = n; break; } if (slot < 0) return;
        ref var sec = ref b[pick]; var (ax, az) = SectorAim(sec); var need = Believed(ax, az, out _, out _, out _); var sure = Confidence(pick); var what = SectorWhat(sec); var start = AliveIn(nest.I);
        // v0.1.2 (bugs W1): at times a Tunnel bug digs towards it first (before "beneath" it comes up outside the reach it believes we have; after, beneath our men at times); the probe walks,
        // and goes through any pair that stands on its way (NestRoute).
        var tunnel = Td.Most > 0 && _dice.Chance(Math.Clamp(pd.ByTunnel, 0, 1)) && TunnelFor(nest.X, nest.Z, ax, az);
        float ex = ax, ez = az;
        {
            var d = MathF.Sqrt((nest.X - ax) * (nest.X - ax) + (nest.Z - az) * (nest.Z - az)); if (d > pd.Edge && d > 0) { ex = ax + (nest.X - ax) / d * pd.Edge; ez = az + (nest.Z - az) / d * pd.Edge; }
            SetDoing(nest.I, HiveMind.Attacking); Decide(nest, new Told(OrderKind.Move, 0, ex, ez));
        }
        _probes[slot] = new HiveProbe { State = HiveProbe.Going, Nest = nest.I, Sector = pick, Number = ++_probeN, At = _tick, Contact = -1, Hit = -1, Shell = -1, Rose = -1, Start = start, AimX = ax, AimZ = az, EdgeX = ex, EdgeZ = ez };
        sec.Sent += start;
        Think($"Probe {_probeN}: {start} bugs go{(tunnel ? ", a Tunnel bug digging ahead," : "")} to test the {what} to the {WayOf(ax, az)}. It believes it needs {need:F0} there but is {(sure < 0.3f ? "unsure" : "not sure enough")} ({sure * 100:F0}%)", ax, az);
    }


    /// <summary>Each think: every probe out goes on, hits, measures, and is called back.</summary>
    private void StepProbes()
    {
        var m = _hive; var pd = Pd; var won = m.MeleeWon - _probeWon; _probeWon = m.MeleeWon; var touching = 0;
        // Our men its bugs downed since the last step go to the probes in contact now (felt: they were stung in the last four seconds).
        if (won > 0) { foreach (ref readonly var p in _probes.AsSpan()) if (p.State != 0 && p.Contact >= 0 && _tick - _houses[p.Nest].StungAt < 4 * ISimView.TicksPerSecond) touching++; }
        for (var n = 0; n < ProbesMost; n++)
        {
            ref var p = ref _probes[n]; if (p.State == 0) continue; var h = _houses[p.Nest]; var left = AliveIn(p.Nest);
            if (p.State == HiveProbe.Back) { Heard(ref p, left); continue; } // v0.1.2 (bugs W1): what it found reaches the Hive only with a Psybug, or when it is home
            if (left == 0 || h.Used == 0 || Wild(h) || m.PlaceOf[p.Nest] < 0) { EndProbe(ref p, left, left == 0 ? "every bug of it died" : "it went wild"); continue; }
            if (won > 0 && touching > 0 && p.Contact >= 0 && _tick - h.StungAt < 4 * ISimView.TicksPerSecond) { var share = (won + touching - 1) / touching; p.Killed += Math.Min(share, won); won -= Math.Min(share, won); touching--; }
            // First contact: one of ours stung it. From then on it watches for the answer.
            var eyes = Carried(p.Nest); // v0.1.2: what the probe itself saw (it carries it), and what the Hive knew when it left
            if (p.Contact < 0 && h.StungAt >= p.At) { p.Contact = h.StungAt; p.Seen0 = MenNear(eyes, p.AimX, p.AimZ, pd.MenWithin, Fresh, out _, out _); p.SeenMost = p.Seen0; }
            if (p.State == HiveProbe.Going)
            {
                var there = (h.X - p.EdgeX) * (h.X - p.EdgeX) + (h.Z - p.EdgeZ) * (h.Z - p.EdgeZ) < 150 * 150;
                if (there || p.Contact >= 0 || (_tick - p.At) * Dt > 600) { p.State = HiveProbe.Hitting; p.Hit = _tick; Send(h, p.AimX, p.AimZ, true); } // its own word: the plan went with it
                continue;
            }
            if (p.Contact >= 0)
            {
                var seen = MenNear(eyes, p.AimX, p.AimZ, pd.MenWithin, Fresh, out _, out _); p.SeenMost = Math.Max(p.SeenMost, seen);
                if (p.Shell < 0 && h.ShelledAt >= p.Contact) p.Shell = h.ShelledAt - p.Contact; // a shell fell on it: the guns answered
                if (p.Rose < 0 && p.SeenMost >= p.Seen0 + Math.Max(1, pd.ReactMen)) p.Rose = _tick - p.Contact; // more of ours came
            }
            var lost = 1 - left / (float)Math.Max(1, p.Start);
            if (lost >= pd.ProbeLoss) { EndProbe(ref p, left, $"lost {lost * 100:F0}%"); continue; }
            if (p.Rose >= 0) { EndProbe(ref p, left, "more of theirs came"); continue; }
            if (p.Contact >= 0 && (_tick - p.Contact) * Dt >= pd.ProbeTime) { EndProbe(ref p, left, $"{pd.ProbeTime:F0} seconds of it is enough"); continue; }
            if (p.Contact < 0 && p.Hit >= 0 && (_tick - p.Hit) * Dt >= pd.ProbeTime * 2) { EndProbe(ref p, left, "nobody met it"); continue; }
        }
    }

    /// <summary>A probe ends: it turns back by its own word (the plan went with it). v0.1.2 (bugs W1, no cheating): what it found reaches the Hive only when its news does (a Psybug of it
    /// runs, or it walks into a circle and that place's messenger comes; <see cref="Heard"/>). Until then the probe's place stays taken.</summary>
    private void EndProbe(ref HiveProbe p, int left, string why)
    {
        var m = _hive; var h = _houses[p.Nest];
        if ((h.Able > 0 || Hides(h.I)) && !Wild(h) && m.Doing[p.Nest] == HiveMind.Attacking && !(m.Now?.Nests.Contains(p.Nest) ?? false)) { DecideHere(h, new Told(OrderKind.Back, 0, h.X, h.Z)); SetDoing(p.Nest, HiveMind.Home); }
        if (left == 0 || h.Used == 0 || Wild(h)) { Think($"Probe {p.Number} never comes back ({why}): the Hive learns nothing from it", p.AimX, p.AimZ); p = default; return; }
        p.State = HiveProbe.Back; p.Left = left; p.Ended = _tick; p.Why = why; if ((uint)p.Nest < (uint)m.Holding.Length) { m.Holding[p.Nest] = true; m.NestNews[p.Nest]++; } // what it learnt is news it carries
    }

    /// <summary>A probe on its way back: once what it carries has reached the Hive (its own messenger, its own walk into the Hive's circle, or the news of the place it walked home to),
    /// what it found goes into its sector. Dead first: the Hive learns nothing.</summary>
    private void Heard(ref HiveProbe p, int alive)
    {
        var m = _hive; var n = p.Nest; if ((uint)n >= (uint)m.NestDelivered.Length) { p = default; return; }
        var heard = m.NestDelivered[n] >= p.Ended || m.HandedAt[n] >= p.Ended && (uint)m.HandedTo[n] < (uint)m.HeardFrom.Length && (m.HandedTo[n] == 0 || m.HeardFrom[m.HandedTo[n]] >= m.HandedAt[n]);
        if (!heard) { if (alive == 0 && !m.Holding[n] || (_tick - p.Ended) * Dt > 3600) { Think($"Probe {p.Number}'s news never reached the Hive", p.AimX, p.AimZ); p = default; } return; }
        ProbeLearnt(ref p, p.Left, p.Why ?? "");
    }

    /// <summary>What a probe found goes into its sector (it has reached the Hive).</summary>
    private void ProbeLearnt(ref HiveProbe p, int left, string why)
    {
        var m = _hive; var pd = Pd;
        var lost = Math.Max(0, p.Start - left); var met = p.Contact >= 0;
        if ((uint)p.Sector < SectorBook.Slots && m.Sectors.Sectors[p.Sector].Used)
        {
            ref var s = ref m.Sectors.Sectors[p.Sector]; s.Recent = ProbeWeight(s) + 1; s.RecentAt = _tick; s.Probes++; s.ProbeAt = _tick; s.Lost += lost; s.MenSeen += p.SeenMost; s.Killed += p.Killed;
            if (met)
            {
                var span = (_tick - p.Contact) * Dt; s.ShellAnswer = p.Shell >= 0 ? p.Shell * Dt : -1; s.MenAnswer = p.Rose >= 0 ? p.Rose * Dt : -1;
                var answer = span; if (s.ShellAnswer >= 0) answer = MathF.Min(answer, s.ShellAnswer); if (s.MenAnswer >= 0) answer = MathF.Min(answer, s.MenAnswer); s.Answer = answer; s.Answered = true;
                // What one man of ours there is worth: its bugs lost for each of ours it saw, against what it expected. A place that bled its probe looks stronger; one that broke easily weaker.
                var measured = Math.Clamp(lost / (float)Math.Max(1, p.SeenMost) / MathF.Max(0.01f, pd.ExpectLoss), pd.ScaleLeast, MathF.Max(pd.ScaleLeast, pd.ScaleMost)); s.ManScale = s.ManScale > 0 ? (s.ManScale + measured) / 2 : measured;
            }
            else s.ManScale = s.ManScale > 0 ? (s.ManScale + pd.ScaleLeast) / 2 : MathF.Max(pd.ScaleLeast, 0.01f); // it went in and nobody stood: weaker than it thought
            var need = Believed(p.AimX, p.AimZ, out _, out _, out var sec); var sure = Confidence(sec);
            var answered = !met ? "nobody met it" : $"{(s.ShellAnswer >= 0 ? $"guns answered in {s.ShellAnswer:F0} s" : "no guns answered")}{(s.MenAnswer >= 0 ? $", more men came in {s.MenAnswer:F0} s" : "")}";
            Think($"Probe {p.Number} at the {SectorWhat(s)} comes back ({why}): lost {lost} of {p.Start}, {p.Killed} of theirs fell, {answered}. Now it believes it needs {need:F0} there and is {sure * 100:F0}% sure", p.AimX, p.AimZ);
        }
        p = default;
    }

    /// <summary>Probes out now, for tools and tests.</summary>
    internal int ProbesOut() { var n = 0; foreach (ref readonly var p in _probes.AsSpan()) if (p.State != 0) n++; return n; }
}

/// <summary>A probe out (owned by the probes track). State: 0 free, 1 going to the edge, 2 hitting, 3 under the ground (by tunnel). Nest: the nest. Sector: where it went. Number: its number in this war.
/// At: sent. Hit: when it went in. Contact: first sting (-1 none yet). Shell, Rose: ticks from contact to the first shell on it, and to our men rising by probe.reactMen (-1 none).
/// Start: its bugs alive when sent. Seen0, SeenMost: our men it saw at contact, and the most since. Killed: ours it downed. AimX/Z: what it tests; EdgeX/Z: where it waits first.</summary>
internal struct HiveProbe
{
    /// <summary>v0.1.2 (bugs W1): Back: it ended and turns home; what it found waits until its news reaches the Hive (Ended: when it ended, Left: its bugs alive then, Why: why it ended).</summary>
    public const byte Going = 1, Hitting = 2, Back = 4;
    public byte State; public int Nest, Sector, Number, At, Hit, Contact, Shell, Rose, Start, Seen0, SeenMost, Killed, Ended, Left; public float AimX, AimZ, EdgeX, EdgeZ; public string? Why;
}
