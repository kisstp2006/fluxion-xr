// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr;

/// <summary>Which kind of event the runtime delivered.</summary>
public enum XrEventKind
{
    SessionStateChanged,
    InstanceLossPending,
    ReferenceSpaceChangePending,
    InteractionProfileChanged,
    EventsLost,
    RefreshRateChanged,

    /// <summary>An eye's visibility mask changed: read it again with <see cref="XrSession.GetVisibilityMask(int, VisibilityMaskType, VisibilityMask)"/>.</summary>
    VisibilityMaskChanged,

    /// <summary>An event the binding does not know; <see cref="XrEvent.RawType"/> holds its structure type.</summary>
    Other,
}

/// <summary>One event from the runtime. Only the fields of its <see cref="Kind"/> hold anything.</summary>
public readonly struct XrEvent
{
    public XrEventKind Kind { get; init; }

    /// <summary>When the event happened or takes effect, in nanoseconds.</summary>
    public long Time { get; init; }

    /// <summary>
    /// For <see cref="XrEventKind.SessionStateChanged"/> and <see cref="XrEventKind.VisibilityMaskChanged"/>: the session the event is for,
    /// or null when it was disposed meanwhile.
    /// </summary>
    public XrSession? Session { get; init; }

    public SessionState State { get; init; }
    public ReferenceSpaceType SpaceType { get; init; }
    public float FromRate { get; init; }
    public float ToRate { get; init; }

    /// <summary>For <see cref="XrEventKind.VisibilityMaskChanged"/>: the view configuration and the eye whose mask changed, 0 the left and 1 the right.</summary>
    public ViewConfigurationType ViewConfiguration { get; init; }

    public int ViewIndex { get; init; }

    /// <summary>For <see cref="XrEventKind.EventsLost"/>: how many events were dropped.</summary>
    public uint LostCount { get; init; }

    /// <summary>The event's structure type as the runtime numbers it.</summary>
    public int RawType { get; init; }
}
