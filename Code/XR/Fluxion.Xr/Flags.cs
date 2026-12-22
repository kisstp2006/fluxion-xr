// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr;

/// <summary>Options of a swapchain's creation.</summary>
[Flags]
public enum SwapchainCreateFlags : ulong
{
    None = 0,
    ProtectedContent = 1,
    StaticImage = 2,
}

/// <summary>How the application uses a swapchain's images.</summary>
[Flags]
public enum SwapchainUsageFlags : ulong
{
    None = 0,
    ColorAttachment = 1,
    DepthStencilAttachment = 2,
    UnorderedAccess = 4,
    TransferSource = 8,
    TransferDestination = 0x10,
    Sampled = 0x20,
    MutableFormat = 0x40,
}

/// <summary>How the compositor treats a layer.</summary>
[Flags]
public enum CompositionLayerFlags : ulong
{
    None = 0,
    CorrectChromaticAberration = 1,
    BlendTextureSourceAlpha = 2,
    UnpremultipliedAlpha = 4,
}

/// <summary>Which parts of a located set of views can be trusted.</summary>
[Flags]
public enum ViewStateFlags : ulong
{
    None = 0,
    OrientationValid = 1,
    PositionValid = 2,
    OrientationTracked = 4,
    PositionTracked = 8,
}

/// <summary>Which parts of a space's located pose can be trusted.</summary>
[Flags]
public enum SpaceLocationFlags : ulong
{
    None = 0,
    OrientationValid = 1,
    PositionValid = 2,
    OrientationTracked = 4,
    PositionTracked = 8,
}

/// <summary>Which parts of a space's velocity can be trusted.</summary>
[Flags]
public enum SpaceVelocityFlags : ulong
{
    None = 0,
    LinearValid = 1,
    AngularValid = 2,
}

/// <summary>Options of an instance's creation; the core defines none.</summary>
[Flags]
public enum InstanceCreateFlags : ulong
{
    None = 0,
}

/// <summary>Options of a session's creation; the core defines none.</summary>
[Flags]
public enum SessionCreateFlags : ulong
{
    None = 0,
}
