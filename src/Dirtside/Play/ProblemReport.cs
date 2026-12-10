using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using Dirtside.Gfx;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// One zip with everything needed to see what the player saw: the log, the recording of the battle, the changed numbers, a picture and the player's words. It stays on this PC.
/// The same file plays the battle again: Dirtside --play --replay file.zip.
/// </summary>
public sealed class ProblemReport
{
    public static string Home => Path.Combine(SettingsState.Usual, "reports");
    private const string Words_ = "what went wrong.txt", Tape_ = "recording.txt", Battle_ = "battle/", Began_ = "began.war";
    private Task? _busy; private string _told = "";

    public string File { get; private set; } = "";
    public string Trouble { get; private set; } = "";
    public bool Busy => _busy is { IsCompleted: false };
    /// <summary>What the player types. <see cref="AddWords"/> puts it into the file.</summary>
    public string Words = "";
    public bool Saved => File != "" && !Busy && Trouble == "";
    public bool WordsIn => _told == Words;

    private static string NewName(string kind) { Directory.CreateDirectory(Home); var stem = Path.Combine(Home, $"{kind} {DateTime.Now:yyyy-MM-dd HH-mm-ss}"); var p = stem + ".zip"; for (var k = 2; System.IO.File.Exists(p); k++) p = $"{stem} ({k}).zip"; return p; }

    /// <summary>Call between steps, with a picture of the window. The files are written on another thread.</summary>
    public static ProblemReport Save(string words, BattleTape? tape, PlaySettings settings, string state, (int W, int H, byte[] Rgba)? picture)
    {
        var r = new ProblemReport { Words = words, _told = words }; string file; try { file = r.File = NewName("problem"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { r.Trouble = e.Message; return r; }
        tape?.Check(); var recording = tape?.Text(); var battle = tape?.Battle; var began = tape?.Setup.Save; GameLog.Say(Area.Files, $"Saving a problem report: {file}");
        r._busy = Task.Run(() => { try { Write(file, words, recording, battle, settings, state, picture, began); GameLog.Say(Area.Files, $"Report saved, {new FileInfo(file).Length / 1024} KB"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException) { r.Trouble = e.Message; GameLog.Say(Area.Files, "WRONG: the report could not be saved: " + e); } }); return r;
    }

    /// <summary>After a crash: no picture, and nothing may go wrong again. The file, or "".</summary>
    public static string SaveCrash(Exception? e)
    {
        try { var f = NewName("crash"); var t = BattleTape.Current; Write(f, "The game stopped by itself.\r\n\r\n" + string.Join("\r\n", (e?.ToString() ?? "").Split('\n').Select(l => Homes.Hide(l.TrimEnd('\r')))), t?.Text(), t?.Battle, null, "", null, t?.Setup.Save); return f; } catch (Exception) { return ""; }
    }

    /// <summary>The PC and the game in a few lines, for a comment on the game's page. A crash brings its own first lines.</summary>
    public static string Short(Exception? e)
    {
        var b = new StringBuilder(Homes.Name + " "); b.Append(BattleTape.GameVersion).Append("\r\n").Append(About).Append("\r\n"); if (BattleTape.Current is { Setup.Spectate: true }) b.Append(CultureInfo.InvariantCulture, $"Spectate battle, tick {GameLog.Tick}\r\n"); /* v0.1.5 */ else if (BattleTape.Current is { } t) b.Append(CultureInfo.InvariantCulture, $"Battle {t.Setup.Seed}, {t.Setup.Bugs} bugs, {t.Setup.Men} people, tick {GameLog.Tick}\r\n");
        if (e is not null) foreach (var l in e.ToString().Split('\n').Take(9)) b.Append(Homes.Hide(l.TrimEnd('\r'))).Append("\r\n"); return b.ToString();
    }
    /// <summary>Windows, processor, card, graphics: set when the game starts.</summary>
    public static string About { get; set; } = "";

    public void Wait() => _busy?.Wait();

    public void AddWords()
    {
        if (!Saved) return; try { using var z = ZipFile.Open(File, ZipArchiveMode.Update); z.GetEntry(Words_)?.Delete(); Text(z, Words_, Words); _told = Words; GameLog.Say(Area.Files, "The player's words: " + Words); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { Trouble = e.Message; }
    }

    private static void Text(ZipArchive z, string name, string text) { using var w = new StreamWriter(z.CreateEntry(name, CompressionLevel.Fastest).Open(), new UTF8Encoding(false)); w.Write(text); }

    private static void Write(string file, string words, string? recording, IReadOnlyDictionary<string, byte[]>? battle, PlaySettings? settings, string state, (int W, int H, byte[] Rgba)? picture, string? began)
    {
        GameLog.Settle(); var half = file + ".half"; try
        {
            using (var z = ZipFile.Open(half, ZipArchiveMode.Create))
            {
                Text(z, Words_, words); Text(z, "nothing was sent.txt", "This file was made by the game on this PC. The game sends nothing to anybody by itself.\r\nIn it: the log, a recording of the battle (orders and numbers), the save it began from, changed numbers, graphics settings, what you typed, and (if you asked for the report) a picture of the game's window.\r\nNot in it: your name, the PC's name, your folders. Look inside before you give it to anybody.\r\n"); if (recording is not null) Text(z, Tape_, recording); if (battle is not null) foreach (var (n, b) in battle) { using var s = z.CreateEntry(Battle_ + n, CompressionLevel.Fastest).Open(); s.Write(b); }
                if (began is not null && System.IO.File.Exists(began)) z.CreateEntryFromFile(began, Began_, CompressionLevel.NoCompression); if (state != "") Text(z, "battle now.txt", state); if (settings is not null) Text(z, "settings.json", System.Text.Json.JsonSerializer.Serialize(settings)); Copy(z, Path.Combine(SettingsState.Usual, "last.json"), "my numbers.json"); if (GameLog.Path != "") { Copy(z, GameLog.Path, "log.txt"); Before(z); }
                if (picture is { } p) { var png = file + ".png"; try { PngWriter.Save(png, p.W, p.H, p.Rgba); z.CreateEntryFromFile(png, "picture.png", CompressionLevel.NoCompression); } finally { System.IO.File.Delete(png); } }
            }
            System.IO.File.Move(half, file);
        }
        finally { if (System.IO.File.Exists(half)) System.IO.File.Delete(half); }
    }

    private static void Copy(ZipArchive z, string from, string name) { if (!System.IO.File.Exists(from)) return; using var f = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var s = z.CreateEntry(name, CompressionLevel.Fastest).Open(); if (f.Length > 64L << 20) { f.CopyTo(s); return; } var all = new byte[f.Length]; var n = f.ReadAtLeast(all, all.Length, throwOnEndOfStream: false); s.Write(Homes.Hide(all[..n])); }

    /// <summary>The session before this one, if it didn't end in the ordinary way: the player may have come back to tell us.</summary>
    private static void Before(ZipArchive z)
    {
        var was = Directory.GetFiles(GameLog.Folder, "*.txt").Where(f => !Path.GetFileName(f).Contains("battle") && string.CompareOrdinal(Path.GetFileName(f), Path.GetFileName(GameLog.Path)) < 0).Max(StringComparer.Ordinal); if (was is null) return;
        using (var f = new FileStream(was, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { f.Seek(-Math.Min(f.Length, 400), SeekOrigin.End); if (new StreamReader(f).ReadToEnd().Contains("in the ordinary way")) return; }
        Copy(z, was, "log of the time before.txt"); var tape = Directory.GetFiles(GameLog.Folder, Path.GetFileNameWithoutExtension(was) + " battle *.txt").OrderBy(f => System.IO.File.GetLastWriteTimeUtc(f)).LastOrDefault(); if (tape is not null) Copy(z, tape, "recording of the time before.txt");
    }

    /// <summary>The recording in a report (or a recording's own file), with its battle files put where a battle can read them.</summary>
    public static BattleTape.Recording Open(string file)
    {
        file = Path.GetFullPath(file); if (!file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return BattleTape.Read(System.IO.File.ReadAllText(file), null); using var z = ZipFile.OpenRead(file); var t = z.GetEntry(Tape_) ?? throw new InvalidDataException("There is no recording of a battle in this report.");
        string? folder = null; foreach (var e in z.Entries) if (e.FullName.StartsWith(Battle_, StringComparison.Ordinal) && e.Name != "" && e.FullName == Battle_ + e.Name && e.Name.EndsWith(".json", StringComparison.Ordinal) && Path.GetFileName(e.Name) == e.Name) { folder ??= Directory.CreateDirectory(Path.Combine(SettingsState.Usual, "replay", Path.GetFileNameWithoutExtension(file))).FullName; e.ExtractToFile(Path.Combine(folder, e.Name), overwrite: true); }
        string? save = null; if (z.GetEntry(Began_) is { } g) { save = Path.Combine(Directory.CreateDirectory(Path.Combine(SettingsState.Usual, "replay", Path.GetFileNameWithoutExtension(file))).FullName, Began_); g.ExtractToFile(save, overwrite: true); }
        using var r = new StreamReader(t.Open()); return BattleTape.Read(r.ReadToEnd(), folder, save);
    }

    /// <summary>v0.3: how the battle stands, for whichever war the window shows (a BattleSim, or an online guest's RemoteWar).</summary>
    public static string State(ISim s, PlayContext c) => s switch { Sim.Battle.BattleSim b => State(b, c), Net.RemoteWar r => State(r, c), _ => FormattableString.Invariant($"Tick {s.Tick}.\r\n") };

    /// <summary>v0.3: an online guest's war: what it holds of the host's war and how its link stands (it knows nothing its side doesn't see).</summary>
    public static string State(Net.RemoteWar s, PlayContext c)
    {
        var b = new StringBuilder(); var i = CultureInfo.InvariantCulture; var (up, down) = s.Rate; b.Append(i, $"Online guest. Tick {s.Tick} ({s.Tick / 20.0:0.0} s). Link {s.State}, pipe {s.Start.Pipe.State} {s.Start.Pipe.Why}, {up / 1024:0.0} KB/s up, {down / 1024:0.0} KB/s down. {s.Bodies.Length} bodies and {s.Places.Length} places seen.\r\n");
        b.Append(i, $"Looking at {c.Camera.Focus.X + c.Live.OriginX:0.0}, {c.Camera.Focus.Z + c.Live.OriginZ:0.0}, {c.Camera.ViewWidthMetres:0} m wide, turned {c.Camera.YawDeg:0}. In hand: {string.Join(", ", c.Chosen)}\r\n\r\n"); var g = new GroupInfo[1024]; var n = s.CopyGroups(g);
        for (var k = 0; k < n; k++) { var v = g[k]; b.Append(i, $"{v.Number,4} {v.Kind,-10} {v.Able,4} of {v.Full,-4} at {v.X,7:0.0} {v.Z,7:0.0}  {v.Doing}\r\n"); } return b.ToString();
    }

    /// <summary>How the battle stands, for a reader.</summary>
    public static string State(Sim.Battle.BattleSim s, PlayContext c)
    {
        var b = new StringBuilder(); var i = CultureInfo.InvariantCulture; var t = s.Tally; b.Append(i, $"Tick {s.Tick} ({s.Tick / 20.0:0.0} s). People {t.Men}, down {t.Down}, bugs {t.Bugs}, in their burrows {t.Inside}. Died: {t.MenLost} people, {t.BugsLost} bugs. Shots {t.Shots}, blasts {t.Blasts}. Shells and deeds that found no room: {s.ShellsLost}, {s.DeedsLost}.\r\n");
        b.Append(i, $"Looking at {c.Camera.Focus.X + c.Live.OriginX:0.0}, {c.Camera.Focus.Z + c.Live.OriginZ:0.0}, {c.Camera.ViewWidthMetres:0} m wide, turned {c.Camera.YawDeg:0}. Speed {c.Speed}. In hand: {string.Join(", ", c.Chosen)}\r\nCheats on: {string.Join(", ", Enum.GetValues<CheatKind>().Where(s.On))}\r\n\r\n"); var g = new GroupInfo[1024]; var n = ((ICommanded)s).CopyGroups(g);
        for (var k = 0; k < n; k++) { var v = g[k]; b.Append(i, $"{v.Number,4} {v.Kind,-10} {v.Able,4} of {v.Full,-4} at {v.X,7:0.0} {v.Z,7:0.0}  ammunition {v.Ammo:0.00} courage {v.Nerve:0.00} {(v.Player ? "player's" : "computer's"),-10}  {s.DoingOf(v.Number)}{(s.Wants(v.Number, out _, out var to) ? string.Create(i, $", to {to.X:0.0} {to.Y:0.0}") : "")}\r\n"); } return b.ToString();
    }
}
