// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr;

/// <summary>The names of the extensions the binding knows how to use.</summary>
public static class XrExtensions
{
    public const string D3D11 = "XR_KHR_D3D11_enable";
    public const string D3D12 = "XR_KHR_D3D12_enable";
    public const string Vulkan2 = "XR_KHR_vulkan_enable2";
    public const string Depth = "XR_KHR_composition_layer_depth";
    public const string RefreshRate = "XR_FB_display_refresh_rate";
    public const string VisibilityMask = "XR_KHR_visibility_mask";
    public const string TouchPlus = "XR_META_touch_controller_plus";
    public const string HandTracking = "XR_EXT_hand_tracking";
}
