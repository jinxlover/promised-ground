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
    private readonly CommandBuffer _commandBuffer;
    private readonly VkFence _fence;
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

    private GpuContext(GlfwWindow? window)
    {
        _validationErrors = 0;
        ValidationEnabled = ValidationRequested && VulkanHelpers.Validation.IsSupported;

        var extensions = new HashSet<string>();
        VulkanHelpers.AddPlatformRequiredExtensions(extensions);
        if (window is not null)
        {
            var glfwExtensions = Glfw.GetRequiredInstanceExtensions(out var glfwExtensionCount);
            if (glfwExtensions == null)
                throw new InvalidOperationException("This PC's graphics driver cannot show Vulkan in a window (GLFW found no surface extensions).");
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
                throw new InvalidOperationException("Could not create a Vulkan surface for the window.");
            Surface = new VkSurfaceKHR((nint)surfaceHandle);
        }

        (PhysicalDevice, QueueFamily, DeviceName) = PickDevice(Instance, Surface);

        var deviceExtensions = new HashSet<string>();
        if (window is not null)
            VulkanHelpers.AddSwapchainExtensions(deviceExtensions);
        VulkanHelpers.AddMandatoryIfSupportedDeviceExtensions(deviceExtensions, PhysicalDevice);

        var priority = 1.0f;
        var features13 = new VkPhysicalDeviceVulkan13Features { DynamicRendering = true };
        // Anisotropic filtering keeps ground textures sharp at the camera's grazing angles.
        if (!PhysicalDevice.GetFeatures().SamplerAnisotropy)
            throw new InvalidOperationException($"{DeviceName} does not support anisotropic texture filtering.");
        var features = new VkPhysicalDeviceFeatures { SamplerAnisotropy = true };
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
                Next = &features13,
            }
        );
        Queue = Device.GetQueue(QueueFamily, 0);

        Allocator = Device.CreateVmaAllocator(
            new VmaAllocatorCreateInfo
            {
                Instance = Instance,
                PhysicalDevice = PhysicalDevice,
                Device = Device,
                VulkanApiVersion = (uint)ApiVersion,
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
        _fence = Device.CreateFence(VkFenceCreateFlags.None, null);

        Console.WriteLine($"GPU: {DeviceName}");
        Console.WriteLine(ValidationEnabled
            ? $"Vulkan validation: on (synchronization validation {(ShaderAccessSyncValidation ? "on, including shader accesses" : SyncValidationEnabled ? "on, WITHOUT shader accesses" : "NOT available")})"
            : ValidationRequested
                ? "Vulkan validation: off (asked for, but the Khronos validation layer is not installed; see README)"
                : "Vulkan validation: off (turn on with --validate or DIRTSIDE_VALIDATE=1)");
    }

    /// <summary>Records commands, submits them and blocks until the GPU has finished them.</summary>
    /// <summary>Called when the card has been given its work and the processor would only wait: the moment to step the simulation.</summary>
    public Action? WhileWaiting { get; set; }
    /// <summary>Milliseconds spent so far writing commands, and waiting for the card to finish them.</summary>
    public double RecordMs { get; private set; }
    public double WaitMs { get; private set; }

    public void SubmitAndWait(Action<CommandBuffer> record) => SubmitAndWait(record, null);

    /// <summary>
    /// Same as <see cref="SubmitAndWait(Action{CommandBuffer})"/>, but the submit also waits for
    /// <see cref="PresentSync.Wait"/> (a swapchain image being ready) and signals <see cref="PresentSync.Signal"/>
    /// (the image may be presented). One frame in flight: this still blocks until the GPU is done, so buffers the CPU
    /// writes every frame are never in use by the GPU.
    /// </summary>
    public void SubmitAndWait(Action<CommandBuffer> record, PresentSync? sync)
    {
        var began = System.Diagnostics.Stopwatch.GetTimestamp();
        _commandBuffer.Reset();
        _commandBuffer.Begin(VkCommandBufferUsageFlags.OneTimeSubmitBit);
        record(_commandBuffer);
        _commandBuffer.End();

        Device.ResetFences([_fence]);
        if (sync is { } s)
            Queue.Submit([s.Wait], [s.WaitStage], [_commandBuffer], [s.Signal], _fence);
        else
            Queue.Submit([], [], [_commandBuffer], [], _fence);
        RecordMs += System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds; began = System.Diagnostics.Stopwatch.GetTimestamp();
        WhileWaiting?.Invoke();
        var result = Device.WaitForFence(_fence, checked((nint)SubmitTimeoutNanoseconds));
        if (result != VkResult.Success)
            throw new InvalidOperationException($"The GPU did not finish the submitted work: {result}");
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
        Device.DestroyFence(_fence, null);
        Device.DestroyCommandPool(_commandPool, null);
        Device.DestroyVmaAllocator(Allocator);
        Device.Dispose();
        if (!Surface.IsNull())
            Instance.DestroySurfaceKHR(Surface, null);
        if (ValidationEnabled)
            Instance.DestroyDebugUtilsMessengerEXT(_messenger, null);
        Instance.Dispose();
    }

    /// <summary>The first discrete GPU with Vulkan 1.3 and a graphics queue, or failing that any such GPU.</summary>
    private static (PhysicalDevice, int, string) PickDevice(Instance instance, VkSurfaceKHR surface)
    {
        (PhysicalDevice, int, string)? fallback = null;
        foreach (var candidate in instance.PhysicalDevices)
        {
            var properties = candidate.GetProperties();
            var family = candidate.FindQueueFamily(VkQueueFlags.GraphicsBit);
            if (properties.ApiVersion < ApiVersion || family < 0)
                continue;
            if (!surface.IsNull() && !candidate.GetSurfaceSupportKHR(family, surface))
                continue;

            var found = (candidate, family, Utf8.GetString(properties.DeviceName));
            if (properties.DeviceType == VkPhysicalDeviceType.DiscreteGpu)
                return found;
            fallback ??= found;
        }

        return fallback
            ?? throw new InvalidOperationException(surface.IsNull()
                ? "No GPU here supports Vulkan 1.3 with a graphics queue."
                : "No GPU here supports Vulkan 1.3 with a graphics queue that can show the window.");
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
