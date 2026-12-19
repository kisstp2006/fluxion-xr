// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Numerics;

namespace Fluxion.Xr;

/// <summary>One action and the input or output path it is suggested for, such as <c>/user/hand/right/input/trigger/value</c>.</summary>
public readonly record struct ActionBinding(XrAction Action, string Path);

/// <summary>
/// What a boolean action reads after a sync. A state that is not active reads <see cref="Current"/> false, and says nothing
/// about the input.
/// </summary>
public struct BooleanState
{
    public bool Current;

    /// <summary>Whether <see cref="Current"/> differs from what the sync before read.</summary>
    public bool ChangedSinceLastSync;

    /// <summary>Whether something is bound to the action and its action set was synced while the session had the focus.</summary>
    public bool IsActive;

    /// <summary>When <see cref="Current"/> last changed, in nanoseconds on the runtime's clock.</summary>
    public long LastChangeTime;
}

/// <summary>What a float action, such as a trigger, reads after a sync.</summary>
public struct FloatState
{
    public float Current;
    public bool ChangedSinceLastSync;
    public bool IsActive;
    public long LastChangeTime;
}

/// <summary>What a two-axis action, such as a thumbstick, reads after a sync.</summary>
public struct Vector2State
{
    public Vector2 Current;
    public bool ChangedSinceLastSync;
    public bool IsActive;
    public long LastChangeTime;
}

/// <summary>Whether a pose action is tracked. Where it is, is asked of an action space.</summary>
public struct PoseState
{
    public bool IsActive;
}
