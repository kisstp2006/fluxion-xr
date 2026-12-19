// SPDX-License-Identifier: MIT OR Apache-2.0
using Fluxion.Xr.Native;

namespace Fluxion.Xr.Simulation;

/// <summary>
/// A session of the simulated runtime. <see cref="State"/> is the state the program has been told: it moves when the program polls the
/// event, as a real runtime's view of the program does, so a program that has not polled <c>Ready</c> cannot begin the session.
/// </summary>
internal sealed class SimulatedSession(SimulatedInstance instance, GraphicsBinding binding, float refreshRate) : SimulatedObject(ObjectType.Session)
{
    internal SimulatedInstance Instance { get; } = instance;

    internal GraphicsBinding Binding { get; } = binding;

    internal SessionState State { get; set; }

    internal bool Running { get; set; }

    private bool sessionLost;

    /// <summary>Whether calls on the session fail for good: it was lost itself, or its instance was.</summary>
    internal bool Lost
    {
        get => sessionLost || Instance.Lost;
        set => sessionLost = value;
    }

    /// <summary>What a call on a lost session answers: the instance's loss is told apart from the session's.</summary>
    internal XrResult LossResult => Instance.Lost ? XrResult.ErrorInstanceLost : XrResult.ErrorSessionLost;

    internal bool ExitRequested { get; set; }

    internal float RefreshRate { get; set; } = refreshRate;

    /// <summary>The swapchains and spaces made from the session, which go with it.</summary>
    internal List<SimulatedSwapchain> Swapchains { get; } = [];

    internal List<SimulatedSpace> Spaces { get; } = [];

    /// <summary>Whether a frame was waited for and not begun yet, and the display time it was told.</summary>
    internal bool Waited { get; set; }

    internal long WaitedTime { get; set; }

    /// <summary>Whether a frame was begun and not ended yet, and the display time it must end with.</summary>
    internal bool Begun { get; set; }

    internal long BegunTime { get; set; }

    /// <summary>Forgets the frames in flight, as a session does that stops or starts.</summary>
    internal void ResetFrames()
    {
        Waited = false;
        Begun = false;
    }

    /// <summary>Queues the event that tells the program the session went to <paramref name="state"/>.</summary>
    internal void Tell(SessionState state)
        => Instance.Post(SimulatedEvent.StateChanged(Handle, state, SimulatedRuntime.Current!.NextTime()));
}
