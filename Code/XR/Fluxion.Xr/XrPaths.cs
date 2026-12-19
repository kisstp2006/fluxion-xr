// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Diagnostics.CodeAnalysis;

namespace Fluxion.Xr;

/// <summary>The paths the binding uses by name, and the rules every path string must follow.</summary>
public static class XrPaths
{
    public const string LeftHand = "/user/hand/left";
    public const string RightHand = "/user/hand/right";
    public const string Head = "/user/head";
    public const string OculusTouch = "/interaction_profiles/oculus/touch_controller";
    public const string MetaTouchPlus = "/interaction_profiles/meta/touch_controller_plus";

    // A path of at most this many characters fits the runtime's buffers together with the terminating zero.
    private const int MaxLength = Native.Limits.MaxPathLength - 1;
    private const char Separator = '/';

    /// <summary>Whether the path follows the rules; where it does not, <paramref name="rule"/> names the one it breaks.</summary>
    public static bool IsValid(string? path, [NotNullWhen(false)] out string? rule)
    {
        if (string.IsNullOrEmpty(path) || path[0] != Separator)
            rule = "a path must start with '/'";
        else if (path.Length > MaxLength)
            rule = $"a path must not be longer than {MaxLength} characters";
        else if (path[^1] == Separator)
            rule = "a path must not end with '/'";
        else if (path.Any(character => character > sbyte.MaxValue))
            rule = "a path must use ASCII characters only";
        else if (path.Any(character => !IsAllowed(character)))
            rule = "a path must use lower case letters, digits, '-', '_', '.' and '/' only";
        else if (path.Contains("//", StringComparison.Ordinal))
            rule = "a path must not have an empty part between two '/'";
        else if (path.Split(Separator).Any(part => part.Length > 0 && part.All(character => character == '.')))
            rule = "a path must not have a part made only of dots";
        else
            rule = null;
        return rule == null;
    }

    /// <summary>Throws <see cref="ArgumentException"/> naming the rule when the path breaks one.</summary>
    internal static void ThrowIfInvalid(string? path, string parameterName)
    {
        if (!IsValid(path, out var rule))
            throw new ArgumentException($"\"{path}\" is not an OpenXR path: {rule}", parameterName);
    }

    private static bool IsAllowed(char character)
        => character is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_' or '.' or Separator;
}
