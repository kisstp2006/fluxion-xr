// SPDX-License-Identifier: BSD-3-Clause
namespace Fluxion.Xr;

/// <summary>What an OpenXR call answers: zero or a positive value is a success, a negative one an error.</summary>
public enum XrResult
{
    Success = 0,
    ErrorRuntimeFailure = -2,
    ErrorApiVersionUnsupported = -4,
    ErrorInitializationFailed = -6,
    ErrorFileAccessError = -32,
    ErrorFileContentsInvalid = -33,
    ErrorRuntimeUnavailable = -51,
}
