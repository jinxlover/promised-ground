using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Dirtside.Sim.Save;

/// <summary>
/// A whole world as it was at one moment. <see cref="Take"/> copies it between two steps, which is quick; <see cref="Write"/> packs it into a stream on any other thread while the world goes on.
/// Pages (<see cref="SlowPage"/>) are taken while writing, or by <see cref="SlowPage.Touch"/> if the world wants to change one first. One at a time: the last must be written or dropped.
/// </summary>
public sealed class SavedState
{
    private readonly Out _main = new(); private readonly SlowPage[] _pages; private readonly Type _root;
    /// <summary>Bytes copied at once, pages that wait, and pages the world wanted back before they were written.</summary>
    public long Copied { get; } public int Pages => _pages.Length; public int PagesTakenEarly { get; private set; }

    private SavedState(object root) { _root = root.GetType(); Shape.Of(_root).Write(_main, ref Unsafe.As<object, byte>(ref root)); Copied = _main.Length; _pages = [.. _main.Later]; foreach (var p in _pages) if (p.Waits is not null) throw new InvalidOperationException("The last save isn't written yet."); foreach (var p in _pages) Volatile.Write(ref p.Waits, this); }

    /// <summary>On the thread that steps the world, between two steps.</summary>
    public static SavedState Take(object root) => new(root);

    internal void TakeNow(SlowPage p) { lock (p) { if (p.Waits != this) return; var o = new Out(Out.Page); ((ClassShape)Shape.Of(p.GetType())).Inner(o, p); p.Early = o; PagesTakenEarly++; Volatile.Write(ref p.Waits, null); } }

    /// <summary>Once, on any thread.</summary>
    public void Write(Stream to)
    {
        var scratch = Packed.Scratch(); try
        {
            foreach (var (b, n) in _main.Take()) Packed.Write(to, b.AsSpan(0, n), scratch); var o = new Out(); foreach (var p in _pages)
            {
                Out? early; lock (p) { early = p.Early; p.Early = null; if (p.Waits == this) { ((ClassShape)Shape.Of(p.GetType())).Inner(o, p); o.Alone(); Volatile.Write(ref p.Waits, null); } }
                if (early is not null) foreach (var (b, n) in early.Take()) o.Bytes(ref b[0], n); if (o.Length > Out.Large - Out.Page) foreach (var (b, n) in o.Take()) Packed.Write(to, b.AsSpan(0, n), scratch);
            }
            foreach (var (b, n) in o.Take()) Packed.Write(to, b.AsSpan(0, n), scratch); Packed.End(to);
        }
        finally { Drop(); }
    }

    /// <summary>It won't be written (any more): the world needn't keep anything back for it.</summary>
    public void Drop() { _main.Clear(); foreach (var p in _pages) lock (p) if (p.Waits == this) { p.Early = null; Volatile.Write(ref p.Waits, null); } }

    // ---- The way back

    /// <summary>Fills a freshly made world with what was saved. Afterwards it is the world that was saved; if this throws, it is of no use.</summary>
    internal static void Fill(object root, Stream from, OldShapes old)
    {
        using var pieces = Packed.Read(from); var i = new In(pieces, old); var x = root; Shape.Of(root.GetType()).Read(i, ref Unsafe.As<object, byte>(ref x)); if (!ReferenceEquals(x, root)) throw In.Broken("it holds another world");
        foreach (var (page, shape) in i.Later.ToArray()) { i.Alone(); shape.Inner(i, page); } if (pieces.MoveNext()) throw In.Broken("there is more in it than there should be"); foreach (var l in i.Loaded) l.Loaded();
    }

    /// <summary>Every type that is reached from this one.</summary>
    internal static List<Shape> Reach(Type root) { var l = new List<Shape> { Shape.Of(root) }; var seen = new HashSet<Shape>(l); for (var i = 0; i < l.Count; i++) foreach (var p in l[i].Parts) if (seen.Add(p)) l.Add(p); return l; }
    internal static byte[] Notes(Type root) => JsonSerializer.SerializeToUtf8Bytes(Reach(root).Select(s => s.Note).OfType<TypeNote>());
    internal static OldShapes ReadNotes(byte[] b) => new(JsonSerializer.Deserialize<TypeNote[]>(b) ?? throw In.Broken("it doesn't say how it was written"));

    // ---- What the test asks

    /// <summary>Everything in a world of this type that nobody can save, in words for whoever wrote it. Empty, or a test fails.</summary>
    public static List<string> Faults(Type root) { var l = Reach(root).SelectMany(s => s.Faults).ToList(); return l; }

    /// <summary>How many kinds of things are reached from one.</summary>
    public static int Kinds(Type root) => Reach(root).Count;

    /// <summary>Marks for things that aren't there any more, and things that belong to the whole program and change while it runs: a second war would begin with those of the first.</summary>
    public static List<string> Strays(Assembly rules)
    {
        var l = new List<string>(); var types = rules.GetTypes().Where(t => !t.IsDefined(typeof(CompilerGeneratedAttribute))).ToArray(); var names = types.Select(t => t.Name).ToHashSet(); var fields = types.SelectMany(t => t.GetFields(Shape.Every)).Select(Shape.Key).ToHashSet();
        foreach (var m in Marks.Made.Keys.Concat(Marks.Against.Keys).Concat(Marks.Grows)) if (!(m.Contains('.') ? fields : names).Contains(m)) l.Add($"Marks.cs speaks of {m}, which isn't there any more. Take the line out.");
        foreach (var t in types) foreach (var f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
        {
            if (f.IsLiteral || t == typeof(Marks) || Shape.HasMade(f) || f.FieldType.IsSubclassOf(typeof(Delegate)) && f.IsInitOnly) continue; var of = f.FieldType; var fills = of.IsGenericType && of.GetGenericTypeDefinition() is var g && (g == typeof(List<>) || g == typeof(HashSet<>) || g == typeof(Queue<>) || g == typeof(Stack<>) || g == typeof(Dictionary<,>));
            if (!f.IsInitOnly || fills) l.Add($"{Shape.Key(f)} is static and can change: it would be missing in every save. Put it in the war, or mark it [Made(\"why a war doesn't need it\")].");
        }
        return l;
    }

    /// <summary>The first places where two worlds differ. Nothing: they are the same in everything that is saved.</summary>
    public static List<string> Differences(object a, object b, int most = 20) { var d = new Differ(most); Shape.Of(a.GetType()).Compare(d, ref Unsafe.As<object, byte>(ref a), ref Unsafe.As<object, byte>(ref b), ""); return d.Found; }
}
