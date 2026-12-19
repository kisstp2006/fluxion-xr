// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr;

/// <summary>The graphics API a session draws with.</summary>
public enum GraphicsApi
{
    D3D11,
    D3D12,
    Vulkan,
}

/// <summary>The device a session draws with, in the graphics API's own handles.</summary>
public readonly struct GraphicsBinding
{
    private GraphicsBinding(GraphicsApi api, nint device, nint queue, nint instance, nint physicalDevice, uint queueFamily, uint queueIndex)
    {
        Api = api;
        Device = device;
        Queue = queue;
        Instance = instance;
        PhysicalDevice = physicalDevice;
        QueueFamily = queueFamily;
        QueueIndex = queueIndex;
    }

    public GraphicsApi Api { get; }

    /// <summary>The <c>ID3D11Device</c>, the <c>ID3D12Device</c> or the <c>VkDevice</c>.</summary>
    public nint Device { get; }

    /// <summary>Direct3D 12: the <c>ID3D12CommandQueue</c> the session's work is submitted on. Zero otherwise.</summary>
    public nint Queue { get; }

    /// <summary>Vulkan: the <c>VkInstance</c>. Zero otherwise.</summary>
    public nint Instance { get; }

    /// <summary>Vulkan: the <c>VkPhysicalDevice</c>. Zero otherwise.</summary>
    public nint PhysicalDevice { get; }

    /// <summary>Vulkan: the family of the queue the session submits on. Zero otherwise.</summary>
    public uint QueueFamily { get; }

    /// <summary>Vulkan: the index of that queue in its family. Zero otherwise.</summary>
    public uint QueueIndex { get; }

    /// <summary>The name of the extension the session needs on its instance.</summary>
    public string Extension => Api switch
    {
        GraphicsApi.D3D11 => XrExtensions.D3D11,
        GraphicsApi.D3D12 => XrExtensions.D3D12,
        _ => XrExtensions.Vulkan2,
    };

    public static GraphicsBinding D3D11(nint device) => new(GraphicsApi.D3D11, device, 0, 0, 0, 0, 0);

    public static GraphicsBinding D3D12(nint device, nint queue) => new(GraphicsApi.D3D12, device, queue, 0, 0, 0, 0);

    public static GraphicsBinding Vulkan(nint instance, nint physicalDevice, nint device, uint queueFamily, uint queueIndex)
        => new(GraphicsApi.Vulkan, device, 0, instance, physicalDevice, queueFamily, queueIndex);
}
