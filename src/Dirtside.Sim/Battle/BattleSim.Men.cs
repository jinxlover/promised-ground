using System.Numerics;

namespace Dirtside.Sim.Battle;

// One person: what he does with what his squad asks and what he sees.
public sealed partial class BattleSim
{
    private static float Bell(ref Dice d) => (d.Unit() + d.Unit() + d.Unit() - 1.5f) * 2;
    private BattleData.Weapon WeaponOf(in Body b) => WeaponFor(b.Role);
    /// <summary>Every job has its weapon: the machine gunner his gun, kit (plan K) the flamer, the short gun and the marksman's rifle, everybody else the rifle.</summary>
    private BattleData.Weapon WeaponFor(Role role) => role switch { Role.Gunner => _d.Gun, Role.Flamer => _d.Flamer, Role.Shortgun => _d.Shortgun, Role.Marksman => _d.Marksman, _ => _d.Rifle };

    private void Man(int i, ref Body b, FxList fx)
    {
        var p = _d.People; var q = _squads[b.Group]; ref var t = ref _task[i]; if (b.Job is BodyJob.Runner && t.Duty != Duty.Fetch || b.Job is BodyJob.PullingBack or BodyJob.Rescuing or BodyJob.Treating or BodyJob.CarryingStretcher && t.Duty != Duty.Help || b.Job == BodyJob.LayingStrip && t.Duty != Duty.Build /* v0310-strip */ || b.Job == BodyJob.Flanking && (b.Broken || q.FlankUntil == 0) /* v039-temper */ || b.Job == BodyJob.Reloading && b.Reload <= 0) b.Job = BodyJob.None; /* v0.1.2 (sergeant W5): the hover's words follow what he does */ b.Press = MathF.Max(0, b.Press - p.PressFade * Dt * ((uint)i < (uint)_fadeFast.Length && _fadeFast[i] != 0 ? 1 + MathF.Max(0, p.LedFade) : 1)); /* v0.3.1 (plan 05 M-h): his leader near, or a mate firing close by, frees the pinned sooner */ b.Hurt = MathF.Max(0, b.Hurt - Dt); b.Grenade -= Dt; b.Wait -= Dt;
        if (i == _steerI && b.Able) { if (_steerMode == SteerMode.Man && !b.Riding && b.Within < 0) { Steered(i, ref b, q, fx); return; } if (_steerMode == SteerMode.Nest && b.Within < 0) { NestSteered(i, ref b); return; } if (_steerMode is not (SteerMode.Man or SteerMode.Pit or SteerMode.Nest)) { Driven(i, ref b); return; } } // driven by hand (BattleSim.Steer.cs); v0.3.2 (v032-guns, G06): a pit's layer goes on with his crew work, a nest's gunner is posed in Garrisoned or on the lip (War/BattleSim.War.HandGuns.cs)
        if (b.Riding) { if (b.Where == WhereIs.Aircraft) { FliesAlong(ref b); return; } /* v0.3.10 (v0310-craft): no Carrier to look up */ if (b.Role == Role.Gunner && q.Trade is Trade.Armed or Trade.Tank or Trade.Thatch /* v0.3.4 (v034-thatch): the Thatch's back gun */) Mans(i, ref b, q, fx); else if (BenchShooter(i, b, q)) BenchFire(i, ref b, q, fx); else if (q.Trade == Trade.GunTank && _w is not null) GunTankCrew(ref b); /* v0.1.6 (crews) */ else RidesAlong(ref b); return; } // the Ox's gunner works its rail gun (BattleSim.War.Tank.cs); v0.1.2 (armour W4): the men by the transport's flap shoot
        if (b.Where == WhereIs.Aircraft) OffCraft(ref b); /* v0.3.10 (v0310-craft): off an aircraft by any way */ if (LandsFromRope(b) && b.Able) { Move(i, ref b, 0, 0, false); b.Job = BodyJob.Roping; return; } /* v0310-lift */ if (b.Where == 4) { b.Where = 0; b.Within = -1; } /* off a truck by any way (BattleSim.War.Garrison.cs keeps Where 4 only while he rides) */
        if (b.Within >= 0 && InBuilding(b) && q.Enter == b.Within && _w is not null) { Garrisoned(i, ref b, q, fx); return; } // inside a bunker: at his port (BattleSim.War.Garrison.cs)
        if (b.Down) { if (_w is null) Wounded(i, ref b, q, fx); else Lies(i, ref b, q, fx); return; } if (_w is not null && (b.Marks != 0 || b.Leg != 0 || b.Crawl != 0)) OnHisFeet(ref b); // v0.3.9 (v039-medics, War/BattleSim.War.Rescue.cs)
        b.Think -= Dt; var think = b.Think <= 0; if (think) { b.Think = 0.2f + 0.1f * b.Dice.Unit(); b.Threat = Closest(b.X, b.Z, 5, Side.Bugs, true); Feel(ref b, q, p); }
        if (b.Threat >= 0 && !_s[b.Threat].Alive) b.Threat = -1;
        if (!b.Broken && b.Nerve < p.Broken) { b.Broken = true; b.Target = -1; var rear = RallyOf(q); /* v0.3.1 (plan 05 H3): a gun crewman breaks too; M-f: they run to cover */ fx.Decide(i, false, Choice.Run, Why.Afraid, rear.X, rear.Y); }
        if (b.Broken)
        {
            if (b.Carries >= 0) fx.Add(FxKind.Put, i); if (b.Threat < 0 && think && Closest(b.X, b.Z, 28, Side.Bugs, true) < 0) b.Nerve += 1.6f; if (b.Nerve > p.Mend && !CrewBroken(q)) { b.Broken = false; fx.Decide(i, false, Choice.Rally, Why.Calm, b.X, b.Z); } /* v0.3.1 (plan 05 H3): a crew that broke as one is steadied together, when it is quiet */
            b.Up = false; b.Reload = MathF.Max(b.Reload, 0); if (b.Threat >= 0 && Distance(ref b, b.Threat) < 2.2f) { Close(i, ref b, fx); return; }
            var back = RallyOf(q); if (!GoTo(i, ref b, back.X + b.Slot % 4 * 2, back.Y + b.Slot * 1.5f, -1, _d.Kinds[b.Kind].Run * b.Pace, 4)) Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run); else Do(ref b, Act.TakeCover); return;
        }
        if (_w is not null && Base(i, ref b, q, ref t, think, fx)) return; // v0.3.1 (plan 05 2.1): out of the blast, down under fire, fighting back: every man on foot, before his job (BattleSim.FootBase.cs)
        if (_w is not null) { var points = false; Signalling(i, ref b, q, ref points); if (points) return; } // v0.3.2 (contract; v032-orbit): he points out a call from orbit (BattleSim.V032.cs)
        if (_w is not null) { var hauls = false; Hauls(i, ref b, q, ref hauls); if (hauls) return; } // v0.3.3 (contract; v033-pit): he hauls a mate out of a Lych's pit (BattleSim.V033.cs)
        if (b.Role is Role.Hand or Role.Driver) { Hand(i, ref b, q, fx); return; } // not ">= Hand": kit roles come after Driver
        if (_w is not null && Carrier(i, ref b, fx)) return; // v0.1.2 (crates W2): one of a team carrying an ammo crate (War/BattleSim.War.Crates.cs)
        var forced = q.Forced && q.Order is Order.Reinforce or Order.Counter or Order.FallBack; // a double right-click: nothing stops them until they arrive (Build 5; broken men still run, above)
        if (forced && t.Duty == Duty.Hold && !IsAlone(i)) { t.X = q.PostX[b.Slot]; t.Z = q.PostZ[b.Slot]; t.Node = q.PostNode[b.Slot]; t.Duty = Duty.Fast; t.Way = q.Way; } // the squad's own thinking hasn't reached him yet this order: he goes at once
        if (b.Role == Role.Medic && _w is not null && !forced && MedicDuty(i, ref b, q)) return; // medics: gassed sleepers and the badly wounded to the hospital (BattleSim.War.Medics.cs)
        if ((b.Kit != 0 || Kitted(i)) && _w is not null && KitDeeds(i, ref b, q, think, fx)) return; // kit: a smoke tin as they fall back, a charge on a burrow (BattleSim.War.Kit.cs)
        if (_w is not null && !forced && Signals(i, ref b, q)) { b.Cool -= Dt; return; } // v0.3.9 (v039-signs): the sergeant passes the order on
        b.Cool -= Dt; if (b.Act == Act.Throw && b.ActTime < 0.8f) { Move(i, ref b, 0, 0, false); return; }
        if (b.Threat >= 0 && Distance(ref b, b.Threat) < 2.4f) { if (b.Carries >= 0) fx.Add(FxKind.Put, i); Close(i, ref b, fx); return; }
        if (_w is not null && KitWalk(i, ref b, fx)) return; // v0.1.2 (sergeant W5): handing a thing over, or taking from our dead (War/BattleSim.War.Inventory.cs)
        if (b.Port >= 0 && b.Within < 0 && q.Enter >= 0 && _w is not null) { if (i == q.Fetcher && b.Load == 0 && CanFetch(q)) FetchWar(i, ref b, q, fx); else Approach(i, ref b, b.Load != 0); return; } // told into a bunker: to its door; its runner out for a crate first, his place kept (BattleSim.War.Garrison.cs)
        if (q.Truck >= 0 && Boards(i, ref b, q)) return; if (_w is not null && (TripWalks(i, ref b, q, ref t) || _stripRed != 0 && LeavesPlate(i, ref b, q, ref t))) return; /* v0310-lift: he is being fetched; or he stands on an airstrip whose lamps are red */ if (t.Duty == Duty.Help && Helps(i, ref b, ref t, fx)) return; if (t.Duty == Duty.Fetch) { b.Job = BodyJob.Runner; if (_w is null) Fetch(i, ref b, q, fx); else FetchWar(i, ref b, q, fx); return; } if (t.Duty == Duty.Build && Building(i, ref b, q, ref t, fx)) return;
        if (b.Role == Role.Crew) { Served(i, ref b, q, fx); return; }
        if (_w is not null && q.ManPost >= 0) { var took = false; ManWork(i, ref b, q, fx, ref took); if (took) return; } // v0.3.9 (contract; v039-posts): he works the Gun nest's gun
        if (think) Look(i, ref b, q, fx);
        if (_aside[i] != 0) { StepAside(i, ref b); return; } // a launcher clearing his back-blast (BattleSim.Rockets.cs)
        var cared = CareSpot(i, ref b, q, t, think, out var tx, out var tz, out var duck); var tn = cared ? -1 : t.Node; // Build 5 self-care (BattleSim.SelfCare.cs): his own spot for now, never the squad's order
        float dx = tx - b.X, dz = tz - b.Z, away = MathF.Sqrt(dx * dx + dz * dz); // Somebody else stands on his spot: the nearest free one is as good.
        var there = !cared && (tn >= 0 ? b.InTrench : !b.InTrench && !(_w is not null && _g.DugIn(tx, tz))) && AtRoomEdge(i, in b, tx, tz) /* v0.1.7 review: the room's edge counts only on his post's own footing (a trench post on the floor, an open post in the open), never for a self-care spot */ || (tn >= 0 ? b.InTrench && (b.Node == tn || away < (b.Act is Act.Walk or Act.Run && b.Held < 1.5f ? 1.3f : 3)) : !b.InTrench && (away < 0.8f || away < 1.4f && !(_w is not null && _g.DugIn(tx, tz)))); /* cover track: a post in a war's dug trench is reached only on its floor (0.87 m wide each side), not on the lip */ var has = b.Target >= 0 && _s[b.Target].Alive && b.Rounds > 0;
        // Going: a run in his turn doesn't stop for shooting; a walk forward does. v0.3.1 (plan 05 H8 step 6): he first takes cover within squads.boundCover.
        if (_w is not null && !forced && !cared && t.Duty == Duty.Go && has && Distance(ref b, b.Target) < 45 && GoCover(i, ref b, q, in t, think, out var gx, out var gz)) { tx = gx; tz = gz; tn = -1; dx = tx - b.X; dz = tz - b.Z; away = MathF.Sqrt(dx * dx + dz * dz); cared = away > 0.8f; }
        var hold = there || !forced && !cared && (t.Duty == Duty.Hold && away < 60 && (has || b.Reload > 0) || t.Duty == Duty.Go && has && Distance(ref b, b.Target) < 45); // forced: no stopping to shoot; out of danger first
        if (!hold)
        {
            b.Up = false; var low = b.Press > p.Pinned && !b.InTrench && !forced; /* forced: they run, never crawl */ var style = MoveStyle(i, ref b, q, forced, cared); if (style is 1 or 2) low = false; /* v0.1.2 (entrench W2): the squad's stance, else upright at a run (BattleSim.Hooks.Entrench.cs) */ var run = _d.Kinds[b.Kind].Run * b.Pace * (b.Hp < 60 ? 0.75f : 1) * (low ? 0.3f : 1); var fast = style != 0 || t.Duty is Duty.Fast or Duty.Back || q.Near > 0 || away > 25 || forced || cared; GoTo(i, ref b, tx, tz, tn, fast ? run : _d.Kinds[b.Kind].Walk * b.Pace, 0.7f);
            if (b.Reload > 0) { b.Reload -= Dt * 0.5f; if (b.Reload <= 0) Loaded(ref b); } Do(ref b, b.Climb > 0 ? Act.Emerge : low || style == 2 ? Act.Crawl : style == 1 ? Act.Walk : fast ? Act.Run : Act.Walk); return;
        }
        Move(i, ref b, 0, 0, false); if (b.Climb > 0) b.Climb -= Dt;
        if (duck) { b.Up = false; b.Burst = 0; if (OutOfCover(b)) { b.Pose = BodyPose.Prone; b.PoseAt = -1; } /* v0.3.9 (v039-motions): in a shell's splinter ring in the open he goes down flat; he picks his pose again when it is over */ Do(ref b, Act.TakeCover); return; } // in a trench with a blast coming: heads down (self-care)
        var open = OutOfCover(b); if (open && there && b.PoseAt != q.Since && q.Order is not (Order.Reinforce or Order.Counter or Order.FallBack)) PickPose(ref b, q); else if (_w is not null && open && !forced && t.Duty == Duty.Hold && q.Order is Order.Reinforce or Order.Counter && b.PoseAt != q.TeamsAt) HaltPose(ref b, q); /* v0.3.1 (plan 05 H8 step 3): the halted half never stands */ if (open && !forced) LowerPose(ref b, q); // item 2: one kept pose out of cover (BattleSim.Pose.cs)
        if (b.Role == Role.Launcher && b.Mounds > 0 && b.Wait > _d.Launcher.Reload - RocketNumbers.ReloadShown && !(b.Act == Act.Fire && b.ActTime < 0.4f)) { b.Up = false; Do(ref b, Act.Reload); return; } // the tube's reload, shown
        if (b.Reload > 0) { b.Up = false; Do(ref b, Act.Reload); b.Job = BodyJob.Reloading; b.Reload -= Dt * (b.Press > p.Pinned ? 0.5f : 1); if (b.Reload <= 0) Loaded(ref b); return; }
        var w = WeaponOf(b); if (b.Mags > 0 && (b.Rounds == 0 || b.Rounds < w.Magazine * 0.4f && (q.Near == 0 && !has || q.Near > 0 && MyTurnToReload(i, q)))) { /* v0.1.2 (sergeant W5): with bugs near, a man low tops up only while few of his mates reload */ b.Reload = w.Reload * b.Dice.Range(0.85f, 1.25f) / b.Skill * (Step(b.Level)?.Reload ?? 1); fx.Decide(i, false, Choice.Reload, b.Rounds == 0 ? Why.Empty : Why.Quiet, b.X, b.Z); return; }
        if (!forced && b.Press > p.Pinned * (0.8f + 0.3f * b.Skill)) { /* forced: nobody goes to ground until the squad is there */ if (_w is not null && open && Crawls(i, ref b, q, in t, think)) return; /* v0.3.1 (plan 05 H8 step 7): pinned in the open, he crawls to cover near by */ if (b.Act != Act.TakeCover) fx.Decide(i, false, Choice.TakeCover, Why.Pinned, b.X, b.Z); b.Up = false; b.Burst = 0; Do(ref b, Act.TakeCover); return; }
        if (!has && _w is not null && b.Rounds > 0 && SuppressesNow(i, q) && b.Role != Role.Flamer) { SuppressFire(i, ref b, w, q, fx); return; } // v0.1.2 (sergeant W5): where the crowd went out of sight
        b.Alert = has ? b.Dice.Range(1.2f, 2.4f) : b.Alert - Dt; if (has) { if (b.InTrench && !b.Up) { b.Up = true; b.Cool = MathF.Max(b.Cool, 0.3f); } if (b.Role == Role.Flamer) Flames(i, ref b, w, fx); else if (_w is not null && FromCover(i, ref b, w, fx)) { } /* v0.3.9 (v039-signs): ducked, rising, blind, or leaning */ else Shooting(i, ref b, w, q, fx); return; } // the flamer: BattleSim.Flame.cs
        // Nothing to shoot at: one in three watches, the rest keep their heads down while there is danger.
        // He stays at his sights a moment after a target is gone.
        if (b.Alert > 0) { b.Burst = 0; if (b.Act != Act.Fire || b.ActTime > 0.35f) Do(ref b, Act.Aim); return; } if (b.Leg == 1 && BindsLeg(i, ref b, q)) return; // v0.3.9 (v039-medics)
        b.Burst = 0; if (open) KeptPose(ref b, q); else { b.Up = b.Slot % 3 == 0 || q.Near == 0 && q.Crowd == 0 && b.Slot % 2 == 0; Do(ref b, q.Near + q.Crowd + q.Heard > 0 ? b.Up ? Act.Aim : Act.TakeCover : Act.Idle); } /* in cover the cover decides */ b.Yaw = Turn(b.Yaw, Glance(i, b, q, _w is not null && q.SeenN == 0 && !float.IsNaN(PostYawOf(i, q, b.Slot)) ? PostYawOf(i, q, b.Slot) : _w is not null ? SectorArc(q, b.Slot) : q.Arc), 2 * Dt); /* v0.1.2 (sergeant W5): his side to watch */ /* v0.1.1: a man told alone looks his own way */ b.AimYaw = b.Yaw;
    }

    private void Feel(ref Body b, Squad q, BattleData.PeopleData p)
    {
        const float dt = 0.25f; var full = p.Nerve + (b.Skill - 1) * 30 + (q.Ammo < 0.15f ? -15 : 0) + (Step(b.Level)?.Nerve ?? 0) + Heart(b); /* veterans: steadier (war.json veterancy); v0.3.9 (v039-temper): his temper and rank */ var chief = _w is null ? q.Leader : q.Chief; var leader = chief >= 0 && _s[chief].Alive && !_s[chief].Down && MathF.Abs(_s[chief].X - b.X) + MathF.Abs(_s[chief].Z - b.Z) < 22; /* v0.3.9 (v039-chain): in a war his sergeant, his group's, or a stand-in, who steadies them less (StepChain) */ var hand = _w is not null && (uint)q.I < (uint)_chActs.Length && _chActs[q.I] ? Math.Clamp(_d.Chain.ActingSteady, 0, 1) : 1; var steadied = leader ? 1 - 0.3f * hand : 1;
        if (b.Threat >= 0) b.Nerve -= p.Near * dt * (CountNear(b.X, b.Z, 5, Side.Bugs) is var n ? MathF.Min(4, 0.5f + n * 0.5f) : 1) * (2 - b.Skill) * steadied * Fears(b);
        else if (b.Nerve < full) b.Nerve += (p.NerveBack * (q.Near == 0 ? 1 : 0.4f) + (leader ? p.LeaderBack * hand : 0)) * dt;
        if (_w is null || b.Side != Side.Humans) return;
        // v0.3.1 (plan 05 M-h): a big wave in range drains him too (more of them than of us, the more the worse, less with his leader); friends close by steady him; covering fire frees the pinned.
        if (q.Crowd > q.Able && q.Able > 0) b.Nerve -= MathF.Max(0, p.CrowdFear) * MathF.Min(3, (q.Crowd - q.Able) / (float)q.Able) * dt * steadied * Fears(b);
        var mates = 0; var firing = false; for (var o = q.First; o < q.First + q.Count; o++) { if (o == b.Slot + q.First) continue; ref var m = ref _b[o]; if (!m.Able || m.Broken) continue; var d2 = (m.X - b.X) * (m.X - b.X) + (m.Z - b.Z) * (m.Z - b.Z); if (d2 < 36) mates++; if (d2 < 225 && m.Act == Act.Fire) firing = true; }
        if (b.Threat < 0 && b.Nerve < full) b.Nerve += MathF.Max(0, p.FriendsBack) * MathF.Min(3, mates) * dt;
        var me = q.First + b.Slot; if ((uint)me < (uint)_fadeFast.Length) _fadeFast[me] = (byte)(leader || firing ? 1 : 0);
    }

    private float Distance(ref Body b, int other) { ref var s = ref _s[other]; float dx = s.X - b.X, dz = s.Z - b.Z; return MathF.Sqrt(dx * dx + dz * dz) - _d.Kinds[s.Kind].Radius; }
    private void Loaded(ref Body b) { b.Reload = 0; b.Mags--; b.Rounds = WeaponOf(b).Magazine; b.Burst = 0; }

    /// <summary>An enemy at arm's length: a round if there is one, else the blade.</summary>
    private void Close(int i, ref Body b, FxList fx)
    {
        ref var s = ref _s[b.Threat]; var to = MathF.Atan2(s.X - b.X, s.Z - b.Z); b.Yaw = Turn(b.Yaw, to, 9 * Dt); b.AimYaw = b.Yaw; float dx = b.X - s.X, dz = b.Z - s.Z, d = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dz * dz)); var step = b.InTrench ? 0 : 0.9f; Move(i, ref b, dx / d * step, dz / d * step, false); b.Up = b.InTrench && !s.InTrench; b.Climb = 0;
        if (MathF.Abs(Angle(b.Yaw, to)) > 0.5f || b.Cool > 0) { if (b.Act != Act.Strike || b.ActTime > 0.6f) Do(ref b, Act.Aim); return; }
        if (b.Rounds > 0) { var w = WeaponOf(b); b.Reload = 0; b.AimAt = 0.5f; Shot(i, ref b, b.Threat, w, 0, fx); b.Cool = b.Role == Role.Gunner ? 0.1f : 0.45f; b.Act = Act.Fire; b.ActTime = 0; return; }
        ref var f = ref fx.Add(FxKind.Strike, i, b.Threat); f.P = _d.Bayonet.Damage * b.Skill; f.Q = _d.Bayonet.Reach; f.At = 0.5f; b.Cool = _d.Bayonet.Pause * b.Dice.Range(0.8f, 1.3f); b.Act = Act.Strike; b.ActTime = 0; if (_tick - b.LastDeed > 200) { b.LastDeed = _tick; fx.Decide(i, false, Choice.Bayonet, Why.Empty, s.X, s.Z, b.Threat); }
    }

    /// <summary>Chooses what to shoot at, from what the squad sees and he has a clear line to. Also grenades and the launcher.</summary>
    private void Look(int i, ref Body b, Squad q, FxList fx)
    {
        if (b.Target >= 0 && !_s[b.Target].Alive) b.Target = -1; if (q.SeenN == 0 || b.Reload > 0) { if (q.SeenN == 0) { b.Target = -1; if (_w is not null) AimsAtWall(i, ref b, q, WeaponOf(b), fx); } return; } // build: with no bug in sight an attack fires at walls
        var gun = b.Role == Role.Gunner; var marks = b.Role == Role.Marksman; var eye = EyeOf(b); int one = -1, two = -1, three = -1; float s1 = 1e9f, s2 = 1e9f, s3 = 1e9f; var w = WeaponOf(b); var open = q.Near > 0 || _tick - q.Opened < 100; var from = _w is null ? _d.Squads.FireFrom : OpensFrom(q); if (QuietOf(i) is var quiet && quiet != 0 && !(quiet == 1 && _w is not null && Provoked(q)) /* v0.3.9 (v039-orders): he answers with his squad */) from = quiet == 1 ? MathF.Min(from, _d.Intent.QuietRange) : MathF.Max(from, _d.Squads.FireFrom); // v0.1.1: his own hold fire (12 m: as a squad holding fire)
        var arc = _w is not null ? SectorArc(q, b.Slot) : q.Arc; var given = _w is not null && (uint)b.Slot < (uint)q.PlanTarget.Length ? q.PlanTarget[b.Slot] : -1; // v0.1.2 (sergeant W5): his side and his given target
        for (var n = 0; n < q.SeenN; n++)
        {
            var t = q.Seen[n]; ref var s = ref _s[t]; if (!s.Alive) continue; float dx = s.X - b.X, dz = s.Z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); var up = s.Aloft && s.Kind == MournerKind; if (up) { if (b.Role == Role.Flamer) continue; var hh = MathF.Max(0, s.Foot - _g.Walk(s.X, s.Z)); d = MathF.Sqrt(d * d + hh * hh); } /* v0.3.3 (v033-bomber): a flyer is as far as it is high; no flamer reaches it */ if (d > w.Most || d > from * (gun ? 1.35f : marks ? 2 : 1) * (open ? 1.25f : 1)) continue;
            var off = MathF.Abs(Angle(arc, MathF.Atan2(dx, dz))); var score = d + (off > _d.Squads.Arc && d > 25 ? gun ? 70 : 30 : 0) + (Dice.Mix((ulong)i * 31 + (ulong)t) & 31) * (d > 30 ? 1 : 0.2f);
            if (s.Kind == BeadleKind) score -= marks ? 400 : _w is null ? 35 : MathF.Max(0, Sg.PsybugRifle); /* v0.3.1 (plan 05 M-i, Q10): in a war only the marksman picks out the Psybug */ else if (s.Kind == ChrismKind) score += marks ? _d.Squads.PickChrismMarksman : _d.Squads.PickChrism; /* 06 A.10: the Medbug next */ else if (up) score += marks ? _d.Squads.PickMournerMarksman : gun ? _d.Squads.PickMournerGun : _d.Squads.PickMourner; /* v0.3.3 (v033-bomber): machine gunners take flyers first */
            else if (_w is not null && (uint)(t - FirstBug) < (uint)_hullAt.Length && _tick - _hullAt[t - FirstBug] < 10) score -= MathF.Max(0, _d.Escort.HullPull); /* 05 M-q: a bug at one of our vehicles' hull first */ else if (s.Kind is PorterKind or MasonKind) score += 70; /* v0.1.2 bugart: the Builder bug kept its place in the men's choice when it got its own body */ else if (_w is null && s.Kind is Shoveller or BierKind) { var side = MathF.Abs(Angle(s.Yaw, MathF.Atan2(-dx, -dz))); score += side < 0.9f ? gun ? 15 : 45 : -10; } /* the first battle keeps its own choice; a war reckons every plate (Hurts) */
            if (marks && _w is not null && s.Kind == SnufferKind && q.Near == 0) score -= MathF.Max(0, Sn.MarksmanPull); // v0.3.10 (v0310-rocket-bug): the marksman's first, unless bugs are upon them
            if (b.Role != Role.Flamer && _w is not null) { var hurt = Hurts(w, t, dx, dz, d); score += hurt <= 0.02f ? NoHurt : (1 - hurt) * 40; } /* v0.1.3 (orders, playtest #9): a bug his rounds can hurt from where he stands first; one whose plate turns them only when there is nothing else */ if (t == b.Target) score -= 14; if (t == given) score -= Given; if (gun && s.Kind == Hurrier) score -= 6;
            if (score < s1) { s3 = s2; three = two; s2 = s1; two = one; s1 = score; one = t; } else if (score < s2) { s3 = s2; three = two; s2 = score; two = t; } else if (score < s3) { s3 = score; three = t; }
        }
        var before = b.Target; b.Target = -1; b.LeanSide = 0; for (var k = 0; k < 3 && b.Target < 0; k++) { var t = k == 0 ? one : k == 1 ? two : three; if (t >= 0 && Sights(ref b, eye, t)) b.Target = t; }
        if (_w is not null && b.Target < 0) LeansOut(ref b, eye, one); // v0.3.9 (v039-signs): round the corner
        if (_w is not null && b.Target < 0) AimsAtWall(i, ref b, q, w, fx);
        if (b.Target >= 0 && b.Target != before && _tick - b.LastDeed > 60) { b.LastDeed = _tick; ref var s = ref _s[b.Target]; fx.Decide(i, false, Choice.Fire, s.Kind == BeadleKind ? Why.Leader : s.Kind is Shoveller or BierKind || s.Kind == VergerKind /* v0.3.3 (v033-hill) */ ? Why.OpenSide : gun ? Why.InMyArc : Why.Nearest, s.X, s.Z, b.Target); }
        if (b.Role == Role.Launcher && b.Mounds > 0 && b.Wait <= 0 && b.Press < 0.5f) Launcher(i, ref b, q, eye, fx);
        if (b.Grenades > 0 && b.Grenade <= 0 && q.Near > 0 && !HoldsFire(q) && (QuietOf(i) != 1 || _w is not null && Provoked(q))) Grenades(i, ref b, q, fx); // v0.1.2 (sergeant W5): into a crowd of sergeant.grenadeCrowd with none of ours near, never under Hold fire (was a 35% dice)
    }

    /// <summary>v0.1.3 (orders, #9): what a man's rounds would put through a bug's plate from here, 0 (they glance off) to 1, as a round's hit reckons it (Fight.cs RoundHit) for its
    /// body, without the slant and the part it strikes. Any thread, reads only.</summary>
    private float Hurts(BattleData.Weapon w, int t, float dx, float dz, float d)
    {
        ref var s = ref _s[t]; var k = _d.Kinds[s.Kind]; var turned = MathF.Abs(Angle(s.Yaw, MathF.Atan2(-dx, -dz))); var face = turned < 0.9f ? k.Front : turned < 2.2f ? k.BySide : k.Rear;
        var shell = _b[t].Shell; var armour = face * ((uint)shell < (uint)_d.Shells.Length ? _d.Shells[shell].Armour : 1); var pen = w.Pen * (1 - 0.3f * MathF.Min(d, w.Most) / MathF.Max(1, w.Most));
        return Math.Clamp(0.5f + (pen - armour) * 0.8f, 0, 1);
    }
    /// <summary>What a bug no round of his can hurt adds to its place in his choice: further than any range, so it is shot only when nothing else is there.</summary>
    private const float NoHurt = 400;

    /// <summary>v0.1.4 (note 8): how far over the lip a man standing on a trench's floor has his eyes (steer.json eye less war.json digIn.depth): where he looks and fires from.</summary>
    private float TrenchEye => _d.Steer.Eye - _field.TrenchDepth; // deeper than his eyes (the settings allow it): under the lip, and he sees and fires at nothing, as drawn
    /// <summary>v0.1.4 (note 8): his muzzle, just under his eye, over the lip.</summary>
    private float TrenchMuzzle => TrenchEye - 0.02f;
    private float EyeOf(in Body b) => _g.Walk(b.X, b.Z) + (b.InTrench ? TrenchEye : b.Riding ? _d.Steady.Eye : 1.05f); // riding: only the gunner of a gun truck looks, from up on it

    private bool Sights(ref Body b, float eye, int t)
    {
        ref var s = ref _s[t]; float dx = s.X - b.X, dz = s.Z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (_cloudN > 0 && Smoked(b.X, b.Z, s.X, s.Z)) return false; if (s.InTrench) { if (b.InTrench) { b.AimAt = 0.5f; return _g.PathLength(b.Node, s.Node) < 8.5f; } return d < 7; }
        var mid = (s.Foot + s.Head) * 0.5f; if (_g.Clear(b.X, eye, b.Z, s.X, mid, s.Z)) { b.AimAt = 0.5f; return true; } if (_g.Clear(b.X, eye, b.Z, s.X, s.Head - 0.15f, s.Z)) { b.AimAt = 0.85f; return true; } return false;
    }

    private void Shooting(int i, ref Body b, BattleData.Weapon w, Squad q, FxList fx) => ShootFrom(i, ref b, w, fx, b.X, b.Z, float.NaN);
    /// <summary>Shooting from X, Z (a bunker's port: Y the height of the slit; NaN: where he stands, as always).</summary>
    private void ShootFrom(int i, ref Body b, BattleData.Weapon w, FxList fx, float ox, float oz, float oy)
    {
        if ((b.PartsLost & 1) != 0 && b.Side == Side.Humans && b.Role is not Role.Driver) { Do(ref b, Act.Idle); return; } // v0.3.1 (contract; v031-melee, plan 07 B.3): a snapped weapon can't fire
        ref var s = ref _s[b.Target]; var to = MathF.Atan2(s.X - ox, s.Z - oz); b.AimYaw = b.Yaw = Turn(b.Yaw, to, 6 * Dt); if (b.Cool > 0 || MathF.Abs(Angle(b.Yaw, to)) > 0.08f) { if (b.Act != Act.Fire || b.ActTime > 0.35f) Do(ref b, Act.Aim); return; }
        if (b.Burst <= 0) { b.Burst = w.Burst == 1 ? 1 : b.Dice.Below(w.Burst) + w.Burst / 2 + 1; b.Fire = 1; b.Act = Act.Fire; b.ActTime = 0; if (b.Role == Role.Gunner && (uint)i < (uint)_gunBursts.Length) _gunBursts[i]++; /* v0.3.1 (plan 05 L4): his bursts from this post */ } else b.Fire += w.Shots * Dt;
        while (b.Fire >= 1 && b.Burst > 0 && b.Rounds > 0) { b.Fire -= 1; b.Burst--; if (!Shot(i, ref b, b.Target, w, b.Dice.Unit(), fx, ox, oz, oy)) { b.Burst = 0; b.Target = -1; b.Cool = 0.3f; return; } }
        if (b.Burst <= 0) { float dx = s.X - ox, dz = s.Z - oz; b.Cool = Takes(b) * (w.Burst == 1 ? (1 / w.Shots + w.Pause) * b.Dice.Range(0.7f, 1.5f) / b.Skill * (dx * dx + dz * dz < 900 ? 0.7f : 1.2f) : w.Pause * b.Dice.Range(0.6f, 1.6f)); }
    }

    /// <summary>One bolt (or the short gun's fan of them): aimed ahead of a mover by the bolt's flight, thrown off by fear, distance and skill, stopped by earth, and through a soft body
    /// into the next. False: one of ours is on the line (v0.1.2, the owner: soldiers never shoot through each other), so he holds his fire.</summary>
    private bool Shot(int i, ref Body b, int target, BattleData.Weapon w, float at, FxList fx) => Shot(i, ref b, target, w, at, fx, b.X, b.Z, float.NaN);
    /// <summary>One bolt from X, Z (a bunker's port: Y the height of the slit, and the flash at the wall; NaN: from where he stands).</summary>
    private bool Shot(int i, ref Body b, int target, BattleData.Weapon w, float at, FxList fx, float ox, float oz, float oy)
    {
        var port = !float.IsNaN(oy);
        ref var s = ref _s[target]; var p = _d.People; var trench = b.InTrench && s.InTrench; var y = port ? oy : trench ? _g.Walk(b.X, b.Z) - 0.4f : b.InTrench ? _g.Walk(b.X, b.Z) + TrenchMuzzle : b.Riding ? _g.Walk(b.X, b.Z) + _d.Steady.Eye - 0.05f : _g.Walk(b.X, b.Z) + (b.Threat >= 0 ? 1.35f : 1.0f); float dx = s.X - ox, dz = s.Z - oz, d = MathF.Max(0.5f, MathF.Sqrt(dx * dx + dz * dz));
        var speed = BoltSpeed(w); var lead = d / speed; dx += s.VX * lead; dz += s.VZ * lead; // v0.1.2: led by the bolt's own flight (a bullet's was d / 800)
        var ty = s.Foot + (s.Head - s.Foot) * b.AimAt; var spread = w.Spread * 0.001f / b.Skill * (1 + 1.3f * b.Press) * (b.Nerve < p.Shaken ? 1.8f : 1) * (d > w.Good ? d / w.Good : 1) * (b.Role == Role.Gunner && !b.InTrench && b.Threat >= 0 ? 2.5f : 1); if (_w is not null) spread *= Aims(_squads[b.Group]) * Wide(b); /* v0.3.9 (v039-temper) */ spread *= PoseAim(i); /* Build 5: the pose (BattleSim.Pose.cs) */ if (b.Blind) spread *= MathF.Max(1, _d.Signs.BlindAim); /* v0.3.9 (v039-signs) */ if (b.Riding && _w is not null) spread *= RideAim(b); /* v0.1.2 (armour W4): from a moving vehicle, wider */
        var yaw0 = MathF.Atan2(dx, dz); var pitch0 = MathF.Atan2(ty - y, d);
        if (FriendInWay(i, ox, y, oz, yaw0, pitch0, d, w)) { if (_tick - b.LastDeed > 60) { b.LastDeed = _tick; fx.Decide(i, false, Choice.CheckFire, Why.FriendsTooNear, ox, oz, target); } return false; } // v0.1.2: any of ours on the line, not only the first body
        var yaw = yaw0 + Bell(ref b.Dice) * spread; var pitch = pitch0 + Bell(ref b.Dice) * spread * 0.8f;
        var dir = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)); var most = trench || s.InTrench ? d + 1 : _g.Strike(ox, y, oz, dir, w.Most * 1.4f); var far = most; var hit = trench || s.InTrench && d < 3 ? (b.Dice.Chance(0.75f) ? target : -1) : Meets(i, ox, y, oz, dir, most, ref far, -1, speed: speed); if (hit == target && trench) far = d; var hit2 = -1;
        hit = InsideShot(i, target, hit); // v0.1.2 (C0 hook): men in rooms (rooms W4: the room list's friend check and pierce inside)
        if (hit < 0 && _w is not null) WallHit(i, ox + dir.X * most, oz + dir.Z * most, w.Damage, w.Pen, at, fx); if (hit >= 0 && _s[hit].Side == Side.Humans || FanMeetsOurs(i, ox, y, oz, dir, w, trench, speed, out hit2)) { var who = hit >= 0 && _s[hit].Side == Side.Humans ? hit : hit2; if (_tick - b.LastDeed > 60) { b.LastDeed = _tick; fx.Decide(i, false, Choice.CheckFire, Why.FriendsTooNear, _s[who].X, _s[who].Z, who); } return false; } // v0.1.2 review: never through each other (was a 1 in 500 chance), the short gun's whole fan too
        Rounds(i, ref b, w, at, fx, ox, oz, y, dir, most, far, hit, trench, port); return true;
    }

    /// <summary>v0.1.2 review (the owner: soldiers never shoot through each other): whether a bolt of the short gun's fan, off the middle line, would strike one of ours first
    /// (<paramref name="who"/>), as <see cref="Rounds"/> will fly them. False for a single bolt (the middle line is checked by the caller).</summary>
    private bool FanMeetsOurs(int i, float ox, float y, float oz, Vector3 dir, BattleData.Weapon w, bool trench, float speed, out int who)
    {
        who = -1; var n = w.Bolt is { Bolts: > 1 } many ? many.Bolts : 1; if (n <= 1 || trench) return false;
        var step = w.FanDeg * MathF.PI / 180 / (n - 1); var yaw = MathF.Atan2(dir.X, dir.Z); var flat = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z);
        for (var k = 0; k < n; k++)
        {
            var off = (k - (n - 1) * 0.5f) * step; if (MathF.Abs(off) <= 1e-5f) continue;
            var d = new Vector3(MathF.Sin(yaw + off) * flat, dir.Y, MathF.Cos(yaw + off) * flat); var m = _g.Strike(ox, y, oz, d, w.Most * 1.4f); var fr = m;
            var h = Meets(i, ox, y, oz, d, m, ref fr, -1, speed: speed); if (h >= 0 && _s[h].Side == Side.Humans) { who = h; return true; }
        }
        return false;
    }

    /// <summary>v0.1.2 (lasers W2): a bolt's speed (m/s); a weapon without a bolt flies as a bullet did (800).</summary>
    private static float BoltSpeed(BattleData.Weapon w) => w.Bolt is { Speed: > 0 } bolt ? bolt.Speed : 800;

    /// <summary>v0.1.2 (lasers W2; the owner: "Soldiers never shoot through each other"): whether any man of ours stands on his line to the target (each line of the short gun's fan).</summary>
    private bool FriendInWay(int i, float x, float y, float z, float yaw, float pitch, float reach, BattleData.Weapon w)
    {
        var n = w.Bolt is { Bolts: > 1 } bolt ? bolt.Bolts : 1; var step = n > 1 ? w.FanDeg * MathF.PI / 180 / (n - 1) : 0;
        for (var k = 0; k < n; k++) { var a = yaw + (k - (n - 1) * 0.5f) * step; if (FriendOnLine(i, x, y, z, new Vector3(MathF.Sin(a) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(a) * MathF.Cos(pitch)), reach)) return true; }
        return false;
    }

    /// <summary>The pull leaves along dir from X, y, Z and strikes hit (or nothing) at far: the Shot deed (one charge of his cartridge), then each bolt of the pull (one, or the short gun's
    /// fan across weapons.json fanDeg, sharing the damage) with its Bolt deed and the Round deeds of what it strikes: through a soft body into the next while it has pierce, push
    /// (weapons.json boltPierceAt) and reach left, never through the Shield bug's iron or the Tunnel bug, and never on into a man of ours (the owner). Shared by the AI's aimed shot and the
    /// hand's (ShotAlong, BattleSim.Steer.cs: there his first body may be one of ours, the player aims; a pierce still never goes on into a man).</summary>
    private void Rounds(int i, ref Body b, BattleData.Weapon w, float at, FxList fx, float ox, float oz, float y, Vector3 dir, float most, float far, int hit, bool trench, bool port)
    {
        var what = WeaponWhat(b.Role); b.Rounds--; ref var f = ref fx.Add(FxKind.Shot, i, hit); if (port) { f.X = ox - dir.X * PortOut; f.Z = oz - dir.Z * PortOut; f.Y = y - _g.Walk(ox, oz); } else { f.X = b.X + dir.X * 0.7f; f.Z = b.Z + dir.Z * 0.7f; f.Y = y - _g.Walk(b.X, b.Z) + (b.InTrench ? _field.TrenchDepth : 0); } f.DX = dir.X; f.DY = dir.Y; f.DZ = dir.Z; f.P = w.Calibre; f.W = what; f.V = (ushort)_squads[b.Group].Lookout; f.At = at;
        float mx = f.X, mz = f.Z, lift = f.Y; var n = w.Bolt is { Bolts: > 1 } many ? many.Bolts : 1; var step = n > 1 ? w.FanDeg * MathF.PI / 180 / (n - 1) : 0; var yaw = MathF.Atan2(dir.X, dir.Z); var flat = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z); var speed = BoltSpeed(w);
        for (var k = 0; k < n; k++)
        {
            var off = (k - (n - 1) * 0.5f) * step; var d = dir; var m = most; var fr = far; var h = hit;
            if (MathF.Abs(off) > 1e-5f)
            {
                d = new Vector3(MathF.Sin(yaw + off) * flat, dir.Y, MathF.Cos(yaw + off) * flat); m = trench ? most : _g.Strike(ox, y, oz, d, w.Most * 1.4f); fr = m; h = trench ? -1 : Meets(i, ox, y, oz, d, m, ref fr, -1, speed: speed); h = InsideShot(i, -1, h);
                if (h < 0 && _w is not null) WallHit(i, ox + d.X * m, oz + d.Z * m, w.Damage / n, w.Pen, at, fx);
            }
            Bolt(i, w, at, fx, ox, oz, y, d, m, fr, h, trench, mx, mz, lift, what, n, speed);
        }
    }

    /// <summary>One bolt of a pull: its Bolt deed, then a Round deed for each body it strikes (see <see cref="Rounds"/>).</summary>
    private void Bolt(int i, BattleData.Weapon w, float at, FxList fx, float ox, float oz, float y, Vector3 dir, float most, float far, int hit, bool trench, float mx, float mz, float lift, ushort what, int n, float speed)
    {
        var bolt = w.Bolt; var pierce = bolt?.Pierce ?? 1; var keep = bolt?.PierceKeep ?? 0.6f; var reach = bolt?.PierceReach ?? 1e9f; var at0 = bolt is null ? 2.6f : _d.BoltPierceAt;
        var bi = fx.N; ref var bf = ref fx.Add(FxKind.Bolt, i, -1); bf.X = mx; bf.Z = mz; bf.Y = lift; bf.DX = dir.X; bf.DY = dir.Y; bf.DZ = dir.Z; bf.P = hit >= 0 ? far : most; bf.Q = most; bf.W = what; bf.V = bolt is null ? (ushort)0 : (ushort)Math.Clamp(MathF.Round(speed), 1, ushort.MaxValue); bf.At = at;
        var first = far; var last = -1; var end = most; var share = 1f / n;
        for (var k = 0; hit >= 0; k++)
        {
            var kept = MathF.Pow(keep, k); var pen = w.Pen * (1 - 0.3f * far / w.Most) * kept;
            ref var r = ref fx.Add(FxKind.Round, i, hit); r.X = ox + dir.X * far; r.Z = oz + dir.Z * far; r.Y = Math.Clamp(y + dir.Y * far - _s[hit].Foot, 0.1f, 6); r.DX = dir.X; r.DY = dir.Y; r.DZ = dir.Z; r.P = pen; r.Q = w.Damage * share * kept; r.At = at; r.W = what; r.V = (ushort)k;
            last = hit; end = far; var ri = fx.N - 1;
            var stops = k >= pierce || trench || _s[hit].Kind is Shoveller or BierKind || _s[hit].Kind == VergerKind /* v0.3.3 (v033-hill) */ || pen < at0; // iron and the Tunnel bug stop it; so does running out of pierce or push
            if (stops) { fx.A[ri].V |= 0x100; break; }
            var nf = most; var next = Meets(i, ox, y, oz, dir, most, ref nf, hit, after: far + 0.05f, speed: speed);
            if (next < 0) { end = most; break; } // through and on to the ground (the flight drawn goes on, so nothing more if this one is gone)
            if (_s[next].Side == Side.Humans || nf - first > reach) { fx.A[ri].V |= 0x100; break; } // never on into a man of ours (the owner); too far behind: it spends itself in this one
            hit = next; far = nf;
        }
        if (bi < fx.N && fx.A[bi].Kind == FxKind.Bolt) { fx.A[bi].P = end; fx.A[bi].B = last; }
    }

    /// <summary>The launcher's choice: the nearest Shield, Truck (60 m nearer), Glue or Flame bug the squad sees, 14 m to his reach, in sight. He leads it by the rocket's real flight time
    /// and raises the tube so the rocket comes back onto the line there (RocketPath). He holds fire if the first 9 m are blocked or a friend stands on the line; with a man of ours in
    /// the back-blast he waits launcher.rocket.aiWait, and in the open he steps aside launcher.rocket.sideStep first. Any thread: writes only himself and deeds.</summary>
    private void Launcher(int i, ref Body b, Squad q, float eye, FxList fx)
    {
        var best = -1; var bs = 1e9f; for (var n = 0; n < q.SeenN; n++) { var t = q.Seen[n]; ref var s = ref _s[t]; var hill = s.Kind == VergerKind; /* v0.3.3 (v033-hill): the Hill bug, first by verger.launcherPull */ var stalks = s.Kind == SnufferKind; /* v0.3.10 (v0310-rocket-bug) */ if (!s.Alive || s.Kind is not (Shoveller or BierKind or CenserKind or TaperKind) && !hill && !stalks) continue; float dx = s.X - b.X, dz = s.Z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < 14 || d > _d.Launcher.Most) continue; var score = d - (s.Kind == BierKind ? 60 : hill ? Vg.LauncherPull : stalks ? Sn.LauncherPull : 0); if (score < bs) { bs = score; best = t; } }
        if (best < 0 || !Sights(ref b, eye, best)) return; ref var v = ref _s[best]; var w = _d.Launcher; var m = Motor; var (jx, jz, jup) = JointAim(v); /* v0.3.3 (v033-hill): at a Hill bug's joint behind its head */ float x = jx - b.X, z = jz - b.Z, dist = MathF.Sqrt(x * x + z * z); var fly = m.TimeTo(dist);
        var yaw = MathF.Atan2(x + v.VX * fly, z + v.VZ * fly) + Bell(ref b.Dice) * w.Spread * 0.001f / b.Skill * Wide(b); var aim = v.Foot + (v.Head - v.Foot) * jup - eye;
        var pitch = MathF.Atan2(aim, dist) + RocketPath.Raise(m, MathF.Sqrt(dist * dist + aim * aim)) + Bell(ref b.Dice) * w.Spread * 0.0006f;
        var dir = RocketPath.Along(yaw, pitch); var far = _g.Strike(b.X, eye, b.Z, dir, w.Most * 1.3f); var hit = Meets(i, b.X, eye, b.Z, dir, far, ref far, -1); if (hit >= 0 && _s[hit].Side == Side.Humans || far < 9) return;
        if (FriendBehind(i, b.X, b.Z, yaw))
        {
            var r = RocketNumbers; b.Wait = r.AiWait; if (!b.InTrench && r.SideStep > 0) _aside[i] = (b.Slot % 2 == 0 ? 1 : -1) * MathF.Max(Dt, r.AiWait);
            if (_tick - b.LastDeed > 40) { b.LastDeed = _tick; fx.Decide(i, false, Choice.Hold, Why.FriendsTooNear, b.X, b.Z); } return;
        }
        b.Wait = w.Reload + b.Dice.Range(0, 2.5f); b.Mounds--;
        b.Yaw = b.AimYaw = yaw; b.AimPitch = pitch; b.Up = b.InTrench; b.Act = Act.Fire; b.ActTime = 0; b.Cool = 1.2f; fx.Decide(i, false, Choice.Rocket, Why.Dangerous, v.X, v.Z, best);
        ref var f = ref fx.Add(FxKind.Rocket, i, best); f.X = b.X + dir.X * 0.6f; f.Z = b.Z + dir.Z * 0.6f; f.Y = eye + dir.Y * 0.6f; f.DX = dir.X; f.DY = dir.Y; f.DZ = dir.Z; f.P = w.Calibre; f.V = (ushort)q.Lookout; f.At = 0.1f;
    }

    /// <summary>A launcher steps aside to clear the man behind him: launcher.rocket.sideStep metres across his aim in launcher.rocket.aiWait seconds, then looks again.</summary>
    private void StepAside(int i, ref Body b)
    {
        var r = RocketNumbers; var left = MathF.Abs(_aside[i]) - Dt; var way = MathF.Sign(_aside[i]); _aside[i] = left > 0 ? way * left : 0;
        var speed = MathF.Min(_d.Kinds[b.Kind].Run, r.SideStep / MathF.Max(Dt, r.AiWait)); float c = MathF.Cos(b.AimYaw), s = MathF.Sin(b.AimYaw);
        var yaw = b.Yaw; Move(i, ref b, c * way * speed, -s * way * speed, false); b.Yaw = yaw; Do(ref b, Act.Walk);
    }

    private void Grenades(int i, ref Body b, Squad q, FxList fx)
    {
        var g = _d.Grenade; var reach = g.Reach + KitReach(b); var best = -1; var bs = 0f; for (var n = 0; n < Math.Min(q.SeenN, 24); n++)
        {
            var t = q.Seen[n]; ref var s = ref _s[t]; if (!s.Alive || s.Aloft && s.Kind == MournerKind /* v0.3.3 (v033-bomber): no grenade reaches a flyer */) continue; float dx = s.X - b.X, dz = s.Z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < 8 || d > reach) continue; var crowd = CountNear(s.X, s.Z, 4.2f, Side.Bugs); if (crowd < Math.Max(1, _w is null ? _d.Squads.GrenadeCrowd : Sg.GrenadeCrowd) && s.Kind is not (Shoveller or BierKind)) continue; var score = crowd + (s.Kind == Shoveller ? 3 : s.Kind == BierKind ? 4 : 0) + b.Dice.Unit(); if (score > bs) { bs = score; best = t; }
        }
        if (best < 0) return; ref var v = ref _s[best]; float ex = v.X - b.X, ez = v.Z - b.Z, far = MathF.Sqrt(ex * ex + ez * ez); var after = g.Fly * far / g.Reach + g.Fuse * b.Dice.Range(0.5f, 1); var err = 0.6f + far * 0.05f; float x = v.X + v.VX * after * 0.8f + Bell(ref b.Dice) * err, z = v.Z + v.VZ * after * 0.8f + Bell(ref b.Dice) * err; float mx = x - b.X, mz = z - b.Z; if (mx * mx + mz * mz < (b.InTrench ? 25 : 49) || CountNear(x, z, _d.Squads.GrenadeSafe * (b.InTrench ? 0.6f : 1), Side.Humans) > 0) { b.Grenade = 1; return; }
        b.Grenades--; b.Grenade = b.Dice.Range(5, 10); b.Up = b.InTrench; b.Act = Act.Throw; b.ActTime = 0; b.Yaw = b.AimYaw = MathF.Atan2(mx, mz); ref var f = ref fx.Add(FxKind.Throw, i); f.X = x; f.Z = z; f.P = 0.5f + after; f.W = Grenade; fx.Decide(i, false, Choice.Grenade, v.Kind is Shoveller or BierKind ? Why.Dangerous : Why.Crowd, x, z, best);
    }

    private void Wounded(int i, ref Body b, Squad q, FxList fx)
    {
        b.Up = false; b.VX = b.VZ = 0; if (b.Carrier >= 0) { ref var c = ref _s[b.Carrier]; if (!c.Alive || c.Down) b.Carrier = -1; else { b.X = c.X - MathF.Sin(c.Yaw) * 0.9f; b.Z = c.Z - MathF.Cos(c.Yaw) * 0.9f; b.Yaw = c.Yaw; b.InTrench = c.InTrench; b.Node = c.Node; } }
        if (b.Asleep) { Do(ref b, Act.Wounded); return; } // gassed: sleeps until a medic or the bugs carry him; never wakes by himself
        if (b.Stable) { b.Work += Dt * (q.Near == 0 ? 1 : 0.5f); if (b.Work > _d.People.Back && b.Carrier < 0 && (b.PartsLost & 0x1E) == 0 /* v0.3.1 (contract; v031-melee, plan 07 B.6): never stands on a lost limb */) { b.Down = false; b.Hp = b.Full * _d.People.BackHealth; b.Nerve = MathF.Max(b.Nerve, 55); SavedOne(); /* v0.1.2 (app): records */ Do(ref b, Act.Idle); fx.Decide(i, false, Choice.GetUp, Why.Calm, b.X, b.Z); } else Do(ref b, Act.Wounded); return; }
        b.Bleed -= Dt; if (b.Bleed <= 0) { fx.Add(FxKind.Die, i).At = 0.5f; return; } if (b.Carrier >= 0 || b.InTrench || b.Within >= 0 || b.Bleed < 25) { Do(ref b, Act.Wounded); return; } // inside a bunker or a hospital he doesn't crawl
        float dx = q.PostX[b.Slot] - b.X, dz = q.PostZ[b.Slot] - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < 2 || d > 70) { Do(ref b, Act.Wounded); return; } Do(ref b, Act.Crawl); Move(i, ref b, dx / d * 0.35f, dz / d * 0.35f, true); if (_g.NodeOn(b.X, b.Z) is var n && n != Footing.Nowhere) Enter(ref b, n);
    }

    /// <summary>Going out to a wounded mate, dragging him in, and stopping the bleeding. False when there is nothing left to do.</summary>
    private bool Helps(int i, ref Body b, ref Task t, FxList fx)
    {
        var v = t.Other; if (v < 0) return false; ref var s = ref _s[v]; if (!s.Alive || !s.Down || s.Inside) return false; b.Job = BodyJob.PullingBack; /* v0.1.2 (sergeant W5): the hover's "Pulling a man back" */ /* nobody fetches a man from inside walls (his mates in there tend him) */ b.Up = false; float dx = s.X - b.X, dz = s.Z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); var run = _d.Kinds[b.Kind].Run * b.Pace; var was = b.Yaw;
        if (b.Carries == v) { if (GoTo(i, ref b, t.X, t.Z, t.Node, _d.People.Drag * (b.InTrench ? 1.3f : 1), 1.3f) || s.InTrench && t.Node >= 0) { fx.Add(FxKind.Put, i, v); if (_w is not null) { t.X = s.X; t.Z = s.Z; } /* v0.3.9: good enough: never lifted again for half a metre */ } if (_w is null) Do(ref b, Act.Carry); else DragsOn(ref b, was); return true; }
        if (d > (b.Work > 0 || b.Held > 1 ? 1.4f : 0.9f)) /* v0.3.9 (v039-motions): right beside him, where his hands reach (1.3 m was an arm too far); kept once he is at work, or when he can get no nearer */ { float gx = s.X, gz = s.Z; if (_w is not null) RoundHull(b, ref gx, ref gz); /* v0310-medics-lifter */ GoTo(i, ref b, gx, gz, s.InTrench ? s.Node : -1, run, 0.8f); Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run); b.Work = 0; return true; }
        float ox = t.X - s.X, oz = t.Z - s.Z; if (!s.InTrench && ox * ox + oz * oz > 4 && b.Carries < 0) { fx.Add(FxKind.Pick, i, v); Do(ref b, Act.Lift); Move(i, ref b, 0, 0, false); return true; }
        Move(i, ref b, 0, 0, false); b.Yaw = Turn(b.Yaw, MathF.Atan2(dx, dz), 5 * Dt); Do(ref b, _w is null ? Act.Work : s.Weak ? Act.Compress /* v0.3.9 (v039-motions): nearly bled out, he presses on the wound */ : Act.Tend); if (_w is not null) b.Job = BodyJob.Treating; b.Work += Dt; /* v0.3.9 (v039-medics): in a war only medics get here; a med kit is for the man himself (SelfBandage) */
        if (b.Work > (b.Role == Role.Medic ? _d.People.TreatMedic : _d.People.Treat) / TreatBy(b)) { b.Work = 0; fx.Add(FxKind.Heal, i, v); } return true;
    }

    private void Fetch(int i, ref Body b, Squad q, FxList fx)
    {
        b.Up = false; var run = _d.Kinds[b.Kind].Run * b.Pace; if (b.Load == 0)
        {
            // Under cover as far as the trench goes his way, then over to the store.
            if (b.InTrench && b.Node != _dumpNode && _g.PathLength(b.Node, _dumpNode) < 1e5f) { if (GoTo(i, ref b, _g.Node[_dumpNode].X, _g.Node[_dumpNode].Y, _dumpNode, run, 0.8f)) Leave(ref b); Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run); return; }
            if (GoTo(i, ref b, _dumpX, _dumpZ, -1, run, 2.5f)) { Do(ref b, Act.Lift); fx.Add(FxKind.Box, i); } else Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run); return;
        }
        if (GoTo(i, ref b, q.PostX[b.Slot], q.PostZ[b.Slot], q.PostNode[b.Slot], run * 0.75f, 1.6f)) { fx.Add(FxKind.Deal, i); fx.Decide(i, false, Choice.HandOut, Why.LowAmmunition, b.X, b.Z); } else Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Carry);
    }

    private void Served(int i, ref Body b, Squad q, FxList fx)
    {
        if (_w is not null && (uint)q.I < (uint)_haul.Runs.Length && _haul.Runs[q.I] is { Stage: not 0 } run && run.Man == i) { RunWalk(i, ref b, run, _d.Kinds[b.Kind].Run * b.Pace, fx); return; } // v0.1.1 (A2): shells for the stack by the gun
        if (_w is not null && GunCrewMoves(i, ref b, q)) return; // v0.1.2 (artillery W2): packing up, dragging, following a towed gun, setting up (War/BattleSim.War.Tow.cs)
        if (_w is not null && IsPostCrew(q)) { PostWork(i, ref b, q, fx); return; } // v0.3.4 (contract; v034-sky): a Sky gun's or a Gun nest's crew (never a tube index)
        CrewWork(i, ref b, q, _tubes[q.I - Infantry]); /* gun crews stand at Infantry + k; in a war the gangs of workers and trucks come after them. v0.1.6 (crews): posts and work, BattleSim.GunCrew.cs */
    }
    // ---- v0.1.2 (armour W4; board q43, the owner: "men on the transport's benches shoot, worse while moving, only those nearest the exit flap")

    /// <summary>Whether this rider is one of those who shoot from the transport: a fighting squad's man in one of the transport.flapShooters seats nearest the flap, sat down (not climbing in).</summary>
    private bool BenchShooter(int i, in Body b, Squad q)
    {
        if (_w is null || !IsVehicle(b.Carrier) || b.Act == Act.Board || q.Trade is Trade.Tank or Trade.GunTank or Trade.Armed or Trade.Plough or Trade.Trucks or Trade.Workers or Trade.Thatch /* v0.3.4 (v034-thatch) */) return false;
        ref readonly var v = ref _b[b.Carrier]; if (v.Shell == SowerShell || _d.Kinds[v.Kind].Name != "truck" || _w.Rides[b.Carrier - FirstTruck].Armed) return false;
        var flap = _flapSeat; return (uint)b.Slot < (uint)flap.Length && flap[b.Slot];
    }

    /// <summary>The seats nearest the flap (the tailgate): the transport.flapShooters seats farthest back on the benches (bodies.json benches). Made again when the numbers change, one thread.</summary>
    [Save.Made("from the data")] private bool[] _flapSeat = []; [Save.Made("from the data")] private int _flapOf = -1;
    private void FlapSeats()
    {
        var seats = Math.Max(1, _d.Benches.Seats); var most = Math.Clamp(_d.Transport.FlapShooters, 0, seats); var key = seats * 1000 + most; if (_flapOf == key && _flapSeat.Length == seats) return;
        var flap = new bool[seats]; for (var n = 0; n < most; n++) { var best = -1; var back = float.MaxValue; for (var s = 0; s < seats; s++) { if (flap[s]) continue; var x = Bench(s).X; if (x < back) { back = x; best = s; } } if (best >= 0) flap[best] = true; }
        _flapSeat = flap; _flapOf = key;
    }

    /// <summary>A man on the transport's benches by the flap: rides along, picks the nearest bug his squad sees that he can see, and shoots by the soldiers' rules, wider while it moves.
    /// Hold fire stops him. Many threads: writes only himself and deeds.</summary>
    private void BenchFire(int i, ref Body b, Squad q, FxList fx)
    {
        var aim = b.AimYaw; var act = b.Act; var since = b.ActTime; RidesAlong(ref b); if (!b.Riding || b.Act == Act.Board || b.Down) return; b.Yaw = b.AimYaw = aim; if (act is Act.Aim or Act.Fire or Act.Reload) { b.Act = act; b.ActTime = since; }
        if (q.HoldFire) { b.Target = -1; b.Burst = 0; b.Yaw = b.AimYaw = _b[b.Carrier].Yaw; Do(ref b, Act.Ride); return; }
        b.Cool -= Dt; b.Think -= Dt; var w = WeaponOf(b);
        if (b.Think <= 0)
        {
            b.Think = 0.25f + 0.1f * b.Dice.Unit(); if (b.Target >= 0 && !_s[b.Target].Alive) b.Target = -1; var eye = EyeOf(b); var best = -1; var bd = float.MaxValue;
            for (var n = 0; n < q.SeenN; n++) { var t = q.Seen[n]; ref var s = ref _s[t]; if (!s.Alive) continue; float dx = s.X - b.X, dz = s.Z - b.Z, d = dx * dx + dz * dz; if (d > w.Most * w.Most || d >= bd) continue; if (Sights(ref b, eye, t)) { bd = d; best = t; } }
            b.Target = best;
        }
        if (b.Reload > 0) { Do(ref b, Act.Reload); b.Reload -= Dt; if (b.Reload <= 0) Loaded(ref b); return; }
        var has = b.Target >= 0 && _s[b.Target].Alive && b.Rounds > 0;
        if (b.Mags > 0 && (b.Rounds == 0 || b.Rounds < w.Magazine * 0.4f && !has)) { b.Reload = w.Reload * b.Dice.Range(0.85f, 1.25f) / b.Skill; fx.Decide(i, false, Choice.Reload, b.Rounds == 0 ? Why.Empty : Why.Quiet, b.X, b.Z); return; }
        if (has) { b.Alert = 2; if (b.Role == Role.Flamer) Flames(i, ref b, w, fx); else Shooting(i, ref b, w, q, fx); return; }
        b.Burst = 0; b.Alert -= Dt; if (b.Alert <= 0) { b.Yaw = b.AimYaw = _b[b.Carrier].Yaw; Do(ref b, Act.Ride); }
    }

    /// <summary>How much wider a rider shoots: transport.moveAim while his vehicle moves, else as on the ground.</summary>
    private float RideAim(in Body b) { if (!IsVehicle(b.Carrier)) return 1; ref readonly var v = ref _b[b.Carrier]; return v.VX * v.VX + v.VZ * v.VZ > 0.25f ? MathF.Max(1, _d.Transport.MoveAim) : 1; }
}
