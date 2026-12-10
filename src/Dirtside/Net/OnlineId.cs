using System.Security.Cryptography;

namespace Dirtside.Net;

/// <summary>
/// v0.3 (mp-lobby): this PC's private id for online play (docs/ONLINE.md "hello"): 32 random hex letters, made on first use and kept in %APPDATA%\Promised Ground\online\id.txt.
/// Sent only in the lobby's hello; never shown to the player or to other players (they see a lobby handle). Deleting the file makes a new player. Nothing personal is in it.
/// </summary>
public static class OnlineId
{
    private static readonly object Lock = new(); private static string? _id;

    /// <summary>Where it is kept.</summary>
    public static string File => Path.Combine(Homes.Player, "online", "id.txt");

    /// <summary>The id, read once or made once. If it can't be kept (no rights to the folder), this run still has one, and the next run makes another.</summary>
    public static string Get()
    {
        lock (Lock)
        {
            if (_id is not null) return _id;
            try { if (System.IO.File.Exists(File) && System.IO.File.ReadAllText(File).Trim() is { Length: 32 } t && t.All(Uri.IsHexDigit)) return _id = t.ToLowerInvariant(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            _id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
            try { Directory.CreateDirectory(Path.GetDirectoryName(File)!); System.IO.File.WriteAllText(File, _id); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GameLog.Say(Area.Files, $"The online id could not be kept: {e.Message}"); }
            return _id;
        }
    }
}
