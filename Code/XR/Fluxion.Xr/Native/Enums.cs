// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr.Native;

/// <summary>The tag at the start of each structure handed to the runtime, which says which structure it is.</summary>
public enum StructureType
{
    Unknown = 0,
    ApiLayerProperties = 1,
    ExtensionProperties = 2,
    InstanceCreateInfo = 3,
    SystemGetInfo = 4,
    SystemProperties = 5,
    ViewLocateInfo = 6,
    View = 7,
    SessionCreateInfo = 8,
    SwapchainCreateInfo = 9,
    SessionBeginInfo = 10,
    ViewState = 11,
    FrameEndInfo = 12,
    HapticVibration = 13,
    EventDataBuffer = 16,
    EventDataInstanceLossPending = 17,
    EventDataSessionStateChanged = 18,
    ActionStateBoolean = 23,
    ActionStateFloat = 24,
    ActionStateVector2f = 25,
    ActionStatePose = 27,
    ActionSetCreateInfo = 28,
    ActionCreateInfo = 29,
    InstanceProperties = 32,
    FrameWaitInfo = 33,
    CompositionLayerProjection = 35,
    CompositionLayerQuad = 36,
    ReferenceSpaceCreateInfo = 37,
    ActionSpaceCreateInfo = 38,
    EventDataReferenceSpaceChangePending = 40,
    ViewConfigurationView = 41,
    SpaceLocation = 42,
    SpaceVelocity = 43,
    FrameState = 44,
    ViewConfigurationProperties = 45,
    FrameBeginInfo = 46,
    CompositionLayerProjectionView = 48,
    EventDataEventsLost = 49,
    InteractionProfileSuggestedBinding = 51,
    EventDataInteractionProfileChanged = 52,
    InteractionProfileState = 53,
    SwapchainImageAcquireInfo = 55,
    SwapchainImageWaitInfo = 56,
    SwapchainImageReleaseInfo = 57,
    ActionStateGetInfo = 58,
    HapticActionInfo = 59,
    SessionActionSetsAttachInfo = 60,
    ActionsSyncInfo = 61,

    // XR_KHR_composition_layer_depth
    CompositionLayerDepthInfoKHR = 1000010000,

    // XR_KHR_vulkan_enable2
    GraphicsBindingVulkan2KHR = 1000025000,
    SwapchainImageVulkan2KHR = 1000025001,
    GraphicsRequirementsVulkan2KHR = 1000025002,
    VulkanInstanceCreateInfoKHR = 1000090000,
    VulkanDeviceCreateInfoKHR = 1000090001,
    VulkanGraphicsDeviceGetInfoKHR = 1000090003,

    // XR_KHR_D3D11_enable
    GraphicsBindingD3D11KHR = 1000027000,
    SwapchainImageD3D11KHR = 1000027001,
    GraphicsRequirementsD3D11KHR = 1000027002,

    // XR_KHR_D3D12_enable
    GraphicsBindingD3D12KHR = 1000028000,
    SwapchainImageD3D12KHR = 1000028001,
    GraphicsRequirementsD3D12KHR = 1000028002,

    // XR_KHR_visibility_mask
    VisibilityMaskKHR = 1000031000,
    EventDataVisibilityMaskChangedKHR = 1000031001,

    // XR_EXT_hand_tracking
    HandTrackerCreateInfoEXT = 1000051001,
    HandJointsLocateInfoEXT = 1000051002,
    HandJointLocationsEXT = 1000051003,

    // XR_FB_display_refresh_rate
    EventDataDisplayRefreshRateChangedFB = 1000101000,
}

/// <summary>The kinds of handle, as the runtime names them in object-related calls.</summary>
public enum ObjectType
{
    Unknown = 0,
    Instance = 1,
    Session = 2,
    Swapchain = 3,
    Space = 4,
    ActionSet = 5,
    Action = 6,
    HandTrackerEXT = 1000051000,
}

/// <summary>Which hand a tracker follows.</summary>
public enum HandEXT
{
    Left = 1,
    Right = 2,
}

/// <summary>Which joints a tracker finds; the extension has one set.</summary>
public enum HandJointSetEXT
{
    Default = 0,
}
