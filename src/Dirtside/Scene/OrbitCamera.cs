using System.Numerics;

namespace Dirtside.Scene;

/// <summary>
/// A camera's lens (Build 4, direct control): the vertical field of view in degrees, the near plane in metres, and the farthest
/// anything is drawn in metres (infinity: no limit, the RTS picture). Depth stays reversed with an infinite far plane whatever the lens,
/// so every shader that reads depth as near / d keeps working; <see cref="Far"/> only tells the passes what to leave out and how far
/// the shadow cascades reach; <see cref="ShadowFar"/> (v0.1.5) stops the cascades sooner, so a driven view that sees to the horizon keeps
/// its shadows sharp near the eye.
/// </summary>
public readonly record struct Lens(float FovDeg, float Near, float Far, float ShadowFar = float.PositiveInfinity)
{
    /// <summary>The commander's lens: 18 degrees, 0.5 m, no far limit. Exactly the matrices of Build 3.</summary>
    public static readonly Lens Orbit = new(OrbitCamera.VerticalFovDeg, OrbitCamera.NearPlane, float.PositiveInfinity);
    /// <summary>Near plane while driving a body by hand: a rifle held at the face must not be cut.</summary>
    public const float DirectNear = 0.08f;

    /// <summary>The lens of a driven view: <paramref name="fovDeg"/> from data (steer.json fov 70, a scope 12 to 20), drawn out to
    /// <paramref name="far"/> metres (steer.json farClamp), its shadows out to <paramref name="shadowFar"/> metres (steer.json shadowFar; never past the far).
    /// Values out of reason are held in reason, never thrown.</summary>
    public static Lens Direct(float fovDeg, float far, float shadowFar = float.PositiveInfinity)
    {
        var f = float.IsNaN(far) ? 1200f : Math.Max(far, 10f);
        return new(float.IsFinite(fovDeg) ? Math.Clamp(fovDeg, 1f, 150f) : 70f, DirectNear, f, float.IsNaN(shadowFar) ? f : Math.Clamp(shadowFar, 10f, f));
    }

    /// <summary>Whether this is the commander's lens.</summary>
    public bool IsOrbit => this == Orbit;
}

/// <summary>
/// A camera that orbits a point on the ground at a fixed pitch, looking down through a narrow lens, like a
/// top-down tactics game. Zoom changes how many metres the view spans across at the focus.
/// Conventions: metres, Y up. Yaw 0 puts the camera on the +Z side looking toward -Z, with +X to the right.
/// Matrices follow System.Numerics (row vectors); upload them as-is and GLSL reads <c>viewProj * vec4(p, 1)</c>.
/// Depth is reversed (near = 1, infinitely far = 0) and NDC y points down, as Vulkan expects.
/// </summary>
public sealed class OrbitCamera
{
    public const float VerticalFovDeg = 18f;
    public const float MinViewWidth = 12f;
    public const float MaxViewWidth = 1600f;
    public const float MinPitch = 12f;
    public const float MaxPitch = 75f;
    public const float NearPlane = 0.5f;
    /// <summary>Height the camera keeps above the ground directly below it when <see cref="Ground"/> is set.</summary>
    public const float MinClearance = 3f;

    private float _pitchDeg = 40f;
    private Lens _lens = Lens.Orbit;
    private bool _eyeOn;
    private Vector3 _eye, _forward = -Vector3.UnitZ;
    private float _viewWidth = 40f;
    private readonly float _minWidth = MinViewWidth;
    private readonly float _lowestPitch = MinPitch;

    /// <summary>Closest zoom for this camera: the player's limit (<see cref="MinViewWidth"/>) unless an inspection
    /// view (for judging detail in captures) allows closer. Set it before <see cref="ViewWidthMetres"/>.</summary>
    public float MinWidth
    {
        get => _minWidth;
        init => _minWidth = Math.Clamp(value, 2f, MinViewWidth);
    }

    /// <summary>The point on the ground the camera looks at; it is the centre of the screen.</summary>
    public Vector3 Focus { get; set; }

    public float YawDeg { get; set; }

    /// <summary>Angle below the horizon, clamped to [12, 75] degrees, or down to <see cref="LowestPitch"/>.</summary>
    public float PitchDeg
    {
        get => _pitchDeg;
        set => _pitchDeg = Math.Clamp(value, _lowestPitch, MaxPitch);
    }

    /// <summary>Film shots may look lower than a player (below 9 degrees the sky shows). Set it before <see cref="PitchDeg"/>.</summary>
    public float LowestPitch { get => _lowestPitch; init => _lowestPitch = Math.Clamp(value, 3f, MinPitch); }

    /// <summary>Furthest zoom for this camera. The game's goes out until the planet fits.</summary>
    public float MaxWidth { get; init; } = MaxViewWidth;

    /// <summary>Horizontal span of the view at the focus distance, clamped to [<see cref="MinWidth"/>, <see cref="MaxWidth"/>] metres.</summary>
    public float ViewWidthMetres
    {
        get => _viewWidth;
        set => _viewWidth = Math.Clamp(value, _minWidth, MaxWidth);
    }

    /// <summary>
    /// Optional ground height lookup (for example <see cref="Terrain.Height"/>). When set, the camera backs off
    /// along its view line until it is at least <see cref="MinClearance"/> above the ground below it.
    /// </summary>
    public Func<float, float, float>? Ground { get; set; }

    /// <summary>This camera's lens (<see cref="Scene.Lens.Orbit"/> unless direct control set another). Changing it counts a <see cref="Cut"/>.</summary>
    public Lens Lens
    {
        get => _lens;
        set
        {
            if (value == _lens) return;
            // A snap of the lens (commander to driven, a scope put up) is a cut; a lens eased a few degrees a frame is not, so TAA keeps working through it.
            if (MathF.Abs(value.FovDeg - _lens.FovDeg) > CutFovDeg || value.Near != _lens.Near) Cut++;
            _lens = value;
        }
    }

    /// <summary>A change of field of view bigger than this in one go (degrees) counts as a <see cref="Cut"/>.</summary>
    public const float CutFovDeg = 5f;
    /// <summary>An eye that moves further than this in one go (m) has jumped (first person to over the shoulder and back): a <see cref="Cut"/>.</summary>
    public const float CutJumpMetres = 1.5f;

    /// <summary>Counts a cut by hand (a jump of the view the camera cannot see for itself, such as a short over-the-shoulder pull-in).</summary>
    public void MarkCut() => Cut++;

    /// <summary>Vertical field of view of the current lens in degrees.</summary>
    public float FovDeg => _lens.FovDeg;
    /// <summary>Near plane of the current lens in metres.</summary>
    public float Near => _lens.Near;
    /// <summary>Farthest anything is drawn in metres (infinity for the commander's view).</summary>
    public float Far => _lens.Far;
    /// <summary>How far the shadow cascades reach (infinity: as far as is drawn and seen).</summary>
    public float ShadowFar => _lens.ShadowFar;

    /// <summary>Counts every switch of lens or eye: the renderer starts its frame history afresh when it changes, so a switch is clean from one frame to the next.</summary>
    public int Cut { get; private set; }

    /// <summary>True while an eye override is set (<see cref="SetEye"/>): the camera stands at that eye looking along that forward, and the orbit
    /// (focus, yaw, pitch, width) is kept untouched underneath, so <see cref="ClearEye"/> gives back exactly the view there was.</summary>
    public bool HasEye => _eyeOn;

    /// <summary>Stands the camera at <paramref name="position"/> (picture metres) looking along <paramref name="forward"/>. A forward with no length
    /// keeps the last one; one straight up or down is tipped a hair so the view keeps its up.</summary>
    public void SetEye(Vector3 position, Vector3 forward)
    {
        var wasOn = _eyeOn;
        if (!_eyeOn) Cut++;
        _eyeOn = true;
        if (float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z))
        {
            if (wasOn && Vector3.DistanceSquared(position, _eye) > CutJumpMetres * CutJumpMetres) Cut++;
            _eye = position;
        }
        var length = forward.Length();
        if (!(length > 1e-6f) || !float.IsFinite(length)) return;
        var f = forward / length;
        if (MathF.Abs(f.Y) > 0.9995f)
        {
            // Keep the heading it has, else the last one, else north.
            var flat = new Vector2(f.X, f.Z);
            if (flat.LengthSquared() < 1e-12f) flat = new Vector2(_forward.X, _forward.Z);
            flat = flat.LengthSquared() < 1e-12f ? new Vector2(0, -1) : Vector2.Normalize(flat);
            var y = MathF.Sign(f.Y) * 0.9995f; var r = MathF.Sqrt(1 - y * y);
            f = new Vector3(flat.X * r, y, flat.Y * r);
        }
        _forward = f;
    }

    /// <summary>Back to the orbit: the view is the one there was before <see cref="SetEye"/>.</summary>
    public void ClearEye()
    {
        if (_eyeOn) Cut++;
        _eyeOn = false;
    }

    /// <summary>Unit vector the camera looks along.</summary>
    public Vector3 Forward => -Backward;

    /// <summary>Multiplies the view width: above 1 zooms out, below 1 zooms in. The result is clamped.</summary>
    public void Zoom(float factor) => ViewWidthMetres = _viewWidth * factor;

    /// <summary>Unit vector from the focus toward the camera.</summary>
    public Vector3 Backward
    {
        get
        {
            if (_eyeOn) return -_forward;
            var yaw = Radians(YawDeg);
            var pitch = Radians(_pitchDeg);
            return new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        }
    }

    /// <summary>Horizontal unit vector pointing to the right of the screen.</summary>
    public Vector3 Right
    {
        get
        {
            if (_eyeOn) return Vector3.Normalize(new Vector3(-_forward.Z, 0f, _forward.X));
            var yaw = Radians(YawDeg);
            return new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
        }
    }

    /// <summary>Distance from the camera to the focus that makes the view span <see cref="ViewWidthMetres"/>.</summary>
    public float Distance(float aspect) => _viewWidth / 2f / (MathF.Tan(Radians(_lens.FovDeg) / 2f) * aspect);

    public Vector3 Position(float aspect)
    {
        if (_eyeOn)
            return _eye;
        var back = Backward;
        var distance = Distance(aspect);
        var position = Focus + back * distance;
        if (Ground is null)
            return position;

        // Steep ground or a raised focus: step back along the view line (which keeps the framing direction)
        // until the clearance holds. Bounded so a broken lookup cannot hang the frame.
        for (var i = 0; i < 400 && position.Y < Ground(position.X, position.Z) + MinClearance; i++)
        {
            distance += MathF.Max(0.5f, distance * 0.01f);
            position = Focus + back * distance;
        }

        return position;
    }

    public Matrix4x4 View(float aspect) =>
        _eyeOn ? Matrix4x4.CreateLookAt(_eye, _eye + _forward, Vector3.UnitY) : Matrix4x4.CreateLookAt(Position(aspect), Focus, Vector3.UnitY);

    /// <summary>Reversed-Z perspective with an infinite far plane and a Vulkan (y down) clip space, through the commander's lens.</summary>
    public static Matrix4x4 Projection(float aspect) => Projection(aspect, Lens.Orbit);

    /// <summary>Reversed-Z perspective with an infinite far plane and a Vulkan (y down) clip space, through <paramref name="lens"/>.</summary>
    public static Matrix4x4 Projection(float aspect, in Lens lens)
    {
        var f = 1f / MathF.Tan(Radians(lens.FovDeg) / 2f);
        return new Matrix4x4(
            f / aspect, 0f, 0f, 0f,
            0f, -f, 0f, 0f,
            0f, 0f, 0f, -1f,
            0f, 0f, lens.Near, 0f);
    }

    /// <summary>This camera's projection (its own lens).</summary>
    public Matrix4x4 LensProjection(float aspect) => Projection(aspect, _lens);

    public Matrix4x4 ViewProj(float aspect) => View(aspect) * Projection(aspect, _lens);

    /// <summary>The four corners of the near plane in world space (top-left, top-right, bottom-right, bottom-left).</summary>
    public Vector3[] NearPlaneCorners(float aspect)
    {
        var eye = Position(aspect);
        var forward = -Backward;
        var right = Right;
        var up = Vector3.Cross(right, forward);
        var halfHeight = _lens.Near * MathF.Tan(Radians(_lens.FovDeg) / 2f);
        var halfWidth = halfHeight * aspect;
        var centre = eye + forward * _lens.Near;
        return
        [
            centre + up * halfHeight - right * halfWidth,
            centre + up * halfHeight + right * halfWidth,
            centre - up * halfHeight + right * halfWidth,
            centre - up * halfHeight - right * halfWidth,
        ];
    }

    /// <summary>The look-test views: wide, medium and extreme, plus the treeline and soldier inspection views.</summary>
    public static OrbitCamera Preset(string view) => view switch
    {
        "wide" => new OrbitCamera { Focus = new Vector3(0f, 0f, 0f), YawDeg = 0f, PitchDeg = 40f, ViewWidthMetres = 70f },
        // Framed like screenshot 3 (ss3_snow_road): the hero blast near the centre, a little below the middle.
        "medium" => new OrbitCamera { Focus = new Vector3(-6f, 0f, 5f), YawDeg = 0f, PitchDeg = 40f, ViewWidthMetres = 40f },
        // Closest zoom on soldiers by cover (the tank), the nearest thing we have to the extreme reference's subject.
        "extreme" => new OrbitCamera { Focus = new Vector3(-16.6f, 0f, -16.4f), YawDeg = 90f, PitchDeg = 40f, ViewWidthMetres = 12f },
        // Review check: closest zoom at the lowest pitch inside the tree line (the camera sits among the crowns).
        "treeline" => new OrbitCamera { Focus = new Vector3(22f, 0f, 2f), YawDeg = 0f, PitchDeg = MinPitch, ViewWidthMetres = MinViewWidth },
        // Inspection view (closer than a player can zoom) for judging the soldiers and the tank up close.
        "soldier" => new OrbitCamera { MinWidth = 4f, Focus = new Vector3(-16.6f, 0f, -18.5f), YawDeg = 0f, PitchDeg = 42f, ViewWidthMetres = 6.6f },
        // The animated squad up close: the bounding rushes south of the hero blast.
        "soldiers" => new OrbitCamera
        {
            MinWidth = 4f, Focus = new Vector3(Squad.Centre.X, 0f, Squad.Centre.Y), YawDeg = 0f, PitchDeg = 38f, ViewWidthMetres = 16f,
        },
        // The same squad from the lowest pitch a player can use (heights such as a dive's flight read best here).
        "soldiers_low" => new OrbitCamera
        {
            MinWidth = 4f, Focus = new Vector3(Squad.Centre.X, 0f, Squad.Centre.Y), YawDeg = 0f, PitchDeg = MinPitch, ViewWidthMetres = 14f,
        },
        // The kit variants of both factions in a row (capture with --soldiers lineup).
        "lineup" => new OrbitCamera
        {
            MinWidth = 4f, Focus = new Vector3(Squad.LineupCentre.X, 0.9f, Squad.LineupCentre.Y), YawDeg = 0f, PitchDeg = MinPitch, ViewWidthMetres = 16.5f,
        },
        // Explosion checks (Review focus 2): a close-up of the hero blast, the camera inside its cloud, looking along a
        // side face of its box (edge-on), and steeply from above.
        "blast" => new OrbitCamera { Focus = Hero(3.5f), YawDeg = 0f, PitchDeg = 38f, ViewWidthMetres = 24f },
        "near" => new OrbitCamera { Focus = Hero(3f), YawDeg = 0f, PitchDeg = 34f, ViewWidthMetres = MinViewWidth },
        "inside" => new OrbitCamera { MinWidth = 3f, Focus = Hero(4.5f), YawDeg = 20f, PitchDeg = 30f, ViewWidthMetres = 3.5f },
        // Near edge-on: the camera looks parallel to the hero box's +X face (yaw = the box's yaw), about 21 m from a
        // focus 3.75 m inside that face at 5 m up. The eye is in the plane 3.75 m inside the face, so the face itself
        // is a slab parallel to the view off to the right, not a line; the frame holds the cloud's side edge near the
        // centre and the space up to and past the face on the right. Capture it at --time 2.5 (the cloud at its widest).
        "edge" => new OrbitCamera
        {
            Focus = LookTestBlasts.HeroSide(6f, 5f), YawDeg = LookTestBlasts.HeroYaw * 180f / MathF.PI,
            PitchDeg = 30f, ViewWidthMetres = MinViewWidth,
        },
        "above" => new OrbitCamera { Focus = Hero(2f), YawDeg = 30f, PitchDeg = MaxPitch, ViewWidthMetres = 26f },
        _ => throw new ArgumentException(
            $"Unknown view '{view}'. Use wide, medium, extreme, treeline, soldier, soldiers, soldiers_low, lineup, blast, near, inside, edge or above.", nameof(view)),
    };

    /// <summary>The explosion check views (captures turn depth of field off there).</summary>
    public static bool IsVolumeInspection(string view) => view is "blast" or "near" or "inside" or "edge" or "above";

    private static Vector3 Hero(float height) => new(LookTestBlasts.HeroXZ.X, height, LookTestBlasts.HeroXZ.Y);

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;
}
