// SPDX-License-Identifier: BSD-3-Clause
using Fluxion.Xr.Native;

namespace Fluxion.Xr.Simulation;

/// <summary>
/// A session of the simulated runtime. <see cref="State"/> is the state the program has been told: it moves when the program polls the
/// event, as a real runtime's view of the program does, so a program that has not polled <c>Ready</c> cannot begin the session.
/// </summary>
internal sealed class SimulatedSession(SimulatedInstance instance, float refreshRate) : SimulatedObject(ObjectType.Session)
{
    internal SimulatedInstance Instance { get; } = instance;

    internal SessionState State { get; set; }

    internal bool Running { get; set; }

    internal bool Lost { get; set; }

    internal bool ExitRequested { get; set; }

    internal float RefreshRate { get; set; } = refreshRate;

    /// <summary>Queues the event that tells the program the session went to <paramref name="state"/>.</summary>
    internal void Tell(SessionState state)
        => Instance.Post(SimulatedEvent.StateChanged(Handle, state, SimulatedRuntime.Current!.NextTime()));
}
