namespace Dirtside.Sim.Battle;

// v0.1.2 (defences W3; B10 2 with the owner's decisions, EXEC012 0 and the brief). Night in the rules, from the one clock (DayTime, IWar.Night):
// - Our soldiers see less: at full night a man picks out a bug at night.sight of his day sight (0.4: 150 m becomes 60 m); dusk and dawn blend with the clock's own smooth step.
// - Light gives our men their day reach back, but only where an eye already has line of sight: a spotlight's pool, a fire (night.fireLights times its size), a blast's flash
//   (night.flash seconds). A shining pool is itself an eye: what stands in it is watched with nobody near (its crew sees what it lights), so spotlights spot for the guns.
// - No glow-ground bonus: the same everywhere (board q35). Bugs see the same by night as by day, except the ranged bugs (the Glue bug, the Flame bug), whose sight is
//   night.rangedSight times as long at night (no "bugs see our lights from far": dropped).
// - The Hive is bolder at night (night.bold), with only what it knows (BattleSim.War.HiveProbe.cs Believed).
// The lit places are a fixed list of at most night.mostLit circles, made again twice a second just before the eyes look (StepSight). Nothing is allocated.
public sealed partial class BattleSim
{
    /// <summary>How dark it is this tick (0 day .. 1 full night) and the share of their day sight our men have now; worked out once a tick (StepDefences).</summary>
    [Save.Made("worked out from the clock each tick")] private float _dark, _sightNow = 1;

    /// <summary>The kinds of lit place: a spotlight's pool (an eye of its own), a fire, a blast's flash.</summary>
    private const byte LitPool = 0, LitFire = 1, LitFlash = 2, LitFlare = 3; // v0.3.2 (v032-field, G16): a flare hanging over the ground (BattleSim.War.Flares.cs)
    private const int MostLitCap = 1280;
    [Save.Made("made again twice a second from the lights, fires and flashes")] private readonly float[] _litX = new float[MostLitCap], _litZ = new float[MostLitCap], _litR = new float[MostLitCap];
    [Save.Made("made again with the circles")] private readonly byte[] _litKind = new byte[MostLitCap];
    [Save.Made("made again with the circles")] private int _litN, _poolN;

    /// <summary>Once a tick, before anyone looks: the night and our men's share of sight now.</summary>
    private void NightNow() { _dark = Night; var s = Math.Clamp(Nd.Sight, 0, 1); _sightNow = 1 + (s - 1) * _dark; }

    /// <summary>How far our men pick out a bug now: their day sight times the night's share (outside a war or by day, all of it).</summary>
    private float NightReach(float daySight) => _w is null ? daySight : daySight * _sightNow;

    /// <summary>Twice a second, before the eyes: every lit circle, pools first (so <see cref="InPool"/> reads only those). One thread.</summary>
    private void MakeLit()
    {
        _litN = _poolN = 0; if (_w is null || Book is not { } bk) return; var most = Math.Clamp(Nd.MostLit, 0, MostLitCap); var pool = MathF.Max(1, Ld.Pool) * 0.5f;
        for (var k = 0; k < DefenceBook.Places && _litN < most; k++) if (bk.LightOwner[k] != 0 && bk.Shines[k]) Lit(bk.PoolX[k], bk.PoolZ[k], pool, LitPool);
        CoverLit(most); /* v0.3.10 (v0310-cover): a Billygoat's crew over their circle, by night its lamp (BattleSim.War.CraftCoverGuns.cs) */ _poolN = _litN; if (_dark <= 0.001f) return; // by day nothing else is needed: everybody sees his whole reach
        var now = _tick * Dt; var times = MathF.Max(0, Nd.FireLights); for (var c = 0; c < _fireN && _litN < most; c++) if (_fires[c].Until > now) Lit(_fires[c].X, _fires[c].Z, _fires[c].R * times, LitFire);
        for (var f = 0; f < DefenceBook.MostFlashes && _litN < most; f++) if (bk.FlashUntil[f] > _tick) Lit(bk.FlashX[f], bk.FlashZ[f], bk.FlashR[f], LitFlash);
        FlareLit(most); // v0.3.2 (v032-field, G16)
        StripLit(most); // v0310-strip: the lamps along an airstrip something rolls on (BattleSim.War.AirstripAsk.cs)
    }
    private void Lit(float x, float z, float r, byte kind) { if (r <= 0) return; _litX[_litN] = x; _litZ[_litN] = z; _litR[_litN] = r; _litKind[_litN++] = kind; }

    /// <summary>Whether light falls on x, z now (a pool, a fire, a flash). Any thread: reads only.</summary>
    private bool LitAt(float x, float z) { for (var c = 0; c < _litN; c++) { float dx = x - _litX[c], dz = z - _litZ[c]; if (dx * dx + dz * dz <= _litR[c] * _litR[c] && _litKind[c] != LitCrew /* v0310-cover: eyes, no light */) return true; } return false; }

    /// <summary>Whether a shining spotlight's pool lights x, z now: an eye of our own there. Any thread: reads only.</summary>
    private bool InPool(float x, float z) { for (var c = 0; c < _poolN; c++) { float dx = x - _litX[c], dz = z - _litZ[c]; if (dx * dx + dz * dz <= _litR[c] * _litR[c] && !CrewBlind(c, x, z) /* v0310-cover */) return true; } return false; }

    /// <summary>Whether a man of ours at distance d sees what stands at x, z, as far as the dark goes (line of sight is asked apart): within his reach now, or in light.</summary>
    private bool NightSees(float d, float daySight, float x, float z) => _w is null || _dark <= 0.001f || d <= daySight * _sightNow || LitAt(x, z);

    /// <summary>A blast lights the night round it for night.flash seconds (BlastWalls, one thread).</summary>
    private void Flash(float x, float z, float r)
    {
        if (Book is not { } bk || Nd.Flash <= 0) return; var f = bk.FlashNext; bk.FlashNext = (f + 1) % DefenceBook.MostFlashes; bk.FlashX[f] = x; bk.FlashZ[f] = z; bk.FlashR[f] = MathF.Max(4, r); bk.FlashUntil[f] = _tick + Math.Max(1, (int)(Nd.Flash * ISimView.TicksPerSecond));
    }

    // The Hive's eyes (hive.eyes round each nest): a nest with a ranged bug sees night.rangedSight times as far at night (BattleSim.War.HiveHand.cs SeerOf).

    /// <summary>How far a bug sees now (its kind's sight; the ranged bugs further at night).</summary>
    private float BugSight(in Body b) { var s = _d.Kinds[b.Kind].Sight; return b.Role is Role.Censer or Role.Taper && _dark > 0.001f ? s * (1 + (MathF.Max(1, Nd.RangedSight) - 1) * _dark) : s; }
}

public sealed partial class BattleSim
{
    /// <summary>v0.1.2 (defences W3; 3-hour run issue 3): a nest with no fighters left stands where its carriers are (its middle), so its place and sign never freeze where the fighters fell.</summary>
    private void CarriersMiddle(Household h)
    {
        float x = 0, z = 0; var n = 0; for (var i = h.First; i < h.First + h.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Gone) continue; x += b.X; z += b.Z; n++; } if (n > 0) { h.X = x / n; h.Z = z / n; }
    }
}
