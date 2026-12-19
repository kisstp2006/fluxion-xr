// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Runtime.InteropServices;

namespace Fluxion.Xr.Native;

// The structures that tie a session to a graphics API. Device, texture and queue pointers are the API's own objects.

/// <summary>A graphics adapter's locally unique id, as Windows names it.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Luid
{
    public uint LowPart;
    public int HighPart;
}

/// <summary>Ties a session to a Direct3D 11 device (XR_KHR_D3D11_enable).</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct GraphicsBindingD3D11KHR
{
    public StructureType Type;
    public void* Next;
    public void* Device;
}

/// <summary>One image of a swapchain on Direct3D 11.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SwapchainImageD3D11KHR
{
    public StructureType Type;
    public void* Next;
    public void* Texture;
}

/// <summary>The adapter and the lowest feature level a Direct3D 11 device must have.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct GraphicsRequirementsD3D11KHR
{
    public StructureType Type;
    public void* Next;
    public Luid AdapterLuid;
    public int MinFeatureLevel;
}

/// <summary>Ties a session to a Direct3D 12 device and the queue it submits on (XR_KHR_D3D12_enable).</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct GraphicsBindingD3D12KHR
{
    public StructureType Type;
    public void* Next;
    public void* Device;
    public void* Queue;
}

/// <summary>One image of a swapchain on Direct3D 12.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SwapchainImageD3D12KHR
{
    public StructureType Type;
    public void* Next;
    public void* Texture;
}

/// <summary>The adapter and the lowest feature level a Direct3D 12 device must have.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct GraphicsRequirementsD3D12KHR
{
    public StructureType Type;
    public void* Next;
    public Luid AdapterLuid;
    public int MinFeatureLevel;
}

/// <summary>Ties a session to a Vulkan device and queue (XR_KHR_vulkan_enable2). The handles are Vulkan's own.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct GraphicsBindingVulkan2KHR
{
    public StructureType Type;
    public void* Next;
    public nint Instance;
    public nint PhysicalDevice;
    public nint Device;
    public uint QueueFamilyIndex;
    public uint QueueIndex;
}

/// <summary>One image of a swapchain on Vulkan.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct SwapchainImageVulkan2KHR
{
    public StructureType Type;
    public void* Next;
    public ulong Image;
}

/// <summary>The range of Vulkan API versions the runtime works with.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct GraphicsRequirementsVulkan2KHR
{
    public StructureType Type;
    public void* Next;
    public ulong MinApiVersionSupported;
    public ulong MaxApiVersionSupported;
}

/// <summary>What <c>xrCreateVulkanInstanceKHR</c> needs: the application's Vulkan instance creation, which the runtime amends.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct VulkanInstanceCreateInfoKHR
{
    public StructureType Type;
    public void* Next;
    public ulong SystemId;
    public ulong CreateFlags;
    public nint PfnGetInstanceProcAddr;
    public void* VulkanCreateInfo;
    public void* VulkanAllocator;
}

/// <summary>What <c>xrCreateVulkanDeviceKHR</c> needs: the application's Vulkan device creation, which the runtime amends.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct VulkanDeviceCreateInfoKHR
{
    public StructureType Type;
    public void* Next;
    public ulong SystemId;
    public ulong CreateFlags;
    public nint PfnGetInstanceProcAddr;
    public nint VulkanPhysicalDevice;
    public void* VulkanCreateInfo;
    public void* VulkanAllocator;
}

/// <summary>What <c>xrGetVulkanGraphicsDevice2KHR</c> needs: the system and the Vulkan instance to find the physical device in.</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct VulkanGraphicsDeviceGetInfoKHR
{
    public StructureType Type;
    public void* Next;
    public ulong SystemId;
    public nint VulkanInstance;
}
