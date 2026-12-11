using System.Globalization;
using System.Numerics;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v034-thatch (B04): the Thatch by hand (T). The rules (War/BattleSim.War.Thatch.cs) drive the hull from W A S D, lay the hood toward the look at its own rates and fire bursts while left
// is held (SteerNow Mode 3: TurretYaw, TurretPitch the mount, Least its lowest, Reach, Shells the rounds aboard, Fuze the range the next round bursts at). Its first view is the spotter's
// slot at the top of the hood, looking along the barrels (right narrows it); its chase view is the vehicles' own (DirectPart's default). The panel: speed, rounds, the word, the hood's
// elevation and the burst range; the crosshair is where the barrels point, the ring where the hood is turning to. Nothing is allocated per frame (words remade only when numbers change).
public sealed partial class DirectPart
{
    /// <summary>The spotter's eye over the mount (m above the hull's ground, behind the ring along the barrels).</summary>
    private const float ThatchSlotUp = 3.6f, ThatchSlotBack = 0.15f; // build_thatch.py: the spotter's hatch on the top slat

    partial void ThatchView(PlayContext c, PlayCamera hand, BattleData.SteerData st, float dt, Vector3 fwd, bool scope)
    {
        var ground = c.Battle.Ground(_eye.X, _eye.Y); var along = Ahead3(_now.TurretYaw, _now.TurretPitch); var flat = Ahead3(_now.TurretYaw, 0);
        var eye = new Vector3(_eye.X, ground + ThatchSlotUp, _eye.Y) - flat * ThatchSlotBack; Ease(scope ? st.Truck?.ScopeFov ?? 20 : st.Fov, dt);
        Crowd.CrowdPart.HiddenBody = _body; Hold(c, hand, eye, along, Lens.Direct(_fov, st.FarClamp));
    }

    private int _thatchRounds = -1, _thatchSpeed = -1, _thatchFuze = -1, _thatchDeg = int.MinValue; private string _thatchRoundsWords = "", _thatchSpeedWords = "", _thatchFuzeWords = "", _thatchDegWords = "";
    private static readonly Vector4 ThatchBone = Ui.Bone, ThatchDim = new(0.78f, 0.735f, 0.64f, 0.45f), ThatchBack = new(0.05f, 0.05f, 0.05f, 0.55f), ThatchRed = new(0.95f, 0.18f, 0.12f, 1);
    private const string ThatchHint = "Mouse lays the hood   Left: fire   Right: sight";

    /// <summary>The Thatch's panel and marks (Draw).</summary>
    private void ThatchHud(IUi ui)
    {
        var size = ui.Size; var mid = size / 2; var per = DirectHud.PerRadian(size.Y, _fov); var sight = _view == DirectView.First || Scoped;
        float camYaw = sight ? _now.TurretYaw : _yaw, camPitch = sight ? _now.TurretPitch : _pitch - 0.22f;
        static Vector2 On(Vector2 mid, Vector2 off, float per, Vector2 size) => Vector2.Clamp(mid + new Vector2(-off.X, -off.Y) * per, new Vector2(8), size - new Vector2(8));
        var line = On(mid, new Vector2(Wrap(_now.TurretYaw - camYaw), _now.TurretPitch - camPitch), per, size); const float G = 6, L = 9;
        ui.Line2(line + new Vector2(G, 0), line + new Vector2(G + L, 0), ThatchBone, 2); ui.Line2(line - new Vector2(G, 0), line - new Vector2(G + L, 0), ThatchBone, 2);
        ui.Line2(line + new Vector2(0, G), line + new Vector2(0, G + L), ThatchBone, 2); ui.Line2(line - new Vector2(0, G), line - new Vector2(0, G + L), ThatchBone, 2);
        if (_hit > 0) ui.Ring(line, 13, ThatchBone with { W = Math.Clamp(_hit * 6, 0, 1) }, 2);
        var look = On(mid, new Vector2(Wrap(_yaw - camYaw), Math.Max(_pitch, _now.Least) - camPitch), per, size); if (Vector2.DistanceSquared(look, line) > 9) ui.Ring(look, 7, _now.OnBearing ? ThatchBone : ThatchDim, 2);
        var at = new Vector2(24, size.Y - 132); ui.Box(at, new Vector2(250, 112), ThatchBack, 4);
        var kmh = (int)MathF.Round(_now.Speed * 3.6f); if (kmh != _thatchSpeed) { _thatchSpeed = kmh; _thatchSpeedWords = string.Create(CultureInfo.InvariantCulture, $"{kmh} km/h"); }
        var deg = (int)MathF.Round(_now.TurretPitch * 180 / MathF.PI); if (deg != _thatchDeg) { _thatchDeg = deg; _thatchDegWords = string.Create(CultureInfo.InvariantCulture, $"hood {deg} deg"); }
        if (_now.Shells != _thatchRounds) { _thatchRounds = _now.Shells; _thatchRoundsWords = string.Create(CultureInfo.InvariantCulture, $"{_now.Shells} rounds"); }
        var fuze = (int)MathF.Round(_now.Fuze / 10) * 10; if (fuze != _thatchFuze) { _thatchFuze = fuze; _thatchFuzeWords = string.Create(CultureInfo.InvariantCulture, $"bursts at {fuze} m"); }
        ui.TextAt(at + new Vector2(12, 8), _thatchSpeedWords, ThatchBone, 20); ui.TextAt(at + new Vector2(130, 12), _thatchDegWords, ThatchDim, 14);
        ui.TextAt(at + new Vector2(12, 40), _thatchRoundsWords, _now.Shells == 0 ? ThatchRed : ThatchBone, 18); ui.TextAt(at + new Vector2(130, 40), _now.Word, _now.Word is "Ready" or "Firing at flyers" ? ThatchBone : ThatchRed, 14);
        ui.TextAt(at + new Vector2(12, 68), _thatchFuzeWords, ThatchDim with { W = 0.95f }, 14);
        ui.TextAt(new Vector2(24, size.Y - 160), ThatchHint, ThatchDim, 13);
    }
}
