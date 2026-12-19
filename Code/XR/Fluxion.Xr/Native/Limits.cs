// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr.Native;

/// <summary>The sizes of the fixed text buffers and of the event buffer. Text sizes count the terminating zero.</summary>
public static class Limits
{
    public const int MaxExtensionNameSize = 128;
    public const int MaxApiLayerNameSize = 256;
    public const int MaxApiLayerDescriptionSize = 256;
    public const int MaxSystemNameSize = 256;
    public const int MaxApplicationNameSize = 128;
    public const int MaxEngineNameSize = 128;
    public const int MaxRuntimeNameSize = 128;
    public const int MaxPathLength = 256;
    public const int MaxStructureNameSize = 64;
    public const int MaxResultStringSize = 64;
    public const int MaxActionSetNameSize = 64;
    public const int MaxLocalizedActionSetNameSize = 128;
    public const int MaxActionNameSize = 64;
    public const int MaxLocalizedActionNameSize = 128;

    /// <summary>The size of an event buffer: any event the runtime delivers fits in it.</summary>
    public const int MaxEventDataSize = 4016;
}
