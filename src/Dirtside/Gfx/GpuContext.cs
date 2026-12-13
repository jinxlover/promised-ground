using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.GlfwApi;
using Brutal.Strings;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace Dirtside.Gfx;

/// <summary>The Vulkan 1.3 instance, device, graphics queue and memory allocator everything else draws with.</summary>
public sealed unsafe class GpuContext : IDisposable
{
    private const int ApiVersion = (int)VulkanHelpers.Api.VERSION_1_3;
    private static readonly long SubmitTimeoutNanoseconds = 30_000_000_000;

    // Static because the debug callback is a plain function pointer.
    private static int _validationErrors;

    private readonly VkDebugUtilsMessengerEXT _messenger;
    private readonly VkCommandPool _commandPool;
    private readonly CommandBuffer _commandBuffer; // one-off work (loading, read-backs): SubmitAndWait
    private readonly CommandBuffer _commandUploads; // its buffers' uploads
    private readonly VkFence _fence;
    // v0.2 (frames): two frames in flight. Frame N records into slot N % 2 and, before that, waits for the slot's last frame (N - 2).
    /// <summary>Frames the card may be working on while the processor prepares the next.</summary>
    public const int FramesInFlight = 2;
    private readonly CommandBuffer[] _frameCommands = new CommandBuffer[FramesInFlight], _frameUploads = new CommandBuffer[FramesInFlight], _frameShows = new CommandBuffer[FramesInFlight];
    private readonly VkFence[] _frameFences = new VkFence[FramesInFlight];
    private readonly bool[] _inFlight = new bool[FramesInFlight];
    private bool _begun;
    // v0.2 (frames, review): commands are being written: a frame's (SubmitFrame) or one-off work's (SubmitAndWait). Only then can something
    // being freed (Later) already have a use recorded that no submit has taken yet. A frame merely begun (BeginFrame) has recorded nothing.
    private bool _recordingFrame, _recordingOneOff;
    private readonly Uploads _uploads;
    // Frames handed to the card so far, the frame number each slot last took, and the last frame known finished (frames finish in order).
    private long _frames, _done; private readonly long[] _slotFrame = new long[FramesInFlight];
    private readonly Queue<(long After, Action Free)> _later = new();
    /// <summary>Times the processor had to wait for the card outside the frame's own turn (Settle with a frame on the card): each costs
    /// the overlap of that frame. A few at loading and when buffers grow are expected; one every frame is not.</summary>
    public int MidFrameWaits { get; private set; }
    /// <summary>v0.3.7 (pace, F19): the last of those waits: the tick and who asked ("" none yet).</summary>
    public string LastStall { get; private set; } = "";
    /// <summary>v0.3.7 (pace, F19): the bytes sent by each maker of buffers, top few (<see cref="Uploads.Top"/>).</summary>
    public string UploadTop(int most) => _uploads.Top(most, _frames);
    /// <summary>Frames handed to the card, and the bytes the processor's buffers sent to it at their submits (UploadBuffer), since the start.</summary>
    public long Frames => _frames;
    public long UploadedBytes { get; private set; }
    private bool _disposed;

    public Instance Instance { get; }
    public PhysicalDevice PhysicalDevice { get; }
    public DeviceEx Device { get; }
    public Queue Queue { get; }
    public int QueueFamily { get; }
    public VmaAllocator Allocator { get; }
    public string DeviceName { get; }
    public bool ValidationEnabled { get; }
    /// <summary>Synchronisation validation (hazards between GPU reads and writes) is on as well.</summary>
    public bool SyncValidationEnabled { get; }
    /// <summary>Synchronisation validation also covers shader accesses through descriptors (storage images, samplers).</summary>
    public bool ShaderAccessSyncValidation { get; }
    /// <summary>The window's surface (null handle for a headless context).</summary>
    public VkSurfaceKHR Surface { get; }

    private static bool LayerHasExtension(string name)
    {
        var layer = "VK_LAYER_KHRONOS_validation\0"u8;
        var count = Vulkan.EnumerateInstanceExtensionProperties_Count(layer);
        if (count <= 0)
            return false;
        var properties = new VkExtensionProperties[count];
        if (Vulkan.EnumerateInstanceExtensionProperties_Write(layer, properties) != VkResult.Success)
            return false;
        foreach (var p in properties)
        {
            var bytes = new ReadOnlySpan<byte>(p.ExtensionName, 256);
            var end = bytes.IndexOf((byte)0);
            if (System.Text.Encoding.ASCII.GetString(end < 0 ? bytes : bytes[..end]) == name)
                return true;
        }
        return false;
    }

    /// <summary>Validation errors reported since this context was created. Stays readable after Dispose.</summary>
    public int ValidationErrorCount => Volatile.Read(ref _validationErrors);

    /// <summary>Turn the Khronos validation layer on for contexts created from now on (when it is installed). Off by
    /// default: Program sets it from --validate or DIRTSIDE_VALIDATE=1, so a layer registered on this PC later can
    /// never slow down or stop a normal run.</summary>
    public static bool ValidationRequested { get; set; }

    /// <summary>Creates a context with no window and no surface. Validation is on when requested and installed.</summary>
    public static GpuContext CreateHeadless() => new(null);

    /// <summary>Creates a context that can also present to <paramref name="window"/> (GLFW must be initialised).</summary>
    public static GpuContext CreateForWindow(GlfwWindow window) => new(window);

    /// <summary>For tests of what the player is told: "novulkan", "old", "feature"; "noray": a card that cannot trace rays, lit plainly (Play/PlaySmoke.cs, --pretend).
    /// v0.3.3 (v033-perf 2d): "norate": a card that cannot shade by a rate image (every pixel of the ground shaded, as before).</summary>
    public static string Pretend { get; set; } = "";
    /// <summary>The card shares the PC's memory (a processor's own graphics).</summary>
    public bool Shared { get; }
    /// <summary>v0.1.5: the card can trace rays (ray queries and acceleration structures), so the game lights with rays; without, it lights as v0.1.4 did
    /// (shadow cascades, SSAO, the two-colour sky). Picked once, by the card, when the context is made; <see cref="Pretend"/> "noray" says it cannot.</summary>
    public bool HasRays { get; }
    /// <summary>RT: what the start of an acceleration structure's scratch space must be rounded up to (bytes).</summary>
    public ulong ScratchAlignment { get; } = 128;
    /// <summary>The longest side a 3D image may have. NVIDIA's newer cards: 16384, others 2048 to 8192.</summary>
    public int Longest3D { get; }

    /// <summary>The card's own memory, as Windows shares it out now: what this game holds, what it may hold, and what the card has. Bytes.</summary>
    public (long Held, long Allowed, long Has) Memory() => MemoryOf(PhysicalDevice, Shared);

    private static (long Held, long Allowed, long Has) MemoryOf(PhysicalDevice card, bool shared)
    {
        var budget = new VkPhysicalDeviceMemoryBudgetPropertiesEXT(); var asked = card.SupportsExtension("VK_EXT_memory_budget"u8); var p = new VkPhysicalDeviceMemoryProperties2 { Next = asked ? &budget : null }; card.GetMemoryProperties2(ref p);
        long held = 0, allowed = 0, has = 0; var heaps = new ReadOnlySpan<VkMemoryHeap>(&p.MemoryProperties.MemoryHeaps, p.MemoryProperties.MemoryHeapCount); var may = new ReadOnlySpan<ulong>(&budget.HeapBudget, 16); var used = new ReadOnlySpan<ulong>(&budget.HeapUsage, 16);
        for (var i = 0; i < heaps.Length; i++)
        {
            if (!shared && (heaps[i].Flags & VkMemoryHeapFlags.DeviceLocalBit) == 0) continue; var size = (long)heaps[i].Size.Value; if (!shared && size < 600L << 20) continue; // the small window the processor writes through
            has += size; held += asked ? (long)used[i] : 0; allowed += asked ? Math.Min((long)may[i], size) : size * 8 / 10;
        }
        return (held, allowed, has);
    }

    /// <summary>The instance is there but the rest can't be made: nothing may stay behind, the player is told after this.</summary>
    private static Exception Refuse(Instance instance, VkSurfaceKHR surface, Exception e) { if (!surface.IsNull()) instance.DestroySurfaceKHR(surface, null); instance.Dispose(); return e; }

    private GpuContext(GlfwWindow? window)
    {
        if (Pretend == "novulkan" || !NativeLibrary.TryLoad("vulkan-1.dll", out _) && OperatingSystem.IsWindows())
            throw new PlainTrouble("This PC has no Vulkan, which the game draws with.\n\n" + PlainTrouble.Driver, "vulkan-1.dll could not be loaded");
        _validationErrors = 0;
        ValidationEnabled = ValidationRequested && VulkanHelpers.Validation.IsSupported;

        var extensions = new HashSet<string>();
        VulkanHelpers.AddPlatformRequiredExtensions(extensions);
        if (window is not null)
        {
            var glfwExtensions = Glfw.GetRequiredInstanceExtensions(out var glfwExtensionCount);
            if (glfwExtensions == null)
                throw new PlainTrouble("The graphics driver of this PC cannot show the game in a window.\n\n" + PlainTrouble.Driver, "GLFW found no Vulkan surface extensions");
            for (var i = 0; i < glfwExtensionCount; i++)
                extensions.Add(Utf8.GetString(glfwExtensions[i]));
        }
        var layers = new HashSet<string>();
        if (ValidationEnabled)
        {
            VulkanHelpers.AddValidationLayers(layers);
            extensions.Add(VK.EXT_DEBUG_UTILS_EXTENSION_NAME);
        }

        // Synchronisation validation is switched on here, not by environment variables (which layer builds read
        // differently). With VK_EXT_layer_settings it also checks shader reads and writes through descriptors
        // (syncval_shader_accesses_heuristic): without that, layer 1.4.341 misses every compute/storage-image hazard,
        // which is how a missing barrier went unreported in task 8's first pass. Fallback: VkValidationFeaturesEXT
        // (sync validation without descriptor accesses).
        var hasSettings = ValidationEnabled && LayerHasExtension("VK_EXT_layer_settings");
        var hasFeatures = ValidationEnabled && LayerHasExtension(VK.EXT_VALIDATION_FEATURES_EXTENSION_NAME);
        SyncValidationEnabled = hasSettings || hasFeatures;
        ShaderAccessSyncValidation = hasSettings;
        var enables = stackalloc VkValidationFeatureEnableEXT[] { VkValidationFeatureEnableEXT.SynchronizationValidationEXT };
        var validationFeatures = new VkValidationFeaturesEXT { EnabledValidationFeatureCount = 1, EnabledValidationFeatures = enables };
        var layerName = "VK_LAYER_KHRONOS_validation\0"u8;
        var syncName = "validate_sync\0"u8;
        var heuristicName = "syncval_shader_accesses_heuristic\0"u8;
        var on = stackalloc uint[] { 1u };
        var settings = stackalloc VkLayerSettingEXT[2];
        fixed (byte* pLayer = layerName, pSync = syncName, pHeuristic = heuristicName)
        {
            settings[0] = new VkLayerSettingEXT { LayerName = pLayer, SettingName = pSync, Type = VkLayerSettingTypeEXT.Bool32EXT, ValueCount = 1, Values = on };
            settings[1] = new VkLayerSettingEXT { LayerName = pLayer, SettingName = pHeuristic, Type = VkLayerSettingTypeEXT.Bool32EXT, ValueCount = 1, Values = on };
        }
        var layerSettings = new VkLayerSettingsCreateInfoEXT { SettingCount = 2, Settings = settings };
        void* chain = null;
        if (hasSettings)
        {
            extensions.Add("VK_EXT_layer_settings");
            chain = &layerSettings;
        }
        else if (hasFeatures)
        {
            extensions.Add(VK.EXT_VALIDATION_FEATURES_EXTENSION_NAME);
            chain = &validationFeatures;
        }

        var messengerInfo = new VkDebugUtilsMessengerCreateInfoEXT
        {
            Next = chain,
            MessageSeverity = VkDebugUtilsMessageSeverityFlagsEXT.ErrorBitEXT
                | VkDebugUtilsMessageSeverityFlagsEXT.WarningBitEXT,
            MessageType = VkDebugUtilsMessageTypeFlagsEXT.GeneralBitEXT
                | VkDebugUtilsMessageTypeFlagsEXT.ValidationBitEXT
                | VkDebugUtilsMessageTypeFlagsEXT.PerformanceBitEXT,
            PfnUserCallback = new PfnVkDebugUtilsMessengerCallbackEXT(&OnDebugMessage),
        };

        Instance = Vulkan.CreateInstance(
            new Instance.CreateInfo
            {
                AppInfo = new VkApplicationInfo { ApiVersion = ApiVersion },
                Flags = VulkanHelpers.GetPlatformRequiredInstanceCreateFlags(),
                EnabledExtensions = extensions,
                EnabledLayers = layers,
                // Also reports problems with creating and destroying the instance itself.
                Next = ValidationEnabled ? &messengerInfo : null,
            }
        );
        if (ValidationEnabled)
        {
            messengerInfo.Next = null; // the validation features belong to instance creation only
            _messenger = Instance.CreateDebugUtilsMessengerEXT(messengerInfo, null);
        }

        if (window is not null)
        {
            if (Glfw.CreateWindowSurface(Instance.VkHandle, window, out var surfaceHandle) != (int)VkResult.Success)
                throw Refuse(Instance, default, new PlainTrouble("The graphics driver of this PC cannot show the game in a window.\n\n" + PlainTrouble.Driver, "no Vulkan surface could be created for the window"));
            Surface = new VkSurfaceKHR((nint)surfaceHandle);
        }

        try { (PhysicalDevice, QueueFamily, DeviceName, HasRays) = PickDevice(Instance, Surface); }
        catch (Exception e) when (_messenger.IsNull()) { throw Refuse(Instance, Surface, e); }
        var about = PhysicalDevice.GetProperties(); Shared = about.DeviceType != VkPhysicalDeviceType.DiscreteGpu; Longest3D = about.Limits.MaxImageDimension3D;
        if (int.TryParse(Environment.GetEnvironmentVariable("DIRTSIDE_3D_LIMIT"), out var less)) Longest3D = Math.Min(Longest3D, less); // as another card would have it

        var deviceExtensions = new HashSet<string>();
        if (window is not null)
            VulkanHelpers.AddSwapchainExtensions(deviceExtensions);
        VulkanHelpers.AddMandatoryIfSupportedDeviceExtensions(deviceExtensions, PhysicalDevice);
        // RT: the ray extensions only on a card that has them (HasRays); a card without is made as v0.1.4 made it.
        foreach (var name in DeviceExtensionsFor(HasRays))
            deviceExtensions.Add(name);
        if (HasRays)
        {
            var accelProperties = new VkPhysicalDeviceAccelerationStructurePropertiesKHR();
            var properties2 = new VkPhysicalDeviceProperties2 { Next = &accelProperties };
            PhysicalDevice.GetProperties2(ref properties2);
            ScratchAlignment = Math.Max(1u, (ulong)accelProperties.MinAccelerationStructureScratchOffsetAlignment);
        }

        // v0.3.3 (v033-perf 2d): a card that can shade by a rate image (VK_KHR_fragment_shading_rate, its attachment rate, an R8_UINT image it can write from a compute
        // shader and read as the rate) shades the far ground once per 2x2 pixels (Ground/GroundRate.cs). Chosen by the card, never by the player; "norate" pretends it can't.
        var (rateTexel, rateExtended, rateFour) = RateSupport(PhysicalDevice); RateTexel = rateTexel; RateFour = rateFour;
        if (RateTexel > 0) deviceExtensions.Add(RateExtension);
        var rateFeatures = new VkPhysicalDeviceFragmentShadingRateFeaturesKHR { AttachmentFragmentShadingRate = true };

        var priority = 1.0f;
        // RT: structs made with `new T { }` so BRUTAL sets sType. 13 -> 12 (buffer addresses) -> acceleration structures -> ray queries.
        // Terminate and demote are what `discard` becomes at SPIR-V 1.6 (Gfx/ShaderLoader.cs).
        var rayQuery = new VkPhysicalDeviceRayQueryFeaturesKHR { RayQuery = true };
        var accel = new VkPhysicalDeviceAccelerationStructureFeaturesKHR { AccelerationStructure = true, Next = &rayQuery };
        var features12 = new VkPhysicalDeviceVulkan12Features { BufferDeviceAddress = true, Next = &accel };
        // Without rays: only dynamic rendering, as v0.1.4 (its shaders are SPIR-V 1.0, where discard is a plain kill).
        var features13 = HasRays ? new VkPhysicalDeviceVulkan13Features { DynamicRendering = true, ShaderTerminateInvocation = true, ShaderDemoteToHelperInvocation = true, Next = &features12 }
            : new VkPhysicalDeviceVulkan13Features { DynamicRendering = true };
        // Anisotropic filtering keeps ground textures sharp at the camera's grazing angles.
        // Fragment stores: the particles write what TAA should know about each pixel (SceneTargets.Particles).
        var features = new VkPhysicalDeviceFeatures { SamplerAnisotropy = true, FragmentStoresAndAtomics = true, ShaderStorageImageExtendedFormats = RateTexel > 0 && rateExtended };
        if (RateTexel > 0) rateFeatures.Next = &features13; // v0.3.3 (v033-perf 2d)
        Device = PhysicalDevice.CreateDevice(
            new DeviceEx.CreateInfo
            {
                Features = &features,
                Extensions = deviceExtensions,
                QueueCreateInfos =
                [
                    new VkDeviceQueueCreateInfo
                    {
                        QueueFamilyIndex = QueueFamily,
                        QueueCount = 1,
                        QueuePriorities = &priority,
                    },
                ],
                Next = RateTexel > 0 ? &rateFeatures : &features13,
            }
        );
        Queue = Device.GetQueue(QueueFamily, 0);
        if (RateTexel > 0) Console.WriteLine($"Card: the far ground is shaded by a rate image ({RateTexel}x{RateTexel} pixels a texel)");

        Allocator = Device.CreateVmaAllocator(
            new VmaAllocatorCreateInfo
            {
                Instance = Instance,
                PhysicalDevice = PhysicalDevice,
                Device = Device,
                VulkanApiVersion = (uint)ApiVersion,
                Flags = HasRays ? VmaAllocatorCreateFlags.BufferDeviceAddressBit : VmaAllocatorCreateFlags.None, // RT: acceleration structure inputs are found by address
            }
        );

        _commandPool = Device.CreateCommandPool(
            new VkCommandPoolCreateInfo
            {
                QueueFamilyIndex = QueueFamily,
                Flags = VkCommandPoolCreateFlags.ResetCommandBufferBit,
            },
            null
        );
        _commandBuffer = Device.AllocateCommandBuffer(
            new VkCommandBufferAllocateInfo { CommandPool = _commandPool, Level = VkCommandBufferLevel.Primary }
        );
        _commandUploads = Device.AllocateCommandBuffer(new VkCommandBufferAllocateInfo { CommandPool = _commandPool, Level = VkCommandBufferLevel.Primary });
        _fence = Device.CreateFence(VkFenceCreateFlags.None, null);
        for (var i = 0; i < FramesInFlight; i++)
        {
            _frameCommands[i] = Device.AllocateCommandBuffer(new VkCommandBufferAllocateInfo { CommandPool = _commandPool, Level = VkCommandBufferLevel.Primary });
            _frameUploads[i] = Device.AllocateCommandBuffer(new VkCommandBufferAllocateInfo { CommandPool = _commandPool, Level = VkCommandBufferLevel.Primary });
            _frameShows[i] = Device.AllocateCommandBuffer(new VkCommandBufferAllocateInfo { CommandPool = _commandPool, Level = VkCommandBufferLevel.Primary }); // v0.3.11 (card)
            _frameFences[i] = Device.CreateFence(VkFenceCreateFlags.None, null);
        }
        _uploads = new Uploads(this);

        var memory = Memory(); Console.WriteLine(FormattableString.Invariant($"GPU: {DeviceName}{(Shared ? " (shares the PC's memory)" : "")}, Vulkan {Version((uint)about.ApiVersion)}, driver {about.DriverVersion:X}, {memory.Has >> 20} MB, free for us now {memory.Allowed - memory.Held >> 20} MB, 3D images up to {Longest3D}, ray queries {(HasRays ? "on" : "off: plain lighting")}"));
        Console.WriteLine(ValidationEnabled
            ? $"Vulkan validation: on (synchronization validation {(ShaderAccessSyncValidation ? "on, including shader accesses" : SyncValidationEnabled ? "on, WITHOUT shader accesses" : "NOT available")})"
            : ValidationRequested
                ? "Vulkan validation: off (asked for, but the Khronos validation layer is not installed; see README)"
                : "Vulkan validation: off (turn on with --validate or DIRTSIDE_VALIDATE=1)");
    }

    /// <summary>v0.3.11 (load): model pictures that stay on the card between two battles.</summary>
    public CardKeep Kept { get; } = new();
    /// <summary>Called right after a frame is handed to the card (<see cref="SubmitFrame"/>): the moment to step the simulation beside it.</summary>
    public Action? WhileWaiting { get; set; }
    /// <summary>Milliseconds spent so far writing commands, and waiting for the card (for a frame slot to come free, or for one-off work).</summary>
    public double RecordMs { get; private set; }
    public double WaitMs { get; private set; }
    /// <summary>v0.2 (frames): the frame slot (0 or 1) the next frame records into. Per-frame copies (the timer's queries, the swapchain's
    /// acquire semaphores, the upload space) are picked by it.</summary>
    public int Slot { get; private set; }
    /// <summary>After <see cref="BeginFrame"/>: the slot has held a frame before, which has finished on the card (its results may be read).</summary>
    public bool SlotHadFrame { get; private set; }
    /// <summary>Buffers the processor writes (<see cref="UploadBuffer"/>) whose new contents go to the card at the next submit.</summary>
    internal Uploads Pending => _uploads;

    /// <summary>
    /// v0.2 (frames): readies the next frame's slot: waits until the card has finished the frame that last used it (frame N - 2), so its
    /// command buffers, its upload space and its queries are free. Called by <see cref="SubmitFrame"/> if nobody did earlier; the
    /// swapchain calls it before acquiring (its semaphore is the slot's). Does nothing the second time in a frame.
    /// </summary>
    public void BeginFrame()
    {
        if (_begun) return;
        var began = System.Diagnostics.Stopwatch.GetTimestamp();
        SlotHadFrame = _slotFrame[Slot] > 0;
        WaitSlot(Slot);
        _begun = true;
        WaitMs += System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
    }

    private void WaitSlot(int slot)
    {
        if (!_inFlight[slot]) return;
        var result = Device.WaitForFence(_frameFences[slot], checked((nint)SubmitTimeoutNanoseconds));
        if (result != VkResult.Success)
            throw new InvalidOperationException($"The GPU did not finish the submitted work: {result}");
        _inFlight[slot] = false; _done = Math.Max(_done, _slotFrame[slot]);
        while (_later.Count > 0 && _later.Peek().After <= _done) _later.Dequeue().Free();
    }

    private bool AnyInFlight { get { foreach (var f in _inFlight) if (f) return true; return false; } }

    /// <summary>v0.2 (frames): runs <paramref name="free"/> (destroying something the card may still read) once every frame handed to the card
    /// so far has finished, and the commands being written now too if any are (they may hold a use already), without waiting for it now.
    /// With nothing on the card and nothing being written it runs at once (a battle torn down frees its card memory before the next loads).</summary>
    public void Later(Action free)
    {
        if (_recordingFrame || _recordingOneOff) { _later.Enqueue((_frames + 1, free)); return; }
        if (!AnyInFlight) { free(); return; }
        _later.Enqueue((_frames, free));
    }

    /// <summary>v0.2 (frames, review): with nothing on the card and no commands being written, nothing queued by <see cref="Later"/> can be in use.</summary>
    private void FreeAllLater()
    {
        if (_recordingFrame || _recordingOneOff || AnyInFlight) return;
        while (_later.Count > 0) _later.Dequeue().Free();
    }

    /// <summary>v0.2 (frames): waits until the card has finished every frame handed to it. Needed before anything a frame may still use is
    /// destroyed or re-pointed (descriptor writes, buffers that grow, teardown) and before the processor reads what a frame wrote.</summary>
    /// <remarks>v0.3.7 (pace, F19): each wait with a frame on the card is logged with the tick and who asked (the compiler fills in the caller), the first 200 of them; the last is kept for the state line.</remarks>
    public void Settle([System.Runtime.CompilerServices.CallerFilePath] string file = "", [System.Runtime.CompilerServices.CallerMemberName] string member = "")
    {
        if (AnyInFlight) { MidFrameWaits++; LastStall = $"tick {GameLog.Tick}, {System.IO.Path.GetFileNameWithoutExtension(file)}.{member}"; if (MidFrameWaits <= 200) GameLog.Say(Area.Graphics, $"Waited for the card outside a frame's turn ({MidFrameWaits}): {LastStall}"); }
        for (var i = 0; i < FramesInFlight; i++)
            WaitSlot(i);
        FreeAllLater();
    }

    /// <summary>
    /// v0.2 (frames): records one frame into the slot's command buffer and hands it to the card without waiting. The buffers the processor
    /// wrote for it (<see cref="UploadBuffer"/>) are copied to the card first, in the same submit, behind a barrier that also keeps this
    /// frame's work from starting before the last frame's is done. <paramref name="sync"/> ties the submit to a swapchain image.
    /// v0.3.11 (card): <paramref name="show"/> is what touches that image (the finished picture copied into the window, the panels over it), in commands of its own, and
    /// only they wait for the image. Before, the whole frame could wait: the stage named is transfer, and the frame's first copies and clears are that stage. Then the card
    /// stands idle until the screen gives an image back and only then begins the picture, and a picture a little over one refresh takes two. (Read, not measured.)
    /// Now the picture is drawn meanwhile. Without a sync it is recorded after the rest, as before.
    /// </summary>
    public void SubmitFrame(Action<CommandBuffer> record, PresentSync? sync, Action<CommandBuffer>? show = null)
    {
        BeginFrame();
        var began = System.Diagnostics.Stopwatch.GetTimestamp();
        var commands = _frameCommands[Slot];
        commands.Reset();
        commands.Begin(VkCommandBufferUsageFlags.OneTimeSubmitBit);
        _recordingFrame = true;
        record(commands);
        var shows = sync is not null && show is not null;
        if (!shows) show?.Invoke(commands);
        commands.End();
        var last = _frameShows[Slot];
        if (shows)
        {
            last.Reset();
            last.Begin(VkCommandBufferUsageFlags.OneTimeSubmitBit);
            show!(last);
            last.End();
        }
        var uploads = _frameUploads[Slot];
        _uploads.Record(uploads, Slot); UploadedBytes += _uploads.LastBytes;

        Device.ResetFences([_frameFences[Slot]]);
        if (sync is { } s)
        {
            // v0.2 (frames, review): the uploads are a batch of their own with no wait, so the copies (Transfer work, and the barrier after
            // them) do not wait for a swapchain image; only the frame's own commands do. One vkQueueSubmit, in order.
            var uploadHandle = uploads.Handle; var commandHandle = commands.Handle; var wait = s.Wait; var stage = s.WaitStage; var signal = s.Signal;
            // v0.3.11 (card): the picture itself waits for no image either: only the commands that show it do. The fence still stands for all of them.
            var batches = stackalloc VkSubmitInfo[3]; var n = 0; var lastHandle = shows ? last.Handle : commandHandle;
            batches[n++] = new VkSubmitInfo { CommandBufferCount = 1, CommandBuffers = &uploadHandle };
            if (shows) batches[n++] = new VkSubmitInfo { CommandBufferCount = 1, CommandBuffers = &commandHandle };
            batches[n++] = new VkSubmitInfo { WaitSemaphoreCount = 1, WaitSemaphores = &wait, WaitDstStageMask = &stage, CommandBufferCount = 1, CommandBuffers = &lastHandle, SignalSemaphoreCount = 1, SignalSemaphores = &signal };
            Queue.Submit(new Span<VkSubmitInfo>(batches, n), _frameFences[Slot]);
        }
        else
            Queue.Submit([], [], [uploads, commands], [], _frameFences[Slot]);
        _inFlight[Slot] = true; _slotFrame[Slot] = ++_frames;
        _recordingFrame = false;
        Slot = (Slot + 1) % FramesInFlight;
        _begun = false;
        RecordMs += System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
        WhileWaiting?.Invoke();
    }

    // v0.3.11 (card): one-off work handed over with the next submit instead of waited for (Soon).
    private readonly List<(Action<CommandBuffer> Record, Action After)> _soon = []; private long _soonBytes;
    /// <summary>The most bytes <see cref="Soon"/> keeps waiting for the next submit; more than that (loading) is done at once, so it never piles up. Above one lot of ray meshes
    /// with its whole scratch block (<see cref="Blas.ScratchBlock"/>, 32 MB): a kind of body first seen in a war brings some 200 posed meshes at once.</summary>
    private const long MostSoon = 48L << 20;

    /// <summary>
    /// v0.3.11 (card): one-off work that fills something new (a model first seen in the middle of a war: its points, its ray meshes). With a frame on the card it is recorded
    /// at the front of the next submit, after that submit's uploads and before everything that frame draws, so whatever is submitted from now on sees it done, and nobody
    /// waits: before, the processor stood until the card had finished both frames it held, once for the first buffer and once more for each after it.
    /// With nothing on the card, or much waiting already (loading), it is done and waited for at once, as it was.
    /// </summary>
    /// <param name="bytes">Roughly how much memory the work keeps until it is done.</param>
    /// <param name="after">Frees what only the work needed; called once the card has finished it.</param>
    /// <param name="file">Filled in by the compiler, with <paramref name="member"/>: who asked, for the log when it has to wait after all.</param>
    public void Soon(long bytes, Action<CommandBuffer> record, Action after, [CallerFilePath] string file = "", [CallerMemberName] string member = "")
    {
        if (!AnyInFlight || _recordingFrame || _recordingOneOff || _soonBytes + bytes > MostSoon)
        {
            try { SubmitAndWait(record, null, file, member); } finally { after(); }
            return;
        }
        _soon.Add((record, after)); _soonBytes += bytes;
    }

    /// <summary>v0.3.11 (card): what <see cref="Soon"/> still holds is done now. Before anything it may fill is thrown away.</summary>
    public void FinishSoon([CallerFilePath] string file = "", [CallerMemberName] string member = "") { if (_soon.Count > 0 && !_recordingFrame && !_recordingOneOff) SubmitAndWait(_ => { }, null, file, member); }

    /// <summary>The waiting work into the submit's first commands (<see cref="Uploads.Record"/>, after its copies). What it needed goes when that submit has finished.</summary>
    internal void RecordSoon(CommandBuffer commands)
    {
        if (_soon.Count == 0) return;
        foreach (var (record, after) in _soon) { record(commands); Later(after); }
        _soon.Clear(); _soonBytes = 0;
        Sync.Memory(commands, VkPipelineStageFlags.AllCommandsBit, VkPipelineStageFlags.AllCommandsBit, VkAccessFlags.MemoryWriteBit, VkAccessFlags.MemoryReadBit | VkAccessFlags.MemoryWriteBit);
    }

    /// <summary>Records one-off commands (loading, uploads, read-backs), submits them and blocks until the GPU has finished them. Every
    /// frame still on the card is finished first, so the work may touch anything a frame uses.</summary>
    /// <remarks>v0.3.11 (card): who asked is in the log when it holds up a frame (<see cref="Settle"/>); it said only "SubmitAndWait".</remarks>
    public void SubmitAndWait(Action<CommandBuffer> record, [CallerFilePath] string file = "", [CallerMemberName] string member = "") => SubmitAndWait(record, null, file, member);

    /// <summary>
    /// Same as <see cref="SubmitAndWait(Action{CommandBuffer})"/>, but the submit also waits for
    /// <see cref="PresentSync.Wait"/> (a swapchain image being ready) and signals <see cref="PresentSync.Signal"/>
    /// (the image may be presented).
    /// </summary>
    public void SubmitAndWait(Action<CommandBuffer> record, PresentSync? sync, [CallerFilePath] string file = "", [CallerMemberName] string member = "")
    {
        var began = System.Diagnostics.Stopwatch.GetTimestamp();
        Settle(file, member); // v0.2 (frames): one-off work never runs beside a frame, and its upload space is the current slot's (free once settled)
        _commandBuffer.Reset();
        _commandBuffer.Begin(VkCommandBufferUsageFlags.OneTimeSubmitBit);
        _recordingOneOff = true;
        record(_commandBuffer);
        _commandBuffer.End();
        _uploads.Record(_commandUploads, Slot);

        Device.ResetFences([_fence]);
        if (sync is { } s)
            Queue.Submit([s.Wait], [s.WaitStage], [_commandUploads, _commandBuffer], [s.Signal], _fence);
        else
            Queue.Submit([], [], [_commandUploads, _commandBuffer], [], _fence);
        RecordMs += System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds; began = System.Diagnostics.Stopwatch.GetTimestamp();
        var result = Device.WaitForFence(_fence, checked((nint)SubmitTimeoutNanoseconds));
        if (result != VkResult.Success)
            throw new InvalidOperationException($"The GPU did not finish the submitted work: {result}");
        _uploads.Trim(Slot); // a big load-time upload does not keep its space
        _recordingOneOff = false; FreeAllLater(); // the one-off work is done and nothing else is on the card (settled above)
        WaitMs += System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        try
        {
            Device.WaitIdle();
        }
        catch (Exception e)
        {
            // A lost device: keep tearing down so the error that caused it is the one reported.
            Console.Error.WriteLine($"GPU teardown: {e.Message}");
        }
        foreach (var (_, after) in _soon) after(); // v0.3.11 (card): never recorded: only what it needed is freed
        _soon.Clear();
        while (_later.Count > 0) _later.Dequeue().Free();
        _uploads.Dispose();
        Kept.Clear(); // v0.3.11 (load)
        Device.DestroyFence(_fence, null);
        foreach (var f in _frameFences) if (!f.IsNull()) Device.DestroyFence(f, null);
        Device.DestroyCommandPool(_commandPool, null);
        Device.DestroyVmaAllocator(Allocator);
        Device.Dispose();
        if (!Surface.IsNull())
            Instance.DestroySurfaceKHR(Surface, null);
        if (ValidationEnabled)
            Instance.DestroyDebugUtilsMessengerEXT(_messenger, null);
        Instance.Dispose();
    }

    private static string Version(uint v) => $"{v >> 22 & 0x7F}.{v >> 12 & 0x3FF}.{v & 0xFFF}";

    /// <summary>The best card that can do all the game needs: a card of its own before the processor's graphics, then the one with more memory. Says in the log what was found and what was missing.
    /// v0.1.5: whether it can trace rays is not something it must have: a card without is lit as v0.1.4 lit. Of two cards of the same kind, the one with rays first.</summary>
    private static (PhysicalDevice, int, string, bool) PickDevice(Instance instance, VkSurfaceKHR surface)
    {
        (PhysicalDevice, int, string, bool)? best = null; (int, int, long) worth = default; var found = new List<string>(); var lacking = false; var names = new List<string>();
        foreach (var candidate in instance.PhysicalDevices)
        {
            var properties = candidate.GetProperties(); var name = Utf8.GetString(properties.DeviceName); var family = candidate.FindQueueFamily(VkQueueFlags.GraphicsBit); var missing = new List<string>();
            // A processor that only acts as a card, and Windows' translation layer, are far too slow.
            var acted = properties.DeviceType == VkPhysicalDeviceType.Cpu || name.Contains("Direct3D12");
            if ((uint)properties.ApiVersion < (uint)ApiVersion || Pretend == "old") missing.Add($"Vulkan 1.3 (it has {Version((uint)properties.ApiVersion)})");
            else
            {
                var f13 = new VkPhysicalDeviceVulkan13Features(); var f = new VkPhysicalDeviceFeatures2 { Next = &f13 }; candidate.GetFeatures2(ref f);
                if (!f13.DynamicRendering) missing.Add("dynamicRendering"); if (!f.Features.SamplerAnisotropy || Pretend == "feature") missing.Add("samplerAnisotropy"); if (!f.Features.FragmentStoresAndAtomics) missing.Add("fragmentStoresAndAtomics");
                if (family < 0) missing.Add("a graphics queue"); else if (!surface.IsNull() && (!candidate.SupportsExtension("VK_KHR_swapchain"u8) || !candidate.GetSurfaceSupportKHR(family, surface))) missing.Add("showing pictures in a window");
            }
            var rays = !acted && missing.Count == 0 && !LacksRays(candidate);
            found.Add($"{name} ({properties.DeviceType}): {Verdict(acted, missing, rays)}"); Console.WriteLine("Card found: " + found[^1]);
            if (acted) continue; names.Add(name); if (missing.Count > 0) { lacking |= (uint)properties.ApiVersion >= (uint)ApiVersion && Pretend != "old"; continue; }
            var now = (properties.DeviceType == VkPhysicalDeviceType.DiscreteGpu ? 2 : 1, rays ? 1 : 0, MemoryOf(candidate, false).Has); if (best is null || now.CompareTo(worth) > 0) (best, worth) = ((candidate, family, name, rays), now);
        }
        if (best is { } b) return b; var list = string.Join(" and ", names.Distinct()); var detail = found.Count == 0 ? "Vulkan found no cards" : string.Join("; ", found);
        throw new PlainTrouble(names.Count == 0 ? "The game found no graphics card it can use.\n\n" + PlainTrouble.Driver
            : lacking ? $"The graphics card in this PC ({list}) cannot do something the game needs. The log says what.\n\n" + PlainTrouble.Driver
            : $"The graphics card in this PC ({list}), or its driver, is too old for the game. It needs Vulkan 1.3.\n\n" + PlainTrouble.Driver + "\n\nIf it still says this with the newest driver, the card is too old.", detail);
    }

    /// <summary>What the log says about one card: whether it traces rays or is lit plainly. Public for the checks.</summary>
    public static string Verdict(bool acted, IReadOnlyList<string> missing, bool rays) => acted ? "not a real card" : missing.Count == 0 ? rays ? "good, ray queries" : "good, no ray queries (plain lighting)" : "lacks " + string.Join(", ", missing);

    /// <summary>v0.3.3 (v033-perf 2d): the device extension for shading at a rate.</summary>
    public const string RateExtension = "VK_KHR_fragment_shading_rate";
    /// <summary>v0.3.3 (v033-perf 2d): pixels a side one texel of a shading-rate image covers (16 where the card allows it), or 0: the card shades every pixel (Ground/GroundRate.cs).</summary>
    public int RateTexel { get; }
    /// <summary>v0.3.8 (speed, G06): the card also shades once per 4x4 pixels (listed among its shading rates), so the farthest ground may (Render/GroundRate.cs). Else 2x2 is the coarsest:
    /// a hardware fallback, not a setting.</summary>
    public bool RateFour { get; }

    /// <summary>v0.3.3 (v033-perf 2d): whether the card can shade by a rate image: the extension, its attachment rate, 2x2 among its sizes, an R8_UINT image it can write from
    /// a compute shader (with the extended storage formats) and read as the rate. The answer: the texel size (16 clamped into the card's range, a power of two) or 0.</summary>
    /// <remarks>v0.3.8 (speed, G06): also whether 4x4 is among the card's shading rates (vkGetPhysicalDeviceFragmentShadingRatesKHR, at one sample); if the list can't be read,
    /// its largest fragment size decides. Asked once, at start-up.</remarks>
    private static (int Texel, bool Extended, bool Four) RateSupport(PhysicalDevice card)
    {
        if (Pretend == "norate" || !card.SupportsExtension(RateExtension)) return (0, false, false);
        var rate = new VkPhysicalDeviceFragmentShadingRateFeaturesKHR(); var query = new VkPhysicalDeviceFeatures2 { Next = &rate }; card.GetFeatures2(ref query);
        if (!rate.AttachmentFragmentShadingRate || !query.Features.ShaderStorageImageExtendedFormats) return (0, false, false);
        var wanted = VkFormatFeatureFlags.StorageImageBit | VkFormatFeatureFlags.FragmentShadingRateAttachmentBitKHR;
        if ((card.GetFormatProperties(VkFormat.R8UInt).OptimalTilingFeatures & wanted) != wanted) return (0, false, false);
        var props = new VkPhysicalDeviceFragmentShadingRatePropertiesKHR(); var properties2 = new VkPhysicalDeviceProperties2 { Next = &props }; card.GetProperties2(ref properties2);
        int low = (int)Math.Max(props.MinFragmentShadingRateAttachmentTexelSize.Width, props.MinFragmentShadingRateAttachmentTexelSize.Height), high = (int)Math.Min(props.MaxFragmentShadingRateAttachmentTexelSize.Width, props.MaxFragmentShadingRateAttachmentTexelSize.Height);
        if (low <= 0 || high < low || props.MaxFragmentSize.Width < 2 || props.MaxFragmentSize.Height < 2) return (0, false, false);
        var texel = 16; while (texel < low) texel *= 2; while (texel > high && texel > 1) texel /= 2; if (texel < low || texel > high) return (0, false, false);
        var four = props.MaxFragmentSize.Width >= 4 && props.MaxFragmentSize.Height >= 4;
        try
        {
            var rates = new VkPhysicalDeviceFragmentShadingRateKHR[card.GetFragmentShadingRatesKHR_Count()];
            for (var i = 0; i < rates.Length; i++) rates[i] = new VkPhysicalDeviceFragmentShadingRateKHR();
            card.GetFragmentShadingRatesKHR_Write(rates);
            if (rates.Length > 0) four = rates.Any(r => r.FragmentSize.Width == 4 && r.FragmentSize.Height == 4 && (r.SampleCounts & VkSampleCountFlags._1Bit) != 0);
        }
        catch (Exception e) when (e is VkResultError or InvalidOperationException or NotSupportedException or EntryPointNotFoundException) { } // the largest fragment size decides
        return (texel, true, four);
    }

    /// <summary>To trace rays a card needs the three extensions and the three features; <see cref="Pretend"/> "noray" says it has none. Public for the checks.</summary>
    public static bool LacksRays(bool extensions, bool features) => !extensions || !features || Pretend == "noray";

    /// <summary>The device extensions asked for beyond the swapchain and BRUTAL's own: the three ray ones on a card that traces, none on one that does not. Public for the checks.</summary>
    public static string[] DeviceExtensionsFor(bool rays) => rays
        ? [VK.KHR_ACCELERATION_STRUCTURE_EXTENSION_NAME, VK.KHR_RAY_QUERY_EXTENSION_NAME, VK.KHR_DEFERRED_HOST_OPERATIONS_EXTENSION_NAME] : [];

    private static bool LacksRays(PhysicalDevice card)
    {
        var extensions = card.SupportsExtension(VK.KHR_ACCELERATION_STRUCTURE_EXTENSION_NAME) && card.SupportsExtension(VK.KHR_RAY_QUERY_EXTENSION_NAME)
            && card.SupportsExtension(VK.KHR_DEFERRED_HOST_OPERATIONS_EXTENSION_NAME);
        var features = false;
        if (extensions)
        {
            var queryRq = new VkPhysicalDeviceRayQueryFeaturesKHR();
            var queryAs = new VkPhysicalDeviceAccelerationStructureFeaturesKHR { Next = &queryRq };
            var query12 = new VkPhysicalDeviceVulkan12Features { Next = &queryAs };
            var query = new VkPhysicalDeviceFeatures2 { Next = &query12 };
            card.GetFeatures2(ref query);
            features = query12.BufferDeviceAddress && queryAs.AccelerationStructure && queryRq.RayQuery;
        }
        return LacksRays(extensions, features);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static Bool32 OnDebugMessage(
        VkDebugUtilsMessageSeverityFlagsEXT severity,
        VkDebugUtilsMessageTypeFlagsEXT type,
        VkDebugUtilsMessengerCallbackDataEXT* data,
        void* userData
    )
    {
        var isError = (severity & VkDebugUtilsMessageSeverityFlagsEXT.ErrorBitEXT) != 0;
        if (isError)
            Interlocked.Increment(ref _validationErrors);
        Console.Error.WriteLine(
            $"Vulkan {(isError ? "error" : "warning")}: {Marshal.PtrToStringUTF8((nint)data->Message)}");
        return false;
    }
}

/// <summary>Semaphores that tie one frame's submit to a swapchain image: wait until it is acquired, signal when it
/// may be presented.</summary>
public readonly record struct PresentSync(VkSemaphore Wait, VkPipelineStageFlags WaitStage, VkSemaphore Signal);
