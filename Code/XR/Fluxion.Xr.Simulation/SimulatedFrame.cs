// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;

namespace Fluxion.Xr.Simulation;

/// <summary>The kind of a layer the runtime was given.</summary>
public enum SimulatedLayerKind
{
    Projection = 1,
    Quad = 2,
}

/// <summary>One eye of a projection layer as the runtime recorded it.</summary>
public struct SimulatedView
{
    public Posef Pose;
    public Fovf Fov;

    /// <summary>The place in the swapchain's images of the image that was released last, which is the one shown.</summary>
    public uint ColorImageIndex;

    public Rect2Di ColorRect;
    public uint ColorArrayIndex;

    public bool DepthPresent;
    public uint DepthImageIndex;
    public float MinDepth, MaxDepth, NearZ, FarZ;
}

/// <summary>One layer of the last frame.</summary>
public sealed class SimulatedLayer
{
    private readonly SimulatedView[] views = new SimulatedView[SimulatedFrame.MaxViews];

    internal SimulatedLayer()
    {
    }

    public SimulatedLayerKind Kind { get; internal set; }

    /// <summary>The kind of reference space the layer is placed in.</summary>
    public ReferenceSpaceType Space { get; internal set; }

    public CompositionLayerFlags Flags { get; internal set; }

    /// <summary>The views of a projection layer.</summary>
    public ReadOnlySpan<SimulatedView> Views => views.AsSpan(0, ViewCount);

    public int ViewCount { get; internal set; }

    /// <summary>A quad's eyes, pose and size, and the image and rectangle it shows.</summary>
    public EyeVisibility Eyes { get; internal set; }

    public Posef QuadPose { get; internal set; }
    public Vector2 QuadSize { get; internal set; }
    public uint QuadImageIndex { get; internal set; }
    public Rect2Di QuadRect { get; internal set; }

    internal SimulatedView[] ViewStorage => views;
}

/// <summary>
/// What the last <c>xrEndFrame</c> showed: its display time, blend mode and layers. It is one object whose contents the next frame
/// overwrites, and all of it is allocated once, so recording a frame allocates nothing.
/// </summary>
public sealed class SimulatedFrame
{
    /// <summary>The most layers a frame can have, which the runtime reports as the system's limit.</summary>
    public const int MaxLayers = 16;

    internal const int MaxViews = 4;

    private readonly SimulatedLayer[] layers = new SimulatedLayer[MaxLayers];

    internal SimulatedFrame()
    {
        for (var index = 0; index < layers.Length; index++)
            layers[index] = new SimulatedLayer();
    }

    /// <summary>How many frames were ended so far.</summary>
    public int Number { get; internal set; }

    public long DisplayTime { get; internal set; }

    public EnvironmentBlendMode BlendMode { get; internal set; }

    public int LayerCount { get; internal set; }

    public ReadOnlySpan<SimulatedLayer> Layers => layers.AsSpan(0, LayerCount);

    internal SimulatedLayer Layer(int index) => layers[index];
}
