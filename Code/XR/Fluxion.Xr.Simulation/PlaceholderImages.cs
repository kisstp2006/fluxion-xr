// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr.Simulation;

/// <summary>Images that are only handles: every one distinct and not zero, with nothing behind it, so no graphics device is needed.</summary>
public sealed class PlaceholderImages : ISimulatedImages
{
    private const long FirstHandle = 0x1000;
    private const long HandleStep = 0x10;

    private long next = FirstHandle;

    public void Create(GraphicsBinding binding, in SwapchainDesc desc, Span<nint> images)
    {
        for (var index = 0; index < images.Length; index++)
            images[index] = (nint)Interlocked.Add(ref next, HandleStep);
    }

    public void Destroy(GraphicsBinding binding, ReadOnlySpan<nint> images)
    {
    }
}
