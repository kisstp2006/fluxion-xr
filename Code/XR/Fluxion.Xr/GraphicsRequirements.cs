// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr;

/// <summary>
/// What the runtime needs of the graphics device. Direct3D fills the adapter and the feature level and leaves the versions zero;
/// Vulkan fills the versions and leaves the others zero.
/// </summary>
/// <param name="AdapterLuid">The adapter's locally unique id, the high part in the upper 32 bits.</param>
/// <param name="MinFeatureLevel">The lowest Direct3D feature level, as <c>D3D_FEATURE_LEVEL</c> numbers it.</param>
/// <param name="MinApiVersion">The lowest Vulkan API version the runtime works with.</param>
/// <param name="MaxApiVersion">The highest Vulkan API version the runtime was tested with.</param>
public readonly record struct GraphicsRequirements(ulong AdapterLuid, uint MinFeatureLevel, ulong MinApiVersion, ulong MaxApiVersion);
