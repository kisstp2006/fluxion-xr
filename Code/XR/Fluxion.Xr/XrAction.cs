// SPDX-License-Identifier: MIT OR Apache-2.0
using Fluxion.Xr.Native;

namespace Fluxion.Xr;

/// <summary>
/// One thing a controller tells the program, such as a trigger or a thumbstick, or does for it, such as a buzz. What it is bound to is
/// suggested with <see cref="XrInstance.SuggestBindings"/>. The calls that read its state or drive it run every frame, so they answer
/// an <see cref="XrResult"/> and never throw for the runtime's answers; they throw <see cref="ObjectDisposedException"/> for an action,
/// session or instance that was disposed, and <see cref="ArgumentException"/> for a session of another instance.
/// </summary>
public sealed unsafe class XrAction : IDisposable
{
    /// <summary>The shortest buzz the runtime can make, as a duration for <see cref="ApplyHaptic"/>.</summary>
    public const long MinHapticDuration = -1;

    /// <summary>A frequency for <see cref="ApplyHaptic"/> that leaves the pitch to the runtime.</summary>
    public const float UnspecifiedFrequency = XrConstants.FrequencyUnspecified;

    private bool disposed;

    internal XrAction(XrActionSet set, ulong handle, string name, ActionType type)
    {
        Set = set;
        Handle = handle;
        Name = name;
        Type = type;
    }

    public XrActionSet Set { get; }

    public string Name { get; }

    public ActionType Type { get; }

    internal ulong Handle { get; }

    /// <summary>The handle, for a call that takes it; throws <see cref="ObjectDisposedException"/> once the action is disposed.</summary>
    internal ulong LiveHandle
    {
        get
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return Handle;
        }
    }

    /// <summary>
    /// Reads a boolean action's state as the last <see cref="XrSession.SyncActions"/> left it. <paramref name="subactionPath"/> is one of the
    /// paths the action was made with, or <see cref="XrConstants.NullPath"/> for all of them together. Answers
    /// <see cref="XrResult.ErrorActionTypeMismatch"/> for an action of another type, and <see cref="XrResult.ErrorActionsetNotAttached"/>
    /// before the session has the action's set.
    /// </summary>
    public XrResult GetState(XrSession session, ulong subactionPath, out BooleanState state)
    {
        var info = StateInfo(session, subactionPath, out var functions);
        var native = new ActionStateBoolean { Type = StructureType.ActionStateBoolean };
        var result = session.Track(functions.GetActionStateBoolean(session.Handle, &info, &native));
        state = result < 0
            ? default
            : new BooleanState
            {
                Current = native.CurrentState != XrConstants.False,
                ChangedSinceLastSync = native.ChangedSinceLastSync != XrConstants.False,
                IsActive = native.IsActive != XrConstants.False,
                LastChangeTime = native.LastChangeTime,
            };
        return result;
    }

    /// <summary>Reads a float action's state; see <see cref="GetState(XrSession, ulong, out BooleanState)"/>.</summary>
    public XrResult GetState(XrSession session, ulong subactionPath, out FloatState state)
    {
        var info = StateInfo(session, subactionPath, out var functions);
        var native = new ActionStateFloat { Type = StructureType.ActionStateFloat };
        var result = session.Track(functions.GetActionStateFloat(session.Handle, &info, &native));
        state = result < 0
            ? default
            : new FloatState
            {
                Current = native.CurrentState,
                ChangedSinceLastSync = native.ChangedSinceLastSync != XrConstants.False,
                IsActive = native.IsActive != XrConstants.False,
                LastChangeTime = native.LastChangeTime,
            };
        return result;
    }

    /// <summary>Reads a two-axis action's state; see <see cref="GetState(XrSession, ulong, out BooleanState)"/>.</summary>
    public XrResult GetState(XrSession session, ulong subactionPath, out Vector2State state)
    {
        var info = StateInfo(session, subactionPath, out var functions);
        var native = new ActionStateVector2f { Type = StructureType.ActionStateVector2f };
        var result = session.Track(functions.GetActionStateVector2f(session.Handle, &info, &native));
        state = result < 0
            ? default
            : new Vector2State
            {
                Current = native.CurrentState,
                ChangedSinceLastSync = native.ChangedSinceLastSync != XrConstants.False,
                IsActive = native.IsActive != XrConstants.False,
                LastChangeTime = native.LastChangeTime,
            };
        return result;
    }

    /// <summary>Reads whether a pose action is tracked; see <see cref="GetState(XrSession, ulong, out BooleanState)"/>.</summary>
    public XrResult GetState(XrSession session, ulong subactionPath, out PoseState state)
    {
        var info = StateInfo(session, subactionPath, out var functions);
        var native = new ActionStatePose { Type = StructureType.ActionStatePose };
        var result = session.Track(functions.GetActionStatePose(session.Handle, &info, &native));
        state = result < 0 ? default : new PoseState { IsActive = native.IsActive != XrConstants.False };
        return result;
    }

    /// <summary>
    /// Buzzes the controller of <paramref name="subactionPath"/>, or every controller the action is bound to for
    /// <see cref="XrConstants.NullPath"/>. The duration is in nanoseconds, <see cref="MinHapticDuration"/> for the shortest buzz the runtime
    /// has; the frequency is in hertz, <see cref="UnspecifiedFrequency"/> to leave it to the runtime; the amplitude runs from 0 to 1. Answers
    /// <see cref="XrResult.SessionNotFocused"/> while the session has no focus, and then nothing buzzes.
    /// </summary>
    public XrResult ApplyHaptic(XrSession session, ulong subactionPath, long duration, float frequency, float amplitude)
    {
        var info = HapticInfo(session, subactionPath, out var functions);
        var vibration = new HapticVibration { Type = StructureType.HapticVibration, Duration = duration, Frequency = frequency, Amplitude = amplitude };
        return session.Track(functions.ApplyHapticFeedback(session.Handle, &info, (HapticBaseHeader*)&vibration));
    }

    /// <summary>Stops a buzz that <see cref="ApplyHaptic"/> started and that has not ended yet.</summary>
    public XrResult StopHaptic(XrSession session, ulong subactionPath)
    {
        var info = HapticInfo(session, subactionPath, out var functions);
        return session.Track(functions.StopHapticFeedback(session.Handle, &info));
    }

    /// <summary>Destroys the action. Whatever the runtime answers, it is gone afterwards; disposing again does nothing.</summary>
    public void Dispose()
    {
        if (disposed)
            return;
        var functions = Set.Instance.Functions;
        disposed = true;
        functions.DestroyAction(Handle);
        Set.Release(this);
    }

    private ActionStateGetInfo StateInfo(XrSession session, ulong subactionPath, out XrFunctions functions)
    {
        functions = FunctionsOf(session);
        return new ActionStateGetInfo { Type = StructureType.ActionStateGetInfo, Action = LiveHandle, SubactionPath = subactionPath };
    }

    private HapticActionInfo HapticInfo(XrSession session, ulong subactionPath, out XrFunctions functions)
    {
        functions = FunctionsOf(session);
        return new HapticActionInfo { Type = StructureType.HapticActionInfo, Action = LiveHandle, SubactionPath = subactionPath };
    }

    private XrFunctions FunctionsOf(XrSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var functions = session.Functions;
        if (session.System.Instance != Set.Instance)
            throw new ArgumentException("The session belongs to another instance than the action does.", nameof(session));
        return functions;
    }
}
