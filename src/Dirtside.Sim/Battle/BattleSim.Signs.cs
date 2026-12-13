namespace Dirtside.Sim.Battle;

// v0.3.9 (v039-signs, issue 41, N7): squads that look alive, in a war. G1: the one word over a squad. G8: behind low cover a man waits ducked between his bursts, rises to fire, fires over the
// top blind when pressed, and leans out at a building's corner for a bug he can't see from where he stands. G15: the sergeant's hand signal when an order comes, and glances at him in quiet.
// Numbers: tactics.json "signs". Fidgets and weapon checks are the picture's alone (Crowd/CrowdLife.cs).
public sealed partial class BattleSim
{
    partial void SquadWord(Squad q, ref SquadStatus status)
    {
        if (q.Trade is Trade.Workers) return; int men = 0, broken = 0, pinned = 0, down = 0; var press = 0f; var rout = false; var g = _d.Signs; var most = _d.People.Pinned;
        if (q.Band != q.I) Count(q); else for (var k = 0; k < Infantry; k++) if (_squads[k].Band == q.I) Count(_squads[k]);
        void Count(Squad s)
        {
            rout |= s.Routed && (s.RoutLeg is 1 or 2 || s.Forced);
            for (var i = s.First; i < s.First + s.Count; i++)
            {
                ref readonly var b = ref _b[i]; if (!b.Alive || b.Gone || b.Side != Side.Humans) continue; men++; if (b.Down) { down++; continue; } press += b.Press; if (b.Broken) broken++; else if (b.Press > most && b.Act == Act.TakeCover) pinned++;
            }
        }
        if (men == 0) return; var many = MathF.Max(1, g.Most * men);
        status = rout ? SquadStatus.Routed : broken >= many ? SquadStatus.Broken : pinned >= many ? SquadStatus.Pinned : down > 0 ? SquadStatus.Wounded : press / men > g.UnderFire * most ? SquadStatus.UnderFire : SquadStatus.None;
    }

    /// <summary>He has a bug to shoot at and stands behind low cover, or leans at a corner (Men.cs). True: done here. His rate of fire is the same as ever: what was a pause at his sights
    /// is spent with his head down.</summary>
    private bool FromCover(int i, ref Body b, BattleData.Weapon w, FxList fx)
    {
        var g = _d.Signs; if (b.LeanSide != 0) { Leaning(i, ref b, w, fx); return true; } if (b.Where is not (1 or 2) || b.InTrench) return false;
        var blind = b.Press > g.BlindFrom * _d.People.Pinned;
        if (b.Burst <= 0 && b.Cool > 0)
        {
            ref var s = ref _s[b.Target]; b.AimYaw = b.Yaw = Turn(b.Yaw, MathF.Atan2(s.X - b.X, s.Z - b.Z), 6 * Dt); if (b.Act is Act.Fire or Act.BlindFire && b.ActTime <= 0.35f) return true; // his last shot is still seen
            if (blind || b.Cool > g.Rise + (b.Act == Act.TakeCover ? 0 : g.Duck)) Do(ref b, Act.TakeCover); else Do(ref b, b.Act is Act.TakeCover or Act.PopUp ? Act.PopUp : Act.Aim); return true; // a pause too short to duck in: he stays at his sights
        }
        if (!blind) return false; b.Blind = true; var act = b.Act; var since = b.ActTime; ShootFrom(i, ref b, w, fx, b.X, b.Z, float.NaN); b.Blind = false; As(ref b, Act.BlindFire, act, since); return true;
    }

    /// <summary>What ShootFrom made of him, shown as this act (which keeps its own clock).</summary>
    private static void As(ref Body b, Act shown, Act act, float since) { if (b.Act is not (Act.Aim or Act.Fire)) return; b.Act = shown; b.ActTime = act == shown ? since : 0; }

    private (float X, float Z) LeanAt(in Body b, float yaw, int side) { var l = side * _d.Signs.Lean; return (b.X - MathF.Cos(yaw) * l, b.Z + MathF.Sin(yaw) * l); } // he looks along (sin, cos): his right is (-cos, sin)

    private void Leaning(int i, ref Body b, BattleData.Weapon w, FxList fx)
    {
        ref var s = ref _s[b.Target]; var side = b.LeanSide == 2 ? 1 : -1; var (x, z) = LeanAt(b, MathF.Atan2(s.X - b.X, s.Z - b.Z), side); var act = b.Act; var since = b.ActTime;
        ShootFrom(i, ref b, w, fx, x, z, float.NaN); As(ref b, side > 0 ? Act.LeanRight : Act.LeanLeft, act, since);
    }

    /// <summary>Look found a bug in range that he can't see from his place: at a building he leans out to the side from which he can (at most four looks, for the one bug he likes best).</summary>
    private void LeansOut(ref Body b, float eye, int t)
    {
        if (t < 0 || b.Where is not (2 or 5) /* v039-temper: behind rubble, a carcass or a bank too */ || b.InTrench || b.Riding || b.Role == Role.Flamer) return; ref var s = ref _s[t]; if (s.InTrench) return; var yaw = MathF.Atan2(s.X - b.X, s.Z - b.Z); var mid = (s.Foot + s.Head) * 0.5f;
        for (var side = 1; side >= -1; side -= 2)
        {
            var (x, z) = LeanAt(b, yaw, side); if (!_g.Clear(b.X, eye, b.Z, x, eye, z) || !_g.Clear(x, eye, z, s.X, mid, s.Z) || _cloudN > 0 && Smoked(x, z, s.X, s.Z)) continue; b.Target = t; b.AimAt = 0.5f; b.LeanSide = (byte)(side > 0 ? 2 : 1); return;
        }
    }

    /// <summary>An order has just come and nothing presses: the sergeant passes it on by hand before he goes.</summary>
    private bool Signals(int i, ref Body b, Squad q)
    {
        if (AskWaves(b, q)) { Move(i, ref b, 0, 0, false); b.Up = false; b.Burst = 0; Do(ref b, Act.Signal); return true; } // v0310-asks: he asks for an aircraft (BattleSim.War.Asks.cs)
        if (i != q.Leader || q.ToldBy == 0 || _tick - q.Since >= _d.Signs.Signal * ISimView.TicksPerSecond || _tick < q.Since || q.Near > 0 || b.Threat >= 0 || b.Press > _d.Signs.UnderFire * _d.People.Pinned || q.Carried || q.Enter >= 0 || b.Carries >= 0 || b.Load != 0 || b.Climb > 0 || q.Able < 2) return false;
        if (OutOfCover(b) && b.Pose != BodyPose.Stand && b.Act != Act.Signal) return false; Move(i, ref b, 0, 0, false); b.Up = false; b.Burst = 0; Do(ref b, Act.Signal); return true;
    }

    /// <summary>In quiet a man looks round at his sergeant now and then, never further than a look over the shoulder; else along his own side to watch.</summary>
    private float Glance(int i, in Body b, Squad q, float yaw)
    {
        var g = _d.Signs; if (_w is null || g.Glance <= 0 || q.Near + q.Crowd + q.Heard > 0 || q.Leader < 0 || q.Leader == i || !_s[q.Leader].Alive) return yaw; var every = Math.Max(1, (int)(g.Glance * ISimView.TicksPerSecond)); if ((_tick + i * 97) % every >= g.GlanceFor * ISimView.TicksPerSecond) return yaw;
        ref readonly var l = ref _s[q.Leader]; float dx = l.X - b.X, dz = l.Z - b.Z; if (dx * dx + dz * dz is < 1 or > 900) return yaw; return yaw + Math.Clamp(Angle(yaw, MathF.Atan2(dx, dz)), -0.9f, 0.9f);
    }
}
