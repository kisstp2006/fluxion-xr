// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Runtime.InteropServices;
using Fluxion.Xr.Native;

namespace Fluxion.Xr.Simulation;

/// <summary>A tracker of one bare hand.</summary>
internal sealed class SimulatedHandTracker(SimulatedSession session, int hand) : SimulatedObject(ObjectType.HandTrackerEXT)
{
    internal SimulatedSession Session { get; } = session;

    /// <summary>0 the left, 1 the right.</summary>
    internal int Hand { get; } = hand;
}

/// <summary>The functions of <c>XR_EXT_hand_tracking</c>.</summary>
internal static unsafe partial class Entry
{
    [UnmanagedCallersOnly]
    private static XrResult CreateHandTracker(ulong session, HandTrackerCreateInfoEXT* info, ulong* tracker)
    {
        var simulatedSession = FindSession(session);
        if (simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (info == null || tracker == null || info->Type != StructureType.HandTrackerCreateInfoEXT
            || info->Hand is not (HandEXT.Left or HandEXT.Right) || info->HandJointSet != HandJointSetEXT.Default)
            return XrResult.ErrorValidationFailure;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        var runtime = SimulatedRuntime.Current!;
        if (!runtime.HandTrackingAllowed)
            return XrResult.ErrorFeatureUnsupported;
        *tracker = runtime.Handles.Add(new SimulatedHandTracker(simulatedSession, info->Hand == HandEXT.Left ? 0 : 1));
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult DestroyHandTracker(ulong tracker)
    {
        var runtime = SimulatedRuntime.Current;
        if (runtime?.Handles.Find<SimulatedHandTracker>(tracker) is not { } simulatedTracker)
            return XrResult.ErrorHandleInvalid;
        runtime.RecordDestruction("xrDestroyHandTrackerEXT");
        runtime.Handles.Remove(simulatedTracker);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult LocateHandJoints(ulong tracker, HandJointsLocateInfoEXT* info, HandJointLocationsEXT* locations)
    {
        var runtime = SimulatedRuntime.Current;
        if (runtime?.Handles.Find<SimulatedHandTracker>(tracker) is not { } simulatedTracker)
            return XrResult.ErrorHandleInvalid;
        if (info == null || info->Type != StructureType.HandJointsLocateInfoEXT || locations == null || locations->Type != StructureType.HandJointLocationsEXT
            || locations->JointCount != XrHandTracker.JointCount || locations->JointLocations == null)
            return XrResult.ErrorValidationFailure;
        if (simulatedTracker.Session.Lost)
            return simulatedTracker.Session.LossResult;
        if (runtime.Handles.Find<SimulatedSpace>(info->BaseSpace) is not { } baseSpace)
            return XrResult.ErrorHandleInvalid;
        if (info->Time <= 0)
            return XrResult.ErrorTimeInvalid;

        locations->IsActive = 0;
        if (runtime.Joints(simulatedTracker.Hand) is not { } joints || !baseSpace.TryWorldPose(runtime.Head, out var basePose))
            return XrResult.Success;
        locations->IsActive = 1;
        var toBase = Poses.Invert(basePose);
        for (var joint = 0; joint < joints.Length; joint++)
            locations->JointLocations[joint] = joints[joint] with { Pose = Poses.Compose(toBase, joints[joint].Pose) };
        return XrResult.Success;
    }
}
