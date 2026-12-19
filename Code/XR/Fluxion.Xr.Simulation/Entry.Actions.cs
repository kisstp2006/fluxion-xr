// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Fluxion.Xr.Native;

namespace Fluxion.Xr.Simulation;

// The simulated runtime's action sets, actions, bindings, states, action spaces and haptics. The runtime binds only what is suggested for
// its headset's interaction profile: suggestions for other profiles are accepted and then ignored. The states are worked out when the
// program syncs, and nothing here allocates once the action sets are attached, so a steady frame with actions allocates nothing.
internal static unsafe partial class Entry
{
    private const string SimpleControllerProfile = "/interaction_profiles/khr/simple_controller";
    private const string UserPrefix = "/user/";
    private const string LeftHandPath = XrPaths.LeftHand;
    private const string RightHandPath = XrPaths.RightHand;
    private const string GripPosePath = "/input/grip/pose";
    private const string AimPosePath = "/input/aim/pose";
    private const string HapticPath = "/output/haptic";
    private const string InputSegment = "/input/";
    private const string PoseSuffix = "/pose";
    private const int MaxSubactionPaths = 31;
    private const float MaxAmplitude = 1f;

    // The top-level paths a program can ask the current interaction profile of.
    private static readonly string[] TopLevelPaths = [XrPaths.Head, LeftHandPath, RightHandPath];

    [UnmanagedCallersOnly]
    private static XrResult CreateActionSet(ulong instance, ActionSetCreateInfo* info, ulong* actionSet)
    {
        var runtime = SimulatedRuntime.Current;
        var simulatedInstance = FindInstance(instance);
        if (runtime == null || simulatedInstance == null)
            return XrResult.ErrorHandleInvalid;
        runtime.ActionCreateCalls++;
        if (info == null || actionSet == null || info->Type != StructureType.ActionSetCreateInfo)
            return XrResult.ErrorValidationFailure;
        if (!TryReadName(info->ActionSetName, Limits.MaxActionSetNameSize, out var name) || !IsActionName(name))
            return XrResult.ErrorNameInvalid;
        if (!TryReadText(info->LocalizedActionSetName, Limits.MaxLocalizedActionSetNameSize, out var localizedName) || localizedName.Length == 0)
            return XrResult.ErrorLocalizedNameInvalid;

        foreach (var other in runtime.Handles.All<SimulatedActionSet>())
        {
            if (other.Instance != simulatedInstance)
                continue;
            if (other.Name == name)
                return XrResult.ErrorNameDuplicated;
            if (other.LocalizedName == localizedName)
                return XrResult.ErrorLocalizedNameDuplicated;
        }
        *actionSet = runtime.Handles.Add(new SimulatedActionSet(simulatedInstance, name, localizedName));
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult DestroyActionSet(ulong actionSet)
    {
        var runtime = SimulatedRuntime.Current;
        if (runtime == null)
            return XrResult.ErrorHandleInvalid;
        runtime.RecordDestruction("xrDestroyActionSet");
        var simulatedSet = runtime.Handles.Find<SimulatedActionSet>(actionSet);
        if (simulatedSet == null)
            return XrResult.ErrorHandleInvalid;
        // The actions of a set go with it, as the specification has it.
        foreach (var action in simulatedSet.Actions)
            runtime.Handles.Remove(action);
        runtime.Handles.Remove(simulatedSet);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult CreateAction(ulong actionSet, ActionCreateInfo* info, ulong* action)
    {
        var runtime = SimulatedRuntime.Current;
        var simulatedSet = runtime?.Handles.Find<SimulatedActionSet>(actionSet);
        if (runtime == null || simulatedSet == null)
            return XrResult.ErrorHandleInvalid;
        runtime.ActionCreateCalls++;
        if (info == null || action == null || info->Type != StructureType.ActionCreateInfo || (info->CountSubactionPaths != 0 && info->SubactionPaths == null))
            return XrResult.ErrorValidationFailure;
        if (simulatedSet.EverAttached)
            return XrResult.ErrorActionsetsAlreadyAttached;
        if (!TryReadName(info->ActionName, Limits.MaxActionNameSize, out var name) || !IsActionName(name))
            return XrResult.ErrorNameInvalid;
        if (!TryReadText(info->LocalizedActionName, Limits.MaxLocalizedActionNameSize, out var localizedName) || localizedName.Length == 0)
            return XrResult.ErrorLocalizedNameInvalid;
        if (info->ActionType is not (ActionType.BooleanInput or ActionType.FloatInput or ActionType.Vector2fInput or ActionType.PoseInput or ActionType.VibrationOutput))
            return XrResult.ErrorValidationFailure;
        if (info->CountSubactionPaths > MaxSubactionPaths)
            return XrResult.ErrorPathCountExceeded;
        foreach (var other in simulatedSet.Actions)
        {
            if (other.Name == name)
                return XrResult.ErrorNameDuplicated;
            if (other.LocalizedName == localizedName)
                return XrResult.ErrorLocalizedNameDuplicated;
        }

        var subactions = new ulong[info->CountSubactionPaths];
        for (var index = 0; index < subactions.Length; index++)
        {
            subactions[index] = info->SubactionPaths[index];
            var path = simulatedSet.Instance.PathString(subactions[index]);
            if (path == null)
                return XrResult.ErrorPathInvalid;
            if (Array.IndexOf(TopLevelPaths, path) < 0 || Array.IndexOf(subactions, subactions[index]) != index)
                return XrResult.ErrorPathUnsupported;
        }

        var simulatedAction = new SimulatedAction(simulatedSet, name, localizedName, info->ActionType, subactions);
        simulatedSet.Actions.Add(simulatedAction);
        *action = runtime.Handles.Add(simulatedAction);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult DestroyAction(ulong action)
    {
        var runtime = SimulatedRuntime.Current;
        if (runtime == null)
            return XrResult.ErrorHandleInvalid;
        runtime.RecordDestruction("xrDestroyAction");
        var simulatedAction = runtime.Handles.Find<SimulatedAction>(action);
        if (simulatedAction == null)
            return XrResult.ErrorHandleInvalid;
        simulatedAction.Set.Actions.Remove(simulatedAction);
        runtime.Handles.Remove(simulatedAction);
        return XrResult.Success;
    }

    // A later suggestion for a profile replaces the earlier ones, those of other actions included. The paths of the headset's own profile
    // must fit the actions' types; those of other profiles are only kept apart, which is all that is done with them.
    [UnmanagedCallersOnly]
    private static XrResult SuggestInteractionProfileBindings(ulong instance, InteractionProfileSuggestedBinding* info)
    {
        var runtime = SimulatedRuntime.Current;
        var simulatedInstance = FindInstance(instance);
        if (runtime == null || simulatedInstance == null)
            return XrResult.ErrorHandleInvalid;
        if (info == null || info->Type != StructureType.InteractionProfileSuggestedBinding || (info->CountSuggestedBindings != 0 && info->SuggestedBindings == null))
            return XrResult.ErrorValidationFailure;
        var profile = simulatedInstance.PathString(info->InteractionProfile);
        if (profile == null)
            return XrResult.ErrorPathInvalid;
        if (!IsKnownProfile(profile, simulatedInstance, runtime))
            return XrResult.ErrorPathUnsupported;

        var ours = profile == runtime.Headset.InteractionProfile;
        for (var index = 0; index < info->CountSuggestedBindings; index++)
        {
            var binding = info->SuggestedBindings[index];
            var action = runtime.Handles.Find<SimulatedAction>(binding.Action);
            if (action == null || action.Set.Instance != simulatedInstance)
                return XrResult.ErrorHandleInvalid;
            var path = simulatedInstance.PathString(binding.Binding);
            if (path == null)
                return XrResult.ErrorPathInvalid;
            if (action.Set.EverAttached)
                return XrResult.ErrorActionsetsAlreadyAttached;
            if (!path.StartsWith(UserPrefix, StringComparison.Ordinal) || (ours && !Fits(action.Kind, path)))
                return XrResult.ErrorPathUnsupported;
        }

        foreach (var action in runtime.Handles.All<SimulatedAction>())
            if (action.Set.Instance == simulatedInstance)
                action.Suggested.Remove(info->InteractionProfile);
        for (var index = 0; index < info->CountSuggestedBindings; index++)
        {
            var binding = info->SuggestedBindings[index];
            var action = runtime.Handles.Find<SimulatedAction>(binding.Action)!;
            if (!action.Suggested.TryGetValue(info->InteractionProfile, out var paths))
                action.Suggested[info->InteractionProfile] = paths = [];
            paths.Add(simulatedInstance.PathString(binding.Binding)!);
        }
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult AttachSessionActionSets(ulong session, SessionActionSetsAttachInfo* info)
    {
        var runtime = SimulatedRuntime.Current;
        var simulatedSession = FindSession(session);
        if (runtime == null || simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (info == null || info->Type != StructureType.SessionActionSetsAttachInfo || info->CountActionSets == 0 || info->ActionSets == null)
            return XrResult.ErrorValidationFailure;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        foreach (var attached in runtime.Handles.All<SimulatedActionSet>())
            if (attached.AttachedSession == session)
                return XrResult.ErrorActionsetsAlreadyAttached;
        for (var index = 0; index < info->CountActionSets; index++)
        {
            var set = runtime.Handles.Find<SimulatedActionSet>(info->ActionSets[index]);
            if (set == null || set.Instance != simulatedSession.Instance)
                return XrResult.ErrorHandleInvalid;
            // This runtime keeps an action's state once, so a set has one session at a time.
            if (IsAttached(runtime, set))
                return XrResult.ErrorLimitReached;
        }

        var profile = simulatedSession.Instance.PathHandle(runtime.Headset.InteractionProfile);
        for (var index = 0; index < info->CountActionSets; index++)
        {
            var set = runtime.Handles.Find<SimulatedActionSet>(info->ActionSets[index])!;
            set.AttachedSession = session;
            set.EverAttached = true;
            foreach (var action in set.Actions)
                Bind(runtime, simulatedSession.Instance, action, profile);
        }
        simulatedSession.Instance.Post(SimulatedEvent.InteractionProfileChanged(session));
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult GetCurrentInteractionProfile(ulong session, ulong topLevelPath, InteractionProfileState* state)
    {
        var runtime = SimulatedRuntime.Current;
        var simulatedSession = FindSession(session);
        if (runtime == null || simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (state == null || state->Type != StructureType.InteractionProfileState)
            return XrResult.ErrorValidationFailure;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        var path = simulatedSession.Instance.PathString(topLevelPath);
        if (path == null)
            return XrResult.ErrorPathInvalid;
        if (Array.IndexOf(TopLevelPaths, path) < 0)
            return XrResult.ErrorPathUnsupported;

        // A session with no action sets has no profile to name, which the runtime says as a result.
        var attached = false;
        foreach (var set in runtime.Handles.All<SimulatedActionSet>())
            attached |= set.AttachedSession == session;
        if (!attached)
            return XrResult.ErrorActionsetNotAttached;

        // The runtime has chosen the headset's profile for a path once something is bound under it.
        state->InteractionProfile = XrConstants.NullPath;
        foreach (var set in runtime.Handles.All<SimulatedActionSet>())
            if (set.AttachedSession == session)
                foreach (var action in set.Actions)
                    foreach (var binding in action.Bindings)
                        if (IsUnder(binding.Path, path))
                            state->InteractionProfile = simulatedSession.Instance.PathHandle(runtime.Headset.InteractionProfile);
        return XrResult.Success;
    }

    // The inputs are read now, for the sets that are active: the others, and all of them while the session has no focus, read inactive.
    [UnmanagedCallersOnly]
    private static XrResult SyncActions(ulong session, ActionsSyncInfo* info)
    {
        var runtime = SimulatedRuntime.Current;
        var simulatedSession = FindSession(session);
        if (runtime == null || simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (info == null || info->Type != StructureType.ActionsSyncInfo || (info->CountActiveActionSets != 0 && info->ActiveActionSets == null))
            return XrResult.ErrorValidationFailure;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        for (var index = 0; index < info->CountActiveActionSets; index++)
        {
            var set = runtime.Handles.Find<SimulatedActionSet>(info->ActiveActionSets[index].ActionSet);
            if (set == null)
                return XrResult.ErrorHandleInvalid;
            if (set.AttachedSession != session)
                return XrResult.ErrorActionsetNotAttached;
            var subaction = info->ActiveActionSets[index].SubactionPath;
            if (subaction != XrConstants.NullPath && simulatedSession.Instance.PathString(subaction) == null)
                return XrResult.ErrorPathInvalid;
        }

        var focused = simulatedSession.State == SessionState.Focused;
        var time = runtime.Time;
        foreach (var set in runtime.Handles.All<SimulatedActionSet>())
        {
            if (set.AttachedSession != session)
                continue;
            var reads = focused && IsActive(set, info);
            foreach (var action in set.Actions)
                action.Sync(reads, time);
        }
        return focused ? XrResult.Success : XrResult.SessionNotFocused;
    }

    [UnmanagedCallersOnly]
    private static XrResult GetActionStateBoolean(ulong session, ActionStateGetInfo* info, ActionStateBoolean* state)
    {
        var structures = state != null && state->Type == StructureType.ActionStateBoolean;
        var result = FindState(session, info, structures, ActionType.BooleanInput, out var action, out var slot);
        if (result != XrResult.Success)
            return result;
        ref var read = ref action!.States[slot];
        state->CurrentState = read.Boolean ? XrConstants.True : XrConstants.False;
        state->ChangedSinceLastSync = read.Changed ? XrConstants.True : XrConstants.False;
        state->LastChangeTime = read.ChangeTime;
        state->IsActive = read.Active ? XrConstants.True : XrConstants.False;
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult GetActionStateFloat(ulong session, ActionStateGetInfo* info, ActionStateFloat* state)
    {
        var structures = state != null && state->Type == StructureType.ActionStateFloat;
        var result = FindState(session, info, structures, ActionType.FloatInput, out var action, out var slot);
        if (result != XrResult.Success)
            return result;
        ref var read = ref action!.States[slot];
        state->CurrentState = read.Float;
        state->ChangedSinceLastSync = read.Changed ? XrConstants.True : XrConstants.False;
        state->LastChangeTime = read.ChangeTime;
        state->IsActive = read.Active ? XrConstants.True : XrConstants.False;
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult GetActionStateVector2f(ulong session, ActionStateGetInfo* info, ActionStateVector2f* state)
    {
        var structures = state != null && state->Type == StructureType.ActionStateVector2f;
        var result = FindState(session, info, structures, ActionType.Vector2fInput, out var action, out var slot);
        if (result != XrResult.Success)
            return result;
        ref var read = ref action!.States[slot];
        state->CurrentState = read.Axes;
        state->ChangedSinceLastSync = read.Changed ? XrConstants.True : XrConstants.False;
        state->LastChangeTime = read.ChangeTime;
        state->IsActive = read.Active ? XrConstants.True : XrConstants.False;
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult GetActionStatePose(ulong session, ActionStateGetInfo* info, ActionStatePose* state)
    {
        var structures = state != null && state->Type == StructureType.ActionStatePose;
        var result = FindState(session, info, structures, ActionType.PoseInput, out var action, out var slot);
        if (result != XrResult.Success)
            return result;
        state->IsActive = action!.States[slot].Active ? XrConstants.True : XrConstants.False;
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult CreateActionSpace(ulong session, ActionSpaceCreateInfo* info, ulong* space)
    {
        var runtime = SimulatedRuntime.Current;
        var simulatedSession = FindSession(session);
        var simulatedAction = info == null ? null : runtime?.Handles.Find<SimulatedAction>(info->Action);
        if (runtime == null || simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (info == null || space == null || info->Type != StructureType.ActionSpaceCreateInfo)
            return XrResult.ErrorValidationFailure;
        if (simulatedAction == null)
            return XrResult.ErrorHandleInvalid;
        if (simulatedSession.Lost)
            return simulatedSession.LossResult;
        if (simulatedAction.Kind != ActionType.PoseInput)
            return XrResult.ErrorActionTypeMismatch;
        if (!simulatedAction.TryGetSlot(info->SubactionPath, out var slot))
            return XrResult.ErrorPathUnsupported;
        if (simulatedAction.Set.AttachedSession != session)
            return XrResult.ErrorActionsetNotAttached;
        var orientation = info->PoseInActionSpace.Orientation;
        if (!(orientation.LengthSquared() > MinimumOrientationLengthSquared) || !float.IsFinite(info->PoseInActionSpace.Position.LengthSquared()))
            return XrResult.ErrorPoseInvalid;

        var simulatedSpace = new SimulatedSpace(simulatedSession, 0, new Posef { Orientation = Quaternion.Normalize(orientation), Position = info->PoseInActionSpace.Position })
        {
            Action = simulatedAction,
            Slot = slot,
        };
        simulatedSession.Spaces.Add(simulatedSpace);
        *space = runtime.Handles.Add(simulatedSpace);
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult ApplyHapticFeedback(ulong session, HapticActionInfo* info, HapticBaseHeader* effect)
    {
        var structures = info != null && effect != null && effect->Type == StructureType.HapticVibration;
        var result = FindHaptic(session, info, structures, out var simulatedSession, out var action, out var slot);
        if (result != XrResult.Success)
            return result;
        var vibration = (HapticVibration*)effect;
        if (vibration->Duration < XrAction.MinHapticDuration || vibration->Frequency < 0f || !(vibration->Amplitude >= 0f && vibration->Amplitude <= MaxAmplitude))
            return XrResult.ErrorValidationFailure;
        if (simulatedSession!.State != SessionState.Focused)
            return XrResult.SessionNotFocused;

        var runtime = SimulatedRuntime.Current!;
        foreach (var binding in action!.Bindings)
            if (binding.Haptic && binding.Hand >= 0 && binding.InSlot(slot))
                runtime.SetHaptic(binding.Hand, (vibration->Duration, vibration->Frequency, vibration->Amplitude));
        return XrResult.Success;
    }

    [UnmanagedCallersOnly]
    private static XrResult StopHapticFeedback(ulong session, HapticActionInfo* info)
    {
        var result = FindHaptic(session, info, info != null, out _, out var action, out var slot);
        if (result != XrResult.Success)
            return result;
        var runtime = SimulatedRuntime.Current!;
        foreach (var binding in action!.Bindings)
            if (binding.Haptic && binding.Hand >= 0 && binding.InSlot(slot))
                runtime.SetHaptic(binding.Hand, null);
        return XrResult.Success;
    }

    // What every state call checks, in the order of the specification: the handle, the structures, a lost session, the action, its type,
    // the subaction path, and that the session has the action's set.
    private static XrResult FindState(ulong session, ActionStateGetInfo* info, bool structures, ActionType type, out SimulatedAction? action, out int slot)
    {
        action = null;
        slot = 0;
        var runtime = SimulatedRuntime.Current;
        var simulatedSession = FindSession(session);
        if (runtime == null || simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (info == null || !structures || info->Type != StructureType.ActionStateGetInfo)
            return XrResult.ErrorValidationFailure;
        return FindAction(runtime, simulatedSession, info->Action, info->SubactionPath, type, out action, out slot);
    }

    private static XrResult FindHaptic(ulong session, HapticActionInfo* info, bool structures, out SimulatedSession? simulatedSession, out SimulatedAction? action, out int slot)
    {
        action = null;
        slot = 0;
        var runtime = SimulatedRuntime.Current;
        simulatedSession = FindSession(session);
        if (runtime == null || simulatedSession == null)
            return XrResult.ErrorHandleInvalid;
        if (info == null || !structures || info->Type != StructureType.HapticActionInfo)
            return XrResult.ErrorValidationFailure;
        return FindAction(runtime, simulatedSession, info->Action, info->SubactionPath, ActionType.VibrationOutput, out action, out slot);
    }

    private static XrResult FindAction(SimulatedRuntime runtime, SimulatedSession session, ulong handle, ulong subactionPath, ActionType type,
                                       out SimulatedAction? action, out int slot)
    {
        slot = 0;
        action = runtime.Handles.Find<SimulatedAction>(handle);
        if (action == null)
            return XrResult.ErrorHandleInvalid;
        if (session.Lost)
            return session.LossResult;
        if (action.Kind != type)
            return XrResult.ErrorActionTypeMismatch;
        if (!action.TryGetSlot(subactionPath, out slot))
            return XrResult.ErrorPathUnsupported;
        return action.Set.AttachedSession == session.Handle ? XrResult.Success : XrResult.ErrorActionsetNotAttached;
    }

    // Works out what an action is bound to for the headset's profile, from what was suggested, and for which of its subaction paths.
    private static void Bind(SimulatedRuntime runtime, SimulatedInstance instance, SimulatedAction action, ulong profile)
    {
        action.Bindings.Clear();
        if (!action.Suggested.TryGetValue(profile, out var paths))
            return;
        foreach (var path in paths)
        {
            var pose = path.EndsWith(GripPosePath, StringComparison.Ordinal) ? HandPose.Grip : path.EndsWith(AimPosePath, StringComparison.Ordinal) ? HandPose.Aim : HandPose.None;
            var haptic = path.EndsWith(HapticPath, StringComparison.Ordinal);
            var hand = IsUnder(path, LeftHandPath) ? 0 : IsUnder(path, RightHandPath) ? 1 : -1;
            var mask = 0u;
            for (var index = 0; index < action.SubactionPaths.Length; index++)
                if (instance.PathString(action.SubactionPaths[index]) is { } subaction && IsUnder(path, subaction))
                    mask |= 1u << index;
            var input = pose == HandPose.None && !haptic ? runtime.InputAt(path) : null;
            action.Bindings.Add(new SimulatedBinding(path, hand, pose, haptic, input, mask));
        }
    }

    // The profiles the runtime has controllers for: the headset's own, Touch and the simple controller always, Touch Plus only with its
    // extension. A real runtime refuses any other profile path, as it does one that is made up.
    private static bool IsKnownProfile(string profile, SimulatedInstance instance, SimulatedRuntime runtime)
        => profile == runtime.Headset.InteractionProfile || profile == XrPaths.OculusTouch || profile == SimpleControllerProfile
           || (profile == XrPaths.MetaTouchPlus && instance.Extensions.Contains(XrExtensions.TouchPlus));

    // Whether a path of an action fits what the action is: a pose action takes a grip or aim pose, an output a haptic, an input an input.
    private static bool Fits(ActionType type, string path) => type switch
    {
        ActionType.PoseInput => path.EndsWith(GripPosePath, StringComparison.Ordinal) || path.EndsWith(AimPosePath, StringComparison.Ordinal),
        ActionType.VibrationOutput => path.EndsWith(HapticPath, StringComparison.Ordinal),
        _ => path.Contains(InputSegment, StringComparison.Ordinal) && !path.EndsWith(PoseSuffix, StringComparison.Ordinal),
    };

    private static bool IsUnder(string path, string parent)
        => path.Length > parent.Length && path.StartsWith(parent, StringComparison.Ordinal) && path[parent.Length] == '/';

    // Whether the set is attached to a session that is still there: only one such session at a time takes it. That it was attached at all
    // is for good, and is what SimulatedActionSet.EverAttached says.
    private static bool IsAttached(SimulatedRuntime runtime, SimulatedActionSet set)
        => set.AttachedSession != 0 && runtime.Handles.Find<SimulatedSession>(set.AttachedSession) != null;

    private static bool IsActive(SimulatedActionSet set, ActionsSyncInfo* info)
    {
        for (var index = 0; index < info->CountActiveActionSets; index++)
            if (info->ActiveActionSets[index].ActionSet == set.Handle)
                return true;
        return false;
    }

    // Action and action set names are lower case ASCII letters, digits, '-', '_' and '.', and not empty.
    private static bool IsActionName(string name)
    {
        foreach (var character in name)
            if (!(character is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_' or '.'))
                return false;
        return name.Length > 0;
    }

    private static bool TryReadName(byte* buffer, int capacity, out string name) => TryReadText(buffer, capacity, out name);

    // The text of a fixed buffer, which must hold its terminating zero.
    private static bool TryReadText(byte* buffer, int capacity, out string text)
    {
        var length = new ReadOnlySpan<byte>(buffer, capacity).IndexOf((byte)0);
        text = length < 0 ? "" : Encoding.UTF8.GetString(buffer, length);
        return length >= 0;
    }
}
