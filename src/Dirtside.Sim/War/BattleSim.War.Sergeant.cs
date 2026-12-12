using System.Numerics;

namespace Dirtside.Sim.Battle;

public sealed partial class BattleData
{
    /// <summary>sergeant W5 (B18 section 1, tactics.json "sergeant"): how a squad's sergeant runs the fight in the area it was sent to. Area: metres round the spot it was sent to;
    /// ReSettle: degrees the danger must swing before he settles again; Settle: metres a man's place may move into cover; SettleEach: men settled a second; RearWatch: men kept
    /// facing back once a fight has started; PerTarget: most men on one small bug; SuppressMen: riflemen beside the machine gun firing where a crowd went out of sight, for SuppressFor
    /// seconds; ReloadShare: most of the able men reloading at once with bugs near; GrenadeCrowd: bugs together before a grenade goes in; Leaderless: seconds between his looks with
    /// no sergeant, for HandOver seconds, then the next man takes the lead; Officer: seconds between looks with an officer near; Quiet: metres with no bug, for QuietFor seconds,
    /// before men take things from our dead within Scavenge metres; SmokeEvery: seconds between smoke tins thrown when crossing open ground under fire; EngageAt: share of the
    /// opening range at which a squad told onto a bug takes its places; ShareEvery: seconds between evening out cartridges; Hurt: share of health below which a man goes to the rear rank.</summary>
    public sealed record SergeantData(float Area = 35, float ReSettle = 60, float Settle = 12, int SettleEach = 12, int RearWatch = 1, int PerTarget = 3, int SuppressMen = 2, float SuppressFor = 6,
        float ReloadShare = 0.34f, int GrenadeCrowd = 4, float Leaderless = 3, float HandOver = 20, float Officer = 0.5f, float Quiet = 40, float QuietFor = 10, float Scavenge = 25,
        float SmokeEvery = 20, float EngageAt = 0.8f, float ShareEvery = 10, float Hurt = 0.6f, /* v0.3.1 (contract) */ float SettleAide = 4, float PsybugRifle = 0, float SuppressHeard = 30, float HoleEvery = 20, float HoleReach = 30, float GunSlant = 30, float GunShift = 6, int GunBursts = 6, float HandOverGreen = 8, float HandOverVeteran = 2, /* v0.3.2 (contract; v032-field): "Fighting a swarm" at SwarmAt bugs a man; a pinned squad smokes after PinnedFor s and breaks away PinnedBack s after */ float SwarmAt = 3, float PinnedFor = 6, float PinnedBack = 2.5f, /* v0.3.2 (v032-field review): s "Throwing smoke" stays on the card */ float SmokeShown = 3);
    public SergeantData Sergeant = new();
}

// v0.1.2 (sergeant W5; B18 section 1 and the owner's words: "you order troops to an area; when they get there they act on their own, intelligently: their sergeant gives them
// orders and they try to stay alive"). OWNER: the sergeant track.
// Once a second for each of the player's rifle squads and Engineer teams (not the AI commander's, not crews, not while forced, in a building, on a truck or driven by hand), the
// squad's sergeant: settles his men into the best cover of the area it was sent to (never under Hold), gives each man a side to watch (one kept on the rear once a fight starts),
// hands out targets so no more than sergeant.perTarget shoot one small bug (the marksman the Psybug, the machine gun the thickest crowd, the bug the player right-clicked first),
// keeps the gun and two rifles firing where a crowd went out of sight (never under Hold fire), lets only a share reload at once, sends the hurt to the rear rank, throws smoke when
// they cross open ground under fire, and when it is quiet sends one man to take small things from our dead near by. With no sergeant the squad thinks slowly until the next man
// takes the lead. He writes only his own squad and its men (the squads think on many threads); what touches another body or a store is a Give carried out on one thread.
// Any order from the player clears his plan (Obey); he starts again once they are there.
public sealed partial class BattleSim
{
    private float[] _sgAreaX = [], _sgAreaZ = [], _sgSettleYaw = [], _sgSuppX = [], _sgSuppZ = [], _sgSuppVX = [], _sgSuppVZ = [], _sgSelf = [];
    private ulong[] _sgSettled = [];
    /// <summary>v0.3.1 (plan 01 G, 05 M-k): by squad, the men whose post was a dug, dry place at the last look; the men to settle again once (their post stopped being cover, or the
    /// bugs keep hitting it); the men already settled again for a shelled post. Made again by the looks after a load.</summary>
    [Save.Made("v0.3.1: made again by the sergeant's looks")] private ulong[] _sgDug = [], _sgRedo = [], _sgShellDone = [];
    /// <summary>v0.3.1 (plan 01 3.4): by squad, its men were under fire at the last look.</summary>
    [Save.Made("v0.3.1: made again by the sergeant's looks")] private bool[] _sgPressed = [];
    /// <summary>v0.3.1 (plan 05 M-c): by squad, the Id of the man Squad.Lead points at (so a man raised later in his place isn't the lead) and the Engineers team it was made for.</summary>
    private int[] _sgLeadId = [], _sgLeadTeam = [];
    /// <summary>v0.3.1 (plan 05 M-n): by squad, when it last put a grenade into a bug hole, the man throwing one now (-1 none) and where.</summary>
    private int[] _sgHoleAt = [];
    [Save.Made("v0.3.1: a throw is chosen again")] private int[] _sgHoleBy = []; [Save.Made("v0.3.1: a throw is chosen again")] private float[] _sgHoleX = [], _sgHoleZ = [];
    /// <summary>v0.3.1 (plan 05 L4): by man, the bursts the machine gunner fired from his post since it was given.</summary>
    [Save.Made("v0.3.1: counted again")] private int[] _gunBursts = [];
    private int[] _sgEngage = [], _sgEngageId = [], _sgNext = [], _sgSuppAt = [], _sgLeadGone = [], _sgSmokeAt = [], _sgSmokeBy = [], _sgShareAt = [], _sgQuietAt = [], _sgHurtFor = [], _sgEngageAt = [];

    private BattleData.SergeantData Sg => _d.Sergeant;

    /// <summary>Tables sized once (one thread, from SelfCareTick).</summary>
    private void SergeantSize()
    {
        var n = Infantry; if (_sgNext.Length != n)
        {
            _sgAreaX = new float[n]; _sgAreaZ = new float[n]; Array.Fill(_sgAreaX, float.NaN); Array.Fill(_sgAreaZ, float.NaN); _sgSettleYaw = new float[n]; _sgSuppX = new float[n]; _sgSuppZ = new float[n]; _sgSuppVX = new float[n]; _sgSuppVZ = new float[n];
            _sgEngage = new int[n]; Array.Fill(_sgEngage, -1); _sgEngageId = new int[n]; _sgNext = new int[n]; _sgSettled = new ulong[n]; _sgSuppAt = new int[n]; Array.Fill(_sgSuppAt, -100000); _sgLeadGone = new int[n]; Array.Fill(_sgLeadGone, -1);
            _sgSmokeAt = new int[n]; Array.Fill(_sgSmokeAt, -100000); _sgSmokeBy = new int[n]; Array.Fill(_sgSmokeBy, -1); _sgShareAt = new int[n]; _sgQuietAt = new int[n]; _sgEngageAt = new int[n];
        }
        if (_sgDug.Length != n) { _sgDug = new ulong[n]; _sgRedo = new ulong[n]; _sgShellDone = new ulong[n]; _sgPressed = new bool[n]; _sgShift = new bool[n]; } if (_sgShift.Length != n) _sgShift = new bool[n];
        if (_sgLeadId.Length != n) { _sgLeadId = new int[n]; Array.Fill(_sgLeadId, -1); _sgLeadTeam = new int[n]; Array.Fill(_sgLeadTeam, -1); }
        if (_sgHoleAt.Length != n) { _sgHoleAt = new int[n]; Array.Fill(_sgHoleAt, -100000); } if (_sgHoleBy.Length != n) { _sgHoleBy = new int[n]; Array.Fill(_sgHoleBy, -1); _sgHoleX = new float[n]; _sgHoleZ = new float[n]; }
        if (_gunBursts.Length != FirstBug) _gunBursts = new int[FirstBug];
        if (_sgFlareBy.Length != n) { _sgFlareAt = new int[n]; Array.Fill(_sgFlareAt, -100000); _sgFlareBy = new int[n]; Array.Fill(_sgFlareBy, -1); _sgFlareX = new float[n]; _sgFlareZ = new float[n]; } // v0.3.2 (v032-field): flares
        if (_sgPinnedSince.Length != n) { _sgPinnedSince = new int[n]; Array.Fill(_sgPinnedSince, -1); _sgPinnedSmoke = new int[n]; Array.Fill(_sgPinnedSmoke, -1); } // v0.3.2 (v032-field): smoke when pinned
        var m = FirstBug; if (_sgHurtFor.Length != m) { _sgHurtFor = new int[m]; Array.Fill(_sgHurtFor, int.MinValue); _sgSelf = new float[m]; }
        FireHereSize(n); // v0.3.5 (v035-orders, C10): Fire here (BattleSim.War.FireHere.cs)
    }

    /// <summary>Whether the sergeant runs this squad now (see the file's head). v0.3.1 (plan 05 H5, the owner: "all infantry act the same"): every squad on foot, whoever commands it
    /// (the player, the AI commander, the computer player, the far player): only where it goes is theirs. Any thread.</summary>
    private bool SergeantRuns(Squad q)
    {
        if (_w is null || (uint)q.I >= (uint)_sgNext.Length || q.Trade is not (Trade.Soldiers or Trade.Engineers) || q.Able == 0 || q.Enter >= 0 || q.Truck >= 0) return false;
        if (q.Forced && q.Order is Order.Reinforce or Order.Counter or Order.FallBack) return false; if (q.Spare && q.Used == 0) return false;
        if (_steerI >= 0 && (q.I == _steerGroup || q.Band >= 0 && _steerGroup >= 0 && _squads[_steerGroup].Band == q.Band)) return false;
        return true;
    }
    /// <summary>The squad has come to where it was sent (or was told to stay).</summary>
    private static bool There(Squad q) => q.Order is Order.Hold or Order.Outpost or Order.Reserve;

    /// <summary>The player gave the squad an order (Obey): his plan is cleared and the area is where they were sent. Engage keeps the bug told onto (Attack on a bug).</summary>
    private void SergeantOrder(Squad q, float x, float z, bool engage)
    {
        if ((uint)q.I >= (uint)_sgNext.Length) return; var k = q.I; q.PlanSettled = false; Array.Clear(q.PlanSector); Array.Fill(q.PlanTarget, -1); _sgAreaX[k] = x; _sgAreaZ[k] = z; _sgSettled[k] = 0;
        _sgSuppAt[k] = -100000; _sgSmokeBy[k] = -1; if ((uint)k < (uint)_sgFlareBy.Length) _sgFlareBy[k] = -1; /* v0.3.2 (v032-field) */ if ((uint)k < (uint)_sgHoleBy.Length) _sgHoleBy[k] = -1; /* v0.3.1: a new order forgets a hole throw not yet made */ _sgNext[k] = 0; if (!engage) _sgEngage[k] = -1; KitStop(q);
        for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Job is BodyJob.CoveringLeft or BodyJob.CoveringRight or BodyJob.WatchingRear or BodyJob.TakingFromDead) _b[i].Job = BodyJob.None;
    }

    // ---- the right click on a bug: engage

    /// <summary>The player right-clicked a bug (Attack with What = -10 - its body Id): the squad takes places in reach of it, in cover, inside its area, and the sergeant puts it
    /// first. Already in reach: they stay where they are and turn to it. False: no such bug (a plain attack then). One thread.</summary>
    private bool Engage(Squad q, int what, bool force)
    {
        if ((uint)q.I >= (uint)_sgNext.Length) return false; var t = SlotOf(-10 - what); if (t < FirstBug || t >= _b.Length || !_b[t].Alive || _b[t].Gone) { _sgEngage[q.I] = -1; return false; } // gone: no old bug kept
        _sgEngage[q.I] = t; _sgEngageId[q.I] = _b[t].Id; _sgEngageAt[q.I] = (int)_tick; EngageMove(q, t, force, true); return true;
    }
    /// <summary>How far from a bug the squad takes its places: sergeant.engageAt of its opening range, no further than the rifle reaches.</summary>
    private float EngageReach(Squad q) => MathF.Max(15, MathF.Min(_d.Rifle.Most * 0.9f, _d.Squads.FireFrom * (_d.Steady.Far + (_d.Steady.Near - _d.Steady.Far) * q.Sure) * Math.Clamp(Sg.EngageAt, 0.2f, 1))); // the opening range as without Hold fire: told onto a bug, they stand off as if to shoot
    private void EngageMove(Squad q, int t, bool force, bool first)
    {
        ref var v = ref _b[t]; var r = EngageReach(q); float dx = q.X - v.X, dz = q.Z - v.Z, d = MathF.Sqrt(dx * dx + dz * dz); var face = MathF.Atan2(v.X - q.X, v.Z - q.Z);
        if (d <= r) // in reach: they stay, turn to it and settle where they are
        {
            if (!first) return; Halt(q); q.Face = face; q.Arc = face; Array.Fill(q.PostYaw, float.NaN); _sgAreaX[q.I] = q.X; _sgAreaZ[q.I] = q.Z; q.PlanSettled = false; _sgSettled[q.I] = 0;
            Log(q.I, true, Side.Humans, Choice.OpenFire, Why.Ordered, v.X, v.Z, v.Id); return;
        }
        var to = new Vector2(v.X, v.Z) + new Vector2(dx, dz) / MathF.Max(0.1f, d) * r * 0.9f; var edge = _g.Half - 6; to = Vector2.Clamp(to, new Vector2(-edge), new Vector2(edge));
        _faceAs = Vector2.Normalize(new Vector2(v.X - to.X, v.Z - to.Y) + new Vector2(1e-4f, 0)); try { Send(q, Order.Reinforce, to.X, to.Y); } finally { _faceAs = default; }
        q.Suspended = false; q.Forced = force; q.Face = face; _sgAreaX[q.I] = to.X; _sgAreaZ[q.I] = to.Y; q.PlanSettled = false; _sgSettled[q.I] = 0; Log(q.I, true, Side.Humans, Choice.CounterAttack, Why.Ordered, v.X, v.Z, v.Id);
    }

    // ---- once a tick, one thread (from SelfCareTick)

    /// <summary>The kit (InvTick), squads told onto a bug that moved out of reach follow it, a squad inside the Hive with charges puts them on its heart.</summary>
    private void SergeantTick()
    {
        if (_w is null) return; SergeantSize(); InvTick();
        // v0.3.1 (plan 01 2B point 2): the squads that want to settle do it here, on the one thread, spread over the second, so two squads sent together never take one place.
        for (var k = (int)(_tick % ISimView.TicksPerSecond); k < Infantry; k += ISimView.TicksPerSecond)
        {
            var q = _squads[k]; if (!q.WantsSettle) continue; q.WantsSettle = false;
            if (SergeantRuns(q) && There(q) && !q.Holds && q.QueueN == 0 && !HasFox(q.I) && q.Site < 0) Settle(q);
        }
        if (_tick % ISimView.TicksPerSecond != 13) return; PinnedBreaks(); // v0.3.2 (v032-field): pinned squads that smoked break away (BattleSim.War.Drill.cs)
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (_sgEngage[k] >= 0)
            {
                var t = _sgEngage[k]; if (!_b[t].Alive || _b[t].Gone || _b[t].Id != _sgEngageId[k] || q.Able == 0 || !q.Player) { _sgEngage[k] = -1; continue; }
                if (There(q) && !q.Holds && !float.IsNaN(_sgAreaX[k]) && Vector2.Distance(new(_sgAreaX[k], _sgAreaZ[k]), new(_b[t].X, _b[t].Z)) > EngageReach(q) + Sg.Area * 0.5f && _tick - _sgEngageAt[k] > 5 * ISimView.TicksPerSecond) { _sgEngageAt[k] = (int)_tick; EngageMove(q, t, false, false); }
            }
            if (q.Enter >= 0 && q.Able > 0 && q.Player) HeartCharges(q);
        }
    }

    /// <summary>A squad clearing the Hive with charges: put them on its heart (as a click on it would; Clear.cs throws them once the heart's chamber is seen).</summary>
    private void HeartCharges(Squad q)
    {
        if ((uint)q.I >= (uint)_cHeart.Length || _cHeart[q.I] || SquadCharges(q) < 0 || Find(q.Enter) is not { } s || s.Side != Side.Bugs) return; var rn = RoomsOf(s); var p = rn is null ? null : PlanOf(rn);
        if (p?.F.Heart is null || p.HeartRoom < 0) return; _cHeart[q.I] = true;
    }

    // ---- the sergeant's look (from ThinkSquad, many threads: his own squad only)

    private void Sergeant(Squad q, FxList fx)
    {
        if (!SergeantRuns(q)) return; var k = q.I; if (_tick < _sgNext[k]) return; var s = Sg; var tps = ISimView.TicksPerSecond;
        // Who leads: the man with the chevron. Gone: slow until the next man takes the lead.
        var lead = SquadLead(q);
        if (lead < 0 && q.Trade == Trade.Engineers && (uint)k < (uint)_sgLeadTeam.Length && _sgLeadTeam[k] != q.Team) { for (var i = q.First; i < q.First + q.Count && lead < 0; i++) if (_b[i].Able && !_b[i].Broken && _b[i].Role != Role.Medic) lead = i; if (lead >= 0) SetLead(q, lead); } // M-c: a new Engineers team leads from its first man
        if (lead < 0 && q.Trade == Trade.Soldiers && GroupLed(q)) { _sgLeadGone[k] = -1; _sgNext[k] = (int)_tick + Math.Max(5, (int)((q.Led ? s.Officer : 1) * tps)); Think(q, fx, true); return; } // v0.3.9 (v039-chain): a sergeant of its group leads it too
        if (lead < 0)
        {
            if (_sgLeadGone[k] < 0) _sgLeadGone[k] = (int)_tick; var hand = s.HandOverGreen + (s.HandOverVeteran - s.HandOverGreen) * Math.Clamp(q.Sure, 0, 1); // L5: green squads wait longer for the next man to lead
            if (_tick - _sgLeadGone[k] >= MathF.Max(0, hand) * tps && Promote(q, fx)) _sgLeadGone[k] = -1;
            else { _sgNext[k] = (int)_tick + Math.Max(5, (int)(s.Leaderless * tps)); Think(q, fx, false); return; }
        }
        else _sgLeadGone[k] = -1;
        _sgNext[k] = (int)_tick + Math.Max(5, (int)((q.Led ? s.Officer : 1) * tps)); Think(q, fx, true);
    }

    /// <summary>The next man takes the lead: the first able rifleman (else a gunner's mate), who keeps his rifle; v0.3.1 (plan 05 M-c) else any able man but the medic, who keeps his own
    /// job (an Engineer who leads still builds). v0.3.9 (v039-chain): among soldiers the most senior man but the medic (level, then what he has lived through; a rifleman wins a tie), who only
    /// stands in (Body.Acting); Engineers as before.</summary>
    private bool Promote(Squad q, FxList fx)
    {
        if (q.Trade == Trade.Soldiers)
        {
            var best = -1; for (var i = q.First; i < q.First + q.Count; i++)
            {
                ref var m = ref _b[i]; if (!m.Able || m.Broken || m.Role == Role.Medic) continue; if (best < 0) { best = i; continue; } ref var t = ref _b[best];
                if (m.Level != t.Level ? m.Level > t.Level : m.Xp != t.Xp ? m.Xp > t.Xp : m.Role == Role.Rifleman && t.Role != Role.Rifleman) best = i;
            }
            if (best < 0) return false; ref var a = ref _b[best]; if (a.Role is Role.Rifleman or Role.Assistant) a.Role = Role.Leader; a.Acting = true; SetLead(q, best); fx.Decide(q.I, true, Choice.TakeLead, Why.LeaderDown, a.X, a.Z, a.Id); return true;
        }
        for (var pass = 0; pass < 3; pass++) for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if (!b.Able || b.Broken || pass < 2 && b.Role != (pass == 0 ? Role.Rifleman : Role.Assistant) || pass == 2 && b.Role == Role.Medic) continue;
            if (pass < 2) b.Role = Role.Leader; SetLead(q, i); fx.Decide(q.I, true, Choice.TakeLead, Why.LeaderDown, b.X, b.Z, b.Id); return true;
        }
        return false;
    }
    private void SetLead(Squad q, int i) { q.Lead = i; if ((uint)q.I < (uint)_sgLeadId.Length) { _sgLeadId[q.I] = _b[i].Id; _sgLeadTeam[q.I] = q.Team; } }

    private void Think(Squad q, FxList fx, bool led)
    {
        var k = q.I; var s = Sg; var fight = q.SeenN > 0 || q.Heard > 0 || q.Near + q.Inside > 0; if (q.Near + q.Inside > 0 || q.SeenN > 0 && q.SeenAt[0] < s.Quiet) _sgQuietAt[k] = (int)_tick;
        Faces(q, fight); Targets(q); Suppress(q);
        if (led && There(q) && !q.Holds && q.QueueN == 0 && !HasFox(q.I) && q.Site < 0) { Restless(q); q.WantsSettle = true; } // v0.3.1 (plan 01 2B): settled on the one thread (SergeantTick)
        if (There(q) && !q.Holds) Hurt(q);
        Smoke(q); PinnedSmoke(q); Flare(q); if (There(q) && !q.Holds) Holes(q); // v0.3.2 (v032-field): smoke when pinned, flares at night (BattleSim.War.Flares.cs, BattleSim.War.Drill.cs)
        if (led && There(q) && !fight && _tick - _sgQuietAt[k] >= s.QuietFor * ISimView.TicksPerSecond) { Loot(q); if (_tick - _sgShareAt[k] >= s.ShareEvery * ISimView.TicksPerSecond) { _sgShareAt[k] = (int)_tick; Even(q); } }
    }

    // ---- sides to watch

    /// <summary>The way a man looks: the squad's arc, turned to his side (front, left, right, rear) when the sergeant gave him one.</summary>
    private float SectorArc(Squad q, int slot) => (uint)slot < (uint)q.PlanSector.Length ? q.PlanSector[slot] switch { 1 => q.Arc + MathF.PI / 2, 2 => q.Arc - MathF.PI / 2, 3 => q.Arc + MathF.PI, _ => q.Arc } : q.Arc;

    /// <summary>Bugs seen on more than one side: men shared between the sides by the danger from each; once a fight has started sergeant.rearWatch men always face back.
    /// Each man takes the side nearest where he stands.</summary>
    private void Faces(Squad q, bool fight)
    {
        Span<float> w = stackalloc float[4]; Span<int> want = stackalloc int[4];
        for (var n = 0; n < q.SeenN; n++) { ref var t = ref _s[q.Seen[n]]; if (!t.Alive) continue; float dx = t.X - q.X, dz = t.Z - q.Z; var side = SideOf(Angle(q.Arc, MathF.Atan2(dx, dz))); w[side] += 1 / (q.SeenAt[n] + 5); }
        var able = 0; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && !_b[i].Broken) able++; if (able == 0) return;
        var total = w[0] + w[1] + w[2] + w[3]; if (total <= 0) { want[0] = able; want[1] = want[2] = want[3] = 0; } else { var left = able; for (var d = 1; d < 4; d++) { want[d] = w[d] > 0 ? Math.Max(1, (int)MathF.Round(able * w[d] / total)) : 0; left -= want[d]; } want[0] = Math.Max(0, left); }
        if (fight && able > 2 && want[3] < Math.Max(0, Sg.RearWatch)) { var need = Math.Max(0, Sg.RearWatch) - want[3]; want[3] += need; want[0] = Math.Max(0, want[0] - need); }
        var sum = want[0] + want[1] + want[2] + want[3]; while (sum > able) { var big = 0; for (var d = 1; d < 4; d++) if (want[d] > want[big]) big = d; want[big]--; sum--; }
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; var slot = i - q.First; if (!b.Able || b.Broken) { q.PlanSector[slot] = 0; continue; }
            var mine = b.Role is Role.Gunner or Role.Marksman or Role.Launcher ? 0 : SideOf(Angle(q.Arc, MathF.Atan2(b.X - q.X, b.Z - q.Z))); // the heavy weapons face the front
            if (want[mine] <= 0) { var best = -1; for (var d = 0; d < 4; d++) if (want[d] > 0 && (best < 0 || Gap(d, mine) < Gap(best, mine))) best = d; mine = best < 0 ? 0 : best; }
            if (want[mine] > 0) want[mine]--; q.PlanSector[slot] = (byte)mine;
            var job = mine switch { 1 => BodyJob.CoveringLeft, 2 => BodyJob.CoveringRight, 3 => BodyJob.WatchingRear, _ => BodyJob.None };
            if (b.Job is BodyJob.None or BodyJob.CoveringLeft or BodyJob.CoveringRight or BodyJob.WatchingRear or BodyJob.Fighting or BodyJob.Idle) b.Job = job;
        }
        static int Gap(int a, int b) => a == b ? 0 : a + b == 3 ? 2 : 1; // front and rear are opposite, so are left and right
    }
    /// <summary>The side of a bearing off the arc: 0 front, 1 left, 2 right, 3 rear.</summary>
    private static int SideOf(float off) { var a = MathF.Abs(off); return a <= MathF.PI / 4 ? 0 : a >= MathF.PI * 3 / 4 ? 3 : off > 0 ? 1 : 2; }

    // ---- targets

    /// <summary>The bugs the squad sees, by danger (near, closing, Psybugs first, the bug the player told them onto before all); then at most sergeant.perTarget men a small bug
    /// (twice that a Shield or Tunnel bug), the marksman on the Psybug, the machine gun on the thickest crowd. PlanTarget holds the bug's place in the list (-1 none).</summary>
    private void Targets(Squad q)
    {
        var n = Math.Min(q.SeenN, 64); Span<int> who = stackalloc int[64]; Span<float> danger = stackalloc float[64]; Span<byte> took = stackalloc byte[64]; var m = 0; var told = (uint)q.I < (uint)_sgEngage.Length ? _sgEngage[q.I] : -1;
        for (var j = 0; j < n; j++)
        {
            var t = q.Seen[j]; ref var s = ref _s[t]; if (!s.Alive) continue; float dx = s.X - q.X, dz = s.Z - q.Z, d = MathF.Max(1, q.SeenAt[j]); var closing = -(s.VX * dx + s.VZ * dz) / d;
            var score = d - closing * 4 - (s.Kind == BeadleKind ? MathF.Max(0, Sg.PsybugRifle) : s.Kind is Shoveller or BierKind || s.Kind == VergerKind /* v0.3.3 (v033-hill) */ ? 10 : 0) + (s.Kind == ChrismKind ? _d.Squads.PickChrism : 0) - (t == told ? 1000 : 0); /* v0.3.1 (plan 05 M-i, Q10): only the marksman picks out the Psybug; 06 A.10: the Medbug a little first */ var at = m++; while (at > 0 && danger[at - 1] > score) { danger[at] = danger[at - 1]; who[at] = who[at - 1]; at--; } danger[at] = score; who[at] = t;
        }
        for (var i = 0; i < q.Count; i++) q.PlanTarget[i] = -1; if (m == 0) return; took[..m].Clear();
        var per = Math.Max(1, Sg.PerTarget); var men = 0; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && !_b[i].Broken) men++;
        var full = m * per < men; // more men than places: the cap is lifted, the nearest first
        // The marksman on the Psybug (else the most dangerous beyond 40 m), the machine gun on the thickest crowd.
        var beadle = -1; for (var j = 0; j < m; j++) if (_s[who[j]].Kind == BeadleKind) { beadle = j; break; }
        var crowd = 0; var most = -1; for (var j = 0; j < Math.Min(m, 16); j++) { var c = CountNear(_s[who[j]].X, _s[who[j]].Z, 6, Side.Bugs); if (c > most) { most = c; crowd = j; } }
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if (!b.Able || b.Broken || b.Role == Role.Launcher) continue; var slot = i - q.First;
            if (b.Role == Role.Marksman) { var j = beadle; if (j < 0) for (var f = 0; f < m && j < 0; f++) if (_s[who[f]].Kind == ChrismKind) j = f; /* 06 A.10: then a Medbug */ if (j < 0) { j = 0; for (var f = 0; f < m; f++) if (danger[f] > 40) { j = f; break; } } q.PlanTarget[slot] = who[j]; took[j]++; continue; }
            if (b.Role == Role.Gunner) { q.PlanTarget[slot] = who[crowd]; took[crowd]++; continue; }
        }
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; var slot = i - q.First; if (!b.Able || b.Broken || b.Role is Role.Launcher or Role.Marksman or Role.Gunner) continue;
            var pick = -1; for (var j = 0; j < m; j++) { var cap = (who[j] == told ? Math.Max(per, men / 2) : per) * (_s[who[j]].Kind is Shoveller or BierKind || _s[who[j]].Kind == VergerKind /* v0.3.3 (v033-hill) */ ? 2 : 1); if (took[j] < cap || full) { if (pick < 0 || full && took[j] < took[pick]) pick = j; if (!full) break; } }
            if (pick < 0) continue; q.PlanTarget[slot] = who[pick]; took[pick]++;
        }
        // v0.3.1 (plan 05 M-g step 3): while a man is pulled out, one rifleman takes the bug nearest him.
        var hurt = -1; for (var i = q.First; i < q.First + q.Count && hurt < 0; i++) if (_task[i].Duty == Duty.Help && (uint)_task[i].Other < (uint)_b.Length) hurt = _task[i].Other; if (hurt < 0) return;
        var near = -1; var nd = float.MaxValue; for (var j = 0; j < m; j++) { ref var t = ref _s[who[j]]; var d = (t.X - _b[hurt].X) * (t.X - _b[hurt].X) + (t.Z - _b[hurt].Z) * (t.Z - _b[hurt].Z); if (d < nd) { nd = d; near = who[j]; } } if (near < 0) return;
        for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Broken || b.Role is not (Role.Rifleman or Role.Leader) || _task[i].Duty == Duty.Help) continue; q.PlanTarget[i - q.First] = near; return; }
    }

    /// <summary>His given target pulls his own choice (Look) this hard (metres of score).</summary>
    private const float Given = 60;

    // ---- suppressing

    /// <summary>Where the squad's crowd was last seen, and where it was going; with nothing seen for a moment, the machine gun and sergeant.suppressMen riflemen keep firing there
    /// for sergeant.suppressFor seconds. Never under Hold fire.</summary>
    private void Suppress(Squad q)
    {
        var k = q.I; if (q.SeenN > 0)
        {
            float x = 0, z = 0, vx = 0, vz = 0; var n = 0; for (var j = 0; j < q.SeenN; j++) { ref var t = ref _s[q.Seen[j]]; if (!t.Alive) continue; x += t.X; z += t.Z; vx += t.VX; vz += t.VZ; n++; }
            if (n >= 3) { _sgSuppX[k] = x / n; _sgSuppZ[k] = z / n; _sgSuppVX[k] = vx / n; _sgSuppVZ[k] = vz / n; _sgSuppAt[k] = (int)_tick; } FireHereLook(q); return; // v0.3.5 (v035-orders, C10): Fire here goes on past bugs seen far off (BattleSim.War.FireHere.cs)
        }
        if (FireHereLook(q)) return; // v0.3.5 (v035-orders, C10): Fire here: at the spot the player gave (BattleSim.War.FireHere.cs)
        if (HoldsFire(q) || !Suppressing(q)) return; var men = Math.Max(0, Sg.SuppressMen); var bounding = q.Toward == 1 && q.Order is Order.Reinforce or Order.Counter && !q.Forced;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if (!b.Able || b.Broken) continue; var slot = i - q.First; if (b.Role == Role.Gunner) q.PlanTarget[slot] = Suppressed; else if (men > 0 && b.Role is Role.Rifleman or Role.Leader) { q.PlanTarget[slot] = Suppressed; men--; }
            else if (bounding && _task[i].Duty == Duty.Hold && TeamOf(q, slot) != q.Turn && b.Role is not (Role.Medic or Role.Launcher or Role.Engineer)) q.PlanTarget[slot] = Suppressed; // H8 step 5: the halted team covers the rush
        }
    }
    /// <summary>A PlanTarget that means: fire where the crowd went out of sight.</summary>
    private const int Suppressed = -2;
    private bool Suppressing(Squad q) => FireHereOn(q) /* v0.3.5 (v035-orders, C10) */ || (uint)q.I < (uint)_sgSuppAt.Length && q.SeenN == 0 && _tick - _sgSuppAt[q.I] > 10 && (_tick - _sgSuppAt[q.I] < Sg.SuppressFor * ISimView.TicksPerSecond || HeardInSmoke(q));
    /// <summary>v0.3.1 (plan 05 M-j): the crowd went into smoke and is still heard: keep firing where it was, up to sergeant.suppressHeard seconds, while cartridges are above squads.lowAmmo.</summary>
    private bool HeardInSmoke(Squad q) => q.Heard > 0 && _tick - _sgSuppAt[q.I] < Sg.SuppressHeard * ISimView.TicksPerSecond && q.Ammo > _d.Squads.LowAmmo && _cloudN > 0 && Smoked(q.X, q.Z, _sgSuppX[q.I], _sgSuppZ[q.I]);
    /// <summary>Where suppressing fire goes now: the last seen place, carried on the way it was going (no further than 25 m).</summary>
    private Vector2 SuppressAt(Squad q) { if (FireHereOn(q)) return FireHereSpot(q); /* v0.3.5 (v035-orders, C10) */ var k = q.I; var t = (_tick - _sgSuppAt[k]) * Dt; var go = new Vector2(_sgSuppVX[k], _sgSuppVZ[k]) * t; if (go.Length() > 25) go = go / go.Length() * 25; return new Vector2(_sgSuppX[k], _sgSuppZ[k]) + go; }

    // ---- settling into cover

    /// <summary>Once they are there: each man's place moved to the best cover within sergeant.settle of it (v0.3.1, plan 05 H5: sergeant.settleAide for a squad the AI commander or the
    /// computer player placed, so it stays on their line), facing the danger, inside the area, no two men of any squad in one place (plan 01: the post grid; a dug trench counts most,
    /// snapped to its even places). sergeant.settleEach men a second, front rank first. Again when the danger swings more than sergeant.reSettle degrees, when bugs are first seen or
    /// the men come under fire in poor cover (<see cref="Restless"/>); a man whose post stopped being cover, or is where the bugs keep hitting, again at once. One thread (SergeantTick).</summary>
    private void Settle(Squad q)
    {
        var k = q.I; var s = Sg; var face = q.Arc; var ax = float.IsNaN(_sgAreaX[k]) ? q.X : _sgAreaX[k]; var az = float.IsNaN(_sgAreaZ[k]) ? q.Z : _sgAreaZ[k]; var area = MathF.Max(5, s.Area);
        if (q.PlanSettled)
        {
            if (MathF.Abs(Angle(_sgSettleYaw[k], face)) * 180 / MathF.PI > s.ReSettle) { q.PlanSettled = false; _sgSettled[k] = 0; }
            else
            {
                // v0.3.1 (plan 01 G, 05 M-k): only the men whose place went bad.
                var redo = (uint)k < (uint)_sgRedo.Length ? _sgRedo[k] : 0; if (redo == 0) return; _sgRedo[k] = 0;
                for (var m = 0; m < Math.Min(q.Count, 64); m++) if ((redo >> m & 1) != 0 && _b[q.First + m].Able && !_b[q.First + m].Broken && !IsAlone(q.First + m)) SettleMan(q, m, face, ax, az, area, true);
                return;
            }
        }
        if (_sgSettled[k] == 0) _sgSettleYaw[k] = face; if ((uint)k < (uint)_sgRedo.Length) _sgRedo[k] = 0;
        var dir = new Vector2(MathF.Sin(face), MathF.Cos(face)); var left = Math.Max(1, s.SettleEach);
        // Front rank first: the next men by how far forward their places stand.
        while (left > 0)
        {
            var best = -1; var bf = float.MinValue; for (var m = 0; m < Math.Min(q.Count, 64); m++) { var i = q.First + m; if ((_sgSettled[k] >> m & 1) != 0 || !_b[i].Able || _b[i].Broken || IsAlone(i)) continue; var f = Vector2.Dot(new Vector2(q.PostX[m] - ax, q.PostZ[m] - az), dir); if (f > bf) { bf = f; best = m; } }
            if (best < 0) { q.PlanSettled = true; _sgSettleYaw[k] = face; _sgSettled[k] = 0; return; }
            SettleMan(q, best, face, ax, az, area, false); _sgSettled[k] |= 1UL << best; left--;
        }
    }
    /// <summary>One man's place into the best cover near it. A man who already has a dry trench place keeps it (unless again is set: it went bad); a dug spot is snapped to its line's
    /// even places, and kept only if that place is free (plan 01 2C); a spot where the bugs keep hitting scores less (05 M-k).</summary>
    private void SettleMan(Squad q, int m, float face, float ax, float az, float area, bool again)
    {
        var i = q.First + m; var post = new Vector2(q.PostX[m], q.PostZ[m]); if (!float.IsFinite(post.X) || !float.IsFinite(post.Y)) return;
        var postDug = IsDug(post.X, post.Y) && !IsFlooded(post.X, post.Y); if (postDug && !again) return; // v0.3.1 (plan 01 3.2): his trench place stays his; nobody walks along the trench
        var dir = new Vector2(MathF.Sin(face), MathF.Cos(face)); var sides = SidesWatched(q); var here = SidesScore(post, dir, sides) - (ShelledSpot(q, post) ? 1 : 0); /* L8: the worst of the sides his squad watches */ if (again && postDug) here = float.MinValue / 2; var best = post; var bs = here + 0.3f; var edge = _g.Half - 5;
        var far = MathF.Max(1, q.Aide != 0 ? MathF.Min(Sg.Settle, MathF.Max(0, Sg.SettleAide)) : Sg.Settle); if (q.Aide != 0 && Sg.SettleAide <= 0) return; // the commander's men: no further than settleAide from where he put them
        var gun = _b[i].Role == Role.Gunner; var slant = Sg.GunSlant * MathF.PI / 180; var shift = gun && again && (uint)q.I < (uint)_sgShift.Length && _sgShift[q.I]; if (shift) { _sgShift[q.I] = false; here = float.MinValue / 2; bs = here; } var across = new Vector2(dir.Y, -dir.X);
        if (gun && !shift && !(again && postDug)) { here = MathF.Max(here, GunScore(post, dir, slant)); bs = here + 0.3f; } // L4: the gun scores its fire across the front
        for (var ring = 1; ring <= 5; ring++)
        {
            var r = far * ring / 5; var many = Math.Clamp((int)(r * 1.4f), 6, 20);
            for (var n = 0; n < many; n++)
            {
                var a = n * MathF.Tau / many + ring * 0.41f; var p = post + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r; if (MathF.Abs(p.X) > edge || MathF.Abs(p.Y) > edge || (p.X - ax) * (p.X - ax) + (p.Y - az) * (p.Y - az) > area * area) continue;
                if (_g.Stuck(p.X, p.Y) || _g.Lip(p.X, p.Y) || IsDug(p.X, p.Y) && IsFlooded(p.X, p.Y) || InDanger(p.X, p.Y) || InGas(p.X, p.Y) || Taken(q, i, p)) continue;
                if (shift && MathF.Abs(MathF.Abs(Vector2.Dot(p - post, across)) - MathF.Max(1, Sg.GunShift)) > 2) continue; // L4: his next post lies gunShift along the front
                var score = (gun ? GunScore(p, dir, slant) : SidesScore(p, dir, sides)) - 0.05f * r - (ShelledSpot(q, p) ? 1 : 0); if (score > bs) { bs = score; best = p; }
            }
        }
        if (best == post) return;
        if (IsDug(best.X, best.Y)) { if (!TrenchSnap(best, -1, i, out var at, out _, out _)) return; best = at; } // plan 01 2C: the even place of that line, free in the grid; else he keeps his old post
        q.PostX[m] = best.X; q.PostZ[m] = best.Y; var node = _g.NodeOn(best.X, best.Y); q.PostNode[m] = node == Footing.Nowhere ? -1 : node; q.PostYaw[m] = float.NaN; PostsFresh(q);
        if ((uint)i < (uint)_careKind.Length) _careKind[i] = CareNone; // his own cover spot was for the old place
        if (_task[i].Duty == Duty.Hold) { _task[i].X = best.X; _task[i].Z = best.Y; _task[i].Node = q.PostNode[m]; }
    }

    /// <summary>Plan 05 L8: the sides the sergeant has men watching (bits: 0 front, 1 left, 2 right, 3 rear); the front always.</summary>
    private static int SidesWatched(Squad q) { var m = 1; for (var s = 0; s < q.PlanSector.Length; s++) m |= 1 << Math.Min(3, (int)q.PlanSector[s]); return m; }
    /// <summary>Plan 05 L8: cover scored against every side watched: the least of them, so a place good only to the front loses to one good all round when bugs are on the flank.</summary>
    private float SidesScore(Vector2 p, Vector2 front, int sides)
    {
        var best = Score(p.X, p.Y, front); if (sides == 1) return best;
        if ((sides & 2) != 0) best = MathF.Min(best, Score(p.X, p.Y, new Vector2(-front.Y, front.X))); if ((sides & 4) != 0) best = MathF.Min(best, Score(p.X, p.Y, new Vector2(front.Y, -front.X))); if ((sides & 8) != 0) best = MathF.Min(best, Score(p.X, p.Y, -front));
        return best;
    }

    /// <summary>Plan 05 L4: a machine gun's post scored for fire across the front: the better of the cover facing sergeant.gunSlant either side of the front.</summary>
    private float GunScore(Vector2 p, Vector2 dir, float slant)
    {
        if (slant <= 0) return Score(p.X, p.Y, dir); float c = MathF.Cos(slant), s = MathF.Sin(slant); var l = new Vector2(dir.X * c - dir.Y * s, dir.X * s + dir.Y * c); var r = new Vector2(dir.X * c + dir.Y * s, -dir.X * s + dir.Y * c);
        return MathF.Max(Score(p.X, p.Y, l), Score(p.X, p.Y, r));
    }
    [Save.Made("v0.3.1: made again by the sergeant's looks")] private bool[] _sgShift = [];

    /// <summary>v0.3.1 (plan 01 G and 3.4, 05 M-k), the sergeant's look (his own squad only): men whose post was a dry trench place that is now filled in or flooded, or whose post is where
    /// the bugs keep hitting, are settled again once; the whole squad settles again when it first sees bugs, or its men first come under fire while its cover is poor.</summary>
    private void Restless(Squad q)
    {
        var k = q.I; if ((uint)k >= (uint)_sgDug.Length) return; var dug = 0UL; var redo = 0UL; var shell = _sgShellDone[k]; var pressed = false; float cover = 0; var men = 0; var dir = new Vector2(MathF.Sin(q.Arc), MathF.Cos(q.Arc));
        for (var m = 0; m < Math.Min(q.Count, 64); m++)
        {
            ref var b = ref _b[q.First + m]; if (!b.Able || b.Broken) continue; var x = q.PostX[m]; var z = q.PostZ[m]; if (!float.IsFinite(x) || !float.IsFinite(z)) continue; var bit = 1UL << m;
            if (IsDug(x, z) && !IsFlooded(x, z)) dug |= bit; else if ((_sgDug[k] & bit) != 0) redo |= bit; // G: it was a dry trench place, now it isn't
            if (ShelledSpot(q, new Vector2(x, z))) { if ((shell & bit) == 0) { redo |= bit; shell |= bit; } } else shell &= ~bit; // M-k: once
            if (b.Press > (_d.SelfCare?.Crouch ?? 0.2f)) pressed = true; cover += Math.Clamp(Score(x, z, dir) / 1.1f, 0, 1); men++;
        }
        // L4: a machine gunner who has fired sergeant.gunBursts bursts from one post while under fire moves to another, sergeant.gunShift metres along the front.
        for (var m = 0; m < Math.Min(q.Count, 64); m++) { var i = q.First + m; ref var b = ref _b[i]; if (b.Role != Role.Gunner || !b.Able || b.Broken || (uint)i >= (uint)_gunBursts.Length || Sg.GunBursts <= 0 || _gunBursts[i] < Sg.GunBursts || b.Press <= (_d.SelfCare?.Crouch ?? 0.2f) || q.Holds) continue; _gunBursts[i] = 0; redo |= 1UL << m; _sgShift[k] = true; }
        _sgDug[k] = dug; _sgShellDone[k] = shell; _sgRedo[k] |= redo; var seen = q.SeenN > 0; var poor = men > 0 && cover / men < _d.Commands.LowCover;
        if (q.PlanSettled && (seen && !q.HadSeen || pressed && !_sgPressed[k] && poor)) { q.PlanSettled = false; _sgSettled[k] = 0; } // 3.4: one look now, then the usual timers
        q.HadSeen = seen; _sgPressed[k] = pressed;
    }

    // ---- v0.3.1 (plan 05 M-n, the owner's Q11): bug holes inside the area

    /// <summary>A bug hole our side knows of, open, inside the squad's area, with no bug seen in it: once in sergeant.holeEvery seconds the nearest man with a grenade within sergeant.holeReach
    /// puts one in (he throws it in his own tick, Kit.cs). Engineers set a charge on it as on a burrow.</summary>
    private void Holes(Squad q)
    {
        var k = q.I; if ((uint)k >= (uint)_sgHoleAt.Length || (uint)k >= (uint)_sgHoleBy.Length) return;
        if (_sgHoleBy[k] >= 0) // a throw chosen and not yet made: kept while its man can still make it, at most sergeant.holeEvery; else forgotten, so the squad chooses again
        {
            var m = _sgHoleBy[k]; var fit = m >= q.First && m < q.First + q.Count && _b[m].Able && !_b[m].Broken && _b[m].Grenades > 0;
            if (fit && _tick - _sgHoleAt[k] < Sg.HoleEvery * ISimView.TicksPerSecond) return; _sgHoleBy[k] = -1;
        }
        if (_tick - _sgHoleAt[k] < Sg.HoleEvery * ISimView.TicksPerSecond || q.Near + q.Inside > 0) return;
        var ax = float.IsNaN(_sgAreaX[k]) ? q.X : _sgAreaX[k]; var az = float.IsNaN(_sgAreaZ[k]) ? q.Z : _sgAreaZ[k]; var area = MathF.Max(5, Sg.Area); var reach = MathF.Max(0, Sg.HoleReach); if (reach <= 0) return;
        foreach (var s in _w!.Buildings)
        {
            if (!KnownBugWork(s) || KindOf(s).Does != Purpose.BugHole || !IsOpenHole(s) || (s.X - ax) * (s.X - ax) + (s.Z - az) * (s.Z - az) > area * area) continue; var busy = false;
            for (var n = 0; n < q.SeenN && !busy; n++) { ref var t = ref _s[q.Seen[n]]; busy = t.Alive && (t.X - s.X) * (t.X - s.X) + (t.Z - s.Z) * (t.Z - s.Z) < 16; } if (busy) continue;
            var best = -1; var bd = MathF.Min(reach, _d.Grenade.Reach) * MathF.Min(reach, _d.Grenade.Reach);
            for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Broken || b.Grenades <= 0 || b.Role is Role.Medic or Role.Gunner || IsAlone(i)) continue; var d = (b.X - s.X) * (b.X - s.X) + (b.Z - s.Z) * (b.Z - s.Z); if (d < bd && d > 16) { bd = d; best = i; } }
            if (best < 0) continue; _sgHoleBy[k] = best; _sgHoleX[k] = s.X; _sgHoleZ[k] = s.Z; _sgHoleAt[k] = (int)_tick; return;
        }
    }

    // ---- the hurt to the rear rank

    /// <summary>A man below sergeant.hurt of his health changes places with the man furthest back, once an order.</summary>
    private void Hurt(Squad q)
    {
        var dir = new Vector2(MathF.Sin(q.Arc), MathF.Cos(q.Arc)); var limit = Math.Clamp(Sg.Hurt, 0, 1);
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if (!b.Able || b.Broken || b.Hp >= b.Full * limit || (uint)i >= (uint)_sgHurtFor.Length || _sgHurtFor[i] == q.Since || IsAlone(i) || _task[i].Duty != Duty.Hold) continue; _sgHurtFor[i] = q.Since;
            var m = i - q.First; var mine = Vector2.Dot(new Vector2(q.PostX[m] - q.X, q.PostZ[m] - q.Z), dir); var back = -1; var bf = mine - 2;
            for (var o = q.First; o < q.First + q.Count; o++) { ref var c = ref _b[o]; if (o == i || !c.Able || c.Broken || c.Hp < c.Full * limit || IsAlone(o) || _task[o].Duty != Duty.Hold) continue; var f = Vector2.Dot(new Vector2(q.PostX[o - q.First] - q.X, q.PostZ[o - q.First] - q.Z), dir); if (f < bf) { bf = f; back = o; } }
            if (back < 0) continue; var n = back - q.First;
            (q.PostX[m], q.PostX[n]) = (q.PostX[n], q.PostX[m]); (q.PostZ[m], q.PostZ[n]) = (q.PostZ[n], q.PostZ[m]); (q.PostNode[m], q.PostNode[n]) = (q.PostNode[n], q.PostNode[m]); (q.PostYaw[m], q.PostYaw[n]) = (q.PostYaw[n], q.PostYaw[m]);
            foreach (var w in (ReadOnlySpan<int>)[i, back]) { if ((uint)w < (uint)_careKind.Length) _careKind[w] = CareNone; var wm = w - q.First; _task[w].X = q.PostX[wm]; _task[w].Z = q.PostZ[wm]; _task[w].Node = q.PostNode[wm]; }
        }
    }

    // ---- smoke when crossing open ground under fire

    /// <summary>On the move with bugs shooting or near and men in the open: one man with a smoke tin throws it between the squad and the bugs, once in sergeant.smokeEvery seconds.</summary>
    private void Smoke(Squad q)
    {
        var k = q.I; _sgSmokeBy[k] = -1; if (_itSmoke <= 0 || q.Order is not (Order.Reinforce or Order.Counter) || q.Near + q.Crowd == 0 || HoldsFire(q) || q.SeenN == 0 || _tick - _sgSmokeAt[k] < Sg.SmokeEvery * ISimView.TicksPerSecond) return;
        var open = 0; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && OutOfCover(_b[i])) open++; if (open * 2 < q.Able) return;
        for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Broken || b.Grenade > 0 || Count(i, _itSmoke) <= 0) continue; _sgSmokeBy[k] = i; _sgSmokeAt[k] = (int)_tick; return; }
    }

    // ---- quiet: take from our dead, even out cartridges

    /// <summary>Quiet for sergeant.quietFor seconds: one man at a time goes to the nearest dead man of ours within sergeant.scavenge who carries small things the men can use
    /// (cartridges that fit, grenades, smoke tins, med kits, rockets or charges for those who use them), and takes them. Never a medic; never a weapon.</summary>
    private void Loot(Squad q)
    {
        if (_invState.Length == 0 || !ReferenceEquals(_d.Items, _itemsOf)) return; for (var i = q.First; i < q.First + q.Count; i++) if (_kgStage.Length > i && _kgStage[i] != 0) return; // one at a time
        var reach = MathF.Max(0, Sg.Scavenge); var dead = -1; var bd = reach * reach; var r2 = bd;
        for (var j = 0; j < _invState.Length; j++)
        {
            if (_invState[j] != InvDead || !Kitted(j) || _b[j].Gone || _b[j].Act != Act.Dead || _b[j].Carrier >= 0) continue; float dx = _b[j].X - q.X, dz = _b[j].Z - q.Z, d = dx * dx + dz * dz; if (d > r2 || d >= bd) continue;
            if (Useful(q, j)) { bd = d; dead = j; }
        }
        if (dead < 0) return; var go = -1; var gd = float.MaxValue;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if (!b.Able || b.Broken || b.Riding || b.Within >= 0 || b.Role is Role.Medic or Role.Leader || i == q.Fetcher || b.Carries >= 0 || b.Load != 0 || _task[i].Duty != Duty.Hold || IsAlone(i) || !Kitted(i)) continue;
            if (!UsefulTo(i, dead)) continue; var d = (b.X - _b[dead].X) * (b.X - _b[dead].X) + (b.Z - _b[dead].Z) * (b.Z - _b[dead].Z); if (d < gd) { gd = d; go = i; }
        }
        if (go < 0) return; _kgOther[go] = KitPlace.Body(_b[dead].Id); _kgItem[go] = 0; _kgCount[go] = -1; _kgStage[go] = 1; _kgTime[go] = 0; _b[go].Job = BodyJob.TakingFromDead;
    }
    private bool Useful(Squad q, int dead) { for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && Kitted(i) && UsefulTo(i, dead)) return true; return false; }
    private bool UsefulTo(int i, int dead)
    {
        ref readonly var b = ref _b[i]; var ammo = AmmoItemOf(b); var mi = MoundItemOf(b);
        return ammo > 0 && Count(dead, ammo) > 0 && RoomFor(i, ammo) > 0 || _itGrenade > 0 && Count(dead, _itGrenade) > 0 && RoomFor(i, _itGrenade) > 0 || _itMed > 0 && Count(dead, _itMed) > 0 && RoomFor(i, _itMed) > 0
            || _itSmoke > 0 && Count(dead, _itSmoke) > 0 && RoomFor(i, _itSmoke) > 0 || _itFlare > 0 && b.Role == Role.Leader && Count(dead, _itFlare) > 0 && RoomFor(i, _itFlare) > 0 /* v0.3.2 (v032-field) */ || mi > 0 && Count(dead, mi) > 0 && RoomFor(i, mi) > 0;
    }

    /// <summary>A man with no cartridges left gets some from the mate of his weapon who has the most (half of the difference), in his own squad.</summary>
    private void Even(Squad q)
    {
        if (!ReferenceEquals(_d.Items, _itemsOf) || _invId.Length == 0) return;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if (!b.Able || !Kitted(i) || b.Mags > 0 || b.Riding) continue; var ammo = AmmoItemOf(b); if (ammo <= 0) continue; var rich = -1; var most = 2;
            for (var o = q.First; o < q.First + q.Count; o++) { if (o == i || !_b[o].Able || !Kitted(o) || AmmoItemOf(_b[o]) != ammo || _b[o].Riding) continue; if (_b[o].Mags > most) { most = _b[o].Mags; rich = o; } }
            if (rich < 0) continue; Fold(rich); Fold(i); var give = Math.Min(Count(rich, ammo) / 2, RoomFor(i, ammo)); if (give <= 0) continue; var got = TakeFrom(rich, ammo, give); var put = AddTo(i, ammo, got); if (put < got) AddTo(rich, ammo, got - put); Restow(rich); Restow(i);
        }
    }

    // ---- what the men do with it (Men.cs; many threads: each man writes only himself and deeds)

    /// <summary>With bugs near, a man low on his magazine tops up only in his turn (a third of the places each half second) and while fewer than sergeant.reloadShare of the able
    /// men are reloading. An empty one always reloads (Men.cs).</summary>
    private bool MyTurnToReload(int i, Squad q)
    {
        if (!SergeantRuns(q)) return false; var share = Math.Clamp(Sg.ReloadShare, 0.01f, 1); var turns = Math.Max(1, (int)MathF.Ceiling(1 / share)); if ((_tick / 10 + _b[i].Slot) % turns != 0) return false;
        var now = 0; for (var o = q.First; o < q.First + q.Count; o++) if (_b[o].Able && _b[o].Reload > 0) now++; return now < Math.Max(1, (int)(q.Able * share));
    }

    /// <summary>He is one the sergeant told to fire where the crowd went out of sight, and it is still the time for it.</summary>
    private bool SuppressesNow(int i, Squad q) => (uint)_b[i].Slot < (uint)q.PlanTarget.Length && q.PlanTarget[_b[i].Slot] == Suppressed && SergeantRuns(q) && Suppressing(q) && !HoldsFire(q) && QuietOf(i) != 1;

    /// <summary>Bolts at the ground where the crowd went: aimed a little above it, wide, held while one of ours is on the line. Uses his cartridges as any shot does.</summary>
    private void SuppressFire(int i, ref Body b, BattleData.Weapon w, Squad q, FxList fx)
    {
        var at = SuppressAt(q); float dx = at.X - b.X, dz = at.Y - b.Z, d = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)); var to = MathF.Atan2(dx, dz); b.AimYaw = b.Yaw = Turn(b.Yaw, to, 6 * Dt); b.Alert = 1;
        if (d > w.Most) { Do(ref b, Act.Aim); return; } if (b.InTrench && !b.Up) { b.Up = true; b.Cool = MathF.Max(b.Cool, 0.3f); }
        if (b.Cool > 0 || MathF.Abs(Angle(b.Yaw, to)) > 0.1f) { if (b.Act != Act.Fire || b.ActTime > 0.35f) Do(ref b, Act.Aim); return; }
        var y = _g.Walk(b.X, b.Z) + (b.InTrench ? TrenchMuzzle : 1.0f); var ty = _g.Walk(at.X, at.Y) + 0.6f; var spread = w.Spread * 0.001f / b.Skill * (1 + 1.3f * b.Press) * 1.6f; var yaw0 = to; var pitch0 = MathF.Atan2(ty - y, d);
        if (FriendInWay(i, b.X, y, b.Z, yaw0, pitch0, d, w)) { b.Cool = 0.5f; return; }
        var yaw = yaw0 + Bell(ref b.Dice) * spread; var pitch = pitch0 + Bell(ref b.Dice) * spread * 0.8f; var dir = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        var speed = BoltSpeed(w); var most = _g.Strike(b.X, y, b.Z, dir, w.Most * 1.4f); var far = most; var hit = Meets(i, b.X, y, b.Z, dir, most, ref far, -1, speed: speed); hit = InsideShot(i, -1, hit);
        if (hit >= 0 && _s[hit].Side == Side.Humans) { b.Cool = 0.5f; return; }
        b.Act = Act.Fire; b.ActTime = 0; Rounds(i, ref b, w, b.Dice.Unit(), fx, b.X, b.Z, y, dir, most, far, hit, false, false);
        b.Cool = (w.Burst == 1 ? (1 / MathF.Max(0.1f, w.Shots) + w.Pause) * b.Dice.Range(1.2f, 1.8f) : 2.5f / MathF.Max(1, w.Shots)) * (HeardInSmoke(q) ? 2 : 1); // M-j: into smoke, short bursts only
    }

    /// <summary>A man down, bleeding, with a med kit and no bug within selfCare.rescueSafe: he binds himself (people.treat seconds), and the kit is used up.</summary>
    private bool SelfBandage(int i, ref Body b, FxList fx)
    {
        if ((uint)i >= (uint)_sgSelf.Length || b.Stable || b.Carrier >= 0 || b.Killer != 0 || b.Asleep || _itMed <= 0 || Count(i, _itMed) <= 0) return false;
        if (CountNear(b.X, b.Z, _d.SelfCare?.RescueSafe ?? 15, Side.Bugs) > 0) { _sgSelf[i] = 0; return false; }
        Do(ref b, Act.Wounded); _sgSelf[i] += Dt; if (_sgSelf[i] < _d.People.Treat) return true; _sgSelf[i] = 0; TakeFrom(i, _itMed, 1); Restow(i); fx.Add(FxKind.Heal, i, i); return true;
    }
}
