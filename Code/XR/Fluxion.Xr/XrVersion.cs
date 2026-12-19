// SPDX-License-Identifier: MIT OR Apache-2.0
namespace Fluxion.Xr;

/// <summary>An OpenXR version as the API packs it: the major number in bits 48 to 63, the minor in bits 32 to 47 and the patch in bits 0 to 31.</summary>
public static class XrVersion
{
    private const int MajorShift = 48;
    private const int MinorShift = 32;
    private const ulong PatchMask = 0xffffffff;

    public static ulong Make(ushort major, ushort minor, uint patch) => (ulong)major << MajorShift | (ulong)minor << MinorShift | patch;

    public static ushort Major(ulong version) => (ushort)(version >> MajorShift);

    public static ushort Minor(ulong version) => (ushort)(version >> MinorShift);

    public static uint Patch(ulong version) => (uint)(version & PatchMask);
}
