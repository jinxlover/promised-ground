using System.Reflection;
using System.Text.Json;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Save;

/// <summary>What the list of saves shows. Kind: own, quick or auto. Seconds: of the war; Played: the player's own. Line: how the war stands, in a few words. War: the same in all saves of one war. Wide, High: of the small picture.</summary>
public sealed record SaveInfo(string Name, string Kind, DateTime Date, double Seconds, string Line, string Version, double Played = 0, string War = "", int Wide = 0, int High = 0);
/// <summary>What a save says without being opened. Changed: every number that differs from the game's own. Window: what the window put in.</summary>
public sealed record SaveLook(SaveInfo Info, byte[] Picture, ulong Seed, WarSetup War, Dictionary<string, float> Changed, Dictionary<string, JsonElement> Window);

/// <summary>How to build the world that the rest is put into. Fresh: numbers that are only read when a war begins, as they were then. Changed: the player's own. Lists: the order of the things the data files name. Ground: heights, to see that the planet comes out the same.</summary>
internal sealed record SaveStart(ulong Seed, WarSetup War, Dictionary<string, float> Fresh, Dictionary<string, float> Changed, Dictionary<string, string[]> Lists, float[] Ground);
internal sealed record SaveHead(int Format, SaveInfo Info, SaveStart Start, Dictionary<string, JsonElement> Window);

/// <summary>
/// One war in one file: a head that is quickly read (name, date, picture), then the shapes of everything, then everything, packed. Opening builds the world anew from its seed and puts the saved state into it.
/// </summary>
public sealed class WarSave
{
    private const int Format = 1; private static readonly byte[] Magic = "a war\r\n\x1a"u8.ToArray(); private static readonly JsonSerializerOptions Json = new() { IncludeFields = true }; private static readonly Lazy<BattleNumbers> Numbers = new(() => BattleNumbers.Own(0, 0));
    private readonly SaveHead _head; private readonly byte[] _picture; private readonly SavedState _state;

    public SaveInfo Info => _head.Info; public SavedState State => _state;
    private WarSave(SaveHead head, byte[] picture, SavedState state) { _head = head; _picture = picture; _state = state; }

    /// <summary>While the war is made ready and nobody plays yet: saves it once into nothing, so that the first real save finds everything worked out and its memory fetched. Otherwise that one takes a quarter of a second.</summary>
    public static void Prepare(BattleSim war) { if (war.Started is null) return; for (var i = 0; i < 2; i++) { var w = Take(war, new SaveInfo("", "", default, 0, "", "")); w._state.Write(Stream.Null); } Out.Prepare(600); }

    /// <summary>Between two steps, on the thread that steps: what the war is now. Then <see cref="Write"/> it on another.</summary>
    /// <param name="picture">Info.Wide x Info.High, three bytes for each point, or nothing.</param>
    /// <param name="window">What the window wants to find again, by name.</param>
    public static WarSave Take(BattleSim war, SaveInfo info, byte[]? picture = null, Dictionary<string, JsonElement>? window = null)
    {
        if (war.Started is not { } w) throw new SaveTrouble("Only a war can be saved."); war.Earth.BeforeSave(); var n = Numbers.Value; var changed = war.Data.Changed ?? new Dictionary<string, float>(); var fresh = new Dictionary<string, float>(); foreach (var x in n.All) if (x.Acts == Acts.New) fresh[x.Key] = changed.TryGetValue(x.Key, out var v) ? v : x.Own;
        var start = new SaveStart(war.Seed, w, fresh, changed.Where(c => !fresh.ContainsKey(c.Key)).ToDictionary(), Lists(war.Data), Ground(war)); return new WarSave(new SaveHead(Format, info, start, window ?? []), picture ?? [], SavedState.Take(war));
    }

    /// <summary>Once, on any thread. The file appears only when it is whole; what was there under that name stays until then.</summary>
    public void Write(string file)
    {
        var beside = file + ".new"; try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!); using (var f = new FileStream(beside, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
            {
                var head = JsonSerializer.SerializeToUtf8Bytes(_head, Json); f.Write(Magic); Number(f, head.Length); Number(f, (int)Packed.Sum(head)); f.Write(head); Number(f, _picture.Length); f.Write(_picture); var scratch = Packed.Scratch(); var notes = SavedState.Notes(typeof(BattleSim)); for (var i = 0; i < notes.Length; i += Out.Large) Packed.Write(f, notes.AsSpan(i, Math.Min(Out.Large, notes.Length - i)), scratch);
                Packed.End(f); _state.Write(f); f.Flush(true);
            }
            File.Move(beside, file, overwrite: true);
        }
        finally { _state.Drop(); try { File.Delete(beside); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }
    private static void Number(Stream f, int n) => f.Write(BitConverter.GetBytes(n));
    private static int Number(Stream f) { Span<byte> b = stackalloc byte[4]; f.ReadExactly(b); return BitConverter.ToInt32(b); }

    private static (SaveHead Head, byte[] Picture) Read(Stream f)
    {
        try
        {
            var m = new byte[Magic.Length]; if (f.ReadAtLeast(m, m.Length, false) < m.Length || !m.AsSpan().SequenceEqual(Magic)) throw new SaveTrouble("This file is no save of a war."); var n = Number(f); var sum = Number(f); if (n is <= 0 or > 1 << 26) throw In.Broken("its head has no sensible size"); var head = new byte[n]; f.ReadExactly(head); if ((int)Packed.Sum(head) != sum) throw In.Broken("its head was changed on the disk");
            using (var d = JsonDocument.Parse(head)) if (d.RootElement.GetProperty("Format").GetInt32() != Format) throw OldShapes.Other("another format of file"); var h = JsonSerializer.Deserialize<SaveHead>(head, Json)!; n = Number(f); if (n is < 0 or > 1 << 26 || n != h.Info.Wide * h.Info.High * 3) throw In.Broken("its picture has no sensible size"); var p = new byte[n]; f.ReadExactly(p); return (h, p);
        }
        catch (Exception e) when (e is EndOfStreamException or JsonException or KeyNotFoundException or InvalidOperationException) { throw new SaveTrouble("This save is damaged and can't be opened.", e.Message, e); }
    }
    private static FileStream Open(string file) => new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20);
    private static OldShapes Notes(Stream f) { var b = new MemoryStream(); using var p = Packed.Read(f); while (p.MoveNext()) b.Write(p.Current.Item1, 0, p.Current.Item2); return SavedState.ReadNotes(b.ToArray()); }

    /// <summary>Name, date, hours, picture and the rest of the head. Quick.</summary>
    public static SaveLook Look(string file) { using var f = Open(file); var (h, p) = Read(f); return new SaveLook(h.Info, p, h.Start.Seed, h.Start.War, Changed(h.Start), h.Window); }
    private static Dictionary<string, float> Changed(SaveStart s) { var c = new Dictionary<string, float>(s.Changed); foreach (var (k, v) in s.Fresh) if (Numbers.Value.Find(k) is { } x && x.Own != v) c[k] = v; return c; }

    /// <summary>Whether this game can open it, as far as can be seen without building the world: throws <see cref="SaveTrouble"/> if not. Reads the whole file once.</summary>
    public static void Check(string file) { using var f = Open(file); var (h, _) = Read(f); Fits(h, Notes(f)); Packed.Check(f); }

    private static void Fits(SaveHead h, OldShapes old)
    {
        var t = old.Troubles(SavedState.Reach(typeof(BattleSim))); foreach (var (name, now) in Lists(BattleData.Load())) if (h.Start.Lists.TryGetValue(name, out var was)) { for (var i = 0; i < was.Length; i++) if (i >= now.Length || now[i] != was[i]) { t.Add($"{name}: number {i} was {was[i]} and is {(i < now.Length ? now[i] : "nothing")}. New ones belong at the end of the list"); break; } }
        if (t.Count > 0) throw OldShapes.Other($"written by {h.Info.Version}; " + string.Join("; ", t));
    }

    /// <summary>The war, exactly where it was. Takes as long as beginning one.</summary>
    public static BattleSim Load(string file, int threads = 0)
    {
        using var f = Open(file); var (h, _) = Read(f); var old = Notes(f); Fits(h, old); var s = h.Start;
        var war = BattleSim.NewWar(s.Seed, s.War, Numbers.Value.Make(Changed(s)), threads); try
        {
            var g = Ground(war); for (var i = 0; i < s.Ground.Length; i++) if (g.Length != s.Ground.Length || MathF.Abs(g[i] - s.Ground[i]) > 0.02f) throw new SaveTrouble("This save is from another version of the game, which made planets in another way. It can't be opened with this one.", $"height {i}"); SavedState.Fill(war, f, old); war.Warm(); return war;
        }
        catch { war.Dispose(); throw; }
    }

    /// <summary>The names of every list in the data files, in their order. Orders and bodies call things by their place in it, so a list may only grow at its end once a game with it has been given away.</summary>
    private static Dictionary<string, string[]> Lists(BattleData d)
    {
        var l = new Dictionary<string, string[]>(); void Into(string path, object? o, int deep)
        {
            if (o is null || deep > 4) return; foreach (var m in o.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => (f.Name, Value: f.GetValue(o))).Concat(o.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetIndexParameters().Length == 0).Select(p => (p.Name, Value: p.GetValue(o)))))
                if (m.Value is Array a && a.GetType().GetElementType()!.GetProperty("Name") is { } n && n.PropertyType == typeof(string)) l[path + m.Name] = [.. a.Cast<object>().Select(x => (string)n.GetValue(x)!)]; else if (m.Value is not null && m.Value is not Array && m.Value.GetType().DeclaringType == typeof(BattleData)) Into(path + m.Name + ".", m.Value, deep + 1);
        }
        Into("", d, 0); return l;
    }

    private static float[] Ground(BattleSim war) { const int side = 24; var g = new float[side * side]; var half = war.HalfSize * 0.98; var land = war.Earth.Land; for (var i = 0; i < g.Length; i++) g[i] = land.Height((i % side + 0.5) / side * 2 * half - half, (i / side + 0.5) / side * 2 * half - half); return g; }
}
