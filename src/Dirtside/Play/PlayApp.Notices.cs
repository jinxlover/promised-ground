using System.Numerics;

namespace Dirtside.Play;

// v0.3.10 (comments-bubble): what the window itself writes is drawn after the labels, so its places are told to them before: no label and no man's words ever lie under it.
public sealed partial class PlayApp
{
    private const string PausedWords = "PAUSED  (Space goes on)";

    /// <summary>Once a frame, after the parts and before the labels are placed. Each line here stands where TopLine, SlowedLine, RealSpeedLine, SaveWords and the online war's part draw it.</summary>
    private void KeepNotices(PlayContext c, Ui ui)
    {
        var labels = c.Labels; var top = new Vector2(ui.Size.X / 2, UiStyle.NoticeY + 12);
        if (c.Speed == 0 && _link is null) labels.KeepWords(ui, top, PausedWords, 20, middle: true); else if (_time < _stoppedUntil) labels.KeepWords(ui, top, Stopped, 18, middle: true);
        if (_tape?.From is not null) { var wide = MathF.Min(ui.Size.X, 760); labels.Keep(top + new Vector2(-wide / 2, 36), new Vector2(wide, 26)); } // a replay's line: its words change every tick, so a fixed width
        if (RealSpeedShows(c)) labels.KeepWords(ui, SpeedAt, _realWords, UiStyle.TextSmall); if (SlowedShows(c)) labels.KeepWords(ui, SpeedAt, _slowWhy, UiStyle.TextSmall);
        if (_tellFor > 0 || Saving) labels.KeepWords(ui, SavedAt(ui), _tellFor > 0 ? _tell : SavingWords, _tellFor > 0 && _tellBad ? 18 : 15, middle: true);
        if (_online is { } chat) { chat.Above = RadioLine.Of(c) is { Draws: true } asks ? asks.At.Y : float.MaxValue; chat.Keep(labels, ui, Now); } // v0.3.10 (v0310-hand): above a sergeant's request
    }
    private const string SavingWords = "Saving..."; private static Vector2 SavedAt(Ui ui) => new(ui.Size.X / 2, ui.Size.Y - 150);
}
