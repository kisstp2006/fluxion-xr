// SPDX-License-Identifier: MIT OR Apache-2.0
using System.Runtime.InteropServices;

namespace Fluxion.Xr.Native;

/// <summary>The versions of the loader-to-runtime handshake this binding speaks.</summary>
public static class NegotiationVersions
{
    public const uint CurrentLoaderRuntimeVersion = 1;
    public const uint LoaderInfoStructVersion = 1;
    public const uint RuntimeInfoStructVersion = 1;
}

/// <summary>The tag at the start of each structure of the loader-to-runtime handshake, which says which one it is.</summary>
public enum LoaderInterfaceStructs
{
    Uninitialized = 0,
    LoaderInfo = 1,
    RuntimeRequest = 3,
}

/// <summary>What the loader offers a runtime: the interface and API versions it can work with.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct NegotiateLoaderInfo
{
    public LoaderInterfaceStructs StructType;
    public uint StructVersion;
    public nuint StructSize;
    public uint MinInterfaceVersion;
    public uint MaxInterfaceVersion;
    public ulong MinApiVersion;
    public ulong MaxApiVersion;
}

/// <summary>What the runtime answers: the interface version and API version it chose, and its <c>xrGetInstanceProcAddr</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct NegotiateRuntimeRequest
{
    public LoaderInterfaceStructs StructType;
    public uint StructVersion;
    public nuint StructSize;
    public uint RuntimeInterfaceVersion;
    public ulong RuntimeApiVersion;
    public nint GetInstanceProcAddr;
}
