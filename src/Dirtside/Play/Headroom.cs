using System.Runtime.InteropServices;

namespace Dirtside.Play;

/// <summary>
/// Main memory, so the game says so in plain words instead of closing when the PC runs out (docs/DEMO.md "The last test").
/// More soldiers or bugs are refused when main memory is nearly full, and running out anyway gives a message, never a silent close.
/// </summary>
public static class Headroom
{
    /// <summary>Above this share of main memory in use, nothing more is put into a battle.</summary>
    public const int MostLoad = 90;
    /// <summary>Roughly what one more soldier or bug costs in main memory, every table the rules and the picture keep for him counted.</summary>
    public const long PerBody = 4096;

    /// <summary>Null when there is room for this many more; else the words for the player.</summary>
    public static string? Refuse(int many, int loadPercent, ulong freeBytes)
    {
        if (loadPercent < 0) return null; // the PC didn't say: don't stand in the way
        if (loadPercent >= MostLoad) return $"Not put in: this PC's memory is {loadPercent}% full. Fewer at a time, or remove some first.";
        return (ulong)Math.Max(0, many) * PerBody > freeBytes ? "Not put in: there isn't enough free memory on this PC for that many." : null;
    }

    /// <summary>The same, asked of this PC now.</summary>
    public static string? Refuse(int many) { var (load, free) = Now(); return Refuse(many, load, free); }

    /// <summary>What the player is told when memory ran out anyway.</summary>
    public static string Words(Exception? e) => e?.GetBaseException() is OutOfMemoryException
        ? "This PC ran out of memory. There were more soldiers and bugs than it can hold. The game has stopped; start it again with fewer, or close other programs first."
        : e?.GetBaseException().Message ?? "Something went wrong.";

    /// <summary>Share of main memory in use (0 to 100, or -1 when Windows doesn't say) and the bytes still free.</summary>
    public static (int Load, ulong Free) Now()
    {
        var m = new Status { Length = (uint)Marshal.SizeOf<Status>() }; return GlobalMemoryStatusEx(ref m) ? ((int)m.Load, m.Free) : (-1, ulong.MaxValue);
    }

    [StructLayout(LayoutKind.Sequential)] private struct Status { public uint Length, Load; public ulong Total, Free, PageTotal, PageFree, VirtualTotal, VirtualFree, Extended; }
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalMemoryStatusEx(ref Status m);
}
