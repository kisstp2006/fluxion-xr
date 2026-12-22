// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;

namespace Fluxion.Xr.Tests;

/// <summary>How fast a hand moves, and the joints of a bare one.</summary>
internal static class HandTest
{
    private const float Tolerance = 1e-4f;
    private const string RightGrip = "/user/hand/right/input/grip/pose";

    public static void AHandsVelocityIsReadWithItsPlace()
    {
        using var rig = new FrameTest.Rig();
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var hand = set.CreateAction("hand", "Hand", ActionType.PoseInput);
        rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(hand, RightGrip)]);
        rig.Session.AttachActionSets([set]);
        var space = rig.Session.CreateActionSpace(hand, XrConstants.NullPath, Posef.Identity);
        Test.Bool(rig.Session.WaitFrame(out var frame) == XrResult.Success);

        rig.Simulated.SetHandVelocity(false, new Vector3(1f, 2f, -3f), new Vector3(0f, 4f, 0f));
        Test.Bool(space.Locate(rig.Local, frame.PredictedDisplayTime, out var location, out var velocity) == XrResult.Success);
        Test.Bool(location.Flags.HasFlag(SpaceLocationFlags.PositionValid));
        Test.Bool(velocity.Flags == (SpaceVelocityFlags.LinearValid | SpaceVelocityFlags.AngularValid));
        Test.Bool(velocity.Linear == new Vector3(1f, 2f, -3f) && velocity.Angular == new Vector3(0f, 4f, 0f));

        // In a space turned a quarter to the left, what moved right in the room moves towards its back.
        var turned = rig.Session.CreateReferenceSpace(ReferenceSpaceType.Local, new Posef { Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2) });
        rig.Simulated.SetHandVelocity(false, Vector3.UnitX, default);
        Test.Bool(space.Locate(turned, frame.PredictedDisplayTime, out _, out velocity) == XrResult.Success);
        Test.Bool(Vector3.Distance(velocity.Linear, Vector3.UnitZ) < Tolerance);

        rig.Simulated.Lose();
        Test.Bool(space.Locate(rig.Local, frame.PredictedDisplayTime, out _, out velocity) < 0 && velocity.Flags == SpaceVelocityFlags.None);
    }

    public static void ABareHandsJointsAreFound()
    {
        using var rig = new FrameTest.Rig();
        Test.Bool(rig.Session.TryCreateHandTracker(true, out var left) && rig.Session.TryCreateHandTracker(false, out _));
        Test.Bool(rig.Session.WaitFrame(out var frame) == XrResult.Success);
        var found = new HandJointPlace[XrHandTracker.JointCount];
        Test.Bool(left!.Locate(rig.Local, frame.PredictedDisplayTime, found, out var active) == XrResult.Success && !active);

        var shown = new HandJointPlace[XrHandTracker.JointCount];
        for (var joint = 0; joint < shown.Length; joint++)
            shown[joint] = new HandJointPlace
            {
                Flags = SpaceLocationFlags.PositionValid | SpaceLocationFlags.OrientationValid, Radius = 0.01f,
                Pose = new Posef { Orientation = Quaternion.Identity, Position = new Vector3(joint * 0.01f, 1f, -0.3f) },
            };
        rig.Simulated.SetHandJoints(true, shown);
        Test.Bool(left.Locate(rig.Local, frame.PredictedDisplayTime, found, out active) == XrResult.Success && active);
        Test.Bool(found[(int)HandJoint.IndexTip].Pose.Position == shown[(int)HandJoint.IndexTip].Pose.Position && found[(int)HandJoint.Wrist].Radius == 0.01f);

        var before = GC.GetAllocatedBytesForCurrentThread();
        left.Locate(rig.Local, frame.PredictedDisplayTime, found, out _);
        Test.Int(GC.GetAllocatedBytesForCurrentThread() - before, 0);
        left.Dispose();
        left.Dispose();
    }

    public static void HandsAreTrackedOnlyWhereAllowed()
    {
        using (var rig = new FrameTest.Rig())
        {
            rig.Simulated.HandTrackingAllowed = false;
            Test.Bool(!rig.Session.TryCreateHandTracker(true, out var refused) && refused == null && !rig.Session.IsLost);
        }
        using var simulated = new Simulation.SimulatedRuntime(Simulation.SimulatedHeadset.Default);
        simulated.Extensions.Remove(XrExtensions.HandTracking);
        using var instance = FrameTest.Rig.MakeInstance(simulated, depth: false);
        using var session = FrameTest.Rig.MakeSession(instance);
        Test.Bool(!instance.Has(XrExtensions.HandTracking) && !session.TryCreateHandTracker(true, out _));
        Test.Bool(!XrInstance.OfferedBy(simulated.Runtime).Contains(XrExtensions.HandTracking) && XrInstance.OfferedBy(simulated.Runtime).Contains(XrExtensions.D3D12));
    }
}
