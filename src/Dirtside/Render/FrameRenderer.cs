using System.Numerics;
using Brutal.Numerics;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;
using Dirtside.Scene;

namespace Dirtside.Render;

/// <summary>Render quality presets (the sheets say which one they used).</summary>
/// <param name="LodPixels">Meshes use their full detail (LOD0) while their bounding sphere is at least this many
/// pixels in radius on screen.</param>
/// <param name="VolumeDivisor">Explosion ray march resolution divisor (1 = every pixel).</param>
/// <param name="WindowRenderScale">The live window renders at this share of its 1920x1080 size and scales the
/// picture up (captures and the bench at a given size ignore it unless asked).</param>
/// <param name="HeroSteps">v0.3.8 (contract): how many steps, rays or taps the close-up beauty takes, as a share of its own first numbers (frame.hero.w):
/// low 0 (none: the hero share is 0), normal 1, high 1.5.</param>
public sealed record Quality(string Name, int ShadowResolution, int SsaoSamples, int DofTaps, float LodPixels, int VolumeDivisor = 1,
    float WindowRenderScale = 1f, bool SmallVolumes = false, float HeroSteps = 1f)
{
    public static Quality Parse(string name) => name switch
    {
        // The explosion march fills a quarter of the pixels a frame (divisor 2) and keeps the rest from its own history (VolumePass); high marches every pixel.
        "normal" => new Quality("normal", 2048, 12, 48, 150f, 2),
        "high" => new Quality("high", 4096, 16, 64, 90f, 1, HeroSteps: 1.5f),
        // For a slower or busy GPU: the explosion march at a quarter of the pixels as on normal,
        // fewer SSAO samples and DoF taps, meshes switch to their far level sooner, and the window renders 1600x900. No close-up beauty (v0.3.8).
        "low" => new Quality("low", 2048, 8, 32, 250f, 2, 1600f / 1920f, true, HeroSteps: 0f),
        _ => throw new ArgumentException($"Unknown quality '{name}'. Use normal, high or low.", nameof(name)),
    };

    /// <summary>The render size for a window that asks for <paramref name="width"/> x <paramref name="height"/>.</summary>
    public (int Width, int Height) WindowRenderSize(int width, int height) =>
        (Math.Max(16, (int)MathF.Round(width * WindowRenderScale)), Math.Max(16, (int)MathF.Round(height * WindowRenderScale)));
}

/// <summary>What later passes (volumes, particles) get when they draw into the HDR scene.</summary>
/// <param name="ViewProjNoJitter">This frame's view-projection without the TAA jitter (velocity).</param>
/// <param name="PrevViewProj">Last frame's unjittered view-projection (this frame's after a cut), as TAA reprojects with.</param>
/// <param name="FovDeg">The camera lens's vertical field of view (degrees); 18 for the commander, wider while driving by hand.</param>
/// <param name="Near">The lens's near plane (m).</param>
/// <param name="Far">Farthest anything is drawn (m); infinity for the commander's view.</param>
/// <param name="Forward">Unit vector the camera looks along (for <see cref="ClampFar"/>).</param>
/// <param name="Cut">No last frame to build on (the first frame, or a cut): passes that keep their own history start it afresh.</param>
/// <param name="Cascaded">v0.2: the sun's shadow cascades are drawn this frame (a card without rays). False with rays: <see cref="Cascades"/> is one
/// fixed set kept for the shaders that still read the (empty) map, and passes skip their cascade views.</param>
public readonly record struct FrameInfo(Matrix4x4 ViewProj, Vector3 CameraPosition, float Time, int FrameIndex, CascadeSet Cascades,
    int ScreenHeight = 1080, Matrix4x4 ViewProjNoJitter = default, Matrix4x4 PrevViewProj = default, int ScreenWidth = 1920,
    float FovDeg = OrbitCamera.VerticalFovDeg, float Near = OrbitCamera.NearPlane, float Far = float.PositiveInfinity, Vector3 Forward = default, bool Cut = false,
    bool Cascaded = true)
{
    /// <summary>Screen pixels per radian at the centre of the picture, through this frame's lens.</summary>
    public float PixelsPerRadian => ScreenHeight / 2f / MathF.Tan(FovDeg * MathF.PI / 360f);

    /// <summary>Puts a real far plane at <see cref="Far"/> in place of the camera frustum's plane at infinity (index 4 of
    /// <see cref="MeshPass.FrustumPlanes"/>). Does nothing for the commander's view, whose far is infinite.</summary>
    public void ClampFar(Span<Vector4> planes)
    {
        if (float.IsFinite(Far) && planes.Length > 4) planes[4] = new Vector4(-Forward, Vector3.Dot(Forward, CameraPosition) + Far);
    }

    /// <summary>True when a sphere lies wholly beyond <see cref="Far"/> (never for the commander's view).</summary>
    public bool Beyond(Vector3 centre, float radius) => float.IsFinite(Far) && Vector3.Dot(centre - CameraPosition, Forward) - radius > Far;
}

/// <summary>
/// Something that moves (the skinned soldiers): a shadow caster whose <see cref="IDepthCaster.ShadowVersion"/> changes
/// while it animates (ShadowPass draws it over the kept still cascades), and which draws its camera prepass depth in
/// <see cref="DrawVelocityPrepass"/> instead of <see cref="IDepthCaster.DrawDepth"/>, writing the velocity target too
/// (colour attachment SceneTargets.VelocityFormat, depth SceneTargets.DepthFormat with writes).
/// </summary>
public interface IMovingPass : IDepthCaster
{
    /// <summary>Anything to draw this frame.</summary>
    bool HasContent { get; }
    void DrawVelocityPrepass(CommandBuffer commands, in FrameInfo frame);
}

/// <summary>
/// An opaque pass drawn after the terrain inside the scene scope (depth attached read-only: test, no writes; set 0 =
/// FrameLighting). <see cref="Prepare"/> runs before the frame is recorded (pick levels of detail, size buffers);
/// opaque passes that cast shadows are also added to <see cref="FrameRenderer.Casters"/>.
/// </summary>
public interface IOpaquePass
{
    void Prepare(in FrameInfo frame);
    void Draw(CommandBuffer commands, in FrameInfo frame);
}

/// <summary>
/// Ray-marched volumes (explosions, smoke). The renderer calls <see cref="Prepare"/> on the CPU before the frame
/// constants are uploaded (write point lights and the volume table), <see cref="RecordLighting"/> before opaque
/// shading (light grids that sunShadow() reads), and <see cref="RecordComposite"/> after the opaque scene scope has
/// ended (scene colour in SceneTargets.ColorReadLayout, depth readable; leave colour in that layout).
/// </summary>
public interface IVolumeEffect
{
    void Prepare(in FrameInfo frame, ref FrameConstants constants);
    void RecordLighting(CommandBuffer commands, in FrameInfo frame);
    void RecordComposite(CommandBuffer commands, in FrameInfo frame);
}

/// <summary>
/// Particles (debris, sparks, falling snow) drawn after the volumes, before TAA. <see cref="Prepare"/> runs on the
/// CPU before the frame is recorded; <see cref="RecordCompute"/> after the volume composite, outside any rendering
/// scope (scene colour readable, VolumeDepth written); <see cref="Draw"/> inside the reopened scene scope (colour
/// loaded, depth attached read-only: test, no writes; set 0 = FrameLighting).
/// </summary>
/// <summary>Build 5 (C0; fp W1): the held view, drawn inside the scene scope after every opaque pass. It uses its own lens (field of view) and near plane, so the arms and the rifle
/// never cut into walls; <see cref="Prepare"/> runs on the CPU before the frame is recorded.</summary>
public interface IHeldPass
{
    void Prepare(in FrameInfo frame);
    void Draw(CommandBuffer commands, in FrameInfo frame);
}

public interface IParticleEffect
{
    void Prepare(in FrameInfo frame);
    void RecordCompute(CommandBuffer commands, in FrameInfo frame);
    void Draw(CommandBuffer commands, in FrameInfo frame);
}

/// <summary>Short-lived point lights that are not volumes (muzzle flashes, backblast, rocket motors): written into the
/// frame's point lights before the volume pass adds the blasts' (FrameConstants.Jitter.W = lights so far).</summary>
public interface IFrameLights
{
    void AddLights(float time, ref FrameConstants constants);
}

/// <summary>v0.1.5: the lighting a card gets, picked once by whether it can trace rays. No setting changes it.</summary>
/// <param name="Rays">Ray-traced sun, lights and ambient light (the ray scene, Rt.RtAmbientPass).</param>
/// <param name="DrawsCascades">The sun's shadow cascades are drawn every frame (without rays).</param>
/// <param name="Ssao">The screen's ambient occlusion (SsaoPass) runs (without rays).</param>
/// <param name="ShadowMapResolution">The cascade map's side: the quality's with cascades; a tiny empty one with rays, so set 0's bindings 1 and 2 stay valid.</param>
public readonly record struct LightingPlan(bool Rays, bool DrawsCascades, bool Ssao, int ShadowMapResolution)
{
    public static LightingPlan For(bool rays, Quality quality) => rays ? new(true, false, false, 16) : new(false, true, true, quality.ShadowResolution);
}

/// <summary>
/// One frame, one submit: sun shadow cascades -> volume light grids -> depth prepass (still casters, then moving ones
/// with the velocity target) -> SSAO, or on a card with rays the ambient occlusion and bounce by rays (Rt.RtAmbientPass) -> terrain ->
/// <see cref="Opaque"/> meshes -> <see cref="Volumes"/> (compute, composited into the HDR colour) -> <see cref="Particles"/>
/// (a reopened scene scope) -> TAA -> depth of field -> bloom -> grade into <see cref="Output"/>.
/// v0.1.5: the card picks the lighting once, at start (<see cref="LightingPlan"/>): with rays, the ray scene is built first and the sun's shadows,
/// the lights' shadows and the ambient light are traced (no cascades drawn, no SSAO); without, the cascades and SSAO as in v0.1.4, and no ray scene at all.
/// </summary>
public sealed class FrameRenderer : IDisposable
{
    public const int TaaJitterPhases = 16;

    private readonly GpuContext _gpu;
    private readonly FrameLighting _frame;
    private readonly AirGlow _airGlow = null!; // v0.2 (Step 2b): the bolts' glow in the air, once a frame
    private readonly CloudMap _cloudMap = null!; // v0.3.8 (speed back): the clouds' noise round the camera, once a frame
    private readonly ShadowPass _shadow;
    private readonly SsaoPass? _ssao; // a card without rays
    private readonly Rt.RtAmbientPass? _ambient; // RT: in the place of SsaoPass
    private readonly Rt.RayScene? _rays; // RT
    private bool _shadowEmptied; // RT
    private CascadeSet? _fixedCascades; // v0.2: with rays, the one set the shaders read
    /// <summary>RT: everything rays can hit this frame. Parts add to it in their Prepare. Null on a card without rays.</summary>
    public Rt.RayScene? Rays => _rays;
    /// <summary>v0.1.5: the lighting this renderer was made with.</summary>
    public LightingPlan Plan { get; }
    private readonly PostPass _post;
    private readonly ShoreMirror _shore = null!; // v0.3.8 (shore, G19b): last frame's picture and depth in set 0, for water's mirror
    /// <summary>v0.3.8 (light, G18): the small shadows close up, after the prepass.</summary>
    private readonly ContactShadowPass _contact = null!;
    /// <summary>v0.3.3 (v033-perf 2d): the far ground's rate image, on a card that can (null: every pixel shaded, as before).</summary>
    private readonly GroundRate? _groundRate;
    private readonly GpuTimer _timer;
    private Matrix4x4? _previousViewProj;
    private int _cut; private OrbitCamera? _cutCamera;

    public OffscreenTarget Output { get; }
    /// <summary>The context it draws with.</summary>
    public GpuContext Gpu => _gpu;
    public SceneTargets Scene { get; }
    /// <summary>The old snow patch (null when the planet's <see cref="Ground"/> is drawn).</summary>
    public TerrainPass Terrain { get; } = null!;
    /// <summary>The planet's ground (null in the old look test).</summary>
    public Dirtside.Ground.GroundPass? Ground { get; }
    /// <summary>Sky, haze and cloud shadows; null in the old look test.</summary>
    public OpenAir? Air { get; set; }
    public Quality Quality { get; }
    public SunLight Sun { get; set; } = SunLight.LookTest;
    /// <summary>v0.1.2 (night W1): the day's light this frame (Scene/DayClock.cs; Play/Picture.cs sets it with <see cref="Sun"/>). Null: no day (the old look, the menu's battle):
    /// the look's own exposure and colours, and no night.</summary>
    public DayLight? Day { get; set; }
    /// <summary>Opaque things that cast sun shadows and write the depth prepass (terrain; later meshes and twigs).</summary>
    public List<IDepthCaster> Casters { get; } = [];
    /// <summary>Opaque passes after the terrain, in order (meshes). They draw their own depth through <see cref="Casters"/>.</summary>
    public List<IOpaquePass> Opaque { get; } = [];
    /// <summary>Moving things (also in <see cref="Casters"/> for shadows): their prepass writes depth and velocity.</summary>
    public List<IMovingPass> Moving { get; } = [];
    /// <summary>v0.1.2 (lasers W2): the post pass, for what is drawn after TAA (<see cref="PostPass.Bolts"/>).</summary>
    public PostPass Post => _post;
    /// <summary>Explosions and smoke, drawn after the opaque scene and before <see cref="Particles"/>.</summary>
    public IVolumeEffect? Volumes { get; set; }
    /// <summary>track/render-perf: far and old smoke as a lit grid over the picture, laid over the opaque scene before <see cref="Volumes"/> (null: none).</summary>
    public FogGrid? Fog { get; set; }
    /// <summary>Debris, sparks and snow, after the volumes and before TAA (see <see cref="IParticleEffect"/>).</summary>
    public IParticleEffect? Particles { get; set; }
    /// <summary>Flash lights added before the volumes' (see <see cref="IFrameLights"/>).</summary>
    public List<IFrameLights> Lights { get; } = [];
    /// <summary>Recorded after the shadows, outside any rendering scope: passes that draw into their own images (gore stains).</summary>
    public List<Action<CommandBuffer, FrameInfo>> Before { get; } = [];
    // ---- Build 5 hooks (C0, critic C10). Empty until their tracks fill them; an empty hook records nothing.
    /// <summary>Compute recorded after SSAO and BEFORE the ground is drawn, outside any rendering scope: the liquid (liquid-look W3) writes what the ground then reads.
    /// Not <see cref="IParticleEffect.RecordCompute"/>, which runs after the volumes' composite.</summary>
    public List<Action<CommandBuffer, FrameInfo>> BeforeGround { get; } = [];
    /// <summary>The held view (first-person arms, legs and rifle; fp W1): drawn after every opaque pass (the crowd included), with its own lens and near plane.</summary>
    public IHeldPass? Held { get; set; }
    /// <summary>Recorded after TAA and the grade, into <see cref="Output"/>, before the window's own drawing (the UI): ghosts, the influence edge (place-rules W3).</summary>
    public List<Action<CommandBuffer, FrameInfo>> Overlay { get; } = [];
    /// <summary>The planet's look (planet.json "look"); planet.json holds the approved look (6 Dec 2026); the defaults are the old look's values.</summary>
    public Dirtside.Sim.Battle.BattleData.PlanetLook Look { get; set; } = Dirtside.Sim.Battle.BattleData.GameLook;
    public FrameLighting Lighting => _frame;
    public CascadeSet? LastCascades { get; private set; }
    /// <summary>The last frame's velocity target (SceneTargets.Velocity index) and its jittered and unjittered
    /// view-projection (velocity checks).</summary>
    public int LastVelocitySlot { get; private set; }
    public Matrix4x4 LastViewProj { get; private set; }
    public Matrix4x4 LastJitteredViewProj { get; private set; }
    /// <summary>Whether the last frame kept the still casters' shadow cascades (moving casters drawn on top).</summary>
    public bool LastStaticShadowKept => _shadow.LastStaticKept;
    public (string Name, double Ms)[] LastTimings { get; private set; } = [];
    public Dictionary<string, double> Writing => _timer.Writing;
    /// <summary>v0.3.8 (speed, G01): told after each step of choosing what to draw (before the frame is written), with the step's name, so the window's
    /// watch (Play/PlayWatch) and --live --bench can time it: the crowd placing its bodies, the meshes choosing theirs, adding what rays can hit.
    /// The names are constant strings (nothing is made per frame). Null: nobody times it.</summary>
    public Action<string>? Lap { get; set; }

    public FrameRenderer(GpuContext gpu, int width, int height, Terrain terrain, Quality quality) : this(gpu, width, height, terrain, null, quality, 0, 0) { }

    /// <summary>A renderer for the real planet. The scene is drawn at <paramref name="width"/> x <paramref name="height"/>; TAA rebuilds the picture at
    /// <paramref name="outputWidth"/> x <paramref name="outputHeight"/> (0: the same size), which is <see cref="Output"/>'s size.</summary>
    public FrameRenderer(GpuContext gpu, int width, int height, Dirtside.Sim.Earth earth, Quality quality, int outputWidth = 0, int outputHeight = 0)
        : this(gpu, width, height, null, earth, quality, outputWidth, outputHeight) { }

    private FrameRenderer(GpuContext gpu, int width, int height, Terrain? terrain, Dirtside.Sim.Earth? earth, Quality quality, int outputWidth, int outputHeight)
    {
        _gpu = gpu;
        Quality = quality;
        try
        {
            Scene = new SceneTargets(gpu, width, height, outputWidth, outputHeight);
            Output = new OffscreenTarget(gpu, Scene.OutputWidth, Scene.OutputHeight);
            _frame = new FrameLighting(gpu);
            _airGlow = new AirGlow(gpu, _frame);
            _cloudMap = new CloudMap(gpu, _frame);
            Plan = LightingPlan.For(gpu.HasRays, quality);
            _shadow = new ShadowPass(gpu, Plan.ShadowMapResolution); // RT: the sun's shadows are traced; the cascade map is kept tiny and empty so bindings 1 and 2 stay valid
            if (Plan.Rays)
            {
                _ambient = new Rt.RtAmbientPass(gpu, _frame, Scene); // RT: quality.SsaoSamples is unused here (the rays are counted in RayBudget)
                _rays = new Rt.RayScene(gpu);
                _frame.Bind(_shadow.Map, _ambient.Output, _rays, _ambient.Bounce, VkImageLayout.General); // RT: binding 8 is the pass's bounce picture
            }
            if (Plan.Ssao)
            {
                _ssao = new SsaoPass(gpu, _frame, Scene) { Samples = quality.SsaoSamples };
                _frame.Bind(_shadow.Map, _ssao.Output);
            }
            if (earth is not null)
            {
                Ground = new Dirtside.Ground.GroundPass(gpu, _frame, earth) { Rays = _rays }; // RT: the land goes into the scene
                Sun = SunLight.From(Look);
                Air = OpenAir.From(Look);
            }
            else
                Terrain = new TerrainPass(gpu, _frame, terrain!);
            _post = new PostPass(gpu, _frame, Scene);
            _shore = new ShoreMirror(gpu); // v0.3.8 (shore, G19b)
            _contact = new ContactShadowPass(gpu, _frame, Scene); // v0.3.8 (light, G18)
            if (Ground is not null) _ambient?.BindLand(Ground.Map.Land); // v0.3.8 (light, G15): the bounce rays take the land's own colour
            if (Ground is { Rated: true }) _groundRate = new GroundRate(gpu, _frame, Scene); // v0.3.3 (v033-perf 2d): the card can shade the far ground coarser
            _timer = new GpuTimer(gpu);
            Casters.Add(Ground is not null ? Ground : Terrain);
        }
        catch
        {
            // A missing texture or shader: free what was made, so the caller can name the file and stop cleanly.
            Dispose();
            throw;
        }
    }

    /// <summary>Film settings that follow the camera: depth of field off at wide, visible at extreme zoom. v0.3.8 (light, G27): <paramref name="focusDistance"/>, when given,
    /// is where it focuses (Play/Picture.cs: the selected squad, eased); else the middle of the screen, as before.</summary>
    public static PostSettings SettingsFor(OrbitCamera camera, float aspect, int outputHeight, int dofTaps, float? focusDistance = null)
    {
        // A driven eye (direct control) has no film blur: the commander's zoom would otherwise focus it on the ground at its feet.
        var strength = camera.HasEye ? 0f : Math.Clamp((30f - camera.ViewWidthMetres) / 18f, 0f, 1f);
        var scale = outputHeight / 1080f;
        return new PostSettings
        {
            FocusDistance = focusDistance ?? Vector3.Distance(camera.Position(aspect), camera.Focus),
            DofPixels = strength * 30f * scale,
            DofMaxPixels = 20f * scale,
            DofTaps = dofTaps,
        };
    }

    /// <summary>The next frame starts TAA from scratch (a cut, or the first frame of a capture).</summary>
    public void ResetHistory() => _previousViewProj = null;

    /// <summary>The picture's zero point moved: everything that stood at p stands at p + by now. The last frame is remembered accordingly.</summary>
    public void Moved(Vector3 by) { if (_previousViewProj is { } p) _previousViewProj = Matrix4x4.CreateTranslation(-by) * p; }

    public static Vector2 Jitter(int frameIndex)
    {
        var i = frameIndex % TaaJitterPhases + 1;
        return new Vector2(Halton(i, 2) - 0.5f, Halton(i, 3) - 0.5f);
    }

    private static float Halton(int index, int b)
    {
        float f = 1f, r = 0f;
        for (var i = index; i > 0; i /= b)
        {
            f /= b;
            r += f * (i % b);
        }
        return r;
    }

    /// <summary>
    /// Draws one frame into <see cref="Output"/> (left in TransferSrcOptimal). <paramref name="afterPost"/> records
    /// after the grade (the window copies Output to its swapchain image there; with <paramref name="sync"/> in commands of its own), and
    /// <paramref name="sync"/> ties the submit to that image.
    /// </summary>
    public void Render(OrbitCamera camera, float time, int frameIndex, PostSettings post,
        Action<CommandBuffer>? afterPost = null, PresentSync? sync = null)
    {
        // The scene's own size (TAA may rebuild the picture larger: Output).
        var width = Scene.Width;
        var height = Scene.Height;
        var aspect = width / (float)height;
        // A switch of lens or eye (direct control's T, in or out) is a cut: no history from the other view.
        if (ReferenceEquals(camera, _cutCamera) && camera.Cut != _cut) _previousViewProj = null; _cutCamera = camera; _cut = camera.Cut;
        var viewProj = camera.ViewProj(aspect);
        var jitter = Jitter(frameIndex);
        var jitterMatrix = Matrix4x4.Identity;
        jitterMatrix.M41 = 2f * jitter.X / width;
        jitterMatrix.M42 = 2f * jitter.Y / height;
        var jittered = viewProj * jitterMatrix;
        var reset = _previousViewProj is null;
        var previous = _previousViewProj ?? viewProj;
        _previousViewProj = viewProj;

        // v0.2: with rays the cascades are never drawn and their map stays empty ("nothing in the way"): one set, fitted once, serves the shaders that
        // still read it (fog_inject, fx, particle), whose answer is "lit" wherever it lies. Without rays they are fitted every frame as before.
        var cascades = Plan.DrawsCascades || _fixedCascades is null ? ShadowCascades.FitDetailed(camera, aspect, Sun, ShadowPass.CascadeCount, Quality.ShadowResolution, Ground?.Seen(camera, aspect)) : _fixedCascades;
        if (!Plan.DrawsCascades) _fixedCascades = cascades;
        LastCascades = cascades;
        var eye = camera.Position(aspect);
        Matrix4x4.Invert(jittered, out var inverse);
        Matrix4x4.Invert(viewProj, out var inverseNoJitter);

        WindNow.Step(time); // v0.1.7 (item 6): the air's travel this frame
        _shore.Point(_frame, _post, _ambient, reset || post.TaaReset); // v0.3.8 (shore, G19b): before the look slots (they read ShoreMirror.Ready) and before anything binds set 0
        var constants = new FrameConstants
        {
            ViewProj = jittered,
            ViewProjNoJitter = viewProj,
            InvViewProj = inverse,
            InvViewProjNoJitter = inverseNoJitter,
            PrevViewProj = previous,
            Camera = new Vector4(eye, time),
            // Penumbra half angle ~0.7 degrees: a little wider than the sun's disc (the reference's shadows are crisp). v0.3.8 (contract): planet.json look.light.sunDisc.
            SunDirection = new Vector4(Vector3.Normalize(Sun.Direction), Look.Light.SunDisc),
            SunColour = new Vector4(Sun.Colour, Quality.ShadowResolution),
            SkyColour = new Vector4(Sun.SkyColour, camera.Near),
            GroundColour = new Vector4(Ground is null ? GroundBounce(Sun) : (Sun.Colour * MathF.Max(Sun.Direction.Y, 0f) + Sun.SkyColour) * new Vector3(Look.Bounce[0], Look.Bounce[1], Look.Bounce[2]), Ground is null ? 1f : Look.BounceAo),
            Horizon = Air is { } air ? new Vector4(air.Horizon, air.Haze) : default,
            Zenith = Air is { } a ? new Vector4(a.Zenith, a.HazeHeight) : new Vector4(0f, 0f, 0f, 1f),
            World = Ground is { } g ? new Vector4((float)g.Tiles.OriginX, (float)g.Tiles.OriginZ, Air?.Clouds ?? 0f, 0f) : new Vector4(0f, 0f, 0f, 1f),
            Screen = new Vector4(width, height, 1f / width, 1f / height),
            OutputSize = new Vector4(Output.Width, Output.Height, 1f / Output.Width, 1f / Output.Height),
            Jitter = new Vector4(jitter, frameIndex, 0f),
            Wind = new Vector4(WindNow.Way, WindNow.Travelled.X, WindNow.Travelled.Y), // v0.1.7 (item 6): the one wind
        };
        HeroShare.Update(ref constants, camera, eye, width, Quality, Look.Hero); // v0.3.8 (contract): before the look slots, which may read it
        LookConstants(ref constants, Look, Day); CraftWind.Into(ref constants); // v0.3.10 (v0310-picture)
        var hero = constants.Hero; // v0.3.8 (light, G18): the close-up share, for the contact shadows
        for (var c = 0; c < ShadowPass.CascadeCount; c++)
        {
            constants.Cascades[c] = cascades.ViewProj[c];
            constants.CascadeInfo[c] = new Vector4(cascades.TexelSize(c), cascades.DepthRange[c], cascades.Radius[c], 0f);
        }
        var info = new FrameInfo(jittered, eye, time, frameIndex, cascades, height, viewProj, previous, width, camera.FovDeg, camera.Near, camera.Far, camera.Forward, reset, Plan.DrawsCascades);
        LastVelocitySlot = _post.NextSlot;
        LastViewProj = viewProj;
        LastJitteredViewProj = jittered;
        foreach (var lights in Lights)
            lights.AddLights(time, ref constants);
        Volumes?.Prepare(info, ref constants);
        PointLightTiles.Bin(ref constants, jittered); // v0.1.3 (perf, playtest 13): only lights that light what is seen, each asked only where it reaches
        Fog?.Prepare(info, ref constants);
        _frame.Update(constants);
        _cloudMap.Prepare(constants); // v0.3.8 (speed back)

        _rays?.Begin(info.CameraPosition); // RT: before any part's Prepare adds to the scene
        var frames = Look.Frames ?? Effects.LiveVolumes.DefaultFrames; // v0.3.8 (speed): G04 the bounce on every other pixel in a wide view; G05, G28 the grass by the zoom
        if (_rays is not null) _rays.Wide = !camera.HasEye && camera.ViewWidthMetres > frames.BounceWideFrom;
        if (Ground is { } grass) grass.Zoom = new(camera.HasEye ? 0 : camera.ViewWidthMetres, constants.Hero.X, constants.LookTufts.Z, frames.GrassWide, frames.GrassNear);
        if (Ground is { } stones) stones.StoneHullPixels = frames.StoneHull; // v0.3.8 (speed back, ground P8): far stones as a hull below this many pixels
        if (Ground is not null && _rays is not null) _rays.Ground = new Vector3(Look.Bounce[0], Look.Bounce[1], Look.Bounce[2]); // RT T5: the land bounces light in the look's own ground colour
        Terrain?.PrepareMarks(time);
        if (Ground is { } plants && Look.Day is { } dayLook) { plants.PlantsMost = dayLook.Plants; plants.PlantsNear = dayLook.PlantNear; } // v0.1.2 (night W1): the glowing plants' numbers
        Lap?.Invoke("frame set-up (lights, smoke)");
        Ground?.Prepare(info);
        if (_ambient is not null && Ground is { } land) _ambient.Land(land.Earth, land.Map.Scale, land.Tiles.OriginX, land.Tiles.OriginZ, camera.Focus); // v0.3.8 (light, G15)
        Lap?.Invoke("ground, choosing");
        foreach (var pass in Opaque)
        {
            pass.Prepare(info);
            Lap?.Invoke(pass is Dirtside.Crowd.CrowdPass ? "crowd, placing bodies" : pass is MeshPass ? "meshes, choosing" : "other passes, choosing"); // v0.3.8 (speed, G01)
        }
        Particles?.Prepare(info);
        Held?.Prepare(info);
        Lap?.Invoke("particles and held view, choosing");
        if (_rays is not null)
            foreach (var caster in Casters) // RT: what casts a shadow is what rays can hit
                if (caster is Rt.IRayCaster rays)
                    rays.AddRays(_rays, info);
        Lap?.Invoke("rays, adding");
        var settings = reset ? post with { TaaReset = true } : post;
        // v0.2 (frames): the slot this frame records into is free once the frame two before it has finished; its times are read then.
        _gpu.BeginFrame(); var slot = _gpu.Slot; if (_gpu.SlotHadFrame) LastTimings = _timer.Read(slot);
        _gpu.SubmitFrame(commands =>
        {
            _timer.Begin(commands, slot);
            _airGlow.Record(commands); // v0.2 (Step 2b): before anything lit reads it
            _cloudMap.Record(commands); // v0.3.8 (speed back): before anything lit reads it (its time counts in "air glow")
            _timer.Mark(commands, "air glow");
            if (_rays is not null)
            {
                _rays.Record(commands); // RT: the scene's tree, before anything traces
                _timer.Mark(commands, "rt build");
            }
            Terrain?.RecordMarks(commands);
            Ground?.Record(commands);
            if (Plan.DrawsCascades)
            {
                _shadow.Record(commands, cascades, Casters);
                _timer.Mark(commands, "shadows");
            }
            // RT: the cascades are not drawn (shaders/rt.glsl rtSunShadow). The map is cleared once to "nothing in the way" for the shaders that still read it.
            else if (!_shadowEmptied) { _shadow.RecordEmpty(commands, cascades); _shadowEmptied = true; }
            foreach (var before in Before)
                before(commands, info);
            if (Before.Count > 0)
                _timer.Mark(commands, "own layers");
            if (Volumes is not null)
            {
                Volumes.RecordLighting(commands, info);
                _timer.Mark(commands, "volume light");
            }

            Scene.BeginDepthPrepass(commands);
            foreach (var caster in Casters)
                if (caster is not IMovingPass)
                    caster.DrawDepth(commands, jittered, DepthPassKind.Prepass);
            // Moving things last, with the velocity target (cleared to "nothing moved" even when there are none).
            Scene.BeginVelocityPrepass(commands, _post.NextSlot);
            foreach (var moving in Moving)
                moving.DrawVelocityPrepass(commands, info);
            Scene.EndDepthPrepass(commands);
            Scene.ClearVolumeDepth(commands);
            _timer.Mark(commands, "prepass");

            if (Plan.Ssao)
            {
                _ssao!.Record(commands, enabled: true);
                _timer.Mark(commands, "ssao");
            }
            else
            {
                _ambient!.Record(commands, info, _post.NextSlot, settings.TaaReset); // RT: forgets when TAA does
                _timer.Mark(commands, "rt ambient");
            }
            _contact.Record(commands, hero, Look.Light); // v0.3.8 (light, G18): skipped in wide views
            _timer.Mark(commands, "contact");

            foreach (var before in BeforeGround)
                before(commands, info);
            if (BeforeGround.Count > 0)
                _timer.Mark(commands, "before the ground");

            if (_groundRate is not null && Ground is not null)
            {
                // v0.3.3 (v033-perf 2d): the land first, in its own scope with the rate image (planet.json look.frames.groundCoarse); then the rest without it.
                _groundRate.Record(commands, _frame, (Look.Frames ?? Effects.LiveVolumes.DefaultFrames).GroundCoarse, (Look.Frames ?? Effects.LiveVolumes.DefaultFrames).GroundCoarser); // v0.3.8 (speed, G06): 4x4 farthest
                Scene.Begin(commands, new float4(Sun.SkyColour.X, Sun.SkyColour.Y, Sun.SkyColour.Z, 1f), _groundRate.View, _groundRate.Texel);
                Ground.DrawLand(commands, jittered, true);
                Scene.Again(commands);
                Ground.DrawRest(commands);
            }
            else
            {
                Scene.Begin(commands, new float4(Sun.SkyColour.X, Sun.SkyColour.Y, Sun.SkyColour.Z, 1f));
                Terrain?.Draw(commands, jittered);
                Ground?.Draw(commands, jittered);
            }
            _timer.Mark(commands, "terrain");
            foreach (var pass in Opaque)
                pass.Draw(commands, info);
            Held?.Draw(commands, info);
            Scene.End(commands);
            _timer.Mark(commands, "meshes");
            if (Fog is not null && Fog.Record(commands, info))
                _timer.Mark(commands, "fog");
            if (Volumes is not null)
            {
                Volumes.RecordComposite(commands, info);
                _timer.Mark(commands, "volumes");
            }
            if (Particles is not null)
            {
                Particles.RecordCompute(commands, info);
                Scene.Resume(commands);
                Particles.Draw(commands, info);
                Scene.End(commands);
                // The particles' notes for TAA (SceneTargets.Particles, written by fx.frag) are read next.
                Sync.Memory(commands, VkPipelineStageFlags.FragmentShaderBit, VkPipelineStageFlags.ComputeShaderBit,
                    VkAccessFlags.ShaderWriteBit, VkAccessFlags.ShaderReadBit);
                _timer.Mark(commands, "particles");
            }

            _post.Light = Look.Light; // v0.3.8 (light, G11, G08): the grade's and the blur's numbers
            _post.Record(commands, Output, settings);
            _timer.Mark(commands, "post (TAA, DoF, bloom, grade)");
            foreach (var over in Overlay)
                over(commands, info);
            if (Overlay.Count > 0)
                _timer.Mark(commands, "overlay");
        }, sync, afterPost); // v0.3.11 (card): with a window's image, in commands of its own: only they wait for it
    }

    /// <summary>The look block of the frame constants, from planet.json "look" (today's values by default).</summary>
    private static void LookConstants(ref FrameConstants c, Dirtside.Sim.Battle.BattleData.PlanetLook k, DayLight? day)
    {
        static Vector3 V(float[] a) => new(a[0], a[1], a[2]);
        c.LookSun = new Vector4(V(k.Sun), day?.SunHeight ?? k.SunElevation); c.LookSky = new Vector4(V(k.Sky), k.Clouds); c.LookFog = new Vector4(k.Haze, k.HazeHeight, day?.Exposure ?? k.Exposure, 0f);
        c.LookAmbient = new Vector4(V(k.Bounce), k.BounceAo); c.LookWater = new Vector4(V(k.Water), k.WaterMirror); c.LookGrade = new Vector4(k.Saturation, k.Contrast, k.ShadowCool, k.HighlightWarm);
        c.LookBlood = new Vector4(V(k.Blood), 0f); c.LookJuice = new Vector4(V(k.Juice), k.JuiceMetal);
        var colours = k.Colours; for (var i = 0; i < colours.Length; i++) c.LookColours[i] = new Vector4(V(colours[i]), 0f);
        c.LookColours[FungusCapSlot] = new Vector4(V(colours[FungusCapSlot]), float.IsFinite(k.PlantDay) ? MathF.Max(0, k.PlantDay) : 1f); // v0.3.7 (F50): the plants' brightness by day, in the slot's unused w (ground_plants.frag)
        Dirtside.Liquid.LiquidColours.Fill(ref c, k); // liquid-look W3: blood and bug juice from planet.json "look" "liquid"
        Dirtside.Ground.GroundNumbers.Fill(ref c, k); // look-wire W4: how the ground varies, from planet.json "look" "ground"
        // v0.1.2 (night W1, B4 critic 2): the haze tint and the glow round the light follow the hour (look.day.keys), so the sun's ember halo never sits round the moon.
        if (day is { } d) { c.LookColours[HazeTintSlot] = new Vector4(d.HazeTint, 0f); c.LookColours[SkyGlowSlot] = new Vector4(d.SkyGlow, 0f); }
        NightConstants(ref c, k, day);
        LookSlots.Fill(ref c, k, day); // v0.3.8 (contract): each looks track's own slots, last, so they may read the rest of the look
    }
    private static readonly int FungusCapSlot = Array.IndexOf(Dirtside.Sim.Battle.BattleData.PlanetLook.ColourNames, "fungusCap");
    private static readonly int HazeTintSlot = Array.IndexOf(Dirtside.Sim.Battle.BattleData.PlanetLook.ColourNames, "hazeTint"), SkyGlowSlot = Array.IndexOf(Dirtside.Sim.Battle.BattleData.PlanetLook.ColourNames, "skyGlow");

    /// <summary>v0.1.2 (night W1): the night block (FrameConstants.Night ...). Without a day: night 0, nothing shows.</summary>
    private static void NightConstants(ref FrameConstants c, Dirtside.Sim.Battle.BattleData.PlanetLook k, DayLight? day)
    {
        static Vector3 C(float[]? a, Vector3 or) => a is { Length: >= 3 } ? new Vector3(a[0], a[1], a[2]) : or;
        var d = k.Day; var lamps = d is null ? 1f : MathF.Max(0, d.OurLamps); var moon = d?.Moon ?? new Dirtside.Sim.Battle.BattleData.MoonLook();
        if (day is not { } n) { c.Night = new Vector4(0, 0, d?.PlantGlow ?? 0, d?.BugGlow ?? 0); c.MoonDirection = new Vector4(0, -1, 0, 0); c.MoonColour = Vector4.Zero; c.StarsColour = new Vector4(C(k.Stars, Vector3.One), 1); }
        else
        {
            c.Night = new Vector4(n.Night, n.Stars, d?.PlantGlow ?? 0, d?.BugGlow ?? 0); c.MoonDirection = new Vector4(n.Moon, Math.Clamp(moon.Size, 0, 30) * MathF.PI / 360);
            c.MoonColour = new Vector4(C(k.Moon, new Vector3(0.75f, 0.8f, 0.9f)), n.MoonShown); c.StarsColour = new Vector4(C(k.Stars, Vector3.One), 1 + (lamps - 1) * n.Night);
        }
        var dark = day is { } now ? now.Night : 0; c.NightSeen = d is null ? Vector4.Zero : new Vector4(MathF.Max(0, d.OursFill), MathF.Max(0, d.OursRim), MathF.Max(0, d.OursPlaces), MathF.Max(0, d.LakeMoon)) * dark; // v0.1.3 (look, #8/#32)
        c.PlantGlow = new Vector4(C(k.PlantGlow, new Vector3(0.55f, 0.5f, 0.95f)), MathF.Max(0, d?.PlantWet ?? 0)); c.BugGlow = new Vector4(C(k.BugGlow, new Vector3(0.75f, 0.95f, 0.5f)), d?.BugFade ?? 6);
    }

    /// <summary>Light thrown back up by the snow field (what downward-facing surfaces see).</summary>
    public static Vector3 GroundBounce(SunLight sun) =>
        (sun.Colour * MathF.Max(sun.Direction.Y, 0f) + sun.SkyColour) * 0.55f;

    /// <summary>Safe after a failed constructor: disposes only what exists, newest first.</summary>
    public void Dispose()
    {
        _gpu?.Settle(); // v0.2 (frames): nothing a frame still uses goes while the card draws it
        _timer?.Dispose();
        _post?.Dispose();
        _contact?.Dispose(); // v0.3.8 (light): before FrameLighting, whose set it points back at its white stand-in
        _groundRate?.Dispose(); // v0.3.3 (v033-perf 2d)
        Ground?.Dispose();
        Terrain?.Dispose();
        _ambient?.Dispose();
        _ssao?.Dispose();
        _rays?.Dispose(); // RT
        _shadow?.Dispose();
        _airGlow?.Dispose();
        _cloudMap?.Dispose(); // v0.3.8 (speed back): before FrameLighting, which holds its map
        _frame?.Dispose();
        _shore?.Dispose(); // v0.3.8 (shore): its samplers, after the set that points at them
        Scene?.Dispose();
        Output?.Dispose();
    }
}
