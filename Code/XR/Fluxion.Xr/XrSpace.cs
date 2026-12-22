// SPDX-License-Identifier: MIT OR Apache-2.0
using Fluxion.Xr.Native;
using Native = Fluxion.Xr.Native;

namespace Fluxion.Xr;

/// <summary>A coordinate system the runtime keeps: a pose in it is a place in the room, or on the head.</summary>
public sealed unsafe class XrSpace : IDisposable
{
    private bool disposed;

    internal bool IsDisposed => disposed;

    internal XrSpace(XrSession session, ulong handle, ReferenceSpaceType? type)
    {
        Session = session;
        Handle = handle;
        Type = type;
    }

    public XrSession Session { get; }

    /// <summary>The kind of reference space this is, or null for a space of another kind.</summary>
    public ReferenceSpaceType? Type { get; }

    internal ulong Handle { get; }

    /// <summary>The handle, for a call that takes it; throws <see cref="ObjectDisposedException"/> once the space is disposed.</summary>
    internal ulong LiveHandle
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return Handle;
        }
    }

    /// <summary>Where this space is in <paramref name="baseSpace"/> at <paramref name="time"/>, which is a predicted display time.</summary>
    public XrResult Locate(XrSpace baseSpace, long time, out SpaceLocation location)
    {
        ArgumentNullException.ThrowIfNull(baseSpace);
        var functions = Session.Functions;
        var baseHandle = baseSpace.LiveHandle;
        var native = new Native.SpaceLocation { Type = StructureType.SpaceLocation };
        var result = Session.Track(functions.LocateSpace(LiveHandle, baseHandle, time, &native));
        location = result >= 0 ? new SpaceLocation { Flags = native.LocationFlags, Pose = native.Pose } : default;
        return result;
    }

    /// <summary>Where this space is in <paramref name="baseSpace"/> at <paramref name="time"/>, and how fast it moves and turns there.</summary>
    public XrResult Locate(XrSpace baseSpace, long time, out SpaceLocation location, out SpaceVelocity velocity)
    {
        ArgumentNullException.ThrowIfNull(baseSpace);
        var functions = Session.Functions;
        var baseHandle = baseSpace.LiveHandle;
        var nativeVelocity = new Native.SpaceVelocity { Type = StructureType.SpaceVelocity };
        var native = new Native.SpaceLocation { Type = StructureType.SpaceLocation, Next = &nativeVelocity };
        var result = Session.Track(functions.LocateSpace(LiveHandle, baseHandle, time, &native));
        location = result >= 0 ? new SpaceLocation { Flags = native.LocationFlags, Pose = native.Pose } : default;
        velocity = result >= 0
            ? new SpaceVelocity { Flags = nativeVelocity.VelocityFlags, Linear = nativeVelocity.LinearVelocity, Angular = nativeVelocity.AngularVelocity }
            : default;
        return result;
    }

    /// <summary>Destroys the space. Whatever the runtime answers, it is gone afterwards; disposing again does nothing.</summary>
    public void Dispose()
    {
        if (disposed)
            return;
        var functions = Session.Functions;
        disposed = true;
        functions.DestroySpace(Handle);
        Session.Release(this);
    }
}
