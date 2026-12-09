namespace Dirtside.Sim.Battle;

// Build 5 (item 1, liquid-sim): bodies pour blood and bug juice onto the shared Earth's liquid (Earth/Liquid.cs), which is stepped here every liquid.stepEvery ticks.
// Sources: a hit spills at once (Spilled, from Fight.cs), the dead pour out over liquid.bleedSeconds (torn: tornSeconds) where they lie, thrown or carried
// (Bled, from Kill), and the living who bleed pour as they lie or walk: found by looking over the bodies in this step, so Men.cs and Bugs.cs stay as they are.
public sealed partial class BattleSim
{
    /// <summary>Litres a man holds: hitLitres are counted for him, bigger bodies spill in proportion.</summary>
    private const float ManLitres = 5;

    /// <summary>Once a tick, after the bursts: every liquid.stepEvery ticks the liquid takes what the bleeding pour, dries where fires burn, and runs. Only on a field with an Earth.</summary>
    private void StepLiquid()
    {
        if (_field.Land is not { } e) return; var l = e.Liquid; var r = _d.Liquid; l.Rules = r; l.Built ??= _g.Stuck; /* nothing soaks under a building (made once, again after a load) */ var every = Math.Max(1, r.StepEvery); if (_tick % every != 0) return; var dt = every * Dt;
        if (r.Pour > 0) Bleeders(l, dt);
        foreach (ref var p in l.Pourers) { if ((uint)p.Body >= (uint)_b.Length) continue; ref var b = ref _b[p.Body]; if (b.Id != p.Id) continue; if (b.Gone) { p.Left = 0; continue; } p.X = b.X; p.Z = b.Z; } // carried home or rotted away: no more
        l.Cool(); for (var c = 0; c < _fireN; c++) l.Heat(_fires[c].X, _fires[c].Z, _fires[c].R);
        l.Step(dt, _crew);
    }

    /// <summary>The living who bleed: a man down and not yet bandaged loses half his blood over the seconds he has (people.bleed); a bandaged heavy wound bleeds out slowly (medics.heavyBleed);
    /// a bug or a man still standing with a torn-off limb, in proportion to the health he loses. Inside a building or a truck nothing reaches the ground.</summary>
    private void Bleeders(Liquid l, float dt)
    {
        var r = _d.Liquid;
        for (var i = 0; i < _b.Length; i++)
        {
            ref var b = ref _b[i]; if (b.Gone || !b.Alive || b.Within >= 0 || b.Riding) continue; var k = _d.Kinds[b.Kind]; if (k.Litres <= 0) continue; float rate;
            if (b.Side == Side.Humans && b.Down) { if (b.Asleep) continue; rate = !b.Stable ? 0.5f / MathF.Max(1, _d.People.Bleed) : b.Heavy ? 0.5f / MathF.Max(1, _d.Medics.HeavyBleed) : 0; }
            else rate = b.Bleed > 0 ? b.Bleed / MathF.Max(1, b.Full) : 0;
            if (rate <= 0) continue; var fluid = k.Fluid(); if (fluid < 0) continue; l.Pour(b.X, b.Z, k.Litres * r.Pour * MathF.Min(1, rate) * dt, (byte)fluid);
        }
    }

    /// <summary>For the picture and the panels (BuildingNow.Flooded): a dug work of ours (trench, bank's ditch, foxhole) with any of its dug length flooded, looked at every 2 m.</summary>
    private bool FloodedWork(Structure s)
    {
        if (_field.Land is not { } e || !e.Liquid.Any || !Covers(s) || !KindOf(s).Does.IsDug()) return false; var a = LineStart(s); var dir = Along(s); var far = s.Laid > 0 ? s.Laid : s.Long; // round 2 fix: a foxhole being dug, its scoop
        for (var t = 0f; t <= far; t += 2) { var p = a + dir * t; if (_g.Flooded(p.X, p.Y)) return true; } return false;
    }

    /// <summary>A wound spills at once: liquid.hitLitres for a hit that takes a man's whole health, bigger bodies in proportion to the litres they hold.</summary>
    private void Spilled(in Body b, float damage)
    {
        if (_field.Land is not { } e || damage <= 0) return; var k = _d.Kinds[b.Kind]; var fluid = k.Fluid(); if (fluid < 0 || k.Litres <= 0 || b.Riding || b.Within >= 0) return; var r = _d.Liquid;
        e.Liquid.Pour(b.X, b.Z, r.HitLitres * r.Pour * MathF.Min(1, damage / MathF.Max(1, b.Full)) * k.Litres / ManLitres, (byte)fluid);
    }

    /// <summary>The dead pour out where they lie (followed when thrown or carried): their litres times liquid.pour, over liquid.bleedSeconds, or tornSeconds when torn apart.</summary>
    private void Bled(int i, float torn)
    {
        if (_field.Land is not { } e) return; ref var b = ref _b[i]; var k = _d.Kinds[b.Kind]; var fluid = k.Fluid(); if (fluid < 0 || k.Litres <= 0 || b.Within >= 0) return; var r = _d.Liquid; if (r.Pour <= 0) return;
        e.Liquid.Bleed(i, b.Id, b.X, b.Z, k.Litres * r.Pour, torn >= 0.3f ? r.TornSeconds : r.BleedSeconds, (byte)fluid);
    }
}
