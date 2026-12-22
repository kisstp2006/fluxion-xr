// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;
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
internal static unsafe partial class Entry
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
        new("xrCreateSession", (nint)(delegate* unmanaged<ulong, SessionCreateInfo*, ulong*, XrResult>)&CreateSession),
        new("xrDestroySession", (nint)(delegate* unmanaged<ulong, XrResult>)&DestroySession),
        new("xrBeginSession", (nint)(delegate* unmanaged<ulong, SessionBeginInfo*, XrResult>)&BeginSession),
        new("xrEndSession", (nint)(delegate* unmanaged<ulong, XrResult>)&EndSession),
        new("xrRequestExitSession", (nint)(delegate* unmanaged<ulong, XrResult>)&RequestExitSession),
        new("xrCreateSwapchain", (nint)(delegate* unmanaged<ulong, SwapchainCreateInfo*, ulong*, XrResult>)&CreateSwapchain),
        new("xrDestroySwapchain", (nint)(delegate* unmanaged<ulong, XrResult>)&DestroySwapchain),
        new("xrEnumerateSwapchainFormats", (nint)(delegate* unmanaged<ulong, uint, uint*, long*, XrResult>)&EnumerateSwapchainFormats),
        new("xrEnumerateSwapchainImages", (nint)(delegate* unmanaged<ulong, uint, uint*, SwapchainImageBaseHeader*, XrResult>)&EnumerateSwapchainImages),
        new("xrAcquireSwapchainImage", (nint)(delegate* unmanaged<ulong, SwapchainImageAcquireInfo*, uint*, XrResult>)&AcquireSwapchainImage),
        new("xrWaitSwapchainImage", (nint)(delegate* unmanaged<ulong, SwapchainImageWaitInfo*, XrResult>)&WaitSwapchainImage),
        new("xrReleaseSwapchainImage", (nint)(delegate* unmanaged<ulong, SwapchainImageReleaseInfo*, XrResult>)&ReleaseSwapchainImage),
        new("xrEnumerateReferenceSpaces", (nint)(delegate* unmanaged<ulong, uint, uint*, ReferenceSpaceType*, XrResult>)&EnumerateReferenceSpaces),
        new("xrCreateReferenceSpace", (nint)(delegate* unmanaged<ulong, ReferenceSpaceCreateInfo*, ulong*, XrResult>)&CreateReferenceSpace),
        new("xrGetReferenceSpaceBoundsRect", (nint)(delegate* unmanaged<ulong, ReferenceSpaceType, Extent2Df*, XrResult>)&GetReferenceSpaceBoundsRect),
        new("xrDestroySpace", (nint)(delegate* unmanaged<ulong, XrResult>)&DestroySpace),
        new("xrLocateSpace", (nint)(delegate* unmanaged<ulong, ulong, long, Native.SpaceLocation*, XrResult>)&LocateSpace),
        new("xrWaitFrame", (nint)(delegate* unmanaged<ulong, FrameWaitInfo*, Native.FrameState*, XrResult>)&WaitFrame),
        new("xrBeginFrame", (nint)(delegate* unmanaged<ulong, FrameBeginInfo*, XrResult>)&BeginFrame),
        new("xrEndFrame", (nint)(delegate* unmanaged<ulong, FrameEndInfo*, XrResult>)&EndFrame),
        new("xrLocateViews", (nint)(delegate* unmanaged<ulong, ViewLocateInfo*, ViewState*, uint, uint*, Native.View*, XrResult>)&LocateViews),
        new("xrEnumerateDisplayRefreshRatesFB", (nint)(delegate* unmanaged<ulong, uint, uint*, float*, XrResult>)&EnumerateDisplayRefreshRates, XrExtensions.RefreshRate),
        new("xrGetDisplayRefreshRateFB", (nint)(delegate* unmanaged<ulong, float*, XrResult>)&GetDisplayRefreshRate, XrExtensions.RefreshRate),
        new("xrRequestDisplayRefreshRateFB", (nint)(delegate* unmanaged<ulong, float, XrResult>)&RequestDisplayRefreshRate, XrExtensions.RefreshRate),
        new("xrGetVisibilityMaskKHR", (nint)(delegate* unmanaged<ulong, ViewConfigurationType, uint, VisibilityMaskType, VisibilityMaskKHR*, XrResult>)&GetVisibilityMask, XrExtensions.VisibilityMask),
        new("xrCreateHandTrackerEXT", (nint)(delegate* unmanaged<ulong, HandTrackerCreateInfoEXT*, ulong*, XrResult>)&CreateHandTracker, XrExtensions.HandTracking),
        new("xrDestroyHandTrackerEXT", (nint)(delegate* unmanaged<ulong, XrResult>)&DestroyHandTracker, XrExtensions.HandTracking),
        new("xrLocateHandJointsEXT", (nint)(delegate* unmanaged<ulong, HandJointsLocateInfoEXT*, HandJointLocationsEXT*, XrResult>)&LocateHandJoints, XrExtensions.HandTracking),
        new("xrCreateActionSet", (nint)(delegate* unmanaged<ulong, ActionSetCreateInfo*, ulong*, XrResult>)&CreateActionSet),
        new("xrDestroyActionSet", (nint)(delegate* unmanaged<ulong, XrResult>)&DestroyActionSet),
        new("xrCreateAction", (nint)(delegate* unmanaged<ulong, ActionCreateInfo*, ulong*, XrResult>)&CreateAction),
        new("xrDestroyAction", (nint)(delegate* unmanaged<ulong, XrResult>)&DestroyAction),
        new("xrSuggestInteractionProfileBindings", (nint)(delegate* unmanaged<ulong, InteractionProfileSuggestedBinding*, XrResult>)&SuggestInteractionProfileBindings),
        new("xrAttachSessionActionSets", (nint)(delegate* unmanaged<ulong, SessionActionSetsAttachInfo*, XrResult>)&AttachSessionActionSets),
        new("xrGetCurrentInteractionProfile", (nint)(delegate* unmanaged<ulong, ulong, InteractionProfileState*, XrResult>)&GetCurrentInteractionProfile),
        new("xrSyncActions", (nint)(delegate* unmanaged<ulong, ActionsSyncInfo*, XrResult>)&SyncActions),
        new("xrGetActionStateBoolean", (nint)(delegate* unmanaged<ulong, ActionStateGetInfo*, ActionStateBoolean*, XrResult>)&GetActionStateBoolean),
        new("xrGetActionStateFloat", (nint)(delegate* unmanaged<ulong, ActionStateGetInfo*, ActionStateFloat*, XrResult>)&GetActionStateFloat),
        new("xrGetActionStateVector2f", (nint)(delegate* unmanaged<ulong, ActionStateGetInfo*, ActionStateVector2f*, XrResult>)&GetActionStateVector2f),
        new("xrGetActionStatePose", (nint)(delegate* unmanaged<ulong, ActionStateGetInfo*, ActionStatePose*, XrResult>)&GetActionStatePose),
        new("xrCreateActionSpace", (nint)(delegate* unmanaged<ulong, ActionSpaceCreateInfo*, ulong*, XrResult>)&CreateActionSpace),
        new("xrApplyHapticFeedback", (nint)(delegate* unmanaged<ulong, HapticActionInfo*, HapticBaseHeader*, XrResult>)&ApplyHapticFeedback),
        new("xrStopHapticFeedback", (nint)(delegate* unmanaged<ulong, HapticActionInfo*, XrResult>)&StopHapticFeedback),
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
    private const ulong AdapterLuid = (ulong)AdapterLuidHighPart << 32 | AdapterLuidLowPart;
    private const int MaxLayerCount = SimulatedFrame.MaxLayers;
    private const uint VendorId = 0x1AF4;
    private const uint RecommendedSamples = 1;
    private const uint MaxSamples = 4;

    // The Vulkan structures the simulated runtime reads back from the application's loader, by their numbers: the identity properties that
    // carry a device's LUID, asked for through the properties structure that chains them. Only these two are used, so they are laid out here.
    private const int VulkanPhysicalDeviceProperties2Type = 1000059001;
    private const int VulkanPhysicalDeviceIdPropertiesType = 1000071004;
    private const int VulkanUuidSize = 16;
    private const int VulkanLuidSize = 8;
    private const int VulkanPropertiesSize = 824;
    private const int VulkanIncomplete = 5;
    private const int MaxVulkanPhysicalDevices = 16;

    private struct VulkanPhysicalDeviceProperties2
    {
        public int Type;
        public void* Next;
        public fixed byte Properties[VulkanPropertiesSize];
    }

    private struct VulkanPhysicalDeviceIdProperties
    {
        public int Type;
        public void* Next;
        public fixed byte DeviceUuid[VulkanUuidSize];
        public fixed byte DriverUuid[VulkanUuidSize];
        public ulong DeviceLuid;
        public uint DeviceNodeMask;
        public uint DeviceLuidValid;
    }

    // The start every structure of a Next chain has; it is only ever read through pointers.
#pragma warning disable CS0649
    private struct ChainHeader
    {
        public StructureType Type;
        public ChainHeader* Next;
    }
#pragma warning restore CS0649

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
        var runtime = SimulatedRuntime.Current;
        if (runtime == null)
            return XrResult.ErrorHandleInvalid;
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
            if (runtime.WithheldFunctions.Contains(Encoding.ASCII.GetString(entry.Name)))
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
        var runtime = SimulatedRuntime.Current!;
        runtime.RecordDestruction("xrDestroyInstance");
        // The runtime takes the instance's sessions with it, as the specification has it.
        foreach (var session in runtime.Handles.All<SimulatedSession>().Where(session => session.Instance == simulatedInstance).ToList())
            runtime.Handles.Remove(session);
        // So do its action sets, and their actions.
        foreach (var action in runtime.Handles.All<SimulatedAction>().Where(action => action.Set.Instance == simulatedInstance).ToList())
            runtime.Handles.Remove(action);
        foreach (var set in runtime.Handles.All<SimulatedActionSet>().Where(set => set.Instance == simulatedInstance).ToList())
            runtime.Handles.Remove(set);
        runtime.Handles.Remove(simulatedInstance);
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
            return simulatedInstance.Lost ? XrResult.ErrorInstanceLost : XrResult.EventUnavailable;
        simulatedEvent.WriteTo(buffer);
        // The program is told the state now, so this is when the session is in it.
        if (simulatedEvent.Type == StructureType.EventDataSessionStateChanged
            && SimulatedRuntime.Current!.Handles.Find<SimulatedSession>(simulatedEvent.Session) is { } session)
            session.State = simulatedEvent.State;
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
        FindInstance(instance)!.RequirementsAsked.Add(GraphicsApi.D3D11);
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
        FindInstance(instance)!.RequirementsAsked.Add(GraphicsApi.D3D12);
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
        FindInstance(instance)!.RequirementsAsked.Add(GraphicsApi.Vulkan);
        requirements->MinApiVersionSupported = XrVersion.Make(1, 0, 0);
        requirements->MaxApiVersionSupported = XrVersion.Make(1, 3, 0);
        return XrResult.Success;
    }

    // The Vulkan functions use the application's own Vulkan loader, as a real runtime does: they remember the Vulkan instance that
    // xrCreateVulkanInstanceKHR made and the function it was made through, and ask the loader about that instance only, which is all a
    // real loader answers for the functions that belong to an instance.
    [UnmanagedCallersOnly]
    private static XrResult CreateVulkanInstance(ulong instance, VulkanInstanceCreateInfoKHR* info, nint* vulkanInstance, int* vulkanResult)
    {
        var check = CheckSystem(instance, info == null ? SimulatedRuntime.SystemId : info->SystemId);
        if (check != XrResult.Success)
            return check;
        if (info == null || vulkanInstance == null || vulkanResult == null || info->Type != StructureType.VulkanInstanceCreateInfoKHR
            || info->PfnGetInstanceProcAddr == 0 || info->VulkanCreateInfo == null)
            return XrResult.ErrorValidationFailure;

        // vkCreateInstance is the one function a loader gives without an instance.
        var create = (delegate* unmanaged<void*, void*, nint*, int>)GetVulkanFunction(info->PfnGetInstanceProcAddr, 0, "vkCreateInstance\0"u8);
        if (create == null)
            return XrResult.ErrorRuntimeFailure;
        *vulkanResult = create(info->VulkanCreateInfo, info->VulkanAllocator, vulkanInstance);
        if (*vulkanResult == 0)
        {
            var simulatedInstance = FindInstance(instance)!;
            simulatedInstance.VulkanInstance = *vulkanInstance;
            simulatedInstance.VulkanGetInstanceProcAddr = info->PfnGetInstanceProcAddr;
        }
        return XrResult.Success;
    }

    // The device to make the session's Vulkan device on is the application's physical device on the simulated adapter, which the
    // runtime finds as a real one does: it lists the devices of the instance and reads each one's LUID, and takes the first when none
    // matches, or when the loader cannot say.
    [UnmanagedCallersOnly]
    private static XrResult GetVulkanGraphicsDevice2(ulong instance, VulkanGraphicsDeviceGetInfoKHR* info, nint* physicalDevice)
    {
        var check = CheckSystem(instance, info == null ? SimulatedRuntime.SystemId : info->SystemId);
        if (check != XrResult.Success)
            return check;
        if (info == null || physicalDevice == null || info->Type != StructureType.VulkanGraphicsDeviceGetInfoKHR || info->VulkanInstance == 0)
            return XrResult.ErrorValidationFailure;
        var simulatedInstance = FindInstance(instance)!;
        // The Vulkan instance must be the one xrCreateVulkanInstanceKHR made: the runtime has no other loader to ask.
        if (simulatedInstance.VulkanInstance == 0 || info->VulkanInstance != simulatedInstance.VulkanInstance)
            return XrResult.ErrorValidationFailure;

        var enumerate = (delegate* unmanaged<nint, uint*, nint*, int>)GetVulkanFunction(simulatedInstance.VulkanGetInstanceProcAddr, info->VulkanInstance,
                                                                                          "vkEnumeratePhysicalDevices\0"u8);
        if (enumerate == null)
            return XrResult.ErrorRuntimeFailure;
        var devices = stackalloc nint[MaxVulkanPhysicalDevices];
        var count = (uint)MaxVulkanPhysicalDevices;
        var vulkanResult = enumerate(info->VulkanInstance, &count, devices);
        if ((vulkanResult != 0 && vulkanResult != VulkanIncomplete) || count == 0)
            return XrResult.ErrorRuntimeFailure;

        var getProperties = (delegate* unmanaged<nint, VulkanPhysicalDeviceProperties2*, void>)GetVulkanFunction(
            simulatedInstance.VulkanGetInstanceProcAddr, info->VulkanInstance, "vkGetPhysicalDeviceProperties2\0"u8);
        *physicalDevice = devices[0];
        if (getProperties == null)
            return XrResult.Success;
        for (var index = 0; index < count; index++)
        {
            var identity = new VulkanPhysicalDeviceIdProperties { Type = VulkanPhysicalDeviceIdPropertiesType };
            var properties = new VulkanPhysicalDeviceProperties2 { Type = VulkanPhysicalDeviceProperties2Type, Next = &identity };
            getProperties(devices[index], &properties);
            if (identity.DeviceLuidValid != 0 && identity.DeviceLuid == AdapterLuid)
            {
                *physicalDevice = devices[index];
                break;
            }
        }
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
        var simulatedInstance = FindInstance(instance)!;
        if (simulatedInstance.VulkanInstance == 0)
            return XrResult.ErrorValidationFailure;

        // vkCreateDevice belongs to the Vulkan instance, and a real loader gives it for no other.
        var create = (delegate* unmanaged<nint, void*, void*, nint*, int>)GetVulkanFunction(info->PfnGetInstanceProcAddr, simulatedInstance.VulkanInstance,
                                                                                            "vkCreateDevice\0"u8);
        if (create == null)
            return XrResult.ErrorRuntimeFailure;
        *vulkanResult = create(info->VulkanPhysicalDevice, info->VulkanCreateInfo, info->VulkanAllocator, vulkanDevice);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult CreateSession(ulong instance, SessionCreateInfo* info, ulong* session)
    {
        var simulatedInstance = FindInstance(instance);
        if (simulatedInstance == null)
            return XrResult.ErrorHandleInvalid;
        if (simulatedInstance.Lost)
            return XrResult.ErrorInstanceLost;
        if (info == null || session == null || info->Type != StructureType.SessionCreateInfo)
            return XrResult.ErrorValidationFailure;
        if (info->SystemId != SimulatedRuntime.SystemId)
            return XrResult.ErrorSystemInvalid;

        // The chain must hold one graphics binding; structures of other kinds in it are not this function's business.
        GraphicsApi? api = null;
        GraphicsBinding binding = default;
        var bindingUsable = false;
        for (var link = (ChainHeader*)info->Next; link != null; link = (ChainHeader*)link->Next)
        {
            GraphicsApi bindingApi;
            bool usable;
            GraphicsBinding linkBinding;
            switch (link->Type)
            {
                case StructureType.GraphicsBindingD3D11KHR:
                    bindingApi = GraphicsApi.D3D11;
                    usable = ((GraphicsBindingD3D11KHR*)link)->Device != null;
                    linkBinding = GraphicsBinding.D3D11((nint)((GraphicsBindingD3D11KHR*)link)->Device);
                    break;
                case StructureType.GraphicsBindingD3D12KHR:
                    bindingApi = GraphicsApi.D3D12;
                    usable = ((GraphicsBindingD3D12KHR*)link)->Device != null && ((GraphicsBindingD3D12KHR*)link)->Queue != null;
                    linkBinding = GraphicsBinding.D3D12((nint)((GraphicsBindingD3D12KHR*)link)->Device, (nint)((GraphicsBindingD3D12KHR*)link)->Queue);
                    break;
                case StructureType.GraphicsBindingVulkan2KHR:
                    var vulkan = (GraphicsBindingVulkan2KHR*)link;
                    bindingApi = GraphicsApi.Vulkan;
                    usable = vulkan->Instance != 0 && vulkan->PhysicalDevice != 0 && vulkan->Device != 0;
                    linkBinding = GraphicsBinding.Vulkan(vulkan->Instance, vulkan->PhysicalDevice, vulkan->Device, vulkan->QueueFamilyIndex, vulkan->QueueIndex);
                    break;
                default:
                    continue;
            }
            if (api != null)
                return XrResult.ErrorValidationFailure;
            api = bindingApi;
            binding = linkBinding;
            bindingUsable = usable;
        }
        if (api is not { } graphicsApi)
            return XrResult.ErrorGraphicsDeviceInvalid;
        var extension = graphicsApi switch { GraphicsApi.D3D11 => XrExtensions.D3D11, GraphicsApi.D3D12 => XrExtensions.D3D12, _ => XrExtensions.Vulkan2 };
        if (!simulatedInstance.Extensions.Contains(extension))
            return XrResult.ErrorGraphicsDeviceInvalid;
        if (!simulatedInstance.RequirementsAsked.Contains(graphicsApi))
            return XrResult.ErrorGraphicsRequirementsCallMissing;
        if (!bindingUsable)
            return XrResult.ErrorGraphicsDeviceInvalid;

        var runtime = SimulatedRuntime.Current!;
        // Meta's runtime gives an instance one session at a time; a program that makes a second one learns it here, not in the headset.
        foreach (var other in runtime.Handles.All<SimulatedSession>())
            if (other.Instance == simulatedInstance)
                return XrResult.ErrorLimitReached;
        var rates = runtime.Headset.RefreshRates;
        var simulatedSession = new SimulatedSession(simulatedInstance, binding, rates.Length > 0 ? rates[0] : 0f);
        *session = runtime.Handles.Add(simulatedSession);
        simulatedSession.Tell(SessionState.Idle);
        simulatedSession.Tell(SessionState.Ready);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult DestroySession(ulong session)
    {
        var runtime = SimulatedRuntime.Current;
        if (runtime == null)
            return XrResult.ErrorHandleInvalid;
        runtime.RecordDestruction("xrDestroySession");
        var simulatedSession = runtime.Handles.Find<SimulatedSession>(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (runtime.FailSessionDestruction)
            return XrResult.ErrorRuntimeFailure;
        // The swapchains, spaces and hand trackers of a session go with it.
        foreach (var swapchain in simulatedSession.Swapchains)
            ReleaseSwapchain(runtime, swapchain);
        simulatedSession.Swapchains.Clear();
        foreach (var space in simulatedSession.Spaces)
            runtime.Handles.Remove(space);
        simulatedSession.Spaces.Clear();
        foreach (var tracker in runtime.Handles.All<SimulatedHandTracker>())
            if (tracker.Session == simulatedSession)
                runtime.Handles.Remove(tracker);
        runtime.Handles.Remove(simulatedSession);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult BeginSession(ulong session, SessionBeginInfo* info)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (info == null || info->Type != StructureType.SessionBeginInfo)
            return XrResult.ErrorValidationFailure;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        if (simulatedSession.Running)
            return XrResult.ErrorSessionRunning;
        if (simulatedSession.State != SessionState.Ready)
            return XrResult.ErrorSessionNotReady;
        if (info->PrimaryViewConfigurationType != ViewConfigurationType.PrimaryStereo)
            return XrResult.ErrorViewConfigurationTypeUnsupported;

        simulatedSession.Running = true;
        simulatedSession.ResetFrames();
        simulatedSession.Tell(SessionState.Synchronized);
        simulatedSession.Tell(SessionState.Visible);
        simulatedSession.Tell(SessionState.Focused);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult EndSession(ulong session)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        if (!simulatedSession.Running)
            return XrResult.ErrorSessionNotRunning;
        if (simulatedSession.State != SessionState.Stopping)
            return XrResult.ErrorSessionNotStopping;

        simulatedSession.Running = false;
        simulatedSession.ResetFrames();
        simulatedSession.Tell(SessionState.Idle);
        if (simulatedSession.ExitRequested)
            simulatedSession.Tell(SessionState.Exiting);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult RequestExitSession(ulong session)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        if (!simulatedSession.Running)
            return XrResult.ErrorSessionNotRunning;

        simulatedSession.ExitRequested = true;
        simulatedSession.Tell(SessionState.Stopping);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult EnumerateDisplayRefreshRates(ulong session, uint capacity, uint* count, float* rates)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;

        var supported = SimulatedRuntime.Current!.Headset.RefreshRates;
        var result = Reserve(capacity, count, rates, supported.Length);
        if (capacity == 0 || result != XrResult.Success)
            return result;
        supported.CopyTo(new Span<float>(rates, supported.Length));
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult GetDisplayRefreshRate(ulong session, float* rate)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (rate == null)
            return XrResult.ErrorValidationFailure;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        *rate = simulatedSession.RefreshRate;
        return XrResult.Success;
    }

    // A rate of zero asks for the runtime's own choice, which is the first of its rates.
    [UnmanagedCallersOnly]
    private static XrResult RequestDisplayRefreshRate(ulong session, float rate)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;

        var supported = SimulatedRuntime.Current!.Headset.RefreshRates;
        if (rate == 0f && supported.Length > 0)
            rate = supported[0];
        if (rate != 0f && Array.IndexOf(supported, rate) < 0)
            return XrResult.ErrorDisplayRefreshRateUnsupportedFB;
        if (rate != simulatedSession.RefreshRate)
        {
            simulatedSession.Instance.Post(SimulatedEvent.RefreshRateChanged(simulatedSession.RefreshRate, rate));
            simulatedSession.RefreshRate = rate;
        }
        return XrResult.Success;
    }

    // Both arrays of the mask follow the two-call idiom together: the counts are always written, two capacities of zero ask for nothing
    // else, and a capacity below its count is refused.
    [UnmanagedCallersOnly]
    private static XrResult GetVisibilityMask(ulong session, ViewConfigurationType viewConfiguration, uint viewIndex, VisibilityMaskType type, VisibilityMaskKHR* mask)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (mask == null || mask->Type != StructureType.VisibilityMaskKHR)
            return XrResult.ErrorValidationFailure;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        if (viewConfiguration != ViewConfigurationType.PrimaryStereo)
            return XrResult.ErrorViewConfigurationTypeUnsupported;
        if (viewIndex >= SimulatedRuntime.EyeCount
            || type is not (VisibilityMaskType.HiddenTriangleMesh or VisibilityMaskType.VisibleTriangleMesh or VisibilityMaskType.LineLoop)
            || (mask->VertexCapacityInput != 0 && mask->Vertices == null) || (mask->IndexCapacityInput != 0 && mask->Indices == null))
            return XrResult.ErrorValidationFailure;

        var mesh = SimulatedRuntime.Current!.VisibilityMask((int)viewIndex).Mesh(type);
        mask->VertexCountOutput = (uint)mesh.Vertices.Length;
        mask->IndexCountOutput = (uint)mesh.Indices.Length;
        if (mask->VertexCapacityInput == 0 && mask->IndexCapacityInput == 0)
            return XrResult.Success;
        if (mask->VertexCapacityInput < mesh.Vertices.Length || mask->IndexCapacityInput < mesh.Indices.Length)
            return XrResult.ErrorSizeInsufficient;
        mesh.Vertices.CopyTo(new Span<Vector2>(mask->Vertices, mesh.Vertices.Length));
        mesh.Indices.CopyTo(new Span<uint>(mask->Indices, mesh.Indices.Length));
        return XrResult.Success;
    }

    private static bool IsGlobal(byte[] name) => GlobalFunctionNames.Any(global => global.AsSpan().SequenceEqual(name));

    private static SimulatedSession? FindSession(ulong handle) => SimulatedRuntime.Current?.Handles.Find<SimulatedSession>(handle);

    private static SimulatedInstance? FindInstance(ulong handle) => SimulatedRuntime.Current?.Handles.Find<SimulatedInstance>(handle);

    // The instance must exist and the system id must be the simulated headset's.
    private static XrResult CheckSystem(ulong instance, ulong systemId)
    {
        var simulatedInstance = FindInstance(instance);
        if (simulatedInstance == null)
            return XrResult.ErrorHandleInvalid;
        if (simulatedInstance.Lost)
            return XrResult.ErrorInstanceLost;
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

    private static nint GetVulkanFunction(nint vkGetInstanceProcAddr, nint vulkanInstance, ReadOnlySpan<byte> terminatedName)
    {
        fixed (byte* name = terminatedName)
            return ((delegate* unmanaged<nint, byte*, nint>)vkGetInstanceProcAddr)(vulkanInstance, name);
    }

    // Copies the text and its terminating zero into a buffer of the given size, cutting the text short where it does not fit.
    private static void WriteText(byte* buffer, int size, string text)
    {
        System.Text.Unicode.Utf8.FromUtf16(text, new Span<byte>(buffer, size - 1), out _, out var length);
        buffer[length] = 0;
    }
}
