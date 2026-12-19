// SPDX-License-Identifier: MIT OR Apache-2.0
using Fluxion.Xr.Native;

namespace Fluxion.Xr.Simulation;

/// <summary>
/// A swapchain of the simulated runtime. Its images are taken in turn: acquiring hands out the next one, waiting and releasing work
/// on the oldest one taken, and a swapchain can have all its images taken at once.
/// </summary>
internal sealed class SimulatedSwapchain(SimulatedSession session, SwapchainDesc desc, nint[] images) : SimulatedObject(ObjectType.Swapchain)
{
    private int next;

    internal SimulatedSession Session { get; } = session;

    internal SwapchainDesc Desc { get; } = desc;

    internal nint[] Images { get; } = images;

    /// <summary>How many images are taken and not yet released.</summary>
    internal int Acquired { get; private set; }

    /// <summary>Whether the oldest image taken has been waited for.</summary>
    internal bool OldestWaited { get; private set; }

    /// <summary>Whether the last image taken was released, since the last frame ended: a layer showing the swapchain needs it.</summary>
    internal bool ReleasedThisFrame { get; set; }

    /// <summary>The index of the image released last.</summary>
    internal uint LastReleased { get; private set; }

    internal XrResult Acquire(out uint index)
    {
        index = 0;
        if (Acquired == Images.Length)
            return XrResult.ErrorCallOrderInvalid;
        index = (uint)next;
        ReleasedThisFrame = false;
        next = (next + 1) % Images.Length;
        Acquired++;
        return XrResult.Success;
    }

    internal XrResult Wait()
    {
        if (Acquired == 0 || OldestWaited)
            return XrResult.ErrorCallOrderInvalid;
        OldestWaited = true;
        return XrResult.Success;
    }

    internal XrResult Release()
    {
        if (Acquired == 0 || !OldestWaited)
            return XrResult.ErrorCallOrderInvalid;
        LastReleased = (uint)((next - Acquired + Images.Length) % Images.Length);
        Acquired--;
        OldestWaited = false;
        ReleasedThisFrame = true;
        return XrResult.Success;
    }
}
