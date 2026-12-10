using System.Numerics;

namespace Dirtside.Sim
{
    /// <summary>v0.1.2 (sergeant W5): what a kit container code says, for <see cref="IWar.CopyKitOf"/> and the Give order's Man. A body Id (0 or more) is a man of ours, living or dead;
    /// a building is -2 - its Number (a supply depot, the ship, an ammo crate); a pile on the ground is <see cref="Ground"/> of its place in the list (the things lying within
    /// <see cref="PileReach"/> of it); <see cref="Drop"/> is the ground at the man's feet (a new pile there).</summary>
    public static class KitPlace
    {
        public const int None = int.MinValue, Drop = int.MinValue + 1; private const int GroundBase = -1_000_000_000;
        /// <summary>Things lying within this many metres of a pile's first thing are the one pile.</summary>
        public const float PileReach = 3;
        public static int Body(int id) => id;
        public static int Building(int number) => -2 - number;
        public static int Ground(int k) => GroundBase - k;
        public static bool IsBody(int c) => c >= 0;
        public static bool IsBuilding(int c) => c <= -2 && c > GroundBase;
        public static bool IsGround(int c) => c <= GroundBase && c > Drop;
        public static int BuildingOf(int c) => -2 - c;
        public static int GroundOf(int c) => GroundBase - c;
    }
}

namespace Dirtside.Sim.Battle
{
    // v0.1.2 (sergeant W5; B18 section 3 with the owner's decisions: no weapons as items, no rations, no weight). OWNER: the sergeant track.
    // Every soldier of ours carries a kit: a row of data/battle/items.json inventory.slots slots (item, count), by his place in the body list (Body.InvAt = row start + 1 once given,
    // _invId the man it belongs to, so a new man in a place gets his own). His weapon is his job's (WeaponFor stays; nothing is picked up). The shooting code keeps its quick numbers:
    // Mags (cartridges that fit his weapon), Grenades, Mounds (rockets for a launcher, charges for an engineer). Code that changes them (a shot reloaded, a runner's box dealt out,
    // a kit fitted) goes on changing them; Fold adds the change to the row, and Restow writes the row back into them, so the two never part.
    // Containers: a man, a dead man (his kit stays on him while he lies; cleared, it becomes a pile; carried off by bugs, it goes with him), a building (the ship, a depot, an ammo
    // crate: its laser cartridges and rockets as goods, by rounds, plus a small stash of other things), a pile on the ground (a fixed pool, the oldest goes when full).
    // Give and Share are orders (Orders.cs): the man walks within inventory.reach of the other side, hands it over (Act.Hand, Act.Loot kneeling at a body or a pile) and the things
    // move on one thread (InvTick). Nothing is allocated in a step: every table is sized once.
    public sealed partial class BattleSim
    {
        // ---- items (made from the data when it changes)
        private const byte FamNone = 0, FamRifle = 1, FamGun = 2, FamMarksman = 3, FamShort = 4, FamPistol = 5, FamFlamer = 6, FamLauncher = 7;
        [Save.Made("made from the numbers")] private BattleData.ItemsData? _itemsOf;
        [Save.Made("made from the numbers")] private byte[] _itemFam = []; [Save.Made("made from the numbers")] private int[] _itemMost = []; [Save.Made("made from the numbers")] private readonly int[] _ammoItem = new int[8];
        [Save.Made("made from the numbers")] private int _itGrenade, _itSmoke, _itCharge, _itMed, _itShovel, _itTools, _itRocket, _itFlare; /* v0.3.2 (v032-field): item_flare */
        /// <summary>By role: the loadout's items and counts (item numbers from 1), or null: no kit.</summary>
        [Save.Made("made from the numbers")] private (int Item, int Count)[]?[] _loadOf = [];

        /// <summary>The item list read again when the numbers changed (a settings change swaps the data).</summary>
        private void ItemTables()
        {
            var d = _d.Items; if (ReferenceEquals(d, _itemsOf)) return; var list = d.List ?? []; _itemFam = new byte[list.Length + 1]; _itemMost = new int[list.Length + 1]; Array.Clear(_ammoItem);
            _itGrenade = _itSmoke = _itCharge = _itMed = _itShovel = _itTools = _itRocket = _itFlare = 0;
            for (var k = 0; k < list.Length; k++)
            {
                var it = list[k]; var n = k + 1; _itemMost[n] = Math.Max(1, it.Most); var fam = it.Fits switch { "rifle" => FamRifle, "gun" => FamGun, "marksman" => FamMarksman, "shortgun" => FamShort, "pistol" => FamPistol, "flamer" => FamFlamer, "launcher" => FamLauncher, _ => FamNone };
                _itemFam[n] = fam; if (fam == FamLauncher) _itRocket = n; else if (fam != FamNone && _ammoItem[fam] == 0) _ammoItem[fam] = n;
                switch (it.Name) { case "item_grenade": _itGrenade = n; break; case "item_smoke_tin": _itSmoke = n; break; case "item_charge": _itCharge = n; break; case "item_med_kit": _itMed = n; break; case "item_shovel": _itShovel = n; break; case "item_tools": _itTools = n; break; case "item_flare": _itFlare = n; break; }
            }
            var roles = Enum.GetValues<Role>(); _loadOf = new (int, int)[]?[(int)roles.Max() + 1];
            foreach (var r in roles)
            {
                var name = LoadoutName(r); if (name is null) continue; var l = Array.Find(d.Loadouts ?? [], x => x.Name == name); if (l?.Take is null) continue; var got = new List<(int, int)>();
                foreach (var t in l.Take) { var c = t.LastIndexOf(':'); var item = c > 0 ? t[..c] : t; var many = c > 0 && int.TryParse(t[(c + 1)..], out var m) ? m : 1; var k = Array.FindIndex(list, x => x.Name == item); if (k >= 0 && many > 0) got.Add((k + 1, many)); }
                _loadOf[(int)r] = [.. got];
            }
            _itemsOf = d; // last: the threads read the tables only once this is set
        }
        /// <summary>The loadout a job lands with (items.json loadouts), or null: no kit (crews, labourers, drivers, bugs).</summary>
        private static string? LoadoutName(Role r) => r switch
        {
            Role.Rifleman => "rifleman", Role.Leader => "sergeant", Role.Medic => "medic", Role.Gunner => "gunner", Role.Assistant => "assistant", Role.Launcher => "launcher", Role.Engineer => "engineer",
            Role.Flamer => "flamer", Role.Shortgun => "shortgun", Role.Marksman => "marksman", _ => null,
        };
        /// <summary>The family of cartridges his weapon takes.</summary>
        private static byte FamilyOf(Role r) => r switch { Role.Gunner => FamGun, Role.Flamer => FamFlamer, Role.Shortgun => FamShort, Role.Marksman => FamMarksman, _ => FamRifle };
        /// <summary>The item his Mags stand for.</summary>
        private int AmmoItemOf(in Body b) => _ammoItem[FamilyOf(b.Role)];
        /// <summary>The item his Mounds stand for: rockets for a launcher, charges for an engineer, else none.</summary>
        private int MoundItemOf(in Body b) => b.Role == Role.Launcher ? _itRocket : b.Role == Role.Engineer ? _itCharge : 0;
        /// <summary>The weapon a family of cartridges feeds (for rounds in a store).</summary>
        private BattleData.Weapon WeaponOfFamily(byte f) => f switch { FamGun => _d.Gun, FamFlamer => _d.Flamer, FamShort => _d.Shortgun, FamMarksman => _d.Marksman, _ => _d.Rifle };

        // ---- the men's rows (by body place; saved)
        private int _invS; private int[] _invId = []; private ushort[] _invItem = [], _invCount = []; private int[] _invMags = [], _invGren = [], _invMounds = []; private byte[] _invFam = [], _invMoundItem = [], _invState = []; private float[] _invX = [], _invZ = [];
        private const byte InvNone = 0, InvAlive = 1, InvDead = 2, InvCarried = 3;
        /// <summary>Slots a man may use now (never more than the rows were made with).</summary>
        private int SlotsNow => Math.Clamp(_d.Items.Inventory?.Slots ?? 8, 0, _invS);

        // ---- piles on the ground (a fixed pool; saved)
        private ushort[] _gItem = [], _gCount = []; private float[] _gX = [], _gZ = []; private int[] _gAt = []; private int _gN;
        // ---- the small things kept in buildings (a stash a building, from a fixed pool; saved). _stRounds: rounds of a box opened and not all taken.
        private const int Stashes = 256, StashSlots = 8; private int[] _stNum = [], _stRounds = []; private ushort[] _stItem = [], _stCount = [];

        // ---- Give orders being carried out (by body; saved): the other side, the item (0: everything he can use, from the dead), the count (more than 0: he gives, less: he takes),
        // the stage (1 walking, 2 handing over, 3 done and waiting for the one thread), seconds handing.
        private int[] _kgOther = [], _kgItem = [], _kgCount = []; private byte[] _kgStage = []; private float[] _kgTime = [];

        /// <summary>Tables sized once a war knows its bodies (one thread).</summary>
        private void InvSize()
        {
            ItemTables(); var n = FirstBug; if (_invId.Length == n && _gItem.Length > 0) return;
            if (_invId.Length != n)
            {
                _invS = Math.Clamp(_d.Items.Inventory?.Slots ?? 8, 1, 40); _invId = new int[n]; Array.Fill(_invId, -1); _invItem = new ushort[n * _invS]; _invCount = new ushort[n * _invS]; _invMags = new int[n]; _invGren = new int[n]; _invMounds = new int[n];
                _invFam = new byte[n]; _invMoundItem = new byte[n]; _invState = new byte[n]; _invX = new float[n]; _invZ = new float[n]; _kgOther = new int[n]; _kgItem = new int[n]; _kgCount = new int[n]; _kgStage = new byte[n]; _kgTime = new float[n];
            }
            if (_gItem.Length == 0)
            {
                var most = Math.Clamp(_d.Items.Ground?.Most ?? 2048, 1, 10240); _gItem = new ushort[most]; _gCount = new ushort[most]; _gX = new float[most]; _gZ = new float[most]; _gAt = new int[most]; _gN = 0;
                _stNum = new int[Stashes]; Array.Fill(_stNum, -1); _stRounds = new int[Stashes]; _stItem = new ushort[Stashes * StashSlots]; _stCount = new ushort[Stashes * StashSlots];
            }
        }

        /// <summary>Man i has his own kit row now.</summary>
        private bool Kitted(int i) => (uint)i < (uint)_invId.Length && _invId[i] >= 0 && _invId[i] == _b[i].Id && _b[i].InvAt != 0;

        /// <summary>How many of an item man i's row holds.</summary>
        private int Count(int i, int item)
        {
            if (item <= 0 || !Kitted(i)) return 0; var n = 0; var at = i * _invS; for (var k = 0; k < _invS; k++) if (_invItem[at + k] == item) n += _invCount[at + k]; return n;
        }
        /// <summary>Room left in man i's row for an item: what its part-filled slots and its empty slots (within inventory.slots) take.</summary>
        private int RoomFor(int i, int item)
        {
            if (item <= 0 || item >= _itemMost.Length || !Kitted(i)) return 0; var most = _itemMost[item]; var at = i * _invS; var room = 0; var slots = SlotsNow;
            for (var k = 0; k < _invS; k++) { if (_invItem[at + k] == item) room += Math.Max(0, most - _invCount[at + k]); else if (_invItem[at + k] == 0 && k < slots) room += most; }
            return room;
        }
        /// <summary>Puts up to n of an item into man i's row; how many went in.</summary>
        private int AddTo(int i, int item, int n)
        {
            if (n <= 0 || item <= 0 || item >= _itemMost.Length || !Kitted(i)) return 0; var most = _itemMost[item]; var at = i * _invS; var left = n; var slots = SlotsNow;
            for (var k = 0; k < _invS && left > 0; k++) if (_invItem[at + k] == item && _invCount[at + k] < most) { var put = Math.Min(left, most - _invCount[at + k]); _invCount[at + k] += (ushort)put; left -= put; }
            for (var k = 0; k < slots && left > 0; k++) if (_invItem[at + k] == 0) { var put = Math.Min(left, most); _invItem[at + k] = (ushort)item; _invCount[at + k] = (ushort)put; left -= put; }
            return n - left;
        }
        /// <summary>Takes up to n of an item out of man i's row (the last slots first); how many came out.</summary>
        private int TakeFrom(int i, int item, int n)
        {
            if (n <= 0 || item <= 0 || !Kitted(i)) return 0; var at = i * _invS; var left = n;
            for (var k = _invS - 1; k >= 0 && left > 0; k--) if (_invItem[at + k] == item) { var take = Math.Min(left, (int)_invCount[at + k]); _invCount[at + k] -= (ushort)take; left -= take; if (_invCount[at + k] == 0) _invItem[at + k] = 0; }
            return n - left;
        }

        /// <summary>What the shooting code changed since the last look (a magazine loaded, a grenade thrown, a box dealt out, a kit fitted) goes into his row, then Restow.
        /// A new job (a kit swap) brings a new weapon: its cartridges count as told. Any thread for his own row.</summary>
        private void Fold(int i)
        {
            if (!Kitted(i) || !ReferenceEquals(_d.Items, _itemsOf)) return; ref var b = ref _b[i]; // the item list is made again on one thread (InvSize) when the numbers change
            var fam = FamilyOf(b.Role); var ammo = _ammoItem[fam];
            if (fam != _invFam[i]) { if (ammo > 0) { var have = Count(i, ammo); if (b.Mags > have) AddTo(i, ammo, b.Mags - have); else TakeFrom(i, ammo, have - b.Mags); } _invFam[i] = fam; }
            else if (ammo > 0) { var d = b.Mags - _invMags[i]; if (d > 0) AddTo(i, ammo, d); else if (d < 0) TakeFrom(i, ammo, -d); }
            if (_itGrenade > 0) { var d = b.Grenades - _invGren[i]; if (d > 0) AddTo(i, _itGrenade, d); else if (d < 0) TakeFrom(i, _itGrenade, -d); }
            var mi = MoundItemOf(b);
            if (mi != _invMoundItem[i]) { if (mi > 0) { var have = Count(i, mi); if (b.Mounds > have) AddTo(i, mi, b.Mounds - have); else if (have > b.Mounds && b.Mounds >= 0) { /* a new job with fewer: what he has stays his */ } } _invMoundItem[i] = (byte)mi; }
            else if (mi > 0) { var d = b.Mounds - _invMounds[i]; if (d > 0) AddTo(i, mi, d); else if (d < 0) TakeFrom(i, mi, -d); }
            Restow(i);
        }

        /// <summary>His quick numbers from his row: Mags the cartridges that fit his weapon, Grenades, Mounds (rockets or charges), and the marks Fold measures from. Any thread for his own row.</summary>
        private void Restow(int i)
        {
            if (!Kitted(i) || !ReferenceEquals(_d.Items, _itemsOf)) return; ref var b = ref _b[i]; var ammo = AmmoItemOf(b); if (ammo > 0) b.Mags = Count(i, ammo); if (_itGrenade > 0) b.Grenades = Count(i, _itGrenade);
            var mi = MoundItemOf(b); if (mi > 0) b.Mounds = Count(i, mi);
            _invMags[i] = b.Mags; _invGren[i] = b.Grenades; _invMounds[i] = b.Mounds; _invFam[i] = FamilyOf(b.Role); _invMoundItem[i] = (byte)mi;
        }

        /// <summary>A man new in his place gets his job's loadout (items.json loadouts), and his quick numbers from it. One thread.</summary>
        private void Loadout(int i)
        {
            ref var b = ref _b[i]; var at = i * _invS; Array.Clear(_invItem, at, _invS); Array.Clear(_invCount, at, _invS); var l = (int)b.Role < _loadOf.Length ? _loadOf[(int)b.Role] : null; if (l is null) { _invId[i] = -1; return; }
            _invId[i] = b.Id; b.InvAt = at + 1; _invState[i] = InvAlive; foreach (var (item, many) in l) AddTo(i, item, many); Restow(i);
        }

        /// <summary>Each tick, one thread (from SelfCareTick): a twentieth of the men looked at (new men get their kit, what they used goes into their rows, the dead are watched
        /// and their kit made a pile when they are cleared, or taken by the bugs that carry them off), Give orders that are done carried out, and once a second the stashes of fallen
        /// buildings put on the ground.</summary>
        private void InvTick()
        {
            if (_w is null) return; InvSize(); var n = _invId.Length;
            for (var i = _tick % 20; i < n; i += 20) Look(i);
            for (var i = 0; i < n; i++) if (_kgStage[i] == 3) KitDone(i);
            if (_tick % ISimView.TicksPerSecond == 7) FallenStashes();
            if (_tick % ISimView.TicksPerSecond == 11) ReArms(n); // v031-melee (plan 07 B.3): men whose weapon a Biter snapped go to re-arm

            void Look(int i)
            {
                ref var b = ref _b[i]; var mine = _invId[i] >= 0 && _invId[i] == b.Id;
                if (!mine)
                {
                    if (_invId[i] >= 0) Cleared(i); _invId[i] = -1; _invState[i] = InvNone;
                    if (b.Side == Side.Humans && !b.Gone && b.Act != Act.Dead && (int)b.Role < _loadOf.Length && _loadOf[(int)b.Role] is not null) Loadout(i); else if (b.InvAt != 0 && b.Gone) b.InvAt = 0;
                    return;
                }
                if (b.Act == Act.Dead)
                {
                    if (_invState[i] == InvAlive) Fold(i); // what he had used before he fell
                    if (b.Gone) { Cleared(i); _invId[i] = -1; _invState[i] = InvNone; return; }
                    _invState[i] = b.Carrier >= 0 && (uint)b.Carrier < (uint)_b.Length && _b[b.Carrier].Side == Side.Bugs ? InvCarried : InvDead; _invX[i] = b.X; _invZ[i] = b.Z; return;
                }
                if (b.Gone) { _invState[i] = InvNone; return; } // inside a truck's count, a hospital, or taken by the bugs alive: his kit waits with him
                _invState[i] = InvAlive; _invX[i] = b.X; _invZ[i] = b.Z; Fold(i);
            }
        }

        /// <summary>A man's place is taken by somebody else or he was cleared: a dead man's kit lies where he lay (one carried off by the bugs goes with him); the row is emptied.</summary>
        private void Cleared(int i)
        {
            var at = i * _invS; if (_invState[i] == InvDead) for (var k = 0; k < _invS; k++) if (_invItem[at + k] != 0 && _invCount[at + k] > 0) Lay(_invX[i], _invZ[i], _invItem[at + k], _invCount[at + k]);
            Array.Clear(_invItem, at, _invS); Array.Clear(_invCount, at, _invS); _invState[i] = InvNone;
        }

        // ---- the ground

        /// <summary>Lays things on the ground at X, Z: onto a pile of the same item within a metre, else a new one (the oldest goes when the pool is full). One thread.</summary>
        private void Lay(float x, float z, int item, int n)
        {
            if (n <= 0 || item <= 0 || _gItem.Length == 0) return; var most = item < _itemMost.Length ? _itemMost[item] : 1;
            for (var k = 0; k < _gN && n > 0; k++) if (_gItem[k] == item && _gCount[k] < ushort.MaxValue && (_gX[k] - x) * (_gX[k] - x) + (_gZ[k] - z) * (_gZ[k] - z) < 1) { var put = Math.Min(n, ushort.MaxValue - _gCount[k]); _gCount[k] += (ushort)put; n -= put; }
            while (n > 0)
            {
                int k; if (_gN < _gItem.Length) k = _gN++; else { k = 0; for (var j = 1; j < _gN; j++) if (_gAt[j] < _gAt[k]) k = j; }
                var put = Math.Min(n, Math.Max(most, 1) * 4); var a = (k * 0.61803f % 1) * MathF.Tau; var r = _gN > 1 ? 0.25f : 0; _gItem[k] = (ushort)item; _gCount[k] = (ushort)Math.Min(put, ushort.MaxValue); _gX[k] = x + MathF.Cos(a) * r; _gZ[k] = z + MathF.Sin(a) * r; _gAt[k] = (int)_tick; n -= put;
            }
        }
        /// <summary>Whether ground thing k lies within the pile of ground thing p.</summary>
        private bool InPile(int k, int p) => (uint)k < (uint)_gN && (uint)p < (uint)_gN && _gItem[k] != 0 && _gCount[k] > 0 && (_gX[k] - _gX[p]) * (_gX[k] - _gX[p]) + (_gZ[k] - _gZ[p]) * (_gZ[k] - _gZ[p]) <= KitPlace.PileReach * KitPlace.PileReach;
        private int PileHas(int p, int item) { var n = 0; for (var k = 0; k < _gN; k++) if (_gItem[k] == item && InPile(k, p)) n += _gCount[k]; return n; }
        private int PileTake(int p, int item, int n)
        {
            var left = n; var px = _gX[p]; var pz = _gZ[p]; // p itself may empty first
            for (var k = 0; k < _gN && left > 0; k++) { if (_gItem[k] != item || _gCount[k] == 0 || (_gX[k] - px) * (_gX[k] - px) + (_gZ[k] - pz) * (_gZ[k] - pz) > KitPlace.PileReach * KitPlace.PileReach) continue; var t = Math.Min(left, (int)_gCount[k]); _gCount[k] -= (ushort)t; left -= t; if (_gCount[k] == 0) _gItem[k] = 0; }
            Pack(); return n - left;
        }
        /// <summary>Empty places in the ground pool filled from its end.</summary>
        private void Pack() { for (var k = 0; k < _gN;) { if (_gItem[k] != 0 && _gCount[k] > 0) { k++; continue; } _gN--; _gItem[k] = _gItem[_gN]; _gCount[k] = _gCount[_gN]; _gX[k] = _gX[_gN]; _gZ[k] = _gZ[_gN]; _gAt[k] = _gAt[_gN]; _gItem[_gN] = 0; _gCount[_gN] = 0; } }
        /// <summary>The ground thing nearest X, Z within reach, or -1.</summary>
        private int GroundNear(float x, float z, float reach) { var best = -1; var bd = reach * reach; for (var k = 0; k < _gN; k++) { var d = (_gX[k] - x) * (_gX[k] - x) + (_gZ[k] - z) * (_gZ[k] - z); if (d <= bd && _gCount[k] > 0) { bd = d; best = k; } } return best; }

        // ---- buildings: the ship, depots and crates

        /// <summary>A building that keeps men's things: the ship, a supply depot, an ammo crate standing (not carried).</summary>
        private bool KitStore(Structure s) => s.Side == Side.Humans && s.Stands && KindOf(s).Does is Purpose.Headquarters or Purpose.Depot or Purpose.Crate && !Lifted(s);
        private int StashOf(int number, bool make)
        {
            if (_stNum.Length == 0) return -1; for (var k = 0; k < Stashes; k++) if (_stNum[k] == number) return k; if (!make) return -1;
            for (var k = 0; k < Stashes; k++) if (_stNum[k] < 0) { _stNum[k] = number; _stRounds[k] = 0; Array.Clear(_stItem, k * StashSlots, StashSlots); Array.Clear(_stCount, k * StashSlots, StashSlots); return k; }
            return -1;
        }
        /// <summary>Once a second: the stash of a building that fell, or was taken away, lies on the ground where it stood (the rounds of an opened box are lost with it).</summary>
        private void FallenStashes()
        {
            for (var k = 0; k < Stashes; k++)
            {
                if (_stNum[k] < 0) continue; var s = Find(_stNum[k]); if (s is not null && s.Side == Side.Humans && !s.Ruin) continue;
                if (s is not null) for (var j = 0; j < StashSlots; j++) if (_stItem[k * StashSlots + j] != 0) Lay(s.X, s.Z, _stItem[k * StashSlots + j], _stCount[k * StashSlots + j]);
                _stNum[k] = -1; Array.Clear(_stItem, k * StashSlots, StashSlots); Array.Clear(_stCount, k * StashSlots, StashSlots); _stRounds[k] = 0;
            }
        }
        /// <summary>Rounds of laser cartridges a building holds: its boxes and the opened box.</summary>
        private int StoreRounds(Structure s) { var st = StashOf(s.Number, false); return Math.Max(0, s.Has[(int)Good.Cartridges] - s.Going[(int)Good.Cartridges]) * Math.Max(1, _d.Supply.RoundsPerCrate) + (st >= 0 ? _stRounds[st] : 0); }

        private int StoreHas(Structure s, int item)
        {
            if (item <= 0 || item >= _itemFam.Length) return 0; var fam = _itemFam[item];
            if (fam == FamLauncher) return Math.Max(0, s.Has[(int)Good.Rockets] - s.Going[(int)Good.Rockets]);
            if (fam != FamNone) return StoreRounds(s) / Math.Max(1, WeaponOfFamily(fam).Magazine);
            var st = StashOf(s.Number, false); if (st < 0) return 0; var n = 0; for (var j = 0; j < StashSlots; j++) if (_stItem[st * StashSlots + j] == item) n += _stCount[st * StashSlots + j]; return n;
        }
        private int StoreRoom(Structure s, int item)
        {
            if (item <= 0 || item >= _itemFam.Length) return 0; var fam = _itemFam[item];
            if (fam == FamLauncher) return Math.Max(0, MostOf(s, Good.Rockets) - s.Has[(int)Good.Rockets] - s.Coming[(int)Good.Rockets]);
            if (fam != FamNone) { var boxes = Math.Max(0, MostOf(s, Good.Cartridges) - s.Has[(int)Good.Cartridges] - s.Coming[(int)Good.Cartridges]); var st = StashOf(s.Number, false); var open = st >= 0 ? _stRounds[st] : 0; return (int)Math.Min(int.MaxValue / 2, ((long)boxes * Math.Max(1, _d.Supply.RoundsPerCrate) - open + Math.Max(1, _d.Supply.RoundsPerCrate) - 1) / Math.Max(1, WeaponOfFamily(fam).Magazine)); }
            var k = StashOf(s.Number, false); var most = _itemMost[item]; var room = 0;
            for (var j = 0; j < StashSlots; j++) { var it = k < 0 ? 0 : _stItem[k * StashSlots + j]; if (it == item) room += most - _stCount[k * StashSlots + j]; else if (it == 0) room += most; }
            return room;
        }
        private int StoreTake(Structure s, int item, int n)
        {
            n = Math.Min(n, StoreHas(s, item)); if (n <= 0) return 0; var fam = _itemFam[item];
            if (fam == FamLauncher) { s.Has[(int)Good.Rockets] -= n; _w!.Out[1, (int)Good.Rockets] += n; return n; }
            if (fam != FamNone)
            {
                var st = StashOf(s.Number, true); if (st < 0) return 0; var need = n * Math.Max(1, WeaponOfFamily(fam).Magazine); var box = Math.Max(1, _d.Supply.RoundsPerCrate);
                while (_stRounds[st] < need && s.Has[(int)Good.Cartridges] - s.Going[(int)Good.Cartridges] > 0) { s.Has[(int)Good.Cartridges]--; _w!.Out[1, (int)Good.Cartridges]++; _stRounds[st] += box; }
                _stRounds[st] -= need; return n;
            }
            var k = StashOf(s.Number, false); var left = n; for (var j = StashSlots - 1; j >= 0 && left > 0; j--) { var at = k * StashSlots + j; if (_stItem[at] != item) continue; var t = Math.Min(left, (int)_stCount[at]); _stCount[at] -= (ushort)t; left -= t; if (_stCount[at] == 0) _stItem[at] = 0; }
            return n - left;
        }
        private int StorePut(Structure s, int item, int n)
        {
            n = Math.Min(n, StoreRoom(s, item)); if (n <= 0) return 0; var fam = _itemFam[item];
            if (fam == FamLauncher) { s.Has[(int)Good.Rockets] += n; return n; }
            if (fam != FamNone)
            {
                var st = StashOf(s.Number, true); if (st < 0) return 0; var box = Math.Max(1, _d.Supply.RoundsPerCrate); _stRounds[st] += n * Math.Max(1, WeaponOfFamily(fam).Magazine);
                while (_stRounds[st] >= box) { _stRounds[st] -= box; s.Has[(int)Good.Cartridges]++; }
                return n;
            }
            var k = StashOf(s.Number, true); if (k < 0) return 0; var most = _itemMost[item]; var left = n;
            for (var j = 0; j < StashSlots && left > 0; j++) { var at = k * StashSlots + j; if (_stItem[at] == item && _stCount[at] < most) { var p = Math.Min(left, most - _stCount[at]); _stCount[at] += (ushort)p; left -= p; } }
            for (var j = 0; j < StashSlots && left > 0; j++) { var at = k * StashSlots + j; if (_stItem[at] == 0) { var p = Math.Min(left, most); _stItem[at] = (ushort)item; _stCount[at] = (ushort)p; left -= p; } }
            return n - left;
        }

        // ---- containers as one: what a side holds, has room for, gives and takes (one thread)

        private Structure? StoreOf(int c) { if (!KitPlace.IsBuilding(c) || _w is null) return null; var s = Find(KitPlace.BuildingOf(c)); return s is not null && KitStore(s) ? s : null; }
        /// <summary>A body container: the man's place if he is ours and kitted (living, or dead and lying), else -1.</summary>
        private int BodyOf(int c) { if (!KitPlace.IsBody(c)) return -1; var i = SlotOf(c); return i >= 0 && i < _invId.Length && Kitted(i) && _b[i].Side == Side.Humans && !_b[i].Gone ? i : -1; }

        private int Has(int c, int item)
        {
            if (BodyOf(c) is >= 0 and var i) { if (_b[i].Act != Act.Dead) Fold(i); return Count(i, item); }
            if (StoreOf(c) is { } s) return StoreHas(s, item);
            if (KitPlace.IsGround(c) && KitPlace.GroundOf(c) is var p && p < _gN) return PileHas(p, item);
            return 0;
        }
        private int Room(int c, int item)
        {
            if (BodyOf(c) is >= 0 and var i) { if (_b[i].Act != Act.Dead) Fold(i); return RoomFor(i, item); }
            if (StoreOf(c) is { } s) return StoreRoom(s, item);
            if (KitPlace.IsGround(c) || c == KitPlace.Drop) return 1 << 20;
            return 0;
        }
        private int Take(int c, int item, int n)
        {
            if (BodyOf(c) is >= 0 and var i) { var t = TakeFrom(i, item, n); Restow(i); return t; }
            if (StoreOf(c) is { } s) return StoreTake(s, item, n);
            if (KitPlace.IsGround(c) && KitPlace.GroundOf(c) is var p && p < _gN) return PileTake(p, item, n);
            return 0;
        }
        private int Put(int c, int item, int n, float x, float z)
        {
            if (BodyOf(c) is >= 0 and var i) { var p = AddTo(i, item, n); Restow(i); return p; }
            if (StoreOf(c) is { } s) return StorePut(s, item, n);
            if (c == KitPlace.Drop) { Lay(x, z, item, n); return n; }
            if (KitPlace.IsGround(c) && KitPlace.GroundOf(c) is var g && g < _gN) { Lay(_gX[g], _gZ[g], item, n); return n; }
            return 0;
        }
        /// <summary>Moves up to n of an item from one side to the other: never more than one has and the other has room for, so nothing is made or lost. How many moved.</summary>
        private int Shift(int from, int to, int item, int n, float x, float z)
        {
            if (n <= 0 || item <= 0 || item >= _itemMost.Length || from == to) return 0; n = Math.Min(n, Math.Min(Has(from, item), Room(to, item))); if (n <= 0) return 0;
            var got = Take(from, item, n); var put = Put(to, item, got, x, z); if (put < got) Put(from, item, got - put, x, z); return put; // what didn't fit goes back
        }

        // ---- the Give and Share orders

        /// <summary>A Give order (Orders.cs routes it here; one thread, between steps): Group = the man (body Id) who walks, What = the item, Man = the other side (KitPlace), X = how many
        /// (more than 0: he gives them, less: he takes them). A man in melee, running or riding is refused; another order to him or his squad ends it.</summary>
        private void GiveKit(in Dirtside.Sim.Order o)
        {
            if (_w is null) return; InvSize(); var i = SlotOf(o.Group); if (i < 0 || !Kitted(i)) return; ref var b = ref _b[i]; if (!b.Able || b.Broken || b.Riding || b.Within >= 0 && o.Man != KitPlace.Drop || b.Side != Side.Humans) return;
            var n = (int)Math.Clamp(o.X, -100000, 100000); if (n == 0 || o.What < 0 || o.What == 0 && n > 0 || o.What >= _itemMost.Length) return; // What 0, taken: everything small he can use (direct control's kit key)
            _kgOther[i] = o.Man; _kgItem[i] = o.What; _kgCount[i] = n; _kgStage[i] = 1; _kgTime[i] = 0; Log(i, false, Side.Humans, n > 0 ? Choice.HandOut : Choice.FetchAmmunition, Why.Ordered, b.X, b.Z, o.Man);
        }

        /// <summary>A Share order: the squad's able men even out an item among them (cartridges among the men whose weapon takes them; charges among the engineers, else everybody).
        /// One order, one line in the log. One thread.</summary>
        private void ShareKit(in Dirtside.Sim.Order o)
        {
            if (_w is null || (uint)o.Group >= (uint)Infantry) return; InvSize(); var item = o.What; if (item <= 0 || item >= _itemMost.Length) return; var head = _squads[o.Group];
            for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (k != o.Group && (head.Band < 0 || q.Band != head.Band)) continue; ShareOne(q, item); }
            Log(o.Group, true, Side.Humans, Choice.HandOut, Why.Ordered, head.X, head.Z, item);
        }
        private void ShareOne(Squad q, int item)
        {
            var fam = _itemFam[item]; var anyEngineer = false; if (item == _itCharge) for (var i = q.First; i < q.First + q.Count; i++) anyEngineer |= Takes(i) && _b[i].Role == Role.Engineer;
            bool Takes(int i) => Kitted(i) && _b[i].Able && !_b[i].Gone && !_b[i].Riding;
            bool Gets(int i) => Takes(i) && (fam == FamNone || (fam == FamLauncher ? _b[i].Role == Role.Launcher : FamilyOf(_b[i].Role) == fam)) && (item != _itCharge || !anyEngineer || _b[i].Role == Role.Engineer);
            var total = 0; var men = 0; for (var i = q.First; i < q.First + q.Count; i++) { if (!Takes(i)) continue; Fold(i); if (Gets(i)) men++; total += Count(i, item); }
            if (men == 0 || total == 0) return; var each = total / men; var extra = total % men;
            // Everything out of the men who keep too much, into the pool; then each man up to his share, the first ones one more.
            var pool = 0; var k = 0;
            for (var i = q.First; i < q.First + q.Count; i++) { if (!Takes(i)) continue; var want = Gets(i) ? each + (k < extra ? 1 : 0) : 0; if (Gets(i)) k++; var has = Count(i, item); if (has > want) { pool += TakeFrom(i, item, has - want); } }
            k = 0; for (var i = q.First; i < q.First + q.Count && pool > 0; i++) { if (!Gets(i)) continue; var want = each + (k++ < extra ? 1 : 0); var has = Count(i, item); if (has < want) pool -= AddTo(i, item, Math.Min(pool, want - has)); }
            for (var i = q.First; i < q.First + q.Count && pool > 0; i++) if (Takes(i)) pool -= AddTo(i, item, pool); // what didn't fit anywhere stays with whoever has room
            if (pool > 0) for (var i = q.First; i < q.First + q.Count; i++) if (Takes(i)) { Lay(_b[i].X, _b[i].Z, item, pool); break; }
            for (var i = q.First; i < q.First + q.Count; i++) if (Takes(i)) Restow(i);
        }

        /// <summary>v031-melee (plan 07 B.3, Q8): once a second, every man of ours on his feet whose weapon was snapped and who isn't already walking somewhere for his kit goes to the
        /// nearest ammo crate, supply depot or the ship (a Give with nothing to take but a weapon: KitWalk, KitDone) and kneels there wound.reArm seconds. With none standing he stays
        /// by his squad, unarmed. Weapons are not items (the owner, v0.1.2): the store gives him one. One thread.</summary>
        private void ReArms(int n)
        {
            var w = _w!; n = Math.Min(n, Math.Min(FirstBug, _b.Length));
            for (var i = 0; i < n; i++)
            {
                ref var b = ref _b[i]; if ((b.PartsLost & 1) == 0 || !b.Able || b.Broken || b.Riding || b.Within >= 0 || b.Killer != 0 || b.KnockUntil != 0 || _kgStage[i] != 0 || b.Role is Role.Driver or Role.Hand || Steered(i)) continue; // the driven man re-arms by hand (SteerReArms)
                Structure? best = null; var bd = float.MaxValue; foreach (var s in w.Buildings) { if (!KitStore(s)) continue; var d = (s.X - b.X) * (s.X - b.X) + (s.Z - b.Z) * (s.Z - b.Z); if (d < bd) { bd = d; best = s; } }
                if (best is null) continue; _kgOther[i] = KitPlace.Building(best.Number); _kgItem[i] = 0; _kgCount[i] = -1; _kgStage[i] = 1; _kgTime[i] = 0;
            }
        }

        /// <summary>v031-melee (plan 07 B.3, Q11; review): the driven man whose weapon was snapped re-arms by hand. Standing still within reach of a crate, supply depot or the ship, he
        /// takes a new weapon after wound.reArm seconds (the hands' word says "Re-arming"); moving away starts it again. A walk to a store begun before he was taken is dropped. One thread
        /// (StepSteer).</summary>
        private void SteerReArms(int i)
        {
            ref var b = ref _b[i]; if ((uint)i < (uint)_kgStage.Length && _kgStage[i] != 0 && StoreOf(_kgOther[i]) is not null && (b.PartsLost & 1) != 0) _kgStage[i] = 0;
            if ((b.PartsLost & 1) == 0 || !b.Able || _steer.Move.LengthSquared() > 0.01f) { _steerReArm = 0; if (b.Job == BodyJob.ReArming) b.Job = BodyJob.None; return; }
            var near = false; var reach = MathF.Max(0.5f, _d.Items.Inventory?.Reach ?? 2) + 1.5f;
            foreach (var s in _w!.Buildings) { if (!KitStore(s)) continue; var d = KindOf(s); var r = reach + MathF.Max(d.HalfWide, d.HalfDeep); if ((s.X - b.X) * (s.X - b.X) + (s.Z - b.Z) * (s.Z - b.Z) <= r * r) { near = true; break; } }
            if (!near) { _steerReArm = 0; if (b.Job == BodyJob.ReArming) b.Job = BodyJob.None; return; }
            _steerReArm += Dt; b.Job = BodyJob.ReArming;
            if (_steerReArm >= MathF.Max(0.1f, _d.Kills.Wound?.ReArm ?? 3)) { b.PartsLost &= unchecked((ushort)~1); _steerReArm = 0; b.Job = BodyJob.None; } // a new weapon from the store
        }

        /// <summary>An order to this man or his squad ends what he was handing over.</summary>
        private void KitStop(int i) { if ((uint)i < (uint)_kgStage.Length) _kgStage[i] = 0; }
        private void KitStop(Squad q) { for (var i = q.First; i < q.First + q.Count; i++) KitStop(i); }

        /// <summary>Where the other side of a Give is, and how near he must come. False: it isn't there any more.</summary>
        private bool KitSpot(int c, out float x, out float z, out float reach, out bool low)
        {
            var r = MathF.Max(0.5f, _d.Items.Inventory?.Reach ?? 2); x = z = 0; reach = r; low = false;
            if (c == KitPlace.Drop) return true;
            if (KitPlace.IsBody(c)) { var i = SlotOf(c); if (i < 0 || _b[i].Gone || _b[i].Side != Side.Humans) return false; ref readonly var o = ref _s[i]; x = o.X; z = o.Z; low = !o.Alive || o.Down; reach = r + 0.6f; return true; }
            if (KitPlace.IsGround(c)) { var g = KitPlace.GroundOf(c); if ((uint)g >= (uint)_gN || _gCount[g] == 0) return false; x = _gX[g]; z = _gZ[g]; low = true; return true; }
            if (KitPlace.IsBuilding(c) && _w is not null) { var num = KitPlace.BuildingOf(c); foreach (var s in _w.Buildings) if (s.Number == num) { if (!s.Stands || s.Side != Side.Humans) return false; x = s.X; z = s.Z; var d = KindOf(s); reach = r + MathF.Max(d.HalfWide, d.HalfDeep); return true; } }
            return false;
        }

        /// <summary>A man with a Give order: walks to the other side, hands it over (or kneels at a body or a pile and takes), then waits for the one thread. Any thread: writes only
        /// himself. True: that was his tick.</summary>
        private bool KitWalk(int i, ref Body b, FxList fx)
        {
            if ((uint)i >= (uint)_kgStage.Length || _kgStage[i] == 0) return false;
            if (!KitSpot(_kgOther[i], out var x, out var z, out var reach, out var low)) { _kgStage[i] = 0; if (b.Job == BodyJob.TakingFromDead) b.Job = BodyJob.None; return false; }
            var drop = _kgOther[i] == KitPlace.Drop; if (drop) { x = b.X; z = b.Z; }
            var takes = _kgCount[i] < 0 && (low || _kgItem[i] == 0); if ((b.PartsLost & 1) != 0 && StoreOf(_kgOther[i]) is not null) b.Job = BodyJob.ReArming; else if (takes) b.Job = BodyJob.TakingFromDead; // v031-melee: re-arming at a store
            if (_kgStage[i] == 1)
            {
                float dx = x - b.X, dz = z - b.Z; if (dx * dx + dz * dz > reach * reach) { var run = _d.Kinds[b.Kind].Run * b.Pace; if (!GoTo(i, ref b, x, z, -1, run, reach * 0.8f)) { Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run); return true; } }
                _kgStage[i] = 2; _kgTime[i] = 0;
            }
            Move(i, ref b, 0, 0, false); b.Up = false; if (!drop) { float dx = x - b.X, dz = z - b.Z; if (dx * dx + dz * dz > 0.01f) b.Yaw = Turn(b.Yaw, MathF.Atan2(dx, dz), 6 * Dt); }
            Do(ref b, low || drop ? Act.Loot : Act.Hand);
            if (_kgStage[i] == 2) { _kgTime[i] += Dt; if (_kgTime[i] >= MathF.Max(0.1f, (b.PartsLost & 1) != 0 && StoreOf(_kgOther[i]) is not null ? _d.Kills.Wound?.ReArm ?? 3 : _d.Items.Inventory?.HandSeconds ?? 1.5f)) _kgStage[i] = 3; } // v031-melee: re-arming, he kneels wound.reArm seconds
            return true;
        }

        /// <summary>A Give that is done: the things move, if he and the other side are still there and near. Item 0: everything small he can use (from the dead: cartridges that fit
        /// his weapon, grenades, smoke tins, med kits, and the rockets or charges his job uses; never a weapon: none lie about). One thread.</summary>
        private void KitDone(int i)
        {
            _kgStage[i] = 0; ref var b = ref _b[i]; if (b.Job == BodyJob.TakingFromDead) b.Job = BodyJob.None;
            if ((b.PartsLost & 1) != 0 && b.Able && StoreOf(_kgOther[i]) is { } store && KitSpot(_kgOther[i], out var sx, out var sz, out var sr, out _) && (sx - b.X) * (sx - b.X) + (sz - b.Z) * (sz - b.Z) <= (sr + 1.5f) * (sr + 1.5f)) { b.PartsLost &= unchecked((ushort)~1); b.Broken = false; } // v031-melee (plan 07 B.3): a new weapon from the store
            if (!Kitted(i) || !b.Able) return; var other = _kgOther[i];
            if (!KitSpot(other, out var x, out var z, out var reach, out _)) return; if (other != KitPlace.Drop && (x - b.X) * (x - b.X) + (z - b.Z) * (z - b.Z) > (reach + 1.5f) * (reach + 1.5f)) return;
            var me = KitPlace.Body(b.Id); var item = _kgItem[i]; var n = _kgCount[i];
            if (n < 0 && item > 0 && item < _itemFam.Length && _itemFam[item] is not (FamNone or FamLauncher) && StoreOf(other) is not null && AmmoItemOf(b) > 0) item = AmmoItemOf(b); // a store keeps rounds: he takes the cartridges of his own weapon
            if (item == 0) { Fold(i); Scavenge(i, other, me); return; }
            var moved = n > 0 ? Shift(me, other, item, n, b.X, b.Z) : Shift(other, me, item, -n, b.X, b.Z); if (moved > 0) Restow(i);
        }
        private void Scavenge(int i, int from, int me)
        {
            ref var b = ref _b[i]; var ammo = AmmoItemOf(b); var mounds = MoundItemOf(b); var x = b.X; var z = b.Z;
            if (ammo > 0) Shift(from, me, ammo, 1 << 16, x, z); if (_itGrenade > 0) Shift(from, me, _itGrenade, 1 << 16, x, z); if (_itMed > 0) Shift(from, me, _itMed, 1 << 16, x, z);
            if (_itSmoke > 0) Shift(from, me, _itSmoke, 1 << 16, x, z); if (_itFlare > 0 && b.Role == Role.Leader) Shift(from, me, _itFlare, 1 << 16, x, z); /* v0.3.2 (v032-field): the sergeant takes flares from the dead */ if (mounds > 0) Shift(from, me, mounds, 1 << 16, x, z); Restow(i);
        }

        /// <summary>A man moves to another place in the list (Detach.cs): his kit goes with him. One thread.</summary>
        private void InvMoved(int src, int dst)
        {
            if ((uint)src >= (uint)_invId.Length || (uint)dst >= (uint)_invId.Length) return; var had = Kitted(src); Fold(src);
            Array.Copy(_invItem, src * _invS, _invItem, dst * _invS, _invS); Array.Copy(_invCount, src * _invS, _invCount, dst * _invS, _invS); Array.Clear(_invItem, src * _invS, _invS); Array.Clear(_invCount, src * _invS, _invS);
            _invMags[dst] = _invMags[src]; _invGren[dst] = _invGren[src]; _invMounds[dst] = _invMounds[src]; _invFam[dst] = _invFam[src]; _invMoundItem[dst] = _invMoundItem[src]; _invState[dst] = _invState[src]; _invX[dst] = _invX[src]; _invZ[dst] = _invZ[src];
            _kgStage[dst] = 0; _kgStage[src] = 0; _invId[src] = -1; _invState[src] = InvNone;
            if (had) { _invId[dst] = _b[dst].Id; _b[dst].InvAt = dst * _invS + 1; } else { _invId[dst] = -1; _b[dst].InvAt = 0; }
        }

        // ---- what the window sees

        /// <summary>One man's kit (body Id): his things grouped by item, a stack to a slot as items.json "most" allows; his cartridges, grenades and rockets as he has them now.</summary>
        public int CopyKit(int body, Span<KitSlot> into)
        {
            if (_w is null || into.Length == 0) return 0; ItemTables(); /* after a load the tables are made again */ var i = SlotOf(body); if (i < 0 || !Kitted(i)) return 0; return CopyRow(i, into);
        }
        private int CopyRow(int i, Span<KitSlot> into)
        {
            ref readonly var b = ref _b[i]; var n = 0; var ammo = AmmoItemOf(b); var mi = MoundItemOf(b); var alive = b.Act != Act.Dead;
            for (var item = 1; item < _itemMost.Length && n < into.Length; item++)
            {
                var c = Count(i, item); if (alive) { if (item == ammo) c += b.Mags - _invMags[i]; else if (item == _itGrenade) c += b.Grenades - _invGren[i]; else if (item == mi) c += b.Mounds - _invMounds[i]; } // not yet folded: as he has them this moment
                n = Stacks(into, n, item, c);
            }
            return n;
        }
        private int Stacks(Span<KitSlot> into, int n, int item, int c)
        {
            var most = Math.Max(1, _itemMost[item]); while (c > 0 && n < into.Length) { var s = Math.Min(c, most); into[n++] = new KitSlot((ushort)item, (ushort)Math.Min(s, ushort.MaxValue)); c -= s; } return n;
        }

        /// <summary>What a container holds (KitPlace: a man or a dead man by body Id, a building, a pile): grouped by item. A store's cartridges by rounds as magazines of each weapon
        /// that has any in its stash ... shown once, as rifle cartridges, the way a store keeps them.</summary>
        public int CopyKitOf(int container, Span<KitSlot> into)
        {
            if (_w is null || into.Length == 0) return 0; ItemTables(); if (_itemMost.Length == 0) return 0;
            if (BodyOf(container) is >= 0 and var i) return CopyRow(i, into);
            var n = 0;
            if (StoreOf(container) is { } s) { for (var item = 1; item < _itemMost.Length && n < into.Length; item++) { var fam = _itemFam[item]; if (fam != FamNone && fam != FamLauncher && item != _ammoItem[FamRifle]) continue; var c = StoreHas(s, item); if (c > 0) into[n++] = new KitSlot((ushort)item, (ushort)Math.Min(c, ushort.MaxValue)); } return n; }
            if (KitPlace.IsGround(container) && KitPlace.GroundOf(container) is var p && p < _gN) { for (var item = 1; item < _itemMost.Length && n < into.Length; item++) n = Stacks(into, n, item, PileHas(p, item)); return n; }
            return 0;
        }

        /// <summary>Things lying on the ground, for the picture.</summary>
        public int CopyGround(Span<GroundView> into) { var n = Math.Min(_gN, into.Length); for (var k = 0; k < n; k++) into[k] = new GroundView(_gX[k], _gZ[k], _gItem[k], _gCount[k]); return n; }

        /// <summary>The window's names for the items, by item number (1 on; 0 is nothing): the shown word and its code name.</summary>
        public string ItemShown(int item) { var l = _d.Items.List; return l is not null && item >= 1 && item <= l.Length ? l[item - 1].Shown : ""; }
        public string ItemName(int item) { var l = _d.Items.List; return l is not null && item >= 1 && item <= l.Length ? l[item - 1].Name : ""; }
        public int ItemCount => _d.Items.List?.Length ?? 0;

        /// <summary>The container nearest X, Z within reach that a man may open (a dead man of ours, a pile, a store; a living mate when mates is true), or KitPlace.None.</summary>
        public int KitNear(float x, float z, float reach, int not = -1, bool mates = true)
        {
            if (_w is null) return KitPlace.None; InvSize(); var best = KitPlace.None; var bd = reach * reach;
            for (var i = 0; i < _invId.Length; i++)
            {
                if (!Kitted(i) || _b[i].Gone || _b[i].Id == not || !mates && _b[i].Act != Act.Dead) continue; var d = (_b[i].X - x) * (_b[i].X - x) + (_b[i].Z - z) * (_b[i].Z - z); if (d < bd) { bd = d; best = KitPlace.Body(_b[i].Id); }
            }
            var g = GroundNear(x, z, MathF.Sqrt(bd)); if (g >= 0) { bd = (_gX[g] - x) * (_gX[g] - x) + (_gZ[g] - z) * (_gZ[g] - z); best = KitPlace.Ground(g); }
            foreach (var s in _w.Buildings) { if (!KitStore(s)) continue; var r = MathF.Max(KindOf(s).HalfWide, KindOf(s).HalfDeep); var d = MathF.Max(0, Vector2.Distance(new(s.X, s.Z), new(x, z)) - r); if (d * d < bd) { bd = d * d; best = KitPlace.Building(s.Number); } }
            return best;
        }
    }
}
