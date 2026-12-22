// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;
using Fluxion.Xr.Native;
using Fluxion.Xr.Simulation;

namespace Fluxion.Xr.Tests;

/// <summary>Action sets, actions, bindings, states, action spaces and haptics, against the simulated runtime.</summary>
internal static class ActionTest
{
    private const string RightTrigger = "/user/hand/right/input/trigger/value";
    private const string LeftTrigger = "/user/hand/left/input/trigger/value";
    private const string LeftX = "/user/hand/left/input/x/click";
    private const string LeftStick = "/user/hand/left/input/thumbstick";
    private const string RightGrip = "/user/hand/right/input/grip/pose";
    private const string LeftHaptic = "/user/hand/left/output/haptic";
    private const int WarmUpFrames = 10;
    private const int MeasuredFrames = 100;
    private const float Tolerance = 1e-5f;
    private const long TenthOfASecond = 100_000_000;
    private const string NameRule = "lower case ASCII";

    public static void ATriggerReadsItsValue()
    {
        using var rig = new FrameTest.Rig();
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var trigger = set.CreateAction("trigger", "Trigger", ActionType.FloatInput);
        rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(trigger, RightTrigger)]);
        rig.Session.AttachActionSets([set]);

        rig.Simulated.SetInput(RightTrigger, 0.75f);
        Test.Bool(rig.Session.SyncActions([set]) == XrResult.Success);
        Test.Bool(trigger.GetState(rig.Session, XrConstants.NullPath, out FloatState state) == XrResult.Success);
        Test.Bool(MathF.Abs(state.Current - 0.75f) < Tolerance);
        Test.Bool(state.IsActive);
        Test.Bool(state.ChangedSinceLastSync);
        Test.Bool(trigger.Type == ActionType.FloatInput);
        Test.String(trigger.Name, "trigger");
        Test.String(set.Name, "gameplay");
    }

    public static void ButtonsChangeSinceLastSync()
    {
        using var rig = new FrameTest.Rig();
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var jump = set.CreateAction("jump", "Jump", ActionType.BooleanInput);
        rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(jump, LeftX)]);
        rig.Session.AttachActionSets([set]);

        Test.Bool(rig.Session.SyncActions([set]) == XrResult.Success);
        Test.Bool(jump.GetState(rig.Session, XrConstants.NullPath, out BooleanState idle) == XrResult.Success);
        Test.Bool(idle.IsActive && !idle.Current && !idle.ChangedSinceLastSync);

        rig.Simulated.SetInput(LeftX, true);
        Test.Bool(rig.Session.SyncActions([set]) == XrResult.Success);
        Test.Bool(jump.GetState(rig.Session, XrConstants.NullPath, out BooleanState pressed) == XrResult.Success);
        Test.Bool(pressed.Current && pressed.ChangedSinceLastSync && pressed.IsActive);
        Test.Int(pressed.LastChangeTime, rig.Simulated.Time);

        var changedAt = pressed.LastChangeTime;
        Test.Bool(rig.Session.WaitFrame(out _) == XrResult.Success);
        Test.Bool(rig.Session.SyncActions([set]) == XrResult.Success);
        Test.Bool(jump.GetState(rig.Session, XrConstants.NullPath, out BooleanState held) == XrResult.Success);
        Test.Bool(held.Current && !held.ChangedSinceLastSync);
        Test.Int(held.LastChangeTime, changedAt);
    }

    public static void SubactionPathsSplitTheHands()
    {
        using var rig = new FrameTest.Rig();
        var left = rig.Instance.StringToPath(XrPaths.LeftHand);
        var right = rig.Instance.StringToPath(XrPaths.RightHand);
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var trigger = set.CreateAction("trigger", "Trigger", ActionType.FloatInput, [left, right]);
        rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(trigger, LeftTrigger), new ActionBinding(trigger, RightTrigger)]);
        rig.Session.AttachActionSets([set]);

        rig.Simulated.SetInput(LeftTrigger, 0.25f);
        rig.Simulated.SetInput(RightTrigger, 0.5f);
        Test.Bool(rig.Session.SyncActions([set]) == XrResult.Success);
        Test.Bool(trigger.GetState(rig.Session, left, out FloatState leftState) == XrResult.Success);
        Test.Bool(trigger.GetState(rig.Session, right, out FloatState rightState) == XrResult.Success);
        Test.Bool(trigger.GetState(rig.Session, XrConstants.NullPath, out FloatState either) == XrResult.Success);
        Test.Bool(MathF.Abs(leftState.Current - 0.25f) < Tolerance && leftState.IsActive);
        Test.Bool(MathF.Abs(rightState.Current - 0.5f) < Tolerance && rightState.IsActive);
        Test.Bool(MathF.Abs(either.Current - 0.5f) < Tolerance);

        // A hand the action was not made for is refused by the runtime, with a result and a state that says nothing.
        var head = rig.Instance.StringToPath(XrPaths.Head);
        Test.Bool(trigger.GetState(rig.Session, head, out FloatState refused) == XrResult.ErrorPathUnsupported);
        Test.Bool(!refused.IsActive);
    }

    public static void AThumbstickReadsBothAxes()
    {
        using var rig = new FrameTest.Rig();
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var move = set.CreateAction("move", "Move", ActionType.Vector2fInput);
        rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(move, LeftStick)]);
        rig.Session.AttachActionSets([set]);

        rig.Simulated.SetInput(LeftStick, new Vector2(0.5f, -0.25f));
        Test.Bool(rig.Session.SyncActions([set]) == XrResult.Success);
        Test.Bool(move.GetState(rig.Session, XrConstants.NullPath, out Vector2State state) == XrResult.Success);
        Test.Bool(Vector2.Distance(state.Current, new Vector2(0.5f, -0.25f)) < Tolerance && state.IsActive && state.ChangedSinceLastSync);

        // Asking for another type than the action has is the runtime's refusal, not an exception.
        Test.Bool(move.GetState(rig.Session, XrConstants.NullPath, out FloatState wrong) == XrResult.ErrorActionTypeMismatch && !wrong.IsActive);
    }

    public static void UnboundActionsAreInactive()
    {
        using var rig = new FrameTest.Rig();
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var lonely = set.CreateAction("lonely", "Lonely", ActionType.BooleanInput);
        rig.Session.AttachActionSets([set]);

        Test.Bool(rig.Session.SyncActions([set]) == XrResult.Success);
        Test.Bool(lonely.GetState(rig.Session, XrConstants.NullPath, out BooleanState state) == XrResult.Success);
        Test.Bool(!state.IsActive && !state.Current && !state.ChangedSinceLastSync);
    }

    public static void AGripPoseFollowsTheHand()
    {
        using var rig = new FrameTest.Rig();
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var hand = set.CreateAction("hand", "Hand", ActionType.PoseInput);
        var unbound = set.CreateAction("other", "Other", ActionType.BooleanInput);
        rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(hand, RightGrip)]);
        rig.Session.AttachActionSets([set]);

        var grip = new Posef { Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f), Position = new Vector3(0.3f, 1.1f, -0.4f) };
        var aim = new Posef { Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.25f), Position = new Vector3(0.3f, 1.1f, -0.5f) };
        rig.Simulated.SetHand(false, grip, aim);
        var space = rig.Session.CreateActionSpace(hand, XrConstants.NullPath, Posef.Identity);

        Test.Bool(rig.Session.SyncActions([set]) == XrResult.Success);
        Test.Bool(hand.GetState(rig.Session, XrConstants.NullPath, out PoseState state) == XrResult.Success && state.IsActive);
        Test.Bool(rig.Session.WaitFrame(out var frame) == XrResult.Success);
        Test.Bool(space.Locate(rig.Local, frame.PredictedDisplayTime, out var location) == XrResult.Success);
        Test.Bool(location.Flags.HasFlag(SpaceLocationFlags.OrientationValid) && location.Flags.HasFlag(SpaceLocationFlags.PositionValid));
        Test.Bool(Vector3.Distance(location.Pose.Position, grip.Position) < Tolerance);
        Test.Bool(MathF.Abs(Quaternion.Dot(location.Pose.Orientation, grip.Orientation)) > 1f - Tolerance);

        // The space's own origin sits where the program put it relative to the grip.
        var offset = new Posef { Orientation = Quaternion.Identity, Position = new Vector3(0f, 0f, -0.1f) };
        var shifted = rig.Session.CreateActionSpace(hand, XrConstants.NullPath, offset);
        Test.Bool(shifted.Locate(rig.Local, frame.PredictedDisplayTime, out var moved) == XrResult.Success);
        var expected = grip.Position + Vector3.Transform(offset.Position, grip.Orientation);
        Test.Bool(Vector3.Distance(moved.Pose.Position, expected) < Tolerance);

        // A controller that is put down is nowhere, and its action rests, until it is picked up again.
        foreach (var held in new[] { false, true })
        {
            rig.Simulated.SetControllerHeld(false, held);
            Test.Bool(rig.Session.SyncActions([set]) == XrResult.Success);
            Test.Bool(hand.GetState(rig.Session, XrConstants.NullPath, out PoseState now) == XrResult.Success && now.IsActive == held);
            Test.Bool(space.Locate(rig.Local, frame.PredictedDisplayTime, out var found) == XrResult.Success && found.Flags.HasFlag(SpaceLocationFlags.PositionValid) == held);
        }

        // Only a pose action has a space.
        Test.Bool(Catch<XrException>(() => rig.Session.CreateActionSpace(unbound, XrConstants.NullPath, Posef.Identity))?.Result == XrResult.ErrorActionTypeMismatch);
    }

    public static void HapticsReachTheHand()
    {
        using var rig = new FrameTest.Rig();
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var buzz = set.CreateAction("buzz", "Buzz", ActionType.VibrationOutput);
        rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(buzz, LeftHaptic)]);
        rig.Session.AttachActionSets([set]);
        Test.Bool(rig.Simulated.LastHaptic(true) == null && rig.Simulated.LastHaptic(false) == null);

        Test.Bool(buzz.ApplyHaptic(rig.Session, XrConstants.NullPath, TenthOfASecond, XrAction.UnspecifiedFrequency, 0.5f) == XrResult.Success);
        var recorded = rig.Simulated.LastHaptic(true);
        Test.Bool(recorded is { Duration: TenthOfASecond, Frequency: 0f, Amplitude: 0.5f });
        Test.Bool(rig.Simulated.LastHaptic(false) == null);

        Test.Bool(buzz.StopHaptic(rig.Session, XrConstants.NullPath) == XrResult.Success);
        Test.Bool(rig.Simulated.LastHaptic(true) == null);

        // The shortest buzz the runtime has, and a strength the runtime cannot give.
        Test.Bool(buzz.ApplyHaptic(rig.Session, XrConstants.NullPath, XrAction.MinHapticDuration, 160f, 1f) == XrResult.Success);
        Test.Bool(rig.Simulated.LastHaptic(true) is { Duration: XrAction.MinHapticDuration, Frequency: 160f });
        Test.Bool(buzz.ApplyHaptic(rig.Session, XrConstants.NullPath, TenthOfASecond, 0f, 1.5f) == XrResult.ErrorValidationFailure);
    }

    public static void TheProfileIsReportedAfterAttach()
    {
        using var rig = new FrameTest.Rig();
        var right = rig.Instance.StringToPath(XrPaths.RightHand);
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var trigger = set.CreateAction("trigger", "Trigger", ActionType.FloatInput);
        rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(trigger, RightTrigger)]);
        Test.Int((long)rig.Session.CurrentInteractionProfile(right), 0);
        Test.Bool(!rig.Instance.PollEvent(out _));

        rig.Session.AttachActionSets([set]);
        Test.Int((long)rig.Session.CurrentInteractionProfile(right), (long)rig.Instance.StringToPath(XrPaths.OculusTouch));
        // Nothing was bound on the left hand, so no controller is chosen for it.
        Test.Int((long)rig.Session.CurrentInteractionProfile(rig.Instance.StringToPath(XrPaths.LeftHand)), 0);
        Test.Bool(rig.Instance.PollEvent(out var changed) && changed.Kind == XrEventKind.InteractionProfileChanged);
        Test.Bool(!rig.Instance.PollEvent(out _));
    }

    public static unsafe void NoProfileBeforeAttachIsTheRuntimesAnswer()
    {
        using var rig = new FrameTest.Rig();
        var right = rig.Instance.StringToPath(XrPaths.RightHand);

        // The runtime refuses to name a profile while the session has no action sets; the library turns that into "no profile".
        var state = new Native.InteractionProfileState { Type = Native.StructureType.InteractionProfileState };
        var result = rig.Instance.Functions.GetCurrentInteractionProfile(rig.Session.Handle, right, &state);
        Test.Bool(result == XrResult.ErrorActionsetNotAttached);
        Test.Int((long)rig.Session.CurrentInteractionProfile(right), 0);
        Test.Bool(!rig.Session.IsLost);

        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        rig.Session.AttachActionSets([set]);
        Test.Bool(rig.Instance.Functions.GetCurrentInteractionProfile(rig.Session.Handle, right, &state) == XrResult.Success);
    }

    public static void BindingsOfOtherProfilesAreIgnored()
    {
        using var rig = new FrameTest.Rig(touchPlus: true);
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var trigger = set.CreateAction("trigger", "Trigger", ActionType.FloatInput);
        rig.Instance.SuggestBindings(XrPaths.MetaTouchPlus, [new ActionBinding(trigger, RightTrigger)]);
        rig.Session.AttachActionSets([set]);

        rig.Simulated.SetInput(RightTrigger, 1f);
        Test.Bool(rig.Session.SyncActions([set]) == XrResult.Success);
        Test.Bool(trigger.GetState(rig.Session, XrConstants.NullPath, out FloatState state) == XrResult.Success && !state.IsActive);
        Test.Int((long)rig.Session.CurrentInteractionProfile(rig.Instance.StringToPath(XrPaths.RightHand)), 0);
    }

    // The runtime only knows the profiles of controllers it has, and a profile that comes with an extension needs the extension.
    public static unsafe void OnlyKnownProfilesAreSuggestedFor()
    {
        using var rig = new FrameTest.Rig();
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var trigger = set.CreateAction("trigger", "Trigger", ActionType.FloatInput);
        var binding = new[] { new ActionBinding(trigger, RightTrigger) };

        var withoutExtension = Catch<InvalidOperationException>(() => rig.Instance.SuggestBindings(XrPaths.MetaTouchPlus, binding));
        Test.Contains(withoutExtension?.Message, XrExtensions.TouchPlus);
        Test.Bool(Catch<XrException>(() => rig.Instance.SuggestBindings("/interaction_profiles/acme/not_a_controller", binding))?.Result == XrResult.ErrorPathUnsupported);

        // The runtime's own answer, for a program that asks without the library: Touch Plus is refused without its extension.
        var plusPath = rig.Instance.StringToPath(XrPaths.MetaTouchPlus);
        var suggested = new ActionSuggestedBinding { Action = trigger.Handle, Binding = rig.Instance.StringToPath(RightTrigger) };
        var info = new InteractionProfileSuggestedBinding
        {
            Type = StructureType.InteractionProfileSuggestedBinding,
            InteractionProfile = plusPath,
            CountSuggestedBindings = 1,
            SuggestedBindings = &suggested,
        };
        Test.Bool(rig.Instance.Functions.SuggestInteractionProfileBindings(rig.Instance.Handle, &info) == XrResult.ErrorPathUnsupported);

        // The profile of the headset's controllers, and the simple controller every runtime has, are accepted.
        rig.Instance.SuggestBindings(XrPaths.OculusTouch, binding);
        rig.Instance.SuggestBindings("/interaction_profiles/khr/simple_controller", []);
    }

    // A set stays attached for as long as it lives, even after its session is gone: it takes no more actions or bindings.
    public static void AnAttachedSetStaysFixedWhenItsSessionIsGone()
    {
        using var rig = new FrameTest.Rig();
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var trigger = set.CreateAction("trigger", "Trigger", ActionType.FloatInput);
        rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(trigger, RightTrigger)]);
        rig.Session.AttachActionSets([set]);

        foreach (var swapchain in rig.Colors)
            swapchain.Dispose();
        rig.Local.Dispose();
        rig.Session.Dispose();
        Test.Int(rig.Simulated.LiveSessionCount, 0);

        Test.Bool(Catch<XrException>(() => set.CreateAction("jump", "Jump", ActionType.BooleanInput))?.Result == XrResult.ErrorActionsetsAlreadyAttached);
        Test.Bool(Catch<XrException>(() => rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(trigger, LeftTrigger)]))?.Result
                  == XrResult.ErrorActionsetsAlreadyAttached);

        // Another set, never attached, is as open as ever.
        var fresh = rig.Instance.CreateActionSet("fresh", "Fresh");
        fresh.CreateAction("jump", "Jump", ActionType.BooleanInput);
    }

    public static void SyncingWithoutFocusReadsInactive()
    {
        using var rig = new FrameTest.Rig();
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var trigger = set.CreateAction("trigger", "Trigger", ActionType.FloatInput);
        rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(trigger, RightTrigger)]);
        rig.Session.AttachActionSets([set]);
        rig.Simulated.SetInput(RightTrigger, 0.5f);
        Test.Bool(rig.Session.SyncActions([set]) == XrResult.Success);
        Test.Bool(trigger.GetState(rig.Session, XrConstants.NullPath, out FloatState before) == XrResult.Success && before.IsActive);

        rig.Simulated.Unfocus();
        while (rig.Instance.PollEvent(out _))
        {
        }
        Test.Bool(rig.Session.SyncActions([set]) == XrResult.SessionNotFocused);
        Test.Bool(trigger.GetState(rig.Session, XrConstants.NullPath, out FloatState after) == XrResult.Success);
        Test.Bool(!after.IsActive && after.Current == 0f && !after.ChangedSinceLastSync);

        rig.Simulated.Focus();
        while (rig.Instance.PollEvent(out _))
        {
        }
        Test.Bool(rig.Session.SyncActions([set]) == XrResult.Success);
        Test.Bool(trigger.GetState(rig.Session, XrConstants.NullPath, out FloatState focused) == XrResult.Success && focused.IsActive && focused.Current == 0.5f);
    }

    public static void BindingsAreFixedByAttaching()
    {
        using var rig = new FrameTest.Rig();
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var other = rig.Instance.CreateActionSet("menu", "Menu");
        var trigger = set.CreateAction("trigger", "Trigger", ActionType.FloatInput);
        var click = other.CreateAction("click", "Click", ActionType.BooleanInput);

        // Syncing a set the session does not have, and reading an action it does not have, are refused.
        Test.Bool(rig.Session.SyncActions([set]) == XrResult.ErrorActionsetNotAttached);
        Test.Bool(trigger.GetState(rig.Session, XrConstants.NullPath, out FloatState unattached) == XrResult.ErrorActionsetNotAttached && !unattached.IsActive);

        rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(trigger, RightTrigger)]);
        rig.Session.AttachActionSets([set]);
        Test.Bool(Catch<XrException>(() => rig.Session.AttachActionSets([other]))?.Result == XrResult.ErrorActionsetsAlreadyAttached);
        Test.Bool(Catch<XrException>(() => rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(trigger, LeftTrigger)]))?.Result
                  == XrResult.ErrorActionsetsAlreadyAttached);
        Test.Bool(rig.Session.SyncActions([other]) == XrResult.ErrorActionsetNotAttached);
        Test.Bool(click.GetState(rig.Session, XrConstants.NullPath, out BooleanState _) == XrResult.ErrorActionsetNotAttached);

        // Suggestions the runtime cannot use are refused with a result, an action that is not an input of that path included.
        var fresh = rig.Instance.CreateActionSet("fresh", "Fresh");
        var pose = fresh.CreateAction("pose", "Pose", ActionType.PoseInput);
        Test.Bool(Catch<XrException>(() => rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(pose, RightTrigger)]))?.Result == XrResult.ErrorPathUnsupported);
        Test.Bool(Catch<ArgumentException>(() => rig.Instance.SuggestBindings("/interaction_profiles/Bad", [])) != null);
        Test.Bool(Catch<ArgumentException>(() => rig.Instance.SuggestBindings(XrPaths.OculusTouch, [new ActionBinding(pose, "not a path")])) != null);
    }

    public static void NamesAreChecked()
    {
        using var rig = new FrameTest.Rig();
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var sixtyFour = new string('a', 64);
        var sixtyThree = new string('a', 63);

        foreach (var bad in new[] { "Trigger", "bad name", "trigger€", "", "/trigger" })
        {
            var setFailure = Catch<ArgumentException>(() => rig.Instance.CreateActionSet(bad, "Gameplay"));
            var actionFailure = Catch<ArgumentException>(() => set.CreateAction(bad, "Trigger", ActionType.FloatInput));
            Test.Bool(setFailure != null);
            Test.Bool(actionFailure != null);
            Test.Contains(setFailure?.Message, NameRule);
            Test.Contains(actionFailure?.Message, NameRule);
        }
        Test.Contains(Catch<ArgumentException>(() => rig.Instance.CreateActionSet(sixtyFour, "Gameplay"))?.Message, "63 bytes");
        Test.Contains(Catch<ArgumentException>(() => set.CreateAction(sixtyFour, "Trigger", ActionType.FloatInput))?.Message, "63 bytes");
        Test.Contains(Catch<ArgumentException>(() => set.CreateAction("trigger", new string('x', 128), ActionType.FloatInput))?.Message, "127 bytes");
        Test.Contains(Catch<ArgumentException>(() => rig.Instance.CreateActionSet("gameplay2", new string('x', 128)))?.Message, "127 bytes");
        Test.Contains(Catch<ArgumentException>(() => set.CreateAction("trigger", "", ActionType.FloatInput))?.Message, "empty");
        Test.Bool(Catch<ArgumentNullException>(() => set.CreateAction(null!, "Trigger", ActionType.FloatInput)) != null);
        Test.Int(rig.Simulated.ActionCreateCalls, 1);

        // The longest names the runtime takes, and every character it allows.
        Test.Bool(Catch<ArgumentException>(() => set.CreateAction(sixtyThree, new string('x', 127), ActionType.FloatInput)) == null);
        Test.Bool(Catch<ArgumentException>(() => set.CreateAction("a-b_c.1", "Name", ActionType.FloatInput)) == null);

        // Two actions of one set cannot share a name, nor can two sets of one instance; the runtime says so.
        Test.Bool(Catch<XrException>(() => set.CreateAction("a-b_c.1", "Another", ActionType.FloatInput))?.Result == XrResult.ErrorNameDuplicated);
        Test.Bool(Catch<XrException>(() => set.CreateAction("another", "Name", ActionType.FloatInput))?.Result == XrResult.ErrorLocalizedNameDuplicated);
        Test.Bool(Catch<XrException>(() => rig.Instance.CreateActionSet("gameplay", "Elsewhere"))?.Result == XrResult.ErrorNameDuplicated);
    }

    public static void DisposingTakesTheActionsFirst()
    {
        using var rig = new FrameTest.Rig();
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var trigger = set.CreateAction("trigger", "Trigger", ActionType.FloatInput);
        var click = set.CreateAction("click", "Click", ActionType.BooleanInput);
        var lonely = rig.Instance.CreateActionSet("lonely", "Lonely");
        lonely.CreateAction("quiet", "Quiet", ActionType.BooleanInput);

        click.Dispose();
        click.Dispose();
        Test.Bool(Catch<ObjectDisposedException>(() => click.GetState(rig.Session, XrConstants.NullPath, out BooleanState _)) != null);
        Test.Bool(Catch<ObjectDisposedException>(() => click.ApplyHaptic(rig.Session, XrConstants.NullPath, 1, 0f, 0.5f)) != null);

        rig.Instance.Dispose();
        rig.Instance.Dispose();
        var destroyed = rig.Simulated.Destroyed.ToList();
        Test.Bool(destroyed.LastIndexOf("xrDestroyAction") < destroyed.LastIndexOf("xrDestroyActionSet"));
        Test.Int(destroyed.Count(name => name == "xrDestroyAction"), 3);
        Test.Int(destroyed.Count(name => name == "xrDestroyActionSet"), 2);
        Test.Bool(destroyed.LastIndexOf("xrDestroyActionSet") < destroyed.LastIndexOf("xrDestroyInstance"));
        Test.Bool(Catch<ObjectDisposedException>(() => set.CreateAction("late", "Late", ActionType.FloatInput)) != null);
        Test.Bool(Catch<ObjectDisposedException>(() => rig.Instance.CreateActionSet("late", "Late")) != null);
        Test.Bool(Catch<ObjectDisposedException>(() => trigger.GetState(rig.Session, XrConstants.NullPath, out FloatState _)) != null);
        set.Dispose();
        trigger.Dispose();
    }

    public static void ASteadyFrameWithActionsAllocatesNothing()
    {
        using var rig = new FrameTest.Rig();
        var set = rig.Instance.CreateActionSet("gameplay", "Gameplay");
        var left = rig.Instance.StringToPath(XrPaths.LeftHand);
        var trigger = set.CreateAction("trigger", "Trigger", ActionType.FloatInput, [left, rig.Instance.StringToPath(XrPaths.RightHand)]);
        var jump = set.CreateAction("jump", "Jump", ActionType.BooleanInput);
        var move = set.CreateAction("move", "Move", ActionType.Vector2fInput);
        var hand = set.CreateAction("hand", "Hand", ActionType.PoseInput);
        var buzz = set.CreateAction("buzz", "Buzz", ActionType.VibrationOutput);
        rig.Instance.SuggestBindings(XrPaths.OculusTouch,
        [
            new ActionBinding(trigger, LeftTrigger), new ActionBinding(trigger, RightTrigger), new ActionBinding(jump, LeftX),
            new ActionBinding(move, LeftStick), new ActionBinding(hand, RightGrip), new ActionBinding(buzz, LeftHaptic),
        ]);
        rig.Session.AttachActionSets([set]);
        var space = rig.Session.CreateActionSpace(hand, XrConstants.NullPath, Posef.Identity);

        var views = new ProjectionView[2];
        var frame = 0;
        var failures = 0;
        void RunOne()
        {
            if (!FrameTest.PollStateChanges(rig))
                failures++;
            rig.Simulated.SetInput(LeftX, frame % 2 == 0);
            rig.Simulated.SetInput(LeftTrigger, frame % 3 * 0.25f);
            frame++;
            if (FrameTest.RunFrame(rig, views, out var state) != XrResult.Success)
                failures++;
            if (rig.Session.SyncActions([set]) != XrResult.Success
                || trigger.GetState(rig.Session, left, out FloatState _) != XrResult.Success
                || jump.GetState(rig.Session, XrConstants.NullPath, out BooleanState _) != XrResult.Success
                || move.GetState(rig.Session, XrConstants.NullPath, out Vector2State _) != XrResult.Success
                || hand.GetState(rig.Session, XrConstants.NullPath, out PoseState _) != XrResult.Success
                || space.Locate(rig.Local, state.PredictedDisplayTime, out _) != XrResult.Success
                || buzz.ApplyHaptic(rig.Session, XrConstants.NullPath, TenthOfASecond, XrAction.UnspecifiedFrequency, 0.5f) != XrResult.Success
                || buzz.StopHaptic(rig.Session, XrConstants.NullPath) != XrResult.Success)
                failures++;
        }

        // The events the setting up queued are read first, so that every frame polls the same two.
        while (rig.Instance.PollEvent(out _))
        {
        }
        for (var warmUp = 0; warmUp < WarmUpFrames; warmUp++)
            RunOne();
        Test.Int(failures, 0);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var measured = 0; measured < MeasuredFrames; measured++)
            RunOne();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Test.Int(failures, 0);
        Test.Note($"{allocated} bytes allocated over {MeasuredFrames} frames with actions");
        Test.Int(allocated, 0);
    }

    private static T? Catch<T>(Action action) where T : Exception
    {
        try
        {
            action();
            return null;
        }
        catch (T exception)
        {
            return exception;
        }
    }
}
