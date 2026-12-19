// SPDX-License-Identifier: MIT OR Apache-2.0
using Fluxion.Xr.Native;

namespace Fluxion.Xr;

/// <summary>
/// The images the runtime shows. A frame takes an image with <see cref="Acquire"/>, waits until the compositor has let go of it, draws
/// into it, and gives it back with <see cref="Release"/>. The calls answer an <see cref="XrResult"/> and never throw for the runtime's
/// answers, a lost session's included.
/// </summary>
public sealed unsafe class XrSwapchain : IDisposable
{
    /// <summary>A wait that lasts as long as it takes.</summary>
    public const long Infinite = XrConstants.InfiniteDuration;

    private readonly nint[] images;
    private bool disposed;

    internal bool IsDisposed => disposed;

    internal XrSwapchain(XrSession session, ulong handle, SwapchainDesc desc, nint[] images)
    {
        Session = session;
        Handle = handle;
        Desc = desc;
        this.images = images;
    }

    public XrSession Session { get; }

    /// <summary>What the swapchain was made from, a size or count that was left 0 given as 1.</summary>
    public SwapchainDesc Desc { get; }

    /// <summary>The images in the graphics API's own handles: <c>ID3D11Texture2D*</c>, <c>ID3D12Resource*</c> or <c>VkImage</c>.</summary>
    public ReadOnlySpan<nint> Images => images;

    internal ulong Handle { get; }

    /// <summary>The handle, for a call that takes it; throws <see cref="ObjectDisposedException"/> once the swapchain is disposed.</summary>
    internal ulong LiveHandle
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return Handle;
        }
    }

    /// <summary>Takes the next image; <paramref name="index"/> is its place in <see cref="Images"/>.</summary>
    public XrResult Acquire(out uint index)
    {
        var functions = Session.Functions;
        ObjectDisposedException.ThrowIf(disposed, this);
        var info = new SwapchainImageAcquireInfo { Type = StructureType.SwapchainImageAcquireInfo };
        uint acquired;
        var result = Session.Track(functions.AcquireSwapchainImage(Handle, &info, &acquired));
        index = result >= 0 ? acquired : 0;
        return result;
    }

    /// <summary>
    /// Waits until the oldest acquired image can be drawn into, for <paramref name="timeout"/> nanoseconds at most. Running out of time is
    /// not a failure but a success code, <see cref="XrResult.TimeoutExpired"/>: the image is not ready, and a caller that needs it compares
    /// the answer with <see cref="XrResult.Success"/>, not with zero or above.
    /// </summary>
    public XrResult Wait(long timeout = Infinite)
    {
        var functions = Session.Functions;
        ObjectDisposedException.ThrowIf(disposed, this);
        var info = new SwapchainImageWaitInfo { Type = StructureType.SwapchainImageWaitInfo, Timeout = timeout };
        return Session.Track(functions.WaitSwapchainImage(Handle, &info));
    }

    /// <summary>Gives the oldest acquired image back to the compositor.</summary>
    public XrResult Release()
    {
        var functions = Session.Functions;
        ObjectDisposedException.ThrowIf(disposed, this);
        var info = new SwapchainImageReleaseInfo { Type = StructureType.SwapchainImageReleaseInfo };
        return Session.Track(functions.ReleaseSwapchainImage(Handle, &info));
    }

    /// <summary>Destroys the swapchain. Whatever the runtime answers, it is gone afterwards; disposing again does nothing.</summary>
    public void Dispose()
    {
        if (disposed)
            return;
        var functions = Session.Functions;
        disposed = true;
        functions.DestroySwapchain(Handle);
        Session.Release(this);
    }
}
