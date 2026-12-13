using System.Buffers.Binary;
using Dirtside.Assets;

namespace Dirtside.Audio;

/// <summary>A sound in memory: samples per channel interleaved, as floats in -1..1.</summary>
public sealed record PcmSound(int SampleRate, int Channels, float[] Samples)
{
    public int Frames => Samples.Length / Channels;
    public float Seconds => Frames / (float)SampleRate;
}

/// <summary>
/// WAV files: reads 16/24/32-bit PCM and 32-bit float, mono or stereo; writes 16-bit or 24-bit PCM. A missing or damaged
/// file is an <see cref="AssetException"/> naming it.
/// </summary>
public static class Wav
{
    public static PcmSound Read(string path)
    {
        byte[] bytes;
        try { bytes = Dirtside.Assets.AssetFiles.Read(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new AssetException(path, $"the sound could not be read: {e.Message}"); }
        try { return Parse(bytes); }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException)
        {
            throw new AssetException(path, $"the sound is damaged or not a WAV file ({e.Message})");
        }
    }

    /// <summary>A file's samples as two bytes each (how the bank keeps them): a 16-bit file as it is, any other rounded to it.</summary>
    public static (short[] Samples, int Rate, int Channels) Read16(string path)
    {
        var s = Read(path);
        return (SoundTake.From(s.Samples, s.SampleRate).Samples, s.SampleRate, s.Channels);
    }

    public static PcmSound Parse(ReadOnlySpan<byte> b)
    {
        if (b.Length < 12 || b[..4].SequenceCompareTo("RIFF"u8) != 0 || b.Slice(8, 4).SequenceCompareTo("WAVE"u8) != 0)
            throw new InvalidDataException("no RIFF/WAVE header");
        int format = 0, channels = 0, rate = 0, bits = 0;
        var o = 12;
        while (o + 8 <= b.Length)
        {
            var id = b.Slice(o, 4);
            var size = BinaryPrimitives.ReadInt32LittleEndian(b.Slice(o + 4, 4));
            var body = o + 8;
            if (size < 0 || body + size > b.Length)
                size = b.Length - body; // some writers leave the data size open
            if (id.SequenceCompareTo("fmt "u8) == 0)
            {
                format = BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(body, 2));
                channels = BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(body + 2, 2));
                rate = BinaryPrimitives.ReadInt32LittleEndian(b.Slice(body + 4, 4));
                bits = BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(body + 14, 2));
                if (format == 0xFFFE && size >= 26)
                    format = BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(body + 24, 2)); // extensible: sub-format
            }
            else if (id.SequenceCompareTo("data"u8) == 0)
            {
                if (channels is < 1 or > 2 || rate <= 0)
                    throw new InvalidDataException($"unsupported format ({channels} channels, {rate} Hz)");
                var data = b.Slice(body, size);
                var step = bits / 8;
                var n = data.Length / step;
                n -= n % channels;
                var s = new float[n];
                for (var i = 0; i < n; i++)
                {
                    var p = data.Slice(i * step, step);
                    s[i] = (format, bits) switch
                    {
                        (1, 16) => BinaryPrimitives.ReadInt16LittleEndian(p) / 32768f,
                        (1, 24) => ((p[0] | (p[1] << 8) | (p[2] << 16)) << 8 >> 8) / 8388608f,
                        (1, 32) => BinaryPrimitives.ReadInt32LittleEndian(p) / 2147483648f,
                        (3, 32) => BinaryPrimitives.ReadSingleLittleEndian(p),
                        _ => throw new InvalidDataException($"unsupported sample format {format}/{bits}-bit"),
                    };
                }
                return new PcmSound(rate, channels, s);
            }
            o = body + size + (size & 1);
        }
        throw new InvalidDataException("no data chunk");
    }

    /// <summary>Writes PCM (16 or 24 bit), clamping to -1..1 (a mix is limited well below that before it gets here).</summary>
    public static void Write(string path, PcmSound sound, int bits = 16)
    {
        if (bits is not (16 or 24))
            throw new ArgumentException("bits must be 16 or 24", nameof(bits));
        var step = bits / 8;
        var data = sound.Samples.Length * step;
        var b = new byte[44 + data];
        "RIFF"u8.CopyTo(b);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(4), 36 + data);
        "WAVEfmt "u8.CopyTo(b.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(22), (short)sound.Channels);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(24), sound.SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(28), sound.SampleRate * sound.Channels * step);
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(32), (short)(sound.Channels * step));
        BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(34), (short)bits);
        "data"u8.CopyTo(b.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(40), data);
        var o = 44;
        foreach (var x in sound.Samples)
        {
            var c = Math.Clamp(x, -1f, 1f);
            if (bits == 16)
                BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(o), (short)MathF.Round(c * 32767f));
            else
            {
                var v = (int)MathF.Round(c * 8388607f);
                b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); b[o + 2] = (byte)(v >> 16);
            }
            o += step;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllBytes(path, b);
    }
}
