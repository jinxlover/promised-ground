using System.Globalization;
using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v034-sky (B03): the Sky gun's sight by hand. The crosshair is where the hands lay the guns; a ring shows where the barrels point now (the mount follows at its crew's rate). Bottom left:
// the rounds ready, the word ("Firing", "Laying", "Ready", "No shells", "Nothing in reach"), the range the next round bursts at, and the pause between bursts. Words are made only when a number changes.
public sealed partial class DirectHud
{
    private int _skyRounds = -1, _skyFuze = -1; private string _skyRoundsWords = "", _skyFuzeWords = "", _skyHint = "", _skyHintBack = ""; private string? _skyHintFor;

    /// <summary>A Sky gun by hand. Behind: the second view (low behind the mount). CamYaw, CamPitch: the look the camera has (the hands' lay).</summary>
    public void Sky(IUi ui, in SteerNow now, float fovDeg, bool behind, float hit, float kill, float camYaw, float camPitch)
    {
        var size = ui.Size; var mid = size / 2; var per = PerRadian(size.Y, fovDeg);
        Labels?.Sight(mid); Marks(ui, mid, hit, kill); ui.Line2(mid - new Vector2(18, 0), mid - new Vector2(6, 0), Bone with { W = 0.8f }, 2); ui.Line2(mid + new Vector2(6, 0), mid + new Vector2(18, 0), Bone with { W = 0.8f }, 2);
        ui.Line2(mid - new Vector2(0, 18), mid - new Vector2(0, 6), Bone with { W = 0.8f }, 2); ui.Line2(mid + new Vector2(0, 6), mid + new Vector2(0, 18), Bone with { W = 0.8f }, 2);
        var off = new Vector2(-MathF.IEEERemainder(now.TurretYaw - camYaw, MathF.Tau), -(now.TurretPitch - camPitch)) * per; var line = Vector2.Clamp(mid + off, new Vector2(8), size - new Vector2(8));
        Labels?.Hush(line - new Vector2(11), new Vector2(22)); ScreenRing(ui, line, 9, now.OnBearing ? Bone : Dim, 2); // where the barrels point now
        var at = new Vector2(24, size.Y - 112); Block(ui, at, new Vector2(250, 92));
        if (now.Shells != _skyRounds) { _skyRounds = now.Shells; _skyRoundsWords = string.Create(CultureInfo.InvariantCulture, $"{_skyRounds} rounds"); }
        ui.TextAt(at + new Vector2(12, 8), _skyRoundsWords, now.Shells == 0 ? Red : Bone, 22); ui.TextAt(at + new Vector2(140, 12), now.Word, now.Word is "No shells" ? Red : Bone, 15);
        var fuze = (int)MathF.Round(now.Fuze); if (fuze != _skyFuze) { _skyFuze = fuze; _skyFuzeWords = string.Create(CultureInfo.InvariantCulture, $"Bursts at {fuze} m"); }
        ui.TextAt(at + new Vector2(12, 40), _skyFuzeWords, Dim with { W = 0.95f }, 14);
        if (now.Reload > 0 && now.Reload < 1) { ui.Box(at + new Vector2(12, 68), new Vector2(226, 8), Dim); ui.Box(at + new Vector2(12, 68), new Vector2(226 * Math.Clamp(now.Reload, 0, 1), 8), Orange); }
        var view = _keys[^1]; if (!ReferenceEquals(view, _skyHintFor) || _skyHint.Length == 0) { _skyHintFor = view; var t = KeyMap.Shown(view ?? "T"); _skyHint = $"mouse lays the guns  hold left: fire  right: sight  {t} view  Esc leave"; _skyHintBack = $"mouse lays the guns  hold left: fire  {t} back to command  Esc leave"; }
        Hint(ui, size, behind ? _skyHintBack : _skyHint);
    }
}
