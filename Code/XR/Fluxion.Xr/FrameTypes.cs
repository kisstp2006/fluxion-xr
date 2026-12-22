// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;

namespace Fluxion.Xr;

/// <summary>When the next frame will be shown, how long a frame lasts, and whether the program should render it.</summary>
public readonly struct FrameState
{
    /// <summary>The moment the frame will be shown, in nanoseconds on the runtime's clock.</summary>
    public long PredictedDisplayTime { get; init; }

    /// <summary>How long a frame lasts, in nanoseconds.</summary>
    public long PredictedDisplayPeriod { get; init; }

    /// <summary>
    /// False while the headset shows nothing of the program, when the program may skip drawing and submit no layers. The frame still goes
    /// round: <see cref="XrSession.BeginFrame"/> and <see cref="XrSession.EndFrame"/> are required all the same, the end with no layers.
    /// </summary>
    public bool ShouldRender { get; init; }
}

/// <summary>One eye's pose and field of view, in the space the views were located in.</summary>
public struct View
{
    public Posef Pose;
    public Fovf Fov;
}

/// <summary>Where a space is in another one, and which parts of that can be trusted.</summary>
public struct SpaceLocation
{
    public SpaceLocationFlags Flags;
    public Posef Pose;
}

/// <summary>How fast a space moves in another one, in metres a second, and turns, in radians a second about each axis of that other
/// space; and which of the two can be trusted.</summary>
public struct SpaceVelocity
{
    public SpaceVelocityFlags Flags;
    public Vector3 Linear;
    public Vector3 Angular;
}

/// <summary>A part of a swapchain's image: the swapchain, the rectangle and the array layer. A null swapchain means no image.</summary>
public struct SwapchainSubImage
{
    public XrSwapchain? Swapchain;
    public Rect2Di Rect;
    public uint ArrayIndex;
}

/// <summary>One eye's part of a projection layer: the pose and field of view it was drawn with, and its colour and depth images.</summary>
public struct ProjectionView
{
    public Posef Pose;
    public Fovf Fov;
    public SwapchainSubImage Color;

    /// <summary>The depth image; its swapchain is null for none. Needs the instance to have enabled <see cref="XrExtensions.Depth"/>.</summary>
    public SwapchainSubImage Depth;

    /// <summary>The range the depth image's values cover.</summary>
    public float MinDepth, MaxDepth;

    /// <summary>The distances of the near and far planes the depth was drawn with, in metres.</summary>
    public float NearZ, FarZ;
}
