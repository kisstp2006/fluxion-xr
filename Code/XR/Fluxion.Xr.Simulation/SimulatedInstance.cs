// SPDX-License-Identifier: BSD-3-Clause
using Fluxion.Xr.Native;

namespace Fluxion.Xr.Simulation;

/// <summary>One event waiting to be polled. It holds the fields of every kind, and <see cref="WriteTo"/> picks those of its own.</summary>
internal readonly struct SimulatedEvent
{
    internal StructureType Type { get; init; }
    internal uint Count { get; init; }

    internal static SimulatedEvent EventsLost(uint count) => new() { Type = StructureType.EventDataEventsLost, Count = count };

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
