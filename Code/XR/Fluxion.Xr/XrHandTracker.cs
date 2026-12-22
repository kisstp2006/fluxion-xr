// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Runtime.InteropServices;
using Fluxion.Xr.Native;

namespace Fluxion.Xr;

/// <summary>The joints of a tracked hand, in the order the runtime gives them: the palm and the wrist, then each finger from the hand
/// outwards.</summary>
public enum HandJoint
{
    Palm, Wrist,
    ThumbMetacarpal, ThumbProximal, ThumbDistal, ThumbTip,
    IndexMetacarpal, IndexProximal, IndexIntermediate, IndexDistal, IndexTip,
    MiddleMetacarpal, MiddleProximal, MiddleIntermediate, MiddleDistal, MiddleTip,
    RingMetacarpal, RingProximal, RingIntermediate, RingDistal, RingTip,
    LittleMetacarpal, LittleProximal, LittleIntermediate, LittleDistal, LittleTip,
}

/// <summary>Where a joint is: its pose, with -z along the finger and y out of the back of the hand, how thick the hand is there, and
/// which parts can be trusted.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct HandJointPlace
{
    public SpaceLocationFlags Flags;
    public Posef Pose;
    /// <summary>From the joint to the skin, in metres.</summary>
    public float Radius;
}

/// <summary>Follows the joints of one bare hand, where the runtime offers <see cref="XrExtensions.HandTracking"/>. Made by
/// <see cref="XrSession.TryCreateHandTracker"/>.</summary>
public sealed unsafe class XrHandTracker : IDisposable
{
    /// <summary>How many joints a hand has.</summary>
    public const int JointCount = (int)HandJoint.LittleTip + 1;

    private readonly XrSession session;
    private readonly ulong handle;
    private bool disposed;

    internal XrHandTracker(XrSession session, ulong handle)
    {
        this.session = session;
        this.handle = handle;
    }

    /// <summary>
    /// Finds the joints in <paramref name="baseSpace"/> at <paramref name="time"/>, a predicted display time, and writes them into
    /// <paramref name="joints"/>, indexed by <see cref="HandJoint"/>, which holds <see cref="JointCount"/>. <paramref name="active"/> is
    /// false, and the joints mean nothing, while the hand is not seen. It allocates nothing and does not throw for the runtime's answers.
    /// </summary>
    public XrResult Locate(XrSpace baseSpace, long time, Span<HandJointPlace> joints, out bool active)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(baseSpace);
        ArgumentOutOfRangeException.ThrowIfNotEqual(joints.Length, JointCount, nameof(joints));
        var functions = session.Functions;
        var info = new HandJointsLocateInfoEXT { Type = StructureType.HandJointsLocateInfoEXT, BaseSpace = baseSpace.LiveHandle, Time = time };
        XrResult result;
        fixed (HandJointPlace* places = joints)
        {
            var locations = new HandJointLocationsEXT { Type = StructureType.HandJointLocationsEXT, JointCount = JointCount, JointLocations = places };
            result = session.Track(functions.LocateHandJointsEXT(handle, &info, &locations));
            active = result >= 0 && locations.IsActive != 0;
        }
        return result;
    }

    /// <summary>Destroys the tracker. Whatever the runtime answers, it is gone afterwards; disposing again does nothing.</summary>
    public void Dispose()
    {
        if (disposed)
            return;
        var functions = session.Functions;
        disposed = true;
        functions.DestroyHandTrackerEXT(handle);
        session.Release(this);
    }
}
