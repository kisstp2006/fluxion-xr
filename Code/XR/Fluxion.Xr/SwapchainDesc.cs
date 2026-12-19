// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr;

/// <summary>What a swapchain is made of. A face count, array size, mip count or sample count of 0 means 1.</summary>
public struct SwapchainDesc
{
    public SwapchainUsageFlags Usage;

    /// <summary>The graphics API's own number of the pixel format, one of <see cref="XrSession.SwapchainFormats"/>.</summary>
    public long Format;

    public uint SampleCount, Width, Height, FaceCount, ArraySize, MipCount;
}
