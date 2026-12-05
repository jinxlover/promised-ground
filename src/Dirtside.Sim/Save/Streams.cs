using System.IO.Compression;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Dirtside.Sim.Save;

/// <summary>A save that can't be used. The message is for the player; <see cref="Detail"/> for whoever repairs it.</summary>
public sealed class SaveTrouble(string words, string detail = "", Exception? inner = null) : Exception(words, inner) { public string Detail => detail; }

/// <summary>Takes down bytes as fast as memory goes. Its pieces of memory serve again for the next save, so only the first one has to fetch them from Windows.</summary>
/// <param name="piece">Large or Page.</param>
internal sealed class Out(int piece = Out.Large)
{
    public const int Large = 1 << 20, Page = 40 * 1024, Block = 4096; [Made("empty pieces of memory")] private static readonly Stack<byte[]> Kept = new(), KeptPages = new(); private const int MostKept = 96, MostKeptPages = 2000;
    private readonly List<byte[]> _full = []; private byte[] _now = []; private int _at; private readonly Dictionary<object, int> _seen = new(ReferenceEqualityComparer.Instance); public readonly List<SlowPage> Later = [];
    public long Length => (long)_full.Count * piece + _at;

    private void Next() { if (_now.Length > 0) _full.Add(_now); _at = 0; var kept = piece == Large ? Kept : KeptPages; lock (kept) if (kept.TryPop(out var b)) { _now = b; return; } _now = GC.AllocateUninitializedArray<byte>(piece); }
    private static void GiveBack(byte[] b) { if (b.Length == Large) { lock (Kept) if (Kept.Count < MostKept) Kept.Push(b); } else if (b.Length == Page) { lock (KeptPages) if (KeptPages.Count < MostKeptPages) KeptPages.Push(b); } }
    /// <summary>Fetches memory now that will be wanted the moment a save is taken.</summary>
    public static void Prepare(int pages) { lock (KeptPages) while (KeptPages.Count < pages) { var b = GC.AllocateUninitializedArray<byte>(Page); b.AsSpan().Clear(); KeptPages.Push(b); } }

    public void Bytes(ref byte from, long n)
    {
        while (n > 0) { if (_at == _now.Length) Next(); var k = (int)Math.Min(n, _now.Length - _at); MemoryMarshal.CreateReadOnlySpan(ref from, k).CopyTo(_now.AsSpan(_at)); from = ref Unsafe.Add(ref from, k); _at += k; n -= k; }
    }
    public void Byte(byte b) { if (_at == _now.Length) Next(); _now[_at++] = b; }
    public void Count(long v) { var u = (ulong)v; while (u >= 128) { Byte((byte)(u | 128)); u >>= 7; } Byte((byte)u); }
    public void Text(string s) { var b = System.Text.Encoding.UTF8.GetBytes(s); Count(b.Length); if (b.Length > 0) Bytes(ref b[0], b.Length); }

    /// <summary>Writes 0 for nothing, 1 for something new (the caller goes on with it), 2 + its number for something written before.</summary>
    public bool New(object? o) { if (o is null) { Count(0); return false; } if (_seen.TryGetValue(o, out var id)) { Count(2 + id); return false; } _seen[o] = _seen.Count; Count(1); return true; }

    /// <summary>A long row of plain numbers, 4 KB at a time: what is all one value costs five bytes, what is as in <paramref name="same"/> costs one.</summary>
    public void Row(ref byte from, long n, ref byte same)
    {
        if (n < 64) { Bytes(ref from, n); return; } var like = !Unsafe.IsNullRef(ref same);
        for (long i = 0; i < n; i += Block)
        {
            var k = (int)Math.Min(Block, n - i); var b = MemoryMarshal.CreateReadOnlySpan(ref Unsafe.AddByteOffset(ref from, (nint)i), k); if (like && b.SequenceEqual(MemoryMarshal.CreateReadOnlySpan(ref Unsafe.AddByteOffset(ref same, (nint)i), k))) { Byte(2); continue; }
            if ((k & 3) == 0) { var w = MemoryMarshal.Cast<byte, uint>(b); if (w[0] == w[^1] && w.IndexOfAnyExcept(w[0]) < 0) { Byte(0); var v = w[0]; Bytes(ref Unsafe.As<uint, byte>(ref v), 4); continue; } }
            Byte(1); Bytes(ref MemoryMarshal.GetReference(b), k);
        }
    }

    /// <summary>Every piece in order, the last one as long as it is filled. Each is given back when the next is asked for.</summary>
    public IEnumerable<(byte[] Data, int Length)> Take() { for (var i = 0; i < _full.Count; i++) { yield return (_full[i], piece); GiveBack(_full[i]); _full[i] = []; } _full.Clear(); if (_at > 0) yield return (_now, _at); Clear(); }
    public void Clear() { foreach (var f in _full) GiveBack(f); _full.Clear(); GiveBack(_now); _now = []; _at = 0; _seen.Clear(); Later.Clear(); }
    /// <summary>Goes on writing at the same place, but knows nobody any more: for a page, which knows nobody but itself.</summary>
    public void Alone() => _seen.Clear();
}

/// <summary>Reads what <see cref="Out"/> took down.</summary>
internal sealed class In(IEnumerator<(byte[] Data, int Length)> from, OldShapes old)
{
    private byte[] _now = []; private int _at, _end; private readonly List<object> _made = []; private readonly HashSet<object> _used = new(ReferenceEqualityComparer.Instance); public readonly List<(SlowPage Page, ClassShape Shape)> Later = []; public readonly List<ILoaded> Loaded = [];
    public OldShapes Old => old;
    /// <summary>For the next array that is read: whether another one can't be put in its place, and whether it may have been shorter. Where: for what is said when it doesn't fit.</summary>
    public bool Fixed, Grows; public string Where = "";
    public static SaveTrouble Broken(string how) => new("This save is damaged and can't be opened.", how);

    private void Next() { if (!from.MoveNext()) throw Broken("it ends too early"); (_now, _end) = from.Current; _at = 0; }
    public void Bytes(ref byte to, long n) { while (n > 0) { if (_at == _end) Next(); var k = (int)Math.Min(n, _end - _at); _now.AsSpan(_at, k).CopyTo(MemoryMarshal.CreateSpan(ref to, k)); to = ref Unsafe.Add(ref to, k); _at += k; n -= k; } }
    public void Skip(long n) { while (n > 0) { if (_at == _end) Next(); var k = (int)Math.Min(n, _end - _at); _at += k; n -= k; } }
    public byte Byte() { if (_at == _end) Next(); return _now[_at++]; }
    public int Count() { ulong v = 0; for (var s = 0; s < 35; s += 7) { var b = Byte(); v |= (ulong)(b & 127) << s; if (b < 128) return v <= int.MaxValue ? (int)v : throw Broken($"a count of {v}"); } throw Broken("a number has no end"); }
    public string Text() { var b = new byte[Count()]; if (b.Length > 0) Bytes(ref b[0], b.Length); return System.Text.Encoding.UTF8.GetString(b); }

    public void Row(ref byte to, long n, ref byte same)
    {
        if (n < 64) { Bytes(ref to, n); return; }
        for (long i = 0; i < n; i += Out.Block)
        {
            var k = (int)Math.Min(Out.Block, n - i); ref var at = ref Unsafe.AddByteOffset(ref to, (nint)i); var b = MemoryMarshal.CreateSpan(ref at, k); switch (Byte())
            {
                case 0: { uint v = 0; Bytes(ref Unsafe.As<uint, byte>(ref v), 4); MemoryMarshal.Cast<byte, uint>(b).Fill(v); break; }
                case 1: Bytes(ref at, k); break;
                case 2 when !Unsafe.IsNullRef(ref same): MemoryMarshal.CreateReadOnlySpan(ref Unsafe.AddByteOffset(ref same, (nint)i), k).CopyTo(b); break;
                default: throw Broken("a row of numbers is unreadable");
            }
        }
    }

    /// <summary>What stands here in the save: nothing, something read before, or (isNew) something that follows.</summary>
    public object? Known(out bool isNew) { var c = Count(); isNew = c == 1; if (c < 2) return null; return c - 2 < _made.Count ? _made[c - 2] : throw Broken("it points at nothing"); }
    /// <summary>The new world has this here already, and it hasn't become something else meanwhile.</summary>
    public bool Free(object? o) => o is not null && !_used.Contains(o);
    public void Made(object o) { _made.Add(o); _used.Add(o); }
    public void Alone() { _made.Clear(); _used.Clear(); }
}

/// <summary>The bytes of a save in packed pieces of at most 1 MB, each with a number that tells whether it is still whole.</summary>
internal static class Packed
{
    public static uint Sum(ReadOnlySpan<byte> b) { var s = 0xFFFFFFFF; var w = MemoryMarshal.Cast<byte, ulong>(b); foreach (var v in w) s = BitOperations.Crc32C(s, v); for (var i = w.Length * 8; i < b.Length; i++) s = BitOperations.Crc32C(s, b[i]); return s; }

    public static byte[] Scratch() => new byte[BrotliEncoder.GetMaxCompressedLength(Out.Large)];
    public static void Write(Stream to, ReadOnlySpan<byte> piece, byte[] scratch)
    {
        if (!BrotliEncoder.TryCompress(piece, scratch, out var n, 1, 20)) throw new InvalidDataException("a piece could not be packed"); Span<int> head = [piece.Length, n, (int)Sum(scratch.AsSpan(0, n))]; to.Write(MemoryMarshal.AsBytes(head)); to.Write(scratch, 0, n);
    }
    public static void End(Stream to) => to.Write(new byte[12]);

    /// <summary>Reads pieces, unpacking some at once on several threads.</summary>
    public static IEnumerator<(byte[], int)> Read(Stream from)
    {
        var most = Math.Clamp(Environment.ProcessorCount - 2, 2, 8); var packed = new byte[most][]; var sizes = new int[most]; var made = new byte[most][]; for (var i = 0; i < most; i++) made[i] = new byte[Out.Large]; var more = true;
        while (more)
        {
            var n = 0; for (; n < most; n++) { if (Piece(from) is not { } p) { more = false; break; } (packed[n], sizes[n]) = p; }
            var good = true; Parallel.For(0, n, i => { if (!BrotliDecoder.TryDecompress(packed[i], made[i], out var got) || got != sizes[i]) good = false; }); if (!good) throw In.Broken("a piece can't be unpacked"); for (var i = 0; i < n; i++) yield return (made[i], sizes[i]);
        }
    }

    /// <summary>Whether every piece is whole. Reads the file and unpacks nothing.</summary>
    public static void Check(Stream from) { while (Piece(from) is not null) { } }

    private static (byte[], int)? Piece(Stream from)
    {
        Span<int> head = stackalloc int[3]; if (from.ReadAtLeast(MemoryMarshal.AsBytes(head), 12, false) < 12) throw In.Broken("it ends too early"); if (head[0] == 0) return null; if (head[0] is < 0 or > Out.Large || head[1] is <= 0 or > 2 * Out.Large) throw In.Broken("a piece has no sensible size");
        var b = new byte[head[1]]; if (from.ReadAtLeast(b, b.Length, false) < b.Length) throw In.Broken("it ends too early"); return Sum(b) == (uint)head[2] ? (b, head[0]) : throw In.Broken("a piece was changed on the disk");
    }
}
