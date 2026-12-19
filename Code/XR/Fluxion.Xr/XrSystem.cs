// SPDX-License-Identifier: MIT OR Apache-2.0
using Fluxion.Xr.Native;
using Native = Fluxion.Xr.Native;

namespace Fluxion.Xr;

/// <summary>The recommended and the largest image size of one eye, and its sample counts.</summary>
public struct ViewConfigurationView
{
    public uint RecommendedWidth, MaxWidth, RecommendedHeight, MaxHeight, RecommendedSamples, MaxSamples;
}

/// <summary>A headset, or another device the runtime can show images on, as one instance sees it.</summary>
public sealed unsafe class XrSystem
{
    private readonly ViewConfigurationView[] views;
    private readonly EnvironmentBlendMode[] blendModes;
    private readonly bool[] requirementsAsked = new bool[Enum.GetValues<GraphicsApi>().Length];

    internal XrSystem(XrInstance instance, ulong id)
    {
        Instance = instance;
        Id = id;
        var functions = instance.Functions;

        var properties = new SystemProperties { Type = StructureType.SystemProperties };
        XrException.ThrowIfFailed(functions.GetSystemProperties(instance.Handle, id, &properties), "xrGetSystemProperties");
        Name = Utf8Text.Read(properties.SystemName, Limits.MaxSystemNameSize);
        VendorId = properties.VendorId;
        MaxLayerCount = properties.GraphicsProperties.MaxLayerCount;
        MaxSwapchainWidth = properties.GraphicsProperties.MaxSwapchainImageWidth;
        MaxSwapchainHeight = properties.GraphicsProperties.MaxSwapchainImageHeight;
        OrientationTracking = properties.TrackingProperties.OrientationTracking != XrConstants.False;
        PositionTracking = properties.TrackingProperties.PositionTracking != XrConstants.False;

        var instanceHandle = instance.Handle;
        var nativeViews = Enumerate.Items<Native.ViewConfigurationView>("xrEnumerateViewConfigurationViews", StructureType.ViewConfigurationView,
            (capacity, count, items) => functions.EnumerateViewConfigurationViews(instanceHandle, id, ViewConfigurationType.PrimaryStereo, capacity, count, items));
        views = nativeViews.Select(view => new ViewConfigurationView
        {
            RecommendedWidth = view.RecommendedImageRectWidth,
            MaxWidth = view.MaxImageRectWidth,
            RecommendedHeight = view.RecommendedImageRectHeight,
            MaxHeight = view.MaxImageRectHeight,
            RecommendedSamples = view.RecommendedSwapchainSampleCount,
            MaxSamples = view.MaxSwapchainSampleCount,
        }).ToArray();
        blendModes = Enumerate.Items<EnvironmentBlendMode>("xrEnumerateEnvironmentBlendModes", null,
            (capacity, count, items) => functions.EnumerateEnvironmentBlendModes(instanceHandle, id, ViewConfigurationType.PrimaryStereo, capacity, count, items));
    }

    public XrInstance Instance { get; }
    public ulong Id { get; }
    public string Name { get; }
    public uint VendorId { get; }
    public uint MaxLayerCount { get; }
    public uint MaxSwapchainWidth { get; }
    public uint MaxSwapchainHeight { get; }
    public bool OrientationTracking { get; }
    public bool PositionTracking { get; }

    /// <summary>The primary stereo view configuration: one entry for each eye.</summary>
    public ReadOnlySpan<ViewConfigurationView> Views => views;

    public ReadOnlySpan<EnvironmentBlendMode> BlendModes => blendModes;

    /// <summary>What a Direct3D 11 device must be. Throws <see cref="InvalidOperationException"/> unless the instance enabled <see cref="XrExtensions.D3D11"/>.</summary>
    public GraphicsRequirements D3D11Requirements()
    {
        var functions = FunctionsFor(XrExtensions.D3D11);
        requirementsAsked[(int)GraphicsApi.D3D11] = true;
        var requirements = new GraphicsRequirementsD3D11KHR { Type = StructureType.GraphicsRequirementsD3D11KHR };
        XrException.ThrowIfFailed(functions.GetD3D11GraphicsRequirementsKHR(Instance.Handle, Id, &requirements), "xrGetD3D11GraphicsRequirementsKHR");
        return new GraphicsRequirements(CombineLuid(requirements.AdapterLuid), (uint)requirements.MinFeatureLevel, 0, 0);
    }

    /// <summary>What a Direct3D 12 device must be. Throws <see cref="InvalidOperationException"/> unless the instance enabled <see cref="XrExtensions.D3D12"/>.</summary>
    public GraphicsRequirements D3D12Requirements()
    {
        var functions = FunctionsFor(XrExtensions.D3D12);
        requirementsAsked[(int)GraphicsApi.D3D12] = true;
        var requirements = new GraphicsRequirementsD3D12KHR { Type = StructureType.GraphicsRequirementsD3D12KHR };
        XrException.ThrowIfFailed(functions.GetD3D12GraphicsRequirementsKHR(Instance.Handle, Id, &requirements), "xrGetD3D12GraphicsRequirementsKHR");
        return new GraphicsRequirements(CombineLuid(requirements.AdapterLuid), (uint)requirements.MinFeatureLevel, 0, 0);
    }

    /// <summary>What a Vulkan instance must be. Throws <see cref="InvalidOperationException"/> unless the instance enabled <see cref="XrExtensions.Vulkan2"/>.</summary>
    public GraphicsRequirements VulkanRequirements()
    {
        var functions = FunctionsFor(XrExtensions.Vulkan2);
        requirementsAsked[(int)GraphicsApi.Vulkan] = true;
        var requirements = new GraphicsRequirementsVulkan2KHR { Type = StructureType.GraphicsRequirementsVulkan2KHR };
        XrException.ThrowIfFailed(functions.GetVulkanGraphicsRequirements2KHR(Instance.Handle, Id, &requirements), "xrGetVulkanGraphicsRequirements2KHR");
        return new GraphicsRequirements(0, 0, requirements.MinApiVersionSupported, requirements.MaxApiVersionSupported);
    }

    /// <summary>
    /// Makes the Vulkan instance through the runtime, which adds the extensions and layers it needs to the application's create info.
    /// Returns the <c>VkResult</c> of <c>vkCreateInstance</c>.
    /// </summary>
    public int CreateVulkanInstance(nint vkGetInstanceProcAddr, nint vkInstanceCreateInfo, nint vkAllocator, out nint vkInstance)
    {
        var functions = FunctionsFor(XrExtensions.Vulkan2);
        var info = new VulkanInstanceCreateInfoKHR
        {
            Type = StructureType.VulkanInstanceCreateInfoKHR,
            SystemId = Id,
            PfnGetInstanceProcAddr = vkGetInstanceProcAddr,
            VulkanCreateInfo = (void*)vkInstanceCreateInfo,
            VulkanAllocator = (void*)vkAllocator,
        };
        nint instance;
        int vulkanResult;
        XrException.ThrowIfFailed(functions.CreateVulkanInstanceKHR(Instance.Handle, &info, &instance, &vulkanResult), "xrCreateVulkanInstanceKHR");
        vkInstance = instance;
        return vulkanResult;
    }

    /// <summary>The physical device the runtime needs the session's Vulkan device made on.</summary>
    public nint VulkanPhysicalDevice(nint vkInstance)
    {
        var functions = FunctionsFor(XrExtensions.Vulkan2);
        var info = new VulkanGraphicsDeviceGetInfoKHR { Type = StructureType.VulkanGraphicsDeviceGetInfoKHR, SystemId = Id, VulkanInstance = vkInstance };
        nint physicalDevice;
        XrException.ThrowIfFailed(functions.GetVulkanGraphicsDevice2KHR(Instance.Handle, &info, &physicalDevice), "xrGetVulkanGraphicsDevice2KHR");
        return physicalDevice;
    }

    /// <summary>Makes the Vulkan device through the runtime. Returns the <c>VkResult</c> of <c>vkCreateDevice</c>.</summary>
    public int CreateVulkanDevice(nint vkGetInstanceProcAddr, nint vkPhysicalDevice, nint vkDeviceCreateInfo, nint vkAllocator, out nint vkDevice)
    {
        var functions = FunctionsFor(XrExtensions.Vulkan2);
        var info = new VulkanDeviceCreateInfoKHR
        {
            Type = StructureType.VulkanDeviceCreateInfoKHR,
            SystemId = Id,
            PfnGetInstanceProcAddr = vkGetInstanceProcAddr,
            VulkanPhysicalDevice = vkPhysicalDevice,
            VulkanCreateInfo = (void*)vkDeviceCreateInfo,
            VulkanAllocator = (void*)vkAllocator,
        };
        nint device;
        int vulkanResult;
        XrException.ThrowIfFailed(functions.CreateVulkanDeviceKHR(Instance.Handle, &info, &device, &vulkanResult), "xrCreateVulkanDeviceKHR");
        vkDevice = device;
        return vulkanResult;
    }

    /// <summary>
    /// Makes a session on the graphics device. The runtime wants the program to have asked for the API's requirements first; when it has not,
    /// this does. Throws <see cref="InvalidOperationException"/> unless the instance enabled the binding's extension.
    /// </summary>
    public XrSession CreateSession(GraphicsBinding binding)
    {
        var functions = FunctionsFor(binding.Extension);
        if (!requirementsAsked[(int)binding.Api])
            AskRequirements(binding.Api);

        var info = new SessionCreateInfo { Type = StructureType.SessionCreateInfo, SystemId = Id };
        var d3d11 = new GraphicsBindingD3D11KHR { Type = StructureType.GraphicsBindingD3D11KHR, Device = (void*)binding.Device };
        var d3d12 = new GraphicsBindingD3D12KHR { Type = StructureType.GraphicsBindingD3D12KHR, Device = (void*)binding.Device, Queue = (void*)binding.Queue };
        var vulkan = new GraphicsBindingVulkan2KHR
        {
            Type = StructureType.GraphicsBindingVulkan2KHR,
            Instance = binding.Instance,
            PhysicalDevice = binding.PhysicalDevice,
            Device = binding.Device,
            QueueFamilyIndex = binding.QueueFamily,
            QueueIndex = binding.QueueIndex,
        };
        info.Next = binding.Api switch
        {
            GraphicsApi.D3D11 => (void*)&d3d11,
            GraphicsApi.D3D12 => (void*)&d3d12,
            _ => (void*)&vulkan,
        };

        ulong handle;
        XrException.ThrowIfFailed(functions.CreateSession(Instance.Handle, &info, &handle), "xrCreateSession");
        try
        {
            var session = new XrSession(this, binding, handle);
            Instance.Adopt(session);
            return session;
        }
        catch
        {
            functions.DestroySession(handle);
            throw;
        }
    }

    private void AskRequirements(GraphicsApi api)
    {
        switch (api)
        {
            case GraphicsApi.D3D11:
                D3D11Requirements();
                break;
            case GraphicsApi.D3D12:
                D3D12Requirements();
                break;
            default:
                VulkanRequirements();
                break;
        }
    }

    private XrFunctions FunctionsFor(string extension)
    {
        if (!Instance.Has(extension))
            throw new InvalidOperationException($"The instance was made without {extension}, which this needs: ask for it in InstanceOptions.Extensions.");
        return Instance.Functions;
    }

    private static ulong CombineLuid(Luid luid) => (ulong)(uint)luid.HighPart << 32 | luid.LowPart;
}
