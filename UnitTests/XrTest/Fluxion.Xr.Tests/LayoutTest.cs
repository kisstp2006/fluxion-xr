// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Runtime.CompilerServices;

namespace Fluxion.Xr.Tests;

/// <summary>
/// Compares the declarations with Khronos's headers. <c>layout.c</c> prints what the C compiler measures, one item to a line, and
/// <c>zig build test-layout</c> hands that file to this test with <c>--layout</c>. The table below holds the same items, keyed by the C names;
/// sizes come from <c>sizeof</c> and offsets from the distance between a field and its structure, with no reflection.
/// </summary>
internal static unsafe class LayoutTest
{
    private static readonly List<(string Key, long Value)> Items = [];

    public static void EveryItemMatches()
    {
        if (Test.LayoutFile is not { } layoutFile)
        {
            Test.Skip("no layout file: run zig build test-layout");
            return;
        }

        var fromC = new Dictionary<string, long>();
        foreach (var line in File.ReadAllLines(layoutFile))
        {
            var lastSpace = line.LastIndexOf(' ');
            if (lastSpace < 0 || !long.TryParse(line.AsSpan(lastSpace + 1), out var value))
            {
                Test.Fail($"the layout file has a line this test cannot read: \"{line}\"");
                continue;
            }
            Test.Bool(fromC.TryAdd(line[..lastSpace], value), $"{line[..lastSpace]} is printed twice");
        }

        Items.Clear();
        Fill();
        var table = new Dictionary<string, long>();
        foreach (var (key, value) in Items)
            Test.Bool(table.TryAdd(key, value), $"{key} is in the table twice");

        foreach (var (key, value) in table)
        {
            if (!fromC.TryGetValue(key, out var expected))
                Test.Fail($"{key} is in the table but layout.c does not print it");
            else
                Test.Bool(value == expected, $"{key} is {value} here and {expected} in the C headers");
        }
        foreach (var key in fromC.Keys.Where(key => !table.ContainsKey(key)))
            Test.Fail($"{key} is printed by layout.c but missing from the table");

        Test.Note($"{table.Count} items compared: {table.Keys.Count(key => key.StartsWith("size "))} sizes, "
                  + $"{table.Keys.Count(key => key.StartsWith("offset "))} offsets, {table.Keys.Count(key => key.StartsWith("const "))} constants");
    }

    private static void Struct(string cName, int size) => Items.Add(($"size {cName}", size));

    private static void Field(string cName, void* structure, void* field)
        => Items.Add(($"offset {cName}", Unsafe.ByteOffset(ref *(byte*)structure, ref *(byte*)field)));

    private static void Constant(string cName, long value) => Items.Add(($"const {cName}", value));

    // The items of the table, in the order of the declarations; Fill adds each as the C names it.
    private static void Fill()
    {
        Constants();
        Structures();
    }

    private static void Constants()
    {
        Constant("XR_SUCCESS", (long)XrResult.Success);
        Constant("XR_TIMEOUT_EXPIRED", (long)XrResult.TimeoutExpired);
        Constant("XR_SESSION_LOSS_PENDING", (long)XrResult.SessionLossPending);
        Constant("XR_EVENT_UNAVAILABLE", (long)XrResult.EventUnavailable);
        Constant("XR_SPACE_BOUNDS_UNAVAILABLE", (long)XrResult.SpaceBoundsUnavailable);
        Constant("XR_SESSION_NOT_FOCUSED", (long)XrResult.SessionNotFocused);
        Constant("XR_FRAME_DISCARDED", (long)XrResult.FrameDiscarded);
        Constant("XR_ERROR_VALIDATION_FAILURE", (long)XrResult.ErrorValidationFailure);
        Constant("XR_ERROR_RUNTIME_FAILURE", (long)XrResult.ErrorRuntimeFailure);
        Constant("XR_ERROR_OUT_OF_MEMORY", (long)XrResult.ErrorOutOfMemory);
        Constant("XR_ERROR_API_VERSION_UNSUPPORTED", (long)XrResult.ErrorApiVersionUnsupported);
        Constant("XR_ERROR_INITIALIZATION_FAILED", (long)XrResult.ErrorInitializationFailed);
        Constant("XR_ERROR_FUNCTION_UNSUPPORTED", (long)XrResult.ErrorFunctionUnsupported);
        Constant("XR_ERROR_FEATURE_UNSUPPORTED", (long)XrResult.ErrorFeatureUnsupported);
        Constant("XR_ERROR_EXTENSION_NOT_PRESENT", (long)XrResult.ErrorExtensionNotPresent);
        Constant("XR_ERROR_LIMIT_REACHED", (long)XrResult.ErrorLimitReached);
        Constant("XR_ERROR_SIZE_INSUFFICIENT", (long)XrResult.ErrorSizeInsufficient);
        Constant("XR_ERROR_HANDLE_INVALID", (long)XrResult.ErrorHandleInvalid);
        Constant("XR_ERROR_INSTANCE_LOST", (long)XrResult.ErrorInstanceLost);
        Constant("XR_ERROR_SESSION_RUNNING", (long)XrResult.ErrorSessionRunning);
        Constant("XR_ERROR_SESSION_NOT_RUNNING", (long)XrResult.ErrorSessionNotRunning);
        Constant("XR_ERROR_SESSION_LOST", (long)XrResult.ErrorSessionLost);
        Constant("XR_ERROR_SYSTEM_INVALID", (long)XrResult.ErrorSystemInvalid);
        Constant("XR_ERROR_PATH_INVALID", (long)XrResult.ErrorPathInvalid);
        Constant("XR_ERROR_PATH_COUNT_EXCEEDED", (long)XrResult.ErrorPathCountExceeded);
        Constant("XR_ERROR_PATH_FORMAT_INVALID", (long)XrResult.ErrorPathFormatInvalid);
        Constant("XR_ERROR_PATH_UNSUPPORTED", (long)XrResult.ErrorPathUnsupported);
        Constant("XR_ERROR_LAYER_INVALID", (long)XrResult.ErrorLayerInvalid);
        Constant("XR_ERROR_LAYER_LIMIT_EXCEEDED", (long)XrResult.ErrorLayerLimitExceeded);
        Constant("XR_ERROR_SWAPCHAIN_RECT_INVALID", (long)XrResult.ErrorSwapchainRectInvalid);
        Constant("XR_ERROR_SWAPCHAIN_FORMAT_UNSUPPORTED", (long)XrResult.ErrorSwapchainFormatUnsupported);
        Constant("XR_ERROR_ACTION_TYPE_MISMATCH", (long)XrResult.ErrorActionTypeMismatch);
        Constant("XR_ERROR_SESSION_NOT_READY", (long)XrResult.ErrorSessionNotReady);
        Constant("XR_ERROR_SESSION_NOT_STOPPING", (long)XrResult.ErrorSessionNotStopping);
        Constant("XR_ERROR_TIME_INVALID", (long)XrResult.ErrorTimeInvalid);
        Constant("XR_ERROR_REFERENCE_SPACE_UNSUPPORTED", (long)XrResult.ErrorReferenceSpaceUnsupported);
        Constant("XR_ERROR_FILE_ACCESS_ERROR", (long)XrResult.ErrorFileAccessError);
        Constant("XR_ERROR_FILE_CONTENTS_INVALID", (long)XrResult.ErrorFileContentsInvalid);
        Constant("XR_ERROR_FORM_FACTOR_UNSUPPORTED", (long)XrResult.ErrorFormFactorUnsupported);
        Constant("XR_ERROR_FORM_FACTOR_UNAVAILABLE", (long)XrResult.ErrorFormFactorUnavailable);
        Constant("XR_ERROR_API_LAYER_NOT_PRESENT", (long)XrResult.ErrorApiLayerNotPresent);
        Constant("XR_ERROR_CALL_ORDER_INVALID", (long)XrResult.ErrorCallOrderInvalid);
        Constant("XR_ERROR_GRAPHICS_DEVICE_INVALID", (long)XrResult.ErrorGraphicsDeviceInvalid);
        Constant("XR_ERROR_POSE_INVALID", (long)XrResult.ErrorPoseInvalid);
        Constant("XR_ERROR_INDEX_OUT_OF_RANGE", (long)XrResult.ErrorIndexOutOfRange);
        Constant("XR_ERROR_VIEW_CONFIGURATION_TYPE_UNSUPPORTED", (long)XrResult.ErrorViewConfigurationTypeUnsupported);
        Constant("XR_ERROR_ENVIRONMENT_BLEND_MODE_UNSUPPORTED", (long)XrResult.ErrorEnvironmentBlendModeUnsupported);
        Constant("XR_ERROR_NAME_DUPLICATED", (long)XrResult.ErrorNameDuplicated);
        Constant("XR_ERROR_NAME_INVALID", (long)XrResult.ErrorNameInvalid);
        Constant("XR_ERROR_ACTIONSET_NOT_ATTACHED", (long)XrResult.ErrorActionsetNotAttached);
        Constant("XR_ERROR_ACTIONSETS_ALREADY_ATTACHED", (long)XrResult.ErrorActionsetsAlreadyAttached);
        Constant("XR_ERROR_LOCALIZED_NAME_DUPLICATED", (long)XrResult.ErrorLocalizedNameDuplicated);
        Constant("XR_ERROR_LOCALIZED_NAME_INVALID", (long)XrResult.ErrorLocalizedNameInvalid);
        Constant("XR_ERROR_GRAPHICS_REQUIREMENTS_CALL_MISSING", (long)XrResult.ErrorGraphicsRequirementsCallMissing);
        Constant("XR_ERROR_RUNTIME_UNAVAILABLE", (long)XrResult.ErrorRuntimeUnavailable);
        Constant("XR_ERROR_EXTENSION_DEPENDENCY_NOT_ENABLED", (long)XrResult.ErrorExtensionDependencyNotEnabled);
        Constant("XR_ERROR_PERMISSION_INSUFFICIENT", (long)XrResult.ErrorPermissionInsufficient);
        Constant("XR_ERROR_DISPLAY_REFRESH_RATE_UNSUPPORTED_FB", (long)XrResult.ErrorDisplayRefreshRateUnsupportedFB);
        Constant("XR_FORM_FACTOR_HEAD_MOUNTED_DISPLAY", (long)FormFactor.HeadMountedDisplay);
        Constant("XR_FORM_FACTOR_HANDHELD_DISPLAY", (long)FormFactor.HandheldDisplay);
        Constant("XR_VIEW_CONFIGURATION_TYPE_PRIMARY_MONO", (long)ViewConfigurationType.PrimaryMono);
        Constant("XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO", (long)ViewConfigurationType.PrimaryStereo);
        Constant("XR_ENVIRONMENT_BLEND_MODE_OPAQUE", (long)EnvironmentBlendMode.Opaque);
        Constant("XR_ENVIRONMENT_BLEND_MODE_ADDITIVE", (long)EnvironmentBlendMode.Additive);
        Constant("XR_ENVIRONMENT_BLEND_MODE_ALPHA_BLEND", (long)EnvironmentBlendMode.AlphaBlend);
        Constant("XR_REFERENCE_SPACE_TYPE_VIEW", (long)ReferenceSpaceType.View);
        Constant("XR_REFERENCE_SPACE_TYPE_LOCAL", (long)ReferenceSpaceType.Local);
        Constant("XR_REFERENCE_SPACE_TYPE_STAGE", (long)ReferenceSpaceType.Stage);
        Constant("XR_REFERENCE_SPACE_TYPE_LOCAL_FLOOR", (long)ReferenceSpaceType.LocalFloor);
        Constant("XR_ACTION_TYPE_BOOLEAN_INPUT", (long)ActionType.BooleanInput);
        Constant("XR_ACTION_TYPE_FLOAT_INPUT", (long)ActionType.FloatInput);
        Constant("XR_ACTION_TYPE_VECTOR2F_INPUT", (long)ActionType.Vector2fInput);
        Constant("XR_ACTION_TYPE_POSE_INPUT", (long)ActionType.PoseInput);
        Constant("XR_ACTION_TYPE_VIBRATION_OUTPUT", (long)ActionType.VibrationOutput);
        Constant("XR_SESSION_STATE_UNKNOWN", (long)SessionState.Unknown);
        Constant("XR_SESSION_STATE_IDLE", (long)SessionState.Idle);
        Constant("XR_SESSION_STATE_READY", (long)SessionState.Ready);
        Constant("XR_SESSION_STATE_SYNCHRONIZED", (long)SessionState.Synchronized);
        Constant("XR_SESSION_STATE_VISIBLE", (long)SessionState.Visible);
        Constant("XR_SESSION_STATE_FOCUSED", (long)SessionState.Focused);
        Constant("XR_SESSION_STATE_STOPPING", (long)SessionState.Stopping);
        Constant("XR_SESSION_STATE_LOSS_PENDING", (long)SessionState.LossPending);
        Constant("XR_SESSION_STATE_EXITING", (long)SessionState.Exiting);
        Constant("XR_EYE_VISIBILITY_BOTH", (long)EyeVisibility.Both);
        Constant("XR_EYE_VISIBILITY_LEFT", (long)EyeVisibility.Left);
        Constant("XR_EYE_VISIBILITY_RIGHT", (long)EyeVisibility.Right);
        Constant("XR_VISIBILITY_MASK_TYPE_HIDDEN_TRIANGLE_MESH_KHR", (long)VisibilityMaskType.HiddenTriangleMesh);
        Constant("XR_VISIBILITY_MASK_TYPE_VISIBLE_TRIANGLE_MESH_KHR", (long)VisibilityMaskType.VisibleTriangleMesh);
        Constant("XR_VISIBILITY_MASK_TYPE_LINE_LOOP_KHR", (long)VisibilityMaskType.LineLoop);
        Constant("XR_SWAPCHAIN_CREATE_PROTECTED_CONTENT_BIT", (long)SwapchainCreateFlags.ProtectedContent);
        Constant("XR_SWAPCHAIN_CREATE_STATIC_IMAGE_BIT", (long)SwapchainCreateFlags.StaticImage);
        Constant("XR_SWAPCHAIN_USAGE_COLOR_ATTACHMENT_BIT", (long)SwapchainUsageFlags.ColorAttachment);
        Constant("XR_SWAPCHAIN_USAGE_DEPTH_STENCIL_ATTACHMENT_BIT", (long)SwapchainUsageFlags.DepthStencilAttachment);
        Constant("XR_SWAPCHAIN_USAGE_UNORDERED_ACCESS_BIT", (long)SwapchainUsageFlags.UnorderedAccess);
        Constant("XR_SWAPCHAIN_USAGE_TRANSFER_SRC_BIT", (long)SwapchainUsageFlags.TransferSource);
        Constant("XR_SWAPCHAIN_USAGE_TRANSFER_DST_BIT", (long)SwapchainUsageFlags.TransferDestination);
        Constant("XR_SWAPCHAIN_USAGE_SAMPLED_BIT", (long)SwapchainUsageFlags.Sampled);
        Constant("XR_SWAPCHAIN_USAGE_MUTABLE_FORMAT_BIT", (long)SwapchainUsageFlags.MutableFormat);
        Constant("XR_COMPOSITION_LAYER_CORRECT_CHROMATIC_ABERRATION_BIT", (long)CompositionLayerFlags.CorrectChromaticAberration);
        Constant("XR_COMPOSITION_LAYER_BLEND_TEXTURE_SOURCE_ALPHA_BIT", (long)CompositionLayerFlags.BlendTextureSourceAlpha);
        Constant("XR_COMPOSITION_LAYER_UNPREMULTIPLIED_ALPHA_BIT", (long)CompositionLayerFlags.UnpremultipliedAlpha);
        Constant("XR_VIEW_STATE_ORIENTATION_VALID_BIT", (long)ViewStateFlags.OrientationValid);
        Constant("XR_VIEW_STATE_POSITION_VALID_BIT", (long)ViewStateFlags.PositionValid);
        Constant("XR_VIEW_STATE_ORIENTATION_TRACKED_BIT", (long)ViewStateFlags.OrientationTracked);
        Constant("XR_VIEW_STATE_POSITION_TRACKED_BIT", (long)ViewStateFlags.PositionTracked);
        Constant("XR_SPACE_LOCATION_ORIENTATION_VALID_BIT", (long)SpaceLocationFlags.OrientationValid);
        Constant("XR_SPACE_LOCATION_POSITION_VALID_BIT", (long)SpaceLocationFlags.PositionValid);
        Constant("XR_SPACE_LOCATION_ORIENTATION_TRACKED_BIT", (long)SpaceLocationFlags.OrientationTracked);
        Constant("XR_SPACE_LOCATION_POSITION_TRACKED_BIT", (long)SpaceLocationFlags.PositionTracked);
        Constant("XR_TYPE_UNKNOWN", (long)Native.StructureType.Unknown);
        Constant("XR_TYPE_API_LAYER_PROPERTIES", (long)Native.StructureType.ApiLayerProperties);
        Constant("XR_TYPE_EXTENSION_PROPERTIES", (long)Native.StructureType.ExtensionProperties);
        Constant("XR_TYPE_INSTANCE_CREATE_INFO", (long)Native.StructureType.InstanceCreateInfo);
        Constant("XR_TYPE_SYSTEM_GET_INFO", (long)Native.StructureType.SystemGetInfo);
        Constant("XR_TYPE_SYSTEM_PROPERTIES", (long)Native.StructureType.SystemProperties);
        Constant("XR_TYPE_VIEW_LOCATE_INFO", (long)Native.StructureType.ViewLocateInfo);
        Constant("XR_TYPE_VIEW", (long)Native.StructureType.View);
        Constant("XR_TYPE_SESSION_CREATE_INFO", (long)Native.StructureType.SessionCreateInfo);
        Constant("XR_TYPE_SWAPCHAIN_CREATE_INFO", (long)Native.StructureType.SwapchainCreateInfo);
        Constant("XR_TYPE_SESSION_BEGIN_INFO", (long)Native.StructureType.SessionBeginInfo);
        Constant("XR_TYPE_VIEW_STATE", (long)Native.StructureType.ViewState);
        Constant("XR_TYPE_FRAME_END_INFO", (long)Native.StructureType.FrameEndInfo);
        Constant("XR_TYPE_HAPTIC_VIBRATION", (long)Native.StructureType.HapticVibration);
        Constant("XR_TYPE_EVENT_DATA_BUFFER", (long)Native.StructureType.EventDataBuffer);
        Constant("XR_TYPE_EVENT_DATA_INSTANCE_LOSS_PENDING", (long)Native.StructureType.EventDataInstanceLossPending);
        Constant("XR_TYPE_EVENT_DATA_SESSION_STATE_CHANGED", (long)Native.StructureType.EventDataSessionStateChanged);
        Constant("XR_TYPE_ACTION_STATE_BOOLEAN", (long)Native.StructureType.ActionStateBoolean);
        Constant("XR_TYPE_ACTION_STATE_FLOAT", (long)Native.StructureType.ActionStateFloat);
        Constant("XR_TYPE_ACTION_STATE_VECTOR2F", (long)Native.StructureType.ActionStateVector2f);
        Constant("XR_TYPE_ACTION_STATE_POSE", (long)Native.StructureType.ActionStatePose);
        Constant("XR_TYPE_ACTION_SET_CREATE_INFO", (long)Native.StructureType.ActionSetCreateInfo);
        Constant("XR_TYPE_ACTION_CREATE_INFO", (long)Native.StructureType.ActionCreateInfo);
        Constant("XR_TYPE_INSTANCE_PROPERTIES", (long)Native.StructureType.InstanceProperties);
        Constant("XR_TYPE_FRAME_WAIT_INFO", (long)Native.StructureType.FrameWaitInfo);
        Constant("XR_TYPE_COMPOSITION_LAYER_PROJECTION", (long)Native.StructureType.CompositionLayerProjection);
        Constant("XR_TYPE_COMPOSITION_LAYER_QUAD", (long)Native.StructureType.CompositionLayerQuad);
        Constant("XR_TYPE_REFERENCE_SPACE_CREATE_INFO", (long)Native.StructureType.ReferenceSpaceCreateInfo);
        Constant("XR_TYPE_ACTION_SPACE_CREATE_INFO", (long)Native.StructureType.ActionSpaceCreateInfo);
        Constant("XR_TYPE_EVENT_DATA_REFERENCE_SPACE_CHANGE_PENDING", (long)Native.StructureType.EventDataReferenceSpaceChangePending);
        Constant("XR_TYPE_VIEW_CONFIGURATION_VIEW", (long)Native.StructureType.ViewConfigurationView);
        Constant("XR_TYPE_SPACE_LOCATION", (long)Native.StructureType.SpaceLocation);
        Constant("XR_TYPE_FRAME_STATE", (long)Native.StructureType.FrameState);
        Constant("XR_TYPE_VIEW_CONFIGURATION_PROPERTIES", (long)Native.StructureType.ViewConfigurationProperties);
        Constant("XR_TYPE_FRAME_BEGIN_INFO", (long)Native.StructureType.FrameBeginInfo);
        Constant("XR_TYPE_COMPOSITION_LAYER_PROJECTION_VIEW", (long)Native.StructureType.CompositionLayerProjectionView);
        Constant("XR_TYPE_EVENT_DATA_EVENTS_LOST", (long)Native.StructureType.EventDataEventsLost);
        Constant("XR_TYPE_INTERACTION_PROFILE_SUGGESTED_BINDING", (long)Native.StructureType.InteractionProfileSuggestedBinding);
        Constant("XR_TYPE_EVENT_DATA_INTERACTION_PROFILE_CHANGED", (long)Native.StructureType.EventDataInteractionProfileChanged);
        Constant("XR_TYPE_INTERACTION_PROFILE_STATE", (long)Native.StructureType.InteractionProfileState);
        Constant("XR_TYPE_SWAPCHAIN_IMAGE_ACQUIRE_INFO", (long)Native.StructureType.SwapchainImageAcquireInfo);
        Constant("XR_TYPE_SWAPCHAIN_IMAGE_WAIT_INFO", (long)Native.StructureType.SwapchainImageWaitInfo);
        Constant("XR_TYPE_SWAPCHAIN_IMAGE_RELEASE_INFO", (long)Native.StructureType.SwapchainImageReleaseInfo);
        Constant("XR_TYPE_ACTION_STATE_GET_INFO", (long)Native.StructureType.ActionStateGetInfo);
        Constant("XR_TYPE_HAPTIC_ACTION_INFO", (long)Native.StructureType.HapticActionInfo);
        Constant("XR_TYPE_SESSION_ACTION_SETS_ATTACH_INFO", (long)Native.StructureType.SessionActionSetsAttachInfo);
        Constant("XR_TYPE_ACTIONS_SYNC_INFO", (long)Native.StructureType.ActionsSyncInfo);
        Constant("XR_TYPE_COMPOSITION_LAYER_DEPTH_INFO_KHR", (long)Native.StructureType.CompositionLayerDepthInfoKHR);
        Constant("XR_TYPE_GRAPHICS_BINDING_VULKAN2_KHR", (long)Native.StructureType.GraphicsBindingVulkan2KHR);
        Constant("XR_TYPE_SWAPCHAIN_IMAGE_VULKAN2_KHR", (long)Native.StructureType.SwapchainImageVulkan2KHR);
        Constant("XR_TYPE_GRAPHICS_REQUIREMENTS_VULKAN2_KHR", (long)Native.StructureType.GraphicsRequirementsVulkan2KHR);
        Constant("XR_TYPE_VULKAN_INSTANCE_CREATE_INFO_KHR", (long)Native.StructureType.VulkanInstanceCreateInfoKHR);
        Constant("XR_TYPE_VULKAN_DEVICE_CREATE_INFO_KHR", (long)Native.StructureType.VulkanDeviceCreateInfoKHR);
        Constant("XR_TYPE_VULKAN_GRAPHICS_DEVICE_GET_INFO_KHR", (long)Native.StructureType.VulkanGraphicsDeviceGetInfoKHR);
        Constant("XR_TYPE_GRAPHICS_BINDING_D3D11_KHR", (long)Native.StructureType.GraphicsBindingD3D11KHR);
        Constant("XR_TYPE_SWAPCHAIN_IMAGE_D3D11_KHR", (long)Native.StructureType.SwapchainImageD3D11KHR);
        Constant("XR_TYPE_GRAPHICS_REQUIREMENTS_D3D11_KHR", (long)Native.StructureType.GraphicsRequirementsD3D11KHR);
        Constant("XR_TYPE_GRAPHICS_BINDING_D3D12_KHR", (long)Native.StructureType.GraphicsBindingD3D12KHR);
        Constant("XR_TYPE_SWAPCHAIN_IMAGE_D3D12_KHR", (long)Native.StructureType.SwapchainImageD3D12KHR);
        Constant("XR_TYPE_GRAPHICS_REQUIREMENTS_D3D12_KHR", (long)Native.StructureType.GraphicsRequirementsD3D12KHR);
        Constant("XR_TYPE_VISIBILITY_MASK_KHR", (long)Native.StructureType.VisibilityMaskKHR);
        Constant("XR_TYPE_EVENT_DATA_VISIBILITY_MASK_CHANGED_KHR", (long)Native.StructureType.EventDataVisibilityMaskChangedKHR);
        Constant("XR_TYPE_EVENT_DATA_DISPLAY_REFRESH_RATE_CHANGED_FB", (long)Native.StructureType.EventDataDisplayRefreshRateChangedFB);
        Constant("XR_OBJECT_TYPE_UNKNOWN", (long)Native.ObjectType.Unknown);
        Constant("XR_OBJECT_TYPE_INSTANCE", (long)Native.ObjectType.Instance);
        Constant("XR_OBJECT_TYPE_SESSION", (long)Native.ObjectType.Session);
        Constant("XR_OBJECT_TYPE_SWAPCHAIN", (long)Native.ObjectType.Swapchain);
        Constant("XR_OBJECT_TYPE_SPACE", (long)Native.ObjectType.Space);
        Constant("XR_OBJECT_TYPE_ACTION_SET", (long)Native.ObjectType.ActionSet);
        Constant("XR_OBJECT_TYPE_ACTION", (long)Native.ObjectType.Action);
        Constant("XR_LOADER_INTERFACE_STRUCT_UNINTIALIZED", (long)Native.LoaderInterfaceStructs.Uninitialized);
        Constant("XR_LOADER_INTERFACE_STRUCT_LOADER_INFO", (long)Native.LoaderInterfaceStructs.LoaderInfo);
        Constant("XR_LOADER_INTERFACE_STRUCT_RUNTIME_REQUEST", (long)Native.LoaderInterfaceStructs.RuntimeRequest);
        Constant("XR_MAX_EXTENSION_NAME_SIZE", (long)Native.Limits.MaxExtensionNameSize);
        Constant("XR_MAX_API_LAYER_NAME_SIZE", (long)Native.Limits.MaxApiLayerNameSize);
        Constant("XR_MAX_API_LAYER_DESCRIPTION_SIZE", (long)Native.Limits.MaxApiLayerDescriptionSize);
        Constant("XR_MAX_SYSTEM_NAME_SIZE", (long)Native.Limits.MaxSystemNameSize);
        Constant("XR_MAX_APPLICATION_NAME_SIZE", (long)Native.Limits.MaxApplicationNameSize);
        Constant("XR_MAX_ENGINE_NAME_SIZE", (long)Native.Limits.MaxEngineNameSize);
        Constant("XR_MAX_RUNTIME_NAME_SIZE", (long)Native.Limits.MaxRuntimeNameSize);
        Constant("XR_MAX_PATH_LENGTH", (long)Native.Limits.MaxPathLength);
        Constant("XR_MAX_STRUCTURE_NAME_SIZE", (long)Native.Limits.MaxStructureNameSize);
        Constant("XR_MAX_RESULT_STRING_SIZE", (long)Native.Limits.MaxResultStringSize);
        Constant("XR_MAX_ACTION_SET_NAME_SIZE", (long)Native.Limits.MaxActionSetNameSize);
        Constant("XR_MAX_LOCALIZED_ACTION_SET_NAME_SIZE", (long)Native.Limits.MaxLocalizedActionSetNameSize);
        Constant("XR_MAX_ACTION_NAME_SIZE", (long)Native.Limits.MaxActionNameSize);
        Constant("XR_MAX_LOCALIZED_ACTION_NAME_SIZE", (long)Native.Limits.MaxLocalizedActionNameSize);
        Constant("XR_MAX_EVENT_DATA_SIZE", (long)Native.Limits.MaxEventDataSize);
        Constant("XR_NULL_HANDLE", (long)XrConstants.NullHandle);
        Constant("XR_NULL_SYSTEM_ID", (long)XrConstants.NullSystemId);
        Constant("XR_NULL_PATH", (long)XrConstants.NullPath);
        Constant("XR_NO_DURATION", (long)XrConstants.NoDuration);
        Constant("XR_INFINITE_DURATION", (long)XrConstants.InfiniteDuration);
        Constant("XR_FREQUENCY_UNSPECIFIED", (long)XrConstants.FrequencyUnspecified);
        Constant("XR_TRUE", (long)XrConstants.True);
        Constant("XR_FALSE", (long)XrConstants.False);
        Constant("XR_CURRENT_LOADER_RUNTIME_VERSION", (long)Native.NegotiationVersions.CurrentLoaderRuntimeVersion);
        Constant("XR_LOADER_INFO_STRUCT_VERSION", (long)Native.NegotiationVersions.LoaderInfoStructVersion);
        Constant("XR_RUNTIME_INFO_STRUCT_VERSION", (long)Native.NegotiationVersions.RuntimeInfoStructVersion);
    }

    private static void Structures()
    {
        {
            System.Numerics.Vector2 item = default;
            Struct("XrVector2f", sizeof(System.Numerics.Vector2));
            Field("XrVector2f.x", &item, &item.X);
            Field("XrVector2f.y", &item, &item.Y);
        }
        {
            System.Numerics.Vector3 item = default;
            Struct("XrVector3f", sizeof(System.Numerics.Vector3));
            Field("XrVector3f.x", &item, &item.X);
            Field("XrVector3f.y", &item, &item.Y);
            Field("XrVector3f.z", &item, &item.Z);
        }
        {
            System.Numerics.Quaternion item = default;
            Struct("XrQuaternionf", sizeof(System.Numerics.Quaternion));
            Field("XrQuaternionf.x", &item, &item.X);
            Field("XrQuaternionf.y", &item, &item.Y);
            Field("XrQuaternionf.z", &item, &item.Z);
            Field("XrQuaternionf.w", &item, &item.W);
        }
        {
            Native.ApiLayerProperties item = default;
            Struct("XrApiLayerProperties", sizeof(Native.ApiLayerProperties));
            Field("XrApiLayerProperties.type", &item, &item.Type);
            Field("XrApiLayerProperties.next", &item, &item.Next);
            Field("XrApiLayerProperties.layerName", &item, item.LayerName);
            Field("XrApiLayerProperties.specVersion", &item, &item.SpecVersion);
            Field("XrApiLayerProperties.layerVersion", &item, &item.LayerVersion);
            Field("XrApiLayerProperties.description", &item, item.Description);
        }
        {
            Native.ExtensionProperties item = default;
            Struct("XrExtensionProperties", sizeof(Native.ExtensionProperties));
            Field("XrExtensionProperties.type", &item, &item.Type);
            Field("XrExtensionProperties.next", &item, &item.Next);
            Field("XrExtensionProperties.extensionName", &item, item.ExtensionName);
            Field("XrExtensionProperties.extensionVersion", &item, &item.ExtensionVersion);
        }
        {
            Native.ApplicationInfo item = default;
            Struct("XrApplicationInfo", sizeof(Native.ApplicationInfo));
            Field("XrApplicationInfo.applicationName", &item, item.ApplicationName);
            Field("XrApplicationInfo.applicationVersion", &item, &item.ApplicationVersion);
            Field("XrApplicationInfo.engineName", &item, item.EngineName);
            Field("XrApplicationInfo.engineVersion", &item, &item.EngineVersion);
            Field("XrApplicationInfo.apiVersion", &item, &item.ApiVersion);
        }
        {
            Native.InstanceCreateInfo item = default;
            Struct("XrInstanceCreateInfo", sizeof(Native.InstanceCreateInfo));
            Field("XrInstanceCreateInfo.type", &item, &item.Type);
            Field("XrInstanceCreateInfo.next", &item, &item.Next);
            Field("XrInstanceCreateInfo.createFlags", &item, &item.CreateFlags);
            Field("XrInstanceCreateInfo.applicationInfo", &item, &item.ApplicationInfo);
            Field("XrInstanceCreateInfo.enabledApiLayerCount", &item, &item.EnabledApiLayerCount);
            Field("XrInstanceCreateInfo.enabledApiLayerNames", &item, &item.EnabledApiLayerNames);
            Field("XrInstanceCreateInfo.enabledExtensionCount", &item, &item.EnabledExtensionCount);
            Field("XrInstanceCreateInfo.enabledExtensionNames", &item, &item.EnabledExtensionNames);
        }
        {
            Native.InstanceProperties item = default;
            Struct("XrInstanceProperties", sizeof(Native.InstanceProperties));
            Field("XrInstanceProperties.type", &item, &item.Type);
            Field("XrInstanceProperties.next", &item, &item.Next);
            Field("XrInstanceProperties.runtimeVersion", &item, &item.RuntimeVersion);
            Field("XrInstanceProperties.runtimeName", &item, item.RuntimeName);
        }
        {
            Native.SystemGetInfo item = default;
            Struct("XrSystemGetInfo", sizeof(Native.SystemGetInfo));
            Field("XrSystemGetInfo.type", &item, &item.Type);
            Field("XrSystemGetInfo.next", &item, &item.Next);
            Field("XrSystemGetInfo.formFactor", &item, &item.FormFactor);
        }
        {
            Native.SystemGraphicsProperties item = default;
            Struct("XrSystemGraphicsProperties", sizeof(Native.SystemGraphicsProperties));
            Field("XrSystemGraphicsProperties.maxSwapchainImageHeight", &item, &item.MaxSwapchainImageHeight);
            Field("XrSystemGraphicsProperties.maxSwapchainImageWidth", &item, &item.MaxSwapchainImageWidth);
            Field("XrSystemGraphicsProperties.maxLayerCount", &item, &item.MaxLayerCount);
        }
        {
            Native.SystemTrackingProperties item = default;
            Struct("XrSystemTrackingProperties", sizeof(Native.SystemTrackingProperties));
            Field("XrSystemTrackingProperties.orientationTracking", &item, &item.OrientationTracking);
            Field("XrSystemTrackingProperties.positionTracking", &item, &item.PositionTracking);
        }
        {
            Native.SystemProperties item = default;
            Struct("XrSystemProperties", sizeof(Native.SystemProperties));
            Field("XrSystemProperties.type", &item, &item.Type);
            Field("XrSystemProperties.next", &item, &item.Next);
            Field("XrSystemProperties.systemId", &item, &item.SystemId);
            Field("XrSystemProperties.vendorId", &item, &item.VendorId);
            Field("XrSystemProperties.systemName", &item, item.SystemName);
            Field("XrSystemProperties.graphicsProperties", &item, &item.GraphicsProperties);
            Field("XrSystemProperties.trackingProperties", &item, &item.TrackingProperties);
        }
        {
            Native.ViewConfigurationProperties item = default;
            Struct("XrViewConfigurationProperties", sizeof(Native.ViewConfigurationProperties));
            Field("XrViewConfigurationProperties.type", &item, &item.Type);
            Field("XrViewConfigurationProperties.next", &item, &item.Next);
            Field("XrViewConfigurationProperties.viewConfigurationType", &item, &item.ViewConfigurationType);
            Field("XrViewConfigurationProperties.fovMutable", &item, &item.FovMutable);
        }
        {
            Native.ViewConfigurationView item = default;
            Struct("XrViewConfigurationView", sizeof(Native.ViewConfigurationView));
            Field("XrViewConfigurationView.type", &item, &item.Type);
            Field("XrViewConfigurationView.next", &item, &item.Next);
            Field("XrViewConfigurationView.recommendedImageRectWidth", &item, &item.RecommendedImageRectWidth);
            Field("XrViewConfigurationView.maxImageRectWidth", &item, &item.MaxImageRectWidth);
            Field("XrViewConfigurationView.recommendedImageRectHeight", &item, &item.RecommendedImageRectHeight);
            Field("XrViewConfigurationView.maxImageRectHeight", &item, &item.MaxImageRectHeight);
            Field("XrViewConfigurationView.recommendedSwapchainSampleCount", &item, &item.RecommendedSwapchainSampleCount);
            Field("XrViewConfigurationView.maxSwapchainSampleCount", &item, &item.MaxSwapchainSampleCount);
        }
        {
            Native.SessionCreateInfo item = default;
            Struct("XrSessionCreateInfo", sizeof(Native.SessionCreateInfo));
            Field("XrSessionCreateInfo.type", &item, &item.Type);
            Field("XrSessionCreateInfo.next", &item, &item.Next);
            Field("XrSessionCreateInfo.createFlags", &item, &item.CreateFlags);
            Field("XrSessionCreateInfo.systemId", &item, &item.SystemId);
        }
        {
            Native.SessionBeginInfo item = default;
            Struct("XrSessionBeginInfo", sizeof(Native.SessionBeginInfo));
            Field("XrSessionBeginInfo.type", &item, &item.Type);
            Field("XrSessionBeginInfo.next", &item, &item.Next);
            Field("XrSessionBeginInfo.primaryViewConfigurationType", &item, &item.PrimaryViewConfigurationType);
        }
        {
            Native.SwapchainCreateInfo item = default;
            Struct("XrSwapchainCreateInfo", sizeof(Native.SwapchainCreateInfo));
            Field("XrSwapchainCreateInfo.type", &item, &item.Type);
            Field("XrSwapchainCreateInfo.next", &item, &item.Next);
            Field("XrSwapchainCreateInfo.createFlags", &item, &item.CreateFlags);
            Field("XrSwapchainCreateInfo.usageFlags", &item, &item.UsageFlags);
            Field("XrSwapchainCreateInfo.format", &item, &item.Format);
            Field("XrSwapchainCreateInfo.sampleCount", &item, &item.SampleCount);
            Field("XrSwapchainCreateInfo.width", &item, &item.Width);
            Field("XrSwapchainCreateInfo.height", &item, &item.Height);
            Field("XrSwapchainCreateInfo.faceCount", &item, &item.FaceCount);
            Field("XrSwapchainCreateInfo.arraySize", &item, &item.ArraySize);
            Field("XrSwapchainCreateInfo.mipCount", &item, &item.MipCount);
        }
        {
            Native.SwapchainImageBaseHeader item = default;
            Struct("XrSwapchainImageBaseHeader", sizeof(Native.SwapchainImageBaseHeader));
            Field("XrSwapchainImageBaseHeader.type", &item, &item.Type);
            Field("XrSwapchainImageBaseHeader.next", &item, &item.Next);
        }
        {
            Native.SwapchainImageAcquireInfo item = default;
            Struct("XrSwapchainImageAcquireInfo", sizeof(Native.SwapchainImageAcquireInfo));
            Field("XrSwapchainImageAcquireInfo.type", &item, &item.Type);
            Field("XrSwapchainImageAcquireInfo.next", &item, &item.Next);
        }
        {
            Native.SwapchainImageWaitInfo item = default;
            Struct("XrSwapchainImageWaitInfo", sizeof(Native.SwapchainImageWaitInfo));
            Field("XrSwapchainImageWaitInfo.type", &item, &item.Type);
            Field("XrSwapchainImageWaitInfo.next", &item, &item.Next);
            Field("XrSwapchainImageWaitInfo.timeout", &item, &item.Timeout);
        }
        {
            Native.SwapchainImageReleaseInfo item = default;
            Struct("XrSwapchainImageReleaseInfo", sizeof(Native.SwapchainImageReleaseInfo));
            Field("XrSwapchainImageReleaseInfo.type", &item, &item.Type);
            Field("XrSwapchainImageReleaseInfo.next", &item, &item.Next);
        }
        {
            Native.ReferenceSpaceCreateInfo item = default;
            Struct("XrReferenceSpaceCreateInfo", sizeof(Native.ReferenceSpaceCreateInfo));
            Field("XrReferenceSpaceCreateInfo.type", &item, &item.Type);
            Field("XrReferenceSpaceCreateInfo.next", &item, &item.Next);
            Field("XrReferenceSpaceCreateInfo.referenceSpaceType", &item, &item.ReferenceSpaceType);
            Field("XrReferenceSpaceCreateInfo.poseInReferenceSpace", &item, &item.PoseInReferenceSpace);
        }
        {
            Native.ActionSpaceCreateInfo item = default;
            Struct("XrActionSpaceCreateInfo", sizeof(Native.ActionSpaceCreateInfo));
            Field("XrActionSpaceCreateInfo.type", &item, &item.Type);
            Field("XrActionSpaceCreateInfo.next", &item, &item.Next);
            Field("XrActionSpaceCreateInfo.action", &item, &item.Action);
            Field("XrActionSpaceCreateInfo.subactionPath", &item, &item.SubactionPath);
            Field("XrActionSpaceCreateInfo.poseInActionSpace", &item, &item.PoseInActionSpace);
        }
        {
            Native.SpaceLocation item = default;
            Struct("XrSpaceLocation", sizeof(Native.SpaceLocation));
            Field("XrSpaceLocation.type", &item, &item.Type);
            Field("XrSpaceLocation.next", &item, &item.Next);
            Field("XrSpaceLocation.locationFlags", &item, &item.LocationFlags);
            Field("XrSpaceLocation.pose", &item, &item.Pose);
        }
        {
            Native.SpaceVelocity item = default;
            Struct("XrSpaceVelocity", sizeof(Native.SpaceVelocity));
            Field("XrSpaceVelocity.type", &item, &item.Type);
            Field("XrSpaceVelocity.next", &item, &item.Next);
            Field("XrSpaceVelocity.velocityFlags", &item, &item.VelocityFlags);
            Field("XrSpaceVelocity.linearVelocity", &item, &item.LinearVelocity);
            Field("XrSpaceVelocity.angularVelocity", &item, &item.AngularVelocity);
            Constant("XR_TYPE_SPACE_VELOCITY", (long)Native.StructureType.SpaceVelocity);
            Constant("XR_SPACE_VELOCITY_LINEAR_VALID_BIT", (long)SpaceVelocityFlags.LinearValid);
            Constant("XR_SPACE_VELOCITY_ANGULAR_VALID_BIT", (long)SpaceVelocityFlags.AngularValid);
        }
        {
            Native.HandTrackerCreateInfoEXT item = default;
            Struct("XrHandTrackerCreateInfoEXT", sizeof(Native.HandTrackerCreateInfoEXT));
            Field("XrHandTrackerCreateInfoEXT.type", &item, &item.Type);
            Field("XrHandTrackerCreateInfoEXT.next", &item, &item.Next);
            Field("XrHandTrackerCreateInfoEXT.hand", &item, &item.Hand);
            Field("XrHandTrackerCreateInfoEXT.handJointSet", &item, &item.HandJointSet);
            Constant("XR_TYPE_HAND_TRACKER_CREATE_INFO_EXT", (long)Native.StructureType.HandTrackerCreateInfoEXT);
            Constant("XR_OBJECT_TYPE_HAND_TRACKER_EXT", (long)Native.ObjectType.HandTrackerEXT);
            Constant("XR_HAND_LEFT_EXT", (long)Native.HandEXT.Left);
            Constant("XR_HAND_RIGHT_EXT", (long)Native.HandEXT.Right);
            Constant("XR_HAND_JOINT_SET_DEFAULT_EXT", (long)Native.HandJointSetEXT.Default);
        }
        {
            Native.HandJointsLocateInfoEXT item = default;
            Struct("XrHandJointsLocateInfoEXT", sizeof(Native.HandJointsLocateInfoEXT));
            Field("XrHandJointsLocateInfoEXT.type", &item, &item.Type);
            Field("XrHandJointsLocateInfoEXT.next", &item, &item.Next);
            Field("XrHandJointsLocateInfoEXT.baseSpace", &item, &item.BaseSpace);
            Field("XrHandJointsLocateInfoEXT.time", &item, &item.Time);
            Constant("XR_TYPE_HAND_JOINTS_LOCATE_INFO_EXT", (long)Native.StructureType.HandJointsLocateInfoEXT);
        }
        {
            Native.HandJointLocationsEXT item = default;
            Struct("XrHandJointLocationsEXT", sizeof(Native.HandJointLocationsEXT));
            Field("XrHandJointLocationsEXT.type", &item, &item.Type);
            Field("XrHandJointLocationsEXT.next", &item, &item.Next);
            Field("XrHandJointLocationsEXT.isActive", &item, &item.IsActive);
            Field("XrHandJointLocationsEXT.jointCount", &item, &item.JointCount);
            Field("XrHandJointLocationsEXT.jointLocations", &item, &item.JointLocations);
            Constant("XR_TYPE_HAND_JOINT_LOCATIONS_EXT", (long)Native.StructureType.HandJointLocationsEXT);
        }
        {
            HandJointPlace item = default;
            Struct("XrHandJointLocationEXT", sizeof(HandJointPlace));
            Field("XrHandJointLocationEXT.locationFlags", &item, &item.Flags);
            Field("XrHandJointLocationEXT.pose", &item, &item.Pose);
            Field("XrHandJointLocationEXT.radius", &item, &item.Radius);
            Constant("XR_HAND_JOINT_COUNT_EXT", XrHandTracker.JointCount);
            Constant("XR_HAND_JOINT_WRIST_EXT", (long)HandJoint.Wrist);
            Constant("XR_HAND_JOINT_THUMB_TIP_EXT", (long)HandJoint.ThumbTip);
            Constant("XR_HAND_JOINT_INDEX_TIP_EXT", (long)HandJoint.IndexTip);
            Constant("XR_HAND_JOINT_LITTLE_METACARPAL_EXT", (long)HandJoint.LittleMetacarpal);
        }
        {
            Native.ViewLocateInfo item = default;
            Struct("XrViewLocateInfo", sizeof(Native.ViewLocateInfo));
            Field("XrViewLocateInfo.type", &item, &item.Type);
            Field("XrViewLocateInfo.next", &item, &item.Next);
            Field("XrViewLocateInfo.viewConfigurationType", &item, &item.ViewConfigurationType);
            Field("XrViewLocateInfo.displayTime", &item, &item.DisplayTime);
            Field("XrViewLocateInfo.space", &item, &item.Space);
        }
        {
            Native.ViewState item = default;
            Struct("XrViewState", sizeof(Native.ViewState));
            Field("XrViewState.type", &item, &item.Type);
            Field("XrViewState.next", &item, &item.Next);
            Field("XrViewState.viewStateFlags", &item, &item.ViewStateFlags);
        }
        {
            Native.View item = default;
            Struct("XrView", sizeof(Native.View));
            Field("XrView.type", &item, &item.Type);
            Field("XrView.next", &item, &item.Next);
            Field("XrView.pose", &item, &item.Pose);
            Field("XrView.fov", &item, &item.Fov);
        }
        {
            Native.FrameWaitInfo item = default;
            Struct("XrFrameWaitInfo", sizeof(Native.FrameWaitInfo));
            Field("XrFrameWaitInfo.type", &item, &item.Type);
            Field("XrFrameWaitInfo.next", &item, &item.Next);
        }
        {
            Native.FrameState item = default;
            Struct("XrFrameState", sizeof(Native.FrameState));
            Field("XrFrameState.type", &item, &item.Type);
            Field("XrFrameState.next", &item, &item.Next);
            Field("XrFrameState.predictedDisplayTime", &item, &item.PredictedDisplayTime);
            Field("XrFrameState.predictedDisplayPeriod", &item, &item.PredictedDisplayPeriod);
            Field("XrFrameState.shouldRender", &item, &item.ShouldRender);
        }
        {
            Native.FrameBeginInfo item = default;
            Struct("XrFrameBeginInfo", sizeof(Native.FrameBeginInfo));
            Field("XrFrameBeginInfo.type", &item, &item.Type);
            Field("XrFrameBeginInfo.next", &item, &item.Next);
        }
        {
            Native.FrameEndInfo item = default;
            Struct("XrFrameEndInfo", sizeof(Native.FrameEndInfo));
            Field("XrFrameEndInfo.type", &item, &item.Type);
            Field("XrFrameEndInfo.next", &item, &item.Next);
            Field("XrFrameEndInfo.displayTime", &item, &item.DisplayTime);
            Field("XrFrameEndInfo.environmentBlendMode", &item, &item.EnvironmentBlendMode);
            Field("XrFrameEndInfo.layerCount", &item, &item.LayerCount);
            Field("XrFrameEndInfo.layers", &item, &item.Layers);
        }
        {
            Native.CompositionLayerBaseHeader item = default;
            Struct("XrCompositionLayerBaseHeader", sizeof(Native.CompositionLayerBaseHeader));
            Field("XrCompositionLayerBaseHeader.type", &item, &item.Type);
            Field("XrCompositionLayerBaseHeader.next", &item, &item.Next);
            Field("XrCompositionLayerBaseHeader.layerFlags", &item, &item.LayerFlags);
            Field("XrCompositionLayerBaseHeader.space", &item, &item.Space);
        }
        {
            Native.SwapchainSubImage item = default;
            Struct("XrSwapchainSubImage", sizeof(Native.SwapchainSubImage));
            Field("XrSwapchainSubImage.swapchain", &item, &item.Swapchain);
            Field("XrSwapchainSubImage.imageRect", &item, &item.ImageRect);
            Field("XrSwapchainSubImage.imageArrayIndex", &item, &item.ImageArrayIndex);
        }
        {
            Native.CompositionLayerProjectionView item = default;
            Struct("XrCompositionLayerProjectionView", sizeof(Native.CompositionLayerProjectionView));
            Field("XrCompositionLayerProjectionView.type", &item, &item.Type);
            Field("XrCompositionLayerProjectionView.next", &item, &item.Next);
            Field("XrCompositionLayerProjectionView.pose", &item, &item.Pose);
            Field("XrCompositionLayerProjectionView.fov", &item, &item.Fov);
            Field("XrCompositionLayerProjectionView.subImage", &item, &item.SubImage);
        }
        {
            Native.CompositionLayerProjection item = default;
            Struct("XrCompositionLayerProjection", sizeof(Native.CompositionLayerProjection));
            Field("XrCompositionLayerProjection.type", &item, &item.Type);
            Field("XrCompositionLayerProjection.next", &item, &item.Next);
            Field("XrCompositionLayerProjection.layerFlags", &item, &item.LayerFlags);
            Field("XrCompositionLayerProjection.space", &item, &item.Space);
            Field("XrCompositionLayerProjection.viewCount", &item, &item.ViewCount);
            Field("XrCompositionLayerProjection.views", &item, &item.Views);
        }
        {
            Native.CompositionLayerQuad item = default;
            Struct("XrCompositionLayerQuad", sizeof(Native.CompositionLayerQuad));
            Field("XrCompositionLayerQuad.type", &item, &item.Type);
            Field("XrCompositionLayerQuad.next", &item, &item.Next);
            Field("XrCompositionLayerQuad.layerFlags", &item, &item.LayerFlags);
            Field("XrCompositionLayerQuad.space", &item, &item.Space);
            Field("XrCompositionLayerQuad.eyeVisibility", &item, &item.EyeVisibility);
            Field("XrCompositionLayerQuad.subImage", &item, &item.SubImage);
            Field("XrCompositionLayerQuad.pose", &item, &item.Pose);
            Field("XrCompositionLayerQuad.size", &item, &item.Size);
        }
        {
            Native.CompositionLayerDepthInfoKHR item = default;
            Struct("XrCompositionLayerDepthInfoKHR", sizeof(Native.CompositionLayerDepthInfoKHR));
            Field("XrCompositionLayerDepthInfoKHR.type", &item, &item.Type);
            Field("XrCompositionLayerDepthInfoKHR.next", &item, &item.Next);
            Field("XrCompositionLayerDepthInfoKHR.subImage", &item, &item.SubImage);
            Field("XrCompositionLayerDepthInfoKHR.minDepth", &item, &item.MinDepth);
            Field("XrCompositionLayerDepthInfoKHR.maxDepth", &item, &item.MaxDepth);
            Field("XrCompositionLayerDepthInfoKHR.nearZ", &item, &item.NearZ);
            Field("XrCompositionLayerDepthInfoKHR.farZ", &item, &item.FarZ);
        }
        {
            Native.VisibilityMaskKHR item = default;
            Struct("XrVisibilityMaskKHR", sizeof(Native.VisibilityMaskKHR));
            Field("XrVisibilityMaskKHR.type", &item, &item.Type);
            Field("XrVisibilityMaskKHR.next", &item, &item.Next);
            Field("XrVisibilityMaskKHR.vertexCapacityInput", &item, &item.VertexCapacityInput);
            Field("XrVisibilityMaskKHR.vertexCountOutput", &item, &item.VertexCountOutput);
            Field("XrVisibilityMaskKHR.vertices", &item, &item.Vertices);
            Field("XrVisibilityMaskKHR.indexCapacityInput", &item, &item.IndexCapacityInput);
            Field("XrVisibilityMaskKHR.indexCountOutput", &item, &item.IndexCountOutput);
            Field("XrVisibilityMaskKHR.indices", &item, &item.Indices);
        }
        {
            Native.ActionSetCreateInfo item = default;
            Struct("XrActionSetCreateInfo", sizeof(Native.ActionSetCreateInfo));
            Field("XrActionSetCreateInfo.type", &item, &item.Type);
            Field("XrActionSetCreateInfo.next", &item, &item.Next);
            Field("XrActionSetCreateInfo.actionSetName", &item, item.ActionSetName);
            Field("XrActionSetCreateInfo.localizedActionSetName", &item, item.LocalizedActionSetName);
            Field("XrActionSetCreateInfo.priority", &item, &item.Priority);
        }
        {
            Native.ActionCreateInfo item = default;
            Struct("XrActionCreateInfo", sizeof(Native.ActionCreateInfo));
            Field("XrActionCreateInfo.type", &item, &item.Type);
            Field("XrActionCreateInfo.next", &item, &item.Next);
            Field("XrActionCreateInfo.actionName", &item, item.ActionName);
            Field("XrActionCreateInfo.actionType", &item, &item.ActionType);
            Field("XrActionCreateInfo.countSubactionPaths", &item, &item.CountSubactionPaths);
            Field("XrActionCreateInfo.subactionPaths", &item, &item.SubactionPaths);
            Field("XrActionCreateInfo.localizedActionName", &item, item.LocalizedActionName);
        }
        {
            Native.ActionSuggestedBinding item = default;
            Struct("XrActionSuggestedBinding", sizeof(Native.ActionSuggestedBinding));
            Field("XrActionSuggestedBinding.action", &item, &item.Action);
            Field("XrActionSuggestedBinding.binding", &item, &item.Binding);
        }
        {
            Native.InteractionProfileSuggestedBinding item = default;
            Struct("XrInteractionProfileSuggestedBinding", sizeof(Native.InteractionProfileSuggestedBinding));
            Field("XrInteractionProfileSuggestedBinding.type", &item, &item.Type);
            Field("XrInteractionProfileSuggestedBinding.next", &item, &item.Next);
            Field("XrInteractionProfileSuggestedBinding.interactionProfile", &item, &item.InteractionProfile);
            Field("XrInteractionProfileSuggestedBinding.countSuggestedBindings", &item, &item.CountSuggestedBindings);
            Field("XrInteractionProfileSuggestedBinding.suggestedBindings", &item, &item.SuggestedBindings);
        }
        {
            Native.SessionActionSetsAttachInfo item = default;
            Struct("XrSessionActionSetsAttachInfo", sizeof(Native.SessionActionSetsAttachInfo));
            Field("XrSessionActionSetsAttachInfo.type", &item, &item.Type);
            Field("XrSessionActionSetsAttachInfo.next", &item, &item.Next);
            Field("XrSessionActionSetsAttachInfo.countActionSets", &item, &item.CountActionSets);
            Field("XrSessionActionSetsAttachInfo.actionSets", &item, &item.ActionSets);
        }
        {
            Native.InteractionProfileState item = default;
            Struct("XrInteractionProfileState", sizeof(Native.InteractionProfileState));
            Field("XrInteractionProfileState.type", &item, &item.Type);
            Field("XrInteractionProfileState.next", &item, &item.Next);
            Field("XrInteractionProfileState.interactionProfile", &item, &item.InteractionProfile);
        }
        {
            Native.ActionStateGetInfo item = default;
            Struct("XrActionStateGetInfo", sizeof(Native.ActionStateGetInfo));
            Field("XrActionStateGetInfo.type", &item, &item.Type);
            Field("XrActionStateGetInfo.next", &item, &item.Next);
            Field("XrActionStateGetInfo.action", &item, &item.Action);
            Field("XrActionStateGetInfo.subactionPath", &item, &item.SubactionPath);
        }
        {
            Native.ActionStateBoolean item = default;
            Struct("XrActionStateBoolean", sizeof(Native.ActionStateBoolean));
            Field("XrActionStateBoolean.type", &item, &item.Type);
            Field("XrActionStateBoolean.next", &item, &item.Next);
            Field("XrActionStateBoolean.currentState", &item, &item.CurrentState);
            Field("XrActionStateBoolean.changedSinceLastSync", &item, &item.ChangedSinceLastSync);
            Field("XrActionStateBoolean.lastChangeTime", &item, &item.LastChangeTime);
            Field("XrActionStateBoolean.isActive", &item, &item.IsActive);
        }
        {
            Native.ActionStateFloat item = default;
            Struct("XrActionStateFloat", sizeof(Native.ActionStateFloat));
            Field("XrActionStateFloat.type", &item, &item.Type);
            Field("XrActionStateFloat.next", &item, &item.Next);
            Field("XrActionStateFloat.currentState", &item, &item.CurrentState);
            Field("XrActionStateFloat.changedSinceLastSync", &item, &item.ChangedSinceLastSync);
            Field("XrActionStateFloat.lastChangeTime", &item, &item.LastChangeTime);
            Field("XrActionStateFloat.isActive", &item, &item.IsActive);
        }
        {
            Native.ActionStateVector2f item = default;
            Struct("XrActionStateVector2f", sizeof(Native.ActionStateVector2f));
            Field("XrActionStateVector2f.type", &item, &item.Type);
            Field("XrActionStateVector2f.next", &item, &item.Next);
            Field("XrActionStateVector2f.currentState", &item, &item.CurrentState);
            Field("XrActionStateVector2f.changedSinceLastSync", &item, &item.ChangedSinceLastSync);
            Field("XrActionStateVector2f.lastChangeTime", &item, &item.LastChangeTime);
            Field("XrActionStateVector2f.isActive", &item, &item.IsActive);
        }
        {
            Native.ActionStatePose item = default;
            Struct("XrActionStatePose", sizeof(Native.ActionStatePose));
            Field("XrActionStatePose.type", &item, &item.Type);
            Field("XrActionStatePose.next", &item, &item.Next);
            Field("XrActionStatePose.isActive", &item, &item.IsActive);
        }
        {
            Native.ActiveActionSet item = default;
            Struct("XrActiveActionSet", sizeof(Native.ActiveActionSet));
            Field("XrActiveActionSet.actionSet", &item, &item.ActionSet);
            Field("XrActiveActionSet.subactionPath", &item, &item.SubactionPath);
        }
        {
            Native.ActionsSyncInfo item = default;
            Struct("XrActionsSyncInfo", sizeof(Native.ActionsSyncInfo));
            Field("XrActionsSyncInfo.type", &item, &item.Type);
            Field("XrActionsSyncInfo.next", &item, &item.Next);
            Field("XrActionsSyncInfo.countActiveActionSets", &item, &item.CountActiveActionSets);
            Field("XrActionsSyncInfo.activeActionSets", &item, &item.ActiveActionSets);
        }
        {
            Native.HapticActionInfo item = default;
            Struct("XrHapticActionInfo", sizeof(Native.HapticActionInfo));
            Field("XrHapticActionInfo.type", &item, &item.Type);
            Field("XrHapticActionInfo.next", &item, &item.Next);
            Field("XrHapticActionInfo.action", &item, &item.Action);
            Field("XrHapticActionInfo.subactionPath", &item, &item.SubactionPath);
        }
        {
            Native.HapticBaseHeader item = default;
            Struct("XrHapticBaseHeader", sizeof(Native.HapticBaseHeader));
            Field("XrHapticBaseHeader.type", &item, &item.Type);
            Field("XrHapticBaseHeader.next", &item, &item.Next);
        }
        {
            Native.HapticVibration item = default;
            Struct("XrHapticVibration", sizeof(Native.HapticVibration));
            Field("XrHapticVibration.type", &item, &item.Type);
            Field("XrHapticVibration.next", &item, &item.Next);
            Field("XrHapticVibration.duration", &item, &item.Duration);
            Field("XrHapticVibration.frequency", &item, &item.Frequency);
            Field("XrHapticVibration.amplitude", &item, &item.Amplitude);
        }
        {
            Native.EventDataBaseHeader item = default;
            Struct("XrEventDataBaseHeader", sizeof(Native.EventDataBaseHeader));
            Field("XrEventDataBaseHeader.type", &item, &item.Type);
            Field("XrEventDataBaseHeader.next", &item, &item.Next);
        }
        {
            Native.EventDataBuffer item = default;
            Struct("XrEventDataBuffer", sizeof(Native.EventDataBuffer));
            Field("XrEventDataBuffer.type", &item, &item.Type);
            Field("XrEventDataBuffer.next", &item, &item.Next);
            Field("XrEventDataBuffer.varying", &item, item.Varying);
        }
        {
            Native.EventDataEventsLost item = default;
            Struct("XrEventDataEventsLost", sizeof(Native.EventDataEventsLost));
            Field("XrEventDataEventsLost.type", &item, &item.Type);
            Field("XrEventDataEventsLost.next", &item, &item.Next);
            Field("XrEventDataEventsLost.lostEventCount", &item, &item.LostEventCount);
        }
        {
            Native.EventDataInstanceLossPending item = default;
            Struct("XrEventDataInstanceLossPending", sizeof(Native.EventDataInstanceLossPending));
            Field("XrEventDataInstanceLossPending.type", &item, &item.Type);
            Field("XrEventDataInstanceLossPending.next", &item, &item.Next);
            Field("XrEventDataInstanceLossPending.lossTime", &item, &item.LossTime);
        }
        {
            Native.EventDataSessionStateChanged item = default;
            Struct("XrEventDataSessionStateChanged", sizeof(Native.EventDataSessionStateChanged));
            Field("XrEventDataSessionStateChanged.type", &item, &item.Type);
            Field("XrEventDataSessionStateChanged.next", &item, &item.Next);
            Field("XrEventDataSessionStateChanged.session", &item, &item.Session);
            Field("XrEventDataSessionStateChanged.state", &item, &item.State);
            Field("XrEventDataSessionStateChanged.time", &item, &item.Time);
        }
        {
            Native.EventDataReferenceSpaceChangePending item = default;
            Struct("XrEventDataReferenceSpaceChangePending", sizeof(Native.EventDataReferenceSpaceChangePending));
            Field("XrEventDataReferenceSpaceChangePending.type", &item, &item.Type);
            Field("XrEventDataReferenceSpaceChangePending.next", &item, &item.Next);
            Field("XrEventDataReferenceSpaceChangePending.session", &item, &item.Session);
            Field("XrEventDataReferenceSpaceChangePending.referenceSpaceType", &item, &item.ReferenceSpaceType);
            Field("XrEventDataReferenceSpaceChangePending.changeTime", &item, &item.ChangeTime);
            Field("XrEventDataReferenceSpaceChangePending.poseValid", &item, &item.PoseValid);
            Field("XrEventDataReferenceSpaceChangePending.poseInPreviousSpace", &item, &item.PoseInPreviousSpace);
        }
        {
            Native.EventDataInteractionProfileChanged item = default;
            Struct("XrEventDataInteractionProfileChanged", sizeof(Native.EventDataInteractionProfileChanged));
            Field("XrEventDataInteractionProfileChanged.type", &item, &item.Type);
            Field("XrEventDataInteractionProfileChanged.next", &item, &item.Next);
            Field("XrEventDataInteractionProfileChanged.session", &item, &item.Session);
        }
        {
            Native.EventDataVisibilityMaskChangedKHR item = default;
            Struct("XrEventDataVisibilityMaskChangedKHR", sizeof(Native.EventDataVisibilityMaskChangedKHR));
            Field("XrEventDataVisibilityMaskChangedKHR.type", &item, &item.Type);
            Field("XrEventDataVisibilityMaskChangedKHR.next", &item, &item.Next);
            Field("XrEventDataVisibilityMaskChangedKHR.session", &item, &item.Session);
            Field("XrEventDataVisibilityMaskChangedKHR.viewConfigurationType", &item, &item.ViewConfigurationType);
            Field("XrEventDataVisibilityMaskChangedKHR.viewIndex", &item, &item.ViewIndex);
        }
        {
            Native.EventDataDisplayRefreshRateChangedFB item = default;
            Struct("XrEventDataDisplayRefreshRateChangedFB", sizeof(Native.EventDataDisplayRefreshRateChangedFB));
            Field("XrEventDataDisplayRefreshRateChangedFB.type", &item, &item.Type);
            Field("XrEventDataDisplayRefreshRateChangedFB.next", &item, &item.Next);
            Field("XrEventDataDisplayRefreshRateChangedFB.fromDisplayRefreshRate", &item, &item.FromDisplayRefreshRate);
            Field("XrEventDataDisplayRefreshRateChangedFB.toDisplayRefreshRate", &item, &item.ToDisplayRefreshRate);
        }
        {
            Native.Luid item = default;
            Struct("LUID", sizeof(Native.Luid));
            Field("LUID.LowPart", &item, &item.LowPart);
            Field("LUID.HighPart", &item, &item.HighPart);
        }
        {
            Native.GraphicsBindingD3D11KHR item = default;
            Struct("XrGraphicsBindingD3D11KHR", sizeof(Native.GraphicsBindingD3D11KHR));
            Field("XrGraphicsBindingD3D11KHR.type", &item, &item.Type);
            Field("XrGraphicsBindingD3D11KHR.next", &item, &item.Next);
            Field("XrGraphicsBindingD3D11KHR.device", &item, &item.Device);
        }
        {
            Native.SwapchainImageD3D11KHR item = default;
            Struct("XrSwapchainImageD3D11KHR", sizeof(Native.SwapchainImageD3D11KHR));
            Field("XrSwapchainImageD3D11KHR.type", &item, &item.Type);
            Field("XrSwapchainImageD3D11KHR.next", &item, &item.Next);
            Field("XrSwapchainImageD3D11KHR.texture", &item, &item.Texture);
        }
        {
            Native.GraphicsRequirementsD3D11KHR item = default;
            Struct("XrGraphicsRequirementsD3D11KHR", sizeof(Native.GraphicsRequirementsD3D11KHR));
            Field("XrGraphicsRequirementsD3D11KHR.type", &item, &item.Type);
            Field("XrGraphicsRequirementsD3D11KHR.next", &item, &item.Next);
            Field("XrGraphicsRequirementsD3D11KHR.adapterLuid", &item, &item.AdapterLuid);
            Field("XrGraphicsRequirementsD3D11KHR.minFeatureLevel", &item, &item.MinFeatureLevel);
        }
        {
            Native.GraphicsBindingD3D12KHR item = default;
            Struct("XrGraphicsBindingD3D12KHR", sizeof(Native.GraphicsBindingD3D12KHR));
            Field("XrGraphicsBindingD3D12KHR.type", &item, &item.Type);
            Field("XrGraphicsBindingD3D12KHR.next", &item, &item.Next);
            Field("XrGraphicsBindingD3D12KHR.device", &item, &item.Device);
            Field("XrGraphicsBindingD3D12KHR.queue", &item, &item.Queue);
        }
        {
            Native.SwapchainImageD3D12KHR item = default;
            Struct("XrSwapchainImageD3D12KHR", sizeof(Native.SwapchainImageD3D12KHR));
            Field("XrSwapchainImageD3D12KHR.type", &item, &item.Type);
            Field("XrSwapchainImageD3D12KHR.next", &item, &item.Next);
            Field("XrSwapchainImageD3D12KHR.texture", &item, &item.Texture);
        }
        {
            Native.GraphicsRequirementsD3D12KHR item = default;
            Struct("XrGraphicsRequirementsD3D12KHR", sizeof(Native.GraphicsRequirementsD3D12KHR));
            Field("XrGraphicsRequirementsD3D12KHR.type", &item, &item.Type);
            Field("XrGraphicsRequirementsD3D12KHR.next", &item, &item.Next);
            Field("XrGraphicsRequirementsD3D12KHR.adapterLuid", &item, &item.AdapterLuid);
            Field("XrGraphicsRequirementsD3D12KHR.minFeatureLevel", &item, &item.MinFeatureLevel);
        }
        {
            Native.GraphicsBindingVulkan2KHR item = default;
            Struct("XrGraphicsBindingVulkan2KHR", sizeof(Native.GraphicsBindingVulkan2KHR));
            Field("XrGraphicsBindingVulkan2KHR.type", &item, &item.Type);
            Field("XrGraphicsBindingVulkan2KHR.next", &item, &item.Next);
            Field("XrGraphicsBindingVulkan2KHR.instance", &item, &item.Instance);
            Field("XrGraphicsBindingVulkan2KHR.physicalDevice", &item, &item.PhysicalDevice);
            Field("XrGraphicsBindingVulkan2KHR.device", &item, &item.Device);
            Field("XrGraphicsBindingVulkan2KHR.queueFamilyIndex", &item, &item.QueueFamilyIndex);
            Field("XrGraphicsBindingVulkan2KHR.queueIndex", &item, &item.QueueIndex);
        }
        {
            Native.SwapchainImageVulkan2KHR item = default;
            Struct("XrSwapchainImageVulkan2KHR", sizeof(Native.SwapchainImageVulkan2KHR));
            Field("XrSwapchainImageVulkan2KHR.type", &item, &item.Type);
            Field("XrSwapchainImageVulkan2KHR.next", &item, &item.Next);
            Field("XrSwapchainImageVulkan2KHR.image", &item, &item.Image);
        }
        {
            Native.GraphicsRequirementsVulkan2KHR item = default;
            Struct("XrGraphicsRequirementsVulkan2KHR", sizeof(Native.GraphicsRequirementsVulkan2KHR));
            Field("XrGraphicsRequirementsVulkan2KHR.type", &item, &item.Type);
            Field("XrGraphicsRequirementsVulkan2KHR.next", &item, &item.Next);
            Field("XrGraphicsRequirementsVulkan2KHR.minApiVersionSupported", &item, &item.MinApiVersionSupported);
            Field("XrGraphicsRequirementsVulkan2KHR.maxApiVersionSupported", &item, &item.MaxApiVersionSupported);
        }
        {
            Native.VulkanInstanceCreateInfoKHR item = default;
            Struct("XrVulkanInstanceCreateInfoKHR", sizeof(Native.VulkanInstanceCreateInfoKHR));
            Field("XrVulkanInstanceCreateInfoKHR.type", &item, &item.Type);
            Field("XrVulkanInstanceCreateInfoKHR.next", &item, &item.Next);
            Field("XrVulkanInstanceCreateInfoKHR.systemId", &item, &item.SystemId);
            Field("XrVulkanInstanceCreateInfoKHR.createFlags", &item, &item.CreateFlags);
            Field("XrVulkanInstanceCreateInfoKHR.pfnGetInstanceProcAddr", &item, &item.PfnGetInstanceProcAddr);
            Field("XrVulkanInstanceCreateInfoKHR.vulkanCreateInfo", &item, &item.VulkanCreateInfo);
            Field("XrVulkanInstanceCreateInfoKHR.vulkanAllocator", &item, &item.VulkanAllocator);
        }
        {
            Native.VulkanDeviceCreateInfoKHR item = default;
            Struct("XrVulkanDeviceCreateInfoKHR", sizeof(Native.VulkanDeviceCreateInfoKHR));
            Field("XrVulkanDeviceCreateInfoKHR.type", &item, &item.Type);
            Field("XrVulkanDeviceCreateInfoKHR.next", &item, &item.Next);
            Field("XrVulkanDeviceCreateInfoKHR.systemId", &item, &item.SystemId);
            Field("XrVulkanDeviceCreateInfoKHR.createFlags", &item, &item.CreateFlags);
            Field("XrVulkanDeviceCreateInfoKHR.pfnGetInstanceProcAddr", &item, &item.PfnGetInstanceProcAddr);
            Field("XrVulkanDeviceCreateInfoKHR.vulkanPhysicalDevice", &item, &item.VulkanPhysicalDevice);
            Field("XrVulkanDeviceCreateInfoKHR.vulkanCreateInfo", &item, &item.VulkanCreateInfo);
            Field("XrVulkanDeviceCreateInfoKHR.vulkanAllocator", &item, &item.VulkanAllocator);
        }
        {
            Native.VulkanGraphicsDeviceGetInfoKHR item = default;
            Struct("XrVulkanGraphicsDeviceGetInfoKHR", sizeof(Native.VulkanGraphicsDeviceGetInfoKHR));
            Field("XrVulkanGraphicsDeviceGetInfoKHR.type", &item, &item.Type);
            Field("XrVulkanGraphicsDeviceGetInfoKHR.next", &item, &item.Next);
            Field("XrVulkanGraphicsDeviceGetInfoKHR.systemId", &item, &item.SystemId);
            Field("XrVulkanGraphicsDeviceGetInfoKHR.vulkanInstance", &item, &item.VulkanInstance);
        }
        {
            Native.NegotiateLoaderInfo item = default;
            Struct("XrNegotiateLoaderInfo", sizeof(Native.NegotiateLoaderInfo));
            Field("XrNegotiateLoaderInfo.structType", &item, &item.StructType);
            Field("XrNegotiateLoaderInfo.structVersion", &item, &item.StructVersion);
            Field("XrNegotiateLoaderInfo.structSize", &item, &item.StructSize);
            Field("XrNegotiateLoaderInfo.minInterfaceVersion", &item, &item.MinInterfaceVersion);
            Field("XrNegotiateLoaderInfo.maxInterfaceVersion", &item, &item.MaxInterfaceVersion);
            Field("XrNegotiateLoaderInfo.minApiVersion", &item, &item.MinApiVersion);
            Field("XrNegotiateLoaderInfo.maxApiVersion", &item, &item.MaxApiVersion);
        }
        {
            Native.NegotiateRuntimeRequest item = default;
            Struct("XrNegotiateRuntimeRequest", sizeof(Native.NegotiateRuntimeRequest));
            Field("XrNegotiateRuntimeRequest.structType", &item, &item.StructType);
            Field("XrNegotiateRuntimeRequest.structVersion", &item, &item.StructVersion);
            Field("XrNegotiateRuntimeRequest.structSize", &item, &item.StructSize);
            Field("XrNegotiateRuntimeRequest.runtimeInterfaceVersion", &item, &item.RuntimeInterfaceVersion);
            Field("XrNegotiateRuntimeRequest.runtimeApiVersion", &item, &item.RuntimeApiVersion);
            Field("XrNegotiateRuntimeRequest.getInstanceProcAddr", &item, &item.GetInstanceProcAddr);
        }
        {
            Posef item = default;
            Struct("XrPosef", sizeof(Posef));
            Field("XrPosef.orientation", &item, &item.Orientation);
            Field("XrPosef.position", &item, &item.Position);
        }
        {
            Fovf item = default;
            Struct("XrFovf", sizeof(Fovf));
            Field("XrFovf.angleLeft", &item, &item.AngleLeft);
            Field("XrFovf.angleRight", &item, &item.AngleRight);
            Field("XrFovf.angleUp", &item, &item.AngleUp);
            Field("XrFovf.angleDown", &item, &item.AngleDown);
        }
        {
            Extent2Di item = default;
            Struct("XrExtent2Di", sizeof(Extent2Di));
            Field("XrExtent2Di.width", &item, &item.Width);
            Field("XrExtent2Di.height", &item, &item.Height);
        }
        {
            Extent2Df item = default;
            Struct("XrExtent2Df", sizeof(Extent2Df));
            Field("XrExtent2Df.width", &item, &item.Width);
            Field("XrExtent2Df.height", &item, &item.Height);
        }
        {
            Offset2Di item = default;
            Struct("XrOffset2Di", sizeof(Offset2Di));
            Field("XrOffset2Di.x", &item, &item.X);
            Field("XrOffset2Di.y", &item, &item.Y);
        }
        {
            Rect2Di item = default;
            Struct("XrRect2Di", sizeof(Rect2Di));
            Field("XrRect2Di.offset", &item, &item.Offset);
            Field("XrRect2Di.extent", &item, &item.Extent);
        }
    }
}
