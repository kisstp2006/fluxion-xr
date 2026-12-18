// SPDX-License-Identifier: BSD-3-Clause
using System.Numerics;
using Fluxion.Xr.Native;

namespace Fluxion.Xr.Simulation;

/// <summary>
/// A reference space of the simulated runtime. The room is one world: the local and the stage space are both the world itself, with its
/// floor at height zero, and the view space is the scripted head.
/// </summary>
internal sealed class SimulatedSpace(SimulatedSession session, ReferenceSpaceType type, Posef pose) : SimulatedObject(ObjectType.Space)
{
    internal SimulatedSession Session { get; } = session;

    internal ReferenceSpaceType Kind { get; } = type;

    /// <summary>Where the space's origin is in the runtime's own space of its kind.</summary>
    internal Posef Pose { get; } = pose;

    /// <summary>Where the space is in the world, given where the head is.</summary>
    internal Posef WorldPose(Posef head) => Kind == ReferenceSpaceType.View ? Poses.Compose(head, Pose) : Pose;
}

/// <summary>The arithmetic of poses: a pose is a rotation followed by a move.</summary>
internal static class Poses
{
    /// <summary>The pose that is <paramref name="inner"/> as seen from where <paramref name="outer"/> is: apply <paramref name="inner"/> first.</summary>
    internal static Posef Compose(Posef outer, Posef inner) => new()
    {
        Orientation = Quaternion.Normalize(outer.Orientation * inner.Orientation),
        Position = outer.Position + Vector3.Transform(inner.Position, outer.Orientation),
    };

    internal static Posef Invert(Posef pose)
    {
        var orientation = Quaternion.Conjugate(pose.Orientation);
        return new Posef { Orientation = orientation, Position = -Vector3.Transform(pose.Position, orientation) };
    }
}
