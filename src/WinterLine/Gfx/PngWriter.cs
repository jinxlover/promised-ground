using Brutal.StbApi;

namespace WinterLine.Gfx;

public static class PngWriter
{
    /// <summary>Saves tightly packed RGBA bytes (top row first) as a PNG, creating the folder if needed.</summary>
    public static void Save(string path, int width, int height, ReadOnlySpan<byte> rgba)
    {
        if (rgba.Length != (long)width * height * 4)
            throw new ArgumentException($"Expected {(long)width * height * 4} bytes of pixels, got {rgba.Length}.");

        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        if (!Stb.WritePng(fullPath, width, height, 4, rgba))
            throw new IOException($"Could not write the PNG: {fullPath}");
    }
}
