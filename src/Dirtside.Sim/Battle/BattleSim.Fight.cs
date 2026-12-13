using System.Numerics;

namespace Dirtside.Sim.Battle;

// What bodies do to each other, one after another in a fixed order.
public sealed partial class BattleSim
{
    private void Carry(FxList list)
    {
        LandBolts(); _flyA = -1; // v0.1.2 (lasers W2): the bolts whose tick has come land first, once a tick (BattleSim.Bolts.cs)
        for (var n = 0; n < list.N; n++)
        {
            ref var f = ref list.A[n];
            switch (f.Kind)
            {
                case FxKind.Shot:
                    _h.Add(new Happening(HappeningKind.Shot, f.At, _b[f.A].Id, f.B < 0 ? -1 : _b[f.B].Id, f.W, f.X, f.Z, f.Y, new Vector3(f.DX, f.DY, f.DZ), f.P)); Tally.Shots++; Fought(f.X, f.Z); if (f.V < MostEyes) { _firedNow |= UInt128.One << f.V; _fired[f.V] = _tick; } Fired(f.A, -1); /* v0.3.3 (contract; v033-bomber): who fired, for the Mourners' eyes */ break;
                case FxKind.Round: if (_flyA == f.A) Fly(f); else Round(f); break; // v0.1.2: a bolt's round lands when the bolt gets there (BattleSim.Bolts.cs)
                case FxKind.Bolt: BoltOut(f); break;
                case FxKind.Strike: Struck(f); Fought(f.X, f.Z); break;
                case FxKind.Throw: Launch(f.W, f.X, f.Z, f.P, f.A, f.Q, f.W == Resin ? Mouth(f.A, f.X, f.Z, f.At) : default); break; // Q: a smoke tin's width (BattleSim.War.Kit.cs), 0 for a grenade
                case FxKind.Burst: Blast(f.X, f.Z, f.Y, Rocket, f.A, f.B, f.At); break;
                case FxKind.Spray: Lob(f); break;
                case FxKind.Flame: Gout(f); break;
                case FxKind.Pick: { ref var v = ref _b[f.B]; if (v.Carrier < 0 && !v.Gone && OnTheGround(v) && _b[f.A].Able && _b[f.A].Carries < 0) { v.Carrier = f.A; _b[f.A].Carries = f.B; v.InTrench = false; if (_b[f.A].Side == Side.Humans) v.Helper = f.A + 1; /* v0.3.9 (v039-medics): who has him by the collar */ } break; }
                case FxKind.Put: Put(f.A); break;
                case FxKind.Heal: { ref var v = ref _b[f.B]; if (v.Down && !v.Stable && v.Killer == 0) { v.Stable = true; v.Work = 0; v.Hp = 30; v.Marks |= BodyMarks.Bandaged; /* v0.3.9 (v039-medics): it stays on him */ Tally.Bandaged++; Fear(v.Group, v.X, v.Z, -5); } break; }
                case FxKind.Bank: GroundMound(f.X, f.Z, f.P, f.Q, _b[f.A].Side); _h.Add(new Happening(HappeningKind.Ground, 0.5f, _b[f.A].Id, -1, (ushort)GroundShape.Mound, f.X, f.Z, f.Q, default, f.P)); break;
                case FxKind.Home: { ref var b = ref _b[f.A]; if (b.Carries >= 0) { if (_b[b.Carries].Side == Side.Humans) Tally.PeopleCarried++; if (_w is not null) { BroughtHome(f.A, b.Carries); CarriedDanger(b.Carries); /* v0.3.1 (v031-bugmove, 03 B.1): the carried dead teach the living */ } _b[b.Carries].Gone = true; _b[b.Carries].Carrier = -1; b.Carries = -1; b.Load = 0; Tally.CarriedHome++; } if (f.W == 1) { b.Gone = true; b.Under = (int)f.P; b.VX = b.VZ = 0; } break; }
                case FxKind.Box: if (_w is not null) { TakeBox(f.A); break; } if (_dump > 0 && _b[f.A].Load == 0) { _dump--; _b[f.A].Load = 1; _places[_tubes.Length].Full = _dump / (float)_d.Squads.DumpLoads; _places[_tubes.Length].Holds = new Cargo(1, (ushort)_dump); } break;
                case FxKind.Deal: { if (_w is not null) { DealOut(f.A); break; } if (_b[f.A].Load != 1) break; _b[f.A].Load = 0; var q = _squads[_b[f.A].Group]; for (var i = q.First; i < q.First + q.Count; i++) { ref var m = ref _b[i]; if (!m.Able) continue; m.Mags += m.Role == Role.Gunner ? 2 : _d.Squads.BoxRounds; m.Grenades = Math.Min(m.Grenades + 1, _d.Grenade.Each); } break; }
                case FxKind.Goods: if (_w is not null) Handled(f); break;
                case FxKind.Labour: if (_w is not null) Laboured(f); break;
                case FxKind.Toil: if (_w is not null) Toiled(f); break;
                case FxKind.Wall: if (_w is not null) WallStruck(f); break; // v0.1.1: each weapon by its vsBuildings, a flamer burns, a hole falls only to explosives (BattleSim.War.BugRules.cs)
                case FxKind.Die: if (_b[f.A].Act != Act.Dead && !Spared(ref _b[f.A])) { if (_b[f.A].Side == Side.Bugs) Tally.ByRounds++; else Tally.Bled++; Kill(f.A, default, 0, f.At); } break;
                case FxKind.Salve: SalveDeed(f); break; case FxKind.Brace: BraceDeed(f); break; case FxKind.Seize: SeizeDeed(f); break; case FxKind.Ram: RamDeed(f); break; // v0.3.1 (contract): v031-medbug, v031-melee (BattleSim.V031.cs)
                case FxKind.Flare: FlareDeed(f); break; // v0.3.2 (contract; v032-field, G16): a flare leaves the tube (BattleSim.V032.cs)
                case FxKind.Drop: DropDeed(f); break; // v0.3.3 (contract; v033-bomber, H08): a Mourner's stone is let go (BattleSim.V033.cs)
                case FxKind.Rocket: FireRocket(f); break; // Build 4: a rocket leaves the tube (BattleSim.Rockets.cs)
                case FxKind.Decide: Log(f.P > 0 ? f.A : _b[f.A].Id, f.P > 0, f.P > 0 ? f.Q > 0 ? Side.Bugs : Side.Humans : _b[f.A].Side, (Choice)f.W, (Why)f.V, f.X, f.Z, f.B); break;
            }
        }
    }

    private void Put(int carrier) { ref var c = ref _b[carrier]; if (c.Carries < 0) return; ref var v = ref _b[c.Carries]; v.Carrier = -1; v.Helper = v.Helper2 = 0; var node = _g.NodeOn(v.X, v.Z); if (v.Act != Act.Dead && node != Footing.Nowhere && c.InTrench) { v.InTrench = true; v.Node = node; } c.Carries = -1; c.Load = 0; if (v.Act != Act.Dead) Tally.Rescued++; }

    private static float Plates(in Body b, int part) => part is >= 6 and <= 10 && (b.PartsLost & 1 << part) != 0 ? 0.3f : 1;

    /// <summary>Which part a hit from a direction meets: 0..3 legs, 4..5 working limbs, 6..10 back plates from the front, 11 head.</summary>
    private static int PartHit(ref Body b, float angle, bool above, ref Dice d)
    {
        var r = d.Unit(); var left = angle > 0; if (above) return r < 0.85f ? 6 + d.Below(5) : 11;
        if (MathF.Abs(angle) < 0.9f) return r < 0.22f ? 11 : r < 0.52f ? (d.Chance(0.5f) ? 4 : 5) : r < 0.72f ? (d.Chance(0.5f) ? 0 : 1) : 6;
        if (MathF.Abs(angle) < 2.2f) return r < 0.2f ? (left ? 0 : 1) : r < 0.4f ? (left ? 2 : 3) : r < 0.5f ? (left ? 4 : 5) : r < 0.95f ? 7 + d.Below(3) : 11;
        return r < 0.3f ? (d.Chance(0.5f) ? 2 : 3) : r < 0.65f ? 10 : 9;
    }

    /// <summary>A round strikes body B. <paramref name="what"/>: the weapon of a laser bolt (a Bolt happening says where it struck, and a death by it is a burn), -1 not a bolt;
    /// <paramref name="credit"/>: false when the shooter's place holds somebody else by the time the bolt lands (the damage lands, nobody is credited). False: it struck nothing
    /// (the body was gone, or a man's pose made it miss).</summary>
    private bool Round(in Fx f, int what = -1, bool credit = true)
    {
        ref var b = ref _b[f.B]; if (b.Act == Act.Dead || b.Gone) return false; var dir = new Vector3(f.DX, f.DY, f.DZ); var by = credit ? _b[f.A].Id : -1; var cause = what >= 0 ? ByBolt : (ushort)0;
        if (b.Side == Side.Humans && IsVehicle(f.B)) { if (what >= 0) _h.Add(new Happening(HappeningKind.Bolt, f.At, b.Id, by, (ushort)((what & 0xFF) | BoltLanded), f.X, f.Z, f.Y, dir, 255)); if (credit && _b[f.A].Side == Side.Humans) Tally.FriendlyHits++; ArmourBolt(f.B, f.A, dir, f.Y, f.Q, f.P, f.At); return true; } // v0.1.2 (armour W4): through the plate into its parts
        if (b.Side == Side.Humans)
        {
            var hide = PoseHide(f.B); if (hide < 1 && !b.Dice.Chance(hide)) return false; // Build 5: his pose makes him harder to hit (BattleSim.Pose.cs)
            if (what >= 0) _h.Add(new Happening(HappeningKind.Bolt, f.At, b.Id, by, (ushort)((what & 0xFF) | BoltLanded), f.X, f.Z, f.Y, dir, 255)); // v0.1.2: where it struck him: the burn (picture)
            if (credit && _b[f.A].Side == Side.Humans) Tally.FriendlyHits++; _h.Add(new Happening(HappeningKind.Hit, f.At, b.Id, by, 255, b.X, b.Z, f.Y, dir, MathF.Min(1, f.Q / b.Full))); HurtPerson(f.B, f.Q * b.Dice.Range(0.5f, 1.6f), dir, 0, f.At, _d.People.Down, cause, _b[f.A].Side == Side.Humans ? LossCause.OwnFire : LossCause.Other); return true;
        }
        var from = MathF.Atan2(-dir.X, -dir.Z); var angle = Angle(b.Yaw, from); var k = _d.Kinds[b.Kind]; var part = PartHit(ref b, angle, dir.Y < -0.5f, ref b.Dice); var turned = MathF.Abs(angle); if (b.Role == Role.Mourner) FlyerPart(ref b, dir, ref part); /* v0.3.3 (contract; v033-bomber): hits from below find the wings */
        if (what >= 0) _h.Add(new Happening(HappeningKind.Bolt, f.At, b.Id, by, (ushort)((what & 0xFF) | BoltLanded), f.X, f.Z, f.Y, dir, part)); // v0.1.2: where it struck, and the part burnt (picture)
        var face = dir.Y < -0.5f ? k.Top : turned < 0.9f ? k.Front : turned < 2.2f ? k.BySide : k.Rear; var sh = _d.Shells[b.Shell];
        // A plate met at a slant is thicker; limbs and head are thinner than the body; a lost plate leaves flesh.
        var slant = turned < 0.9f ? 1 + 0.45f * turned : 1 + 0.35f * MathF.Abs(MathF.Cos(turned)); var thin = part < 4 ? 0.55f : part < 6 ? (b.Role == Role.Shield ? 1.0f : 0.6f) : part == 11 ? 0.8f : 1; if (b.Role == Role.Shield && (b.PartsLost & 0x30) == 0x30 && turned < 0.9f) thin *= 0.6f;
        var armour = face * sh.Armour * slant * thin * Plates(b, part); var through = Math.Clamp(0.5f + (f.P - armour) * 0.8f, 0, 1); var damage = f.Q * through * (part < 4 ? 0.65f : part == 11 ? 1.6f : 1); if (b.Role == Role.Verger) JointRound(f.B, b, dir, f.X, f.Z, ref damage); /* v0.3.3 (contract; v033-hill): the joint behind its head */ else if (b.Role == Role.Snuffer && _w is not null) Bladders(f.B, b, from, ref damage); /* v0.3.10 (v0310-rocket-bug) */ b.Hurt = 1; if (credit && _squads[_b[f.A].Group].Away) _houses[b.Group].StungAt = _tick; if (credit && _w is not null) Stung(_houses[b.Group], f.A); Tally.RoundsHit++; if (through <= 0) Tally.Bounced++;
        _h.Add(new Happening(HappeningKind.Hit, f.At, b.Id, by, (ushort)part, b.X, b.Z, f.Y, dir * (2 + f.Q * 0.1f), MathF.Min(1, damage / b.Full)));
        b.Chip += f.Q * (through <= 0 ? 0.35f : 0.8f) * (part is >= 6 and <= 10 || part is 4 or 5 ? 1 : 0.5f);
        if (b.Chip > 40 + b.Full * 0.16f && (b.PartsLost & 1 << part) == 0 && part != 11) { b.Chip = 0; Off(ref b, part, dir * 5, f.At); }
        else if (damage > 0 && (b.PartsLost & 1 << part) == 0 && b.Dice.Chance(damage / b.Full * 0.75f) && (part != 11 || b.Hp <= damage)) Off(ref b, part, dir * 5, f.At);
        if (b.Role == Role.Mourner && credit) FlyerStung(f.B, f.A); // v0.3.3 (contract; v033-bomber): it answers what shoots at it
        Spilled(b, damage); b.Hp -= Mighty(damage, b.Hp); if (b.Hp <= 0 && !Spared(ref b)) { Tally.ByRounds++; if (_w is not null && credit) { _squads[_b[f.A].Group].Kills++; Earned(f.A, b.Kind); } Kill(f.B, dir * (4 + f.Q * 0.08f), b.Dice.Chance(0.12f) ? 0.35f : 0.05f, f.At, cause); }
        if (b.Hp > 0) HitDanger(b); // v0.3.1 (v031-bugmove, 03 B.1): a bug hit and living marks the near danger map
        if (what == 13 && (f.V & 0xFF) == 0) Knocked(f.B, dir); // v0.1.2 (rooms W4): the short gun's first strike knocks a small bug back (weapons.json shortgun.knock)
        return true;
    }

    private void Off(ref Body b, int part, Vector3 push, float at)
    {
        if (part == 11 && On(CheatKind.TheirsLive)) return; b.PartsLost |= (ushort)(1 << part); Tally.PartsOff++; _h.Add(new Happening(HappeningKind.PartOff, at, b.Id, -1, (ushort)part, b.X, b.Z, _d.Kinds[b.Kind].Height * 0.5f, push, 1)); if (part < 6) b.Bleed += b.Full * 0.012f; if (part == 11) b.Hp = 0;
    }

    /// <summary>A man of ours standing in a dug trench line of a war (the old battle's trenches use <see cref="Body.InTrench"/>). One thread.</summary>
    private bool DugIn(in Body b) => _w is not null && b.Side == Side.Humans && !b.InTrench && !b.Riding && _g.DugIn(b.X, b.Z);

    private void Struck(in Fx f)
    {
        ref var a = ref _b[f.A]; ref var v = ref _b[f.B]; if (!a.Able || v.Act == Act.Dead || v.Gone) return; if (v.Side == Side.Bugs && Flies(f.B)) return; /* v0.3.3 (v033-bomber): no blade reaches a flyer */ if (a.Side == Side.Humans && (a.PartsLost & 1) != 0 && !IsVehicle(f.A)) return; /* v031-melee (plan 07 B.3): a snapped weapon: no bayonet either */ float dx = v.X - a.X, dz = v.Z - a.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (IsVehicle(f.B) && _vbox[f.B - FirstTruck].Live ? BoxGap(f.B, a.X, a.Z) > _d.Kinds[a.Kind].Radius + 0.4f + f.Q + 0.5f : d > _d.Kinds[a.Kind].Radius + _d.Kinds[v.Kind].Radius + f.Q + 0.5f) return; /* v0.1.7: a blow on a vehicle reaches its hull box, not its middle */ var dir = new Vector3(dx, 0.3f, dz) / MathF.Max(0.1f, d);
        if (v.Side == Side.Humans && IsVehicle(f.B)) { ArmourBlow(f.A, f.B, f.P, f.At); return; } // v0.1.2 (armour W4): a blow on a vehicle meets the plate on that side and goes on into its parts
        if (v.Side == Side.Humans)
        {
            // v0.1.2 (kills W3, B7): a bug's blow that kills may start a kill move (BattleSim.Kills.cs Grab, from Kill); one that doesn't may knock him off his feet (heavy bugs), else the old stun.
            // The charge's blows (W ChargeBlow) never start a move: the dead are flung aside, the living knocked.
            if (v.Killer != 0 || v.KnockUntil != 0 && v.Air > 0) return; var dug = DugIn(v); var charge = f.W is ChargeBlow or ChargeUnder; KillTables();
            // v031-melee (plan 07 B.3): a small bug's own weapon picks where it lands (kills.json wound): an arm, a leg, the body, the head, the rifle. The Hit says his part (1..5) for the picture.
            var wk = a.Side == Side.Bugs && !charge ? WoundOf(a.Kind) : null; var aim = wk is null ? -1 : Aim(wk, v.InTrench || dug, ref v.Dice); var part = aim switch { 1 => v.Dice.Chance(0.5f) ? ManArmL : ManArmR, 2 => v.Dice.Chance(0.5f) ? ManLegL : ManLegR, 4 => ManHead, _ => -1 };
            _h.Add(new Happening(HappeningKind.Hit, f.At, v.Id, a.Id, part > 0 ? (ushort)part : (ushort)255, v.X, v.Z, 1, dir * 4, MathF.Min(1, f.P / v.Full)));
            if (charge) v.Charged = (uint)f.A < (uint)_killState.Length && _killState[f.A].Start > 0 ? _killState[f.A].Start : _tick; // v031-melee (plan 07 A.4): this charge has struck him
            if (a.Side == Side.Bugs) { Alarm(a.X, a.Z); /* v0.1.3 (orders, #9): squads standing idle come (War/BattleSim.War.Defend.cs) */ if ((uint)v.Group < (uint)_squads.Length) _squads[v.Group].StruckAt = _tick; /* v0.3.2 (playtest, item 7): "Hand to hand" on his squad's card */ } var was = v.Down; _grabClass = VictimClass(v); _grabBy = a.Side == Side.Bugs && !charge ? f.A : -1;
            HurtPerson(f.B, f.P * v.Dice.Range(0.6f, 1.3f) * (dug ? _d.Builders.DugStrike : 1), dir * 4, a.Kind == BierKind || a.Kind == VergerKind /* v0.3.3 (v033-hill) */ ? 0.6f : 0.15f, f.At, _d.People.Down * 0.8f, 0, a.Side == Side.Bugs ? LossCause.Bites : LossCause.OwnFire); _grabBy = -1;
            if (a.Side == Side.Bugs && (v.Act == Act.Dead || v.Down && !was)) _hive.MeleeWon++; /* what the Hive learns from (hive.json lessons) */
            if (v.Killer != 0) return; var cd = _d.Kills.Charge;
            if (charge && cd is not null && ChargeOf(a.Kind) is { } ck) { ChargeThrows(f.B, ref v, a, cd, ck, f.W == ChargeUnder); return; } // v031-melee (plan 07 A.4): the bow wave
            if (v.Act != Act.Dead && (uint)a.Kind < (uint)_knockShare.Length && _knockShare[a.Kind] > 0 && v.Dice.Chance(_knockShare[a.Kind]) && Knock(f.B, a, _knockSpeed[a.Kind], _knockUp[a.Kind])) return;
            if (v.Act == Act.Dead) return;
            if (wk is not null && aim == 3 && (v.PartsLost & 1) == 0 && v.Dice.Chance(wk.Tear)) Snapped(f.B, ref v, a, f.At); // v031-melee (plan 07 B.3, Q8): a Biter snaps his weapon
            else if (wk is not null && part is >= ManArmL and <= ManLegR && (v.Down || v.Hp < wk.Below) && (v.PartsLost & 1 << part) == 0 && v.Dice.Chance(wk.Tear)) { Tear(ref v, a, part switch { ManArmL => "arm_l", ManArmR => "arm_r", ManLegL => "leg_l", _ => "leg_r" }, v.Dice.Range(-120, 120), 3); TornDown(f.B, ref v); return; } // torn while he lives: down (B.6)
            if (!v.Down && (wk is not null || (a.Kind is Shoveller or BierKind || a.Kind == VergerKind /* v0.3.3 (v033-hill) */) && !dug && !On(CheatKind.NoStun))) Stagger(ref v, dir, wk?.Stagger ?? _d.Kills.Wound?.BigStagger ?? 0.8f); // v031-melee (plan 07 B.3): a stagger, not Climb (which plays the trench climb-out on a man)
        }
        else { var part = PartHit(ref v, Angle(v.Yaw, MathF.Atan2(-dir.X, -dir.Z)), false, ref v.Dice); var dmg = f.P * Math.Clamp(1.3f - 0.25f * _d.Kinds[v.Kind].Front * _d.Shells[v.Shell].Armour, 0.1f, 1); _h.Add(new Happening(HappeningKind.Hit, f.At, v.Id, a.Id, (ushort)part, v.X, v.Z, 0.8f, dir * 3, MathF.Min(1, dmg / v.Full))); Spilled(v, dmg); v.Hp -= Mighty(dmg, v.Hp); if (v.Hp <= 0 && !Spared(ref v)) { Tally.ByBlade++; Earned(f.A, v.Kind); Kill(f.B, dir * 3, 0, f.At); } }
    }

    /// <param name="harm">v0.3.2 (playtest, item 7): what did it, for the count of what took our people (kept for him if he goes down and bleeds out).</param>
    private void HurtPerson(int i, float damage, Vector3 push, float torn, float at, float downShare, ushort cause = 0, LossCause harm = LossCause.Other)
    {
        HarmIs(i, harm); ref var b = ref _b[i]; if (harm is LossCause.Bites or LossCause.BugFire or LossCause.BugSpit && b.Side == Side.Humans && (uint)b.Group < (uint)_squads.Length) _squads[b.Group].HurtAt = (int)_tick; /* v0.3.9 (v039-orders) */ if (_on != 0) { if (On(CheatKind.OursLive)) { b.Hurt = 1; return; } if (On(CheatKind.OneHit)) { Kill(i, push, torn, at, cause); return; } }
        var fresh = b.Hurt <= 0 && _w is not null; if (b.Kit != 0 || b.Level > 0) damage /= 1 + ArmourOf(b, push); /* shell plate, the veteran's slabs, front and sides (BattleSim.War.Kit.cs) */ b.Hp -= damage; b.Hurt = 1; b.Nerve -= damage * 0.15f; Spilled(b, damage); /* Build 5: the wound spills (BattleSim.Liquid.cs) */
        if (b.Hp > 0) { if (fresh) { b.Xp += _d.Veterancy.Wound; if (_w is not null && b.Leg != 1 && b.Side == Side.Humans && b.Role is not (Role.Driver or Role.Hand) && b.Dice.Chance(_d.Medics.LegShare)) b.Leg = 1; /* v0.3.9 (v039-medics): in the leg */ if (b.Side == Side.Humans && !Steered(i)) Flinches(ref b, harm); /* v0.3.9 (v039-motions); never the man the player drives */ } return; } /* a wound lived through (not one within a second of the last) */ if (b.Role == Role.Driver) { Kill(i, push, 1, at, cause); return; }
        if (b.Down) { Tally.DownKilled++; Kill(i, push, torn, at, cause); return; }
        if (b.Downs >= 2 || !b.Dice.Chance(downShare) || damage > b.Full * 2.2f) { Kill(i, push, torn, at, cause); return; }
        if (fresh) b.Xp += _d.Veterancy.Wound; b.Heavy = !b.Dice.Chance(_d.Medics.Light); /* Build 5 (C0, C2): the wound roll, light or heavy; the men track builds what follows */ b.Hp = 50; b.Bleed = _d.People.Bleed * b.Dice.Range(0.7f, 1.3f); GoesDown(i, ref b);
    }

    /// <summary>A man goes down (from HurtPerson, and v031-melee: a limb torn off): down, counted, his squad afraid, what he carried put down. No die-instead roll here.</summary>
    private void GoesDown(int i, ref Body b)
    {
        if (_w is not null) { if (b.Leg == 0 && b.Dice.Chance(_d.Medics.LegShare)) b.Leg = 1; b.Crawl = 0; if ((uint)i < (uint)_sgSelf.Length) _sgSelf[i] = 0; } /* v0.3.9 (v039-medics) */ b.Down = true; b.Downs++; Tally.WentDown++; b.Stable = false; b.Up = false; b.Work = 0; Do(ref b, Act.Wounded); b.VX = b.VZ = 0; if (b.Carries >= 0) Put(i); b.Load = 0; Fear(b.Group, b.X, b.Z, b.Role == Role.Leader ? _d.People.LeaderDown * 0.7f : _d.People.MateDown * 0.8f);
    }

    // ---- v031-melee (plan 07 B): small bugs' own weapons, torn limbs on the living, the snapped weapon, the stagger; the charge's bow wave.

    /// <summary>Where a small bug's blow lands: 1 arm, 2 leg, 3 the weapon, 4 the head, 0 the body (kills.json wound aim; trenchAim on a man in a trench or dug in, from above).</summary>
    private static readonly BattleData.WoundAim AimBody = new(Body: 1);
    private static int Aim(BattleData.WoundKind wk, bool low, ref Dice d)
    {
        var t = low && wk.TrenchAim is { } ta ? ta : wk.Aim ?? AimBody; var sum = t.Arm + t.Leg + t.Body + t.Head + t.Rifle; if (sum <= 0) return 0; var r = d.Unit() * sum;
        if ((r -= t.Arm) < 0) return 1; if ((r -= t.Leg) < 0) return 2; if ((r -= t.Rifle) < 0) return 3; if ((r -= t.Head) < 0) return 4; return 0;
    }

    /// <summary>A blow that doesn't drop him staggers him: a short push, and he does nothing for <paramref name="seconds"/> (Act.Flinch; MoveAt holds the tick it ends, Move being 0). One thread.</summary>
    private void Stagger(ref Body v, Vector3 dir, float seconds)
    {
        if (seconds <= 0 || v.Move != 0 || v.Killer != 0 || v.KnockUntil != 0 || v.Riding || v.Within >= 0) return; var flat = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z);
        if (flat > 1e-3f && !v.InTrench) { var push = _d.Kills.Wound?.StaggerPush ?? 0.3f; float nx = v.X + dir.X / flat * push, nz = v.Z + dir.Z / flat * push; if (!_g.Stuck(nx, nz) && MathF.Abs(nx) < _g.Half - 2 && MathF.Abs(nz) < _g.Half - 2) { v.X = v.LastX = nx; v.Z = v.LastZ = nz; } }
        v.MoveAt = _tick + Math.Max(1, (int)(seconds * ISimView.TicksPerSecond)); v.Cool = MathF.Max(v.Cool, seconds); v.VX = v.VZ = 0; v.Act = Act.Flinch; v.ActTime = 0;
    }

    /// <summary>A limb torn off a living man who isn't held (B.6): he goes down if he wasn't, the wound is heavy (a medic must carry him in; he never stands at the front), and he bleeds
    /// wound.tornBleed times as fast. Already down: heavy too, and the faster bleed. One thread.</summary>
    private void TornDown(int i, ref Body v)
    {
        if (v.Act == Act.Dead) return; var torn = MathF.Max(1, _d.Kills.Wound?.TornBleed ?? 1);
        if (!v.Down) { v.Hp = MathF.Max(1, MathF.Min(v.Hp, 50)); v.Bleed = _d.People.Bleed * v.Dice.Range(0.7f, 1.3f) / torn; GoesDown(i, ref v); }
        else { v.Bleed = v.Bleed > 0 ? v.Bleed / torn : _d.People.Bleed * v.Dice.Range(0.7f, 1.3f) / torn; v.Stable = false; }
        v.Heavy = true;
    }

    /// <summary>A Biter snaps his weapon in two (PartsLost bit 0): he can't fire or use the bayonet, breaks and runs to his squad, and re-arms at a crate, depot or the ship (Inventory.cs).</summary>
    private void Snapped(int i, ref Body v, in Body a, float at)
    {
        v.PartsLost |= 1; Tally.PartsOff++; var w = Way(a, v.Dice.Range(-60, 60)); _h.Add(new Happening(HappeningKind.PartOff, at, v.Id, a.Id, 0, v.X, v.Z, 1.1f, new Vector3(w.X * 2, 1.5f, w.Z * 2), 1));
        if (v.Role != Role.Crew) { v.Broken = true; v.Target = -1; } v.Burst = 0; v.Reload = 0;
    }

    /// <summary>The charge's bow wave (A.4): each man flies to the side he stood on, throwAside degrees from the bug's heading (keeping some of its forward speed); right under it he is
    /// knocked flat where he stands (Move KnockBase + 4). Dead or alive; the living lie charge.lie seconds.</summary>
    private void ChargeThrows(int i, ref Body v, in Body a, BattleData.ChargeData cd, BattleData.ChargeKind ck, bool under)
    {
        float lx = MathF.Sin(a.Yaw), lz = MathF.Cos(a.Yaw); var aside = (v.X - a.X) * lz - (v.Z - a.Z) * lx; var side = aside >= 0 ? 1 : -1; var w = Way(a, side * cd.ThrowAside);
        if (v.Act == Act.Dead) { Fly(i, w.X, w.Z, under ? 0.5f : ck.KnockSpeed, under ? 5 : ck.KnockUp, 0.1f); return; }
        Knock(i, a, under ? 0.5f : ck.KnockSpeed, under ? 5 : ck.KnockUp, cd.Lie, w.X, w.Z, under ? 4 : -1);
    }

    private void Fear(int squad, float x, float z, float much)
    {
        var s = _squads[squad]; for (var i = s.First; i < s.First + s.Count; i++) { ref var m = ref _b[i]; if (!m.Able) continue; float dx = m.X - x, dz = m.Z - z; if (dx * dx + dz * dz < 30 * 30) m.Nerve -= much; }
    }

    /// <summary><paramref name="cause"/> (v0.1.2): the Death's What, <see cref="ByBolt"/> when a laser bolt killed it (the picture chars it), else 0.</summary>
    private void Kill(int i, Vector3 push, float torn, float at, ushort cause = 0)
    {
        ref var b = ref _b[i]; if (b.Act == Act.Dead) return;
        if (_grabBy >= 0 && b.Side == Side.Humans) { var taken = Grab(i); _grabBy = -1; if (taken == 1) return; } // v0.1.2 (kills W3): held alive until the move's kill beat (BattleSim.Kills.cs)
        b.Act = Act.Dead; b.ActTime = 0; b.Hp = 0; b.VX = b.VZ = 0; b.Up = false; b.Down = false; b.Rushed = false; b.Broken = false; b.LastDeed = _tick; if (b.Carries >= 0) Put(i); b.Load = 0;
        KilledDanger(i, ref b); KilledChrism(i, ref b); KilledCharge(i, ref b); // v0.3.1 (contract): v031-bugmove, v031-medbug, v031-melee (BattleSim.V031.cs)
        if (b.Role == Role.Verger) KilledVerger(i, ref b); else if (b.Role == Role.Mourner) KilledFlyer(i, ref b); else if (b.Role == Role.Snuffer && _w is not null) KilledSnuffer(i, ref b); /* v0.3.10 (contract) */ // v0.3.3 (contract): v033-hill, v033-bomber (BattleSim.V033.cs)
        var aboard = b.Where == WhereIs.Aircraft; /* v0.3.10 (v0310-craft): he died aboard an aircraft: no blood, cry or body on the ground under it */ if (!aboard) _h.Add(new Happening(HappeningKind.Death, at, b.Id, -1, cause, b.X, b.Z, _chrismLift, push, torn)); /* v0.3.1 (v031-medbug): a Medbug killed on a back dies up there */ if (!aboard) Fling(i, push, torn, at); /* Build 4: a blast's dead fly (BattleSim.Thrown.cs) */ if (_burnKill) Burnt(ref b); /* v0.1.2 (kills W3): killed by fire, he plays Burning */ if (!aboard) Bled(i, torn); // Build 5: the dead pour out where they lie, thrown or carried (BattleSim.Liquid.cs)
        if (b.Side == Side.Humans) { var wreck = IsVehicle(i); if (!wreck) Tally.MenLost++; PersonLost(i, wreck); Lost(); /* v0.3.2 (playtest, item 7): a wreck is a vehicle lost, not a person (fast time still stops) */ if (aboard) { OffCraft(ref b); b.Gone = true; } if (b.Riding) { b.Riding = false; b.Carrier = -1; if (b.Where == 4) { b.Where = 0; b.Within = -1; } } if (b.Role == Role.Driver) Thrown(i); Fear(b.Group, b.X, b.Z, i == _squads[b.Group].Leader ? _d.People.LeaderDown : _d.People.MateDown); return; }
        Tally.BugsLost++; var h = _houses[b.Group]; if (_w is not null) { Fallen(i); DiedOnWire(i); /* v0.1.2 (defences W3): the dead press the wire down */ } if (_w is null) { var cell = HeatAt(b.X, b.Z); h.Heat[cell] = MathF.Min(6, h.Heat[cell] + (b.Kind == Hurrier ? 0.14f : 0.5f)); }
        if (b.Role == Role.Beadle) { h.Shock = _tick + (int)(_d.Bugs.Shock * ISimView.TicksPerSecond); h.Accord *= 0.5f; Log(h.I, true, Side.Bugs, Choice.Hesitate, Why.BeadleDead, b.X, b.Z, b.Id); }
        var shell = _d.Shells[b.Shell]; if (shell.Burst > 0) Launch(CrudeBurst, b.X, b.Z, 0.15f + b.Dice.Unit() * 0.3f, i, shell.Burst * (b.Kind == Hurrier ? 0.5f : b.Kind == BierKind ? 6 : 1.6f)); else if (shell.Fire > 0 && b.Dice.Chance(0.3f)) _h.Add(new Happening(HappeningKind.Fire, at, b.Id, -1, 0, b.X, b.Z, 0, default, shell.Fire * _d.Kinds[b.Kind].Radius));
    }

    /// <summary>v0.1.6 (shells): <paramref name="from"/>, where and when an artillery round left its muzzle (<see cref="Muzzle"/>, <see cref="Mouth"/>); default: not drawn in flight.</summary>
    private void Launch(int what, float x, float z, float after, int by, float size = 0, RoundFrom from = default)
    {
        if (_flyN == _fly.Length) { ShellsLost++; return; } _fly[_flyN++] = new Flying { Due = _tick * Dt + after, X = x, Z = z, What = (byte)what, By = by, At = size }; Fired(by, what); /* v0.3.3 (contract; v033-bomber): the track keeps only ours and what is fired */
        if (from.Kind != RoundKind.None) Flies(ref _fly[_flyN - 1], from); // BattleSim.Rounds.cs
    }

    /// <summary>Everything whose time has come bursts.</summary>
    private void Land()
    {
        var now = _tick * Dt; var keep = 0; var n = _flyN; for (var i = 0; i < n; i++) { var f = _fly[i]; if (f.Due > now) { _fly[keep++] = f; continue; } _land[_landN++] = f; }
        _flyN = keep; var m = _landN; _landN = 0;
        for (var i = 0; i < m; i++) { var f = _land[i]; var at = Math.Clamp((f.Due - (now - Dt)) / Dt, 0, 0.99f); if (f.What == SmokeShell) Puff(f, at, _d.Smoke.Seconds); else if (f.What == BugSmoke) Puff(f, at, _d.Spray.SmokeSeconds); else if (f.What == BugGas) Puff(f, at, _d.Spray.GasSeconds, 1); else if (f.What == Resin) Splash(f, at); else if (!LandsMore(f, at)) /* v0.3.2 (contract): orbit's rounds, the Ox's slug (BattleSim.V032.cs) */ Blast(f.X, f.Z, 0.1f, f.What, f.By, -1, at, f.At); }
        Airs(); StepLiquid(); // Build 5: blood and bug juice (BattleSim.Liquid.cs)
    }
    private readonly Flying[] _land = new Flying[2048]; private int _landN;

    /// <summary>A Glue bug's grenade leaves its mouth (a Shot from the bug, so the player sees who threw) and flies: W 0 smoke, 1 gas, 2 HE.</summary>
    private void Lob(in Fx f)
    {
        ref var b = ref _b[f.A]; var s = _d.Spray; float dx = f.X - b.X, dz = f.Z - b.Z, d = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)); var dir = Vector3.Normalize(new Vector3(dx / d, 0.8f, dz / d));
        _h.Add(new Happening(HappeningKind.Shot, f.At, b.Id, -1, 5, b.X + dir.X * 0.8f, b.Z + dir.Z * 0.8f, 1.2f, dir, 30));
        var what = f.W switch { 1 => BugGas, 2 => BugHe, _ => BugSmoke }; Launch(what, f.X, f.Z, s.Fly, f.A, what == BugGas ? s.GasWide : what == BugHe ? s.HeKg : s.SmokeWide, Muzzle(what));
    }

    /// <summary>A Flame bug's gout: a Shot from its mouth, and fire where it lands (P: how hot its shell burns).</summary>
    private void Gout(in Fx f)
    {
        if (f.W == 1) { Torch(f); return; } // our flamer (BattleSim.Flame.cs)
        ref var a = ref _b[f.A]; if (!a.Alive || a.Gone) return; float dx = f.X - a.X, dz = f.Z - a.Z, d = MathF.Max(0.5f, MathF.Sqrt(dx * dx + dz * dz)); var dir = Vector3.Normalize(new Vector3(dx / d, 0.15f, dz / d));
        _h.Add(new Happening(HappeningKind.Shot, f.At, a.Id, f.B < 0 ? -1 : _b[f.B].Id, 6, a.X + dir.X, a.Z + dir.Z, 1.0f, dir, 30)); Burn(f.X, f.Z, f.A, MathF.Max(0.1f, f.P), f.At);
    }

    /// <summary>Fire lands: hurts, presses and frightens men within flame.wide (times how hot), more if they are dug in (fire pours into trenches), and is left burning for flame.burn seconds.</summary>
    private void Burn(float x, float z, int by, float hot, float at)
    {
        var fl = _d.Flame; var r = fl.Wide * hot; var now = _tick * Dt; _h.Add(new Happening(HappeningKind.Fire, at, -1, _b[by].Id, (ushort)Math.Clamp(fl.Burn, 1, 600), x, z, 0, default, r * 2)); var half = _g.Half; int x1 = HashAxis(x + r, half);
        for (var cz = HashAxis(z - r, half); cz <= HashAxis(z + r, half); cz++)
            for (var cx = HashAxis(x - r, half); cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                var i = _hashAt[e].I; ref var b = ref _b[i]; if (b.Side != Side.Humans || !b.Alive || b.Gone || b.Riding) continue; float dx = b.X - x, dz = b.Z - z, d = MathF.Sqrt(dx * dx + dz * dz); if (d > r) continue;
                if (IsVehicle(i)) { ArmourFlame(i, fl.Damage * hot * (1 - 0.4f * d / r), at, by); continue; } // v0.1.2 (armour W4): scorched, and it may catch
                var dmg = fl.Damage * hot * (DugIn(b) || b.InTrench ? fl.DugIn : 1) * (1 - 0.4f * d / r) * b.Dice.Range(0.7f, 1.3f); b.Press = MathF.Min(1.3f, b.Press + fl.Press); b.Nerve -= fl.Nerve;
                _h.Add(new Happening(HappeningKind.Hit, at, b.Id, -1, 255, b.X, b.Z, 1, new Vector3(0, 1, 0), MathF.Min(1, dmg / b.Full))); _burnKill = true; HurtPerson(i, dmg, new Vector3(0, 1, 0), 0.1f, at, 0.6f, 0, _b[by].Side == Side.Bugs ? LossCause.BugFire : LossCause.OwnFire); _burnKill = false;
            } }
        if (_w is not null) { BurnInside(x, z, r, hot, at); FlameWorks(x, z, r, fl.Damage * hot * MathF.Max(0, _d.Flamer.VsBuildings), by, at); } // a port's man burns (BattleSim.War.Garrison.cs); v0.1.1: our buildings in it burn (BattleSim.War.BugRules.cs)
        Air(now); if (_fireN < _fires.Length) _fires[_fireN++] = new Blaze { X = x, Z = z, R = r, Until = now + fl.Burn, Hot = fl.Hot * hot };
    }

    private void Splash(in Flying f, float at)
    {
        var s = _d.Spray; _h.Add(new Happening(HappeningKind.Spray, at, -1, _b[f.By].Id, Resin, f.X, f.Z, 0, default, s.Splash)); ResinBurst(f.X, f.Z); /* v0.1.2 (C0 hook): spotlights blinded (defences W3) */ var half = _g.Half; var r = s.Splash * 2.4f;
        for (var cz = HashAxis(f.Z - r, half); cz <= HashAxis(f.Z + r, half); cz++)
        {
            for (var cx = HashAxis(f.X - r, half); cx <= HashAxis(f.X + r, half);) { var from = Along(cz, ref cx, HashAxis(f.X + r, half), out var to);
            for (var e = from; e < to; e++)
            {
                var i = _hashAt[e].I; ref var b = ref _b[i]; if (b.Side != Side.Humans || !b.Alive) continue; float dx = b.X - f.X, dz = b.Z - f.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d > r) continue;
                if (IsVehicle(i)) { if (d < s.Splash + _d.Kinds[b.Kind].Radius) ArmourSpit(i, f.X, f.Z, s.Damage, at, f.By); continue; } // v0.1.2 (armour W4): from above, onto its top plate
                b.Press = MathF.Min(1.3f, b.Press + s.Press * (1 - d / r)); b.Nerve -= 4 * (1 - d / r); if (d < s.Splash && (PoseHide(i) >= 1 || b.Dice.Chance(PoseHide(i)))) { _h.Add(new Happening(HappeningKind.Hit, at, b.Id, -1, 255, b.X, b.Z, 1, new Vector3(0, -1, 0), s.Damage / b.Full)); HurtPerson(i, s.Damage * b.Dice.Range(0.4f, 1.4f), new Vector3(0, -1, 0), 0, at, 0.8f, 0, LossCause.BugSpit); }
            } }
        }
    }

    /// <summary>Where and how hard a burst is, for each body it reaches.</summary>
    private readonly record struct BurstAt(float X, float Z, float Eye, float Near, float Far, float Damage, float Pen, float Root, float At, int Node, int By, int What, int Struck, bool Inside);

    /// <summary>
    /// A nest deep asleep is left out of the table (BattleSim.Table.cs), so a burst near one looks its bodies up by hand: only nests whose rectangle the burst reaches, so sleepers still cost nothing on a quiet tick.
    /// Which nests have bodies outside the table is noted as the table is made (_asleep), not read from the Hive: a nest woken later in the same tick (stung, or by the once-a-second count) still has its bodies outside until the next.
    /// </summary>
    private void BlastSleepers(in BurstAt u, float r)
    {
        for (var n = 0; n < _houses.Length; n++)
        {
            var h = _houses[n]; if (!_asleep[n] || h.Used == 0 || _box[n].Far(u.X, u.Z, r)) continue;
            for (var i = h.First; i < h.First + h.Count; i++) if (_hashCell[i] < 0 && !_b[i].Riding && !InBuilding(_b[i])) BlastBody(i, u); /* v0.1.2 (rooms W4): residents inside a Warren are reached through its walls (BlastRooms) */
        }
    }

    /// <summary>What a burst does to one body. Inside: the share of it that reaches him inside walls (a bunker, a hospital: BattleSim.War.Garrison.cs); below 0: he is in the open.</summary>
    private void BlastBody(int i, in BurstAt u, float inside = -1)
    {
        ref var b = ref _b[i]; if (!b.Alive || b.Gone) return; var k = _d.Kinds[b.Kind]; float dx = b.X - u.X, dz = b.Z - u.Z, full = MathF.Sqrt(dx * dx + dz * dz); if (b.Role == Role.Mourner) FlyerReach(i, u, ref full); /* v0.3.3 (contract; v033-bomber): a flyer is as far as it is high */ var d = MathF.Max(0, full - k.Radius * 0.7f); if (d > u.Far) return;
        BlastedChrism(i, ref b); // v0.3.1 (contract; v031-medbug): a blast that reaches a clinging Medbug knocks it off (it lets go in its own tick)
        var dug = DugIn(b); var shield = 1f; if (inside >= 0) shield = inside; else if (dug) shield = d < 1.2f ? 0.7f : _d.Builders.DugBlast; else if (b.InTrench) shield = u.Inside && b.Node >= 0 && _g.PathLength(b.Node, u.Node) < 4 ? 1.25f : d < 1.2f ? 0.7f : 0.1f; else if (u.Inside) shield = 0.25f; else if (full > 2 && !_g.Clear(u.X, u.Eye, u.Z, b.X, _s[i].Foot + (_s[i].Head - _s[i].Foot) * 0.6f, b.Z, 0.6f)) shield = 0.12f; if (b.Down || b.Act is Act.TakeCover or Act.Crawl) shield *= 0.6f; /* v0.3.1 (v031-infantry, plan 05 M-d, L3): heads down helps in a trench too */
        HoodShield(i, ref shield); // v0.3.4 (contract; v034-sky): a Sky gun's crew under the hood
        var dir = new Vector3(dx, 1.2f + u.Near * 0.5f, dz) / MathF.Max(1, full); if (b.Side == Side.Humans) { b.Press = MathF.Min(1.4f, b.Press + (1 - d / u.Far) * (b.InTrench || dug ? 0.5f : 1.1f)); if (d < _d.People.ShellNear && (_b[u.By].Side == Side.Humans && u.What < 2 || _b[u.By].Side == Side.Bugs)) b.Nerve -= 5; /* v0.3.1 (v031-infantry, plan 05 M-h): a bug's burst shakes him as ours does */ }
        else { b.Hurt = 1; var h = _houses[b.Group]; if (_w is not null && OursBurst(u.What, u.By)) Stung(h, Nobodys(u.What) ? -1 : u.By); /* v0.3.4 (v034-stores): a Magazine going up points at nobody too */ /* v0.3.2 (contract; v032-field): our mine's burst is ours whoever set it off; it wakes the nest but points at nobody (by: the bug that trod on it, no man of ours: no sighting, no reach, no attack on the belt) */ if ((u.What < 2 || u.What == SalvoRocket || u.What is >= CraftBomb and <= CraftBigBomb /* v0.3.10 (v0310-strike): bombed is shelled */) && h.LastBlast != Tally.Blasts) { if (_tick - h.ShelledAt > 160) h.Shelled = 0; h.ShelledAt = _tick; h.LastBlast = Tally.Blasts; h.Shelled++; } }
        var blast = d < u.Near ? u.Damage * (1 - 0.65f * d / u.Near) * shield : 0; var splinters = d < u.Near ? 0 : u.Damage * 0.34f * (1 - (d - u.Near) / (u.Far - u.Near)) * (1 - (d - u.Near) / (u.Far - u.Near)) * shield; if (i == u.Struck) blast = MathF.Max(blast, u.Damage);
        if (splinters > 0) { if (!b.Dice.Chance(MathF.Min(0.95f, 1.1f * shield * (1 - d / u.Far) * (0.5f + k.Radius * 0.5f)))) splinters = 0; else splinters = MathF.Max(splinters, 30 * shield) * b.Dice.Range(0.6f, 1.6f); }
        if (b.Side == Side.Humans && splinters > 0 && PoseHide(i) < 1 && !b.Dice.Chance(PoseHide(i))) splinters = 0; // Build 5: fragments miss a man lying low more often (BattleSim.Pose.cs)
        if (b.Side == Side.Humans && IsVehicle(i)) { if (blast + splinters > 4) ArmourBlast(i, u, blast, splinters, d); return; } // v0.1.2 (armour W4): the blast and its fragments through the plate into its parts
        if (b.Side == Side.Humans) { var hit = blast + splinters; if (hit > 4) { _h.Add(new Happening(HappeningKind.Hit, u.At, b.Id, -1, 255, b.X, b.Z, 1, dir * 4, MathF.Min(1, hit / b.Full))); if (OursBurst(u.What, u.By)) { Tally.FriendlyHits++; OwnHit(i); /* v0.1.2 (app): records; v0.3.2 (contract): a mine's burst too */ } HurtPerson(i, hit, dir * (3 + 3 * u.Root), blast > b.Full * 2 ? 1 : 0.2f, u.At, _d.People.DownBlast, 0, OursBurst(u.What, u.By) ? LossCause.OwnFire : LossCause.Blasts); } return; } // v0.3.2 (playtest, item 7; contract decision 5): our mines, shells and calls are our own fire
        var sh = _d.Shells[b.Shell]; var face = MathF.Min(k.Top, k.BySide) * sh.Armour; var times = 1f; if (b.Role == Role.Verger) JointBlast(i, b, u, ref face, ref times); /* v0.3.3 (contract; v033-hill): its face by angle, the joint */ else if (b.Role == Role.Snuffer && _w is not null) Bladders(i, b, MathF.Atan2(-dx, -dz), ref times); /* v0.3.10 (v0310-rocket-bug) */ blast *= Math.Clamp(1.15f - 0.09f * face, 0.35f, 1); splinters *= Math.Clamp(0.5f + (u.Pen * (1 - 0.5f * d / u.Far) - face) * 0.5f, 0, 1); var all = (blast + splinters) * times; if (all < 1) return; var share = all / b.Full; var angle = Angle(b.Yaw, MathF.Atan2(-dx, -dz));
        var part = PartHit(ref b, angle, false, ref b.Dice); _h.Add(new Happening(HappeningKind.Hit, u.At, b.Id, -1, (ushort)part, b.X, b.Z, k.Height * 0.5f, dir * (3 + 3 * u.Root), MathF.Min(1, share)));
        var parts = Math.Min(5, (int)(share * 3.2f + b.Dice.Unit())); for (var p = 0; p < parts; p++) { var q = p == 0 ? part : b.Dice.Below(11); if ((b.PartsLost & 1 << q) == 0 && (q != 11 || b.Hp <= all)) Off(ref b, q, dir * (4 + 4 * u.Root), u.At); }
        Spilled(b, all); b.Hp -= Mighty(all, b.Hp); if (b.Hp <= 0 && !Spared(ref b)) { Tally.ByBlast++; Earned(Nobodys(u.What) ? -1 : u.By, b.Kind); /* v0.3.4 (v034-stores): a Magazine's dead are nobody's kills */ Kill(i, dir * (4 + 4 * u.Root), Math.Clamp(blast / b.Full * 0.6f, 0.1f, 1), u.At); FarKilled(i, u); /* v0.3.3 (contract; v033-bomber): killed from far off teaches "sky" */ } else HitDanger(b); // v0.3.1 (v031-bugmove, 03 B.1)
    }

    /// <summary>A burst: torn close by, splinters further out, both stopped by earth. Digs a hole if it is big enough.</summary>
    private void Blast(float x, float z, float up, int what, int by, int struck, float at, float size = 0)
    {
        var (kg, damage, pen) = what switch { Howitzer when size > 0 => (size, _d.Howitzer.Damage * MathF.Sqrt(size / MathF.Max(0.1f, _d.Howitzer.Kg)), _d.Howitzer.Pen), Howitzer => (_d.Howitzer.Kg, _d.Howitzer.Damage, _d.Howitzer.Pen), Mortar => (_d.Mortar.Kg, _d.Mortar.Damage, _d.Mortar.Pen), Grenade => (_d.Grenade.Kg, _d.Grenade.Damage, _d.Grenade.Pen), Rocket => (_d.Launcher.Kg, _d.Launcher.Damage, _d.Launcher.Pen), SalvoRocket => (_d.Salvo?.Kg ?? 3, _d.Salvo?.Damage ?? 600, _d.Salvo?.Pen ?? 4), _ => MoreBlast(what, size) }; /* v0.3.2 (contract): mines, orbit (BattleSim.V032.cs) */ // Build 5: the Sower's rocket (weapons.json salvo)
        Tally.Blasts++; if (_w is not null) { Fought(x, z); _w.Squares.Heat(x, z, _tick + 200); } _h.Add(new Happening(HappeningKind.Blast, at, _b[by].Id, struck >= 0 ? _b[struck].Id : -1, (ushort)what, x, z, up, Vector3.UnitY, kg)); var root = MathF.Cbrt(kg); var near = _d.Burst.Near * root; var far = _d.Burst.Far * root; /* v0.3.1 (v031-infantry, plan 05 H2): weapons.json burst, shared with the men's danger rings */ var ground = _g.Walk(x, z); var node = _g.NodeOn(x, z); var inside = node != Footing.Nowhere && _g.TrenchDistance(x, z, out _) < 0.85f;
        var eye = ground + MathF.Max(0.5f, up); var half = _g.Half; var r = far + 4; int x0 = HashAxis(x - r, half), x1 = HashAxis(x + r, half); var u = new BurstAt(x, z, eye, near, far, damage, pen, root, at, node, by, what, struck, inside); _blasting = true; // only a burst's dead are thrown (BattleSim.Thrown.cs)
        for (var cz = HashAxis(z - r, half); cz <= HashAxis(z + r, half); cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++) BlastBody(_hashAt[e].I, u); }
        if (_w is not null) { BlastSleepers(u, r); BlastInside(u, r); BlastUnder(u, r); /* v0.3.3 (contract; v033-pit): a Lych under its lid */ } _blasting = false; // only a burst's dead are thrown (BattleSim.Thrown.cs)
        // Build 4 contract (critic 3.1): everything that explodes calls Blast and nothing else, and Blast runs these in this order after the damage and kills above.
        CraterAt(x, z, kg, root, inside, at);         // the ground track (Battle/BattleSim.Crater.cs): obeys the floor
        ThrowNear(u, r);                              // the blast-rules track (Battle/BattleSim.Thrown.cs): lying corpses thrown again
        if (_w is not null) BlastCraft(x, z, near, far, damage); // v0.3.10 (v0310-craft): our aircraft that stand on the ground
        if (_w is not null) BlastWalls(x, z, damage * BlastVs(what), pen, near, by, at); // v0.1.1: times what burst's vsBuildings (BattleSim.War.BugRules.cs)
    }
}
