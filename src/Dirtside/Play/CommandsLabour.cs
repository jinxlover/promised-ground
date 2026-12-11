using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.2 (v032-workers; plan E:/Dirtside-data/v032-prep/plan-v032-workers.md). G02: labourers are picked one by one, as a base builder's workers are: a click takes one, Shift adds
// or takes him out, Ctrl every labourer on the window, twice follows him, a box over labourers (and no soldiers) takes them. With labourers in hand a right click sends them
// (CommandsIntent.cs HandsWant); the rules take one Labour order per block of 32 body places (Orders.cs). G03: the idle labourers: the "/" key (Ctrl: all of them) and the third idle
// button (CommandsRts.cs). G24: the Mend box with Engineers or a Construction Vehicle in hand (MendTool.cs). Nothing here makes garbage in a frame: fixed arrays, words kept.
public sealed partial class Commands
{
    private const int MostHands = 240; // the war's labourer places (BattleSim WorkerSlots)
    /// <summary>The labourers in hand: body Ids, sorted, the first _handsN. Beside each, what he carries (the good and how many), asked every interface.json rts.idleEvery seconds.</summary>
    private readonly int[] _hands = new int[MostHands], _boxHands = new int[MostHands]; private readonly byte[] _handGood = new byte[MostHands]; private readonly ushort[] _handMany = new ushort[MostHands];
    private readonly bool[] _handSeen = new bool[MostHands]; private int _handsN, _boxHandsN, _clickedHand = -1, _idleHandTurn = -1; private float _handsAt = -9;

    /// <summary>The labourers in hand (body Ids), for the panel and the tests.</summary>
    public ReadOnlySpan<int> Hands => _hands.AsSpan(0, _handsN);
    private int HandAt(int id) => Array.BinarySearch(_hands, 0, _handsN, id);
    /// <summary>One of our labourers, on his feet (a labourer is no group the player commands: GroupOf says -1).</summary>
    private static bool Labourer(in BodyView b) => b.Side == Side.Humans && _me == Side.Humans && b.Role == RoleHand && b.Act is not (Act.Dead or Act.Wounded);
    /// <summary>A labourer with nothing to do now: idle, or waiting (by a home or depot, where he was sent, or by a store with nothing to carry).</summary>
    private static bool IdleLabourer(in BodyView b) => Labourer(b) && !b.Broken && (BodyJob)b.Job is BodyJob.Idle or BodyJob.Waiting;

    /// <summary>One labourer into the hand (the hand holds labourers or others, never both). False: the hand is full.</summary>
    private bool AddHand(int id)
    {
        if (_handsN == 0) { _chosen.Clear(); _menN = _partialN = 0; } _truckN = 0; var at = HandAt(id); if (at >= 0) return true; if (_handsN == MostHands) return false; at = ~at;
        Array.Copy(_hands, at, _hands, at + 1, _handsN - at); Array.Copy(_handGood, at, _handGood, at + 1, _handsN - at); Array.Copy(_handMany, at, _handMany, at + 1, _handsN - at);
        _hands[at] = id; _handGood[at] = 0; _handMany[at] = 0; _handsN++; _handsAt = -9; return true;
    }
    private void RemoveHandAt(int k)
    {
        Array.Copy(_hands, k + 1, _hands, k, _handsN - k - 1); Array.Copy(_handGood, k + 1, _handGood, k, _handsN - k - 1); Array.Copy(_handMany, k + 1, _handMany, k, _handsN - k - 1); _handsN--;
    }

    /// <summary>A click on one of our labourers: him only. Shift adds him or takes him out; Ctrl every labourer on the window (Shift: added); twice: him, and the camera follows him.</summary>
    private void PickHand(PlayContext c, int body, PlayInput input)
    {
        if (input.Ctrl) { HandsOnScreen(c, input.Shift); _clickedHand = -1; return; }
        var twice = body == _clickedHand && _now - _lastClick < DoubleClick; _clickedHand = body; _clicked = -1; _clickedMan = -1; _lastClick = _now;
        if (twice) { ClearAll(); AddHand(body); _followBody = body; _followGroup = -1; StartFollow(c, FollowingHand); return; }
        if (!input.Shift || _handsN == 0) { ClearAll(); AddHand(body); c.Deeds.Did("select labourer"); return; }
        if (HandAt(body) is >= 0 and var k) RemoveHandAt(k); else AddHand(body);
    }
    private const string FollowingHand = "Following: a labourer (Esc)";

    /// <summary>Ctrl+click on a labourer: every labourer of ours on the window as last drawn.</summary>
    private void HandsOnScreen(PlayContext c, bool add)
    {
        if (!add || _handsN == 0) ClearAll(); foreach (ref readonly var b in c.Battle.Bodies) if (Labourer(b) && !b.Broken && Seen(c, (float)b.X, (float)b.Z, b.Lift + 0.9f) && !AddHand(b.Id)) break;
        c.Deeds.Did("select labourers");
    }

    /// <summary>A box over labourers and no soldiers: those labourers (Shift: added to those in hand).</summary>
    private void TakeHands(PlayContext c)
    {
        for (var k = 0; k < _boxHandsN; k++) if (!AddHand(_boxHands[k])) break; _boxHandsN = 0; c.Deeds.Did("select labourers");
    }

    /// <summary>Every frame, from MenTick: dead or fallen labourers leave the hand and what each carries is read (every rts.idleEvery seconds); the hand is copied to PlayContext.Hands.</summary>
    private void HandsTick(PlayContext c)
    {
        if (_handsN > 0 && (_now - _handsAt >= InterfaceData.Now.Rts.IdleEvery || _now < _handsAt))
        {
            _handsAt = _now; Array.Clear(_handSeen, 0, _handsN);
            foreach (ref readonly var b in c.Battle.Bodies) { if (b.Role != RoleHand || b.Side != Side.Humans) continue; var k = HandAt(b.Id); if (k < 0 || !Labourer(b)) continue; _handSeen[k] = true; _handGood[k] = b.Load.Any ? (byte)Math.Min(b.Load.Item, (ushort)255) : (byte)0; _handMany[k] = b.Load.Amount; }
            var n = 0; for (var k = 0; k < _handsN; k++) if (_handSeen[k]) { _hands[n] = _hands[k]; _handGood[n] = _handGood[k]; _handMany[n] = _handMany[k]; n++; } _handsN = n;
        }
        if (_handsN > 0 || c.HandsN > 0) { Array.Copy(_hands, c.Hands, Math.Min(_handsN, c.Hands.Length)); c.HandsN = Math.Min(_handsN, c.Hands.Length); }
    }

    /// <summary>One Labour order for each block of 32 body places among these labourers (Orders.cs: Group = the block, Man = the mask of its places; a body's place is its Id's low 16 bits).
    /// Given straight to the battle: the hands' own Give would read the mask as a man and the block as a squad. Returns the orders given.</summary>
    internal static int GiveLabour(PlayContext c, ReadOnlySpan<int> ids, byte dir, int what, float x = 0, float z = 0)
    {
        Span<int> blocks = stackalloc int[16]; Span<int> masks = stackalloc int[16]; var n = 0;
        foreach (var id in ids) { var slot = id & 0xFFFF; var block = slot >> 5; var at = blocks[..n].IndexOf(block); if (at < 0) { if (n == blocks.Length) continue; at = n++; blocks[at] = block; masks[at] = 0; } masks[at] |= 1 << (slot & 31); }
        var before = 0; // Dir 3: What is how many of those sent came before the block, so each man takes his own spot round the point
        for (var k = 0; k < n; k++) { c.Battle.Give(new Order(OrderKind.Labour, blocks[k], x, z, What: dir == 3 ? before : what, Dir: dir, Man: masks[k])); before += System.Numerics.BitOperations.PopCount((uint)masks[k]); } return n;
    }
    /// <summary>The labourers in hand are sent: Dir 0 a building (What -1: back to the automatic share), 1 a wreck, 2 the outline placed last, 3 the ground at x, z, 4 back to the ship.</summary>
    private void GiveHands(PlayContext c, byte dir, int what, float x = 0, float z = 0) { if (_handsN == 0) return; GiveLabour(c, _hands.AsSpan(0, _handsN), dir, what, x, z); LastOrder = new Order(OrderKind.Labour, -1, x, z, What: what, Dir: dir); }

    /// <summary>The panel's Back to work: every labourer in hand goes back to the automatic share.</summary>
    private void BackToWork(PlayContext c) { if (_handsN == 0) return; GiveHands(c, 0, -1); Say("Back to work"); c.Deeds.Did("order work"); }
    /// <summary>v0.3.4 (v034-stores, B28): the panel's Back to the ship: every labourer in hand walks back to the ship and is gone; their beds are free (Labour Dir 4).</summary>
    private void BackToShip(PlayContext c) { if (_handsN == 0) return; GiveHands(c, 4, -1); Say("Back to the ship"); c.Deeds.Did("order sleep"); }

    // ---- The labourers' cards (CommandPanel.cs): "carriers show their load"

    private string _handWords = ""; private (int Id, int Hp, int Good, int Many) _handWordsOf = (-1, 0, 0, 0);
    /// <summary>A labourer's card: the worker's picture, or while he carries the good's own icon and how many under it; his health along the bottom. The hover says it in words.</summary>
    private void HandCard(PlayContext c, IUi ui, int k, Vector2 p, Vector2 s, in ManInfo man)
    {
        var id = _cardIds[k]; var h = HandAt(id); var good = h >= 0 ? _handGood[h] : 0; var many = h >= 0 ? _handMany[h] : 0; var load = good > 0 && many > 0;
        ui.Box(p - new Vector2(1, 1), s + new Vector2(2, 2), White with { W = 0.6f }, 3); ui.Box(p, s, InkOf(RoleHand), 3);
        var pic = MathF.Min(s.X - 10, s.Y * 0.46f); var name = load ? CostCard.IconOf((Good)good) : RolePicture(RoleHand);
        if (ui is Ui ru && ru.HasIcon(name)) ru.Icon(name, p + new Vector2((s.X - pic) / 2, 2), pic); else ui.TextAt(p + new Vector2(s.X / 2, 3), load ? "LD" : "WK", White, 13, true);
        if (load) ui.TextAt(p + new Vector2(s.X / 2, 3 + pic), Num(many), Ui.Bone, 12, true);
        var at = p + new Vector2(3, s.Y - 7); var wide = s.X - 6; ui.Box(at, new Vector2(wide, 3), new Vector4(0.1f, 0.1f, 0.1f, 0.85f)); ui.Box(at, new Vector2(wide * Math.Clamp(man.Health, 0.02f, 1), 3), man.Health < 0.35f ? Red : Green);
        if (k == _cardOver) ui.Hint(p, s, HandWords(c, id, man, good, many));
    }
    /// <summary>"Labourer. Health 80%. Hauling 10 iron": made again only when he changes.</summary>
    private string HandWords(PlayContext c, int id, in ManInfo m, int good, int many)
    {
        var key = (id, (int)(m.Health * 100), good, many); if (key == _handWordsOf) return _handWords; _handWordsOf = key;
        var load = good > 0 && many > 0 && c.War is { } w ? $". Hauling {many} {w.NameOf((Good)good).ToLowerInvariant()}" : "";
        return _handWords = $"Labourer. Health {(int)(m.Health * 100)}%{load}";
    }

    // ---- G03: the idle labourers

    /// <summary>"/": the next idle labourer (after the last one picked, by body place) alone in hand, and the camera goes to him. Ctrl: all of them, the camera stays.</summary>
    private void IdleHands(PlayContext c, bool all)
    {
        if (c.War is null || c.BugsPlayed || _me != Side.Humans) return;
        if (all)
        {
            ClearAll(); c.ChosenBuilding = -1; foreach (ref readonly var b in c.Battle.Bodies) if (IdleLabourer(b) && !AddHand(b.Id)) break;
            if (_handsN == 0) Say(NoIdleHands); else c.Deeds.Did("idle labourers"); return;
        }
        int best = -1, first = -1, bestSlot = int.MaxValue, firstSlot = int.MaxValue; Vector2 bestAt = default, firstAt = default;
        foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (!IdleLabourer(b)) continue; var slot = b.Id & 0xFFFF; var at = new Vector2((float)b.X, (float)b.Z);
            if (slot > _idleHandTurn && slot < bestSlot) { bestSlot = slot; best = b.Id; bestAt = at; } if (slot < firstSlot) { firstSlot = slot; first = b.Id; firstAt = at; }
        }
        if (best < 0) { best = first; bestSlot = firstSlot; bestAt = firstAt; } if (best < 0) { Say(NoIdleHands); return; }
        _idleHandTurn = bestSlot; ClearAll(); c.ChosenBuilding = -1; AddHand(best); c.Go(bestAt, MathF.Min(c.Camera.ViewWidthMetres, 160)); c.Deeds.Did("idle labourers");
    }
    private const string NoIdleHands = "No idle labourers";
    private int _idleHandsCount; private float _idleHandsAt = -9;
    /// <summary>How many labourers are idle, counted every rts.idleEvery seconds (not each frame).</summary>
    private int CountIdleHands(PlayContext c)
    {
        if (_now - _idleHandsAt < InterfaceData.Now.Rts.IdleEvery && _now >= _idleHandsAt) return _idleHandsCount; _idleHandsAt = _now; var n = 0;
        if (!c.BugsPlayed && _me == Side.Humans) foreach (ref readonly var b in c.Battle.Bodies) if (b.Role == RoleHand && IdleLabourer(b)) n++; return _idleHandsCount = n;
    }

    // ---- G24: the Mend box

    private readonly MendTool _mendTool = new();
    /// <summary>Engineers or a Construction Vehicle are in hand (they take the Mend box).</summary>
    private bool MendersInHand() { for (var i = 0; i < _n; i++) if (_g[i].Kind is GroupKind.Engineers or GroupKind.Plough && _g[i].Side == _me && _chosen.Contains(_g[i].Number)) return true; return false; }
    /// <summary>The panel's Mend button: the box opens.</summary>
    private void MendArm(PlayContext c) { if (!MendersInHand()) return; _hand = Hand.MendBox; _mendTool.Open(); _saidUntil = 0; c.Deeds.Did("order mend box"); }

    /// <summary>Hand.MendBox, each frame: the drag and the let go. Each team in hand is given its share: Mend Dir 1 with What = its place k among n as k + 1000 * n (Shift: after what it does).</summary>
    partial void MendBoxHand(PlayContext c, PlayInput input)
    {
        if (!MendersInHand()) { _hand = Hand.Free; _mendTool.Close(); return; }
        var state = _mendTool.Update(c, input, out var from, out var to, out var then);
        if (state == MendTool.Step.Given)
        {
            var n = 0; for (var i = 0; i < _n; i++) if (_g[i].Kind is GroupKind.Engineers or GroupKind.Plough && _g[i].Side == _me && _chosen.Contains(_g[i].Number)) n++;
            var k = 0; for (var i = 0; i < _n; i++) if (_g[i].Kind is GroupKind.Engineers or GroupKind.Plough && _g[i].Side == _me && _chosen.Contains(_g[i].Number)) Give(c, new Order(OrderKind.Mend, _g[i].Number, from.X, from.Y, to.X, to.Y, What: k++ + 1000 * n, Then: then, Dir: 1));
            _sent = (from + to) / 2; _sentAt = _now; _sentWar = false; Say(_mendTool.Count > 0 ? "They mend them" : "Nothing to mend"); c.Deeds.Did("order mend");
        }
        if (state != MendTool.Step.Open) _hand = Hand.Free;
    }
}
