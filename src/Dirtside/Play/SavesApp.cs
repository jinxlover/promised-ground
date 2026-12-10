using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Play;

// Saving and loading in the window. A save is asked for, the next picture is kept small, and between two steps the war is copied; another thread packs and writes it while the game goes on.
public sealed partial class PlayApp
{
    private sealed record Asked(string? File, string Name, string Kind); // no file: the next place of the ring
    private Asked? _asked; private bool _wantShot, _shooting; private byte[]? _shot; private Task<string>? _writing; private Asked? _written; private double _sinceSave, _played, _tellFor; private long _savedAt, _savingAt; private string _warId = "", _tell = ""; private bool _tellBad;

    /// <summary>A war is being played, not only shown behind the first menu or played back.</summary>
    public bool CanSave => Real is { AtWar: true, Spectated: false } && Setup.Online is null && _c is not null && !_menu.Front && _tape is { Playing: false }; // v0.3: never in an online war (the host's own save for Resume is OnlineSave)
    /// <summary>Grows whenever the saves on the disk have changed.</summary>
    public int SavesVersion { get; private set; }
    /// <summary>How long the game stood still for the last save, in milliseconds.</summary>
    public double SaveStood { get; private set; }
    public bool Saving => _asked is not null || _writing is not null;

    public void Save(string file, string name, string kind = "own") { if (!CanSave) { Tell("Only a war can be saved", true); return; } _asked = new Asked(file, name, kind); _wantShot = true; }
    private void Tell(string words, bool bad = false) { _tell = words; _tellBad = bad; _tellFor = bad ? 12 : 2.5; if (bad && _menu.Open) _menu.Trouble = words; if (bad) GameLog.Say(Area.Files, "WRONG: " + words); }

    /// <summary>Before the parts see the keys: S and others may mean something without Ctrl.</summary>
    private void SaveKeys(PlayInput input)
    {
        if (input.Ctrl) { input.Held.Remove("S"); if (input.Take("S")) Save(Saves.Quick, "Quick save", "quick"); } if (!input.Take("F9")) return; if (File.Exists(Saves.Quick)) Open(Saves.Quick); else Tell("There is no quick save yet. Ctrl+S makes one", true);
    }

    /// <summary>Each frame, while the rules stand still.</summary>
    private void SaveWork()
    {
        _tellFor -= _dt; if (_writing is { IsCompleted: true }) Written(); if (_c is null || Real is not { } real) return; OnlineSave(); if (!_menu.Open) { _played += _dt; if (_effective > 0) _sinceSave += _dt; }
        if (_asked is null && _writing is null && Settings.Autosave > 0 && _sinceSave > Settings.Autosave * 60 && CanSave && real.End == BattleEnd.None) { _asked = new Asked(null, "Automatic save", "auto"); _wantShot = true; } if (_asked is not null && !_wantShot && !_shooting && _writing is null) Copy();
    }

    /// <summary>The window's image is ours: the picture that is drawn now is the save's.</summary>
    private void AskShot() { if (!_wantShot || _photo || _swapchain.Capturing) return; _wantShot = false; _shooting = true; _swapchain.RequestCapture(bare: true); }
    private void TookShot() { if (!_shooting) return; _shooting = false; _shot = _swapchain.TakeSmall(Saves.Wide, Saves.High); }

    private void Copy()
    {
        var (a, s, c) = (_asked!, Real!, _c!); _asked = null; _sinceSave = 0; try
        {
            var t = Stopwatch.GetTimestamp(); var window = new Dictionary<string, JsonElement> { ["camera"] = JsonSerializer.SerializeToElement(new[] { c.At.X, c.At.Y, _camera!.Camera.ViewWidthMetres, _camera.Camera.YawDeg }) }; if (_parts.OfType<SettingsPart>().FirstOrDefault() is { } b) window["balance"] = JsonSerializer.SerializeToElement(b.State.ToJson()); Saves.Keep(_parts, window);
            var save = WarSave.Take(s, new SaveInfo(a.Name, a.Kind, DateTime.Now, s.Tick / 20.0, Saves.Line(s), BattleTape.GameVersion, _played, _warId, _shot is null ? 0 : Saves.Wide, _shot is null ? 0 : Saves.High), _shot, window); SaveStood = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            _savingAt = s.Tick; _written = a; _writing = Task.Factory.StartNew(() =>
            {
                Thread.CurrentThread.Priority = ThreadPriority.BelowNormal; try { var w = Stopwatch.StartNew(); var file = a.File ?? Saves.NextAuto(save.Info.War); save.Write(file); return FormattableString.Invariant($"Saved {Path.GetFileName(file)} at tick {_savingAt}: the game stood still for {SaveStood:0.0} ms, {save.State.Copied >> 20} MB copied, {save.State.Pages} pages later ({save.State.PagesTakenEarly} early), written in {w.ElapsedMilliseconds} ms, {new FileInfo(file).Length / 1024} KB"); } finally { Thread.CurrentThread.Priority = ThreadPriority.Normal; }
            }, TaskCreationOptions.LongRunning);
        }
        catch (Exception e) when (e is SaveTrouble or InvalidOperationException) { GameLog.Say(Area.Files, "WRONG: the war can't be saved: " + e); Tell("The war could not be saved: " + e.Message, true); }
    }

    private void Written()
    {
        var t = _writing!; _writing = null; SavesVersion++; try { GameLog.Say(Area.Files, t.GetAwaiter().GetResult()); _savedAt = _savingAt; if (_written!.Kind != OnlineKind) Tell(_written.Kind == "auto" ? "Saved by itself" : "Saved"); } // v0.3: the online war's own save is said nowhere
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException) { GameLog.Say(Area.Files, "WRONG: the save could not be written: " + e); Tell("The war could not be saved: " + e.Message, true); }
    }

    /// <summary>The player leaves this war, for another or for good: whatever was being written is finished, and what came after it is saved too.</summary>
    private void LeaveWar()
    {
        Wait(); _wantShot = _shooting = false; if (_writing is { } w) { try { w.Wait(); } catch (AggregateException) { } Written(); } if (_asked is not null) Copy(); else if (CanSave && Real!.Tick - _savedAt > 200 && Real.End == BattleEnd.None) { _asked = new Asked(null, "Automatic save", "auto"); Copy(); } if (_writing is { } x) { try { x.Wait(); } catch (AggregateException) { } Written(); }
        OnlineLeaving(); // v0.3: the host's online war is saved for Resume as the game closes or leaves it
    }

    /// <summary>Leaves this war and goes on with a saved one. If that can't be opened nothing happens, and the player is told why.</summary>
    public void Open(string file)
    {
        if (Setup.Online is not null) { Tell("Not in an online war", true); return; } // v0.3: no loading by hand online
        try
        {
            WarSave.Check(file); var look = WarSave.Look(file); Directory.CreateDirectory(SettingsState.Usual); File.Copy(file, Saves.Began, true); // leaving may replace the file itself
            var state = new SettingsState(); if (look.Window.TryGetValue("balance", out var b)) state.FromJson(JsonNode.Parse(b.GetRawText())); string? data = null; if (look.Changed.Keys.Any(k => !k.StartsWith("battle."))) state.Numbers.Write(data = Path.Combine(state.Home, "loaded"), look.Changed);
            _want = new PlaySetup(look.Seed, (int)state[state.Numbers.Find("battle.bugs")!], (int)state[state.Numbers.Find("battle.men")!], data) { War = look.War, Save = Saves.Began }; GameLog.Say(Area.Files, $"Opens {file}: {look.Info}"); _menu.Close();
        }
        catch (Exception e) when (e is SaveTrouble or IOException or UnauthorizedAccessException or JsonException) { GameLog.Say(Area.Files, $"WRONG: {file} can't be opened: {e.Message} {(e as SaveTrouble)?.Detail}"); Tell(e.Message, true); }
    }

    /// <summary>Before the balance panel is made: it begins with what the player had set in this war.</summary>
    private static void Balance(string from) { if (!WarSave.Look(from).Window.TryGetValue("balance", out var b)) return; var s = new SettingsState(); s.FromJson(JsonNode.Parse(b.GetRawText())); if (s.SaveLast() is { } no) GameLog.Say(Area.Files, "WRONG: " + no); }

    /// <summary>The war is on the window. One from a save goes on where it was, standing still until the player has looked round.</summary>
    private void Arrived(PlayContext c, string? from)
    {
        var s = _sim!; _asked = null; _wantShot = _shooting = false; _shot = null; _savedAt = s.Tick; _sinceSave = _played = 0; _warId = Guid.NewGuid().ToString("N"); if (from is null) return; var look = WarSave.Look(from); if (look.Info.War != "") _warId = look.Info.War; _played = look.Info.Played;
        if (look.Window.TryGetValue("camera", out var v) && v.Deserialize<float[]>() is { Length: 4 } at) _camera!.GoTo(new Vector2(at[0], at[1]), at[2], at[3], now: true); Saves.PutBack(_parts, look.Window); _told = s.Tick; GameLog.Tick = _told; _time = _drawn = Math.Max(0, _told * Tick - 1e-4); c.Time = _time; c.Live.TickTime = Math.Max(0, _told - 1) * Tick; if (_told > 0) _picture!.Tick(); if (_tape is not { Playing: true }) c.Speed = 0;
    }

    private void SaveWords(Ui ui)
    {
        if (_tellFor > 0) ui.TextAt(new Vector2(ui.Size.X / 2, ui.Size.Y - 150), _tell, _tellBad ? Ui.Glow : Ui.Bone, _tellBad ? 18 : 15, middle: true); else if (Saving) ui.TextAt(new Vector2(ui.Size.X / 2, ui.Size.Y - 150), "Saving...", Ui.Dim, 15, middle: true);
    }
}
