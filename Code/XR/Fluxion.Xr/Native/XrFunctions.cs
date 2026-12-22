// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Fluxion.Xr.Native;

/// <summary>
/// The functions that need no instance: the runtime gives them out for a null instance handle.
/// </summary>
public sealed unsafe class XrGlobalFunctions
{
    public delegate* unmanaged<byte*, uint, uint*, ExtensionProperties*, XrResult> EnumerateInstanceExtensionProperties;
    public delegate* unmanaged<InstanceCreateInfo*, ulong*, XrResult> CreateInstance;

    /// <summary>Looks the functions up through the runtime's <c>xrGetInstanceProcAddr</c>.</summary>
    public static XrGlobalFunctions Load(nint getInstanceProcAddr)
    {
        var lookup = new FunctionLookup(getInstanceProcAddr, XrConstants.NullHandle);
        return new XrGlobalFunctions
        {
            EnumerateInstanceExtensionProperties = (delegate* unmanaged<byte*, uint, uint*, ExtensionProperties*, XrResult>)lookup.Required("xrEnumerateInstanceExtensionProperties"u8),
            CreateInstance = (delegate* unmanaged<InstanceCreateInfo*, ulong*, XrResult>)lookup.Required("xrCreateInstance"u8),
        };
    }
}

/// <summary>
/// The functions of one instance, looked up through <c>xrGetInstanceProcAddr</c> when the instance is made. A function of an extension
/// is looked up only when its extension is enabled, and is null otherwise.
/// </summary>
public sealed unsafe class XrFunctions
{
    // The core functions.
    public delegate* unmanaged<ulong, XrResult> DestroyInstance;
    public delegate* unmanaged<ulong, InstanceProperties*, XrResult> GetInstanceProperties;
    public delegate* unmanaged<ulong, EventDataBuffer*, XrResult> PollEvent;
    public delegate* unmanaged<ulong, byte*, ulong*, XrResult> StringToPath;
    public delegate* unmanaged<ulong, ulong, uint, uint*, byte*, XrResult> PathToString;
    public delegate* unmanaged<ulong, SystemGetInfo*, ulong*, XrResult> GetSystem;
    public delegate* unmanaged<ulong, ulong, SystemProperties*, XrResult> GetSystemProperties;
    public delegate* unmanaged<ulong, ulong, ViewConfigurationType, uint, uint*, ViewConfigurationView*, XrResult> EnumerateViewConfigurationViews;
    public delegate* unmanaged<ulong, ulong, ViewConfigurationType, uint, uint*, EnvironmentBlendMode*, XrResult> EnumerateEnvironmentBlendModes;

    public delegate* unmanaged<ulong, SessionCreateInfo*, ulong*, XrResult> CreateSession;
    public delegate* unmanaged<ulong, XrResult> DestroySession;
    public delegate* unmanaged<ulong, SessionBeginInfo*, XrResult> BeginSession;
    public delegate* unmanaged<ulong, XrResult> EndSession;
    public delegate* unmanaged<ulong, XrResult> RequestExitSession;

    public delegate* unmanaged<ulong, SwapchainCreateInfo*, ulong*, XrResult> CreateSwapchain;
    public delegate* unmanaged<ulong, XrResult> DestroySwapchain;
    public delegate* unmanaged<ulong, uint, uint*, long*, XrResult> EnumerateSwapchainFormats;
    public delegate* unmanaged<ulong, uint, uint*, SwapchainImageBaseHeader*, XrResult> EnumerateSwapchainImages;
    public delegate* unmanaged<ulong, SwapchainImageAcquireInfo*, uint*, XrResult> AcquireSwapchainImage;
    public delegate* unmanaged<ulong, SwapchainImageWaitInfo*, XrResult> WaitSwapchainImage;
    public delegate* unmanaged<ulong, SwapchainImageReleaseInfo*, XrResult> ReleaseSwapchainImage;

    public delegate* unmanaged<ulong, uint, uint*, ReferenceSpaceType*, XrResult> EnumerateReferenceSpaces;
    public delegate* unmanaged<ulong, ReferenceSpaceCreateInfo*, ulong*, XrResult> CreateReferenceSpace;
    public delegate* unmanaged<ulong, ReferenceSpaceType, Extent2Df*, XrResult> GetReferenceSpaceBoundsRect;
    public delegate* unmanaged<ulong, XrResult> DestroySpace;
    public delegate* unmanaged<ulong, ulong, long, SpaceLocation*, XrResult> LocateSpace;

    public delegate* unmanaged<ulong, FrameWaitInfo*, FrameState*, XrResult> WaitFrame;
    public delegate* unmanaged<ulong, FrameBeginInfo*, XrResult> BeginFrame;
    public delegate* unmanaged<ulong, FrameEndInfo*, XrResult> EndFrame;
    public delegate* unmanaged<ulong, ViewLocateInfo*, ViewState*, uint, uint*, View*, XrResult> LocateViews;

    public delegate* unmanaged<ulong, ActionSetCreateInfo*, ulong*, XrResult> CreateActionSet;
    public delegate* unmanaged<ulong, XrResult> DestroyActionSet;
    public delegate* unmanaged<ulong, ActionCreateInfo*, ulong*, XrResult> CreateAction;
    public delegate* unmanaged<ulong, XrResult> DestroyAction;
    public delegate* unmanaged<ulong, InteractionProfileSuggestedBinding*, XrResult> SuggestInteractionProfileBindings;
    public delegate* unmanaged<ulong, SessionActionSetsAttachInfo*, XrResult> AttachSessionActionSets;
    public delegate* unmanaged<ulong, ulong, InteractionProfileState*, XrResult> GetCurrentInteractionProfile;
    public delegate* unmanaged<ulong, ActionsSyncInfo*, XrResult> SyncActions;
    public delegate* unmanaged<ulong, ActionStateGetInfo*, ActionStateBoolean*, XrResult> GetActionStateBoolean;
    public delegate* unmanaged<ulong, ActionStateGetInfo*, ActionStateFloat*, XrResult> GetActionStateFloat;
    public delegate* unmanaged<ulong, ActionStateGetInfo*, ActionStateVector2f*, XrResult> GetActionStateVector2f;
    public delegate* unmanaged<ulong, ActionStateGetInfo*, ActionStatePose*, XrResult> GetActionStatePose;
    public delegate* unmanaged<ulong, ActionSpaceCreateInfo*, ulong*, XrResult> CreateActionSpace;
    public delegate* unmanaged<ulong, HapticActionInfo*, HapticBaseHeader*, XrResult> ApplyHapticFeedback;
    public delegate* unmanaged<ulong, HapticActionInfo*, XrResult> StopHapticFeedback;

    // XR_KHR_D3D11_enable
    public delegate* unmanaged<ulong, ulong, GraphicsRequirementsD3D11KHR*, XrResult> GetD3D11GraphicsRequirementsKHR;

    // XR_KHR_D3D12_enable
    public delegate* unmanaged<ulong, ulong, GraphicsRequirementsD3D12KHR*, XrResult> GetD3D12GraphicsRequirementsKHR;

    // XR_KHR_vulkan_enable2
    public delegate* unmanaged<ulong, ulong, GraphicsRequirementsVulkan2KHR*, XrResult> GetVulkanGraphicsRequirements2KHR;
    public delegate* unmanaged<ulong, VulkanInstanceCreateInfoKHR*, nint*, int*, XrResult> CreateVulkanInstanceKHR;
    public delegate* unmanaged<ulong, VulkanGraphicsDeviceGetInfoKHR*, nint*, XrResult> GetVulkanGraphicsDevice2KHR;
    public delegate* unmanaged<ulong, VulkanDeviceCreateInfoKHR*, nint*, int*, XrResult> CreateVulkanDeviceKHR;

    // XR_KHR_visibility_mask
    public delegate* unmanaged<ulong, ViewConfigurationType, uint, VisibilityMaskType, VisibilityMaskKHR*, XrResult> GetVisibilityMaskKHR;

    // XR_EXT_hand_tracking
    public delegate* unmanaged<ulong, HandTrackerCreateInfoEXT*, ulong*, XrResult> CreateHandTrackerEXT;
    public delegate* unmanaged<ulong, XrResult> DestroyHandTrackerEXT;
    public delegate* unmanaged<ulong, HandJointsLocateInfoEXT*, HandJointLocationsEXT*, XrResult> LocateHandJointsEXT;

    // XR_FB_display_refresh_rate
    public delegate* unmanaged<ulong, uint, uint*, float*, XrResult> EnumerateDisplayRefreshRatesFB;
    public delegate* unmanaged<ulong, float*, XrResult> GetDisplayRefreshRateFB;
    public delegate* unmanaged<ulong, float, XrResult> RequestDisplayRefreshRateFB;

    /// <summary>Looks the instance's functions up, those of the extensions in <paramref name="enabledExtensions"/> included.</summary>
    public static XrFunctions Load(nint getInstanceProcAddr, ulong instance, IReadOnlyCollection<string> enabledExtensions)
    {
        var lookup = new FunctionLookup(getInstanceProcAddr, instance);
        var functions = new XrFunctions
        {
            DestroyInstance = (delegate* unmanaged<ulong, XrResult>)lookup.Required("xrDestroyInstance"u8),
            GetInstanceProperties = (delegate* unmanaged<ulong, InstanceProperties*, XrResult>)lookup.Required("xrGetInstanceProperties"u8),
            PollEvent = (delegate* unmanaged<ulong, EventDataBuffer*, XrResult>)lookup.Required("xrPollEvent"u8),
            StringToPath = (delegate* unmanaged<ulong, byte*, ulong*, XrResult>)lookup.Required("xrStringToPath"u8),
            PathToString = (delegate* unmanaged<ulong, ulong, uint, uint*, byte*, XrResult>)lookup.Required("xrPathToString"u8),
            GetSystem = (delegate* unmanaged<ulong, SystemGetInfo*, ulong*, XrResult>)lookup.Required("xrGetSystem"u8),
            GetSystemProperties = (delegate* unmanaged<ulong, ulong, SystemProperties*, XrResult>)lookup.Required("xrGetSystemProperties"u8),
            EnumerateViewConfigurationViews = (delegate* unmanaged<ulong, ulong, ViewConfigurationType, uint, uint*, ViewConfigurationView*, XrResult>)lookup.Required("xrEnumerateViewConfigurationViews"u8),
            EnumerateEnvironmentBlendModes = (delegate* unmanaged<ulong, ulong, ViewConfigurationType, uint, uint*, EnvironmentBlendMode*, XrResult>)lookup.Required("xrEnumerateEnvironmentBlendModes"u8),
            CreateSession = (delegate* unmanaged<ulong, SessionCreateInfo*, ulong*, XrResult>)lookup.Required("xrCreateSession"u8),
            DestroySession = (delegate* unmanaged<ulong, XrResult>)lookup.Required("xrDestroySession"u8),
            BeginSession = (delegate* unmanaged<ulong, SessionBeginInfo*, XrResult>)lookup.Required("xrBeginSession"u8),
            EndSession = (delegate* unmanaged<ulong, XrResult>)lookup.Required("xrEndSession"u8),
            RequestExitSession = (delegate* unmanaged<ulong, XrResult>)lookup.Required("xrRequestExitSession"u8),
            CreateSwapchain = (delegate* unmanaged<ulong, SwapchainCreateInfo*, ulong*, XrResult>)lookup.Required("xrCreateSwapchain"u8),
            DestroySwapchain = (delegate* unmanaged<ulong, XrResult>)lookup.Required("xrDestroySwapchain"u8),
            EnumerateSwapchainFormats = (delegate* unmanaged<ulong, uint, uint*, long*, XrResult>)lookup.Required("xrEnumerateSwapchainFormats"u8),
            EnumerateSwapchainImages = (delegate* unmanaged<ulong, uint, uint*, SwapchainImageBaseHeader*, XrResult>)lookup.Required("xrEnumerateSwapchainImages"u8),
            AcquireSwapchainImage = (delegate* unmanaged<ulong, SwapchainImageAcquireInfo*, uint*, XrResult>)lookup.Required("xrAcquireSwapchainImage"u8),
            WaitSwapchainImage = (delegate* unmanaged<ulong, SwapchainImageWaitInfo*, XrResult>)lookup.Required("xrWaitSwapchainImage"u8),
            ReleaseSwapchainImage = (delegate* unmanaged<ulong, SwapchainImageReleaseInfo*, XrResult>)lookup.Required("xrReleaseSwapchainImage"u8),
            EnumerateReferenceSpaces = (delegate* unmanaged<ulong, uint, uint*, ReferenceSpaceType*, XrResult>)lookup.Required("xrEnumerateReferenceSpaces"u8),
            CreateReferenceSpace = (delegate* unmanaged<ulong, ReferenceSpaceCreateInfo*, ulong*, XrResult>)lookup.Required("xrCreateReferenceSpace"u8),
            GetReferenceSpaceBoundsRect = (delegate* unmanaged<ulong, ReferenceSpaceType, Extent2Df*, XrResult>)lookup.Required("xrGetReferenceSpaceBoundsRect"u8),
            DestroySpace = (delegate* unmanaged<ulong, XrResult>)lookup.Required("xrDestroySpace"u8),
            LocateSpace = (delegate* unmanaged<ulong, ulong, long, SpaceLocation*, XrResult>)lookup.Required("xrLocateSpace"u8),
            WaitFrame = (delegate* unmanaged<ulong, FrameWaitInfo*, FrameState*, XrResult>)lookup.Required("xrWaitFrame"u8),
            BeginFrame = (delegate* unmanaged<ulong, FrameBeginInfo*, XrResult>)lookup.Required("xrBeginFrame"u8),
            EndFrame = (delegate* unmanaged<ulong, FrameEndInfo*, XrResult>)lookup.Required("xrEndFrame"u8),
            LocateViews = (delegate* unmanaged<ulong, ViewLocateInfo*, ViewState*, uint, uint*, View*, XrResult>)lookup.Required("xrLocateViews"u8),
            CreateActionSet = (delegate* unmanaged<ulong, ActionSetCreateInfo*, ulong*, XrResult>)lookup.Required("xrCreateActionSet"u8),
            DestroyActionSet = (delegate* unmanaged<ulong, XrResult>)lookup.Required("xrDestroyActionSet"u8),
            CreateAction = (delegate* unmanaged<ulong, ActionCreateInfo*, ulong*, XrResult>)lookup.Required("xrCreateAction"u8),
            DestroyAction = (delegate* unmanaged<ulong, XrResult>)lookup.Required("xrDestroyAction"u8),
            SuggestInteractionProfileBindings = (delegate* unmanaged<ulong, InteractionProfileSuggestedBinding*, XrResult>)lookup.Required("xrSuggestInteractionProfileBindings"u8),
            AttachSessionActionSets = (delegate* unmanaged<ulong, SessionActionSetsAttachInfo*, XrResult>)lookup.Required("xrAttachSessionActionSets"u8),
            GetCurrentInteractionProfile = (delegate* unmanaged<ulong, ulong, InteractionProfileState*, XrResult>)lookup.Required("xrGetCurrentInteractionProfile"u8),
            SyncActions = (delegate* unmanaged<ulong, ActionsSyncInfo*, XrResult>)lookup.Required("xrSyncActions"u8),
            GetActionStateBoolean = (delegate* unmanaged<ulong, ActionStateGetInfo*, ActionStateBoolean*, XrResult>)lookup.Required("xrGetActionStateBoolean"u8),
            GetActionStateFloat = (delegate* unmanaged<ulong, ActionStateGetInfo*, ActionStateFloat*, XrResult>)lookup.Required("xrGetActionStateFloat"u8),
            GetActionStateVector2f = (delegate* unmanaged<ulong, ActionStateGetInfo*, ActionStateVector2f*, XrResult>)lookup.Required("xrGetActionStateVector2f"u8),
            GetActionStatePose = (delegate* unmanaged<ulong, ActionStateGetInfo*, ActionStatePose*, XrResult>)lookup.Required("xrGetActionStatePose"u8),
            CreateActionSpace = (delegate* unmanaged<ulong, ActionSpaceCreateInfo*, ulong*, XrResult>)lookup.Required("xrCreateActionSpace"u8),
            ApplyHapticFeedback = (delegate* unmanaged<ulong, HapticActionInfo*, HapticBaseHeader*, XrResult>)lookup.Required("xrApplyHapticFeedback"u8),
            StopHapticFeedback = (delegate* unmanaged<ulong, HapticActionInfo*, XrResult>)lookup.Required("xrStopHapticFeedback"u8),
        };

        if (enabledExtensions.Contains(XrExtensions.D3D11))
            functions.GetD3D11GraphicsRequirementsKHR = (delegate* unmanaged<ulong, ulong, GraphicsRequirementsD3D11KHR*, XrResult>)lookup.Required("xrGetD3D11GraphicsRequirementsKHR"u8);
        if (enabledExtensions.Contains(XrExtensions.D3D12))
            functions.GetD3D12GraphicsRequirementsKHR = (delegate* unmanaged<ulong, ulong, GraphicsRequirementsD3D12KHR*, XrResult>)lookup.Required("xrGetD3D12GraphicsRequirementsKHR"u8);
        if (enabledExtensions.Contains(XrExtensions.Vulkan2))
        {
            functions.GetVulkanGraphicsRequirements2KHR = (delegate* unmanaged<ulong, ulong, GraphicsRequirementsVulkan2KHR*, XrResult>)lookup.Required("xrGetVulkanGraphicsRequirements2KHR"u8);
            functions.CreateVulkanInstanceKHR = (delegate* unmanaged<ulong, VulkanInstanceCreateInfoKHR*, nint*, int*, XrResult>)lookup.Required("xrCreateVulkanInstanceKHR"u8);
            functions.GetVulkanGraphicsDevice2KHR = (delegate* unmanaged<ulong, VulkanGraphicsDeviceGetInfoKHR*, nint*, XrResult>)lookup.Required("xrGetVulkanGraphicsDevice2KHR"u8);
            functions.CreateVulkanDeviceKHR = (delegate* unmanaged<ulong, VulkanDeviceCreateInfoKHR*, nint*, int*, XrResult>)lookup.Required("xrCreateVulkanDeviceKHR"u8);
        }
        if (enabledExtensions.Contains(XrExtensions.VisibilityMask))
            functions.GetVisibilityMaskKHR = (delegate* unmanaged<ulong, ViewConfigurationType, uint, VisibilityMaskType, VisibilityMaskKHR*, XrResult>)lookup.Required("xrGetVisibilityMaskKHR"u8);
        if (enabledExtensions.Contains(XrExtensions.HandTracking))
        {
            functions.CreateHandTrackerEXT = (delegate* unmanaged<ulong, HandTrackerCreateInfoEXT*, ulong*, XrResult>)lookup.Required("xrCreateHandTrackerEXT"u8);
            functions.DestroyHandTrackerEXT = (delegate* unmanaged<ulong, XrResult>)lookup.Required("xrDestroyHandTrackerEXT"u8);
            functions.LocateHandJointsEXT = (delegate* unmanaged<ulong, HandJointsLocateInfoEXT*, HandJointLocationsEXT*, XrResult>)lookup.Required("xrLocateHandJointsEXT"u8);
        }
        if (enabledExtensions.Contains(XrExtensions.RefreshRate))
        {
            functions.EnumerateDisplayRefreshRatesFB = (delegate* unmanaged<ulong, uint, uint*, float*, XrResult>)lookup.Required("xrEnumerateDisplayRefreshRatesFB"u8);
            functions.GetDisplayRefreshRateFB = (delegate* unmanaged<ulong, float*, XrResult>)lookup.Required("xrGetDisplayRefreshRateFB"u8);
            functions.RequestDisplayRefreshRateFB = (delegate* unmanaged<ulong, float, XrResult>)lookup.Required("xrRequestDisplayRefreshRateFB"u8);
        }
        return functions;
    }
}

/// <summary>Asks a runtime's <c>xrGetInstanceProcAddr</c> for functions by name, for one instance or, with a null handle, for none.</summary>
internal readonly unsafe struct FunctionLookup(nint getInstanceProcAddr, ulong instance)
{
    /// <summary>The function's address, or throws <see cref="XrException"/> for the call <c>xrGetInstanceProcAddr</c> when the runtime has no such function.</summary>
    internal nint Required(ReadOnlySpan<byte> name)
    {
        // The name is a literal without its terminating zero, so it is copied with one.
        Span<byte> terminated = stackalloc byte[name.Length + 1];
        name.CopyTo(terminated);
        nint function;
        XrResult result;
        fixed (byte* text = terminated)
            result = ((delegate* unmanaged<ulong, byte*, nint*, XrResult>)getInstanceProcAddr)(instance, text, &function);
        if (result < 0 || function == 0)
            throw new XrException(result < 0 ? result : XrResult.ErrorFunctionUnsupported, $"xrGetInstanceProcAddr({System.Text.Encoding.UTF8.GetString(name)})");
        return function;
    }
}
