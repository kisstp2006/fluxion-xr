// SPDX-License-Identifier: BSD-3-Clause
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Fluxion.Xr.Native;
using Native = Fluxion.Xr.Native;

namespace Fluxion.Xr.Simulation;

/// <summary>
/// The simulated runtime's functions, as the C ABI has them, and the table that gives them out by name. Each answers the way the
/// specification says a runtime does: a null pointer, a wrong structure type or a stale handle is refused rather than trusted.
/// </summary>
internal static unsafe class Entry
{
    // The functions that exist before an instance does, which a null instance handle may ask for.
    private static readonly byte[][] GlobalFunctionNames =
    [
        "xrEnumerateInstanceExtensionProperties"u8.ToArray(),
        "xrCreateInstance"u8.ToArray(),
    ];

    private static readonly FunctionEntry[] Functions =
    [
        new("xrEnumerateInstanceExtensionProperties", (nint)(delegate* unmanaged<byte*, uint, uint*, ExtensionProperties*, XrResult>)&EnumerateInstanceExtensionProperties),
        new("xrCreateInstance", (nint)(delegate* unmanaged<InstanceCreateInfo*, ulong*, XrResult>)&CreateInstance),
        new("xrDestroyInstance", (nint)(delegate* unmanaged<ulong, XrResult>)&DestroyInstance),
        new("xrGetInstanceProperties", (nint)(delegate* unmanaged<ulong, InstanceProperties*, XrResult>)&GetInstanceProperties),
        new("xrPollEvent", (nint)(delegate* unmanaged<ulong, EventDataBuffer*, XrResult>)&PollEvent),
        new("xrStringToPath", (nint)(delegate* unmanaged<ulong, byte*, ulong*, XrResult>)&StringToPath),
        new("xrPathToString", (nint)(delegate* unmanaged<ulong, ulong, uint, uint*, byte*, XrResult>)&PathToString),
        new("xrGetSystem", (nint)(delegate* unmanaged<ulong, SystemGetInfo*, ulong*, XrResult>)&GetSystem),
        new("xrGetSystemProperties", (nint)(delegate* unmanaged<ulong, ulong, SystemProperties*, XrResult>)&GetSystemProperties),
        new("xrEnumerateViewConfigurationViews", (nint)(delegate* unmanaged<ulong, ulong, ViewConfigurationType, uint, uint*, Native.ViewConfigurationView*, XrResult>)&EnumerateViewConfigurationViews),
        new("xrEnumerateEnvironmentBlendModes", (nint)(delegate* unmanaged<ulong, ulong, ViewConfigurationType, uint, uint*, EnvironmentBlendMode*, XrResult>)&EnumerateEnvironmentBlendModes),
        new("xrGetD3D11GraphicsRequirementsKHR", (nint)(delegate* unmanaged<ulong, ulong, GraphicsRequirementsD3D11KHR*, XrResult>)&GetD3D11GraphicsRequirements, XrExtensions.D3D11),
        new("xrGetD3D12GraphicsRequirementsKHR", (nint)(delegate* unmanaged<ulong, ulong, GraphicsRequirementsD3D12KHR*, XrResult>)&GetD3D12GraphicsRequirements, XrExtensions.D3D12),
        new("xrGetVulkanGraphicsRequirements2KHR", (nint)(delegate* unmanaged<ulong, ulong, GraphicsRequirementsVulkan2KHR*, XrResult>)&GetVulkanGraphicsRequirements2, XrExtensions.Vulkan2),
        new("xrCreateVulkanInstanceKHR", (nint)(delegate* unmanaged<ulong, VulkanInstanceCreateInfoKHR*, nint*, int*, XrResult>)&CreateVulkanInstance, XrExtensions.Vulkan2),
        new("xrGetVulkanGraphicsDevice2KHR", (nint)(delegate* unmanaged<ulong, VulkanGraphicsDeviceGetInfoKHR*, nint*, XrResult>)&GetVulkanGraphicsDevice2, XrExtensions.Vulkan2),
        new("xrCreateVulkanDeviceKHR", (nint)(delegate* unmanaged<ulong, VulkanDeviceCreateInfoKHR*, nint*, int*, XrResult>)&CreateVulkanDevice, XrExtensions.Vulkan2),
    ];

    // What the simulated graphics requirements are.
    private const int Direct3DFeatureLevel11 = 0xB000;
    private const uint AdapterLuidLowPart = 0x2A2A;
    private const int AdapterLuidHighPart = 1;
    private const int MaxLayerCount = 16;
    private const uint VendorId = 0x1AF4;
    private const uint RecommendedSamples = 1;
    private const uint MaxSamples = 4;
    private const nint SimulatedPhysicalDevice = 0x5151;

    private readonly record struct FunctionEntry(byte[] Name, nint Address, string? Extension)
    {
        public FunctionEntry(string name, nint address, string? extension = null) : this(Encoding.ASCII.GetBytes(name), address, extension)
        {
        }
    }

    [UnmanagedCallersOnly]
    internal static XrResult GetInstanceProcAddr(ulong instance, byte* name, nint* function)
    {
        if (name == null || function == null)
            return XrResult.ErrorValidationFailure;
        *function = 0;
        var wanted = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(name);

        SimulatedInstance? simulatedInstance = null;
        if (instance != XrConstants.NullHandle)
        {
            simulatedInstance = FindInstance(instance);
            if (simulatedInstance == null)
                return XrResult.ErrorHandleInvalid;
        }

        foreach (var entry in Functions)
        {
            if (!wanted.SequenceEqual(entry.Name))
                continue;
            if (SimulatedRuntime.Current!.WithheldFunctions.Contains(Encoding.ASCII.GetString(entry.Name)))
                return XrResult.ErrorFunctionUnsupported;
            // Only the functions that exist before an instance may be asked for without one.
            if (simulatedInstance == null && !IsGlobal(entry.Name))
                return XrResult.ErrorHandleInvalid;
            // An extension's function exists for the instances that enabled the extension.
            if (entry.Extension != null && simulatedInstance != null && !simulatedInstance.Extensions.Contains(entry.Extension))
                return XrResult.ErrorFunctionUnsupported;
            *function = entry.Address;
            return XrResult.Success;
        }
        return XrResult.ErrorFunctionUnsupported;
    }

    [UnmanagedCallersOnly]
    private static XrResult EnumerateInstanceExtensionProperties(byte* layerName, uint capacity, uint* count, ExtensionProperties* properties)
    {
        var runtime = SimulatedRuntime.Current;
        if (runtime == null || layerName != null)
            return runtime == null ? XrResult.ErrorRuntimeFailure : XrResult.ErrorApiLayerNotPresent;

        var offered = runtime.OfferedExtensions();
        var result = Reserve(capacity, count, properties, offered.Length);
        if (capacity == 0)
            runtime.AddPendingExtension();
        if (capacity == 0 || result != XrResult.Success)
            return result;

        for (var index = 0; index < offered.Length; index++)
        {
            if (properties[index].Type != StructureType.ExtensionProperties)
                return XrResult.ErrorValidationFailure;
            WriteText(properties[index].ExtensionName, Limits.MaxExtensionNameSize, offered[index]);
            properties[index].ExtensionVersion = 1;
        }
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult CreateInstance(InstanceCreateInfo* info, ulong* instance)
    {
        var runtime = SimulatedRuntime.Current;
        if (runtime == null || info == null || instance == null || info->Type != StructureType.InstanceCreateInfo)
            return XrResult.ErrorValidationFailure;
        if (XrVersion.Major(info->ApplicationInfo.ApiVersion) != 1)
            return XrResult.ErrorApiVersionUnsupported;
        if (info->EnabledApiLayerCount != 0)
            return XrResult.ErrorApiLayerNotPresent;
        if (info->EnabledExtensionCount != 0 && info->EnabledExtensionNames == null)
            return XrResult.ErrorValidationFailure;

        var offered = runtime.OfferedExtensions();
        var enabled = new HashSet<string>();
        for (var index = 0; index < info->EnabledExtensionCount; index++)
        {
            var extension = Encoding.UTF8.GetString(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(info->EnabledExtensionNames[index]));
            if (Array.IndexOf(offered, extension) < 0)
                return XrResult.ErrorExtensionNotPresent;
            enabled.Add(extension);
        }

        *instance = runtime.Handles.Add(new SimulatedInstance(enabled));
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult DestroyInstance(ulong instance)
    {
        var simulatedInstance = FindInstance(instance);
        if (simulatedInstance == null)
            return XrResult.ErrorHandleInvalid;
        SimulatedRuntime.Current!.Handles.Remove(simulatedInstance);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult GetInstanceProperties(ulong instance, InstanceProperties* properties)
    {
        if (FindInstance(instance) == null)
            return XrResult.ErrorHandleInvalid;
        if (properties == null || properties->Type != StructureType.InstanceProperties)
            return XrResult.ErrorValidationFailure;
        properties->RuntimeVersion = SimulatedRuntime.RuntimeVersion;
        WriteText(properties->RuntimeName, Limits.MaxRuntimeNameSize, SimulatedRuntime.RuntimeName);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult PollEvent(ulong instance, EventDataBuffer* buffer)
    {
        var simulatedInstance = FindInstance(instance);
        if (simulatedInstance == null)
            return XrResult.ErrorHandleInvalid;
        if (buffer == null || buffer->Type != StructureType.EventDataBuffer)
            return XrResult.ErrorValidationFailure;
        if (!simulatedInstance.TryTakeEvent(out var simulatedEvent))
            return XrResult.EventUnavailable;
        simulatedEvent.WriteTo(buffer);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult StringToPath(ulong instance, byte* text, ulong* path)
    {
        var simulatedInstance = FindInstance(instance);
        if (simulatedInstance == null)
            return XrResult.ErrorHandleInvalid;
        if (text == null || path == null)
            return XrResult.ErrorValidationFailure;

        var bytes = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text);
        string pathString;
        try
        {
            pathString = new UTF8Encoding(false, true).GetString(bytes);
        }
        catch (ArgumentException)
        {
            return XrResult.ErrorPathFormatInvalid;
        }
        if (!XrPaths.IsValid(pathString, out _))
            return XrResult.ErrorPathFormatInvalid;
        *path = simulatedInstance.PathHandle(pathString);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult PathToString(ulong instance, ulong path, uint capacity, uint* count, byte* buffer)
    {
        var simulatedInstance = FindInstance(instance);
        if (simulatedInstance == null)
            return XrResult.ErrorHandleInvalid;
        var pathString = simulatedInstance.PathString(path);
        if (pathString == null)
            return XrResult.ErrorPathInvalid;

        var size = Encoding.UTF8.GetByteCount(pathString) + 1;
        var result = Reserve(capacity, count, buffer, size);
        if (capacity == 0 || result != XrResult.Success)
            return result;
        WriteText(buffer, size, pathString);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult GetSystem(ulong instance, SystemGetInfo* info, ulong* systemId)
    {
        var runtime = SimulatedRuntime.Current;
        if (FindInstance(instance) == null)
            return XrResult.ErrorHandleInvalid;
        if (info == null || systemId == null || info->Type != StructureType.SystemGetInfo)
            return XrResult.ErrorValidationFailure;
        if (info->FormFactor != FormFactor.HeadMountedDisplay)
            return XrResult.ErrorFormFactorUnsupported;
        if (!runtime!.HeadsetConnected)
            return XrResult.ErrorFormFactorUnavailable;
        *systemId = SimulatedRuntime.SystemId;
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult GetSystemProperties(ulong instance, ulong systemId, SystemProperties* properties)
    {
        var check = CheckSystem(instance, systemId);
        if (check != XrResult.Success)
            return check;
        if (properties == null || properties->Type != StructureType.SystemProperties)
            return XrResult.ErrorValidationFailure;

        var headset = SimulatedRuntime.Current!.Headset;
        properties->SystemId = systemId;
        properties->VendorId = VendorId;
        WriteText(properties->SystemName, Limits.MaxSystemNameSize, headset.Name);
        properties->GraphicsProperties = new SystemGraphicsProperties
        {
            MaxSwapchainImageWidth = headset.MaxWidth,
            MaxSwapchainImageHeight = headset.MaxHeight,
            MaxLayerCount = MaxLayerCount,
        };
        properties->TrackingProperties = new SystemTrackingProperties { OrientationTracking = XrConstants.True, PositionTracking = XrConstants.True };
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult EnumerateViewConfigurationViews(ulong instance, ulong systemId, ViewConfigurationType type, uint capacity, uint* count,
                                                            Native.ViewConfigurationView* views)
    {
        var check = CheckSystem(instance, systemId);
        if (check != XrResult.Success)
            return check;
        if (type != ViewConfigurationType.PrimaryStereo)
            return XrResult.ErrorViewConfigurationTypeUnsupported;

        const int eyeCount = 2;
        var result = Reserve(capacity, count, views, eyeCount);
        if (capacity == 0 || result != XrResult.Success)
            return result;

        var headset = SimulatedRuntime.Current!.Headset;
        for (var eye = 0; eye < eyeCount; eye++)
        {
            if (views[eye].Type != StructureType.ViewConfigurationView)
                return XrResult.ErrorValidationFailure;
            views[eye].RecommendedImageRectWidth = headset.RecommendedWidth;
            views[eye].MaxImageRectWidth = headset.MaxWidth;
            views[eye].RecommendedImageRectHeight = headset.RecommendedHeight;
            views[eye].MaxImageRectHeight = headset.MaxHeight;
            views[eye].RecommendedSwapchainSampleCount = RecommendedSamples;
            views[eye].MaxSwapchainSampleCount = MaxSamples;
        }
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult EnumerateEnvironmentBlendModes(ulong instance, ulong systemId, ViewConfigurationType type, uint capacity, uint* count,
                                                           EnvironmentBlendMode* modes)
    {
        var check = CheckSystem(instance, systemId);
        if (check != XrResult.Success)
            return check;
        if (type != ViewConfigurationType.PrimaryStereo)
            return XrResult.ErrorViewConfigurationTypeUnsupported;

        var result = Reserve(capacity, count, modes, 1);
        if (capacity == 0 || result != XrResult.Success)
            return result;
        modes[0] = EnvironmentBlendMode.Opaque;
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult GetD3D11GraphicsRequirements(ulong instance, ulong systemId, GraphicsRequirementsD3D11KHR* requirements)
    {
        var check = CheckSystem(instance, systemId);
        if (check != XrResult.Success)
            return check;
        if (requirements == null || requirements->Type != StructureType.GraphicsRequirementsD3D11KHR)
            return XrResult.ErrorValidationFailure;
        requirements->AdapterLuid = new Luid { LowPart = AdapterLuidLowPart, HighPart = AdapterLuidHighPart };
        requirements->MinFeatureLevel = Direct3DFeatureLevel11;
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult GetD3D12GraphicsRequirements(ulong instance, ulong systemId, GraphicsRequirementsD3D12KHR* requirements)
    {
        var check = CheckSystem(instance, systemId);
        if (check != XrResult.Success)
            return check;
        if (requirements == null || requirements->Type != StructureType.GraphicsRequirementsD3D12KHR)
            return XrResult.ErrorValidationFailure;
        requirements->AdapterLuid = new Luid { LowPart = AdapterLuidLowPart, HighPart = AdapterLuidHighPart };
        requirements->MinFeatureLevel = Direct3DFeatureLevel11;
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult GetVulkanGraphicsRequirements2(ulong instance, ulong systemId, GraphicsRequirementsVulkan2KHR* requirements)
    {
        var check = CheckSystem(instance, systemId);
        if (check != XrResult.Success)
            return check;
        if (requirements == null || requirements->Type != StructureType.GraphicsRequirementsVulkan2KHR)
            return XrResult.ErrorValidationFailure;
        requirements->MinApiVersionSupported = XrVersion.Make(1, 0, 0);
        requirements->MaxApiVersionSupported = XrVersion.Make(1, 3, 0);
        return XrResult.Success;
    }

    // The Vulkan functions hand the application's create info to the application's own vkCreateInstance and vkCreateDevice, which a real
    // runtime does after adding what it needs, and report that function's result next to their own.
    [UnmanagedCallersOnly]
    private static XrResult CreateVulkanInstance(ulong instance, VulkanInstanceCreateInfoKHR* info, nint* vulkanInstance, int* vulkanResult)
    {
        var check = CheckSystem(instance, info == null ? SimulatedRuntime.SystemId : info->SystemId);
        if (check != XrResult.Success)
            return check;
        if (info == null || vulkanInstance == null || vulkanResult == null || info->Type != StructureType.VulkanInstanceCreateInfoKHR
            || info->PfnGetInstanceProcAddr == 0 || info->VulkanCreateInfo == null)
            return XrResult.ErrorValidationFailure;

        var create = (delegate* unmanaged<void*, void*, nint*, int>)GetVulkanFunction(info->PfnGetInstanceProcAddr, "vkCreateInstance\0"u8);
        if (create == null)
            return XrResult.ErrorRuntimeFailure;
        *vulkanResult = create(info->VulkanCreateInfo, info->VulkanAllocator, vulkanInstance);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult GetVulkanGraphicsDevice2(ulong instance, VulkanGraphicsDeviceGetInfoKHR* info, nint* physicalDevice)
    {
        var check = CheckSystem(instance, info == null ? SimulatedRuntime.SystemId : info->SystemId);
        if (check != XrResult.Success)
            return check;
        if (info == null || physicalDevice == null || info->Type != StructureType.VulkanGraphicsDeviceGetInfoKHR || info->VulkanInstance == 0)
            return XrResult.ErrorValidationFailure;
        *physicalDevice = SimulatedPhysicalDevice;
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult CreateVulkanDevice(ulong instance, VulkanDeviceCreateInfoKHR* info, nint* vulkanDevice, int* vulkanResult)
    {
        var check = CheckSystem(instance, info == null ? SimulatedRuntime.SystemId : info->SystemId);
        if (check != XrResult.Success)
            return check;
        if (info == null || vulkanDevice == null || vulkanResult == null || info->Type != StructureType.VulkanDeviceCreateInfoKHR
            || info->PfnGetInstanceProcAddr == 0 || info->VulkanPhysicalDevice == 0 || info->VulkanCreateInfo == null)
            return XrResult.ErrorValidationFailure;

        var create = (delegate* unmanaged<nint, void*, void*, nint*, int>)GetVulkanFunction(info->PfnGetInstanceProcAddr, "vkCreateDevice\0"u8);
        if (create == null)
            return XrResult.ErrorRuntimeFailure;
        *vulkanResult = create(info->VulkanPhysicalDevice, info->VulkanCreateInfo, info->VulkanAllocator, vulkanDevice);
        return XrResult.Success;
    }

    private static bool IsGlobal(byte[] name) => GlobalFunctionNames.Any(global => global.AsSpan().SequenceEqual(name));

    private static SimulatedInstance? FindInstance(ulong handle) => SimulatedRuntime.Current?.Handles.Find<SimulatedInstance>(handle);

    // The instance must exist and the system id must be the simulated headset's.
    private static XrResult CheckSystem(ulong instance, ulong systemId)
    {
        if (FindInstance(instance) == null)
            return XrResult.ErrorHandleInvalid;
        return systemId == SimulatedRuntime.SystemId ? XrResult.Success : XrResult.ErrorSystemInvalid;
    }

    // The runtime's side of the two-call idiom: the count is always written, a capacity of zero asks for nothing else, and a capacity
    // below the count is refused. The caller fills the items when the result is Success and the capacity is not zero.
    private static XrResult Reserve<T>(uint capacity, uint* count, T* items, int needed) where T : unmanaged
    {
        if (count == null || (capacity != 0 && items == null))
            return XrResult.ErrorValidationFailure;
        *count = (uint)needed;
        return capacity != 0 && capacity < needed ? XrResult.ErrorSizeInsufficient : XrResult.Success;
    }

    private static nint GetVulkanFunction(nint vkGetInstanceProcAddr, ReadOnlySpan<byte> terminatedName)
    {
        fixed (byte* name = terminatedName)
            return ((delegate* unmanaged<nint, byte*, nint>)vkGetInstanceProcAddr)(0, name);
    }

    // Copies the text and its terminating zero into a buffer of the given size, cutting the text short where it does not fit.
    private static void WriteText(byte* buffer, int size, string text)
    {
        System.Text.Unicode.Utf8.FromUtf16(text, new Span<byte>(buffer, size - 1), out _, out var length);
        buffer[length] = 0;
    }
}
