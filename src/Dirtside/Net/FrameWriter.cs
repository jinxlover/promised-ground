using System.Buffers.Binary;
using System.IO.Compression;
using System.Linq.Expressions;
using System.Numerics;
using System.Reflection;
using System.Text;
using Dirtside.Sim;

namespace Dirtside.Net;

// v0.3 (mp-netwar): writing match frames (docs/ONLINE.md section 7). Little-endian; a str is a u16 byte length and UTF-8 (0xFFFF: null); a list is a varint count and its items.
// PackW is a byte buffer that grows only when a message is larger than any before it, so a running war writes without making garbage.

/// <summary>A growing little-endian byte writer, reused message after message (Clear).</summary>
public sealed class PackW
{
    private byte[] _b; public int Length;
    public PackW(int size = 4096) { _b = new byte[Math.Max(64, size)]; }
    public Span<byte> Written => _b.AsSpan(0, Length);
    public byte[] Buffer => _b;
    public void Clear() => Length = 0;

    private Span<byte> Take(int n) { if (Length + n > _b.Length) Array.Resize(ref _b, Math.Max(_b.Length * 2, Length + n)); var s = _b.AsSpan(Length, n); Length += n; return s; }
    public void U8(byte v) => Take(1)[0] = v;
    public void Bool(bool v) => U8(v ? (byte)1 : (byte)0);
    public void U16(ushort v) => BinaryPrimitives.WriteUInt16LittleEndian(Take(2), v);
    public void I16(short v) => BinaryPrimitives.WriteInt16LittleEndian(Take(2), v);
    public void I32(int v) => BinaryPrimitives.WriteInt32LittleEndian(Take(4), v);
    public void U32(uint v) => BinaryPrimitives.WriteUInt32LittleEndian(Take(4), v);
    public void I64(long v) => BinaryPrimitives.WriteInt64LittleEndian(Take(8), v);
    public void U64(ulong v) => BinaryPrimitives.WriteUInt64LittleEndian(Take(8), v);
    public void F32(float v) => BinaryPrimitives.WriteSingleLittleEndian(Take(4), v);
    public void F64(double v) => BinaryPrimitives.WriteDoubleLittleEndian(Take(8), v);
    public void F16(float v) => BinaryPrimitives.WriteHalfLittleEndian(Take(2), (Half)v);
    /// <summary>An unsigned number in 7-bit groups, low first.</summary>
    public void VarU(ulong v) { while (v >= 0x80) { U8((byte)(v | 0x80)); v >>= 7; } U8((byte)v); }
    /// <summary>A signed number, zigzagged, as VarU.</summary>
    public void VarI(long v) => VarU((ulong)((v << 1) ^ (v >> 63)));
    public void VarI32(int v) => VarI(v);
    public void VarU32(uint v) => VarU(v);
    /// <summary>u16 byte length and UTF-8, at most Wire.MostString bytes (a longer one is cut at a letter); null is 0xFFFF.</summary>
    public void Str(string? s)
    {
        if (s is null) { U16(0xFFFF); return; }
        var n = Encoding.UTF8.GetByteCount(s); var t = s; while (n > Wire.MostString && t.Length > 0) { t = t[..Math.Max(0, t.Length - Math.Max(1, (n - Wire.MostString) / 3))]; n = Encoding.UTF8.GetByteCount(t); }
        U16((ushort)n); Encoding.UTF8.GetBytes(t, Take(n));
    }
    /// <summary>A string list: varint count + 1 (0: null), then each str.</summary>
    public void Strs(IReadOnlyList<string>? list) { if (list is null) { VarU(0); return; } var n = Math.Min(list.Count, Wire.MostListItems); VarU((ulong)n + 1); for (var i = 0; i < n; i++) Str(list[i] ?? ""); }
    /// <summary>An int list: varint count + 1 (0: null), then each as a zigzag varint.</summary>
    public void Ints(IReadOnlyList<int>? list) { if (list is null) { VarU(0); return; } var n = Math.Min(list.Count, Wire.MostListItems); VarU((ulong)n + 1); for (var i = 0; i < n; i++) VarI32(list[i]); }
    /// <summary>A list of goods (BuildingInfo.Digs): varint count + 1 (0: null), then a byte each.</summary>
    public void Goods(Good[]? list) { if (list is null) { VarU(0); return; } var n = Math.Min(list.Length, Wire.MostListItems); VarU((ulong)n + 1); for (var i = 0; i < n; i++) U8((byte)list[i]); }
    public void Bytes(ReadOnlySpan<byte> b) => b.CopyTo(Take(b.Length));
    /// <summary>Room for a u32 to be filled later with <see cref="EndLength"/> (a section's length).</summary>
    public int BeginLength() { var at = Length; Take(4); return at; }
    public void EndLength(int at) => BinaryPrimitives.WriteUInt32LittleEndian(_b.AsSpan(at, 4), (uint)(Length - at - 4));
    /// <summary>A list of records with the packer.</summary>
    public void List<T>(ReadOnlySpan<T> items) { var n = Math.Min(items.Length, Wire.MostListItems); VarU((ulong)n); for (var i = 0; i < n; i++) Packer<T>.Write(this, items[i]); }
    public void One<T>(in T item) => Packer<T>.Write(this, item);
}

/// <summary>
/// Writes and reads one record (a readonly record struct of the war's view, a plain struct of fields, or a record class) member by member, in a fixed order both ends of
/// one build share: the widest public constructor's parameters (matched to properties by name and type), then other properties with a public setter, then public writable
/// fields. Numbers: int as a zigzag varint, uint as a varint, the rest at their size; enums by their underlying type; strings as PackW.Str; string lists; nested records.
/// Made once per type with System.Linq.Expressions; no allocation per record but its strings.
/// </summary>
public static class Packer<T>
{
    private static readonly Action<PackW, T> W; private static readonly Func<PackR, T> R;
    static Packer() { (W, R) = PackerMake.Make<T>(); }
    public static void Write(PackW w, T v) => W(w, v);
    public static T Read(PackR r) => R(r);
}

internal static class PackerMake
{
    private const BindingFlags Pub = BindingFlags.Public | BindingFlags.Instance;

    public static (Action<PackW, T>, Func<PackR, T>) Make<T>()
    {
        var t = typeof(T); var props = t.GetProperties(Pub).Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && p.GetMethod is { IsPublic: true }).OrderBy(p => p.MetadataToken).ToArray();
        var ctor = t.GetConstructors().Where(c => c.GetParameters().Length > 0 && c.GetParameters().All(a => props.Any(p => Same(p, a)))).OrderByDescending(c => c.GetParameters().Length).FirstOrDefault();
        var byCtor = ctor?.GetParameters().Select(a => props.First(p => Same(p, a))).ToArray() ?? [];
        var setters = props.Where(p => !byCtor.Contains(p) && p.SetMethod is { IsPublic: true }).ToArray();
        var fields = t.GetFields(Pub).Where(f => !f.IsInitOnly && !f.IsLiteral).OrderBy(f => f.MetadataToken).ToArray();
        if (ctor is null && !t.IsValueType && t.GetConstructor(Type.EmptyTypes) is null) throw new NotSupportedException($"No way to make a {t.Name} from the wire.");

        var w = Expression.Parameter(typeof(PackW), "w"); var v = Expression.Parameter(t, "v");
        var writes = new List<Expression>(); foreach (var p in byCtor.Concat(setters)) writes.Add(Put(w, Expression.Property(v, p), p.PropertyType)); foreach (var f in fields) writes.Add(Put(w, Expression.Field(v, f), f.FieldType));
        var write = Expression.Lambda<Action<PackW, T>>(writes.Count == 0 ? Expression.Empty() : Expression.Block(writes), w, v).Compile();

        var r = Expression.Parameter(typeof(PackR), "r"); var tmp = Expression.Variable(t, "x"); var body = new List<Expression>();
        body.Add(Expression.Assign(tmp, ctor is null ? (t.IsValueType ? Expression.Default(t) : Expression.New(t)) : Expression.New(ctor, ctor.GetParameters().Select((a, i) => Get(r, a.ParameterType)))));
        foreach (var p in setters) body.Add(Expression.Assign(Expression.Property(tmp, p), Get(r, p.PropertyType)));
        foreach (var f in fields) body.Add(Expression.Assign(Expression.Field(tmp, f), Get(r, f.FieldType)));
        body.Add(tmp); var read = Expression.Lambda<Func<PackR, T>>(Expression.Block([tmp], body), r).Compile();
        return (write, read);
    }

    private static bool Same(PropertyInfo p, ParameterInfo a) => string.Equals(p.Name, a.Name, StringComparison.OrdinalIgnoreCase) && p.PropertyType == a.ParameterType;

    private static Expression Call(Expression on, string name, Expression arg) => Expression.Call(on, on.Type.GetMethod(name, [arg.Type]) ?? throw new MissingMethodException(on.Type.Name, name), arg);

    private static Expression Put(ParameterExpression w, Expression value, Type mt)
    {
        if (mt.IsEnum) { var u = Enum.GetUnderlyingType(mt); return Put(w, Expression.Convert(value, u), u); }
        if (mt == typeof(byte)) return Call(w, nameof(PackW.U8), value);
        if (mt == typeof(sbyte)) return Call(w, nameof(PackW.U8), Expression.Convert(value, typeof(byte)));
        if (mt == typeof(bool)) return Call(w, nameof(PackW.Bool), value);
        if (mt == typeof(ushort)) return Call(w, nameof(PackW.U16), value);
        if (mt == typeof(short)) return Call(w, nameof(PackW.I16), value);
        if (mt == typeof(char)) return Call(w, nameof(PackW.U16), Expression.Convert(value, typeof(ushort)));
        if (mt == typeof(int)) return Call(w, nameof(PackW.VarI32), value);
        if (mt == typeof(uint)) return Call(w, nameof(PackW.VarU32), value);
        if (mt == typeof(long)) return Call(w, nameof(PackW.I64), value);
        if (mt == typeof(ulong)) return Call(w, nameof(PackW.U64), value);
        if (mt == typeof(float)) return Call(w, nameof(PackW.F32), value);
        if (mt == typeof(double)) return Call(w, nameof(PackW.F64), value);
        if (mt == typeof(string)) return Call(w, nameof(PackW.Str), value);
        if (mt == typeof(string[]) || mt == typeof(IReadOnlyList<string>)) return Call(w, nameof(PackW.Strs), Expression.Convert(value, typeof(IReadOnlyList<string>)));
        if (mt == typeof(int[]) || mt == typeof(IReadOnlyList<int>)) return Call(w, nameof(PackW.Ints), Expression.Convert(value, typeof(IReadOnlyList<int>)));
        if (mt == typeof(Good[])) return Call(w, nameof(PackW.Goods), value);
        if (mt.IsValueType || mt.IsClass) return Expression.Call(typeof(Packer<>).MakeGenericType(mt).GetMethod("Write")!, w, value);
        throw new NotSupportedException($"A {mt.Name} can't go on the wire.");
    }

    private static Expression Get(ParameterExpression r, Type mt)
    {
        Expression M(string name) => Expression.Call(r, typeof(PackR).GetMethod(name, Type.EmptyTypes) ?? throw new MissingMethodException(nameof(PackR), name));
        if (mt.IsEnum) return Expression.Convert(Get(r, Enum.GetUnderlyingType(mt)), mt);
        if (mt == typeof(byte)) return M(nameof(PackR.U8));
        if (mt == typeof(sbyte)) return Expression.Convert(M(nameof(PackR.U8)), typeof(sbyte));
        if (mt == typeof(bool)) return M(nameof(PackR.Bool));
        if (mt == typeof(ushort)) return M(nameof(PackR.U16));
        if (mt == typeof(short)) return M(nameof(PackR.I16));
        if (mt == typeof(char)) return Expression.Convert(M(nameof(PackR.U16)), typeof(char));
        if (mt == typeof(int)) return M(nameof(PackR.VarI32));
        if (mt == typeof(uint)) return M(nameof(PackR.VarU32));
        if (mt == typeof(long)) return M(nameof(PackR.I64));
        if (mt == typeof(ulong)) return M(nameof(PackR.U64));
        if (mt == typeof(float)) return M(nameof(PackR.F32));
        if (mt == typeof(double)) return M(nameof(PackR.F64));
        if (mt == typeof(string)) return M(nameof(PackR.Str));
        if (mt == typeof(string[]) || mt == typeof(IReadOnlyList<string>)) return Expression.Convert(M(nameof(PackR.Strs)), mt);
        if (mt == typeof(int[]) || mt == typeof(IReadOnlyList<int>)) return Expression.Convert(M(nameof(PackR.Ints)), mt);
        if (mt == typeof(Good[])) return M(nameof(PackR.Goods));
        if (mt.IsValueType || mt.IsClass) return Expression.Call(typeof(Packer<>).MakeGenericType(mt).GetMethod("Read")!, r);
        throw new NotSupportedException($"A {mt.Name} can't come off the wire.");
    }
}

/// <summary>Brotli for frames: packs a message body into a reusable buffer.</summary>
public sealed class Squeeze
{
    private byte[] _out = new byte[65536];
    /// <summary>The body packed (quality 4, window 22: quick enough for ten frames a second). Valid until the next call.</summary>
    public ReadOnlySpan<byte> Pack(ReadOnlySpan<byte> body)
    {
        var most = BrotliEncoder.GetMaxCompressedLength(body.Length); if (_out.Length < most) Array.Resize(ref _out, Math.Max(most, _out.Length * 2));
        return BrotliEncoder.TryCompress(body, _out, out var n, 4, 22) ? _out.AsSpan(0, n) : throw new InvalidOperationException("Brotli failed.");
    }
}

/// <summary>The small frames, written exactly as docs/ONLINE.md section 7 lays them out (kind, flags, body). Each writes into <paramref name="w"/> from its start.</summary>
public static class FrameWriter
{
    public static void Head(PackW w, FrameKind kind, FrameFlags flags = FrameFlags.None) { w.Clear(); w.U8((byte)kind); w.U8((byte)flags); }

    public static void Hello(PackW w, in HelloFrame h) { Head(w, FrameKind.Hello); w.U16((ushort)h.Proto); w.Str(Cut(h.Build, Wire.MostBuild)); w.Str(Cut(h.Data, 64)); w.U8((byte)h.Role); w.Str(Cut(h.Name, 16)); w.I64(h.LastTick); }
    public static void Ack(PackW w, in AckFrame a) { Head(w, FrameKind.Ack); w.I64(a.Tick); w.F32(a.CameraX); w.F32(a.CameraZ); w.F32(a.CameraWide); }
    public static void Order(PackW w, in OrderFrame o) { Head(w, FrameKind.Order); w.U32(o.Seq); OrderBody(w, o.Order); }
    /// <summary>An Order record's fields in order (frame 6 without seq; also an order inside an ask).</summary>
    public static void OrderBody(PackW w, in Order o) { w.U8((byte)o.Kind); w.I32(o.Group); w.F32(o.X); w.F32(o.Z); w.F32(o.ToX); w.F32(o.ToZ); w.I32(o.What); w.U8((byte)o.Shape); w.Bool(o.Then); w.U8(o.Dir); w.Bool(o.Force); w.I32(o.Man); }
    public static void Steer(PackW w, in SteerFrame s)
    {
        Head(w, FrameKind.Steer); var t = s.Steer; w.U32(s.Seq); w.I32(t.Body); w.F32(t.Move.X); w.F32(t.Move.Y); w.F32(t.Yaw); w.F32(t.Pitch); w.U16((ushort)t.Keys); w.F32(t.AimX); w.F32(t.AimZ); w.U8(t.View); w.I32(t.Craft); // v0.3.10 (v0310-hand): the aircraft whose gun is in hand, its Number, 0 none
    }
    public static void Answer(PackW w, in AnswerFrame a)
    {
        Head(w, FrameKind.Answer); w.U32(a.Seq); w.Bool(a.Passed); w.Str(a.BugWhy); w.Str(a.FetchWhy); w.Str(a.DetachWhy);
        var made = a.Made ?? []; var joined = a.Joined ?? []; w.U16((ushort)Math.Min(made.Length, Wire.MostListItems)); for (var i = 0; i < Math.Min(made.Length, Wire.MostListItems); i++) w.I32(made[i]);
        w.U16((ushort)Math.Min(joined.Length, Wire.MostListItems)); for (var i = 0; i < Math.Min(joined.Length, Wire.MostListItems); i++) w.I32(joined[i]); w.Bool(a.JoinRefused is not null); if (a.JoinRefused is not null) w.Str(a.JoinRefused);
    }
    public static void PauseWish(PackW w, in PauseWishFrame p) { Head(w, FrameKind.PauseWish); w.Bool(p.Pause); }
    public static void Pause(PackW w, in PauseFrame p) { Head(w, FrameKind.Pause); w.Bool(p.Paused); w.U8((byte)p.By); w.F32(p.SecondsLeft); w.U8(p.HumansLeft); w.U8(p.BugsLeft); }
    public static void Chat(PackW w, in ChatFrame c) { Head(w, FrameKind.Chat); w.Str(c.Text); }
    public static void Leave(PackW w) => Head(w, FrameKind.Leave);
    public static void End(PackW w, in EndFrame e) { Head(w, FrameKind.End); w.U8((byte)e.Winner); w.U8((byte)e.Why); w.I64(e.Tick); }
    public static void Resume(PackW w, in ResumeFrame r) { Head(w, FrameKind.Resume); w.I64(r.Tick); }
    public static void Again(PackW w, in AgainFrame a) { Head(w, FrameKind.Again); w.Bool(a.Wants); }

    private static string Cut(string? s, int most) => s is null ? "" : s.Length <= most ? s : s[..most];
}

// ---- The Frame body (docs/ONLINE.md 7.1): sections, panel lists and the body fields, shared by NetHost (writes) and RemoteWar (reads).

/// <summary>A Frame body's sections: each a u8 id and a u32 byte length.</summary>
public static class Sec
{
    public const byte Bodies = 1, Places = 2, Happenings = 3, Rounds = 4, Fog = 5, Panels = 6, Steer = 7, Ground = 8, Check = 9;
    /// <summary>v0.3.1 (protocol 2): the bodies that moved to another place in the list during the frame's ticks (ISimView.CopyMoved): a packer list of Moved, oldest first.</summary>
    public const byte Moved = 10;
    /// <summary>v0.3.10 (protocol 9): our aircraft the guest's side sees (IWar.CopyCraft): a packer list of CraftView, in every frame while there are any (a panel list would come too seldom for what flies).</summary>
    public const byte Craft = 11;
}

/// <summary>The panel lists inside the Panels section: each a u8 id, a u32 length, and its payload. Sent only when its bytes changed (every one in a full frame).</summary>
public enum Panel : byte
{
    Head = 1, Names, BuildingKinds, Recipes, Makes, Buildings, Stores, Stocks, Lines, Roads, Links, Patches, KnownBugs, AideLines, Kits, Tremors, Research, Heaves, Wrecks, Influence,
    Doomed, Lifts, Lights, Pieces, GroundItems, Vehicles, Heard, Groups, GroupMore, Nests, BugPlaces, Lessons, NestShells,
    /// <summary>v0.3.2 (protocol 3; contract). Calls: IWar.CopyCalls through the guest's eyes (a packer list of CallNow). CallInfos: IWar.CopyCallInfos (the ship's guest only; empty for the
    /// bugs). CrateKits: the guest's own weapon drops: u16 n, each a varint building Number and a packer list of KitLeftNow. Flares: IWar.CopyFlares (a packer list of FlareView, no fog).</summary>
    Calls, CallInfos, CrateKits, Flares,
    /// <summary>v0.3.3 (protocol 4; contract). Cracks: IWar.CopyCracks through the guest's eyes (a packer list of TremorView: the cracked rings over settled Lychs it sees; v033-pit).</summary>
    Cracks,
    /// <summary>v0.3.4 (protocol 5; contract). Mounts: IWar.CopyMounts, only those on buildings the guest's Buildings list holds (a packer list of MountView: v034-sky, v034-garrison).
    /// SkyRings: IBugWar.CopySkyRings for the bug guest only (a packer list of SkyRingNow; empty for the ship's guest; v034-thatch).</summary>
    Mounts, SkyRings,
    /// <summary>v0.3.9 (protocol 8; contract two). Stretchers: IWar.CopyStretchers: the ship's guest all, a bug guest those where it watches (a packer list of StretcherView; v039-medics).</summary>
    Stretchers,
    /// <summary>v0.3.10 (protocol 9; contract). Strips: IWar.CopyStrips (a bug guest: those it knows). Hangars, Asks: IWar.CopyHangars, CopyAsks, the ship's guest only. BurntWoods: IWar.CopyBurntWoods, no fog.</summary>
    Strips, Hangars, Asks, BurntWoods,
    /// <summary>v0.3.10 (protocol 9; v0310-rocket-bug). IWar.CopyRocketMarks, the ship's guest only (a packer list of RocketMarkNow).</summary>
    RocketMarks,
}

/// <summary>The war at a glance through the guest's eyes (Panel.Head): what IWar, IBugWar and BattleSim answer without a list. End: the rules' BattleEnd as a byte.
/// KindsSeen: bit k: the humans' records have seen body kind k (0 when the guest plays the bugs). HumansPerson, BugsPerson: PlayedByPerson of each side.
/// v0.3.1 (protocol 2): ChrismCost: IBugWar.ChrismCost (one Medbug). v0.3.3 (protocol 4; contract): LychCost: IBugWar.LychCost (one Lych, v033-pit); Ages: IWar.Ages through the guest's
/// eyes (v033-ages).</summary>
public readonly record struct HeadNow(bool AtWar, WarNow War, int WorkersGroup, BugNow Bug, Cost PsybugCost, bool Quiet, string QuietWhy, byte End, float PostHears, int InfluenceVersion,
    ulong KindsSeen, int FirstHousehold, bool HumansPerson, bool BugsPerson, Cost ChrismCost, Cost LychCost = default, AgeNow Ages = default);

/// <summary>A building's goods and queue (Panel.Stores), for the guest's own buildings that have any.</summary>
public readonly record struct StoreHead(int Building, int Stores, int Queue);

/// <summary>One body field group in a Bodies record's change mask (docs/ONLINE.md 7.1).</summary>
[Flags]
public enum BodyBits : uint
{
    None = 0, Ident = 1, Act = 1 << 1, Place = 1 << 2, Lift = 1 << 3, Yaw = 1 << 4, Velocity = 1 << 5, ActTime = 1 << 6, Health = 1 << 7, Parts = 1 << 8, Load = 1 << 9, Carrier = 1 << 10,
    Where = 1 << 11, Flags = 1 << 12, AimPitch = 1 << 13, Rack = 1 << 14, Job = 1 << 15, Move = 1 << 16, Wheel = 1 << 17, Charge = 1 << 18, Group = 1 << 19,
    /// <summary>v0.3.1 (protocol 2): a vehicle's roll (BodyView.Tip, f32); a part a Medbug grows back (GrowPart, Grow: u8 u8). Born goes with Ident (i32).</summary>
    Tip = 1 << 20, Grow = 1 << 21,
    /// <summary>v0.3.9 (protocol 8): what is seen on a man and who drags or carries him (Marks u16, Helper and Helper2 i32). Rank goes with Ident (u8, last).</summary>
    Marks = 1 << 22, All = (1 << 23) - 1,
}

/// <summary>Body fields on the wire: a place in millimetres (i32), the rest as BodyBits says. <see cref="Write"/> and <see cref="Read"/> mirror each other exactly.</summary>
public static class BodyWire
{
    public static int Mm(double v) => (int)Math.Clamp(Math.Round(v * 1000), int.MinValue + 1, int.MaxValue - 1);
    public static float Q16(float v) => (float)(Half)v;
    /// <summary>The bits on which <paramref name="now"/> differs from what the guest holds (<paramref name="was"/>), the act's time aside.</summary>
    public static BodyBits Differ(in BodyView now, int groupNow, in BodyView was, int groupWas)
    {
        var m = BodyBits.None;
        if (now.Kind != was.Kind || now.Side != was.Side || now.Look != was.Look || now.Level != was.Level || now.Slot != was.Slot || now.Role != was.Role || now.Officer != was.Officer || now.Born != was.Born || now.Rank != was.Rank) m |= BodyBits.Ident;
        if (now.Act != was.Act) m |= BodyBits.Act;
        if (Mm(now.X) != Mm(was.X) || Mm(now.Z) != Mm(was.Z)) m |= BodyBits.Place;
        if (!Same(now.Lift, was.Lift)) m |= BodyBits.Lift;
        if (!Same(now.Yaw, was.Yaw) || !Same(now.AimYaw, was.AimYaw)) m |= BodyBits.Yaw;
        if (!Same(Q16(now.Velocity.X), was.Velocity.X) || !Same(Q16(now.Velocity.Y), was.Velocity.Y)) m |= BodyBits.Velocity;
        if (!Same(Q16(now.Health), was.Health)) m |= BodyBits.Health;
        if (now.PartsLost != was.PartsLost) m |= BodyBits.Parts;
        if (now.Load != was.Load) m |= BodyBits.Load;
        if (now.Carrier != was.Carrier || now.Within != was.Within) m |= BodyBits.Carrier;
        if (now.Where != was.Where || now.By != was.By) m |= BodyBits.Where;
        if (now.Asleep != was.Asleep || now.Broken != was.Broken || now.Pose != was.Pose) m |= BodyBits.Flags;
        if (!Same(now.AimPitch, was.AimPitch)) m |= BodyBits.AimPitch;
        if (now.Rockets != was.Rockets || now.Legs != was.Legs) m |= BodyBits.Rack;
        if (now.Job != was.Job || now.JobOf != was.JobOf) m |= BodyBits.Job;
        if (now.Move != was.Move || now.Killer != was.Killer) m |= BodyBits.Move;
        if (!Same(Q16(now.Steer), was.Steer) || !Same(Q16(now.Slip), was.Slip)) m |= BodyBits.Wheel;
        if (now.Charge != was.Charge) m |= BodyBits.Charge;
        if (groupNow != groupWas) m |= BodyBits.Group;
        if (!Same(now.Tip, was.Tip)) m |= BodyBits.Tip;
        if (now.GrowPart != was.GrowPart || now.Grow != was.Grow) m |= BodyBits.Grow;
        if (now.Marks != was.Marks || now.Helper != was.Helper || now.Helper2 != was.Helper2) m |= BodyBits.Marks;
        return m;
    }
    private static bool Same(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);

    /// <summary>Writes the fields of <paramref name="m"/>.</summary>
    public static void Write(PackW w, BodyBits m, in BodyView b, int group)
    {
        if ((m & BodyBits.Ident) != 0) { w.U16(b.Kind); w.U8((byte)b.Side); w.U8(b.Look); w.U8(b.Level); w.U8(b.Slot); w.U8(b.Role); w.Bool(b.Officer); w.I32(b.Born); w.U8(b.Rank); }
        if ((m & BodyBits.Act) != 0) w.U8((byte)b.Act);
        if ((m & BodyBits.Place) != 0) { w.I32(Mm(b.X)); w.I32(Mm(b.Z)); }
        if ((m & BodyBits.Lift) != 0) w.F32(b.Lift);
        if ((m & BodyBits.Yaw) != 0) { w.F32(b.Yaw); w.F32(b.AimYaw); }
        if ((m & BodyBits.Velocity) != 0) { w.F16(b.Velocity.X); w.F16(b.Velocity.Y); }
        if ((m & BodyBits.ActTime) != 0) w.F32(b.ActTime);
        if ((m & BodyBits.Health) != 0) w.F16(b.Health);
        if ((m & BodyBits.Parts) != 0) w.U16(b.PartsLost);
        if ((m & BodyBits.Load) != 0) { w.U16(b.Load.Item); w.U16(b.Load.Amount); }
        if ((m & BodyBits.Carrier) != 0) { w.I32(b.Carrier); w.I32(b.Within); }
        if ((m & BodyBits.Where) != 0) { w.U8(b.Where); w.I32(b.By); }
        if ((m & BodyBits.Flags) != 0) { w.U8((byte)((b.Asleep ? 1 : 0) | (b.Broken ? 2 : 0))); w.U8((byte)b.Pose); }
        if ((m & BodyBits.AimPitch) != 0) w.F32(b.AimPitch);
        if ((m & BodyBits.Rack) != 0) { w.U8(b.Rockets); w.U8(b.Legs); }
        if ((m & BodyBits.Job) != 0) { w.U8(b.Job); w.U16(b.JobOf); }
        if ((m & BodyBits.Move) != 0) { w.U8(b.Move); w.I32(b.Killer); }
        if ((m & BodyBits.Wheel) != 0) { w.F16(b.Steer); w.F16(b.Slip); }
        if ((m & BodyBits.Charge) != 0) w.U8(b.Charge);
        if ((m & BodyBits.Group) != 0) w.I32(group);
        if ((m & BodyBits.Tip) != 0) w.F32(b.Tip);
        if ((m & BodyBits.Grow) != 0) { w.U8(b.GrowPart); w.U8(b.Grow); }
        if ((m & BodyBits.Marks) != 0) { w.U16((ushort)b.Marks); w.I32(b.Helper); w.I32(b.Helper2); }
    }

    /// <summary>What the guest holds after taking <paramref name="m"/> of <paramref name="now"/> onto <paramref name="held"/> (the host keeps this mirror; the guest does the same in Read).</summary>
    public static void Take(ref BodyView held, ref int heldGroup, BodyBits m, in BodyView now, int group)
    {
        if ((m & BodyBits.Ident) != 0) { held.Kind = now.Kind; held.Side = now.Side; held.Look = now.Look; held.Level = now.Level; held.Slot = now.Slot; held.Role = now.Role; held.Officer = now.Officer; held.Born = now.Born; held.Rank = now.Rank; }
        if ((m & BodyBits.Act) != 0) held.Act = now.Act;
        if ((m & BodyBits.Place) != 0) { held.X = Mm(now.X) / 1000.0; held.Z = Mm(now.Z) / 1000.0; }
        if ((m & BodyBits.Lift) != 0) held.Lift = now.Lift;
        if ((m & BodyBits.Yaw) != 0) { held.Yaw = now.Yaw; held.AimYaw = now.AimYaw; }
        if ((m & BodyBits.Velocity) != 0) held.Velocity = new System.Numerics.Vector2(Q16(now.Velocity.X), Q16(now.Velocity.Y));
        if ((m & BodyBits.ActTime) != 0) held.ActTime = now.ActTime;
        if ((m & BodyBits.Health) != 0) held.Health = Q16(now.Health);
        if ((m & BodyBits.Parts) != 0) held.PartsLost = now.PartsLost;
        if ((m & BodyBits.Load) != 0) held.Load = now.Load;
        if ((m & BodyBits.Carrier) != 0) { held.Carrier = now.Carrier; held.Within = now.Within; }
        if ((m & BodyBits.Where) != 0) { held.Where = now.Where; held.By = now.By; }
        if ((m & BodyBits.Flags) != 0) { held.Asleep = now.Asleep; held.Broken = now.Broken; held.Pose = now.Pose; }
        if ((m & BodyBits.AimPitch) != 0) held.AimPitch = now.AimPitch;
        if ((m & BodyBits.Rack) != 0) { held.Rockets = now.Rockets; held.Legs = now.Legs; }
        if ((m & BodyBits.Job) != 0) { held.Job = now.Job; held.JobOf = now.JobOf; }
        if ((m & BodyBits.Move) != 0) { held.Move = now.Move; held.Killer = now.Killer; }
        if ((m & BodyBits.Wheel) != 0) { held.Steer = Q16(now.Steer); held.Slip = Q16(now.Slip); }
        if ((m & BodyBits.Charge) != 0) held.Charge = now.Charge;
        if ((m & BodyBits.Group) != 0) heldGroup = group;
        if ((m & BodyBits.Tip) != 0) held.Tip = now.Tip;
        if ((m & BodyBits.Grow) != 0) { held.GrowPart = now.GrowPart; held.Grow = now.Grow; }
        if ((m & BodyBits.Marks) != 0) { held.Marks = now.Marks; held.Helper = now.Helper; held.Helper2 = now.Helper2; }
        held.Id = now.Id;
    }
}
