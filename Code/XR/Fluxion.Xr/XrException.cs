// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr;

/// <summary>An OpenXR call that failed: the result the runtime gave and the name of the call.</summary>
public sealed class XrException(XrResult result, string call) : Exception($"{call} failed: {result}")
{
    /// <summary>What the runtime answered.</summary>
    public XrResult Result { get; } = result;

    /// <summary>The OpenXR function that failed, such as <c>xrCreateInstance</c>.</summary>
    public string Call { get; } = call;

    /// <summary>Throws for an error result; a success or a qualified success, which are not negative, passes.</summary>
    internal static void ThrowIfFailed(XrResult result, string call)
    {
        if (result < 0)
            throw new XrException(result, call);
    }
}
