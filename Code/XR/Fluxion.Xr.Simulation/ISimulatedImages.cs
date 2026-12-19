// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr.Simulation;

/// <summary>
/// Where a simulated swapchain's images come from. A program that draws into them gives its own, made on its own graphics device; one
/// that only needs handles uses <see cref="PlaceholderImages"/>.
/// </summary>
public interface ISimulatedImages
{
    /// <summary>Makes the images of a swapchain on the session's graphics device, and writes their handles into <paramref name="images"/>.</summary>
    void Create(GraphicsBinding binding, in SwapchainDesc desc, Span<nint> images);

    /// <summary>Lets go of images that <see cref="Create"/> made.</summary>
    void Destroy(GraphicsBinding binding, ReadOnlySpan<nint> images);
}
