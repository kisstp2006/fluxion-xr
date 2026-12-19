// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr;

/// <summary>What an OpenXR call answers: zero or a positive value is a success, a negative one an error.</summary>
public enum XrResult
{
    /// <summary>The call did its work.</summary>
    Success = 0,

    /// <summary>A wait ended because its time ran out, not because what it waited for happened.</summary>
    TimeoutExpired = 1,

    /// <summary>The session will be lost soon.</summary>
    SessionLossPending = 3,

    /// <summary>No event is waiting.</summary>
    EventUnavailable = 4,

    /// <summary>The bounds of the space are not known.</summary>
    SpaceBoundsUnavailable = 7,

    /// <summary>The session does not have input focus.</summary>
    SessionNotFocused = 8,

    /// <summary>The frame was dropped by the runtime.</summary>
    FrameDiscarded = 9,

    /// <summary>An argument or a structure broke a rule of the specification.</summary>
    ErrorValidationFailure = -1,

    /// <summary>The runtime failed in a way it cannot describe further.</summary>
    ErrorRuntimeFailure = -2,

    /// <summary>The runtime ran out of memory.</summary>
    ErrorOutOfMemory = -3,

    /// <summary>The runtime does not support the requested API version.</summary>
    ErrorApiVersionUnsupported = -4,

    /// <summary>The runtime could not start.</summary>
    ErrorInitializationFailed = -6,

    /// <summary>The runtime does not implement the function.</summary>
    ErrorFunctionUnsupported = -7,

    /// <summary>The runtime or the device does not support the requested feature.</summary>
    ErrorFeatureUnsupported = -8,

    /// <summary>An extension asked for is not offered by the runtime.</summary>
    ErrorExtensionNotPresent = -9,

    /// <summary>A limit of the runtime was reached.</summary>
    ErrorLimitReached = -10,

    /// <summary>The buffer given is too small for the answer.</summary>
    ErrorSizeInsufficient = -11,

    /// <summary>A handle is not valid.</summary>
    ErrorHandleInvalid = -12,

    /// <summary>The instance was lost.</summary>
    ErrorInstanceLost = -13,

    /// <summary>The session is already running.</summary>
    ErrorSessionRunning = -14,

    /// <summary>The session is not running.</summary>
    ErrorSessionNotRunning = -16,

    /// <summary>The session was lost.</summary>
    ErrorSessionLost = -17,

    /// <summary>The system id is not valid.</summary>
    ErrorSystemInvalid = -18,

    /// <summary>A path handle is not valid.</summary>
    ErrorPathInvalid = -19,

    /// <summary>The runtime cannot make more paths.</summary>
    ErrorPathCountExceeded = -20,

    /// <summary>A path string breaks the path rules.</summary>
    ErrorPathFormatInvalid = -21,

    /// <summary>The path is well formed but the runtime does not know it.</summary>
    ErrorPathUnsupported = -22,

    /// <summary>A layer is not valid.</summary>
    ErrorLayerInvalid = -23,

    /// <summary>The frame has more layers than the runtime accepts.</summary>
    ErrorLayerLimitExceeded = -24,

    /// <summary>An image rectangle reaches outside its swapchain.</summary>
    ErrorSwapchainRectInvalid = -25,

    /// <summary>The runtime does not support the swapchain format.</summary>
    ErrorSwapchainFormatUnsupported = -26,

    /// <summary>The action is of another type than the call expects.</summary>
    ErrorActionTypeMismatch = -27,

    /// <summary>The session is not in the ready state.</summary>
    ErrorSessionNotReady = -28,

    /// <summary>The session is not in the stopping state.</summary>
    ErrorSessionNotStopping = -29,

    /// <summary>A time is zero, negative or otherwise not usable.</summary>
    ErrorTimeInvalid = -30,

    /// <summary>The runtime does not support the reference space type.</summary>
    ErrorReferenceSpaceUnsupported = -31,

    /// <summary>A file the runtime needs could not be opened.</summary>
    ErrorFileAccessError = -32,

    /// <summary>A file the runtime needs holds something it cannot read.</summary>
    ErrorFileContentsInvalid = -33,

    /// <summary>The runtime does not support the form factor.</summary>
    ErrorFormFactorUnsupported = -34,

    /// <summary>The form factor is supported but the device is not available, for example when no headset is connected.</summary>
    ErrorFormFactorUnavailable = -35,

    /// <summary>An API layer asked for is not present.</summary>
    ErrorApiLayerNotPresent = -36,

    /// <summary>The call came at a time when it is not allowed.</summary>
    ErrorCallOrderInvalid = -37,

    /// <summary>The graphics device is not the one the runtime needs.</summary>
    ErrorGraphicsDeviceInvalid = -38,

    /// <summary>A pose holds a quaternion that is not normalised.</summary>
    ErrorPoseInvalid = -39,

    /// <summary>An index is out of range.</summary>
    ErrorIndexOutOfRange = -40,

    /// <summary>The runtime does not support the view configuration type.</summary>
    ErrorViewConfigurationTypeUnsupported = -41,

    /// <summary>The runtime does not support the environment blend mode.</summary>
    ErrorEnvironmentBlendModeUnsupported = -42,

    /// <summary>A name is already used.</summary>
    ErrorNameDuplicated = -44,

    /// <summary>A name breaks the naming rules.</summary>
    ErrorNameInvalid = -45,

    /// <summary>The action set was not attached to the session.</summary>
    ErrorActionsetNotAttached = -46,

    /// <summary>Action sets were already attached to the session.</summary>
    ErrorActionsetsAlreadyAttached = -47,

    /// <summary>A localized name is already used.</summary>
    ErrorLocalizedNameDuplicated = -48,

    /// <summary>A localized name is empty or not valid.</summary>
    ErrorLocalizedNameInvalid = -49,

    /// <summary>The graphics requirements of the session's API were not asked for before creating the session.</summary>
    ErrorGraphicsRequirementsCallMissing = -50,

    /// <summary>No runtime could be found or loaded.</summary>
    ErrorRuntimeUnavailable = -51,

    /// <summary>An extension is enabled without the extensions it depends on.</summary>
    ErrorExtensionDependencyNotEnabled = -1000710001,

    /// <summary>The application lacks a permission the call needs.</summary>
    ErrorPermissionInsufficient = -1000710000,

    /// <summary>The display does not support the refresh rate.</summary>
    ErrorDisplayRefreshRateUnsupportedFB = -1000101000,
}
