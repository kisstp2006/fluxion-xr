// SPDX-License-Identifier: MIT OR Apache-2.0
using Fluxion.Xr.Native;

namespace Fluxion.Xr.Simulation;

/// <summary>One event waiting to be polled. It holds the fields of every kind, and <see cref="WriteTo"/> picks those of its own.</summary>
internal readonly struct SimulatedEvent
{
    internal StructureType Type { get; init; }
    internal uint Count { get; init; }
    internal ulong Session { get; init; }
    internal SessionState State { get; init; }
    internal long Time { get; init; }
    internal float FromRate { get; init; }
    internal float ToRate { get; init; }
    internal uint ViewIndex { get; init; }

    internal static SimulatedEvent EventsLost(uint count) => new() { Type = StructureType.EventDataEventsLost, Count = count };

    internal static SimulatedEvent StateChanged(ulong session, SessionState state, long time)
        => new() { Type = StructureType.EventDataSessionStateChanged, Session = session, State = state, Time = time };

    internal static SimulatedEvent InteractionProfileChanged(ulong session)
        => new() { Type = StructureType.EventDataInteractionProfileChanged, Session = session };

    internal static SimulatedEvent InstanceLossPending(long time) => new() { Type = StructureType.EventDataInstanceLossPending, Time = time };

    internal static SimulatedEvent RefreshRateChanged(float from, float to)
        => new() { Type = StructureType.EventDataDisplayRefreshRateChangedFB, FromRate = from, ToRate = to };

    internal static SimulatedEvent VisibilityMaskChanged(ulong session, uint viewIndex)
        => new() { Type = StructureType.EventDataVisibilityMaskChangedKHR, Session = session, ViewIndex = viewIndex };

    /// <summary>Fills the event buffer the application polled with.</summary>
    internal unsafe void WriteTo(EventDataBuffer* buffer)
    {
        buffer->Type = Type;
        buffer->Next = null;
        switch (Type)
        {
            case StructureType.EventDataEventsLost:
                ((EventDataEventsLost*)buffer)->LostEventCount = Count;
                break;
            case StructureType.EventDataSessionStateChanged:
                var stateChanged = (EventDataSessionStateChanged*)buffer;
                stateChanged->Session = Session;
                stateChanged->State = State;
                stateChanged->Time = Time;
                break;
            case StructureType.EventDataInteractionProfileChanged:
                ((EventDataInteractionProfileChanged*)buffer)->Session = Session;
                break;
            case StructureType.EventDataInstanceLossPending:
                ((EventDataInstanceLossPending*)buffer)->LossTime = Time;
                break;
            case StructureType.EventDataDisplayRefreshRateChangedFB:
                var rateChanged = (EventDataDisplayRefreshRateChangedFB*)buffer;
                rateChanged->FromDisplayRefreshRate = FromRate;
                rateChanged->ToDisplayRefreshRate = ToRate;
                break;
            case StructureType.EventDataVisibilityMaskChangedKHR:
                var maskChanged = (EventDataVisibilityMaskChangedKHR*)buffer;
                maskChanged->Session = Session;
                maskChanged->ViewConfigurationType = ViewConfigurationType.PrimaryStereo;
                maskChanged->ViewIndex = ViewIndex;
                break;
        }
    }
}

/// <summary>An instance of the simulated runtime: the extensions it enabled, its paths and its events.</summary>
internal sealed class SimulatedInstance(HashSet<string> extensions) : SimulatedObject(ObjectType.Instance)
{
    private readonly Queue<SimulatedEvent> events = new();
    private readonly Dictionary<string, ulong> pathHandles = [];
    private readonly List<string> pathStrings = [];

    internal HashSet<string> Extensions { get; } = extensions;

    /// <summary>Whether the runtime lost the instance: every call on it, its sessions and what hangs from them answers <see cref="XrResult.ErrorInstanceLost"/>.</summary>
    internal bool Lost { get; set; }

    /// <summary>The Vulkan instance that <c>xrCreateVulkanInstanceKHR</c> made, and the loader function it was made through; both 0 before.</summary>
    internal nint VulkanInstance { get; set; }

    internal nint VulkanGetInstanceProcAddr { get; set; }

    /// <summary>The graphics APIs whose requirements the program has asked for, which a session needs before it is made.</summary>
    internal HashSet<GraphicsApi> RequirementsAsked { get; } = [];

    internal void Post(SimulatedEvent simulatedEvent)
    {
        lock (events)
            events.Enqueue(simulatedEvent);
    }

    internal bool TryTakeEvent(out SimulatedEvent simulatedEvent)
    {
        lock (events)
            return events.TryDequeue(out simulatedEvent);
    }

    /// <summary>The handle of the path, made on first use. Handles count from one, so that zero stays the null path.</summary>
    internal ulong PathHandle(string path)
    {
        lock (pathStrings)
        {
            if (pathHandles.TryGetValue(path, out var handle))
                return handle;
            pathStrings.Add(path);
            return pathHandles[path] = (ulong)pathStrings.Count;
        }
    }

    internal string? PathString(ulong handle)
    {
        lock (pathStrings)
            return handle >= 1 && handle <= (ulong)pathStrings.Count ? pathStrings[(int)handle - 1] : null;
    }
}
