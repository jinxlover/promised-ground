using System.Globalization;
using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// Build 4, item 1: the plain stand-in HUD while driving a body by hand (L-direct-control.md 3.5). Infantry: a crosshair whose gap is the true spread, rounds / magazines, a reload bar,
/// the stance word, a health bar, the squad's men as boxes (the driven one lit; v0.1.1: no numbers, 1-9 no longer switch men), a one-line key hint (v0.1.1: the keys the player set), a hit mark and (Build 5) a kill mark with its sound; the crosshair hides
/// while aiming down the sights in first person (the rifle's own sights aim: Crowd/HeldView.cs draws the arms and rifle; the old box rifle is gone, Build 5 item 5). Vehicles: speed,
/// a hull-and-turret arrow, a reload bar, ammunition; the scope is a black frame with a centre mark. Words are made only when a shown number changes.
/// </summary>
public sealed partial class DirectHud
{
    private static readonly Vector4 Bone = Ui.Bone, Dim = new(0.78f, 0.735f, 0.64f, 0.45f), Back = new(0.05f, 0.05f, 0.05f, 0.55f), Orange = Ui.Glow, Red = new(0.95f, 0.18f, 0.12f, 1),
        Black = new(0, 0, 0, 1), Hit = new(1, 1, 1, 0.95f), Kill = new(0.95f, 0.22f, 0.12f, 1);
    /// <summary>v0.3.10 (comments-bubble): told where everything here stands, so that no label and no man's words lie over it. DirectPart gives it before each drawing.</summary>
    public Labels? Labels { get; set; }
    /// <summary>The block at the bottom left: its dark back, its place kept.</summary>
    private void Block(IUi ui, Vector2 at, Vector2 size) { ui.Box(at, size, Back, 4); Labels?.Keep(at, size); }

    /// <summary>Build 5 (fp W1): kills by the driven man's rounds so far; Play/PlaySound.cs sounds the kill mark once for each new one.</summary>
    public static long Kills { get; set; }
    /// <summary>v0.1.1 (item 10): the key hints, made again only when the player's keys change (<see cref="Keys"/>).</summary>
    private string _manHint = "", _gunTankHint = "", _oxHint = "", _tankHint = "", _sowerAimHint = "", _sowerChaseHint = "", _driveHint = "", /* v0.3.2 (v032-guns, G06) */ _pitHint = "", _pitBackHint = "", _slitHint = "", _lipHint = "";
    private readonly string?[] _keys = new string?[KeyMap.Direct.Length + 2];
    private static readonly string[] LegWords = ["Legs up", "Legs going down", "Legs down", "Legs coming up"];

    /// <summary>v0.1.1 (item 10): the hints name direct control's keys as the player set them (KeyMap.Direct, and the "direct" key). Once a frame; words are made only after a change.</summary>
    public void Keys(KeyMap map)
    {
        var changed = false; for (var k = 0; k < KeyMap.Direct.Length; k++) { var key = map[KeyMap.Direct[k].Deed]; if (!ReferenceEquals(key, _keys[k])) { _keys[k] = key; changed = true; } }
        var view = map["direct"]; if (!ReferenceEquals(view, _keys[^1])) { _keys[^1] = view; changed = true; } var kit = map["inventory"]; if (!ReferenceEquals(kit, _keys[^2])) { _keys[^2] = kit; changed = true; } if (!changed) return; // v0.1.2 (sergeant W5): the kit key (KitPanel.cs)
        string K(string deed) => KeyMap.Shown(map[deed]);
        var (f, b, l, r) = (K("direct.forward"), K("direct.back"), K("direct.left"), K("direct.right")); var t = KeyMap.Shown(view); var legs = K("direct.vault");
        var move = f.Length == 1 && b.Length == 1 && l.Length == 1 && r.Length == 1 ? f + l + b + r : $"{f} {l} {b} {r}";
        _manHint = $"{move} move  {K("direct.sprint")} sprint  {K("direct.crouch")} crouch  {K("direct.prone")} prone  {K("direct.reload")} reload  {K("direct.grenade")} grenade  {legs} vault  {K("direct.tube")} launcher  {K("inventory")} kit  Middle: squad there  {t} view  Esc leave";
        _gunTankHint = $"{move} drive  left fire  {t} back to command  Esc leave";
        _oxHint = $"{move} drive  mouse turns the turret  left fire  right scope  {K("direct.tube")} shell kind  {t} view  Esc leave"; // v0.3.2 (v032-guns, G21): Q or the wheel
        _pitHint = $"the gun follows the cursor  left fire  {K("direct.tube")} plain / smoke  right-drag the view  {t} gun view  Esc leave"; _pitBackHint = $"left fire  {K("direct.tube")} plain / smoke  {t} back to command  Esc leave";
        _slitHint = $"mouse aims  hold left: fire  right: sight  {K("direct.reload")} reload  {t} back to command  Esc leave"; _lipHint = $"mouse aims  hold left: fire  right: sight  {K("direct.reload")} reload  {move} or {legs}: lift the gun  {t} view  Esc leave";
        _tankHint = $"{move} drive  the gun follows the cursor  left fire  right-drag the view  {t} chase view  Esc leave";
        _sowerAimHint = $"Hold left: ripple  {legs}: legs down / up  {move} drive with the legs up  the rack follows the cursor  right-drag the view  {t} chase view  Esc leave";
        _sowerChaseHint = $"Hold left: ripple at the crosshair  {legs}: legs  {move} drive with the legs up  mouse looks  {t} back to command  Esc leave";
        _driveHint = $"{move} drive  mouse looks  {t} view  Esc leave";
    }
    private int _rk = -1; private string _rocketWords = "";
    private int _r = -1, _m = -1, _speed = -1, _shells = -1, _elevation = int.MinValue; private string _rounds = "", _speedWords = "", _shellWords = "", _elevationWords = "";

    /// <summary>Pixels (points) a radian at the middle of the picture, for a lens of this field of view.</summary>
    public static float PerRadian(float height, float fovDeg) => height / 2 / MathF.Tan(Math.Clamp(fovDeg, 1, 170) * MathF.PI / 360);

    /// <summary>The crosshair's gap in points for a spread in radians, never shut and never off the screen.</summary>
    public static float Gap(float spread, float height, float fovDeg) => Math.Clamp((float.IsFinite(spread) ? spread : 0) * PerRadian(height, fovDeg), 3, height / 3);

    /// <summary>A man driven by hand. <paramref name="men"/>: his squad's men in slot order (health 0..1; NaN: none in that box), <paramref name="lit"/> the driven one's box.
    /// v0.1.6 (fp, review of round 14): <paramref name="eyepiece"/>, 0..1: how far the marksman's eye is at his scope's eyepiece; its round window has a radius of <paramref name="eyepieceSize"/> times the
    /// screen's height (steer.json held.eyepiece), and its black edge closes in as the eye comes.</summary>
    public void Man(IUi ui, in SteerNow now, float fovDeg, bool first, bool sights, float health, ReadOnlySpan<float> men, int lit, float hit, float kill = 0, float eyepiece = 0, float eyepieceSize = 0.44f)
    {
        var size = ui.Size; var mid = size / 2; if (first && eyepiece > 0) Eyepiece(ui, size, eyepiece, eyepieceSize);
        if (first && sights) { Labels?.Sight(mid); Marks(ui, mid, hit, kill); } else Cross(ui, mid, Gap(now.Spread, size.Y, fovDeg), hit, kill); // down the sights the rifle's own sights aim
        // Bottom left: rounds / magazines, the reload bar, the stance, health.
        var at = new Vector2(24, size.Y - 112); Block(ui, at, new Vector2(250, 92));
        if (now.Tube) { if (now.Rounds != _rk) { _rk = now.Rounds; _rocketWords = string.Create(CultureInfo.InvariantCulture, $"Rockets {_rk}"); } } // v0.1.8 (ui, item 18): the tube's rockets, not "3 / 0"
        else if (now.Rounds != _r || now.Magazines != _m) { (_r, _m) = (now.Rounds, now.Magazines); _rounds = string.Create(CultureInfo.InvariantCulture, $"{_r} / {_m}"); }
        ui.TextAt(at + new Vector2(12, 8), now.Tube ? _rocketWords : _rounds, now.Rounds == 0 ? Red : Bone, 22); ui.TextAt(at + new Vector2(now.Tube ? 140 : 120, 12), now.Word, Bone, 15);
        if (now.Reload > 0) { ui.Box(at + new Vector2(12, 42), new Vector2(226, 8), Dim); ui.Box(at + new Vector2(12, 42), new Vector2(226 * Math.Clamp(now.Reload, 0, 1), 8), Orange); ui.TextAt(at + new Vector2(12, 52), "Reloading", Bone, 13); }
        ui.Box(at + new Vector2(12, 72), new Vector2(226, 8), Dim); ui.Box(at + new Vector2(12, 72), new Vector2(226 * Math.Clamp(health, 0, 1), 8), health < 0.35f ? Red : Bone);
        // His squad: a box each (health), the driven one lit. v0.1.1 (item 10): no numbers.
        var x = 290f; for (var k = 0; k < men.Length && k < 9; k++)
        {
            if (float.IsNaN(men[k])) continue; var box = new Vector2(x + k * 34, size.Y - BoxesEnd - 42);
            ui.Box(box, new Vector2(30, 42), k == lit ? Orange with { W = 0.85f } : Back, 3); Labels?.Keep(box, new Vector2(30, 42)); ui.Box(box + new Vector2(3, 34), new Vector2(24 * Math.Clamp(men[k], 0, 1), 5), men[k] < 0.35f ? Red : Bone);
        }
        Hint(ui, size, _manHint);
    }

    /// <summary>A vehicle driven by hand in its chase camera (v0.1.1: the howitzer tank's, <paramref name="tank"/>): speed, hull and turret, ammunition, reload; the scope when <paramref name="scope"/>.</summary>
    public void Vehicle(IUi ui, in SteerNow now, float fovDeg, bool scope, float hit, float cameraYaw, bool tank)
    {
        var size = ui.Size; var mid = size / 2;
        if (scope) Scope(ui, size); Cross(ui, mid, scope ? 4 : Gap(now.Spread, size.Y, fovDeg), hit);
        var at = new Vector2(24, size.Y - 132); Block(ui, at, new Vector2(250, 112));
        var kmh = (int)MathF.Round(now.Speed * 3.6f); if (kmh != _speed) { _speed = kmh; _speedWords = string.Create(CultureInfo.InvariantCulture, $"{kmh} km/h"); }
        ui.TextAt(at + new Vector2(12, 8), _speedWords, Bone, 20);
        if (now.Rounds != _r || now.Magazines != _m) { (_r, _m) = (now.Rounds, now.Magazines); _rounds = string.Create(CultureInfo.InvariantCulture, $"{_r} / {_m}"); }
        ui.TextAt(at + new Vector2(12, 40), tank ? Shells(now.Shells) : _rounds, now.Rounds == 0 && !tank ? Red : Bone, 18); ui.TextAt(at + new Vector2(130, 40), now.Word, Bone, 14);
        if (now.Reload > 0) { ui.Box(at + new Vector2(12, 74), new Vector2(150, 8), Dim); ui.Box(at + new Vector2(12, 74), new Vector2(150 * Math.Clamp(now.Reload, 0, 1), 8), Orange); }
        Arrow(ui, at + new Vector2(205, 62), now.HullYaw - cameraYaw, now.TurretYaw - cameraYaw);
        Hint(ui, size, _gunTankHint);
    }

    /// <summary>The Ox driven by hand: speed, hull and turret, shells, loading, the gun's elevation and the word; the crosshair on the gun's line (<paramref name="gun"/>: radians off the
    /// camera's look, yaw growing to the left, pitch up) and a ring where the look wants the turret (<paramref name="want"/>); the scope when <paramref name="scope"/>.</summary>
    public void Ox(IUi ui, in SteerNow now, float fovDeg, bool scope, float hit, float cameraYaw, Vector2 gun, Vector2 want)
    {
        var size = ui.Size; var mid = size / 2; var per = PerRadian(size.Y, fovDeg); static Vector2 On(Vector2 mid, Vector2 off, float per, Vector2 size) => Vector2.Clamp(mid + new Vector2(-off.X, -off.Y) * per, new Vector2(8), size - new Vector2(8));
        if (scope) Scope(ui, size); var line = On(mid, gun, per, size); Cross(ui, line, scope ? 4 : 6, hit);
        var aim = On(mid, want, per, size); if (Vector2.DistanceSquared(aim, line) > 9) ui.Ring(aim, 7, now.OnBearing ? Bone : Dim, 2);
        var at = new Vector2(24, size.Y - 132); Block(ui, at, new Vector2(250, 112));
        var kmh = (int)MathF.Round(now.Speed * 3.6f); if (kmh != _speed) { _speed = kmh; _speedWords = string.Create(CultureInfo.InvariantCulture, $"{kmh} km/h"); }
        ui.TextAt(at + new Vector2(12, 8), _speedWords, Bone, 20); ui.TextAt(at + new Vector2(130, 12), Elevation(now.TurretPitch), Dim, 14);
        ui.TextAt(at + new Vector2(12, 40), Shells(now.Shells), now.Shells == 0 ? Red : Bone, 18); ui.TextAt(at + new Vector2(130, 40), now.Word, now.Word == "Ready" ? Bone : Red, 14);
        if (now.Loaded is >= 1 and <= 3) { var icon = ShellIcons[now.Loaded]; var x = ui is Ui u && u.Icon(icon, at + new Vector2(12, 60), 13) ? 29 : 12; ui.TextAt(at + new Vector2(x, 60), ShellKinds[now.Loaded], Dim with { W = 0.95f }, 13); } // v0.3.2 (v032-guns, G21): the kind in the breech
        if (now.Reload > 0) { ui.Box(at + new Vector2(12, 74), new Vector2(150, 8), Dim); ui.Box(at + new Vector2(12, 74), new Vector2(150 * Math.Clamp(now.Reload, 0, 1), 8), Orange); ui.TextAt(at + new Vector2(12, 86), "Loading", Bone, 13); }
        Arrow(ui, at + new Vector2(205, 62), now.HullYaw - cameraYaw, now.TurretYaw - cameraYaw);
        Hint(ui, size, _oxHint);
    }

    private string Elevation(float pitch)
    {
        var d = (int)MathF.Round(pitch * 180 / MathF.PI); if (d != _elevation) { _elevation = d; _elevationWords = string.Create(CultureInfo.InvariantCulture, $"gun {d:+0;-0;0} deg"); } return _elevationWords;
    }

    private static readonly string[] ShellKinds = ["Crew's choice", "Piercing", "Blast", "Smoke"], ShellIcons = ["order.fire", "order.shell_pierce", "order.shell_blast", "order.shell_smoke"];

    /// <summary>v0.3.2 (v032-guns, G06): a gun pit by hand: its word (Ready, Turning, Laying, Loading, No shells, Too near, Too far), shells at the gun, plain or smoke, the reload; its marks are
    /// on the ground (<see cref="DirectAim"/>) in the aim view. <paramref name="back"/>: the view low behind the gun (a crosshair along the barrel).</summary>
    public void Pit(IUi ui, in SteerNow now, bool back, float hit)
    {
        var size = ui.Size; if (back) Cross(ui, size / 2, 6, hit); var at = new Vector2(24, size.Y - 112); Block(ui, at, new Vector2(250, 92));
        ui.TextAt(at + new Vector2(12, 8), now.Word.Length == 0 ? "Ready" : now.Word, DirectAim.Ready(now) ? Bone : now.Word == "Laying" ? Orange : Red, 20); ui.TextAt(at + new Vector2(12, 40), Shells(now.Shells), now.Shells == 0 ? Red : Bone, 16);
        ui.TextAt(at + new Vector2(130, 42), now.Smoke ? "Smoke" : "Plain", now.Smoke ? Bone : Dim with { W = 0.9f }, 14);
        if (now.Reload > 0) { ui.Box(at + new Vector2(12, 70), new Vector2(226, 7), Dim); ui.Box(at + new Vector2(12, 70), new Vector2(226 * Math.Clamp(now.Reload, 0, 1), 7), Orange); }
        Hint(ui, size, back ? _pitBackHint : _pitHint);
    }

    /// <summary>v0.3.2 (v032-guns, G06): the machine gunner's sight at a nest: a ring whose size is the true spread and a post up to its middle (the gun rests on the slit or the lip), the hit and
    /// kill marks; bottom left his rounds and magazines, the reload bar, the word (Through the slit, On the lip, Reloading) and his health. <paramref name="slit"/>: a bunker's.</summary>
    public void Nest(IUi ui, in SteerNow now, float fovDeg, bool sight, float health, float hit, float kill, bool slit)
    {
        var size = ui.Size; var mid = size / 2; var gap = Gap(now.Spread, size.Y, fovDeg) * (sight ? 0.6f : 1); var r = MathF.Max(8, gap);
        ScreenRing(ui, mid, r, Bone with { W = 0.85f }, 2); ui.Line2(mid + new Vector2(0, r + 26), mid + new Vector2(0, 4), Bone with { W = 0.85f }, 2.5f); ui.Line2(mid - new Vector2(r + 10, 0), mid - new Vector2(r + 2, 0), Bone with { W = 0.7f }, 2); ui.Line2(mid + new Vector2(r + 2, 0), mid + new Vector2(r + 10, 0), Bone with { W = 0.7f }, 2);
        Labels?.Sight(mid); Marks(ui, mid, hit, kill);
        var at = new Vector2(24, size.Y - 112); Block(ui, at, new Vector2(250, 92));
        if (now.Rounds != _r || now.Magazines != _m) { (_r, _m) = (now.Rounds, now.Magazines); _rounds = string.Create(CultureInfo.InvariantCulture, $"{_r} / {_m}"); }
        ui.TextAt(at + new Vector2(12, 8), _rounds, now.Rounds == 0 ? Red : Bone, 22); ui.TextAt(at + new Vector2(120, 12), now.Word, Bone, 15);
        if (now.Reload > 0) { ui.Box(at + new Vector2(12, 42), new Vector2(226, 8), Dim); ui.Box(at + new Vector2(12, 42), new Vector2(226 * Math.Clamp(now.Reload, 0, 1), 8), Orange); }
        ui.Box(at + new Vector2(12, 72), new Vector2(226, 8), Dim); ui.Box(at + new Vector2(12, 72), new Vector2(226 * Math.Clamp(health, 0, 1), 8), health < 0.35f ? Red : Bone);
        Hint(ui, size, slit ? _slitHint : _lipHint);
    }

    /// <summary>A circle on the screen (points), in 32 strokes.</summary>
    private static void ScreenRing(IUi ui, Vector2 mid, float r, Vector4 colour, float width)
    {
        for (var k = 0; k < 32; k++) { float a = k * MathF.Tau / 32, b = (k + 1) * MathF.Tau / 32; ui.Line2(mid + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r, mid + new Vector2(MathF.Cos(b), MathF.Sin(b)) * r, colour, width); }
    }

    /// <summary>The howitzer tank's aim view: its marks are on the ground (<see cref="DirectAim"/>); here the hint and its word at the top.</summary>
    public void GunTank(IUi ui, in SteerNow now)
    {
        var size = ui.Size; var at = new Vector2(24, size.Y - 92); Block(ui, at, new Vector2(250, 72));
        ui.TextAt(at + new Vector2(12, 8), now.Word.Length == 0 ? "Ready" : now.Word, DirectAim.Ready(now) ? Bone : Red, 20); ui.TextAt(at + new Vector2(12, 40), Shells(now.Shells), Bone, 16);
        Hint(ui, size, _tankHint);
    }

    /// <summary>Build 5 (item 20): the Sower driven by hand. Bottom left: 16 rocket marks (lit while in the rack, dark once gone), the reload bar (filling as rockets come aboard at a
    /// supply or repair depot), the legs, the word, the speed. In the chase view also a crosshair (where the ripple goes). <paramref name="most"/>: rockets in a full rack.</summary>
    public void Sower(IUi ui, in SteerNow now, int most, bool chase, float hit)
    {
        var size = ui.Size; if (chase) Cross(ui, size / 2, 6, hit);
        var at = new Vector2(24, size.Y - 150); Block(ui, at, new Vector2(270, 130));
        ui.TextAt(at + new Vector2(12, 8), now.Word.Length == 0 ? "Ready" : now.Word, now.Word is "" or "Ready" or "Reloading" ? Bone : Red, 17);
        most = Math.Clamp(most, 1, 32); var each = MathF.Min(14, 246f / most);
        for (var k = 0; k < most; k++) { var lit = k < now.Rockets; var box = at + new Vector2(12 + k * each, 36); ui.Box(box, new Vector2(each - 3, 22), lit ? Orange with { W = 0.95f } : Dim with { W = 0.25f }, 2); }
        if (now.Reload > 0 && now.Rockets < most) { ui.Box(at + new Vector2(12, 66), new Vector2(246, 7), Dim); ui.Box(at + new Vector2(12, 66), new Vector2(246 * Math.Clamp(now.Reload, 0, 1), 7), Orange); ui.TextAt(at + new Vector2(12, 75), "Reloading", Bone, 13); }
        ui.TextAt(at + new Vector2(12, 96), LegWords[Math.Min(now.Legs, (byte)3)], now.Legs == 2 ? Bone : Dim with { W = 0.9f }, 15);
        var kmh = (int)MathF.Round(now.Speed * 3.6f); if (kmh != _speed) { _speed = kmh; _speedWords = string.Create(CultureInfo.InvariantCulture, $"{kmh} km/h"); } ui.TextAt(at + new Vector2(170, 96), _speedWords, Dim with { W = 0.9f }, 15);
        Hint(ui, size, chase ? _sowerChaseHint : _sowerAimHint);
    }

    /// <summary>v0.1.1 (item 10): a vehicle with nothing to fire, driven by hand (the cargo truck, the Construction Vehicle): speed, the word, the hull (up is where the camera looks).</summary>
    public void Drive(IUi ui, in SteerNow now, float cameraYaw)
    {
        var size = ui.Size; var at = new Vector2(24, size.Y - 112); Block(ui, at, new Vector2(250, 92));
        var kmh = (int)MathF.Round(now.Speed * 3.6f); if (kmh != _speed) { _speed = kmh; _speedWords = string.Create(CultureInfo.InvariantCulture, $"{kmh} km/h"); }
        ui.TextAt(at + new Vector2(12, 8), _speedWords, Bone, 20); if (now.Word.Length > 0) ui.TextAt(at + new Vector2(12, 44), now.Word, Dim, 13);
        Arrow(ui, at + new Vector2(205, 46), now.HullYaw - cameraYaw, now.HullYaw - cameraYaw);
        Hint(ui, size, _driveHint);
    }

    /// <summary>A short line in the middle of the screen (why the hand stopped, who was taken), fading.</summary>
    public static void Said(IUi ui, string words, float share, Labels? labels = null) { if (words.Length == 0 || share <= 0) return; var at = new Vector2(ui.Size.X / 2, ui.Size.Y * 0.3f); labels?.KeepWords(ui, at, words, 18, middle: true); ui.TextAt(at, words, Bone with { W = Math.Clamp(share, 0, 1) }, 18, middle: true); }

    private string Shells(int n) { if (n != _shells) { _shells = n; _shellWords = string.Create(CultureInfo.InvariantCulture, $"{n} shells"); } return _shellWords; }

    /// <summary>The key hint, on the bottom row under the squad's boxes (v0.1.5: it ran through them).</summary>
    /// v0.1.8 (ui, item 21): on a dark strip as wide as its words, in bright letters, so it reads on any ground.
    private void Hint(IUi ui, Vector2 size, string words)
    {
        if (words.Length == 0) return; var wide = ui is Ui u ? u.Measure(words, HintSize) : words.Length * HintSize * 0.5f; var tall = HintSize + 6;
        ui.Box(new Vector2(size.X / 2 - wide / 2 - 8, size.Y - HintDown - tall / 2), new Vector2(wide + 16, tall), HintBack, 3); Labels?.Keep(new Vector2(size.X / 2 - wide / 2 - 8, size.Y - HintDown - tall / 2), new Vector2(wide + 16, tall)); ui.TextAt(new Vector2(size.X / 2, size.Y - HintDown), words, Bone, HintSize, middle: true);
    }
    private static readonly Vector4 HintBack = new(0.03f, 0.03f, 0.03f, 0.72f);
    /// <summary>The hint's middle, up from the bottom, and its size; the squad's boxes end <see cref="BoxesEnd"/> up.</summary>
    public const float HintDown = 11, HintSize = 13, BoxesEnd = 24;
    /// <summary>How far up from the bottom the hint's glyphs start (the same lift <see cref="Ui.TextAt"/> gives a middle line).</summary>
    public static float HintTop => HintDown + Ui.MiddleLift(HintSize);

    private void Cross(IUi ui, Vector2 mid, float gap, float hit, float kill = 0)
    {
        Labels?.Sight(mid); const float L = 9; ui.Line2(mid + new Vector2(gap, 0), mid + new Vector2(gap + L, 0), Bone, 2); ui.Line2(mid - new Vector2(gap, 0), mid - new Vector2(gap + L, 0), Bone, 2);
        ui.Line2(mid + new Vector2(0, gap), mid + new Vector2(0, gap + L), Bone, 2); ui.Line2(mid - new Vector2(0, gap), mid - new Vector2(0, gap + L), Bone, 2); ui.Box(mid - Vector2.One, new Vector2(2, 2), Bone);
        Marks(ui, mid, hit, kill);
    }

    /// <summary>A hit: four short white strokes on the slant round the middle. A kill (Build 5): longer, thicker red ones that grow out and fade.</summary>
    private static void Marks(IUi ui, Vector2 mid, float hit, float kill)
    {
        if (kill > 0)
        {
            var k = Math.Clamp(kill * 2, 0, 1); var c = Kill with { W = k }; float h = 7 + (1 - k) * 4, f = h + 11;
            ui.Line2(mid + new Vector2(h, h), mid + new Vector2(f, f), c, 3); ui.Line2(mid + new Vector2(-h, h), mid + new Vector2(-f, f), c, 3); ui.Line2(mid + new Vector2(h, -h), mid + new Vector2(f, -f), c, 3); ui.Line2(mid + new Vector2(-h, -h), mid + new Vector2(-f, -f), c, 3);
            return;
        }
        if (hit <= 0) return; var a = Hit with { W = Math.Clamp(hit * 6, 0, 1) }; const float H = 6, F = 13; // a hit: four short strokes on the slant
        ui.Line2(mid + new Vector2(H, H), mid + new Vector2(F, F), a, 2); ui.Line2(mid + new Vector2(-H, H), mid + new Vector2(-F, F), a, 2); ui.Line2(mid + new Vector2(H, -H), mid + new Vector2(F, -F), a, 2); ui.Line2(mid + new Vector2(-H, -H), mid + new Vector2(-F, -F), a, 2);
    }

    /// <summary>v0.3.10 (comments-bubble): no man's words on the black round a scope's window (its top left, its side).</summary>
    private void Window(Vector2 size, Vector2 a, float side)
    {
        if (Labels is not { } l) return; l.Hush(Vector2.Zero, new Vector2(size.X, a.Y)); l.Hush(new Vector2(0, a.Y + side), new Vector2(size.X, size.Y - a.Y - side)); l.Hush(new Vector2(0, a.Y), new Vector2(a.X, side)); l.Hush(new Vector2(a.X + side, a.Y), new Vector2(size.X - a.X - side, side));
    }

    /// <summary>The scope: black all round a square window, with a centre mark.</summary>
    private void Scope(IUi ui, Vector2 size)
    {
        var side = size.Y * 0.8f; var a = (size - new Vector2(side)) / 2; Window(size, a, side);
        ui.Box(Vector2.Zero, new Vector2(size.X, a.Y), Black); ui.Box(new Vector2(0, a.Y + side), new Vector2(size.X, size.Y - a.Y - side), Black);
        ui.Box(new Vector2(0, a.Y), new Vector2(a.X, side), Black); ui.Box(new Vector2(a.X + side, a.Y), new Vector2(size.X - a.X - side, side), Black);
        var mid = size / 2; ui.Line2(mid - new Vector2(side / 2, 0), mid - new Vector2(16, 0), Black, 2); ui.Line2(mid + new Vector2(16, 0), mid + new Vector2(side / 2, 0), Black, 2); ui.Line2(mid + new Vector2(0, 16), mid + new Vector2(0, side / 2), Black, 2);
    }

    /// <summary>v0.1.6 (fp, review of round 14): a scope's eyepiece seen with the eye at it: black outside a round window (<paramref name="radius"/> of the screen's height), a fine
    /// cross that stops short of the middle. <paramref name="share"/>: how far the eye has come to it (the edge darkens in from half way).</summary>
    private void Eyepiece(IUi ui, Vector2 size, float share, float radius)
    {
        var t = Math.Clamp((share - 0.5f) / 0.4f, 0, 1); t = t * t * (3 - 2 * t); if (t <= 0) return; var dark = Black with { W = t };
        var r = size.Y * Math.Clamp(radius, 0.1f, 0.5f); var mid = size / 2; var a = mid - new Vector2(r); Window(size, a, 2 * r);
        ui.Box(Vector2.Zero, new Vector2(size.X, a.Y), dark); ui.Box(new Vector2(0, a.Y + 2 * r), new Vector2(size.X, size.Y - a.Y - 2 * r), dark);
        ui.Box(new Vector2(0, a.Y), new Vector2(a.X, 2 * r), dark); ui.Box(new Vector2(a.X + 2 * r, a.Y), new Vector2(size.X - a.X - 2 * r, 2 * r), dark);
        // Between the round window and its square: a ring of strokes from r out past the corners (r times 1.42), each overlapping the next so no slivers show at the joins.
        const int N = 72; var step = MathF.Tau / N; var rc = r * 1.23f; var w = r * 0.48f;
        for (var k = 0; k < N; k++) { float a0 = k * step - step * 0.35f, a1 = (k + 1) * step + step * 0.35f; ui.Line2(mid + rc * new Vector2(MathF.Cos(a0), MathF.Sin(a0)), mid + rc * new Vector2(MathF.Cos(a1), MathF.Sin(a1)), dark, w); }
        var fine = Black with { W = 0.85f * t }; const float Gap = 14;
        ui.Line2(mid - new Vector2(r, 0), mid - new Vector2(Gap, 0), fine, 1.5f); ui.Line2(mid + new Vector2(Gap, 0), mid + new Vector2(r, 0), fine, 1.5f);
        ui.Line2(mid + new Vector2(0, Gap), mid + new Vector2(0, r), fine, 1.5f); ui.Line2(mid - new Vector2(0, r), mid - new Vector2(0, Gap), fine, 1.5f); ui.Box(mid - Vector2.One, new Vector2(2, 2), fine);
    }

    /// <summary>The hull (long box line) and the turret (short line) as seen from the camera: up is where the camera looks.</summary>
    private static void Arrow(IUi ui, Vector2 at, float hull, float turret)
    {
        static Vector2 Dir(float a) => new(-MathF.Sin(a), -MathF.Cos(a)); // a yaw left of the camera's points left on the panel (yaw grows to the left)
        var h = Dir(hull); var side = new Vector2(-h.Y, h.X); ui.Line2(at - h * 18 - side * 9, at + h * 18 - side * 9, Bone, 2); ui.Line2(at - h * 18 + side * 9, at + h * 18 + side * 9, Bone, 2);
        ui.Line2(at + h * 18 - side * 9, at + h * 18 + side * 9, Bone, 2); ui.Line2(at - h * 18 - side * 9, at - h * 18 + side * 9, Bone, 2); ui.Line2(at, at + Dir(turret) * 24, Orange, 3);
    }
}
