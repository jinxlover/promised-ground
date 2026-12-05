using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json.Serialization;

namespace Dirtside.Sim.Save;

/// <summary>How a type looked when a save was written. Kept in the save.</summary>
internal sealed record TypeNote(string Name, int Size, FieldNote[]? Fields = null, Dictionary<string, long>? Names = null)
{
    [JsonIgnore] public Dictionary<string, FieldNote> ByName { get; } = (Fields ?? []).ToDictionary(f => f.Name);
}
internal sealed record FieldNote(string Name, string Type, int At);

/// <summary>One field and what is to be done with it. At: where it lies, from the first field on. Fixed: another thing can't be put there.</summary>
internal sealed record Field(string Name, FieldInfo Info, Shape Shape, int At, bool Fixed, bool Grows, Field? Against, object? Starts);

/// <summary>
/// How things of one type are written down and read back, worked out from the type itself, so that a new field needs no work. Objects keep who they are: what two places hold
/// together, they hold together again. What the freshly made world has already is filled in, not replaced, so whatever is <see cref="MadeAttribute"/> in it stays.
/// </summary>
internal abstract class Shape(Type type)
{
    [Made("worked out from the code")] private static readonly ConcurrentDictionary<Type, Shape> All = new();
    internal const BindingFlags Every = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    public Type Type => type; public string Name { get; } = NameOf(type);
    /// <summary>Bytes it takes where it stands (an object: the reference). Plain: those bytes say all there is.</summary>
    public virtual int Size => 8; public virtual bool Plain => false;
    public abstract void Write(Out o, ref byte at);
    public abstract void Read(In i, ref byte at);
    public abstract void Compare(Differ d, ref byte a, ref byte b, string path);
    public virtual IEnumerable<Shape> Parts => [];
    public virtual TypeNote? Note => null;
    /// <summary>Why nothing of this type can be saved, or null. Said by whoever has a field of it.</summary>
    public virtual string? Wrong => null;
    /// <summary>What is wrong inside, in words for whoever wrote it.</summary>
    public virtual IEnumerable<string> Faults => [];

    public static Shape Of(Type t) => All.TryGetValue(t, out var s) ? s : All.GetOrAdd(t, Make(t));

    private static Shape Make(Type t)
    {
        if (t == typeof(string)) return new TextShape(); if (t.IsPointer || t.IsByRefLike || t == typeof(nint) || t == typeof(nuint)) return new WrongShape(t, "points into memory"); if (t.IsPrimitive || t.IsEnum) return new PlainShape(t);
        if (typeof(Delegate).IsAssignableFrom(t)) return new WrongShape(t, "is a method, not a thing"); if (t.IsArray) return new ArrayShape(t); if (t.IsValueType) return AllPlain(t) ? new PlainShape(t) : new StructShape(t);
        if (t.IsGenericType)
        {
            var g = t.GetGenericTypeDefinition(); var of = t.GetGenericArguments(); Shape New(Type shape, params object[] more) => (Shape)Activator.CreateInstance(shape.MakeGenericType(of), more)!;
            if (g == typeof(List<>)) return New(typeof(ListShape<>)); if (g == typeof(Dictionary<,>) || g == typeof(SortedDictionary<,>)) return New(typeof(TableShape<,>), t); if (g == typeof(HashSet<>) || g == typeof(SortedSet<>) || g == typeof(Queue<>) || g == typeof(Stack<>)) return New(typeof(BagShape<>), t);
        }
        if (t.IsInterface) return new WrongShape(t, "doesn't say what is kept in it (an interface)"); if (t.Assembly == typeof(object).Assembly || t.Namespace?.StartsWith("System") == true) return new WrongShape(t, "belongs to .NET, and Shapes.cs has no way for it"); return new ClassShape(t);
    }
    private static bool AllPlain(Type t) => t.IsPrimitive && t != typeof(nint) && t != typeof(nuint) || t.IsEnum || t.IsValueType && !t.IsByRefLike && t.GetFields(Every).All(f => !HasMade(f) && AllPlain(f.FieldType));

    /// <summary>A type's name without versions: the same in every build.</summary>
    public static string NameOf(Type t) => t.IsArray ? $"{NameOf(t.GetElementType()!)}[{new string(',', t.GetArrayRank() - 1)}]" : t.IsGenericType ? $"{t.Name}<{string.Join(", ", t.GetGenericArguments().Select(NameOf))}>" : t.IsPrimitive || t == typeof(string) ? t.Name : (t.FullName ?? t.Name).Replace('+', '.');

    // ---- Marks

    /// <summary>A field as it is called in the code: a property's field like the property.</summary>
    private static string Called(FieldInfo f) { var n = f.Name; return n[0] == '<' && n.IndexOf('>') is > 1 and var e ? n[1..e] : n; }
    internal static string Key(FieldInfo f) { var n = f.DeclaringType!.Name; return (n.IndexOf('`') is > 0 and var g ? n[..g] : n) + "." + Called(f); }
    private static T? Mark<T>(FieldInfo f) where T : Attribute => f.GetCustomAttribute<T>() ?? (f.Name[0] == '<' ? f.DeclaringType!.GetProperty(Called(f), Every | BindingFlags.Static)?.GetCustomAttribute<T>() : null);
    private static bool MadeType(Type t) { while (true) { if (t.IsArray) t = t.GetElementType()!; else if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>)) t = t.GetGenericArguments()[0]; else return t.IsDefined(typeof(MadeAttribute), false) || Marks.Made.ContainsKey(t.Name); } }
    internal static bool HasMade(FieldInfo f) => Mark<MadeAttribute>(f) is not null || Marks.Made.ContainsKey(Key(f)) || MadeType(f.FieldType);

    /// <summary>The fields of a class (its parents' first) or struct that are saved, and how many aren't.</summary>
    protected static Field[] FieldsOf(Type t, out int made)
    {
        made = 0; var l = new List<Field>(); var line = new Stack<Type>(); for (var b = t; b is not null && b != typeof(object) && b != typeof(ValueType); b = b.BaseType) line.Push(b);
        foreach (var b in line) foreach (var f in b.GetFields(Every).OrderBy(f => f.MetadataToken))
        {
            if (HasMade(f)) { made++; continue; } var against = Mark<AgainstAttribute>(f)?.Field ?? Marks.Against.GetValueOrDefault(Key(f)); Field? other = null;
            if (against is not null) { var o = b.GetField(against, Every) ?? throw new InvalidOperationException($"{Key(f)} is saved against {against}, which isn't there."); other = new Field(against, o, Of(o.FieldType), Offset(t, o), true, false, null, null); }
            l.Add(new Field(Called(f), f, Of(f.FieldType), Offset(t, f), f.IsInitOnly, Mark<GrowsAttribute>(f) is not null || Marks.Grows.Contains(Key(f)), other, Mark<StartsAttribute>(f)?.Value));
        }
        return [.. l];
    }

    /// <summary>Where a field lies: the difference of two addresses in the same thing, so it doesn't matter if that moves meanwhile.</summary>
    private static int Offset(Type t, FieldInfo f)
    {
        var m = new DynamicMethod("offset", typeof(int), [typeof(object)], typeof(Shape).Module, true); var il = m.GetILGenerator();
        if (t.IsValueType) { var v = il.DeclareLocal(t); il.Emit(OpCodes.Ldloca, v); il.Emit(OpCodes.Ldflda, f); il.Emit(OpCodes.Ldloca, v); } else { il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldflda, f); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldflda, typeof(Raw).GetField(nameof(Raw.First))!); }
        il.Emit(OpCodes.Sub); il.Emit(OpCodes.Conv_I4); il.Emit(OpCodes.Ret); return m.CreateDelegate<Func<object?, int>>()(t.IsValueType ? null : RuntimeHelpers.GetUninitializedObject(t));
    }
    private sealed class Raw { public byte First; }
    /// <summary>The first byte of an object's fields.</summary>
    protected static ref byte Inside(object o) => ref Unsafe.As<Raw>(o).First;
    protected static ref object? Ref(ref byte at) => ref Unsafe.As<byte, object?>(ref at);
    protected static ref byte First(Array a) => ref MemoryMarshal.GetArrayDataReference(a);

    // ---- The fields of a class or struct

    protected static void WriteFields(Out o, Field[] fields, ref byte first)
    {
        foreach (var f in fields)
        {
            ref var at = ref Unsafe.Add(ref first, f.At); if (f.Shape.Plain) { o.Bytes(ref at, f.Shape.Size); continue; } if (f.Against is null) { f.Shape.Write(o, ref at); continue; }
            var a = (Array?)Ref(ref at); var b = (Array?)Ref(ref Unsafe.Add(ref first, f.Against.At)); if (a is null) { o.Count(0); continue; } o.Count(1 + a.LongLength); if (a.Length == 0) continue; var like = b is not null && b.Length == a.Length; o.Byte(like ? (byte)1 : (byte)0);
            o.Row(ref First(a), a.LongLength * ((ArrayShape)f.Shape).Each.Size, ref like ? ref First(b!) : ref Unsafe.NullRef<byte>());
        }
    }

    protected static void ReadFields(In i, Field[] fields, TypeNote note, string type, ref byte first)
    {
        foreach (var n in note.Fields!)
        {
            Field? f = null; foreach (var x in fields) if (x.Name == n.Name) { f = x; break; } if (f is null) { i.Skip(i.Old.SizeOf(n.Type)); continue; } // the notes were gone through before: only plain numbers can be gone
            ref var at = ref Unsafe.Add(ref first, f.At); i.Where = type + "." + f.Name; if (f.Against is null) { i.Fixed = f.Fixed; i.Grows = f.Grows; f.Shape.Read(i, ref at); i.Fixed = i.Grows = false; continue; }
            var many = i.Count() - 1; if (many < 0) { Ref(ref at) = null; continue; } var of = ((ArrayShape)f.Shape).Each; var a = (Array?)Ref(ref at); if (a is null || a.Length != many) { if (f.Fixed) throw OldShapes.Other($"{i.Where} has {a?.Length ?? 0} places, the save has {many}"); Ref(ref at) = a = Array.CreateInstance(of.Type, many); }
            if (many == 0) continue; var like = i.Byte() == 1; var b = (Array?)Ref(ref Unsafe.Add(ref first, f.Against.At)); if (like && (b is null || b.Length != many) || !i.Old.Same(of)) throw OldShapes.Other($"{i.Where} or {f.Against.Name} is another kind of array now"); i.Row(ref First(a), (long)many * of.Size, ref like ? ref First(b!) : ref Unsafe.NullRef<byte>());
        }
    }

    protected static void CompareFields(Differ d, Field[] fields, ref byte a, ref byte b, string path) { foreach (var f in fields) { if (d.Enough) return; f.Shape.Compare(d, ref Unsafe.Add(ref a, f.At), ref Unsafe.Add(ref b, f.At), path + "." + f.Name); } }
    protected static FieldNote[] Notes(Field[] fields) => [.. fields.Select(f => new FieldNote(f.Name, f.Shape.Name, f.At))];
    protected static IEnumerable<string> FieldFaults(Type t, Field[] fields)
    {
        var name = NameOf(t); foreach (var f in fields)
        {
            if (f.Shape.Wrong is { } w) yield return $"{name}.{f.Name} ({f.Shape.Name}) can't be saved: it {w}. Keep it as plain things, or mark it [Made(\"how it comes back\")].";
            if (f.Against is { } a && (f.Shape is not ArrayShape { Each.Plain: true } || a.Info.FieldType != f.Info.FieldType || !HasMade(a.Info))) yield return $"{name}.{f.Name} is saved against {a.Name}: both must be arrays of the same plain numbers, and {a.Name} [Made].";
        }
        foreach (var g in fields.GroupBy(f => f.Name)) if (g.Count() > 1) yield return $"{name} and a class it comes from both have a field {g.Key}: give one another name.";
    }
}

internal sealed class WrongShape(Type t, string why) : Shape(t)
{
    private InvalidOperationException No => new($"{Name} can't be saved: it {why}."); public override string Wrong => why;
    public override void Write(Out o, ref byte at) => throw No; public override void Read(In i, ref byte at) => throw No; public override void Compare(Differ d, ref byte a, ref byte b, string path) => throw No;
}

/// <summary>Numbers, enums, and structs of those: written as they lie in memory.</summary>
internal sealed class PlainShape(Type t) : Shape(t)
{
    private readonly Lazy<Field[]> _fields = new(() => t.IsPrimitive || t.IsEnum ? [] : FieldsOf(t, out _)); private byte[]? _fresh; private bool Number => Type.IsPrimitive || Type.IsEnum;
    public Field[] Fields => _fields.Value; public override int Size { get; } = RuntimeHelpers.SizeOf(t.TypeHandle); public override bool Plain => true; public override IEnumerable<Shape> Parts => Fields.Select(f => f.Shape);
    public override TypeNote Note => new(Name, Size, Number ? null : Notes(Fields), Type.IsEnum ? Type.GetFields(BindingFlags.Static | BindingFlags.Public).ToDictionary(f => f.Name, f => Convert.ToInt64(f.GetRawConstantValue(), CultureInfo.InvariantCulture)) : null);
    public override void Write(Out o, ref byte at) => o.Bytes(ref at, Size);
    public override void Read(In i, ref byte at) { if (i.Old.Same(this)) { i.Bytes(ref at, Size); return; } var n = i.Old.Of(this); var b = new byte[n.Size]; i.Bytes(ref b[0], n.Size); From(i.Old, n, ref b[0], ref at); }

    /// <summary>One of these as it was when the save was written becomes one of today's: new numbers start at nought, or as <see cref="StartsAttribute"/> says.</summary>
    public void From(OldShapes old, TypeNote n, ref byte from, ref byte to)
    {
        if (old.Same(this)) { Unsafe.CopyBlockUnaligned(ref to, ref from, (uint)Size); return; } _fresh ??= Fresh(); Unsafe.CopyBlockUnaligned(ref to, ref _fresh[0], (uint)Size);
        foreach (var o in n.Fields!) foreach (var f in Fields) if (f.Name == o.Name) { var s = (PlainShape)f.Shape; s.From(old, old.Of(s), ref Unsafe.Add(ref from, o.At), ref Unsafe.Add(ref to, f.At)); break; }
    }
    private byte[] Fresh()
    {
        var b = new byte[Size]; foreach (var f in Fields)
        {
            if (f.Starts is { } v) { var o = Array.CreateInstance(f.Shape.Type, 1); o.SetValue(f.Shape.Type.IsEnum ? Enum.ToObject(f.Shape.Type, v) : Convert.ChangeType(v, f.Shape.Type, CultureInfo.InvariantCulture), 0); Unsafe.CopyBlockUnaligned(ref b[f.At], ref First(o), (uint)f.Shape.Size); } else if (f.Shape is PlainShape { Fields.Length: > 0 } s) s.Fresh().CopyTo(b, f.At);
        }
        return b;
    }

    public override void Compare(Differ d, ref byte a, ref byte b, string path)
    {
        if (MemoryMarshal.CreateReadOnlySpan(ref a, Size).SequenceEqual(MemoryMarshal.CreateReadOnlySpan(ref b, Size))) return; if (!Number) { CompareFields(d, Fields, ref a, ref b, path); return; } // bytes between the fields, which nobody uses, may differ
        string Say(ref byte x) { var o = Array.CreateInstance(Type, 1); Unsafe.CopyBlockUnaligned(ref First(o), ref x, (uint)Size); return Convert.ToString(o.GetValue(0), CultureInfo.InvariantCulture) ?? ""; } d.Say(path, Say(ref a), Say(ref b));
    }
}

internal sealed class TextShape() : Shape(typeof(string))
{
    public override void Write(Out o, ref byte at) { if (Ref(ref at) is not string s) { o.Byte(0); return; } o.Byte(1); o.Text(s); }
    public override void Read(In i, ref byte at) => Ref(ref at) = i.Byte() == 0 ? null : i.Text();
    public override void Compare(Differ d, ref byte a, ref byte b, string path) { var (x, y) = (Ref(ref a) as string, Ref(ref b) as string); if (x != y) d.Say(path, x, y); }
}

/// <summary>A struct that holds something that isn't a plain number.</summary>
internal sealed class StructShape(Type t) : Shape(t)
{
    private readonly Lazy<Field[]> _fields = new(() => FieldsOf(t, out _)); private Field[] Fields => _fields.Value; public override int Size { get; } = RuntimeHelpers.SizeOf(t.TypeHandle); public override IEnumerable<Shape> Parts => Fields.Select(f => f.Shape); public override TypeNote Note => new(Name, Size, Notes(Fields)); public override IEnumerable<string> Faults => FieldFaults(Type, Fields);
    public override void Write(Out o, ref byte at) => WriteFields(o, Fields, ref at);
    public override void Read(In i, ref byte at) => ReadFields(i, Fields, i.Old.Of(this), Name, ref at);
    public override void Compare(Differ d, ref byte a, ref byte b, string path) => CompareFields(d, Fields, ref a, ref b, path);
}

/// <summary>Whatever is held by reference, perhaps in several places.</summary>
internal abstract class HeldShape(Type t) : Shape(t)
{
    public sealed override void Write(Out o, ref byte at) { var x = Ref(ref at); if (o.New(x)) Body(o, x!); }
    public sealed override void Read(In i, ref byte at) { var x = i.Known(out var isNew); if (isNew) x = Body(i, i.Free(Ref(ref at)) ? Ref(ref at) : null); else if (x is not null && !Type.IsInstanceOfType(x)) throw In.Broken($"a {NameOf(x.GetType())} where a {Name} should be"); Ref(ref at) = x; }
    public sealed override void Compare(Differ d, ref byte a, ref byte b, string path) { var (x, y) = (Ref(ref a), Ref(ref b)); if (x is null || y is null) { if (x != y) d.Say(path, x is null ? "nothing" : "something", y is null ? "nothing" : "something"); } else if (d.Met(x, y, path)) Body(d, x, y, path); }
    protected abstract void Body(Out o, object x);
    /// <param name="here">What the new world has in this place, to be filled; or null.</param>
    protected abstract object Body(In i, object? here);
    protected abstract void Body(Differ d, object a, object b, string path);

    /// <summary>How many places from here on hold nothing.</summary>
    private static int Empty(ref byte first, long from, long many) { var s = MemoryMarshal.CreateReadOnlySpan(ref Unsafe.As<byte, long>(ref Unsafe.AddByteOffset(ref first, (nint)(from * 8))), (int)Math.Min(int.MaxValue, many - from)); var n = s.IndexOfAnyExcept(0); return n < 0 ? s.Length : n; }

    /// <summary>A row of things: plain ones as one block; of objects, how many places in a row are empty is said once.</summary>
    protected static void WriteRow(Out o, Shape of, ref byte first, long many)
    {
        if (of.Plain) { if (many > 0) o.Row(ref first, many * of.Size, ref Unsafe.NullRef<byte>()); return; } for (long k = 0; k < many; k++) { ref var at = ref Unsafe.AddByteOffset(ref first, (nint)(k * of.Size)); of.Write(o, ref at); if (of is HeldShape && Ref(ref at) is null) { var n = Empty(ref first, k, many); o.Count(n); k += n - 1; } }
    }
    protected static void ReadRow(In i, Shape of, ref byte first, long many)
    {
        if (many == 0) return; if (!of.Plain) { for (long k = 0; k < many; k++) { ref var at = ref Unsafe.AddByteOffset(ref first, (nint)(k * of.Size)); of.Read(i, ref at); if (of is HeldShape && Ref(ref at) is null) { var e = i.Count(); if (e < 1 || e > many - k) throw In.Broken("more empty places than there are"); for (; e > 1; e--) Ref(ref Unsafe.AddByteOffset(ref first, (nint)(++k * 8))) = null; } } return; } if (i.Old.Same(of)) { i.Row(ref first, many * of.Size, ref Unsafe.NullRef<byte>()); return; }
        var n = i.Old.Of(of); var b = new byte[many * n.Size]; i.Row(ref b[0], b.Length, ref Unsafe.NullRef<byte>()); var p = (PlainShape)of; for (long k = 0; k < many; k++) p.From(i.Old, n, ref b[k * n.Size], ref Unsafe.AddByteOffset(ref first, (nint)(k * of.Size)));
    }
    protected static void CompareRow(Differ d, Shape of, ref byte a, ref byte b, long many, string path)
    {
        if (of.Plain && many * of.Size < int.MaxValue && MemoryMarshal.CreateReadOnlySpan(ref a, (int)(many * of.Size)).SequenceEqual(MemoryMarshal.CreateReadOnlySpan(ref b, (int)(many * of.Size)))) return; for (long k = 0; k < many && !d.Enough; k++) of.Compare(d, ref Unsafe.AddByteOffset(ref a, (nint)(k * of.Size)), ref Unsafe.AddByteOffset(ref b, (nint)(k * of.Size)), $"{path}[{k}]");
    }
}

internal sealed class ArrayShape(Type t) : HeldShape(t)
{
    public Shape Each { get; } = Shape.Of(t.GetElementType()!); public override IEnumerable<Shape> Parts => [Each]; public override string? Wrong => Each.Wrong;
    protected override void Body(Out o, object x) { var a = (Array)x; for (var r = 0; r < a.Rank; r++) o.Count(a.GetLength(r)); WriteRow(o, Each, ref First(a), a.LongLength); }
    protected override object Body(In i, object? here)
    {
        var (fix, grows, where) = (i.Fixed, i.Grows, i.Where); i.Fixed = i.Grows = false; var rank = Type.GetArrayRank(); var size = new int[rank]; for (var r = 0; r < rank; r++) size[r] = i.Count(); var a = here as Array; var fits = a is not null; for (var r = 0; fits && r < rank; r++) fits = a!.GetLength(r) == size[r];
        if (!fits && a is not null && grows)
        {
            i.Made(a); var was = Array.CreateInstance(Each.Type, size); for (var r = 0; r < rank; r++) if (size[r] > a.GetLength(r)) throw OldShapes.Other($"{where} has fewer places now than the save"); ReadRow(i, Each, ref First(was), was.LongLength); var at = new int[rank];
            for (var k = 0; k < was.Length; k++) { var rest = k; for (var r = rank - 1; r >= 0; r--) { at[r] = rest % size[r]; rest /= size[r]; } a.SetValue(was.GetValue(at), at); } return a;
        }
        if (!fits && a is not null && fix) throw OldShapes.Other($"{where} has {string.Join(" x ", Enumerable.Range(0, rank).Select(a.GetLength))} places now, the save has {string.Join(" x ", size)}. If it has a place for each kind of something, mark it [Grows]");
        if (!fits) a = Array.CreateInstance(Each.Type, size); i.Made(a!); ReadRow(i, Each, ref First(a!), a!.LongLength); return a;
    }
    protected override void Body(Differ d, object a, object b, string path) { var (x, y) = ((Array)a, (Array)b); if (x.Length != y.Length) d.Say(path + ".Length", x.Length, y.Length); else CompareRow(d, Each, ref First(x), ref First(y), x.LongLength, path); }
}

internal sealed class ListShape<T>() : HeldShape(typeof(List<T>))
{
    private readonly Lazy<Shape> _of = new(() => Shape.Of(typeof(T))); private Shape Each => _of.Value; public override IEnumerable<Shape> Parts => [Each]; public override string? Wrong => Each.Wrong; private static ref byte First(Span<T> s) => ref Unsafe.As<T, byte>(ref MemoryMarshal.GetReference(s));
    protected override void Body(Out o, object x) { var s = CollectionsMarshal.AsSpan((List<T>)x); o.Count(s.Length); WriteRow(o, Each, ref First(s), s.Length); }
    protected override object Body(In i, object? here) { i.Fixed = i.Grows = false; var l = (List<T>?)here ?? []; i.Made(l); var n = i.Count(); if (l.Count > n) l.RemoveRange(n, l.Count - n); else { l.EnsureCapacity(n); while (l.Count < n) l.Add(default!); } ReadRow(i, Each, ref First(CollectionsMarshal.AsSpan(l)), n); return l; }
    protected override void Body(Differ d, object a, object b, string path) { var x = CollectionsMarshal.AsSpan((List<T>)a); var y = CollectionsMarshal.AsSpan((List<T>)b); if (x.Length != y.Length) d.Say(path + ".Count", x.Length, y.Length); else CompareRow(d, Each, ref First(x), ref First(y), x.Length, path); }
}

/// <summary>Sets, queues and stacks, as the row of what is in them.</summary>
internal sealed class BagShape<T>(Type t) : HeldShape(t)
{
    private readonly Lazy<Shape> _of = new(() => Shape.Of(typeof(T))); private Shape Each => _of.Value; public override IEnumerable<Shape> Parts => [Each]; public override string? Wrong => Each.Wrong;
    private static T[] Row(object x) { var a = ((IEnumerable<T>)x).ToArray(); if (x is Stack<T>) Array.Reverse(a); return a; }
    protected override void Body(Out o, object x) { var a = Row(x); o.Count(a.Length); WriteRow(o, Each, ref First(a), a.Length); }
    protected override object Body(In i, object? here)
    {
        i.Fixed = i.Grows = false; var x = here ?? Activator.CreateInstance(Type)!; i.Made(x); var a = new T[i.Count()]; ReadRow(i, Each, ref First(a), a.Length);
        switch (x) { case Queue<T> q: q.Clear(); foreach (var v in a) q.Enqueue(v); break; case Stack<T> s: s.Clear(); foreach (var v in a) s.Push(v); break; default: { var c = (ICollection<T>)x; c.Clear(); foreach (var v in a) c.Add(v); break; } } return x;
    }
    protected override void Body(Differ d, object a, object b, string path) { var (x, y) = (Row(a), Row(b)); if (x.Length != y.Length) { d.Say(path + ".Count", x.Length, y.Length); return; } if (a is HashSet<T>) { Array.Sort(x); Array.Sort(y); } CompareRow(d, Each, ref First(x), ref First(y), x.Length, path); }
}

internal sealed class TableShape<K, V>(Type t) : HeldShape(t) where K : notnull
{
    private readonly Lazy<Shape> _key = new(() => Shape.Of(typeof(K))), _of = new(() => Shape.Of(typeof(V))); private Shape Keys => _key.Value; private Shape Each => _of.Value; public override IEnumerable<Shape> Parts => [Keys, Each]; public override string? Wrong => Keys.Wrong ?? Each.Wrong;
    protected override void Body(Out o, object x) { var d = (IDictionary<K, V>)x; var (k, v) = (new K[d.Count], new V[d.Count]); d.Keys.CopyTo(k, 0); d.Values.CopyTo(v, 0); o.Count(k.Length); WriteRow(o, Keys, ref First(k), k.Length); WriteRow(o, Each, ref First(v), k.Length); }
    protected override object Body(In i, object? here)
    {
        i.Fixed = i.Grows = false; var x = here ?? Activator.CreateInstance(Type)!; i.Made(x); var d = (IDictionary<K, V>)x; var n = i.Count(); var (k, v) = (new K[n], new V[n]); ReadRow(i, Keys, ref First(k), n); for (var j = 0; j < n; j++) if (d.TryGetValue(k[j], out var was)) v[j] = was; ReadRow(i, Each, ref First(v), n); d.Clear(); for (var j = 0; j < n; j++) d.Add(k[j], v[j]); return x;
    }
    protected override void Body(Differ d, object a, object b, string path)
    {
        var (x, y) = ((IDictionary<K, V>)a, (IDictionary<K, V>)b); if (x.Count != y.Count) { d.Say(path + ".Count", x.Count, y.Count); return; } foreach (var (k, v) in x) { if (d.Enough) return; if (!y.TryGetValue(k, out var w)) { d.Say($"{path}[{k}]", "there", "missing"); continue; } V[] p = [v], q = [w]; Each.Compare(d, ref First(p), ref First(q), $"{path}[{k}]"); }
    }
}

/// <summary>A class of the rules: its fields, its parents' first. One that others come from is written with the name of what it really is.</summary>
internal sealed class ClassShape : HeldShape
{
    private readonly Lazy<(Field[] Fields, int Made)> _fields; private readonly Lazy<ClassShape[]> _kinds; private readonly ConstructorInfo? _new; private readonly bool _slow;
    public ClassShape(Type t) : base(t)
    {
        _new = t.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, []); _slow = typeof(SlowPage).IsAssignableFrom(t); _fields = new(() => { var f = FieldsOf(t, out var made); return (f, made); });
        _kinds = new(() => t.IsSealed ? [] : [.. t.Assembly.GetTypes().Where(k => !k.IsAbstract && !k.ContainsGenericParameters && k.IsSubclassOf(t)).OrderBy(NameOf, StringComparer.Ordinal).Select(k => (ClassShape)Of(k))]);
    }
    private Field[] Fields => _fields.Value.Fields; public override IEnumerable<Shape> Parts => Fields.Select(f => f.Shape).Concat(_kinds.Value); public override TypeNote? Note => Type.IsAbstract ? null : new(Name, 0, Notes(Fields)); public override IEnumerable<string> Faults => FieldFaults(Type, Fields);
    private bool Several => _kinds.Value.Length > 0 || Type.IsAbstract;
    private ClassShape Kind(Type t) { if (t == Type) return this; foreach (var k in _kinds.Value) if (k.Type == t) return k; throw new InvalidOperationException($"a {NameOf(t)} can't be saved as a {Name}"); }

    protected override void Body(Out o, object x) { var k = Kind(x.GetType()); if (Several) o.Text(k.Name); if (_slow) o.Later.Add((SlowPage)x); else k.Inner(o, x); }
    public void Inner(Out o, object x) => WriteFields(o, Fields, ref Inside(x));
    protected override object Body(In i, object? here)
    {
        i.Fixed = i.Grows = false; var k = this; if (Several) { var n = i.Text(); if (n != Name) k = Array.Find(_kinds.Value, s => s.Name == n) ?? throw OldShapes.Other($"there is no {n} any more"); }
        var x = here is not null && here.GetType() == k.Type ? here : k.Create(); i.Made(x); if (_slow) i.Later.Add(((SlowPage)x, k)); else k.Inner(i, x); return x;
    }
    public void Inner(In i, object x) { ReadFields(i, Fields, i.Old.Of(this), Name, ref Inside(x)); if (x is ILoaded l) i.Loaded.Add(l); }
    private object Create() => _new is not null ? _new.Invoke(null) : _fields.Value.Made == 0 ? RuntimeHelpers.GetUninitializedObject(Type) : throw new InvalidOperationException($"{Name} has something [Made] in it, and a save may hold more of them than a new world: give it a constructor without anything.");
    protected override void Body(Differ d, object a, object b, string path) { if (a.GetType() != b.GetType()) d.Say(path, NameOf(a.GetType()), NameOf(b.GetType())); else CompareFields(d, Kind(a.GetType()).Fields, ref Inside(a), ref Inside(b), path); }
}

/// <summary>Finds where two worlds differ, for tests and for hunting.</summary>
public sealed class Differ(int most = 20)
{
    private readonly Dictionary<object, object> _met = new(ReferenceEqualityComparer.Instance); public List<string> Found { get; } = []; public bool Enough => Found.Count >= most;
    internal void Say(string path, object? a, object? b) { if (!Enough) Found.Add($"{path}: {a} / {b}"); }
    /// <summary>True the first time. Who is the same one here must be the same one there.</summary>
    internal bool Met(object a, object b, string path) { if (_met.TryGetValue(a, out var other)) { if (!ReferenceEquals(other, b)) Say(path, "the same one as elsewhere", "another"); return false; } _met[a] = b; return true; }
}

/// <summary>The shapes a save was written with, set against today's.</summary>
internal sealed class OldShapes(IEnumerable<TypeNote> notes)
{
    private readonly Dictionary<string, TypeNote> _old = notes.ToDictionary(n => n.Name); private readonly Dictionary<Shape, (bool Same, TypeNote? Note)> _found = [];
    public static SaveTrouble Other(string detail) => new("This save is from another version of the game, which kept things differently. It can't be opened with this one.", detail);
    public TypeNote Of(Shape s) => Look(s).Note ?? throw Other($"the save knows no {s.Name}");
    public int SizeOf(string type) => _old[type].Size;
    /// <summary>It lies in memory today as it did then.</summary>
    public bool Same(Shape s) => Look(s).Same;
    private (bool Same, TypeNote? Note) Look(Shape s) { if (_found.TryGetValue(s, out var f)) return f; var note = _old.GetValueOrDefault(s.Name); return _found[s] = (note is not null && s is PlainShape p && Equal(p, note), note); }
    private bool Equal(PlainShape p, TypeNote n)
    {
        if (p.Size != n.Size || p.Fields.Length != (n.Fields?.Length ?? 0)) return false; for (var i = 0; i < p.Fields.Length; i++) { var (f, o) = (p.Fields[i], n.Fields![i]); if (f.Name != o.Name || f.At != o.At || f.Shape.Name != o.Type || !Same(f.Shape)) return false; } return true;
    }

    /// <summary>Everything that keeps the save from being read with today's types. What was only added is no trouble.</summary>
    public List<string> Troubles(IEnumerable<Shape> today)
    {
        var l = new List<string>(); foreach (var s in today)
        {
            if (s.Note is not { } now || !_old.TryGetValue(s.Name, out var was)) continue; if (now.Names is { } has && was.Names is { } names) { if (was.Size != now.Size) l.Add($"{s.Name} has another size"); foreach (var (k, v) in names) if (!has.TryGetValue(k, out var v2) || v2 != v) l.Add($"{s.Name}.{k} was number {v}{(has.ContainsKey(k) ? $" and is {v2}" : ", and there is no such word now")}"); continue; }
            if (was.Fields is null != now.Fields is null || was.Names is null != now.Names is null || was.Fields is null && was.Size != now.Size) { l.Add($"{s.Name} is another kind of thing"); continue; } var gone = s.Type.GetCustomAttributes<DroppedAttribute>().Select(d => d.Field).ToHashSet();
            foreach (var o in was.Fields ?? []) if (now.ByName.TryGetValue(o.Name, out var f)) { if (f.Type != o.Type) l.Add($"{s.Name}.{o.Name} was {o.Type} and is {f.Type}"); } else if (!gone.Contains(o.Name) || !Bits(o.Type)) l.Add($"{s.Name}.{o.Name} ({o.Type}) is gone");
        }
        return l;
    }
    private bool Bits(string type) => _old.TryGetValue(type, out var n) && n.Size > 0 && (n.Fields ?? []).All(f => Bits(f.Type));
}
