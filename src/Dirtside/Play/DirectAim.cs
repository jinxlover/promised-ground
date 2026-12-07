using System.Globalization;
using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// Build 4, item 2: the howitzer tank's aim view, the way the owner described Call to Arms (L-direct-control.md 3.4). The picture stays top-down; the cursor on the ground is the
/// aim point and the turret follows it at its traverse rate (the rules turn it). Drawn on the ground: two range rings round the tank (least and reach), the landing circle of the
/// shell's spread at the point it would land (held to the reach ring), a thin line where the barrel points now, and a display arc from the muzzle to the landing point whose
/// highest point is g t^2 / 8 above the straight line (g = 8.83, t = the rules' flight time), so the picture matches the rules. By the cursor: distance, seconds of flight and
/// shells aboard, red when it can't fire, with the word Settling / Ready / Turning / Loading. Plain stand-in marks; numbers come from <see cref="SteerNow"/>.
/// </summary>
public static class DirectAim
{
    /// <summary>Metres the muzzle stands above the ground (for the display arc only).</summary>
    public const float Muzzle = 2.4f;
    private const int ArcSteps = 28;
    private static readonly Vector4 Ring = new(0.92f, 0.86f, 0.72f, 0.55f), Far = new(0.55f, 0.52f, 0.48f, 0.35f), Land = new(0.95f, 0.55f, 0.15f, 0.9f), Barrel = new(1, 1, 1, 0.8f),
        Red = new(0.95f, 0.18f, 0.12f, 1), Fine = new(0.92f, 0.86f, 0.72f, 1), Arc = new(1, 0.85f, 0.55f, 0.7f);

    /// <summary>The display arc's height over the straight line from muzzle to landing point at its middle: g t^2 / 8.</summary>
    public static float Apex(float flight, float g = Planet.Gravity) => float.IsFinite(flight) && flight > 0 ? g * flight * flight / 8 : 0;

    /// <summary>Height above the ground of the display arc at share <paramref name="s"/> (0 muzzle .. 1 landing): the straight line from the muzzle down, plus a parabola whose top is <see cref="Apex"/>.</summary>
    public static float Lift(float s, float flight, float g = Planet.Gravity) { s = Math.Clamp(s, 0, 1); return Muzzle * (1 - s) + 4 * Apex(flight, g) * s * (1 - s); }

    /// <summary>Whether the howitzer tank can fire now: on the bearing, settled, loaded, with shells, and the aim between least and reach. The rules decide; this only reads their word.</summary>
    public static bool Ready(in SteerNow now) => now.Body >= 0 && now.Word is "" or "Ready" && now.Shells > 0;

    /// <summary>The aim point the hands send: the cursor's ground point, or the last one while the cursor is over the sky or a panel.</summary>
    public static Vector2 AimAt(Vector2? cursor, Vector2 last) => cursor is { } c && float.IsFinite(c.X + c.Y) ? c : last;

    /// <summary>The ground marks and the words by the cursor. <paramref name="tank"/>: the hull's map point. <paramref name="cursor"/>: the cursor's ground point, if any.</summary>
    public static void Draw(IUi ui, in SteerNow now, Vector2 tank, Vector2? cursor, Vector2 mouse, Words words)
    {
        if (now.Body < 0) return;
        if (now.Least > 0) ui.Ring(tank, now.Least, Far, 2);
        if (now.Reach > 0) ui.Ring(tank, now.Reach, Ring, 3);
        // Where the barrel points now: a thin line from the tank along the turret, as far as the shell would go.
        var land = new Vector2(now.LandX, now.LandZ); var far = float.IsFinite(land.X + land.Y) && land != default ? Vector2.Distance(tank, land) : now.Reach;
        var along = new Vector2(MathF.Sin(now.TurretYaw), MathF.Cos(now.TurretYaw)); ui.Line(tank, tank + along * MathF.Max(20, MathF.Min(far, now.Reach > 0 ? now.Reach : far)), Barrel, 1.5f);
        if (land != default && float.IsFinite(land.X + land.Y))
        {
            ui.Ring(land, MathF.Max(1.5f, now.Spread), Land, 2.5f); ui.Ring(land, 0.8f, Land, 2); // v0.1.2 (B8): Spread is the mark's edge (fire.sure of the drift at that range): every shell lands inside, the same circle the map shows
            if (ui is Ui u && u.Project is { } project) // the display arc, projected point by point
            {
                Vector2 was = default; var had = false;
                for (var k = 0; k <= ArcSteps; k++)
                {
                    var s = k / (float)ArcSteps; var at = Vector2.Lerp(tank, land, s);
                    if (!project(at, Lift(s, now.Flight), out var p)) { had = false; continue; } if (had) ui.Line2(was, p, Arc, 1.5f); was = p; had = true;
                }
            }
        }
        // By the cursor: distance, seconds of flight, shells; red when it can't.
        var d = cursor is { } c ? Vector2.Distance(tank, c) : far; var bad = !Ready(now) || cursor is { } cc && (Vector2.Distance(tank, cc) < now.Least || Vector2.Distance(tank, cc) > now.Reach);
        var colour = bad ? Red : Fine; ui.TextAt(mouse + new Vector2(18, 10), words.Line(d, now.Flight, now.Shells), colour, 15);
        ui.TextAt(mouse + new Vector2(18, 28), now.Word.Length == 0 ? "Ready" : now.Word, colour, 15); ui.TextAt(mouse + new Vector2(18, 46), words.Within(now.Spread), colour, 15);
    }

    /// <summary>Build 5 (item 20): the Sower's aim view. The rings for least and reach, the rack's line, the landing OVAL at the laid point (long along the flight: SpreadLong by
    /// SpreadWide, the rules' half-axes), red when <paramref name="oursNear"/> (ours inside it or within rocketTruck.dangerClose of it), the display arc, and by the cursor the distance,
    /// seconds of flight, rockets left and the word. <paramref name="behind"/>: one of ours stands in the back-blast behind the truck: red strokes mark the wedge (backCone, backHurt).</summary>
    public static void DrawSower(IUi ui, in SteerNow now, Vector2 truck, Vector2? cursor, Vector2 mouse, Words words, bool oursNear, bool behind, float backHurt, float backConeDeg)
    {
        if (now.Body < 0) return;
        if (now.Least > 0) ui.Ring(truck, now.Least, Far, 2);
        if (now.Reach > 0) ui.Ring(truck, now.Reach, Ring, 3);
        var land = new Vector2(now.LandX, now.LandZ); var ok = float.IsFinite(land.X + land.Y) && land != default; var far = ok ? Vector2.Distance(truck, land) : now.Reach;
        var along = new Vector2(MathF.Sin(now.TurretYaw), MathF.Cos(now.TurretYaw)); ui.Line(truck, truck + along * MathF.Max(20, far), Barrel, 1.5f);
        // The truck's own bearing: the rack turns only a little either side of it (it fires over the cab).
        var hull = new Vector2(MathF.Sin(now.HullYaw), MathF.Cos(now.HullYaw)); ui.Line(truck, truck + hull * 40, Fine with { W = 0.5f }, 1);
        if (ok)
        {
            var colour = oursNear ? Red : Land; Oval(ui, land, Vector2.Normalize(land - truck + new Vector2(1e-4f, 0)), MathF.Max(2, now.SpreadLong), MathF.Max(1.5f, now.SpreadWide), colour, oursNear ? 3.5f : 2.5f); ui.Ring(land, 0.8f, colour, 2);
            if (ui is Ui u && u.Project is { } project)
            {
                Vector2 was = default; var had = false;
                for (var k = 0; k <= ArcSteps; k++) { var s = k / (float)ArcSteps; var at = Vector2.Lerp(truck, land, s); if (!project(at, Lift(s, now.Flight), out var p)) { had = false; continue; } if (had) ui.Line2(was, p, Arc, 1.5f); was = p; had = true; }
            }
        }
        if (behind && backHurt > 0) // the back-blast wedge behind the truck, while one of ours stands in it
        {
            var back = -hull; var half = backConeDeg * 0.5f * MathF.PI / 180; static Vector2 Turn(Vector2 v, float a) => new(v.X * MathF.Cos(a) - v.Y * MathF.Sin(a), v.X * MathF.Sin(a) + v.Y * MathF.Cos(a));
            ui.Line(truck, truck + Turn(back, half) * backHurt, Red, 2.5f); ui.Line(truck, truck + Turn(back, -half) * backHurt, Red, 2.5f); ui.Line(truck + Turn(back, half) * backHurt, truck + Turn(back, -half) * backHurt, Red, 2);
        }
        var d = cursor is { } c ? Vector2.Distance(truck, c) : far; var bad = now.Word is not ("" or "Ready") || now.Rockets <= 0 || cursor is { } cc && (Vector2.Distance(truck, cc) < now.Least || Vector2.Distance(truck, cc) > now.Reach);
        var ink = bad ? Red : Fine; ui.TextAt(mouse + new Vector2(18, 10), words.Rockets(d, now.Flight, now.Rockets), ink, 15);
        ui.TextAt(mouse + new Vector2(18, 28), now.Word.Length == 0 ? "Ready" : now.Word, ink, 15); ui.TextAt(mouse + new Vector2(18, oursNear ? 64 : 46), words.Within(MathF.Max(now.SpreadLong, now.SpreadWide)), ink, 15); if (oursNear) ui.TextAt(mouse + new Vector2(18, 46), "Our own people are near where it falls", Red, 14);
    }

    /// <summary>An oval on the ground round <paramref name="mid"/>, its long half-axis <paramref name="along"/> metres along <paramref name="way"/> (a unit direction), the other across it.</summary>
    public static void Oval(IUi ui, Vector2 mid, Vector2 way, float along, float across, Vector4 colour, float width)
    {
        var side = new Vector2(-way.Y, way.X); const int N = 36; var was = mid + way * along;
        for (var k = 1; k <= N; k++) { var a = k * MathF.Tau / N; var p = mid + way * (MathF.Cos(a) * along) + side * (MathF.Sin(a) * across); ui.Line(was, p, colour, width); was = p; }
    }

    /// <summary>Whether a map point lies inside the oval (as <see cref="Oval"/> draws it), grown by <paramref name="grow"/> metres on every side.</summary>
    public static bool InOval(Vector2 p, Vector2 mid, Vector2 way, float along, float across, float grow)
    {
        var d = p - mid; float u = Vector2.Dot(d, way) / MathF.Max(0.1f, along + grow), v = (d.X * -way.Y + d.Y * way.X) / MathF.Max(0.1f, across + grow); return u * u + v * v <= 1;
    }

    /// <summary>The words by the cursor, made only when a shown number changes, so a steady aim costs nothing each frame.</summary>
    public sealed class Words
    {
        private int _m = -1, _s = -1, _n = -1, _rm = -1, _rs = -1, _rn = -1, _wm = -1; private string _line = "", _rockets = "", _within = "";
        /// <summary>v0.1.2 (B8): "falls within N m": whole metres from the aim to the mark's edge.</summary>
        public string Within(float metres) { var m = float.IsFinite(metres) ? (int)MathF.Ceiling(MathF.Max(0, metres)) : 0; if (m == _wm) return _within; _wm = m; return _within = string.Create(CultureInfo.InvariantCulture, $"falls within {m} m"); }
        /// <summary>Build 5: the Sower's line: metres, seconds of flight, rockets left.</summary>
        public string Rockets(float metres, float seconds, int rockets)
        {
            var m = (int)MathF.Round(metres); var s = (int)MathF.Round(seconds * 10); if (m == _rm && s == _rs && rockets == _rn) return _rockets;
            (_rm, _rs, _rn) = (m, s, rockets); return _rockets = string.Create(CultureInfo.InvariantCulture, $"{m} m   {s / 10f:0.0} s   {rockets} rockets");
        }
        public string Line(float metres, float seconds, int shells)
        {
            var m = (int)MathF.Round(metres); var s = (int)MathF.Round(seconds * 10); if (m == _m && s == _s && shells == _n) return _line;
            (_m, _s, _n) = (m, s, shells); return _line = string.Create(CultureInfo.InvariantCulture, $"{m} m   {s / 10f:0.0} s   {shells} shells");
        }
    }
}
