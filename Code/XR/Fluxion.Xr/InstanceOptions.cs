// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr;

/// <summary>What an application tells the runtime about itself when it makes an instance, and which extensions it wants.</summary>
public sealed class InstanceOptions
{
    public string ApplicationName { get; init; } = "Fluxion";
    public uint ApplicationVersion { get; init; }
    public string EngineName { get; init; } = "Fluxion";
    public uint EngineVersion { get; init; }
    public ulong ApiVersion { get; init; } = XrVersion.Make(1, 0, 0);

    /// <summary>Extensions the application can do without: the ones the runtime does not offer are left out.</summary>
    public IReadOnlyList<string> Extensions { get; init; } = [];

    /// <summary>Extensions the application cannot do without: one the runtime does not offer fails with <see cref="XrResult.ErrorExtensionNotPresent"/>.</summary>
    public IReadOnlyList<string> RequiredExtensions { get; init; } = [];
}
