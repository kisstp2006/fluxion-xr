// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;
using System.Runtime.InteropServices;
using Fluxion.Xr.Native;
using Native = Fluxion.Xr.Native;

namespace Fluxion.Xr;

/// <summary>
/// The layers a frame shows, kept in the session's own native memory and reused every frame: <see cref="Clear"/> at the start of a
/// frame, one <c>Add</c> call for each layer, then <see cref="XrSession.EndFrame"/>. The memory is allocated once, for as many layers
/// as the system allows, and freed when the session is disposed; adding a layer copies what it needs into it and keeps no reference.
/// </summary>
/// <remarks>
/// A layer shows the swapchain's image as it was when the frame ended, which is the one released last. The simulated runtime is stricter
/// than the specification, which lets a layer show the most recently released image of a swapchain: it refuses, with
/// <see cref="XrResult.ErrorLayerInvalid"/>, a layer whose swapchain released no image since the previous frame ended. Release an image of
/// every swapchain a layer names in each frame, as a program written for a headset usually does.
/// </remarks>
public sealed unsafe class XrFrameLayers
{
    /// <summary>The most views one projection layer can have.</summary>
    internal const int MaxViewsPerProjection = 4;

    /// <summary>The colour and the depth image of a view.</summary>
    private const int ImagesPerView = 2;

    private readonly int capacity;
    private readonly bool depthEnabled;
    private readonly XrSpace?[] spaces;
    private readonly XrSwapchain?[] swapchains;
    private void* memory;
    private readonly CompositionLayerBaseHeader** pointers;
    private readonly CompositionLayerProjection* projections;
    private readonly CompositionLayerQuad* quads;
    private readonly CompositionLayerProjectionView* projectionViews;
    private readonly CompositionLayerDepthInfoKHR* depthInfos;

    internal XrFrameLayers(int capacity, bool depthEnabled)
    {
        this.capacity = capacity;
        this.depthEnabled = depthEnabled;
        spaces = new XrSpace?[capacity];
        swapchains = new XrSwapchain?[capacity * MaxViewsPerProjection * ImagesPerView];

        var viewCount = capacity * MaxViewsPerProjection;
        var size = capacity * (sizeof(CompositionLayerBaseHeader*) + sizeof(CompositionLayerProjection) + sizeof(CompositionLayerQuad))
                   + viewCount * (sizeof(CompositionLayerProjectionView) + sizeof(CompositionLayerDepthInfoKHR));
        memory = NativeMemory.AllocZeroed((nuint)Math.Max(size, 1));

        // Every structure's size is a multiple of eight, as the block's start is aligned to, so one after the other they are aligned too.
        var cursor = (byte*)memory;
        pointers = (CompositionLayerBaseHeader**)Take(ref cursor, capacity * sizeof(CompositionLayerBaseHeader*));
        projections = (CompositionLayerProjection*)Take(ref cursor, capacity * sizeof(CompositionLayerProjection));
        quads = (CompositionLayerQuad*)Take(ref cursor, capacity * sizeof(CompositionLayerQuad));
        projectionViews = (CompositionLayerProjectionView*)Take(ref cursor, viewCount * sizeof(CompositionLayerProjectionView));
        depthInfos = (CompositionLayerDepthInfoKHR*)Take(ref cursor, viewCount * sizeof(CompositionLayerDepthInfoKHR));
    }

    /// <summary>How many layers are in the frame.</summary>
    public int Count { get; private set; }

    internal CompositionLayerBaseHeader** Pointers => pointers;

    /// <summary>Takes every layer out, for the next frame.</summary>
    public void Clear()
    {
        Count = 0;
        Array.Clear(spaces);
        Array.Clear(swapchains);
    }

    /// <summary>Whether a layer names a space or a swapchain that was disposed since the layer was added.</summary>
    internal bool NamesADisposedObject()
    {
        for (var layer = 0; layer < Count; layer++)
        {
            if (spaces[layer]!.IsDisposed)
                return true;
            for (var slot = layer * MaxViewsPerProjection * ImagesPerView; slot < (layer + 1) * MaxViewsPerProjection * ImagesPerView; slot++)
                if (swapchains[slot]?.IsDisposed == true)
                    return true;
        }
        return false;
    }

    /// <summary>
    /// Adds a layer that shows the world from the eyes: one entry of <paramref name="views"/> for each view. Throws
    /// <see cref="InvalidOperationException"/> when a view has depth and the instance did not enable <see cref="XrExtensions.Depth"/>, or
    /// when the system's most layers are in the frame already.
    /// </summary>
    public void AddProjection(XrSpace space, ReadOnlySpan<ProjectionView> views, CompositionLayerFlags flags = CompositionLayerFlags.None)
    {
        ObjectDisposedException.ThrowIf(memory == null, this);
        ArgumentNullException.ThrowIfNull(space);
        if (views.Length is 0 or > MaxViewsPerProjection)
            throw new ArgumentOutOfRangeException(nameof(views), views.Length, $"A projection layer has from 1 to {MaxViewsPerProjection} views.");
        ThrowIfFull();
        foreach (ref readonly var view in views)
        {
            if (view.Color.Swapchain == null)
                throw new ArgumentException("Every view needs its colour swapchain.", nameof(views));
            if (view.Depth.Swapchain != null && !depthEnabled)
                throw new InvalidOperationException($"A view with depth needs the instance to have {XrExtensions.Depth}: ask for it in InstanceOptions.Extensions.");
        }

        // The handles are read, which throws for an object that was disposed, before anything is written: a refused layer leaves nothing behind.
        var spaceHandle = space.LiveHandle;
        Span<Native.SwapchainSubImage> colors = stackalloc Native.SwapchainSubImage[MaxViewsPerProjection];
        Span<Native.SwapchainSubImage> depths = stackalloc Native.SwapchainSubImage[MaxViewsPerProjection];
        for (var index = 0; index < views.Length; index++)
        {
            colors[index] = ToNative(views[index].Color);
            if (views[index].Depth.Swapchain != null)
                depths[index] = ToNative(views[index].Depth);
        }

        var first = Count * MaxViewsPerProjection;
        for (var index = 0; index < views.Length; index++)
        {
            swapchains[(first + index) * ImagesPerView] = views[index].Color.Swapchain;
            swapchains[(first + index) * ImagesPerView + 1] = views[index].Depth.Swapchain;
        }
        for (var index = 0; index < views.Length; index++)
        {
            ref readonly var view = ref views[index];
            var native = projectionViews + first + index;
            *native = new CompositionLayerProjectionView
            {
                Type = StructureType.CompositionLayerProjectionView,
                Pose = view.Pose,
                Fov = view.Fov,
                SubImage = colors[index],
            };
            if (view.Depth.Swapchain == null)
                continue;
            var depth = depthInfos + first + index;
            *depth = new CompositionLayerDepthInfoKHR
            {
                Type = StructureType.CompositionLayerDepthInfoKHR,
                SubImage = depths[index],
                MinDepth = view.MinDepth,
                MaxDepth = view.MaxDepth,
                NearZ = view.NearZ,
                FarZ = view.FarZ,
            };
            native->Next = depth;
        }

        var layer = projections + Count;
        *layer = new CompositionLayerProjection
        {
            Type = StructureType.CompositionLayerProjection,
            LayerFlags = flags,
            Space = spaceHandle,
            ViewCount = (uint)views.Length,
            Views = projectionViews + first,
        };
        spaces[Count] = space;
        pointers[Count++] = (CompositionLayerBaseHeader*)layer;
    }

    /// <summary>Adds a flat rectangle of <paramref name="size"/> metres, at <paramref name="pose"/> in <paramref name="space"/>, showing <paramref name="image"/>.</summary>
    public void AddQuad(XrSpace space, in SwapchainSubImage image, Posef pose, Vector2 size, EyeVisibility eyes = EyeVisibility.Both,
                        CompositionLayerFlags flags = CompositionLayerFlags.None)
    {
        ObjectDisposedException.ThrowIf(memory == null, this);
        ArgumentNullException.ThrowIfNull(space);
        if (image.Swapchain == null)
            throw new ArgumentException("The quad needs its swapchain.", nameof(image));
        ThrowIfFull();

        var layer = quads + Count;
        *layer = new CompositionLayerQuad
        {
            Type = StructureType.CompositionLayerQuad,
            LayerFlags = flags,
            Space = space.LiveHandle,
            EyeVisibility = eyes,
            SubImage = ToNative(image),
            Pose = pose,
            Size = new Extent2Df { Width = size.X, Height = size.Y },
        };
        spaces[Count] = space;
        swapchains[Count * MaxViewsPerProjection * ImagesPerView] = image.Swapchain;
        pointers[Count++] = (CompositionLayerBaseHeader*)layer;
    }

    /// <summary>Gives the memory back. The session does it when it is disposed, and nothing may be added afterwards.</summary>
    internal void Free()
    {
        NativeMemory.Free(memory);
        memory = null;
        Count = 0;
    }

    private void ThrowIfFull()
    {
        if (Count == capacity)
            throw new InvalidOperationException($"The system shows {capacity} layers at most, and the frame has that many already.");
    }

    private static Native.SwapchainSubImage ToNative(in SwapchainSubImage image)
        => new() { Swapchain = image.Swapchain!.LiveHandle, ImageRect = image.Rect, ImageArrayIndex = image.ArrayIndex };

    private static byte* Take(ref byte* cursor, int size)
    {
        var start = cursor;
        cursor += size;
        return start;
    }
}
