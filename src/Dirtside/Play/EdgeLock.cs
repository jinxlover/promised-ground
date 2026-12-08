using System.Runtime.InteropServices;
using Brutal.GlfwApi;
using Brutal.GlfwApi.Win32;

namespace Dirtside.Play;

/// <summary>
/// v0.1.2 (rtsui; B13 gap 38): edge panning that works in a window. While a war runs in the window and edge panning is on (the Keys page's "Edge panning"), the pointer is kept
/// inside the window so it can rest on the edge; it is let go on Esc (the menu opens), when another program comes to the front (Alt+Tab), while direct control has the cursor,
/// when the war ends and when the window closes. Windows only (ClipCursor); elsewhere it does nothing.
/// </summary>
public sealed class EdgeLock : IDisposable
{
    private bool _held; private Rect _was;

    /// <summary>Whether the pointer should be kept in the window this frame. Pure, for the checks: a war on, edge panning on, the window in front, no menu, the cursor not caught
    /// by direct control, and not a script's hidden window.</summary>
    public static bool Wanted(bool atWar, bool edgePan, bool focused, bool menuOpen, bool caught, bool scripted) => atWar && edgePan && focused && !menuOpen && !caught && !scripted;

    /// <summary>True while the pointer is kept in the window.</summary>
    public bool Held => _held;

    /// <summary>Once a frame: keep the pointer in the window's inside, or let it go.</summary>
    public void Keep(GlfwWindow? window, bool want)
    {
        if (!OperatingSystem.IsWindows() || window is null) { _held = false; return; }
        if (!want) { Free(); return; }
        try
        {
            var hwnd = window.GetWin32Window(); if (hwnd == 0 || !GetClientRect(hwnd, out var inside)) { Free(); return; }
            var corner = new Point { X = inside.Left, Y = inside.Top }; var far = new Point { X = inside.Right, Y = inside.Bottom }; ClientToScreen(hwnd, ref corner); ClientToScreen(hwnd, ref far);
            var r = new Rect { Left = corner.X, Top = corner.Y, Right = far.X, Bottom = far.Y }; if (r.Right - r.Left < 8 || r.Bottom - r.Top < 8) { Free(); return; }
            if (_held && r.Equals(_was)) return; // the window hasn't moved: nothing to ask of Windows
            _was = r; _held = ClipCursor(ref r);
        }
        catch (Exception e) when (e is EntryPointNotFoundException or DllNotFoundException or InvalidOperationException) { _held = false; }
    }

    /// <summary>Lets the pointer go.</summary>
    public void Free()
    {
        if (!_held) return; _held = false; _was = default; if (!OperatingSystem.IsWindows()) return;
        try { ClipCursor(0); } catch (Exception e) when (e is EntryPointNotFoundException or DllNotFoundException) { }
    }

    public void Dispose() => Free();

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [DllImport("user32.dll")] private static extern bool ClipCursor(ref Rect r);
    [DllImport("user32.dll")] private static extern bool ClipCursor(nint none);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint window, out Rect r);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(nint window, ref Point p);
}
