// SPDX-License-Identifier: MIT OR Apache-2.0
using Fluxion.Rhi;
using Fluxion.Xr.Simulation;

namespace Fluxion.Xr.Check;

/// <summary>
/// The images of a simulated swapchain, made as Fluxion RHI textures on the device the session was made on, so that the check draws into
/// real Direct3D 12 resources when no headset is there. The simulated runtime hands out each texture's own image, as a real runtime does.
/// </summary>
public sealed class RhiImages(Device device) : ISimulatedImages
{
    /// <summary>The formats a swapchain can have here, which the runtime names by the API's own numbers.</summary>
    private static readonly Format[] Candidates = [Format.Rgba8UnormSrgb, Format.Bgra8UnormSrgb, Format.Rgba8Unorm, Format.Bgra8Unorm];

    private readonly Dictionary<nint, Texture> textures = [];

    public void Create(GraphicsBinding binding, in SwapchainDesc desc, Span<nint> images)
    {
        var format = FormatNamed(desc.Format);
        for (var index = 0; index < images.Length; index++)
        {
            var texture = device.CreateTexture(new TextureDesc
            {
                Dimension = Dimension.D2,
                Width = desc.Width,
                Height = desc.Height,
                Format = format,
                Usage = Usage.RenderTarget,
            }, label: "simulated swapchain image");
            var image = device.NativeOf(texture);
            textures[image] = texture;
            images[index] = image;
        }
    }

    public void Destroy(GraphicsBinding binding, ReadOnlySpan<nint> images)
    {
        foreach (var image in images)
            if (textures.Remove(image, out var texture))
                device.Destroy(texture);
    }

    private Format FormatNamed(long nativeFormat)
    {
        foreach (var candidate in Candidates)
            if (device.NativeFormat(candidate) == nativeFormat)
                return candidate;
        throw new NotSupportedException($"The simulated swapchain format {nativeFormat} is not one the check draws into.");
    }
}
