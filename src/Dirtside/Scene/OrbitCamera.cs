using System.Numerics;

namespace Dirtside.Scene;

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

    /// <summary>Multiplies the view width: above 1 zooms out, below 1 zooms in. The result is clamped.</summary>
    public void Zoom(float factor) => ViewWidthMetres = _viewWidth * factor;

    /// <summary>Unit vector from the focus toward the camera.</summary>
    public Vector3 Backward
    {
        get
        {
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
            var yaw = Radians(YawDeg);
            return new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
        }
    }

    /// <summary>Distance from the camera to the focus that makes the view span <see cref="ViewWidthMetres"/>.</summary>
    public float Distance(float aspect) => _viewWidth / 2f / (MathF.Tan(Radians(VerticalFovDeg) / 2f) * aspect);

    public Vector3 Position(float aspect)
    {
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

    public Matrix4x4 View(float aspect) => Matrix4x4.CreateLookAt(Position(aspect), Focus, Vector3.UnitY);

    /// <summary>Reversed-Z perspective with an infinite far plane and a Vulkan (y down) clip space.</summary>
    public static Matrix4x4 Projection(float aspect)
    {
        var f = 1f / MathF.Tan(Radians(VerticalFovDeg) / 2f);
        return new Matrix4x4(
            f / aspect, 0f, 0f, 0f,
            0f, -f, 0f, 0f,
            0f, 0f, 0f, -1f,
            0f, 0f, NearPlane, 0f);
    }

    public Matrix4x4 ViewProj(float aspect) => View(aspect) * Projection(aspect);

    /// <summary>The four corners of the near plane in world space (top-left, top-right, bottom-right, bottom-left).</summary>
    public Vector3[] NearPlaneCorners(float aspect)
    {
        var eye = Position(aspect);
        var forward = -Backward;
        var right = Right;
        var up = Vector3.Cross(right, forward);
        var halfHeight = NearPlane * MathF.Tan(Radians(VerticalFovDeg) / 2f);
        var halfWidth = halfHeight * aspect;
        var centre = eye + forward * NearPlane;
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
