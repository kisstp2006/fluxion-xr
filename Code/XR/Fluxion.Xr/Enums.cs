// SPDX-License-Identifier: BSD-3-Clause
namespace Fluxion.Xr;

/// <summary>The kind of device an application asks the runtime for.</summary>
public enum FormFactor
{
    HeadMountedDisplay = 1,
    HandheldDisplay = 2,
}

/// <summary>How many views a session renders: one for a mono display, two for a stereo headset.</summary>
public enum ViewConfigurationType
{
    PrimaryMono = 1,
    PrimaryStereo = 2,
}

/// <summary>How the rendered image combines with what the user sees of the real world.</summary>
public enum EnvironmentBlendMode
{
    Opaque = 1,
    Additive = 2,
    AlphaBlend = 3,
}

/// <summary>The built-in spaces a pose can be given in.</summary>
public enum ReferenceSpaceType
{
    /// <summary>Follows the head.</summary>
    View = 1,

    /// <summary>Fixed in the room, with its origin where the session started.</summary>
    Local = 2,

    /// <summary>Fixed in the room, with its origin on the floor at the centre of the play area.</summary>
    Stage = 3,

    /// <summary>Like <see cref="Local"/>, with the origin on the floor below the start position.</summary>
    LocalFloor = 1000426000,
}

/// <summary>What an action reads from or writes to a device.</summary>
public enum ActionType
{
    BooleanInput = 1,
    FloatInput = 2,
    Vector2fInput = 3,
    PoseInput = 4,
    VibrationOutput = 100,
}

/// <summary>Where a session is in its life, as the runtime reports it through events.</summary>
public enum SessionState
{
    Unknown = 0,
    Idle = 1,
    Ready = 2,
    Synchronized = 3,
    Visible = 4,
    Focused = 5,
    Stopping = 6,
    LossPending = 7,
    Exiting = 8,
}

/// <summary>Which eyes see a quad layer.</summary>
public enum EyeVisibility
{
    Both = 0,
    Left = 1,
    Right = 2,
}
