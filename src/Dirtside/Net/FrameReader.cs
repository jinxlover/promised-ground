using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using Dirtside.Sim;

namespace Dirtside.Net;

// v0.3 (mp-netwar): reading match frames (docs/ONLINE.md sections 7 and 8). Nothing read is trusted: every count is checked against Wire's limits, every string's length, and
// every read against the message's end; a broken message throws BrokenFrame, which the reader counts and drops (three in a minute end the war: "Connection broken").

/// <summary>A message that breaks the protocol or its limits.</summary>
public sealed class BrokenFrame(string why) : Exception(why);

/// <summary>A little-endian reader over one message. Reads past the end throw <see cref="BrokenFrame"/>.</summary>
public sealed class PackR
{
    private byte[] _b = []; private int _at, _end;
    public PackR() { }
    public PackR(byte[] bytes, int start, int end) => Reset(bytes, start, end);
    public void Reset(byte[] bytes, int start, int end) { _b = bytes; _at = start; _end = end; }
    public int Left => _end - _at;
    /// <summary>The message's bytes (for a second reader over a part of it).</summary>
    public byte[] Buffer => _b;
    public int At => _at;
    public bool More => _at < _end;

    private ReadOnlySpan<byte> Take(int n) { if (n < 0 || _at + n > _end) throw new BrokenFrame("short"); var s = _b.AsSpan(_at, n); _at += n; return s; }
    public void Skip(int n) => Take(n);
    /// <summary>The next <paramref name="length"/> bytes as a reader of their own (a section); this reader moves past them.</summary>
    public void Section(PackR into, int length) { if (length < 0 || _at + length > _end) throw new BrokenFrame("section"); into.Reset(_b, _at, _at + length); _at += length; }
    public byte U8() => Take(1)[0];
    public bool Bool() => U8() != 0;
    public ushort U16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));
    public short I16() => BinaryPrimitives.ReadInt16LittleEndian(Take(2));
    public int I32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));
    public uint U32() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
    public long I64() => BinaryPrimitives.ReadInt64LittleEndian(Take(8));
    public ulong U64() => BinaryPrimitives.ReadUInt64LittleEndian(Take(8));
    public float F32() => BinaryPrimitives.ReadSingleLittleEndian(Take(4));
    public double F64() => BinaryPrimitives.ReadDoubleLittleEndian(Take(8));
    public float F16() => (float)BinaryPrimitives.ReadHalfLittleEndian(Take(2));
    /// <summary>A finite float (NaN or infinity: broken).</summary>
    public float Finite() { var f = F32(); return float.IsFinite(f) ? f : throw new BrokenFrame("number"); }
    public ulong VarU() { ulong v = 0; for (var shift = 0; shift < 64; shift += 7) { var b = U8(); v |= (ulong)(b & 0x7F) << shift; if (b < 0x80) return v; } throw new BrokenFrame("varint"); }
    public long VarI() { var u = VarU(); return (long)(u >> 1) ^ -(long)(u & 1); }
    public int VarI32() { var v = VarI(); return v is >= int.MinValue and <= int.MaxValue ? (int)v : throw new BrokenFrame("int"); }
    public uint VarU32() { var v = VarU(); return v <= uint.MaxValue ? (uint)v : throw new BrokenFrame("uint"); }
    /// <summary>A count, at most <paramref name="most"/>.</summary>
    public int Count(int most) { var v = VarU(); return v <= (ulong)most ? (int)v : throw new BrokenFrame("count"); }
    public string? Str()
    {
        var n = U16(); if (n == 0xFFFF) return null; if (n > Wire.MostString) throw new BrokenFrame("string"); return n == 0 ? "" : Encoding.UTF8.GetString(Take(n));
    }
    /// <summary>A string where null is not allowed (read as "").</summary>
    public string Text() => Str() ?? "";
    /// <summary>A string list as PackW.Strs writes it (null when it was null).</summary>
    public string[]? Strs() { var n = Count(Wire.MostListItems + 1); if (n == 0) return null; n--; if (n == 0) return []; var a = new string[n]; for (var i = 0; i < n; i++) a[i] = Text(); return a; }
    /// <summary>A list of goods as PackW.Goods writes it (null when it was null).</summary>
    public Good[]? Goods() { var n = Count(Wire.MostListItems + 1); if (n == 0) return null; var a = new Good[n - 1]; for (var i = 0; i < a.Length; i++) a[i] = (Good)U8(); return a; }
    /// <summary>An int list as PackW.Ints writes it (null when it was null).</summary>
    public int[]? Ints() { var n = Count(Wire.MostListItems + 1); if (n == 0) return null; n--; if (n == 0) return []; var a = new int[n]; for (var i = 0; i < n; i++) a[i] = VarI32(); return a; }
    /// <summary>A plain int list: varint count, then zigzag varints.</summary>
    public int[] IntList() { var n = Count(Wire.MostListItems); if (n == 0) return []; var a = new int[n]; for (var i = 0; i < n; i++) a[i] = VarI32(); return a; }
    public ReadOnlySpan<byte> Bytes(int n) => Take(n);
    /// <summary>A list of records into <paramref name="into"/> (at most its length and Wire.MostListItems); returns how many.</summary>
    public int List<T>(T[] into) { var n = Count(Math.Min(into.Length, Wire.MostListItems)); for (var i = 0; i < n; i++) into[i] = Packer<T>.Read(this); return n; }
    public T One<T>() => Packer<T>.Read(this);
}

/// <summary>Brotli for frames: unpacks into one buffer made once, never grown past Wire.MostUnpacked by what a message says.</summary>
public sealed class Unsqueeze
{
    private byte[] _out = new byte[1 << 20];
    /// <summary>The body unpacked; broken when it doesn't unpack or would be larger than Wire.MostUnpacked. Valid until the next call.</summary>
    public (byte[] Bytes, int Length) Unpack(ReadOnlySpan<byte> packed)
    {
        while (true)
        {
            if (BrotliDecoder.TryDecompress(packed, _out, out var n)) return (_out, n);
            if (_out.Length >= Wire.MostUnpacked) throw new BrokenFrame("unpacked too big");
            _out = new byte[Math.Min(Wire.MostUnpacked, _out.Length * 4)];
        }
    }
}

/// <summary>The small frames, read exactly as docs/ONLINE.md section 7 lays them out (the reader stands after the kind and flags bytes).</summary>
public static class FrameReader
{
    public static HelloFrame Hello(PackR r)
    {
        int proto = r.U16(); var build = r.Text(); var data = r.Text(); var role = r.U8(); var name = r.Text(); var last = r.I64();
        if (build.Length > Wire.MostBuild || data.Length > 64 || name.Length > 16 || role > 1) throw new BrokenFrame("hello"); return new HelloFrame(proto, build, data, (SeatRole)role, name, last);
    }
    public static AckFrame Ack(PackR r) { var t = r.I64(); float x = r.F32(), z = r.F32(), wide = r.F32(); return new AckFrame(t, float.IsFinite(x) ? x : 0, float.IsFinite(z) ? z : 0, float.IsFinite(wide) ? Math.Clamp(wide, 1, 1e6f) : 1000); }
    public static OrderFrame Order(PackR r) { var seq = r.U32(); return new OrderFrame(seq, OrderBody(r)); }
    /// <summary>An Order's fields in order. Numbers are taken as they come; the host's rules check every one (GiveAs) before use.</summary>
    public static Order OrderBody(PackR r)
    {
        var kind = (OrderKind)r.U8(); int group = r.I32(); float x = r.F32(), z = r.F32(), toX = r.F32(), toZ = r.F32(); int what = r.I32(); var shape = (Formation)r.U8(); var then = r.Bool(); var dir = r.U8(); var force = r.Bool(); var man = r.I32();
        return new Order(kind, group, x, z, toX, toZ, what, shape, then, dir, force, man);
    }
    public static SteerFrame Steer(PackR r)
    {
        var seq = r.U32(); var body = r.I32(); float mx = r.F32(), my = r.F32(), yaw = r.F32(), pitch = r.F32(); var keys = (SteerKeys)r.U16(); float ax = r.F32(), az = r.F32(); var view = r.U8(); var craft = r.I32(); // v0.3.10 (v0310-hand)
        return new SteerFrame(seq, new Steer(body, new Vector2(mx, my), yaw, pitch, keys, ax, az, view, craft));
    }
    public static AnswerFrame Answer(PackR r)
    {
        var seq = r.U32(); var passed = r.Bool(); var bug = r.Text(); var fetch = r.Text(); var detach = r.Text();
        var made = new int[Math.Min((int)r.U16(), Wire.MostListItems + 1)]; if (made.Length > Wire.MostListItems) throw new BrokenFrame("answer"); for (var i = 0; i < made.Length; i++) made[i] = r.I32();
        var joined = new int[Math.Min((int)r.U16(), Wire.MostListItems + 1)]; if (joined.Length > Wire.MostListItems) throw new BrokenFrame("answer"); for (var i = 0; i < joined.Length; i++) joined[i] = r.I32();
        var refused = r.Bool() ? r.Text() : null; return new AnswerFrame(seq, passed, bug, fetch, detach, made, joined, refused);
    }
    public static PauseWishFrame PauseWish(PackR r) => new(r.Bool());
    public static PauseFrame Pause(PackR r) { var paused = r.Bool(); var by = r.U8(); var left = r.F32(); byte h = r.U8(), b = r.U8(); return new PauseFrame(paused, by <= 2 ? (Side)by : Side.Nobody, float.IsFinite(left) ? Math.Clamp(left, 0, 3600) : 0, h, b); }
    public static ChatFrame Chat(PackR r) => new(r.Text());
    public static GoneFrame Gone(PackR r) { var seat = r.U8(); var final = r.Bool(); return new GoneFrame(seat == 0 ? SeatRole.Host : SeatRole.Guest, final); }
    public static BackFrame Back(PackR r) => new(r.U8() == 0 ? SeatRole.Host : SeatRole.Guest);
    public static EndFrame End(PackR r) { var winner = r.U8(); var why = r.U8(); var tick = r.I64(); return new EndFrame(winner <= 2 ? (Side)winner : Side.Nobody, why <= 3 ? (EndWhy)why : EndWhy.Closed, tick); }
    public static ResumeFrame Resume(PackR r) => new(r.I64());
    public static AgainFrame Again(PackR r) => new(r.Bool());
}
