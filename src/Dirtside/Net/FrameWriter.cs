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
    public void Strs(IReadOnlyList<string>? list) { if (list is null) { VarU(0); return; } var n = Math.Min(list.Count, Wire.MostListItems); VarU((ulong)n); for (var i = 0; i < n; i++) Str(list[i] ?? ""); }
    public void Ints(IReadOnlyList<int>? list) { if (list is null) { VarU(0); return; } var n = Math.Min(list.Count, Wire.MostListItems); VarU((ulong)n); for (var i = 0; i < n; i++) VarI32(list[i]); }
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
        Head(w, FrameKind.Steer); var t = s.Steer; w.U32(s.Seq); w.I32(t.Body); w.F32(t.Move.X); w.F32(t.Move.Y); w.F32(t.Yaw); w.F32(t.Pitch); w.U16((ushort)t.Keys); w.F32(t.AimX); w.F32(t.AimZ); w.U8(t.View);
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
