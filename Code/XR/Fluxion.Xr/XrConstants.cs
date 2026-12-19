// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr;

/// <summary>The values the specification names for "none", "unspecified" and the two truth values.</summary>
public static class XrConstants
{
    public const ulong NullHandle = 0;
    public const ulong NullSystemId = 0;
    public const ulong NullPath = 0;

    /// <summary>A duration of nothing, in nanoseconds.</summary>
    public const long NoDuration = 0;

    /// <summary>A duration that never ends, in nanoseconds: a wait with it waits for as long as it takes.</summary>
    public const long InfiniteDuration = long.MaxValue;

    public const float FrequencyUnspecified = 0;

    public const uint True = 1;
    public const uint False = 0;
}
