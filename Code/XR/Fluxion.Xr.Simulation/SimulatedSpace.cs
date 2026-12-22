// SPDX-License-Identifier: MIT OR Apache-2.0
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

    /// <summary>The pose action the space follows, or null for a reference space.</summary>
    internal SimulatedAction? Action { get; init; }

    /// <summary>For an action space: which of the action's subaction slots it follows, 0 for any.</summary>
    internal int Slot { get; init; }

    /// <summary>Where the space is in the world, given where the head is; where a space that is not tracked is gives its own pose.</summary>
    internal Posef WorldPose(Posef head) => TryWorldPose(head, out var world) ? world : Pose;

    /// <summary>
    /// Where the space is in the world, given where the head is. An action space follows the grip or aim pose of the hand its action
    /// is bound to, and is not tracked, answering false, while nothing is bound.
    /// </summary>
    internal bool TryWorldPose(Posef head, out Posef world)
    {
        world = Pose;
        if (Action == null)
        {
            world = Kind == ReferenceSpaceType.View ? Poses.Compose(head, Pose) : Pose;
            return true;
        }
        var runtime = SimulatedRuntime.Current!;
        if (FollowedBinding is not { } binding || !runtime.ControllerHeld(binding.Hand))
            return false;
        world = Poses.Compose(binding.Pose == HandPose.Grip ? runtime.Grip(binding.Hand) : runtime.Aim(binding.Hand), Pose);
        return true;
    }

    /// <summary>How fast the space moves and turns in the world: as the hand it follows does, and still for a reference space.</summary>
    internal (Vector3 Linear, Vector3 Angular) WorldVelocity => FollowedBinding is { } binding ? SimulatedRuntime.Current!.Velocity(binding.Hand) : default;

    // The binding that says which hand an action space follows, or null for none.
    private SimulatedBinding? FollowedBinding
    {
        get
        {
            if (Action != null)
                foreach (var binding in Action.Bindings)
                    if (binding.Pose != HandPose.None && binding.Hand >= 0 && binding.InSlot(Slot))
                        return binding;
            return null;
        }
    }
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
