using System.Runtime.InteropServices;

namespace Dirtside.Play;

/// <summary>Puts words on the Windows clipboard. Tests put something else in its place.</summary>
public static class SettingsClipboard
{
    public static Func<string, bool> Copy { get; set; } = ToWindows;

    private static bool ToWindows(string text)
    {
        var open = false; for (var k = 0; k < 10 && !(open = OpenClipboard(0)); k++) Thread.Sleep(5); if (!open) return false;
        try
        {
            if (!EmptyClipboard()) return false; var m = GlobalAlloc(2, (nuint)(text.Length + 1) * 2); if (m == 0) return false; var p = GlobalLock(m); if (p == 0) { GlobalFree(m); return false; }
            Marshal.Copy(text.ToCharArray(), 0, p, text.Length); Marshal.WriteInt16(p, text.Length * 2, 0); GlobalUnlock(m); if (SetClipboardData(13, m) != 0) return true; GlobalFree(m); return false;
        }
        finally { CloseClipboard(); }
    }

    [DllImport("user32.dll")] private static extern bool OpenClipboard(nint window);
    [DllImport("user32.dll")] private static extern bool EmptyClipboard();
    [DllImport("user32.dll")] private static extern nint SetClipboardData(uint format, nint memory);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("kernel32.dll")] private static extern nint GlobalAlloc(uint flags, nuint bytes);
    [DllImport("kernel32.dll")] private static extern nint GlobalLock(nint memory);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(nint memory);
    [DllImport("kernel32.dll")] private static extern nint GlobalFree(nint memory);
}
