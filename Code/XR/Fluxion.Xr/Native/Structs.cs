// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;
using System.Runtime.InteropServices;

namespace Fluxion.Xr.Native;

// The structures handed to the runtime. Handles, paths and system ids are 64-bit integers; a Next pointer chains an extension's structure
// to the one it extends; fixed byte buffers hold UTF-8 text with a terminating zero.

/// <summary>An API layer the runtime can load.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ApiLayerProperties
{
    public StructureType Type;
    public void* Next;
    public fixed byte LayerName[Limits.MaxApiLayerNameSize];
    public ulong SpecVersion;
    public uint LayerVersion;
    public fixed byte Description[Limits.MaxApiLayerDescriptionSize];
}

/// <summary>An extension the runtime offers.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ExtensionProperties
{
    public StructureType Type;
    public void* Next;
    public fixed byte ExtensionName[Limits.MaxExtensionNameSize];
    public uint ExtensionVersion;
}

/// <summary>Who the application and its engine are, and the API version it was written for.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ApplicationInfo
{
    public fixed byte ApplicationName[Limits.MaxApplicationNameSize];
    public uint ApplicationVersion;
    public fixed byte EngineName[Limits.MaxEngineNameSize];
    public uint EngineVersion;
    public ulong ApiVersion;
}

/// <summary>What <c>xrCreateInstance</c> needs: the application, and the layers and extensions to enable, as arrays of UTF-8 strings.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct InstanceCreateInfo
{
    public StructureType Type;
    public void* Next;
    public InstanceCreateFlags CreateFlags;
    public ApplicationInfo ApplicationInfo;
    public uint EnabledApiLayerCount;
    public byte** EnabledApiLayerNames;
    public uint EnabledExtensionCount;
    public byte** EnabledExtensionNames;
}

/// <summary>What the runtime says about itself.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct InstanceProperties
{
    public StructureType Type;
    public void* Next;
    public ulong RuntimeVersion;
    public fixed byte RuntimeName[Limits.MaxRuntimeNameSize];
}

/// <summary>Which device <c>xrGetSystem</c> should find.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SystemGetInfo
{
    public StructureType Type;
    public void* Next;
    public FormFactor FormFactor;
}

/// <summary>The most a system's swapchains and layers can be.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct SystemGraphicsProperties
{
    public uint MaxSwapchainImageHeight;
    public uint MaxSwapchainImageWidth;
    public uint MaxLayerCount;
}

/// <summary>What a system tracks, as two truth values.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct SystemTrackingProperties
{
    public uint OrientationTracking;
    public uint PositionTracking;
}

/// <summary>What the runtime says about a system.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SystemProperties
{
    public StructureType Type;
    public void* Next;
    public ulong SystemId;
    public uint VendorId;
    public fixed byte SystemName[Limits.MaxSystemNameSize];
    public SystemGraphicsProperties GraphicsProperties;
    public SystemTrackingProperties TrackingProperties;
}

/// <summary>What a view configuration is: whether the runtime may change the field of view while the session runs.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ViewConfigurationProperties
{
    public StructureType Type;
    public void* Next;
    public ViewConfigurationType ViewConfigurationType;
    public uint FovMutable;
}

/// <summary>The image size the runtime recommends for one view, and the most it allows.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ViewConfigurationView
{
    public StructureType Type;
    public void* Next;
    public uint RecommendedImageRectWidth;
    public uint MaxImageRectWidth;
    public uint RecommendedImageRectHeight;
    public uint MaxImageRectHeight;
    public uint RecommendedSwapchainSampleCount;
    public uint MaxSwapchainSampleCount;
}

/// <summary>What <c>xrCreateSession</c> needs: the system, and in the chain the graphics binding.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SessionCreateInfo
{
    public StructureType Type;
    public void* Next;
    public SessionCreateFlags CreateFlags;
    public ulong SystemId;
}

/// <summary>What <c>xrBeginSession</c> needs: the view configuration the session renders.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SessionBeginInfo
{
    public StructureType Type;
    public void* Next;
    public ViewConfigurationType PrimaryViewConfigurationType;
}

/// <summary>What <c>xrCreateSwapchain</c> needs. The format is the graphics API's own number for it.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SwapchainCreateInfo
{
    public StructureType Type;
    public void* Next;
    public SwapchainCreateFlags CreateFlags;
    public SwapchainUsageFlags UsageFlags;
    public long Format;
    public uint SampleCount;
    public uint Width;
    public uint Height;
    public uint FaceCount;
    public uint ArraySize;
    public uint MipCount;
}

/// <summary>The start of every graphics API's swapchain image structure, which says which one it is.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SwapchainImageBaseHeader
{
    public StructureType Type;
    public void* Next;
}

/// <summary>The argument of <c>xrAcquireSwapchainImage</c>, which carries nothing.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SwapchainImageAcquireInfo
{
    public StructureType Type;
    public void* Next;
}

/// <summary>The argument of <c>xrWaitSwapchainImage</c>: how long to wait, in nanoseconds.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SwapchainImageWaitInfo
{
    public StructureType Type;
    public void* Next;
    public long Timeout;
}

/// <summary>The argument of <c>xrReleaseSwapchainImage</c>, which carries nothing.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SwapchainImageReleaseInfo
{
    public StructureType Type;
    public void* Next;
}

/// <summary>What <c>xrCreateReferenceSpace</c> needs: the kind of space and where the new space's origin is in it.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ReferenceSpaceCreateInfo
{
    public StructureType Type;
    public void* Next;
    public ReferenceSpaceType ReferenceSpaceType;
    public Posef PoseInReferenceSpace;
}

/// <summary>What <c>xrCreateActionSpace</c> needs: the pose action, optionally one hand, and where the new space's origin is in the action's.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ActionSpaceCreateInfo
{
    public StructureType Type;
    public void* Next;
    public ulong Action;
    public ulong SubactionPath;
    public Posef PoseInActionSpace;
}

/// <summary>Where a space is, and which parts of the answer can be trusted.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SpaceLocation
{
    public StructureType Type;
    public void* Next;
    public SpaceLocationFlags LocationFlags;
    public Posef Pose;
}

/// <summary>How fast a space moves and turns: chained to a <see cref="SpaceLocation"/> to be asked for with it.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SpaceVelocity
{
    public StructureType Type;
    public void* Next;
    public SpaceVelocityFlags VelocityFlags;
    public Vector3 LinearVelocity;
    public Vector3 AngularVelocity;
}

/// <summary>What <c>xrCreateHandTrackerEXT</c> needs: the hand and the joints.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct HandTrackerCreateInfoEXT
{
    public StructureType Type;
    public void* Next;
    public HandEXT Hand;
    public HandJointSetEXT HandJointSet;
}

/// <summary>What <c>xrLocateHandJointsEXT</c> needs: the space the joints are located in, and the time.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct HandJointsLocateInfoEXT
{
    public StructureType Type;
    public void* Next;
    public ulong BaseSpace;
    public long Time;
}

/// <summary>Where a hand's joints are: whether the hand is tracked at all, and the array the runtime fills.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct HandJointLocationsEXT
{
    public StructureType Type;
    public void* Next;
    public uint IsActive;
    public uint JointCount;
    public HandJointPlace* JointLocations;
}

/// <summary>What <c>xrLocateViews</c> needs: the view configuration, the time, and the space the views are located in.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ViewLocateInfo
{
    public StructureType Type;
    public void* Next;
    public ViewConfigurationType ViewConfigurationType;
    public long DisplayTime;
    public ulong Space;
}

/// <summary>Which parts of the located views can be trusted.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ViewState
{
    public StructureType Type;
    public void* Next;
    public ViewStateFlags ViewStateFlags;
}

/// <summary>One eye's pose and field of view.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct View
{
    public StructureType Type;
    public void* Next;
    public Posef Pose;
    public Fovf Fov;
}

/// <summary>The argument of <c>xrWaitFrame</c>, which carries nothing.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct FrameWaitInfo
{
    public StructureType Type;
    public void* Next;
}

/// <summary>When the next frame will be shown, how long a frame lasts, and whether the application should render it.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct FrameState
{
    public StructureType Type;
    public void* Next;
    public long PredictedDisplayTime;
    public long PredictedDisplayPeriod;
    public uint ShouldRender;
}

/// <summary>The argument of <c>xrBeginFrame</c>, which carries nothing.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct FrameBeginInfo
{
    public StructureType Type;
    public void* Next;
}

/// <summary>What <c>xrEndFrame</c> needs: the display time, how to blend with the world, and the layers, as an array of pointers.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct FrameEndInfo
{
    public StructureType Type;
    public void* Next;
    public long DisplayTime;
    public EnvironmentBlendMode EnvironmentBlendMode;
    public uint LayerCount;
    public CompositionLayerBaseHeader** Layers;
}

/// <summary>The start of every kind of layer, which says which one it is.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct CompositionLayerBaseHeader
{
    public StructureType Type;
    public void* Next;
    public CompositionLayerFlags LayerFlags;
    public ulong Space;
}

/// <summary>A part of a swapchain's image: the swapchain, the rectangle, and the array layer.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct SwapchainSubImage
{
    public ulong Swapchain;
    public Rect2Di ImageRect;
    public uint ImageArrayIndex;
}

/// <summary>One eye's image of a projection layer, with the pose and field of view it was rendered with.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct CompositionLayerProjectionView
{
    public StructureType Type;
    public void* Next;
    public Posef Pose;
    public Fovf Fov;
    public SwapchainSubImage SubImage;
}

/// <summary>A layer that shows the world rendered from the eyes: one image for each view.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct CompositionLayerProjection
{
    public StructureType Type;
    public void* Next;
    public CompositionLayerFlags LayerFlags;
    public ulong Space;
    public uint ViewCount;
    public CompositionLayerProjectionView* Views;
}

/// <summary>A layer that shows a flat rectangle placed in a space.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct CompositionLayerQuad
{
    public StructureType Type;
    public void* Next;
    public CompositionLayerFlags LayerFlags;
    public ulong Space;
    public EyeVisibility EyeVisibility;
    public SwapchainSubImage SubImage;
    public Posef Pose;
    public Extent2Df Size;
}

/// <summary>A depth image that goes with a projection view, chained to it through Next, and the range its values cover.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct CompositionLayerDepthInfoKHR
{
    public StructureType Type;
    public void* Next;
    public SwapchainSubImage SubImage;
    public float MinDepth;
    public float MaxDepth;
    public float NearZ;
    public float FarZ;
}

/// <summary>
/// One eye's visibility mask, which <c>xrGetVisibilityMaskKHR</c> fills with the two-call idiom for both arrays at once
/// (XR_KHR_visibility_mask).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct VisibilityMaskKHR
{
    public StructureType Type;
    public void* Next;
    public uint VertexCapacityInput;
    public uint VertexCountOutput;
    public System.Numerics.Vector2* Vertices;
    public uint IndexCapacityInput;
    public uint IndexCountOutput;
    public uint* Indices;
}

/// <summary>What <c>xrCreateActionSet</c> needs: the name, the text shown to the user, and the priority among action sets.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ActionSetCreateInfo
{
    public StructureType Type;
    public void* Next;
    public fixed byte ActionSetName[Limits.MaxActionSetNameSize];
    public fixed byte LocalizedActionSetName[Limits.MaxLocalizedActionSetNameSize];
    public uint Priority;
}

/// <summary>What <c>xrCreateAction</c> needs: the name, the type, the hands it is split by, and the text shown to the user.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ActionCreateInfo
{
    public StructureType Type;
    public void* Next;
    public fixed byte ActionName[Limits.MaxActionNameSize];
    public ActionType ActionType;
    public uint CountSubactionPaths;
    public ulong* SubactionPaths;
    public fixed byte LocalizedActionName[Limits.MaxLocalizedActionNameSize];
}

/// <summary>One action bound to one input or output path.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ActionSuggestedBinding
{
    public ulong Action;
    public ulong Binding;
}

/// <summary>The bindings an application suggests for one kind of controller.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct InteractionProfileSuggestedBinding
{
    public StructureType Type;
    public void* Next;
    public ulong InteractionProfile;
    public uint CountSuggestedBindings;
    public ActionSuggestedBinding* SuggestedBindings;
}

/// <summary>What <c>xrAttachSessionActionSets</c> needs: the action sets, as an array of handles.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SessionActionSetsAttachInfo
{
    public StructureType Type;
    public void* Next;
    public uint CountActionSets;
    public ulong* ActionSets;
}

/// <summary>The kind of controller the runtime chose for a hand.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct InteractionProfileState
{
    public StructureType Type;
    public void* Next;
    public ulong InteractionProfile;
}

/// <summary>Which action, and optionally which hand, an action state is asked for.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ActionStateGetInfo
{
    public StructureType Type;
    public void* Next;
    public ulong Action;
    public ulong SubactionPath;
}

/// <summary>The state of a boolean action.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ActionStateBoolean
{
    public StructureType Type;
    public void* Next;
    public uint CurrentState;
    public uint ChangedSinceLastSync;
    public long LastChangeTime;
    public uint IsActive;
}

/// <summary>The state of a float action.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ActionStateFloat
{
    public StructureType Type;
    public void* Next;
    public float CurrentState;
    public uint ChangedSinceLastSync;
    public long LastChangeTime;
    public uint IsActive;
}

/// <summary>The state of a two-axis action such as a thumbstick.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ActionStateVector2f
{
    public StructureType Type;
    public void* Next;
    public System.Numerics.Vector2 CurrentState;
    public uint ChangedSinceLastSync;
    public long LastChangeTime;
    public uint IsActive;
}

/// <summary>The state of a pose action: whether it is tracked.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ActionStatePose
{
    public StructureType Type;
    public void* Next;
    public uint IsActive;
}

/// <summary>An action set to synchronise, optionally for one hand.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ActiveActionSet
{
    public ulong ActionSet;
    public ulong SubactionPath;
}

/// <summary>What <c>xrSyncActions</c> needs: the active action sets, as an array.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct ActionsSyncInfo
{
    public StructureType Type;
    public void* Next;
    public uint CountActiveActionSets;
    public ActiveActionSet* ActiveActionSets;
}

/// <summary>Which output action, and optionally which hand, a haptic call drives.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct HapticActionInfo
{
    public StructureType Type;
    public void* Next;
    public ulong Action;
    public ulong SubactionPath;
}

/// <summary>The start of every kind of haptic effect, which says which one it is.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct HapticBaseHeader
{
    public StructureType Type;
    public void* Next;
}

/// <summary>A buzz of a given length, pitch and strength; the duration is in nanoseconds, the frequency in hertz.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct HapticVibration
{
    public StructureType Type;
    public void* Next;
    public long Duration;
    public float Frequency;
    public float Amplitude;
}
