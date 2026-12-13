using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Gfx;

namespace Dirtside.Render;

[InlineArray(4)]
public struct Matrix4x4x4 { private Matrix4x4 _e; }

[InlineArray(4)]
public struct Vector4x4 { private Vector4 _e; }

[InlineArray(FrameLighting.MaxPointLights * 2)]
public struct PointLightArray { private Vector4 _e; }

[InlineArray(FrameLighting.MaxVolumes)]
public struct VolumeMatrixArray { private Matrix4x4 _e; }

[InlineArray(Dirtside.Sim.Battle.BattleData.PlanetLook.Slots)]
public struct LookColourArray { private Vector4 _e; }

[InlineArray(FrameLighting.SunTiles * FrameLighting.SunTiles)]
public struct SunTileArray { private uint _e; }

[InlineArray(FrameLighting.PointTiles * FrameLighting.PointTiles)]
public struct PointTileArray { private uint _e; }

/// <summary>
/// Per-frame constants, std140, mirrored by <c>FrameUniforms</c> in shaders/lighting.glsl (set 0, binding 0).
/// Matrices are System.Numerics row-vector matrices uploaded as-is (GLSL computes <c>m * vec4(p, 1)</c>).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct FrameConstants
{
    /// <summary>Jittered (TAA) camera view-projection: what the opaque passes rasterise with.</summary>
    public Matrix4x4 ViewProj;
    public Matrix4x4 ViewProjNoJitter;
    /// <summary>Inverse of <see cref="ViewProj"/>: rebuilds world positions from this frame's depth.</summary>
    public Matrix4x4 InvViewProj;
    public Matrix4x4 InvViewProjNoJitter;
    /// <summary>Last frame's unjittered view-projection (TAA reprojection).</summary>
    public Matrix4x4 PrevViewProj;
    /// <summary>World to cascade clip space (x, y in [-1, 1], reversed z).</summary>
    public Matrix4x4x4 Cascades;
    /// <summary>x texel size (m), y depth range (m), z radius (m), w 0.</summary>
    public Vector4x4 CascadeInfo;
    /// <summary>xyz camera position, w time in seconds.</summary>
    public Vector4 Camera;
    /// <summary>xyz toward the sun, w tangent of the shadow penumbra half angle.</summary>
    public Vector4 SunDirection;
    /// <summary>rgb sun, w shadow map resolution (texels).</summary>
    public Vector4 SunColour;
    /// <summary>rgb sky fill (upper hemisphere), w camera near plane (m).</summary>
    public Vector4 SkyColour;
    /// <summary>rgb light bounced up from the snow (lower hemisphere), w SSAO strength (0 = off).</summary>
    public Vector4 GroundColour;
    /// <summary>width, height, 1/width, 1/height.</summary>
    public Vector4 Screen;
    /// <summary>xy jitter in pixels, z frame index, w point light count.</summary>
    public Vector4 Jitter;
    /// <summary>Per light: xyz position + w radius (m), then rgb colour * intensity + w unused.</summary>
    public PointLightArray PointLights;
    /// <summary>v0.1.3 (perf, playtest 13): the point lights' squares of the ground: xy the picture place of the grid's corner, z metres a square, w 1 when in use
    /// (<see cref="PointLightTiles"/>; lighting.glsl pointLightsAt).</summary>
    public Vector4 PointGrid;
    /// <summary>Per square of <see cref="PointGrid"/>: a bit per point light that may reach anything over it. Outside the grid no light reaches.</summary>
    public PointTileArray PointTiles;
    /// <summary>Per square of the world as the sun sees it: a bit per volume that may shade it (lighting.glsl sunTiles).</summary>
    public SunTileArray SunTiles;
    /// <summary>x 1 + the highest volume slot in use, y (its bits as a uint) one bit per slot in use, zw unused.</summary>
    public Vector4 VolumeInfo;
    /// <summary>Per volume slot: world to unit box coordinates (see VolumeInstance.WorldToUnit).</summary>
    public VolumeMatrixArray VolumeToUnit;
    /// <summary>rgb sky just above the horizon, w haze density at height 0 (1/m; 0 = no open air, as in the old snow scene).</summary>
    public Vector4 Horizon;
    /// <summary>rgb sky overhead, w height (m) in which the haze thins to a third.</summary>
    public Vector4 Zenith;
    /// <summary>xy map position of the picture's origin, z how dark cloud shadows are, w snow lying on things (0..1).</summary>
    public Vector4 World;
    // ---- The planet's look (Build 5, C0 critic C10; planet.json "look", look-sheet W1 and look-wire W4 make the shaders read it). Filled with today's values, so nothing changes on screen.
    /// <summary>rgb the look's sun colour, w its elevation (degrees).</summary>
    public Vector4 LookSun;
    /// <summary>rgb the sky fill, w cloud shadows (0..1).</summary>
    public Vector4 LookSky;
    /// <summary>x haze a metre at height 0, y haze height (m), z exposure, w 0.</summary>
    public Vector4 LookFog;
    /// <summary>rgb the ground's bounce tint, w how much AO the ground keeps.</summary>
    public Vector4 LookAmbient;
    /// <summary>rgb deep water, w its mirror (metal share).</summary>
    public Vector4 LookWater;
    /// <summary>x saturation, y contrast, z shadow coolness, w highlight warmth.</summary>
    public Vector4 LookGrade;
    /// <summary>rgb human blood (red), w 0.</summary>
    public Vector4 LookBlood;
    /// <summary>rgb bug juice (purple), w how metallic it is.</summary>
    public Vector4 LookJuice;
    // ---- How blood and bug juice look (liquid-look W3; planet.json "look" "liquid", filled by Liquid/LiquidColours.cs). Every gore, crowd, ground and liquid shader reads these.
    /// <summary>rgb deep blood, w fresh blood's roughness.</summary>
    public Vector4 LookBloodDeep;
    /// <summary>rgb dried blood, w its roughness.</summary>
    public Vector4 LookBloodDry;
    /// <summary>rgb light through thin blood, w how dark soaked soil gets.</summary>
    public Vector4 LookBloodThrough;
    /// <summary>rgb deep bug juice, w fresh juice's roughness.</summary>
    public Vector4 LookJuiceDeep;
    /// <summary>rgb dried bug juice, w how metallic it is dried.</summary>
    public Vector4 LookJuiceDry;
    /// <summary>rgb light through thin juice, w its roughness once set.</summary>
    public Vector4 LookJuiceThrough;
    /// <summary>rgb the tint blood leaves in soaked soil, w how much soaked soil takes the colour.</summary>
    public Vector4 LookSoakBlood;
    /// <summary>rgb the tint bug juice leaves in soaked soil, w how strongly a plume colours a river.</summary>
    public Vector4 LookSoakJuice;
    /// <summary>x shimmer, y share of it left once set, z shimmer bands, w unused.</summary>
    public Vector4 LookFilm;
    /// <summary>The look's colours, slot by slot (PlanetLook.ColourNames; LOOK_* in lighting.glsl): rgb, w 0. The shaders' colours live in planet.json, not in code.</summary>
    public LookColourArray LookColours;
    // ---- How the ground varies (look-wire W4; planet.json "look" "ground", filled by Ground/GroundNumbers.cs).
    /// <summary>x share alive at landing, y fleshy patches, z pale caps, w pale ash drifts.</summary>
    public Vector4 LookGround;
    /// <summary>x basalt from this steepness, y tufts left on ash, z tuft height, w tuft curl.</summary>
    public Vector4 LookTufts;
    /// <summary>x crack width (m), y spacing (m), z fissure darkness, w 1 when the cracks glow at all.</summary>
    public Vector4 LookCracks;
    // ---- v0.1.2 (night W1, B4 2-3): day and night (Scene/DayClock.cs fills them each frame; by day, or with no day, night 0 and nothing shows).
    /// <summary>x how dark it is, 0 day .. 1 night (from the sun's height only), y stars shown 0..1, z the plants' glow at night (look.day.plantGlow), w the bugs' (look.day.bugGlow).</summary>
    public Vector4 Night;
    /// <summary>xyz toward the moon as it is seen (under the horizon by day), w the radius of its disc (radians).</summary>
    public Vector4 MoonDirection;
    /// <summary>rgb the moon's disc (look moon), w how much of it shows 0..1.</summary>
    public Vector4 MoonColour;
    /// <summary>rgb the stars (look stars), w how bright our lamps are now (1 by day, look.day.ourLamps at full night).</summary>
    public Vector4 StarsColour;
    /// <summary>rgb the plants' glow, soft blue-lilac (look plantGlow), w how much thicker they stand on wet ground and banks (look.day.plantWet).</summary>
    public Vector4 PlantGlow;
    /// <summary>rgb the bugs' glow, pale yellow-green (look bugGlow; bugart W1 draws it), w seconds a dead bug's glow takes to fade (look.day.bugFade).</summary>
    public Vector4 BugGlow;
    /// <summary>v0.1.3 (look, playtest #8/#32): our own side stays readable at night. x the soft light on our men, labourers and vehicles (look.day.oursFill x the night), y the pale
    /// edge round them (oursRim x the night), z the soft light on our buildings (oursPlaces x the night), w the moon's sheen on lakes and rivers (look.day.lakeMoon x the night). All 0 by day.</summary>
    public Vector4 NightSeen;
    // ---- track/render-perf (8 December 2026).
    /// <summary>The picture TAA rebuilds (the window's size): width, height, 1/width, 1/height. <see cref="Screen"/> is the render's, which may be smaller.</summary>
    public Vector4 OutputSize;
    /// <summary>The fog grid for far and old smoke (Render/FogGrid.cs): x slices, y depth of the farthest slice (m), z 1 = in use, w its strength.</summary>
    public Vector4 Fog;
    /// <summary>v0.1.7 (item 6): the one wind (Render/WindNow.cs): xy the way it blows (unit, x and z), zw how far a 1 m/s wind has carried the air (m).</summary>
    public Vector4 Wind;
    /// <summary>v0.1.7 (item 4): a pool of blood, then of bug juice: rgb how much of each colour a metre of it swallows (look.liquid bloodAbsorb, juiceAbsorb), w metres of it whose cloud hides the floor (bloodMurk, juiceMurk).</summary>
    public Vector4 LookPoolBlood, LookPoolJuice;
    /// <summary>v0.3.1 (v031-medbug): the Medbug's salve: rgb its colour and light (planet.json look.salve), w seconds it glows on a wound (look.salveFade). Liquid/LiquidColours.cs fills it.</summary>
    public Vector4 LookSalve;
    // ---- v0.3.8 (contract): the looks-and-speed tracks' slots, in this order in lighting.glsl too (nothing checks that the two agree: keep them in step).
    // Each is filled by its own track (Render/HeroShare.cs, Render/LookSlots.*.cs); 0 until then, and nothing reads them in the contract.
    /// <summary>x the hero share 0..1 (close-up beauty: 1 under look.hero.near view width, 0 past far, 1 in first person, 0 at low quality), y metres a rendered pixel
    /// at the focus (view width / render width), z camera-to-focus distance (m), w the quality's step scale (Quality.HeroSteps). Render/HeroShare.cs (speed track).</summary>
    public Vector4 Hero;
    /// <summary>The light track's (Render/LookSlots.Light.cs).</summary>
    public Vector4 LookLight, LookLight2;
    /// <summary>The air track's (Render/LookSlots.Air.cs).</summary>
    public Vector4 LookAir;
    /// <summary>The ground track's (Render/LookSlots.Soil.cs).</summary>
    public Vector4 LookSoil;
    /// <summary>The places track's (Render/LookSlots.Walls.cs).</summary>
    public Vector4 LookWalls;
    /// <summary>The shore track's (Render/LookSlots.Shore.cs).</summary>
    public Vector4 LookShore, LookShore2;
    /// <summary>v0.3.10 (v0310-picture): the air under our aircraft's fans (Render/CraftWind.cs).</summary>
    public Vector4 CraftWind0, CraftWind1, CraftWind2, CraftWind3;
}

/// <summary>
/// Set 0 of every lit or post pass: the frame constants, the sun shadow cascades (compare and raw samplers) and the
/// screen-space ambient occlusion. Create it first; <see cref="Bind"/> once the shadow map and AO images exist.
/// </summary>
public sealed unsafe class FrameLighting : IDisposable
{
    /// <summary>Point lights a frame (v0.1.2, night W1: 32, so lamps, fires and the battle share the night). MAX_POINT_LIGHTS in shaders/lighting.glsl must match (tested).</summary>
    public const int MaxPointLights = 32;
    /// <summary>v0.1.3 (perf, playtest 13): squares a side of the point lights' grid (POINT_TILES in shaders/lighting.glsl must match).</summary>
    public const int PointTiles = 32;
    public const int MaxVolumes = 32;
    /// <summary>Squares a side of the repeating sun grid, and their size in metres (lighting.glsl SUN_TILE).</summary>
    public const int SunTiles = 32;
    public const float SunTileMetres = 7f;
    /// <summary>Room for one volume's light grid (x, y, z); slot i fills atlas Z slices i*LightZ .. i*LightZ+LightZ-1. v0.3.8 (air, G14): 48x64x48 -> 64x64x64,
    /// so a grid can follow its box: each uses at most <see cref="VolumePass.GridCells"/> near-cubic cells of it (more along the box's long sides), the
    /// numbers in use in frame.volumeToUnit's spare row (VolumePass). The atlas is 64 MB, was 36 MB.</summary>
    public const int LightX = 64, LightY = 64, LightZ = 64;

    private readonly GpuContext _gpu;
    private readonly VkSampler _volumeSampler;

    /// <summary>
    /// Per volume slot: light grid of (transmittance to the sun, sky visibility, fire glow, unused), RGBA16F, kept in
    /// General layout. Written by the volume pass before opaque shading; sunShadow() reads it so smoke shades the ground.
    /// </summary>
    public GpuVolume VolumeLight { get; } = null!;
    /// <summary>v0.2 (performance, Step 2b): the bolts' glow in the air, worked out once a frame (<see cref="AirGlow"/>, shaders/air_glow.comp), read by lighting.glsl hazed.
    /// RGBA16F, <see cref="AirGlow.Across"/> x <see cref="AirGlow.Down"/> x <see cref="AirGlow.Depth"/> (two texels a slice), kept in General layout.</summary>
    public GpuVolume AirGlowGrid { get; } = null!;
    /// <summary>v0.3.8 (speed back): the clouds' noise round the camera, worked out by <see cref="Render.CloudMap"/> at the start of each frame and read by lighting.glsl
    /// cloudNoiseAt. R32F, <see cref="Render.CloudMap.Size"/> squares a side, kept in General layout; it starts as "not made" (<see cref="Render.CloudMap.NotMade"/>).</summary>
    public GpuImage CloudMapImage { get; } = null!;
    private readonly VkSampler _cloudSampler; // nearest, repeating: the map wraps round (cloudNoiseAt gathers four squares and blends them itself)
    private readonly UploadBuffer _constants; // v0.2 (frames): copied to the card at the submit, so the last frame's stay whole while it draws
    private readonly VkSampler _compareSampler;
    private readonly VkSampler _rawSampler;
    private readonly VkSampler _linearSampler;
    // v0.3.8 (contract): one set a frame slot (GpuContext.FramesInFlight), alike but for what SetFrameImage points one slot's set at.
    private readonly DescriptorSets _sets = null!;
    /// <summary>v0.3.8 (contract): 1x1 white, what bindings 12-14 (8 without rays) show until a track binds its own picture (<see cref="SetFrameImage"/>).</summary>
    private readonly GpuImage _blank = null!;

    public VkDescriptorSetLayout Layout => _sets.Layout;
    /// <summary>v0.1.2 (lasers W2): the bolts' own light list and its grid (bindings 5 and 6; Render/BoltLights.cs).</summary>
    public BoltLights Bolts { get; } = null!;
    /// <summary>The set of the frame slot being recorded (GpuContext.Slot). v0.3.8 (contract): one a slot, so a binding may show each slot its own picture;
    /// read it each frame where the pass binds it, never keep it.</summary>
    public VkDescriptorSet Set => _sets[_gpu.Slot];
    /// <summary>v0.3.8 (contract): where the contact shadow is bound on this card (lighting.glsl CONTACT_SHADOW_BINDING).</summary>
    public int ContactShadowBinding { get; }

    public FrameLighting(GpuContext gpu)
    {
        _gpu = gpu;
        var size = ByteSize.Of<FrameConstants>();
        _constants = new UploadBuffer(gpu, (long)size, VkBufferUsageFlags.UniformBufferBit);

        try
        {
        _compareSampler = Sync.CreateSampler(gpu, VkFilter.Linear, compare: true);
        _rawSampler = Sync.CreateSampler(gpu, VkFilter.Nearest);
        _linearSampler = Sync.CreateSampler(gpu, VkFilter.Linear);
        _sets = new DescriptorSets(gpu, BindingsFor(gpu.HasRays), GpuContext.FramesInFlight);
        for (var slot = 0; slot < GpuContext.FramesInFlight; slot++) _sets.WriteUniform(slot, 0, _constants.Buffer, new ByteSize64((ulong)(long)size));
        Bolts = new BoltLights(gpu);
        for (var slot = 0; slot < GpuContext.FramesInFlight; slot++)
        {
            _sets.WriteBuffer(slot, 5, VkDescriptorType.StorageBuffer, Bolts.LightsBuffer, new ByteSize64((ulong)BoltLights.LightsBytes));
            _sets.WriteBuffer(slot, 6, VkDescriptorType.StorageBuffer, Bolts.CellsBuffer, new ByteSize64((ulong)BoltLights.CellsBytes));
        }

        // Light atlas: cleared to "fully lit, open sky, no glow" and left in General, so passes may sample it even
        // in frames without volumes.
        _volumeSampler = Sync.CreateSampler(gpu, VkFilter.Linear);
        VolumeLight = new GpuVolume(gpu, LightX, LightY, LightZ * MaxVolumes, VkFormat.R16G16B16A16SFloat,
            VkImageUsageFlags.StorageBit | VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit);
        gpu.SubmitAndWait(commands =>
        {
            VolumeLight.Transition(commands, VkImageLayout.General, VkPipelineStageFlags.TopOfPipeBit,
                VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
            var clear = new VkClearColorValue { Float32 = new Brutal.Numerics.float4(1f, 1f, 0f, 0f) };
            commands.ClearColorImage(VolumeLight.Image, VkImageLayout.General, &clear, [GpuVolume.Range(0, 1)]);
            Sync.Memory(commands, VkPipelineStageFlags.TransferBit,
                VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit,
                VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);
        });
        for (var slot = 0; slot < GpuContext.FramesInFlight; slot++) _sets.WriteSampled(slot, 4, VolumeLight.View, _volumeSampler, VkImageLayout.General);

        // v0.2 (Step 2b): the air glow grid, cleared to no glow, left in General (air_glow.comp writes it before anything reads it each frame).
        AirGlowGrid = new GpuVolume(gpu, AirGlow.Across, AirGlow.Down, AirGlow.Depth, VkFormat.R16G16B16A16SFloat,
            VkImageUsageFlags.StorageBit | VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit);
        gpu.SubmitAndWait(commands =>
        {
            AirGlowGrid.Transition(commands, VkImageLayout.General, VkPipelineStageFlags.TopOfPipeBit,
                VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
            var clear = new VkClearColorValue { Float32 = new Brutal.Numerics.float4(0f, 0f, 0f, 0f) };
            commands.ClearColorImage(AirGlowGrid.Image, VkImageLayout.General, &clear, [GpuVolume.Range(0, 1)]);
            Sync.Memory(commands, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.AllCommandsBit,
                VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);
        });
        for (var slot = 0; slot < GpuContext.FramesInFlight; slot++) _sets.WriteSampled(slot, AirGlowBinding(gpu.HasRays), AirGlowGrid.View, _linearSampler, VkImageLayout.General);

        // v0.3.8 (speed back): the cloud map, "not made" in every square until its first frame (the shaders then work the noise out themselves).
        CloudMapImage = new GpuImage(gpu, CloudMap.Size, CloudMap.Size, VkFormat.R32SFloat,
            VkImageUsageFlags.StorageBit | VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit);
        gpu.SubmitAndWait(commands =>
        {
            CloudMapImage.Transition(commands, VkImageLayout.General, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit,
                VkAccessFlags.None, VkAccessFlags.TransferWriteBit, discard: true);
            var notMade = new VkClearColorValue { Float32 = new Brutal.Numerics.float4(CloudMap.NotMade, CloudMap.NotMade, CloudMap.NotMade, CloudMap.NotMade) };
            commands.ClearColorImage(CloudMapImage.Image, VkImageLayout.General, &notMade, [CloudMapImage.FullRange]);
            Sync.Memory(commands, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.AllCommandsBit,
                VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);
        });
        _cloudSampler = gpu.Device.CreateSampler(new VkSamplerCreateInfo
        {
            MagFilter = VkFilter.Nearest, MinFilter = VkFilter.Nearest, MipmapMode = VkSamplerMipmapMode.Nearest,
            AddressModeU = VkSamplerAddressMode.Repeat, AddressModeV = VkSamplerAddressMode.Repeat, AddressModeW = VkSamplerAddressMode.Repeat,
            CompareOp = VkCompareOp.Never, MaxLod = 0f,
        }, null);
        for (var slot = 0; slot < GpuContext.FramesInFlight; slot++) _sets.WriteSampled(slot, CloudMapBinding(gpu.HasRays), CloudMapImage.View, _cloudSampler, VkImageLayout.General);

        // v0.3.8 (contract): the tracks' pictures start as 1x1 white (contact shadow: all lit), left in General, in every slot's set.
        _blank = new GpuImage(gpu, 1, 1, VkFormat.R8G8B8A8UNorm, VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit);
        gpu.SubmitAndWait(commands =>
        {
            _blank.Transition(commands, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit,
                VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
            var white = new VkClearColorValue { Float32 = new Brutal.Numerics.float4(1f, 1f, 1f, 1f) };
            commands.ClearColorImage(_blank.Image, VkImageLayout.TransferDstOptimal, &white, [_blank.FullRange]);
            _blank.Transition(commands, VkImageLayout.General, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.AllCommandsBit,
                VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit);
        });
        ContactShadowBinding = gpu.HasRays ? RaysContactShadowBinding : PlainContactShadowBinding;
        for (var slot = 0; slot < GpuContext.FramesInFlight; slot++)
        {
            _sets.WriteSampled(slot, ContactShadowBinding, _blank.View, _linearSampler, VkImageLayout.General);
            if (gpu.HasRays)
            {
                _sets.WriteSampled(slot, ShoreHistoryBinding, _blank.View, _linearSampler, VkImageLayout.General);
                _sets.WriteSampled(slot, ShoreDepthBinding, _blank.View, _linearSampler, VkImageLayout.General);
            }
        }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>What set 0 holds on a card with rays, in binding order (shaders/lighting.glsl and rt.glsl declare the same). Public for the checks.</summary>
    public static readonly Binding[] Bindings =
    [
        new Binding(VkDescriptorType.UniformBuffer),
        new Binding(VkDescriptorType.CombinedImageSampler),
        new Binding(VkDescriptorType.CombinedImageSampler),
        new Binding(VkDescriptorType.CombinedImageSampler),
        new Binding(VkDescriptorType.CombinedImageSampler),
        new Binding(VkDescriptorType.StorageBuffer), // v0.1.2 (lasers W2): bolt lights
        new Binding(VkDescriptorType.StorageBuffer), // and their grid
        // RT: 7 the scene rays trace against, 8 the traced bounce light, 9 the ray numbers, 10 colour and glow per instance (Render/Rt/RayScene.cs).
        new Binding(VkDescriptorType.AccelerationStructureKHR),
        new Binding(VkDescriptorType.CombinedImageSampler),
        new Binding(VkDescriptorType.UniformBuffer),
        new Binding(VkDescriptorType.StorageBuffer),
        new Binding(VkDescriptorType.CombinedImageSampler), // v0.2 (Step 2b): 11 the bolts' glow in the air (7 on a card without rays)
        new Binding(VkDescriptorType.CombinedImageSampler), // v0.3.8 (contract): 12 the contact shadow, light track (8 on a card without rays)
        new Binding(VkDescriptorType.CombinedImageSampler), // v0.3.8 (contract): 13 last frame's TAA history, shore track (rays only)
        new Binding(VkDescriptorType.CombinedImageSampler), // v0.3.8 (contract): 14 last frame's half depth, shore track (rays only)
        new Binding(VkDescriptorType.CombinedImageSampler), // v0.3.8 (speed back): 15 the clouds' noise round the camera (9 on a card without rays)
    ];

    /// <summary>v0.1.5: set 0 for the card: with rays all of <see cref="Bindings"/>; without, the first seven, as v0.1.4 (no acceleration structure, which such a card has no type for),
    /// then (v0.2) the air glow grid as binding 7, (v0.3.8) the contact shadow as binding 8 and the cloud map as binding 9. Public for the checks.</summary>
    public static Binding[] BindingsFor(bool rays) => rays ? Bindings
        : [.. Bindings[..PlainAirGlowBinding], Bindings[RaysAirGlowBinding], Bindings[RaysContactShadowBinding], Bindings[RaysCloudMapBinding]];
    /// <summary>How many bindings set 0 has on a card without rays.</summary>
    public const int PlainBindings = 10;
    /// <summary>v0.3.8 (speed back): where the cloud map is bound (lighting.glsl CLOUD_MAP_BINDING must match): last on either card.</summary>
    public const int RaysCloudMapBinding = 15, PlainCloudMapBinding = 9;
    public static int CloudMapBinding(bool rays) => rays ? RaysCloudMapBinding : PlainCloudMapBinding;
    /// <summary>v0.3.8 (contract): where the contact shadow is bound (lighting.glsl CONTACT_SHADOW_BINDING must match): after the air glow grid on either card.</summary>
    public const int RaysContactShadowBinding = 12, PlainContactShadowBinding = 8;
    /// <summary>v0.3.8 (contract): the shore track's two pictures, on a card with rays only (rt.glsl): last frame's TAA history and last frame's half depth.</summary>
    public const int ShoreHistoryBinding = 13, ShoreDepthBinding = 14;
    private const int PlainAirGlowBinding = 7;
    /// <summary>v0.2 (Step 2b): where the air glow grid is bound (lighting.glsl AIR_GLOW_BINDING must match): after the ray bindings, or after the bolts' grid on a card without rays.</summary>
    public const int RaysAirGlowBinding = 11;
    public static int AirGlowBinding(bool rays) => rays ? RaysAirGlowBinding : PlainAirGlowBinding;

    /// <summary>Points the set at the shadow cascades (read-only depth) and the AO image (General layout): a card without rays (v0.1.4).</summary>
    public void Bind(GpuImage shadowMap, GpuImage ambientOcclusion)
    {
        for (var slot = 0; slot < GpuContext.FramesInFlight; slot++)
        {
            _sets.WriteSampled(slot, 1, shadowMap.View, _compareSampler, VkImageLayout.DepthStencilReadOnlyOptimal);
            _sets.WriteSampled(slot, 2, shadowMap.View, _rawSampler, VkImageLayout.DepthStencilReadOnlyOptimal);
            _sets.WriteSampled(slot, 3, ambientOcclusion.View, _linearSampler, VkImageLayout.General);
        }
    }

    /// <summary>Points the set at the shadow cascades (read-only depth), the AO image (General layout), and (RT) the ray scene with the picture of its bounce light.</summary>
    public void Bind(GpuImage shadowMap, GpuImage ambientOcclusion, Rt.RayScene rays, GpuImage bounce, VkImageLayout bounceLayout)
    {
        for (var slot = 0; slot < GpuContext.FramesInFlight; slot++)
        {
            _sets.WriteAccelerationStructure(slot, 7, rays.Handle);
            _sets.WriteSampled(slot, 8, bounce.View, _linearSampler, bounceLayout);
            _sets.WriteUniform(slot, 9, rays.UniformBuffer, new ByteSize64(Rt.RayScene.UniformBytes));
            _sets.WriteBuffer(slot, 10, VkDescriptorType.StorageBuffer, rays.ColourBuffer, new ByteSize64(Rt.RayScene.ColourBytes));
            _sets.WriteSampled(slot, 1, shadowMap.View, _compareSampler, VkImageLayout.DepthStencilReadOnlyOptimal);
            _sets.WriteSampled(slot, 2, shadowMap.View, _rawSampler, VkImageLayout.DepthStencilReadOnlyOptimal);
            _sets.WriteSampled(slot, 3, ambientOcclusion.View, _linearSampler, VkImageLayout.General);
        }
    }

    /// <summary>v0.3.8 (contract): points one frame slot's set at a track's own picture: the contact shadow (<see cref="ContactShadowBinding"/>, light track) or,
    /// on a card with rays, <see cref="ShoreHistoryBinding"/> and <see cref="ShoreDepthBinding"/> (shore track). <paramref name="slot"/> is a GpuContext slot
    /// (0 .. FramesInFlight - 1): frames recorded into that slot read it. The picture must be in <paramref name="layout"/> whenever a frame reads it.
    /// It waits for the card (as every descriptor write does), so call it when the pictures are made or remade, not every frame.</summary>
    public void SetFrameImage(int binding, int slot, VkImageView view, VkSampler sampler, VkImageLayout layout = VkImageLayout.General)
    {
        if (binding != ContactShadowBinding && !(_gpu.HasRays && binding is ShoreHistoryBinding or ShoreDepthBinding))
            throw new ArgumentOutOfRangeException(nameof(binding), binding, "Set 0 has no track picture there on this card.");
        if ((uint)slot >= GpuContext.FramesInFlight)
            throw new ArgumentOutOfRangeException(nameof(slot), slot, "Not a frame slot.");
        _sets.WriteSampled(slot, binding, view, sampler, layout);
    }

    /// <summary>v0.3.8 (contract): a track's picture goes away: its slots show the 1x1 white again (call before destroying the picture).</summary>
    public void ClearFrameImage(int binding)
    {
        for (var slot = 0; slot < GpuContext.FramesInFlight; slot++) SetFrameImage(binding, slot, _blank.View, _linearSampler);
    }

    /// <summary>Writes this frame's constants (they reach the card at the frame's submit: UploadBuffer).</summary>
    public void Update(in FrameConstants constants)
    {
        Unsafe.Write(_constants.Data, constants);
        _constants.Flush(sizeof(FrameConstants));
    }

    public void Dispose()
    {
        // Safe after a failed constructor.
        _sets?.Dispose();
        _blank?.Dispose();
        Bolts?.Dispose();
        VolumeLight?.Dispose();
        AirGlowGrid?.Dispose();
        CloudMapImage?.Dispose();
        if (!_cloudSampler.IsNull()) _gpu.Device.DestroySampler(_cloudSampler, null);
        if (!_volumeSampler.IsNull()) _gpu.Device.DestroySampler(_volumeSampler, null);
        if (!_compareSampler.IsNull()) _gpu.Device.DestroySampler(_compareSampler, null);
        if (!_rawSampler.IsNull()) _gpu.Device.DestroySampler(_rawSampler, null);
        if (!_linearSampler.IsNull()) _gpu.Device.DestroySampler(_linearSampler, null);
        _constants?.Dispose();
    }
}

/// <summary>
/// v0.1.3 (perf, playtest 13: night ran at a third of day's frame rate). At night our lamps, headlamps and spotlight pools fill most of the 32 point lights, and every lit
/// pixel, grass blade corner, particle and drop of blood asked all of them. Each frame, once every part has given its lights: those that light nothing the camera sees
/// are dropped, and the rest are binned into <see cref="FrameLighting.PointTiles"/> x <see cref="FrameLighting.PointTiles"/> squares of the ground fitted round what
/// they reach, a bit per light, so a point asks only the lights that can reach it (lighting.glsl pointLightsAt). The light that falls anywhere is exactly as before.
/// Allocates nothing.
/// </summary>
public static class PointLightTiles
{
    /// <summary>Culls and bins this frame's point lights in <paramref name="c"/> (picture place) for the view <paramref name="viewProj"/>.</summary>
    public static void Bin(ref FrameConstants c, in Matrix4x4 viewProj)
    {
        Span<Vector4> planes = stackalloc Vector4[6]; MeshPass.FrustumPlanes(viewProj, planes);
        var n = Math.Clamp((int)c.Jitter.W, 0, FrameLighting.MaxPointLights); var kept = 0;
        for (var i = 0; i < n; i++)
        {
            var at = c.PointLights[i * 2]; if (!(at.W > 0) || !MeshPass.SphereVisible(planes, new Vector3(at.X, at.Y, at.Z), at.W + 2)) continue; // 2 m more: a grass blade lit at a corner just outside the view
            if (kept != i) { c.PointLights[kept * 2] = at; c.PointLights[kept * 2 + 1] = c.PointLights[i * 2 + 1]; }
            kept++;
        }
        c.Jitter.W = kept; Tiles(ref c, kept);
    }

    /// <summary>The grid round the kept lights' reach and each square's bits (also for the checks).</summary>
    public static void Tiles(ref FrameConstants c, int lights)
    {
        Span<uint> tiles = c.PointTiles; tiles.Clear(); const int side = FrameLighting.PointTiles;
        if (lights <= 0) { c.PointGrid = new Vector4(0, 0, 1, 1); return; }
        float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
        for (var i = 0; i < lights; i++) { var l = c.PointLights[i * 2]; x0 = MathF.Min(x0, l.X - l.W); x1 = MathF.Max(x1, l.X + l.W); z0 = MathF.Min(z0, l.Z - l.W); z1 = MathF.Max(z1, l.Z + l.W); }
        var size = MathF.Max(MathF.Max(x1 - x0, z1 - z0) / side * 1.0001f, 0.5f); c.PointGrid = new Vector4(x0, z0, size, 1);
        for (var i = 0; i < lights; i++)
        {
            var l = c.PointLights[i * 2]; var bit = 1u << i;
            int a0 = Cell(l.X - l.W, x0, size), a1 = Cell(l.X + l.W, x0, size), b0 = Cell(l.Z - l.W, z0, size), b1 = Cell(l.Z + l.W, z0, size);
            for (var b = b0; b <= b1; b++) for (var a = a0; a <= a1; a++)
            {
                // only squares the light's disc touches: the nearest point of the square within its reach
                float nx = Math.Clamp(l.X, x0 + a * size, x0 + (a + 1) * size), nz = Math.Clamp(l.Z, z0 + b * size, z0 + (b + 1) * size), dx = nx - l.X, dz = nz - l.Z;
                if (dx * dx + dz * dz <= l.W * l.W) tiles[b * side + a] |= bit;
            }
        }
        static int Cell(float v, float o, float size) => Math.Clamp((int)MathF.Floor((v - o) / size), 0, side - 1);
    }

    /// <summary>The bits of the lights that may reach <paramref name="p"/> (picture place): lighting.glsl pointLightsAt, in C# for the checks.</summary>
    public static uint At(in FrameConstants c, Vector3 p)
    {
        var g = c.PointGrid; if (g.W <= 0) return uint.MaxValue; int x = (int)MathF.Floor((p.X - g.X) / g.Z), z = (int)MathF.Floor((p.Z - g.Y) / g.Z);
        if (x < 0 || z < 0 || x >= FrameLighting.PointTiles || z >= FrameLighting.PointTiles) return 0; ReadOnlySpan<uint> tiles = c.PointTiles; return tiles[z * FrameLighting.PointTiles + x];
    }
}
