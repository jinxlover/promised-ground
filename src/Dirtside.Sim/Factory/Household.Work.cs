namespace Dirtside.Sim.Factory;

public sealed partial class Household
{
    private readonly float[] _idle; private readonly HashSet<int> _claimed = [];
    /// <summary>Share of its time each trade found nothing to do, lately.</summary>
    public float Idleness(int trade) => _idle[trade];

    private void Think(ref Bug b, ref BodyView v, Trade t)
    {
        if (Carry(ref b, ref v, t)) return; if (b.Task is Task.Cut or Task.Melt or Task.Tend or Task.Rear or Task.Open or Task.Build or Task.Pave) { if (Labour(ref b, ref v, t)) return; }
        LetGo(ref b); if (v.Load.Any) { PutBack(ref b, ref v); return; }
        if (b.Hunger >= 1 || b.Hunger > 0.6f && Chambers[b.Chamber].Is("larder")) { if (Eat(ref b, ref v)) return; }
        if (b.Tired > 1000) { Rest(ref b, ref v, t); return; }
        if (t.Fights && b.OnDuty) { if (Guard(ref b, ref v)) return; }
        var work = t.Works switch
        {
            At.Seam => Cut(ref b, ref v), At.Hearth => Stand(ref b, "hearth", Task.Melt), At.Garden => Stand(ref b, "garden", Task.Tend), At.Nursery => Nurse(ref b, ref v), At.Turning => Fetch(ref b, ref v) || Stand(ref b, "turning_place", Task.Open), At.Build => Mason(ref b, ref v, t), At.Drum => Call(ref b, ref v),
            At.Guard => Guard(ref b, ref v), At.Pour => Haul(ref b, ref v, t, true), _ => Haul(ref b, ref v, t, false),
        };
        if (work) { b.Idle = 0; return; }
        // Nobody stands about while somebody else could use a back: every trade with a free one carries.
        if (t.Works != At.Haul && t.Works != At.Pour && t.Carry > 0 && Haul(ref b, ref v, t, false)) { b.Idle = 0; return; } Rest(ref b, ref v, t);
    }

    private void LetGo(ref Bug b)
    {
        if (b.Task == Task.Fetch) { Chambers[b.From].Promised[b.Item] -= b.Amount; Chambers[b.To].Coming[b.Item] -= b.Amount; } else if (b.Task == Task.Bring && b.To >= 0) Chambers[b.To].Coming[b.Item] -= b.Amount;
        if (b.Task is Task.Cut or Task.Melt or Task.Tend or Task.Rear or Task.Open or Task.Build or Task.Guard && b.Slot >= 0) { var c = Chambers[b.Goal]; if (b.Slot < c.Post.Length && c.Post[b.Slot] == b.Body) { c.Post[b.Slot] = -1; c.Standing--; } }
        if (b.Task == Task.Lift && b.Corpse >= 0) { _claimed.Remove(b.Corpse); if (World.Bodies.Here(b.Corpse)) World.Bodies.Of(b.Corpse).Carrier = -1; } b.Task = Task.Idle; b.Slot = b.From = b.To = b.Corpse = -1;
    }
    private bool Take(ref Bug b, Chamber c, Task task)
    {
        for (var k = 0; k < c.Post.Length; k++) if (c.Post[k] < 0) { c.Post[k] = b.Body; c.Standing++; b.Slot = k; b.Task = task; b.Item = 0; GoTo(ref b, c.Index, true, k); return true; }
        return false;
    }

    // ---- eating, resting ----
    private bool Eat(ref Bug b, ref BodyView v)
    {
        var best = -1; var bd = 1e9f; foreach (var c in Chambers) if (c.Has[_sap] - c.Promised[_sap] > 0 && (c.Is("larder") || c.Is("garden"))) { var d = Far(b.Chamber, c.Index) * (c.Is("larder") ? 1 : 1.6f); if (d < bd) { bd = d; best = c.Index; } }
        if (best < 0) return false; if (best != b.Chamber) { b.Task = Task.Eat; GoTo(ref b, best, false); return true; }
        var n = Math.Max(1, (int)b.Hunger); n = Chambers[best].Take(_sap, n); Ledger.Eaten[_sap] += n; b.Hunger -= n; b.Task = Task.Rest; Do(ref v, Act.Feed); b.Timer = 8 + 4 * _d.Unit(); return true;
    }
    private void Rest(ref Bug b, ref BodyView v, Trade t)
    {
        b.Task = Task.Rest; if (b.Tired > 1000) { b.Tired = 0; var m = t.Fights ? Pick("muster", b.Body) : -1; if (m < 0) m = Pick("larder", b.Body); if (m >= 0) { b.Tired = -_d.Range(60, 130); if (Chambers[m].Is("larder")) LieDown(ref b, m); else GoTo(ref b, m, true, b.Body % Chambers[m].Kind.Posts); return; } }
        b.Idle++; if (b.Idle == 3 && (t.Fights ? Pick("muster", b.Body) : Pick("larder", b.Body)) is var lie && lie >= 0) { if (Chambers[lie].Is("larder")) LieDown(ref b, lie); else GoTo(ref b, lie, true, b.Body % Chambers[lie].Kind.Posts); return; }
        Do(ref v, Act.Idle); b.Timer = b.Tired < 0 ? -b.Tired : _d.Range(4, 9); if (b.Tired < 0) b.Tired = 0;
    }
    private int Pick(string name, int by) { var n = 0; foreach (var c in Chambers) if (c.Live && c.Is(name)) n++; if (n == 0) return -1; var k = by % n; foreach (var c in Chambers) if (c.Live && c.Is(name) && k-- == 0) return c.Index; return -1; }

    // ---- posts ----
    private bool Cut(ref Bug b, ref BodyView v)
    {
        Chamber? best = null; var bs = 0f; foreach (var c in Chambers) { if (!c.Live || c.Spent || c.Patch is null || c.Standing >= c.Post.Length || c.Total >= c.Kind.Holds) continue; var s = (Need(c.Ore) + 0.05f) * (1.2f - c.Total / (float)c.Kind.Holds) / (1 + c.Standing * 0.35f) / (60 + Far(b.Chamber, c.Index)); if (s > bs) { bs = s; best = c; } }
        return best is not null && Take(ref b, best, Task.Cut);
    }
    /// <summary>How badly the household wants more of something dug: 0 enough .. 1 and more.</summary>
    public float Need(int ore) { float want = 0, have = 0; foreach (var c in Chambers) { if (c.Want[ore] > 0) { want += c.Want[ore]; have += c.Has[ore] + c.Coming[ore]; } else have += c.Has[ore] * 0.6f; } return want <= 0 ? 0.05f : Math.Clamp(1.3f - have / want, 0.02f, 1.3f); }
    private bool Stand(ref Bug b, string name, Task task)
    {
        Chamber? best = null; var bs = 0f; foreach (var c in Chambers) { if (!c.Live || !c.Is(name) || c.Standing >= c.Post.Length || !Ready(c)) continue; var s = 1f / (1 + c.Standing) / (40 + Far(b.Chamber, c.Index)); if (s > bs) { bs = s; best = c; } }
        return best is not null && Take(ref b, best, task);
    }
    private bool Ready(Chamber c) => c.Kind.Name switch
    {
        "hearth" => Melt(c) >= 0, "garden" => c.Light >= 1 && c.Has[_water] > 0 && c.Total < c.Kind.Holds * StoreBonus, "turning_place" => c.Dead.Count > 0 || Sieves(c), "nursery" => c.Broods.Count > 0 || CanBrood(c), _ => true,
    };
    /// <summary>Goods made here that nobody has carried off yet. What was brought in to be worked up doesn't count, or a full yard of ore would stop the fire.</summary>
    private int Finished(Chamber c) => c.Is("hearth") ? FinishedOf(c) : c.Has[_shell] + c.Has[_salt];
    private int FinishedOf(Chamber c) { var n = c.Has[_slag]; foreach (var m in _meltOut) n += c.Has[m[0].Item]; return n; }
    private bool Choked(Chamber c) => Finished(c) >= c.Kind.Holds;
    private bool Sieves(Chamber c) => c.Has[_earth] >= _earthIn && !Choked(c) && Need(_shell) + Need(_salt) > 0.1f;
    private int Melt(Chamber c) { var best = -1; var bn = 0f; for (var m = 0; m < _melts.Length; m++) { var ok = true; foreach (var (item, n) in _melts[m]) if (c.Has[item] < n) ok = false; if (!ok || Choked(c)) continue; var need = Need(_meltOut[m][0].Item); if (need > 0.04f && need > bn) { bn = need; best = m; } } return best; }
    private bool CanBrood(Chamber c) => c.Has[_shell] >= 1 && c.Has[_salt] >= 1 && c.Has[_sap] >= _broodSap && c.Broods.Count < c.Kind.Broods && c.Has[_young] < 8;

    /// <summary>One bout of work at a post. True when they stay for another.</summary>
    private bool Labour(ref Bug b, ref BodyView v, Trade t)
    {
        var c = Chambers[b.Goal]; Pour(ref b); if (b.Hunger > 1.2f || b.Tired > 1000) return false; v.Yaw = MathF.Atan2((float)(c.X - v.X), (float)(c.Z - v.Z)); if (c.Kind.Open) v.Yaw += MathF.PI + (b.Body % 5 - 2) * 0.3f;
        var first = b.Item == 0; b.Item = 1; c.Busy = 1;
        switch (b.Task)
        {
            case Task.Cut:
                if (!first) { if (c.Total >= c.Kind.Holds) return false; if (!DigHere(c)) { c.Spent = true; Say($"the {Cat.Items[c.Ore]} seam is dug out"); return false; } c.Put(c.Ore, 1); Ledger.Dug[c.Ore]++; c.Made++; if (c.Made % 350 == 0) { var a = _d.Range(0, 6.28f); var far = c.R * _d.Range(0.2f, 0.75f); Dig(GroundShape.Crater, c.X + MathF.Cos(a) * far, c.Z + MathF.Sin(a) * far, _d.Range(2.2f, 3.6f)); } } Do(ref v, Act.Strike); b.Timer = t.Every; return true;
            case Task.Melt:
                { var m = Melt(c); if (m < 0) return false; foreach (var (item, n) in _melts[m]) { c.Take(item, n); Ledger.Used[item] += n; } b.Melting = (byte)(m + 1); Do(ref v, Act.Work); b.Timer = t.Every; World.Say(HappeningKind.Smoke, c.X, c.Z, b.Body, c.Place, c.Kind.Kind, 0.5f); return true; }
            case Task.Tend:
                if (!first) { if (c.Light < 1 || c.Has[_water] < 1 || c.Total >= c.Kind.Holds * StoreBonus) return false; c.Light -= 1; c.Take(_water, 1); Ledger.Used[_water]++; c.Put(_sap, 1); Ledger.Made[_sap]++; c.Made++; } Do(ref v, Act.Work); b.Timer = t.Every; return true;
            case Task.Rear:
                if (first && !CanBrood(c) && c.Broods.Count == 0) return false;
                if (CanBrood(c)) { c.Take(_shell, 1); c.Take(_salt, 1); c.Take(_sap, _broodSap); Ledger.Used[_shell]++; Ledger.Used[_salt]++; Ledger.Used[_sap] += _broodSap; var a = c.Broods.Count * 0.52f + c.Index; c.Broods.Add(new Brood { Left = _broodSeconds, Place = World.Places.Add((ushort)_kindBrood, Side.Bugs, c.X + MathF.Cos(a) * (c.R + 1), c.Z + MathF.Sin(a) * (c.R + 1), a) }); }
                if (!first) for (int k = 0, done = 0; k < c.Broods.Count && done < 4; k++, done++) { var q = c.Broods[k]; q.Left -= t.Every * 1.6f * RearBonus; if (q.Left > 0) { c.Broods[k] = q; World.Places.Of(q.Place).Full = 1 - q.Left / _broodSeconds; continue; } World.Places.Remove(q.Place); c.Broods.RemoveAt(k--); c.Put(_young, 1); Ledger.Made[_young]++; c.Made++; }
                if (!first && c.Has[_young] - c.Promised[_young] > 0 && _d.Chance(0.5f)) return false; Do(ref v, Act.Feed); b.Timer = t.Every; return c.Broods.Count > 0;
            case Task.Open:
                if (!first) { if (c.Dead.Count > 0) Turn(c); else if (Sieves(c)) { c.Take(_earth, _earthIn); Ledger.Used[_earth] += _earthIn; c.Put(_shell, _shellOut); c.Put(_salt, _saltOut); Ledger.Made[_shell] += _shellOut; Ledger.Made[_salt] += _saltOut; c.Made++; } else return false; }
                Do(ref v, Act.Work); b.Timer = t.Every; return Ready(c);
            case Task.Build:
                if (c.Live) return false; if (!first) { var most = Laid(c) * c.Kind.Work; if (c.Work >= most - 0.01f && most < c.Kind.Work) return false; c.Work = Math.Min(most, c.Work + 6); World.Places.Of(c.Place).Built = Math.Min(0.99f, c.Work / c.Kind.Work); if (c.Work >= c.Kind.Work - 0.01f) { Wall(c); return false; } }
                Do(ref v, t.Fights ? Act.Strike : Act.Work); b.Timer = 6; return true;
            case Task.Pave:
            { var i = C(v.Z) * _n + C(v.X); if (v.Load.Any) { InWalls[v.Load.Item] += v.Load.Amount; Ledger.BuiltIn[v.Load.Item] += v.Load.Amount; _pave[i] = Math.Min(60, _pave[i] + v.Load.Amount * 3); if (_wear[i] == 0) _worn.Add(i); _wear[i] = Math.Max(_wear[i], _pave[i]); v.Load = default; } return false; }
        }
        return false;
    }
    /// <summary>What she has in her belly comes out, whatever else happens.</summary>
    private void Pour(ref Bug b) { if (b.Melting == 0) return; var c = Chambers[b.Goal]; foreach (var (item, n) in _meltOut[b.Melting - 1]) { c.Put(item, n); Ledger.Made[item] += n; } b.Melting = 0; c.Made++; }
    private bool DigHere(Chamber c)
    {
        var r = c.Patch!.Radius + 4; int w = r * 2 + 1, n = w * w; for (var k = 0; k < n; k++) { c.Cursor = (c.Cursor + 1) % n; int x = c.Patch.X - r + c.Cursor % w, z = c.Patch.Z - r + c.Cursor / w; if (Map.In(x, z) && Map.Ore[Map.At(x, z)] == c.Ore && Map.Dig(Map.At(x, z))) return true; }
        return false;
    }
    /// <summary>The share of what a site costs that has been carried in. Slag does where stone is wanted.</summary>
    private float Laid(Chamber c) { float need = 0, have = 0; foreach (var (item, n) in c.Kind.Cost) { need += n; have += Math.Min(n, c.Has[item] + (item == _stone ? c.Has[_slag] : 0)); } return need == 0 ? 1 : have / need; }
    private void Wall(Chamber c)
    {
        foreach (var (item, n) in c.Kind.Cost) { var left = n; if (item == _stone) { var s = c.Take(_slag, left); left -= s; InWalls[_slag] += s; Ledger.BuiltIn[_slag] += s; } left = c.Take(item, left); InWalls[item] += left; Ledger.BuiltIn[item] += left; } Finish(c);
    }

    // ---- the young ----
    private bool Nurse(ref Bug b, ref BodyView v)
    {
        foreach (var c in Chambers) if (c.Live && c.Has[_young] - c.Promised[_young] > 0) foreach (var h in Chambers) if (h.Live && h.Want[_young] > h.Has[_young] + h.Coming[_young]) { Load(ref b, c, h, _young, Math.Min(2, Math.Min(c.Has[_young] - c.Promised[_young], h.Want[_young] - h.Has[_young] - h.Coming[_young]))); return true; }
        return Stand(ref b, "nursery", Task.Rear);
    }

    // ---- the dead ----
    private bool Fetch(ref Bug b, ref BodyView v)
    {
        if (_fallen.Count == 0 || Pick("turning_place", 0) is var home && home < 0) return false; var best = -1; var bd = 1e18; foreach (var f in _fallen) { if (_claimed.Contains(f) || !World.Bodies.Here(f)) continue; ref var q = ref World.Bodies.Of(f); var d = (q.X - v.X) * (q.X - v.X) + (q.Z - v.Z) * (q.Z - v.Z); if (d < bd) { bd = d; best = f; } }
        if (best < 0) return false; _claimed.Add(best); b.Corpse = best; b.Task = Task.Lift; ref var c = ref World.Bodies.Of(best); GoTo(ref b, Nearest(c.X, c.Z), false); b.Tx = (float)c.X + 0.6f; b.Tz = (float)c.Z; b.To = home; return true;
    }
    /// <summary>Opens one of the dead: everything it was made of goes back into the stores.</summary>
    private void Turn(Chamber c)
    {
        var body = c.Dead[0]; c.Dead.RemoveAt(0); var bugs = Bugs; for (var i = 0; i < bugs.Length; i++) { if (bugs[i].Body != body) continue; bugs[i].Lying = false; foreach (var (item, n) in Trades[bugs[i].Trade].MadeOf) Back(item, n); Back(_shell, 1); Back(_salt, 1); break; }
        World.Bodies.Remove(body); c.Made++; foreach (var w in Chambers) if (w.Live && w.Is("name_wall")) { World.Places.Add((ushort)_kindMark, Side.Bugs, w.X - w.R + (w.Marks % 16) * w.R / 8, w.Z + w.R + 0.6 + w.Marks / 16 * 0.5, 0); w.Marks++; break; }
        void Back(int item, int n) { InBodies[item] -= n; Ledger.BuiltIn[item] -= n; c.Put(item, n); }
    }

    // ---- building and paving ----
    private bool Mason(ref Bug b, ref BodyView v, Trade t)
    {
        Chamber? best = null; var bs = 0f; foreach (var c in Chambers) { if (c.Live || c.Standing >= c.Post.Length || Laid(c) * c.Kind.Work <= c.Work + 1) continue; var s = 1f / (1 + c.Standing * 0.2f) / (30 + Far(b.Chamber, c.Index)); if (s > bs) { bs = s; best = c; } }
        if (best is not null) return Take(ref b, best, Task.Build); if (t.Fights || t.Carry == 0) return false;
        // No walls to raise: the slag heap goes under their feet, on the busiest road from there.
        foreach (var c in Chambers) if (c.Live && c.Is("hearth") && c.Has[_slag] - c.Promised[_slag] > 12) { var to = Pick("larder", b.Body); if (to < 0 || to == c.Index) break; Load(ref b, c, Chambers[to], _slag, 6); b.Slot = 77; return true; }
        return false;
    }
    private bool Call(ref Bug b, ref BodyView v)
    {
        b.Task = Task.Call; var to = _d.Below(Chambers.Count); if (b.Leg == Leg.None && b.Tired < 900 && _d.Chance(0.3f)) { var drum = Pick("drum", 0); if (drum >= 0) to = drum; } if (to == b.Chamber || !Chambers[to].Live) { Do(ref v, Act.Work); b.Timer = _d.Range(8, 20); Accord = Math.Min(1, Accord + 0.02f); return true; }
        Accord = Math.Min(1, Accord + 0.03f); GoTo(ref b, to, false); return true;
    }
    /// <summary>How far the household agrees, 0..1. Beadles carry it; a new undertaking spends it.</summary>
    public float Accord = 0.6f;
    private bool Guard(ref Bug b, ref BodyView v)
    {
        var g = b.Body % 3 == 0 ? Pick("gate", b.Body) : Pick("muster", b.Body); if (g < 0) g = Pick("gate", b.Body); if (g < 0) return false; var c = Chambers[g]; if (b.Chamber == g && b.Task == Task.Guard) { Do(ref v, Act.Idle); b.Timer = _d.Range(20, 60); v.Yaw = MathF.PI / 2 + _d.Range(-0.8f, 0.8f); return true; }
        b.Task = Task.Guard; GoTo(ref b, g, true, b.Body % c.Kind.Posts); return true;
    }

    // ---- carrying ----
    private void Load(ref Bug b, Chamber from, Chamber to, int item, int n) { b.Task = Task.Fetch; b.Item = item; b.Amount = n; b.From = from.Index; b.To = to.Index; b.Slot = -1; from.Promised[item] += n; to.Coming[item] += n; GoTo(ref b, from.Index, false); }
    private bool Haul(ref Bug b, ref BodyView v, Trade t, bool pour)
    {
        Chamber? bf = null, bt = null; int bi = 0, bn = 0; var bs = 0f;
        foreach (var to in Chambers)
        {
            if (!to.Live && to.Kind.Cost.Length == 0) continue;
            foreach (var item in _wanted)
            {
                if (to.Want[item] == 0 || item == _young || item == _water != pour && !(pour && item == _sap)) continue; var have = to.Has[item] + to.Coming[item] + (!to.Live && item == _stone ? to.Has[_slag] + to.Coming[_slag] : 0); var lack = to.Want[item] - have; var store = to.Live && (to.Is("larder") || to.Is("cistern"));
                // A larder also takes what is in the way where it was made, as long as it has room.
                var spare = false; if (lack <= 0 && store && to.Is("larder") && item != _sap && to.Total < to.Kind.Holds * StoreBonus) { lack = 60; spare = true; } if (lack <= 0) continue; if (lack < (store ? 4 : 1)) continue; var rank = !to.Live ? 2.2f : store ? 0.7f : 2.5f; var urgent = rank * (0.25f + lack / (float)to.Want[item]);
                for (var pass = 0; pass < (item == _stone && !to.Live ? 2 : 1); pass++)
                {
                    var what = pass == 0 ? item : _slag;
                    foreach (var from in Chambers)
                    {
                        if (from == to || !from.Live || spare && !((from.Is("hearth") || from.Is("turning_place")) && Finished(from) > from.Kind.Holds * 0.5f)) continue; var free = from.Has[what] - from.Promised[what]; if (from.Want[what] > 0) { if (store || !(from.Is("larder") || from.Is("cistern"))) continue; } if (free <= 0) continue; var n = Math.Min(Math.Min(t.Carry, free), lack); if (n < Math.Min(t.Carry, lack) * 0.5f && free < t.Carry && _d.Chance(0.7f)) continue;
                        var full = from.Kind.Holds > 0 && from.Total > from.Kind.Holds * 0.7f ? 1.6f : 1; var s = urgent * full * (0.4f + n / (float)t.Carry) / (40 + Far(b.Chamber, from.Index) + Far(from.Index, to.Index)) * Worth(from.Index, to.Index); if (s > bs) { bs = s; bf = from; bt = to; bi = what; bn = n; }
                    }
                }
            }
        }
        if (bf is null) return false; Load(ref b, bf, bt!, bi, bn); return true;
    }
    /// <summary>A well-worn way draws more feet.</summary>
    private float Worth(int a, int b) => _routes.TryGetValue(Math.Min(a, b) * 1000 + Math.Max(a, b), out var r) ? 1 + 0.5f * r.Strength : 1;
    private int[] _wanted = [];

    private bool Carry(ref Bug b, ref BodyView v, Trade t)
    {
        switch (b.Task)
        {
            case Task.Fetch:
            {
                var c = Chambers[b.From]; c.Promised[b.Item] -= b.Amount; var got = c.Take(b.Item, b.Amount); Chambers[b.To].Coming[b.Item] -= b.Amount - got; b.Amount = got; if (got == 0) { b.Task = Task.Idle; b.To = -1; return false; }
                v.Load = new Cargo((ushort)b.Item, (ushort)got); b.Task = Task.Bring; b.From = -1; Do(ref v, Act.Lift); if (b.Slot == 77) { b.Leg = Leg.None; Pave(ref b, ref v); return true; } GoTo(ref b, b.To, false); return true;
            }
            case Task.Bring:
            {
                var c = Chambers[b.To]; c.Coming[b.Item] -= b.Amount; c.Put(b.Item, b.Amount); if (b.Item == _earth || b.Item == _stone || b.Item == _slag) World.Say(HappeningKind.Unloaded, v.X, v.Z, b.Body, c.Place, b.Item); v.Load = default; Do(ref v, Act.Lift); b.Task = Task.Idle; b.To = -1; b.Timer = 1.5f; return true;
            }
            case Task.Lift:
                if (b.From < 0)
                {
                    if (!World.Bodies.Here(b.Corpse) || !_fallen.Contains(b.Corpse)) { LetGo(ref b); return false; } World.Bodies.Of(b.Corpse).Carrier = b.Body; World.Claim(b.Corpse); _fallen.Remove(b.Corpse); b.From = 1; Do(ref v, Act.Lift); GoTo(ref b, b.To, false); return true;
                }
                { var c = Chambers[b.To]; ref var q = ref World.Bodies.Of(b.Corpse); q.Carrier = -1; q.X = v.X; q.Z = v.Z; c.Dead.Add(b.Corpse); _claimed.Remove(b.Corpse); b.Corpse = -1; b.Task = Task.Idle; b.From = b.To = -1; return false; }
            default: return false;
        }
    }
    private void Pave(ref Bug b, ref BodyView v)
    {
        var r = Way(b.Chamber, b.To); Chambers[b.To].Coming[b.Item] -= b.Amount; b.To = -1; b.Slot = -1; b.Task = Task.Pave; var low = 1e9f; var at = 0; for (var i = 0; i < r.X.Length; i++) { var c = C(r.Z[i]) * _n + C(r.X[i]); if (_pave[c] < 60 && _pave[c] - _wear[c] * 0.5f < low) { low = _pave[c] - _wear[c] * 0.5f; at = i; } } b.Tx = r.X[at]; b.Tz = r.Z[at]; b.Leg = Leg.In; b.Road = null;
    }
    private void PutBack(ref Bug b, ref BodyView v) { var to = Pick("larder", b.Body); if (to < 0) to = b.Chamber; b.Task = Task.Bring; b.Item = v.Load.Item; b.Amount = v.Load.Amount; b.To = to; Chambers[to].Coming[b.Item] += b.Amount; b.Slot = -1; GoTo(ref b, to, false); }

    // ---- what chambers do by themselves, once a second ----
    private void Chambering()
    {
        if (_wanted.Length == 0) { var w = new SortedSet<int>(); foreach (var k in Kinds) { foreach (var (i, _) in k.Cost) w.Add(i); foreach (var (i, _) in k.Keeps) w.Add(i); } foreach (var t in Trades) foreach (var (i, _) in t.MadeOf) w.Add(i); foreach (var m in _melts) foreach (var (i, _) in m) w.Add(i); w.Add(_earth); w.Add(_water); w.Add(_sap); w.Add(_young); _wanted = [.. w]; }
        Span<int> lazy = stackalloc int[Trades.Length]; lazy.Clear(); foreach (ref var b in Bugs) if (!b.Dead && b.Leg == Leg.None && b.Task is Task.Rest or Task.Idle) lazy[b.Trade]++; for (var t = 0; t < lazy.Length; t++) if (Count[t] > 0) _idle[t] += (lazy[t] / (float)Count[t] - _idle[t]) * 0.008f;
        foreach (var c in Chambers)
        {
            ref var p = ref World.Places.Of(c.Place); p.Busy = c.Busy; c.Busy = Math.Max(0, c.Busy - 0.04f); p.Full = c.Kind.Holds > 0 ? Math.Min(1, c.Total / (float)c.Kind.Holds) : 0; if (c.Is("seam") && c.Patch is { } patch) p.Full = (float)patch.Left / patch.Start;
            if (!c.Live) continue; var use = c.Kind.Name switch { "hearth" or "turning_place" => c.Standing == 0 ? 0 : Math.Min(1, c.Standing / 3f) * (c.Busy > 0.3f ? 1 : 0), "moulting_hall" => c.Cocoons.Count / (float)c.Kind.Posts, "nursery" => c.Broods.Count / (float)c.Kind.Broods, _ => 0 };
            var alive = World.Second / (float)Math.Max(World.Second * 40, Math.Min(World.Tick - c.Since, (long)(People.DaySeconds * World.Second))); c.Use += (use - c.Use) * alive; c.Choked += (((c.Is("hearth") || c.Is("turning_place")) && Choked(c) ? 1 : 0) - c.Choked) * alive;
            if (c.Is("garden")) c.Light = Math.Min(12, c.Light + c.Kind.SapATend * GardenBonus * 64f / People.DaySeconds);
            if (c.Is("spring") && c.Has[_water] < 400) { c.Put(_water, 400); Ledger.Dug[_water] += 400; } if (c.Is("moulting_hall")) Hall(c);
            if ((World.Tick / 20 + c.Index) % 3 == 0) Heaps(c);
        }
    }
    /// <summary>Takes the next orders that can be filled, and opens cocoons that are done.</summary>
    private void Hall(Chamber c)
    {
        for (var k = c.Cocoons.Count - 1; k >= 0; k--)
        {
            var q = c.Cocoons[k]; ref var p = ref World.Places.Of(q.Place); p.Full = Math.Min(1, (World.Tick - q.Start) / (float)(q.Done - q.Start)); if (World.Tick < q.Done) continue; double x = p.X, z = p.Z; World.Places.Remove(q.Place); c.Cocoons.RemoveAt(k); Raised[q.Trade]++; c.Made++;
            var id = Arrive(q.Trade, c, x, z, true); World.Say(HappeningKind.Moulted, x, z, id, c.Place, q.Trade); ref var b = ref Bugs[^1]; b.OnDuty = Trades[q.Trade].Fights && Raised[q.Trade] % 3 != 0;
        }
        foreach (var i in _wanted) if (i != _young) c.Want[i] = 0; c.Want[_young] = Math.Min(6, c.Orders.Count);
        for (var k = 0; k < Math.Min(8, c.Orders.Count); k++) { var t = Trades[c.Orders[k]]; foreach (var (item, n) in t.MadeOf) c.Want[item] += n; c.Want[_sap] += t.Sap; }
        for (var k = 0; k < Math.Min(8, c.Orders.Count) && c.Cocoons.Count < c.Kind.Posts; k++)
        {
            var t = Trades[c.Orders[k]]; var ok = c.Has[_young] > 0 && c.Has[_sap] >= t.Sap; foreach (var (item, n) in t.MadeOf) if (c.Has[item] < n) ok = false; if (!ok) continue;
            foreach (var (item, n) in t.MadeOf) { c.Take(item, n); InBodies[item] += n; Ledger.BuiltIn[item] += n; } c.Take(_young, 1); Ledger.Used[_young]++; foreach (var i in (int[])[_shell, _salt]) { Ledger.Made[i]++; Ledger.BuiltIn[i]++; InBodies[i]++; } c.Take(_sap, t.Sap); Ledger.Used[_sap] += t.Sap; c.Orders.RemoveAt(k);
            // ranks of cocoons, each rank a colour of material
            var row = t.Look; var slot = 0; while (c.Cocoons.Exists(q => q.Slot == row * 100 + slot)) slot++; var a = c.Index * 0.7f + row * 0.9f; float r = c.R + 2 + slot / 4 * 1.8f, s = (slot % 4 - 1.5f) * 1.7f / r; var place = World.Places.Add((ushort)_kindCocoon, Side.Bugs, c.X + MathF.Cos(a + s) * r, c.Z + MathF.Sin(a + s) * r, a + s);
            World.Places.Of(place).Holds = new Cargo((ushort)(t.MadeOf[^1].Item), (ushort)t.MadeOf[^1].Count); c.Cocoons.Add(new Cocoon { Trade = t.Index, Slot = row * 100 + slot, Start = World.Tick, Done = World.Tick + (long)(t.Days * People.DaySeconds * World.Second / _moultSpeed), Place = place }); c.Busy = 1; break;
        }
    }
    /// <summary>What lies about a chamber in heaps: its four fullest stores.</summary>
    private void Heaps(Chamber c)
    {
        Span<int> top = stackalloc int[4]; top.Clear(); foreach (var i in _wanted) Try(i, top); Try(_slag, top); void Try(int i, Span<int> t) { if (i == _water || i == _young || c.Has[i] < 3) return; for (var k = 0; k < 4; k++) if (t[k] == 0 || c.Has[i] > c.Has[t[k]]) { for (var q = 3; q > k; q--) t[q] = t[q - 1]; t[k] = i; return; } }
        top.Sort(); var at = 0; for (var k = 0; k < 4; k++)
        {
            var i = top[k]; if (i == 0) { if (c.Piles[k] >= 0) World.Places.Of(c.Piles[k]).Full = 0; continue; } var a = c.Index * 0.7f + 0.45f + k * 1.4f; var r = c.Kind.Open ? c.R * 1.05f : c.R + 2.5f; if (c.Piles[k] < 0) c.Piles[k] = World.Places.Add((ushort)_kindPile, Side.Bugs, c.X + MathF.Cos(a) * r, c.Z + MathF.Sin(a) * r, a); ref var p = ref World.Places.Of(c.Piles[k]); if (p.Holds.Item != i) p.Version++; p.Holds = new Cargo((ushort)i, (ushort)Math.Min(9999, c.Has[i])); p.Full = Math.Min(1, c.Has[i] / 150f); at++;
        }
    }
}
