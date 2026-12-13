namespace Dirtside.Sim.Battle;

// v0.1.2 (economy W1; the owner's board answers, 6 Dec late; EXEC012 questions 1 and 3). POPULATION IS A CAP.
// Homes raise the limit: each standing home adds its row's beds (Home 6, Bunkhouse 24, Block 72 after Steel), and the ship's population.shipBeds bunks count too; never past
// population.most. Everything of ours that lives counts against it: labourers, soldiers, Engineers, gun crews, officers, drivers. A make (and a works raising a vehicle, and a gun
// pit when it is paid) needs room for its row's "pop" under the cap, or it is refused with "Needs homes". Room is held from when it is paid until its men stand there.
// Losing homes lowers the cap: nobody dies, you just can't make more. Troops are made at the ship as before; they never use up labourers. One thread; nothing allocated.
public sealed partial class BattleSim
{
    internal const string NeedsHomes = "Needs homes";

    /// <summary>The men a make raises: a rifle squad tactics squads.size, Engineers crews.engineers, a Plough crews.plough, the Sower crews.sower, a made-up squad its makeup (0: none).</summary>
    internal int MenOf(Made made) => made switch
    {
        Made.Squad => _d.Squads.Size, Made.Engineers => _d.Crews.Engineers, Made.MedicTeam => _d.Crews.Medics, Made.Plough => _d.Crews.Plough, Made.Sower => _d.Crews.Sower,
        Made.ClearingSquad => Array.Find(_d.Makes, m => m.Made == Made.ClearingSquad)?.Makeup?.Length ?? 8, _ => 0,
    };

    /// <summary>The population cap: the ship's bunks while it stands, and the beds of every standing home of ours, at most population.most.</summary>
    internal int PopCap()
    {
        if (_w is not { } w) return 0; var n = w.Ship.Ruin ? 0 : Math.Max(0, _d.Population.ShipBeds); foreach (var s in w.Buildings) if (s.Side == Side.Humans && s.Stands && (KindOf(s).Does == Purpose.Home || KindOf(s).Beds > 0) /* v0.3.4 (contract; v034-garrison): any row with beds */) n += Math.Max(0, KindOf(s).Beds);
        return Math.Min(n, Math.Max(0, _d.Population.Most));
    }

    /// <summary>Everything of ours alive now: every man in every squad, crew and gang, the labourers and the drivers.</summary>
    internal int PopUsed()
    {
        if (_w is not { } w) return 0; var n = 0; var end = Math.Min(FirstBug, _b.Length); var first = FirstTruck;
        for (var i = 0; i < end; i++)
        {
            ref var b = ref _b[i]; if (b.Side != Side.Humans || b.Act == Act.Dead || b.Gone) continue;
            if (b.Role == Role.Driver && (uint)(i - first) < TruckSlots && w.Rides[i - first] is { } r && (r.Armed || r.Plough || r.GunTank || r.BattleTank || r.Thatch /* v0.3.4 (v034-thatch) */)) continue; // a vehicle with a crew counts its crew (its row's pop); only the transport's driver counts himself
            n++;
        }
        return n + CraftCrews(); // v0.3.10 (v0310-craft): those who fly our aircraft are no bodies
    }

    /// <summary>Room held for what is paid and not yet standing: the make going on at the ship, a gun pit paid and still being built, a vehicle a works is raising.</summary>
    internal int PopReserved()
    {
        if (_w is not { } w) return 0; var n = 0; var ship = w.Ship; if (!ship.Ruin && ship.Paid && Head(ship, false) is var at and >= 0) n += Math.Max(0, _d.Makes[ship.Queue[at]].Pop);
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || s.Ruin) continue; var d = KindOf(s);
            if (s != ship && s.Stands && s.Paid && HasLine(d) && Head(s, false) is var made and >= 0) n += Math.Max(0, _d.Makes[s.Queue[made]].Pop); // v0.3.4 (contract; v034-garrison): every line building's paid head
            if (d.Does is Purpose.Gun or Purpose.SkyGun or Purpose.GunNest /* v0.3.4 (contract; v034-sky) */ && !s.Waiting && s.Built < 1) n += Math.Max(0, d.Pop); else if (d.Does == Purpose.Works && s.Stands && s.Recipe >= 0 && s.Work > 0 && _d.Recipes[s.Recipe].Raises is not null) n += Math.Max(0, _d.Recipes[s.Recipe].Pop);
        }
        return n;
    }

    /// <summary>n more fit under the population cap now.</summary>
    internal bool PopRoom(int n) => n <= 0 || PopUsed() + PopReserved() + n <= PopCap();

    /// <summary>The Sower's and the Construction Vehicle's crews when they are raised (their room was held while they were made). False, with "Needs homes", when they don't fit.</summary>
    internal bool TakePeople(int n, out string why) { why = PopUsed() + n <= PopCap() || n <= 0 ? "" : NeedsHomes; return why.Length == 0; }

    /// <summary>Labourers with nothing to do now (resting, waiting by a home or depot).</summary>
    internal int IdleWorkers() { if (_w is null) return 0; var n = 0; for (var u = 0; u < WorkerSlots; u++) if (FreeHand(u)) n++; return n; }

    /// <summary>v0.1.2 (economy W1; B17 section 4: the Clearing squad): a squad made from a makeup in data, one entry a man in order: "role" or "role:kit" (war.json makes "makeup").
    /// A kit with a swap gives its role (the short gun); one without gives its things (grenade baskets). Unknown roles and kits leave the man as he was raised.</summary>
    private void MadeUp(Squad q, string[] makeup)
    {
        for (var m = 0; m < makeup.Length && m < q.Count; m++)
        {
            ref var b = ref _b[q.First + m]; if (b.Act == Act.Dead) continue; var e = makeup[m]; var c = e.IndexOf(':'); var role = c < 0 ? e : e[..c]; var kit = c < 0 ? null : e[(c + 1)..];
            if (Enum.TryParse<Role>(role, true, out var r) && r != b.Role) Become(ref b, r);
            if (kit is not null && Array.FindIndex(_d.Kits, k => k.Name == kit) is var k and >= 0 and < 16) { b.Kit |= (ushort)(1 << k); Carry(ref b, _d.Kits[k]); }
        }
    }
}
