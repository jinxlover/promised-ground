using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.Strings;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace WinterLine.Gfx;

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

    /// <summary>Validation errors reported since this context was created. Stays readable after Dispose.</summary>
    public int ValidationErrorCount => Volatile.Read(ref _validationErrors);

    /// <summary>Creates a context with no window and no surface. Validation is on when the layer is installed.</summary>
    public static GpuContext CreateHeadless() => new();

    private GpuContext()
    {
        _validationErrors = 0;
        ValidationEnabled = VulkanHelpers.Validation.IsSupported;

        var extensions = new HashSet<string>();
        VulkanHelpers.AddPlatformRequiredExtensions(extensions);
        var layers = new HashSet<string>();
        if (ValidationEnabled)
        {
            VulkanHelpers.AddValidationLayers(layers);
            extensions.Add(VK.EXT_DEBUG_UTILS_EXTENSION_NAME);
        }

        var messengerInfo = new VkDebugUtilsMessengerCreateInfoEXT
        {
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
            _messenger = Instance.CreateDebugUtilsMessengerEXT(messengerInfo, null);

        (PhysicalDevice, QueueFamily, DeviceName) = PickDevice(Instance);

        var deviceExtensions = new HashSet<string>();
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
            ? "Vulkan validation: on"
            : "Vulkan validation: off (the Khronos validation layer is not installed)");
    }

    /// <summary>Records commands, submits them and blocks until the GPU has finished them.</summary>
    public void SubmitAndWait(Action<CommandBuffer> record)
    {
        _commandBuffer.Reset();
        _commandBuffer.Begin(VkCommandBufferUsageFlags.OneTimeSubmitBit);
        record(_commandBuffer);
        _commandBuffer.End();

        Device.ResetFences([_fence]);
        Queue.Submit([], [], [_commandBuffer], [], _fence);
        var result = Device.WaitForFence(_fence, checked((nint)SubmitTimeoutNanoseconds));
        if (result != VkResult.Success)
            throw new InvalidOperationException($"The GPU did not finish the submitted work: {result}");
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
        if (ValidationEnabled)
            Instance.DestroyDebugUtilsMessengerEXT(_messenger, null);
        Instance.Dispose();
    }

    /// <summary>The first discrete GPU with Vulkan 1.3 and a graphics queue, or failing that any such GPU.</summary>
    private static (PhysicalDevice, int, string) PickDevice(Instance instance)
    {
        (PhysicalDevice, int, string)? fallback = null;
        foreach (var candidate in instance.PhysicalDevices)
        {
            var properties = candidate.GetProperties();
            var family = candidate.FindQueueFamily(VkQueueFlags.GraphicsBit);
            if (properties.ApiVersion < ApiVersion || family < 0)
                continue;

            var found = (candidate, family, Utf8.GetString(properties.DeviceName));
            if (properties.DeviceType == VkPhysicalDeviceType.DiscreteGpu)
                return found;
            fallback ??= found;
        }

        return fallback
            ?? throw new InvalidOperationException("No GPU here supports Vulkan 1.3 with a graphics queue.");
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
